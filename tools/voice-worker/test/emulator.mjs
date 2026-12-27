// Optional integration check with the local workerd runtime. All outbound traffic goes to this in-process stub.
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';
import assert from 'node:assert/strict';
import { assemble, configure } from '../src/index.mjs';
import spec from '../src/reactions.generated.mjs';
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
let calls = 0;
const mf = new Miniflare({
  host:'127.0.0.1', port:0, cf:false, liveReload:false,
  modulesRoot:files,
  modules:['index.mjs','budget.mjs','reactions.generated.mjs','boss-ledger.mjs','boss-model.mjs','boss-schema.mjs'].map(name => ({
    type:'ESModule', path:join(files, name)
  })),
  compatibilityDate:'2026-01-01',
  kvNamespaces:['VOICE_KV'],
  durableObjects:{ VOICE_LIMIT:{className:'VoiceLimit',useSQLite:true} },
  bindings:{
    LIVE_ENABLED:'1', OVERAGE_DISABLED:'1', MONTHLY_CHARACTERS:String(chars*2),
    ALLOWED_BUILDS:'local', ALLOWED_PLATFORMS:'linux', VOICE_PROFILE:provider, CARTESIA_API_KEY:'local-placeholder',
  },
  outboundService: async req => {
    assert.equal(req.url,'https://api.cartesia.ai/tts/bytes');
    const b = await req.json();
    assert(b.transcript.includes('골드'));
    calls++;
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
  assert.equal((await send(payload(330))).cache,'miss');
  // waitUntil() commits the KV write separately from returning the audio.
  const kv = await mf.getKVNamespace('VOICE_KV');
  const until = performance.now()+10000;
  while(!(await kv.list()).keys.length){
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
