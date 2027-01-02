// Isolated workerd. All egress is intercepted. Does not read an account or a real key.
import {Miniflare,Response as Local} from 'miniflare';
import {randomBytes} from 'node:crypto';
import {mkdtempSync,readFileSync,rmSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {fileURLToPath} from 'node:url';
import {join} from 'node:path';
import {setTimeout as wait} from 'node:timers/promises';
import assert from 'node:assert/strict';
import {voiceRevision} from '../src/english-voice.mjs';

const revision=await voiceRevision();

const args=process.argv.slice(2);
const idle=args.includes('--idle-15m');
const bundle=args.find(a=>a!=='--idle-15m');
const root=fileURLToPath(new URL('../',import.meta.url));
const source=bundle ? {modules:true,script:readFileSync(bundle,'utf8')} : {
  modulesRoot:root, modules:['english/server.mjs','src/english-voice.mjs']
    .map(n=>({type:'ESModule',path:join(root,n)})),
};
const clip=Buffer.concat([Buffer.from('52494646e45d000057415645666d74201000000001000100c05d000080bb00000200100064617461c05d0000','hex'),Buffer.alloc(24000,5)]);
const cache=mkdtempSync(join(tmpdir(),'rs-private-cache-'));
let calls=0;
const token=randomBytes(24).toString('hex');
const options={host:'127.0.0.1',port:0,cf:false,liveReload:false,cachePersist:cache,
  compatibilityDate:'2026-01-01',...source,bindings:{CARTESIA_API_KEY:token},
  ratelimits:{TTS_LIMIT:{namespace_id:'37016',simple:{limit:12,period:60}}},
  outboundService:async req=>{
    assert.ok(req.headers.get('Authorization')==='Bearer '+token);
    assert.equal(req.url,'https://api.cartesia.ai/tts/bytes');
    const data=await req.json();
    assert.deepEqual(data.generation_config,{emotion:'mysterious',speed:0.78});
    assert.equal(data.language,'en');
    assert.equal(data.model_id,'sonic-3.6');
    assert.equal(data.voice.id,'b24f41fd-00a3-4cd8-992a-a0c9f13f3ef1');
    calls++;
    return new Local(clip,{headers:{'Content-Type':'audio/wav'}});
  },
};

let worker;
async function request(name,status,text='Every coin counts.') {
  const before=performance.now();
  const res=await worker.dispatchFetch('https://riggedscale-english.internal/tts',{
    method:'POST',headers:{'Content-Type':'application/json','X-RS-Revision':revision,
      'X-RS-Language':'en','X-RS-Emotion':'suspicious','X-RS-Deadline-Ms':String(Date.now()+2100)},
    body:JSON.stringify({boss:'lender',text}),
  });
  const body=Buffer.from(await res.arrayBuffer());
  assert.equal(res.status,200);
  assert.equal(res.headers.get('X-RS-Emotion'),'suspicious');
  assert.equal(res.headers.get('X-RS-Cache'),status);
  assert.deepEqual(body,clip);
  console.log(name,status,(performance.now()-before).toFixed(1),'ms locally with a simulated provider');
}
try {
  worker=new Miniflare(options);
  await worker.ready;
  await request('First request','miss');
  // Wait for waitUntil(cache.put) without sending probes or keep-alives.
  await wait(idle ? 910000 : 150);
  await request(idle ? 'After 15m10s without traffic' : 'Repeat','hit');
  await worker.dispose();
  worker=new Miniflare(options);
  await worker.ready;
  await request('New runtime','hit');
  await request('New line','miss','Your gold is light.');
  assert.equal(calls,2);
  console.log('PASS first request, cache, restart and a fresh line. No external calls.');
} finally {
  await worker?.dispose();
  rmSync(cache,{recursive:true,force:true});
}
