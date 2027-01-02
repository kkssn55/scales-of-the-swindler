import { speakers, tags, emotions, readState, decision } from './boss-schema.mjs';
import { prompt, bossModel } from './boss-model.mjs';
import { readTalk, talkPrompt, talkDecision } from './boss-talk.mjs';
import { readClaim, claimPrompt, claimDecision } from './boss-claim.mjs';
import { pledgeOf } from './boss-pledge.mjs';
import spec from './reactions.generated.mjs';
import { monthlyCap } from './budget.mjs';
import { reviewFor } from './review.mjs';
import { bindingUrl, bodyLimit, configured, model, parseWav, readLimited, readVoice, voiceRevision } from './english-voice.mjs';
export { VoiceLimit } from './budget.mjs';

const encoder = new TextEncoder();
const actorPattern = /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i;
const limits = { chars: 128, body: 384, audio: 480000 };
const templates = new Map(spec.templates.map((x) => [x.template_id, x]));
const formats = new Set(['audio/pcm', 'audio/raw', 'application/octet-stream', 'audio/s16le', 'audio/x-raw']);
const platforms = new Set(['windows', 'linux', 'macos', 'android', 'ios', 'webgl']);
const list = (env) => String(env || '').split(',').map((x) => x.trim()).filter(Boolean);
const csvHeaders = 'Content-Type, X-RS-Build, X-RS-Platform, X-RS-Device, X-RS-Revision, X-RS-Language, X-RS-Cue';
const receipts = new Set(['none', ...tags.flatMap(tag => [tag+'-kept',tag+'-broken'])]);
const object = (o) => o !== null && typeof o === 'object' && !Array.isArray(o);
const exact = (o, names) => object(o) && Object.keys(o).length === names.length &&
  names.every((k) => Object.hasOwn(o, k));

async function sha(text) {
  const digest = await crypto.subtle.digest('SHA-256', encoder.encode(text));
  return Array.from(new Uint8Array(digest), (n) => n.toString(16).padStart(2, '0')).join('');
}

async function bounded(message, limit) {
  const size = message.headers.get('Content-Length');
  if ((size !== null && (!/^\d+$/.test(size) || +size > limit)) || !message.body) return null;
  const reader = message.body.getReader();
  try {
    const result = new Uint8Array(limit);
    let bytes = 0;
    while (true) {
      const { value, done } = await reader.read();
      if (done) return result.slice(0, bytes);
      if (bytes + value.length > limit) {
        await reader.cancel();
        return null;
      }
      result.set(value, bytes);
      bytes += value.length;
    }
  } finally {
    reader.releaseLock();
  }
}

// Unknown fields, repeated JSON keys, escapes, floats and raw text are not part of the protocol.
export function assemble(raw) {
  if (raw.length > limits.body) return null;
  let body;
  try { body = JSON.parse(raw); } catch { return null; }
  if (JSON.stringify(body) !== raw.replace(/[ \n\t\r]/g, '') ||
      !exact(body, ['template_id', 'params']) || typeof body.template_id !== 'string') return null;
  const rule = templates.get(body.template_id);
  if (!rule || !exact(body.params, rule.params)) return null;
  const params = {};
  let text = rule.text;
  for (const key of rule.params) {
    const [low, high] = spec.ranges[key];
    const n = body.params[key];
    if (!Number.isSafeInteger(n) || n < low || n > high) return null;
    text = text.replace('{' + key + '}', String(n));
    params[key] = n;
  }
  if (Array.from(text).length > limits.chars) return null;
  return { actor: rule.speaker, text, body: JSON.stringify({ template_id: rule.template_id, params }) };
}

// Generated privately by tools/voice.py live-config from exactly the approved file cast.
export async function configure(raw) {
  if (typeof raw !== 'string' || raw.length > 8192) return null;
  let profile;
  try { profile = JSON.parse(raw); } catch { return null; }
  if (!exact(profile, ['model', 'api_version', 'speakers']) ||
      !spec.provider.models.includes(profile.model) || profile.api_version !== spec.provider.api_version ||
      !exact(profile.speakers, spec.actors)) return null;
  const parts = [];
  for (const name of spec.actors) {
    const p = profile.speakers[name];
    if (!object(p) || !(exact(p, ['voice_id', 'speed']) || exact(p, ['voice_id', 'speed', 'emotion'])) ||
        typeof p.voice_id !== 'string' || !actorPattern.test(p.voice_id) ||
        !Number.isFinite(p.speed) || p.speed < 0.6 || p.speed > 1.5 ||
        Math.round(p.speed * 1000) / 1000 !== p.speed ||
        ('emotion' in p && !spec.provider.emotions.includes(p.emotion))) return null;
    parts.push([name, p.voice_id, p.speed, p.emotion || '']);
  }
  const cast = await sha(JSON.stringify(parts));
  const revision = await sha(JSON.stringify([profile.model, profile.api_version, cast, spec.revision, 's16le-24000-ko-v1']));
  return { ...profile, revision };
}

function pcm(data) {
  if (!data || data.byteLength < 3360 || data.byteLength > limits.audio || data.byteLength % 2) return false;
  const view = new DataView(data.buffer, data.byteOffset, data.byteLength);
  const magic = view.getUint32(0, false);
  if (magic === 0x52494646 || magic === 0x4f676753 || magic === 0x664c6143) return false;
  let above = 0;
  for (let i = 0; i < data.byteLength; i += 2)
    if (Math.abs(view.getInt16(i, true)) >= 80 && ++above >= 120) return true;
  return false;
}

async function generate(env, profile, line, transport, timeout = 5500, meta) {
  const actor = profile.speakers[line.actor];
  const config = { speed: actor.speed };
  if (actor.emotion) config.emotion = actor.emotion;
  const controller = new AbortController();
  // Slow responses can populate the client's cache, but cannot start playback after 2.5s.
  const timer = setTimeout(() => controller.abort(), timeout);
  try {
    const upstream = await transport('https://api.cartesia.ai/tts/bytes', {
      method: 'POST', redirect: 'manual', signal: controller.signal,
      headers: {
        'Content-Type': 'application/json',
        'Cartesia-Version': profile.api_version,
        Authorization: 'Bearer ' + env.CARTESIA_API_KEY,
      },
      body: JSON.stringify({
        model_id: profile.model, language: spec.language, transcript: line.text,
        voice: { id: actor.voice_id }, generation_config: config,
        output_format: { container: 'raw', encoding: 'pcm_s16le', sample_rate: 24000 },
      }),
    });
    if (meta) meta.status = upstream.status;
    const type = (upstream.headers.get('Content-Type') || '').split(';')[0].trim().toLowerCase();
    // Workers support manual redirects only. Do not forward the server credential to any redirect.
    if (upstream.status !== 200 || !formats.has(type)) return null;
    const data = await bounded(upstream, limits.audio);
    return pcm(data) ? data : null;
  } finally {
    clearTimeout(timer);
  }
}

async function callLedger(env, payload) {
  // One object for the entire account allocation, never keyed by client, build or edge location.
  const name = env.VOICE_LIMIT.idFromName('ko-account-v1');
  return env.VOICE_LIMIT.get(name).fetch('https://limits.internal/', {
    method: 'POST', body: JSON.stringify(payload),
  });
}

async function authorize(env, payload) {
  const res = await callLedger(env, payload);
  return res.status === 204 ? 204 : res.status === 429 ? 429 : 503;
}

// Only the separately enabled COM:ON route can accept a bounded player line.
// The English client echoes the approved line. The actor and words must match
// the single-use ticket. Neither a new transcript nor a voice ID can be chosen.
export async function handle(request, env, ctx, transport) {
  const url = new URL(request.url);
  const headers = new Headers({ 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff', Vary: 'Origin' });
  const error = (status) => new Response(null, { status, headers });
  try {
    const clip = url.pathname === '/v1/boss/voice';
    const words = url.pathname === '/v1/boss/claim';
    const talk = words || url.pathname === '/v1/boss/talk';
    if (talk && env.BOSS_TALK_ENABLED !== '1') return error(404);
    const boss = clip || talk || url.pathname === '/v1/boss';
    if (url.protocol !== 'https:' || (!boss && url.pathname !== '/v1/voice') || url.search || url.hash) return error(404);
    const origin = request.headers.get('Origin');
    if (origin !== null) {
      if (!origin.startsWith('https://') || !list(env.ALLOWED_ORIGINS).includes(origin)) return error(403);
      headers.set('Access-Control-Allow-Origin', origin);
      headers.set('Access-Control-Expose-Headers', 'X-RS-Cache, X-RS-Revision, X-RS-Cue, X-RS-Fallback');
    }
    if (request.method === 'OPTIONS' && origin) {
      headers.set('Access-Control-Allow-Methods', 'POST');
      headers.set('Access-Control-Allow-Headers', talk ? csvHeaders + ', X-RS-Pledge, X-RS-Run' : csvHeaders);
      headers.set('Access-Control-Max-Age', '3600');
      return error(204);
    }
    if (request.method !== 'POST') return error(405);
    const receipt = request.headers.get('X-RS-Pledge');
    if (receipt !== null && (words || !talk || !receipts.has(receipt))) return error(400);
    const run = request.headers.get('X-RS-Run');
    if (run !== null && (!talk || !/^[a-f0-9]{32}$/.test(run))) return error(400);
    if (!monthlyCap(env) || !env.VOICE_LIMIT) return error(503);
    if (boss ? env.BOSS_ENABLED !== '1' || env.BOSS_CREDITS_ONLY !== '1' :
      env.LIVE_ENABLED !== '1' || !env.VOICE_KV) return error(503);
    if (!/^application\/json(?:;\s*charset=utf-8)?$/i.test(request.headers.get('Content-Type') || ''))
      return error(415);
    const build = request.headers.get('X-RS-Build');
    const english = request.headers.get('X-RS-Language') === 'en';
    if (words && (!english || !run || request.headers.has('X-RS-Emotion') || request.headers.has('X-RS-Cue'))) return error(400);
    if (english && !(clip || talk)) return error(400);
    if (english && env.BOSS_TALK_ENABLED !== '1') return error(404);
    // Old Korean voice routes are off even if the deployment flag is missing.
    if (env.BOSS_ENGLISH_ONLY !== '0' && !english) return error(404);
    if ((talk || english) && !list(env.BOSS_TALK_BUILDS).includes(build)) return error(403);
    const platform = request.headers.get('X-RS-Platform');
    if (!list(env.ALLOWED_BUILDS).includes(build) || !platforms.has(platform) ||
        !list(env.ALLOWED_PLATFORMS).includes(platform) || (platform === 'webgl' && !origin)) return error(403);
    if (!english && request.headers.get('X-RS-Language') !== spec.language) return error(400);
    const ip = request.headers.get('CF-Connecting-IP');
    const device = request.headers.get('X-RS-Device');
    if (!ip || ip.length > 64 || !/^[0-9a-f:.]+$/i.test(ip) || !/^[0-9a-f]{32}$/.test(device || '')) return error(403);
    if (boss) return await handleBoss(request, env, ctx, transport, headers, error, ip, device, clip, talk, english, words);
    let line;
    try {
      const bytes = await bounded(request, limits.body);
      if (!bytes) return error(413);
      line = assemble(new TextDecoder('utf-8', { fatal: true }).decode(bytes));
    } catch { return error(400); }
    if (!line) return error(400);
    const profile = await configure(env.VOICE_PROFILE);
    if (!profile) return error(503);
    if (request.headers.get('X-RS-Revision') !== profile.revision) return error(403);
    const [address, installation, key] = await Promise.all([
      sha('ip\n' + ip), sha('install\n' + device), sha(profile.revision + '\n' + line.body),
    ]);
    const gate = await authorize(env, { op: 'gate', ip: address, device: installation });
    if (gate !== 204) return error(gate);
    const saved = await env.VOICE_KV.get(key, 'arrayBuffer');
    let data = saved && new Uint8Array(saved);
    const hit = pcm(data);
    if (!hit) {
      // Explicit human confirmation in the server settings, plus a hard upper limit in the DO.
      if (env.OVERAGE_DISABLED !== '1' || typeof env.CARTESIA_API_KEY !== 'string' ||
          !env.CARTESIA_API_KEY.trim()) return error(503);
      const charge = await authorize(env, { op: 'charge', characters: Array.from(line.text).length });
      if (charge !== 204) return error(charge);
      data = await generate(env, profile, line, transport);
      if (!data) return error(502);
      // A write limit or failed replication cannot erase the playable response.
      ctx.waitUntil(Promise.resolve().then(() => env.VOICE_KV.put(
        key, data.slice().buffer, { expirationTtl: 30 * 86400 })).catch(() => {}));
    }
    headers.set('Content-Type', 'application/octet-stream');
    headers.set('X-RS-Revision', profile.revision);
    headers.set('X-RS-Cache', hit ? 'hit' : 'miss');
    return new Response(data, { status: 200, headers });
  } catch {
    // Avoid echoing upstream messages, payloads, headers, addresses or account details.
    return error(503);
  }
}


// Each returned cue is opaque, installation-bound, single-use and expires in 3s. A client cannot
// pick a transcript, a speaker or an emotion. Synthesis is separate so a slow TTS never delays the ruling.
const moods = {
  calm:['calm', .98], mocking:['sarcastic', 1.03], threatening:['determined', .96],
  furious:['angry', 1.06], pleased:['content', 1.01], suspicious:['skeptical', .98],
};
const nonce = () => crypto.randomUUID().replace(/-/g, '');
const boundVoice = env => typeof env.CARTESIA_TTS?.fetch === 'function';
const canVoice = (env,english=false) => env.BOSS_TTS_ENABLED === '1' && env.LIVE_ENABLED === '1' &&
  env.OVERAGE_DISABLED === '1' && !!env.VOICE_KV && (english ? boundVoice(env) : configured(env));
const limitStatus = response => [400, 404, 409, 429].includes(response.status) ? response.status : 503;

// A service binding keeps the proxy private. Never forward the player's headers,
// claim, ticket or subtitle. A failed binding must not trigger another paid call.
async function boundClip(binding,line,emotion,revision,ticketDeadline,meta) {
  const now=Date.now(), deadline=Math.min(ticketDeadline,now+2100);
  const timeoutMs=deadline-now;
  if (timeoutMs<=0) return {status:504};
  const controller=new AbortController();
  let timer;
  async function send() {
    const reply=await binding.fetch(bindingUrl,{
      method:'POST',redirect:'manual',signal:controller.signal,
      // The ledger owns this clock. The caller cannot renew a nearly expired
      // ticket while the voice service is waiting on its cache or limiter.
      headers:{'Content-Type':'application/json','X-RS-Revision':revision,'X-RS-Language':'en',
        'X-RS-Deadline-Ms':String(deadline),'X-RS-Emotion':emotion},
      body:JSON.stringify(line),
    });
    if (meta) meta.status=reply.status;
    if (reply.status!==200) return {status:[429,503,504].includes(reply.status)?reply.status:502};
    // During a rolling deploy an old TTS Worker can return an undirected
    // WAV. Never label it with the new mood or persist it under a v2 key.
    if (reply.headers.get('X-RS-Emotion')!==emotion) return {status:502};
    const source=reply.headers.get('X-RS-Cache');
    if (reply.headers.get('Content-Type')!=='audio/wav' ||
        reply.headers.get('X-RS-Revision')!==revision || !['hit','miss'].includes(source)) return {status:502};
    const clip=parseWav(await readLimited(reply));
    return clip ? {status:200,edgeHit:source==='hit',...clip} : {status:502};
  }
  try {
    return await Promise.race([send(),new Promise(resolve=>{
      timer=setTimeout(()=>{resolve({status:504});controller.abort();},timeoutMs);
    })]);
  } catch { return {status:controller.signal.aborted?504:502}; }
  finally { clearTimeout(timer);controller.abort(); }
}

async function englishClip(env, ctx, headers, error, review, cue, revision, line, echo) {
  if (line.revision !== revision || line.actor !== echo.boss || line.speech !== echo.text ||
      !emotions.includes(line.emotion)) return error(403);
  const key = await sha('boss-wave-en-v2\n' + JSON.stringify([revision,line.actor,line.speech,line.emotion]));
  const saved = await env.VOICE_KV.get(key,'arrayBuffer');
  let clip = saved && parseWav(new Uint8Array(saved));
  const playable = v => !!v && v.pcm.byteLength<=192000 && pcm(v.pcm);
  let hit = playable(clip);
  if (!hit) {
    if (Date.now()>=line.deadline) return error(504);
    const gate = await authorize(env,{op:'charge',characters:echo.text.length});
    if (gate!==204) return error(gate);
    // Use the server's approved values, even though the body was checked above.
    const approved={boss:line.actor,text:line.speech};
    clip = await boundClip(env.CARTESIA_TTS,approved,line.emotion,revision,line.deadline,review?.meta);
    hit = clip.edgeHit === true;
    if (clip.status!==200 || !playable(clip)) {
      review?.failure('synthesis');
      return error(clip.status===200 ? 502 : clip.status);
    }
    ctx.waitUntil(Promise.resolve().then(()=>env.VOICE_KV.put(
      key,clip.wav.slice().buffer,{expirationTtl:30*86400})).catch(()=>{}));
  }
  if (Date.now()>=line.deadline) return error(504);
  // Match the Korean subtitle and actual audio samples. Do not hash the container.
  review?.clip(cue,line,model,hit,clip.pcm);
  headers.set('Content-Type','audio/wav');
  headers.set('X-RS-Revision',revision);
  headers.set('X-RS-Cache',hit?'hit':'miss');
  return new Response(clip.wav,{status:200,headers});
}

async function handleBoss(request, env, ctx, transport, headers, error, ip, device, wantsClip, talk, english, words) {
  const start = Date.now();
  const review = (talk || wantsClip) && reviewFor(env,request,ctx,transport) || null;
  const revision = request.headers.get('X-RS-Revision');
  const installation = await sha('install\n' + device);
  const scope = english ? JSON.stringify([request.headers.get('X-RS-Build'),
    request.headers.get('X-RS-Platform')]) : undefined;
  if (wantsClip) {
    const cue = request.headers.get('X-RS-Cue');
    if (!canVoice(env,english) || !/^[a-f0-9]{32}$/.test(cue || '')) return error(400);
    let echo, profile;
    if (english) {
      if (request.headers.has('X-RS-Emotion')) return error(400);
      if (revision!==await voiceRevision()) return error(403);
      try {
        const bytes=await bounded(request,bodyLimit);
        if (!bytes) return error(413);
        echo=readVoice(new TextDecoder('utf-8',{fatal:true}).decode(bytes));
      } catch { return error(400); }
      if (!echo) return error(400);
    } else {
      if (request.body !== null && (await bounded(request, 1))?.byteLength !== 0) return error(400);
      profile = await configure(env.VOICE_PROFILE);
      if (!profile || revision !== profile.revision) return error(403);
    }
    const claim = await callLedger(env, {op:'boss-audio', ip:await sha('ip\n' + ip), device:installation, cue, scope});
    if (claim.status !== 200) return error(limitStatus(claim));
    const line = await claim.json();
    // Single-use tickets may survive for cleanup, but never start a fresh
    // synthesis after the original judgement's shared deadline.
    if (!Number.isSafeInteger(line.deadline) || Date.now() >= line.deadline) return error(504);
    if (english) return englishClip(env,ctx,headers,error,review,cue,revision,line,echo);
    if (line.speech || line.revision !== revision || !speakers.includes(line.actor) ||
        !Object.hasOwn(moods, line.emotion) || !line.text || line.text.length > 60) return error(403);
    const [emotion, factor] = moods[line.emotion];
    const original = profile.speakers[line.actor];
    profile.speakers[line.actor] = {...original, emotion,
      speed:Math.max(.6, Math.min(1.5, Math.round(original.speed * factor * 1000) / 1000))};
    // A direction change must never serve a different take from an old KV entry.
    const key = await sha('boss-tts-v2\n' + JSON.stringify([revision, line.actor, emotion,
      profile.speakers[line.actor].speed, line.text]));
    const saved = await env.VOICE_KV.get(key, 'arrayBuffer');
    let data = saved && new Uint8Array(saved);
    const hit = pcm(data) && data.byteLength <= 192000;
    if (!hit) {
      if (Date.now() >= line.deadline) return error(504);
      const charge = await authorize(env, {op:'charge', characters:line.text.length});
      if (charge !== 204) return error(charge);
      const remaining = Math.min(2100, line.deadline - Date.now());
      if (remaining <= 0) return error(504);
      try { data = await generate(env, profile, line, transport, remaining, review?.meta); }
      catch { review?.failure('synthesis'); return error(502); }
      if (!data || data.byteLength > 192000) { review?.failure('synthesis'); return error(502); }
      ctx.waitUntil(Promise.resolve().then(() => env.VOICE_KV.put(
        key, data.slice().buffer, {expirationTtl:30 * 86400})).catch(() => {}));
    }
    if (Date.now() >= line.deadline) return error(504);
    review?.clip(cue,line,profile.model,hit,data);
    headers.set('Content-Type', 'application/octet-stream');
    headers.set('X-RS-Revision', revision);
    headers.set('X-RS-Cache', hit ? 'hit' : 'miss');
    return new Response(data, {status:200, headers});
  }
  let state, claim, story;
  try {
    const bytes = await bounded(request, 1536);
    if (!bytes) return error(413);
    const raw = new TextDecoder('utf-8', {fatal:true}).decode(bytes);
    if (words) {
      story=readClaim(raw);
      if (!story) return error(400);
    } else if (talk) {
      const turn = readTalk(raw);
      if (!turn) return error(400);
      ({state, claim} = turn);
    } else state = readState(raw);
  } catch { return error(400); }
  if (!story && !state) return error(400);
  if (!bossModel.ready(env)) return error(503);
  const address = await sha('ip\n' + ip);
  const id = nonce();
  // Same seed, different game. Scope the history only. The spend/rate gates
  // and one-use audio tickets always remain bound to the installation.
  const run = talk && request.headers.get('X-RS-Run');
  const campaign = run ? await sha('campaign\n' + installation + '\n' + run) : undefined;
  const ticket=story && {id,campaign,device:installation,deal:story.deal,phase:story.phase};
  const reserve = await callLedger(env, story ? {op:'boss-claim-reserve',...ticket,ip:address,started:start} : {op:'boss-reserve', id, state, ip:address, started:start, device:installation, campaign, talk,
    receipt:talk ? request.headers.get('X-RS-Pledge') : null});
  if (reserve.status !== 200) return error(limitStatus(reserve));
  const session = await reserve.json();
  const bilingual = !!(english && revision && canVoice(env,true) && revision===await voiceRevision());
  const remaining = Math.min(2250, 2350 - (Date.now() - start));
  if (remaining <= 0) return error(504);
  const controller = new AbortController();
  let timer, raw;
  try {
    raw = await Promise.race([
      bossModel.generate(env, story ? claimPrompt(story) : talk ? talkPrompt(state, session, claim, bilingual) : prompt(state, session),
        transport, bounded, controller.signal, review?.meta),
      new Promise(resolve => { timer = setTimeout(() => { controller.abort(); resolve(null); }, remaining); }),
    ]);
  } catch { review?.failure('model'); return error(502); }
  finally { clearTimeout(timer); }
  if (controller.signal.aborted || Date.now() - start > 2400) { review?.failure('deadline'); return error(504); }
  if (story) {
    const answer=claimDecision(raw,story);
    if (!answer) return error(502);
    const cue=bilingual ? nonce() : undefined;
    const result=await callLedger(env,{op:'boss-claim-answer',...ticket,reply:answer.reply,
      actor:speakers[story.act-1],cue,scope,revision:cue ? revision : undefined});
    if (result.status!==200) return error(limitStatus(result));
    if (Date.now()-start>=2500) return error(504);
    headers.set('Content-Type','application/json; charset=utf-8');
    if (cue) headers.set('X-RS-Cue',cue);
    return new Response(JSON.stringify(answer),{status:200,headers});
  }
  const reply = talk ? talkDecision(raw, state, session.recent, claim, session.pledge, bilingual) : decision(raw, state, session.recent);
  if (!reply) { review?.failure(raw ? 'ruling' : 'model'); return error(502); }
  if (talk && (!session.allowed.includes(reply.action.type) ||
      (reply.action.type === 'raise_stake' && reply.action.magnitude > session.remaining))) return error(502);
  let cue;
  if (bilingual && reply.line_ko && reply.line_en) cue = nonce();
  if (!english && reply.line_ko && revision && canVoice(env)) {
    const profile = await configure(env.VOICE_PROFILE);
    if (profile && profile.revision === revision) cue = nonce();
  }
  const accepted = await callLedger(env, {op:'boss-accept', device:installation, campaign, id, state, reply,
    pledge:talk ? pledgeOf(state, claim) : undefined,
    actor:speakers[state.act - 1], cue, scope, revision:cue ? revision : undefined});
  if (accepted.status !== 200) return error(limitStatus(accepted));
  const result = await accepted.json();
  if (Date.now() - start > 2500) return error(504);
  headers.set('Content-Type', 'application/json; charset=utf-8');
  if (!result.line_ko) headers.set('X-RS-Fallback', 'file');
  else if (cue) {
    headers.set('X-RS-Cue', cue);
    review?.turn(cue,state,result,revision);
  }
  return new Response(JSON.stringify(result), {status:200, headers});
}

export default { fetch: (request, env, ctx) => handle(request, env, ctx, fetch) };
