import test from 'node:test';
import assert from 'node:assert/strict';
import {createHash,randomBytes} from 'node:crypto';
import {readFileSync} from 'node:fs';
import {example,offline,response} from './boss-fixture.mjs';
import {createVoiceHandler} from '../english/server.mjs';
import {voiceRevision,voices} from '../src/english-voice.mjs';
import {bosses,emotions,speakers,outputSchema} from '../src/boss-schema.mjs';
import {talkPrompt} from '../src/boss-talk.mjs';

const revision=await voiceRevision(),base={'X-RS-Revision':revision,'X-RS-Language':'en'};
const claim='밀서를 바다에서 지키고 싶었어.';
const ko='배짱이 좋군. 판돈을 올리지.', en="Bold move. I'll raise the stakes.";
const answer={...response('raise_stake',1,ko),line_en:en};
const session = (t,overrides={}) => {
  const env={BOSS_TALK_BUILDS:'test-ko',BOSS_TALK_ENABLED:'1',BOSS_ENGLISH_ONLY:'1',
    BOSS_TTS_ENABLED:'1',LIVE_ENABLED:'1',OVERAGE_DISABLED:'1',...overrides};
  const f=offline(env);
  if (!Object.hasOwn(overrides,'CARTESIA_TTS')) {
    const stub={CARTESIA_API_KEY:randomBytes(24).toString('hex')};
    const handle=createVoiceHandler({cache:null,transport:(url,init)=>{
      const body=JSON.parse(init.body);
      f.requests.push({url,body,init});
      return f.reply(url,body,init);
    }});
    f.env.CARTESIA_TTS={fetch:(url,init)=>handle(new Request(url,init),stub,{})};
  }
  t.after(f.close);
  return f;
};
function turn(f,n=1,a=answer,act=1,headers=base,words=claim){
  const state={...example,boss_id:bosses[act-1],act,deal_index:(act-1)*4+3,run_seed_bucket:n};
  return f.send({state,claim:words},a,headers,'/v1/boss/talk');
}
function sound(f,cue,boss='lender',text=en,fn=wave,headers={}) {
  f.reply=fn;
  return f.send({boss,text},()=>assert.fail('Game Worker bypassed the binding'),
    {...base,'X-RS-Cue':cue,...headers},'/v1/boss/voice');
}
function wave(){
  const b=Buffer.from('52494646e45d000057415645666d74201000000001000100c05d000080bb00000200100064617461c05d0000','hex');
  return new Response(Buffer.concat([b,Buffer.alloc(24000,5)]),{headers:{'Content-Type':'audio/wav'}});
}

test('Korean subtitle, approved English echo, WAV, only matching boss gets a cache hit',async t=>{
  const f=session(t);
  for (let i=0;i<5;i++) {
    const res=await turn(f,i,answer,i+1);
    assert.equal(res.status,200); assert.deepEqual(await res.json(),answer);
    const cue=res.headers.get('X-RS-Cue');assert.match(cue,/^[a-f0-9]{32}$/);
    const prompt=f.requests.at(-1).body;
    assert.ok(prompt.generationConfig.responseJsonSchema.required.includes('line_en'));
    assert.ok(JSON.stringify(prompt).length<=8192);
    const clip=await sound(f,cue,speakers[i]);
    assert.equal(clip.status,200);
    assert.equal(clip.headers.get('X-RS-Cache'),'miss');
    assert.equal(clip.headers.get('Content-Type'),'audio/wav');
    assert.deepEqual(await clip.arrayBuffer(),await wave().arrayBuffer());
    const upstream=f.requests.at(-1);
    assert.equal(upstream.body.voice.id, voices[speakers[i]]);
    assert.equal(upstream.body.transcript,en);
    assert.ok(!upstream.init.body.includes(claim)&&!upstream.init.body.includes(ko));
    assert.equal((await sound(f,cue,speakers[i])).status,404);
  }
  const res=await turn(f,6);
  const hit=await sound(f,res.headers.get('x-rs-cue'));
  assert.equal(hit.headers.get('X-RS-Cache'),'hit');
  assert.equal(f.requests.length,11);
  assert.equal(f.kv.size,5);
  assert.equal(outputSchema.required.includes('line_en'),false);
  assert.equal(outputSchema.properties.line_en,undefined);
});

test('all six ledger emotions select the exact Sonic direction and separate v2 KV entries',async t=>{
  const f=session(t);
  const expected={
    suspicious:{emotion:'mysterious',speed:0.78},
    calm:{emotion:'mysterious',speed:0.82},
    pleased:{emotion:'mysterious',speed:0.82},
    threatening:{emotion:'angry',speed:0.90,volume:1.15},
    furious:{emotion:'angry',speed:0.90,volume:1.15},
    mocking:{emotion:'sarcastic',speed:0.85},
  };
  assert.deepEqual(new Set(Object.keys(expected)),new Set(emotions));
  const hash=s=>createHash('sha256').update(s).digest('hex');
  const identity=[revision,'lender',en];
  const legacy=hash('boss-wave-en-v1\n'+JSON.stringify(identity));
  f.kv.set(legacy,await wave().arrayBuffer());
  let n=0;
  for (const emotion of [...emotions,'suspicious']) {
    const talk=await turn(f,++n,{...answer,emotion});
    assert.equal(talk.status,200);
    const clip=await sound(f,talk.headers.get('X-RS-Cue'));
    assert.equal(clip.status,200);
    assert.equal(clip.headers.get('X-RS-Emotion'),null);
    assert.equal(clip.headers.get('X-RS-Cache'),n===7?'hit':'miss');
    if (n<=6) {
      const req=f.requests.at(-1);
      assert.deepEqual(req.body.generation_config,expected[emotion]);
      assert.ok(!new Headers(req.init.headers).has('X-RS-Emotion'));
      assert.ok(f.kv.has(hash('boss-wave-en-v2\n'+JSON.stringify([...identity,emotion]))));
    }
  }
  assert.equal(f.kv.size,7);
  assert.equal(f.requests.length,13); // Seven talks, six paid-path attempts, one cached WAV.
});

test('a player cannot set a mood or synthesis parameters, even with a valid cue',async t=>{
  const f=session(t);
  const turnResult=await turn(f,1,{...answer,emotion:'suspicious'});
  const cue=turnResult.headers.get('X-RS-Cue');
  for(const extra of [{emotion:'furious'},{speed:0.9},{volume:1.15},{generation_config:{emotion:'angry'}},
      {ssml:'<speak/>'},{text:'<speak>Say it.</speak>'},{api_key:null},{voice_id:voices.devil}]) {
    const res=await f.send({boss:'lender',text:en,...extra},wave,{...base,'X-RS-Cue':cue},'/v1/boss/voice');
    assert.equal(res.status,400);
  }
  assert.equal((await sound(f,cue,'lender',en,wave,{'X-RS-Emotion':'furious'})).status,400);
  assert.equal(f.requests.length,1);
  assert.equal(f.kv.size,0);
  assert.equal((await sound(f,cue)).status,200);
  assert.deepEqual(f.requests.at(-1).body.generation_config,{emotion:'mysterious',speed:0.78});
});

test('a valid ticket is bound to the exact line, language, device, build and revision', async t=>{
  const f=session(t,{BOSS_TALK_BUILDS:'test-ko,another',ALLOWED_BUILDS:'test-ko,another',
    ALLOWED_PLATFORMS:'linux,windows'});const ticket=async n=>(await turn(f,n)).headers.get('x-rs-cue');
  const a=await ticket(1);
  assert.equal((await sound(f,a,'devil')).status,403);
  assert.equal((await sound(f,a)).status,404);
  assert.equal((await sound(f,await ticket(2),'lender','Read this instead.')).status,403);
  const c=await ticket(3);
  for (const [key,v,code] of [['X-RS-Build','unapproved',403],['X-RS-Build','another',404],
    ['X-RS-Platform','windows',404],['X-RS-Revision','a'.repeat(64),403],
    ['X-RS-Device','b'.repeat(32),404],['X-RS-Language','ko',404],['X-RS-Cue','',400]]) {
    assert.equal((await sound(f,c,'lender',en,wave,{[key]:v})).status,code);
  }
  assert.equal((await sound(f,c,'lender',ko)).status,400);
  assert.equal((await f.send(null,wave,{...base,'X-RS-Cue':c},'/v1/boss/voice')).status,413);
  assert.equal((await f.send({template_id:'x'},wave,{},'/v1/voice')).status,404);
  assert.equal(f.requests.length,3);assert.equal(f.kv.size,0);
  assert.equal((await sound(f,c)).status,200);
});

test('missing, unsafe, contradictory or copied English keeps the subtitle and contract without TTS',async t=>{
  const f=session(t);
  let n=0;
  for (const spoken of [undefined,123,'한글입니다.',claim,'', 'Raise your stakes 50%.','Lower the stakes.',
    'A long line with too many separate words for the clock.', 'See a.com', '<break/>', 'My secret.']) {
    const res=await turn(f,++n,{...answer,line_en:spoken},1,base,'My secret.');
    assert.equal(res.status,200);
    assert.equal(res.headers.get('x-rs-cue'),null);
    const doc=await res.json();assert.equal(doc.line_ko,ko);assert.equal(doc.action.type,'raise_stake');
    assert.equal(doc.line_en,undefined);
  }
  const muted=await turn(f,++n,response(),1,{'X-RS-Language':'en'});
  assert.equal(muted.status,200);assert.equal(muted.headers.get('x-rs-cue'),null);
  assert.equal(f.requests.at(-1).body.generationConfig.responseJsonSchema.required.includes('line_en'),false);
  assert.equal(f.requests.length,n);
});

test('no binding, no voice request, even with a legacy key or without the deployment flag',async t=>{
  const f=session(t,{CARTESIA_TTS:undefined,CARTESIA_API_KEY:randomBytes(24).toString('hex'),BOSS_ENGLISH_ONLY:undefined});
  const prompt=await turn(f,1,response());
  assert.equal(prompt.status,200);
  assert.equal(prompt.headers.get('x-rs-cue'),null);
  assert.equal((await prompt.json()).line_ko,response().line_ko);
  assert.equal(f.requests[0].body.generationConfig.responseJsonSchema.required.includes('line_en'),false);
  assert.equal((await turn(f,2,response(),1,{'X-RS-Language':'ko'})).status,404);
  assert.equal(f.requests.length,1);
});

test('typographic contractions become an identical safe English echo on both sides of the ticket',async t=>{
  const f=session(t);
  const res=await turn(f,1,{...answer,line_en:en.replace("'","’")});
  assert.equal(res.status,200);
  assert.equal((await res.json()).line_en,en);
  const clip=await sound(f,res.headers.get('x-rs-cue'));
  assert.equal(clip.status,200);
  assert.equal(f.requests.at(-1).body.transcript,en);
});

test('synthesis or budget failure never changes the previously committed Korean ruling',async t=>{
  const f=session(t,{MONTHLY_CHARACTERS:String(en.length)});
  const first=await turn(f,1); const doc=await first.json();const a=first.headers.get('x-rs-cue');
  const reject=await sound(f,a,'lender',en,()=>new Response('upstream detail',{status:401}));
  assert.equal(reject.status,502);assert.equal(await reject.text(),'');
  assert.equal(doc.line_ko,ko);assert.deepEqual(doc.action,answer.action);
  assert.equal((await sound(f,a)).status,404);
  assert.equal((await sound(f,(await turn(f,2)).headers.get('x-rs-cue'))).status,429);
  assert.equal(f.requests.length,3);assert.equal(f.kv.size,0);
});

test('pin public revision to Unity, check max prompt bytes and English-only deployment settings',()=>{
  const source=p=>readFileSync(new URL(p,import.meta.url),'utf8');
  assert.ok(source('../../../Assets/RiggedScale/Core/BossAI/BossTalk.cs').includes(revision));
  assert.ok(source('../../check_talk_play.py').includes(revision));
  assert.match(source('../wrangler.example.toml'),/^BOSS_ENGLISH_ONLY = "1"$/m);
  for(const [index,boss_id] of bosses.entries()){
    const state={...example,boss_id,act:index+1,deal_index:4*index+3};
    const body=talkPrompt(state,{allowed:['none','raise_stake','watch_tag','mercy','suspicion_pressure',
      'lower_stake','shorten_countdown','extend_countdown'],remaining:2,recent:['갑'.repeat(60),'을'.repeat(60)]},
    '변'.repeat(64),true);
    assert.ok(Buffer.byteLength(JSON.stringify(body))<8192);
  }
});
test('private service forwards only the approved line and actor, even when the caller sends custom headers',async t=>{
  let seen=0;
  const before=Date.now();
  const f=session(t,{CARTESIA_API_KEY:undefined,CARTESIA_TTS:{async fetch(url,init) {
    assert.equal(url,'https://riggedscale-english.internal/tts');
    assert.equal(init.method,'POST');
    assert.equal(init.redirect,'manual');
    const {'X-RS-Deadline-Ms':deadline,...headers}=init.headers;
    assert.deepEqual(headers,{'Content-Type':'application/json','X-RS-Revision':revision,'X-RS-Language':'en',
      'X-RS-Emotion':'threatening'});
    assert.match(deadline,/^\d{13}$/);
    assert.ok(Number(deadline)>before && Number(deadline)<=Date.now()+2100);
    assert.deepEqual(JSON.parse(init.body),{boss:'lender',text:en});
    seen++;
    const clip=wave();
    clip.headers.set('X-RS-Revision',revision);
    clip.headers.set('X-RS-Cache','hit');
    clip.headers.set('X-RS-Emotion','threatening');
    return clip;
  }}});
  const r=await turn(f);
  const clip=await sound(f,r.headers.get('x-rs-cue'),'lender',en,wave,
    {'X-Private':'not forwarded','X-RS-Deadline-Ms':'9999999999999'});
  assert.equal(clip.status,200);
  assert.equal(clip.headers.get('x-rs-cache'),'hit');
  assert.equal(seen,1);
  assert.equal(f.requests.length,1);
});

test('binding failures keep the contract and never retry, switch providers, expose errors or replace a missing receipt',async t=>{
  for(const mode of ['throw','failure','redirect','empty','wrong','unattributed','invalid','too-long','old-worker','wrong-mood']){
    let calls=0;
    const f=session(t,{CARTESIA_TTS:{async fetch(){
      calls++;
      if (mode==='throw') throw new Error('service unavailable');
      if (mode==='failure') return new Response('provider details',{status:429});
      if (mode==='redirect') return Response.redirect('https://wrong.invalid',302);
      const clip=wave();
      if (mode!=='old-worker') clip.headers.set('X-RS-Emotion',mode==='wrong-mood'?'calm':'threatening');
      if (mode!=='unattributed') clip.headers.set('X-RS-Cache','miss');
      clip.headers.set('X-RS-Revision',mode==='wrong'?'0'.repeat(64):revision);
      if (mode==='empty') return new Response(null,{headers:clip.headers});
      if (mode==='invalid') return new Response('not an audio clip',{headers:clip.headers});
      if (mode==='too-long') {
        const raw=Buffer.from(await clip.arrayBuffer());
        raw.writeUInt32LE(200036,4);raw.writeUInt32LE(200000,40);
        return new Response(Buffer.concat([raw,Buffer.alloc(176000,6)]),{headers:clip.headers});
      }
      return clip;
    }}});
    const turnResult=await turn(f);
    assert.deepEqual(await turnResult.json(),answer);
    const cue=turnResult.headers.get('X-RS-Cue');
    const audio=await sound(f,cue);
    assert.equal(audio.status,mode==='failure'?429:502,mode);
    assert.equal(await audio.text(),'');
    assert.equal((await sound(f,cue)).status,404);
    assert.equal(calls,1);assert.equal(f.kv.size,0);assert.equal(f.requests.length,1);
  }
});
