// Local workerd with real SQLite Durable Object + KV. No credentials or external calls.
import assert from 'node:assert/strict';
import {createRequire} from 'node:module';
import {randomBytes} from 'node:crypto';
import {readdirSync} from 'node:fs';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {bosses, speakers} from '../src/boss-schema.mjs';
import {voiceRevision, voices} from '../src/english-voice.mjs';
import {candidate, example, fixtureBindings, defaultHeaders, response} from './boss-fixture.mjs';

const {Miniflare,Response:LocalResponse}=createRequire(import.meta.url)('miniflare');
const root=fileURLToPath(new URL('../src/',import.meta.url));
const revision=await voiceRevision(), build='private-en';
const headers={...defaultHeaders,'X-RS-Build':build,'X-RS-Language':'en','X-RS-Revision':revision};
const line_en="Bold move. I'll raise the stakes.";
const ruling={...response('raise_stake',1,'배짱이 좋군. 판돈을 올리지.'),line_en};
const claim='밀서를 바다에서 지키고 싶었어.';
const wav=Buffer.concat([Buffer.from('52494646e45d000057415645666d74201000000001000100c05d000080bb00000200100064617461c05d0000','hex'),Buffer.alloc(24000,5)]);
let act=0, models=0, clips=0;
const canary=randomBytes(24).toString('hex');
const game={
  name:'game',modulesRoot:root,serviceBindings:{CARTESIA_TTS:'voice'},
  modules:['index.mjs',...readdirSync(root).filter(n=>n.endsWith('.mjs')&&n!=='index.mjs')]
    .map(name=>({type:'ESModule',path:join(root,name)})),
  compatibilityDate:'2026-01-01',kvNamespaces:['VOICE_KV'],
  durableObjects:{VOICE_LIMIT:{className:'VoiceLimit',useSQLite:true}},
  bindings:{...fixtureBindings,BOSS_ENGLISH_ONLY:'1',ALLOWED_BUILDS:build,BOSS_TALK_BUILDS:build,
    BOSS_TALK_ENABLED:'1',BOSS_TTS_ENABLED:'1',LIVE_ENABLED:'1',OVERAGE_DISABLED:'1'},
  outboundService:async req=>{
    const body=await req.json();
    if(new URL(req.url).hostname==='generativelanguage.googleapis.com'){
      assert.equal(JSON.parse(body.contents[0].parts[0].text).state.act,act);
      assert.ok(body.generationConfig.responseJsonSchema.required.includes('line_en'));
      models++;
      return new LocalResponse(JSON.stringify(candidate(ruling)),{headers:{'Content-Type':'application/json'}});
    }
    throw Error('Unexpected game egress');
  },
};
assert.equal(game.bindings.CARTESIA_API_KEY,undefined);
const voice={
  name:'voice',modulesRoot:join(root,'..'),
  modules:['english/server.mjs','src/english-voice.mjs']
    .map(name=>({type:'ESModule',path:join(root,'..',name)})),
  compatibilityDate:'2026-01-01',
  bindings:{CARTESIA_API_KEY:canary},
  ratelimits:{TTS_LIMIT:{namespace_id:'37016',simple:{limit:12,period:60}}},
  outboundService:async req=>{
    const body=await req.json();
    assert.ok(req.headers.get('Authorization')==='Bearer '+canary);
    assert.equal(req.url,'https://api.cartesia.ai/tts/bytes');
    assert.equal(req.headers.get('Cartesia-Version'),'2026-08-14');
    assert.deepEqual(body,{model_id:'sonic-3.6',language:'en',transcript:line_en,voice:{id:voices[speakers[act-1]]},
      output_format:{container:'wav',encoding:'pcm_s16le',sample_rate:24000}});
    clips++;
    return new LocalResponse(wav,{headers:{'Content-Type':'audio/wav'}});
  },
};
const mf=new Miniflare({
  host:'127.0.0.1',port:0,cf:false,liveReload:false,workers:[game,voice],
});
function send(path,body,extra={}) {
  return mf.dispatchFetch('https://private.invalid/v1/boss/'+path,{
    method:'POST',headers:{...headers,...extra},body:JSON.stringify(body)});
}
async function exchange(n) {
  act=n>=6?1:n;
  const boss=speakers[act-1];
  const state={...example,act,boss_id:bosses[act-1],deal_index:4*act-1,run_seed_bucket:n};
  const talk=await send('talk',{state,claim},{'X-RS-Run':randomBytes(16).toString('hex'),'X-RS-Pledge':'none'});
  assert.equal(talk.status,200);
  assert.deepEqual(await talk.json(),ruling);
  const token={'X-RS-Cue':talk.headers.get('X-RS-Cue')};
  assert.match(token['X-RS-Cue'],/^[a-f0-9]{32}$/);
  const body={boss,text:line_en};
  const audio=await send('voice',body,token);
  assert.equal(audio.status,200);
  assert.equal(audio.headers.get('Content-Type'),'audio/wav');
  assert.equal(audio.headers.get('X-RS-Revision'),revision);
  assert.equal(audio.headers.get('X-RS-Cache'),n>=6?'hit':'miss');
  assert.deepEqual(Buffer.from(await audio.arrayBuffer()),wav);
  if(n===1) assert.equal((await send('voice',body,token)).status,404);
}
try {
  await mf.ready;
  for(let n=1;n<=5;n++) await exchange(n);
  const kv=await mf.getKVNamespace('VOICE_KV','game');
  const deadline=performance.now()+5000;
  while((await kv.list()).keys.length!==5) {
    if(performance.now()>deadline) throw Error('Expected five distinct English audio entries');
    await new Promise(resolve=>setTimeout(resolve,25));
  }
  await exchange(6);
  // Losing the outer KV cache must not let the edge cache count as fresh evidence.
  for (const key of (await kv.list()).keys) await kv.delete(key.name);
  await exchange(7);
  assert.equal(models,7);
  assert.equal(clips,5);
  console.log('PASS Private Worker binding, five voices, bilingual rulings, single-use ticket, WAV, KV and edge replay. Mock providers.');
} finally { await mf.dispose(); }
