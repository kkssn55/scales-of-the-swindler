// Optional local workerd integration. Both external hosts are intercepted. No paid calls or deployment.
import {createRequire} from 'node:module';
import {fileURLToPath} from 'node:url';
import {readdirSync} from 'node:fs';
import {join} from 'node:path';
import assert from 'node:assert/strict';
import {example, response, candidate, fixtureBindings, voiceBindings, revision, defaultHeaders} from './boss-fixture.mjs';
const {Miniflare, Response: LocalResponse} = createRequire(import.meta.url)('miniflare');
const root=fileURLToPath(new URL('../src/',import.meta.url));
const seen=[];
const mf=new Miniflare({
  host:'127.0.0.1', port:0, cf:false, liveReload:false, modulesRoot:root,
  modules:['index.mjs',...readdirSync(root).filter(n=>n.endsWith('.mjs') && n!=='index.mjs')]
    .map(name=>({type:'ESModule',path:join(root,name)})),
  compatibilityDate:'2026-01-01',
  kvNamespaces:['VOICE_KV'],
  durableObjects:{VOICE_LIMIT:{className:'VoiceLimit',useSQLite:true}},
  bindings:{...fixtureBindings,...voiceBindings,BOSS_DAILY_CALLS:'4'},
  outboundService:async req=>{
    const host=new URL(req.url).hostname;
    seen.push(host);
    const body=await req.json();
    if(host==='generativelanguage.googleapis.com'){
      assert.equal(body.generationConfig.responseMimeType,'application/json');
      const state=JSON.parse(body.contents[0].parts[0].text).state;
      if(state.run_seed_bucket===19) return new LocalResponse('private failure',{status:429});
      const proposed=state.run_seed_bucket===18?response('raise_stake',2,'잘못된 숫자 9876골드.'):response();
      return new LocalResponse(JSON.stringify(candidate(proposed)),{headers:{'Content-Type':'application/json'}});
    }
    assert.equal(host,'api.cartesia.ai');
    assert.equal(body.transcript,response().line_ko);
    return new LocalResponse(new Int16Array(7200).fill(110).buffer,{headers:{'Content-Type':'audio/pcm'}});
  },
});
async function send(state, cue) {
  const res=await mf.dispatchFetch('https://private.invalid/v1/boss'+(cue?'/voice':''), {
    method:'POST',headers:{...defaultHeaders,'X-RS-Revision':revision,...(cue?{'X-RS-Cue':cue}:{})},
    body:cue?null:JSON.stringify(state),
  });
  const data=await res.arrayBuffer();
  console.log('workerd',cue?'audio':'state',res.status,res.headers.get('X-RS-Cache') ||
    res.headers.get('X-RS-Fallback')||'-',data.byteLength);
  return {status:res.status, cue:res.headers.get('X-RS-Cue'),data, cache:res.headers.get('X-RS-Cache'),
    result:!cue&&res.ok?JSON.parse(new TextDecoder().decode(data)):null};
}
try {
  await mf.ready;
  assert.equal((await send({...example,user_text:'blocked'})).status,400);
  const first=await send(example);
  assert.equal(first.status,200);
  assert.deepEqual(first.result,response());
  assert.ok(first.cue);
  const audio=await send(null,first.cue);
  assert.equal(audio.cache,'miss');
  assert.equal(audio.data.byteLength,14400);
  assert.equal((await send(null,first.cue)).status,404);
  const kv=await mf.getKVNamespace('VOICE_KV');
  const deadline=performance.now()+10000;
  while(!(await kv.list()).keys.length) {
    if(performance.now()>deadline) throw Error('Cache not written');
    await new Promise(resolve=>setTimeout(resolve,20));
  }
  assert.equal((await send(example)).status,409);
  const again=await send({...example,run_seed_bucket:16});
  assert.equal((await send(null,again.cue)).cache,'hit');
  const badLine=await send({...example,run_seed_bucket:18});
  assert.equal(badLine.result.line_ko,'');
  assert.equal(badLine.cue,null);
  assert.deepEqual(badLine.result.action,{type:'raise_stake',magnitude:2});
  const outage=await send({...example,run_seed_bucket:19});
  assert.equal(outage.status,502);
  assert.equal(outage.data.byteLength,0);
  assert.equal((await send({...example,run_seed_bucket:20})).status,429);
  assert.equal(seen.filter(x=>x==='generativelanguage.googleapis.com').length,4);
  assert.equal(seen.filter(x=>x==='api.cartesia.ai').length,1);
  console.log('PASS workerd + SQLite DO + KV. Mocked model and TTS. External calls 0.');
} finally { await mf.dispose(); }
