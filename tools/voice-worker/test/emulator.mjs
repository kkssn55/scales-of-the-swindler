// Optional integration check with the local workerd runtime. All outbound traffic goes to this in-process stub.
import { createRequire } from 'node:module';
import { readdirSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';
import assert from 'node:assert/strict';
import { assemble, configure } from '../src/index.mjs';
import spec from '../src/reactions.generated.mjs';
import { example as state, candidate, response } from './boss-fixture.mjs';
const { Miniflare, Response: LocalResponse } = createRequire(import.meta.url)('miniflare');
const files = fileURLToPath(new URL('../src/', import.meta.url));
const provider = JSON.stringify({
  model: 'sonic-3', api_version: spec.provider.api_version, speakers:
    Object.fromEntries(spec.actors.map((name, n) => [
      name, { voice_id:'00000000-0000-4000-8000-'+String(n+1).padStart(12,'0'), speed: 1 }
    ]))
});
const { revision } = await configure(provider);
const pcm = new Int16Array(12000).fill(130).buffer;
const headers = {
  'Content-Type': 'application/json', 'CF-Connecting-IP':'192.0.2.7',
  'X-RS-Device':'1'.repeat(32), 'X-RS-Platform':'linux', 'X-RS-Build':'local',
  'X-RS-Language':'ko', 'X-RS-Revision': revision,
};
const payload = (k) => JSON.stringify({ template_id:'boss1_judge_success_amount', params:{ amount:k, debt:412 } });
const chars = Array.from(assemble(payload(330)).text).length;
const bluff = '나침반을 고치려 했어. 판돈을 올려.';
const ruling = response('raise_stake',1,'길을 잃었나? 판돈을 올리지.');
let calls = 0, modelCalls = 0, bossClips = 0;
const mf = new Miniflare({
  host:'127.0.0.1', port:0, cf:false, liveReload:false,
  modulesRoot:files,
  modules:['index.mjs',...readdirSync(files).filter(n=>n.endsWith('.mjs') && n!=='index.mjs')].map(name => ({
    type:'ESModule', path:join(files, name)
  })),
  compatibilityDate:'2026-01-01',
  kvNamespaces:['VOICE_KV'],
  durableObjects:{ VOICE_LIMIT:{className:'VoiceLimit',useSQLite:true} },
  bindings:{
    BOSS_ENGLISH_ONLY: '0', // Explicitly test the legacy protocol.
    LIVE_ENABLED:'1', OVERAGE_DISABLED:'1', MONTHLY_CHARACTERS:String(chars*2+ruling.line_ko.length),
    BOSS_ENABLED:'1', BOSS_TALK_ENABLED:'1', BOSS_TTS_ENABLED:'1', BOSS_TALK_BUILDS:'local',
    BOSS_CREDITS_ONLY:'1', BOSS_DAILY_CALLS:'2', BOSS_MONTHLY_CALLS:'2', BOSS_MONTHLY_MICRO_USD:'6000',
    BOSS_MODEL:'gemini-2.5-flash-lite', GEMINI_API_KEY:'local-placeholder',
    ALLOWED_BUILDS:'local', ALLOWED_PLATFORMS:'linux', VOICE_PROFILE:provider, CARTESIA_API_KEY:'local-placeholder',
  },
  outboundService: async req => {
    if (req.url==='https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash-lite:generateContent') {
      const p = await req.json();
      const data = JSON.parse(p.contents[0].parts[0].text);
      assert.equal(data.player_claim,bluff);
      assert.deepEqual(data.state,state);
      assert.ok(!p.systemInstruction.parts[0].text.includes(bluff));
      modelCalls++;
      return new LocalResponse(JSON.stringify(candidate(ruling)), {headers:{'Content-Type':'application/json'}});
    }
    assert.equal(req.url,'https://api.cartesia.ai/tts/bytes');
    const b = await req.json();
    if (b.transcript===ruling.line_ko) {
      assert.equal(b.voice.id,JSON.parse(provider).speakers.lender.voice_id);
      assert.ok(!JSON.stringify(b).includes(bluff));
      bossClips++;
    } else {
      assert(b.transcript.includes('골드'));
      calls++;
    }
    return new LocalResponse(pcm.slice(0), { headers:{'Content-Type':'audio/pcm'} });
  },
});
const send = async body => {
  const clock = performance.now();
  const r = await mf.dispatchFetch('https://voice.invalid/v1/voice', { method:'POST', headers, body });
  const data = await r.arrayBuffer();
  const elapsed = performance.now() - clock;
  console.log('workerd',r.status,r.headers.get('X-RS-Cache') || '-',data.byteLength,Math.round(elapsed)+'ms');
  if (r.ok) assert.deepEqual(new Uint8Array(data), new Uint8Array(pcm));
  return { status:r.status, cache:r.headers.get('X-RS-Cache') };
};
try {
  await mf.ready;
  assert.equal((await send('{"text":"대사"}')).status,400);
  const talk = () => mf.dispatchFetch('https://voice.invalid/v1/boss/talk',
    {method:'POST',headers:{...headers,'X-RS-Run':'a7'.repeat(16),'X-RS-Pledge':'none'},
      body:JSON.stringify({state,claim:bluff})});
  const answer = await talk();
  assert.equal(answer.status,200);
  const cue = answer.headers.get('X-RS-Cue');
  assert.match(cue,/^[a-f0-9]{32}$/);
  assert.deepEqual(await answer.json(),ruling);
  const clip = () => mf.dispatchFetch('https://voice.invalid/v1/boss/voice',
    {method:'POST',headers:{...headers,'X-RS-Cue':cue}});
  const sound=await clip();
  assert.equal(sound.status,200);
  assert.deepEqual(new Uint8Array(await sound.arrayBuffer()),new Uint8Array(pcm));
  assert.equal((await clip()).status,404);
  assert.equal((await talk()).status,409);
  assert.equal(modelCalls,1);
  assert.equal(bossClips,1);
  console.log('PASS workerd COM:ON turn, approved actor, single-use cue, one turn per deal. Mock providers.');
  assert.equal((await send(payload(330))).cache,'miss');
  // waitUntil() commits the KV write separately from returning the audio.
  const kv = await mf.getKVNamespace('VOICE_KV');
  const until = performance.now()+10000;
  while((await kv.list()).keys.length<2){
    if (performance.now()>until) throw Error('KV write timed out');
    await new Promise(resolve=>setTimeout(resolve,10));
  }
  assert.equal((await send(payload(330))).cache,'hit');
  const parallel = await Promise.all([send(payload(331)),send(payload(332)),send(payload(333))]);
  assert.deepEqual(parallel.map(r=>r.status).sort(),[200,429,429]);
  assert.equal(calls,2);
  console.log('PASS Local Worker + KV + SQLite DO. No external API or account.');
} finally {
  await mf.dispose();
}
