import test from 'node:test';
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {offline,revision,candidate,response,example,voiceBindings,defaultHeaders} from './boss-fixture.mjs';
import {modelReceipt,reviewFor} from '../src/review.mjs';

const text='이건 짐칸에 쓸 나침반이야. 내 배까지 걸지.';
const headers={'X-RS-Revision':revision};
const sha=v=>createHash('sha256').update(v).digest('hex');
const model='gemini-3.1-flash-lite';
const sample={...candidate(response()),responseId:'not-for-logs',modelVersion:model+'-001',
  usageMetadata:{promptTokenCount:1200,candidatesTokenCount:58,totalTokenCount:1260}};
const setup=(t,options={})=>{
  const f=offline({...voiceBindings,BOSS_MODEL:model,BOSS_TALK_ENABLED:'1',BOSS_TALK_BUILDS:'test-ko',
    BOSS_PROOF_BUILD:'test-ko',...options});
  const logs=[];
  t.mock.method(console,'log',(...messages)=>logs.push(...messages));
  t.after(f.close);
  return {...f,logs};
};
const turn=(f,n=17,answer=sample)=>f.send({state:{...example,run_seed_bucket:n},claim:text},
  ()=>answer instanceof Response ? answer : Response.json(answer),headers,'/v1/boss/talk');
const pcm=new Int16Array(7200).fill(180).buffer;
const voice=(f,cue,status=200)=>f.send(null,()=>new Response(pcm.slice(0),{status,headers:{'Content-Type':'audio/pcm'}}),
  {...headers,'X-RS-Cue':cue},'/v1/boss/voice');

test('one opt-in build, separate private receipts, no reusable identifiers or dialogue in diagnostics',async t=>{
  const f=setup(t);
  for (let i=0;i<2;i++) {
    const res=await turn(f,17+i);
    assert.equal(res.status,200);
    const cue=res.headers.get('X-RS-Cue');
    const json=await res.json();
    const link=sha('comon-review-v1\n'+cue).slice(0,32);
    const line=sha('comon-line-v1\n'+cue+'\n'+json.line_ko);
    assert.ok(!JSON.stringify(json).includes(link));
    const audio=await voice(f,cue);
    assert.equal(audio.status,200);
    const data=Buffer.from(await audio.arrayBuffer());
    assert.deepEqual(f.logs.slice(i*2),[
      ['RS-REVIEW',1,'fixture','turn',link,model,'loan_shark',3,'raise_stake',1,revision,line].join('|'),
      ['RS-REVIEW',1,'fixture','voice',link,'sonic-3','lender',i===0?'miss':'hit',7200,revision,line,sha(data)].join('|')
    ]);
    for(const secret of [cue,json.line_ko,text,sample.responseId,'no-network',defaultHeaders['X-RS-Device'],
        defaultHeaders['CF-Connecting-IP'],'test-ko','voice_id','00000000-0000'])
      assert.equal(f.logs.join('\n').includes(secret),false);
  }
  assert.notEqual(f.logs[0].split('|')[4],f.logs[2].split('|')[4]);
  assert.equal(f.requests.length,3);
});

test('the normal build never emits receipts, even with a full response',async t=>{
  const f=setup(t,{BOSS_PROOF_BUILD:'other'});
  const res=await turn(f);
  assert.equal((await voice(f,res.headers.get('X-RS-Cue'))).status,200);
  assert.deepEqual(f.logs,[]);
  assert.equal(reviewFor({},new Request('https://game.invalid'),{},fetch),null);
});

test('no match on a different model, missing ID or incomplete usage; a missing receipt cannot block play',async t=>{
  for(const overrides of [{modelVersion:'gemini-3.5-flash-lite'},{modelVersion:model+'-preview'},{responseId:''},
    {usageMetadata:undefined},{usageMetadata:{promptTokenCount:1200,candidatesTokenCount:58,totalTokenCount:1200}}]){
    const info={};
    modelReceipt(info,{...sample,...overrides},model);
    assert.equal(info.identified,false);
  }
  const f=setup(t);
  assert.equal((await turn(f,17,candidate(response()))).status,200);
  assert.deepEqual(f.logs,['RS-REVIEW|1|fixture|issue|missing-model-receipt']);
});

test('only the upstream status is reported, never a billing guess, transcript or upstream error body',async t=>{
  const f=setup(t);
  const denied=await turn(f,1,new Response('secret provider body',{status:429}));
  assert.equal(denied.status,502);
  assert.equal(await denied.text(),'');
  assert.deepEqual(f.logs,['RS-REVIEW|1|fixture|issue|model|429']);
  const approved=await turn(f,2);
  assert.equal((await voice(f,approved.headers.get('X-RS-Cue'),403)).status,502);
  assert.equal(f.logs[2],'RS-REVIEW|1|fixture|issue|synthesis|403');
});
