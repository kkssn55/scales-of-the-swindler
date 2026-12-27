import spec from './reactions.generated.mjs';
import { monthlyCap } from './budget.mjs';
export { VoiceLimit } from './budget.mjs';

const encoder = new TextEncoder();
const actorPattern = /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i;
const limits = { chars: 128, body: 384, audio: 480000 };
const templates = new Map(spec.templates.map((x) => [x.template_id, x]));
const formats = new Set(['audio/pcm', 'audio/raw', 'application/octet-stream', 'audio/s16le', 'audio/x-raw']);
const platforms = new Set(['windows', 'linux', 'macos', 'android', 'ios', 'webgl']);
const list = (env) => String(env || '').split(',').map((x) => x.trim()).filter(Boolean);
const csvHeaders = 'Content-Type, X-RS-Build, X-RS-Platform, X-RS-Device, X-RS-Revision, X-RS-Language';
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
        ('emotion' in p && (typeof p.emotion !== 'string' || !/^[a-z_]{1,40}$/.test(p.emotion)))) return null;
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

async function generate(env, profile, line, transport) {
  const actor = profile.speakers[line.actor];
  const config = { speed: actor.speed };
  if (actor.emotion) config.emotion = actor.emotion;
  const controller = new AbortController();
  // Slow responses can populate the client's cache, but cannot start playback after 2.5s.
  const timer = setTimeout(() => controller.abort(), 5500);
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
    const type = (upstream.headers.get('Content-Type') || '').split(';')[0].trim().toLowerCase();
    // Workers support manual redirects only. Do not forward the server credential to any redirect.
    if (upstream.status !== 200 || !formats.has(type)) return null;
    const data = await bounded(upstream, limits.audio);
    return pcm(data) ? data : null;
  } finally {
    clearTimeout(timer);
  }
}

async function authorize(env, payload) {
  // One object for the entire account allocation, never keyed by client, build or edge location.
  const name = env.VOICE_LIMIT.idFromName('ko-account-v1');
  const res = await env.VOICE_LIMIT.get(name).fetch('https://limits.internal/', {
    method: 'POST', body: JSON.stringify(payload),
  });
  return res.status === 204 ? 204 : res.status === 429 ? 429 : 503;
}

// The optional transport is supplied by local tests. The Worker never accepts provider URLs or text.
export async function handle(request, env, ctx, transport) {
  const url = new URL(request.url);
  const headers = new Headers({ 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff', Vary: 'Origin' });
  const error = (status) => new Response(null, { status, headers });
  try {
    if (url.protocol !== 'https:' || url.pathname !== '/v1/voice' || url.search || url.hash) return error(404);
    const origin = request.headers.get('Origin');
    if (origin !== null) {
      if (!origin.startsWith('https://') || !list(env.ALLOWED_ORIGINS).includes(origin)) return error(403);
      headers.set('Access-Control-Allow-Origin', origin);
      headers.set('Access-Control-Expose-Headers', 'X-RS-Cache, X-RS-Revision');
    }
    if (request.method === 'OPTIONS' && origin) {
      headers.set('Access-Control-Allow-Methods', 'POST');
      headers.set('Access-Control-Allow-Headers', csvHeaders);
      headers.set('Access-Control-Max-Age', '3600');
      return error(204);
    }
    if (request.method !== 'POST') return error(405);
    if (env.LIVE_ENABLED !== '1' || !monthlyCap(env) || !env.VOICE_LIMIT || !env.VOICE_KV) return error(503);
    if (!/^application\/json(?:;\s*charset=utf-8)?$/i.test(request.headers.get('Content-Type') || ''))
      return error(415);
    const build = request.headers.get('X-RS-Build');
    const platform = request.headers.get('X-RS-Platform');
    if (!list(env.ALLOWED_BUILDS).includes(build) || !platforms.has(platform) ||
        !list(env.ALLOWED_PLATFORMS).includes(platform) || (platform === 'webgl' && !origin)) return error(403);
    if (request.headers.get('X-RS-Language') !== spec.language) return error(400);
    const ip = request.headers.get('CF-Connecting-IP');
    const device = request.headers.get('X-RS-Device');
    if (!ip || ip.length > 64 || !/^[0-9a-f:.]+$/i.test(ip) || !/^[0-9a-f]{32}$/.test(device || '')) return error(403);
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

export default { fetch: (request, env, ctx) => handle(request, env, ctx, fetch) };
