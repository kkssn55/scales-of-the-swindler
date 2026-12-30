import test from 'node:test';
import assert from 'node:assert/strict';
import {example as state,offline,response,revision,voiceBindings} from './boss-fixture.mjs';
import {talkPrompt} from '../src/boss-talk.mjs';
import {actions,outputSchema} from '../src/boss-schema.mjs';
const setup=(t,options={})=>{
  const f=offline({...voiceBindings,BOSS_TALK_ENABLED:'1',BOSS_TALK_BUILDS:'test-ko',...options});
  t.after(f.close);
  return f;
};
const utterance='배에 실을 나침반이야. 값은 두둑이 쳐 줘.';
const req={'X-RS-Revision':revision};
const turn=(f,n=17,answer=response(),claim=utterance)=>
  f.send({state:{...state,run_seed_bucket:n},claim},answer,req,'/v1/boss/talk');
const clip=(f,cue)=>f.send(null,()=>new Response(new Int16Array(7200).fill(150).buffer,
  {headers:{'Content-Type':'audio/pcm'}}),{...req,'X-RS-Cue':cue},'/v1/boss/voice');

function menu(body) {
  const {action}=body.generationConfig.responseJsonSchema.properties;
  const options = {};
  for(const branch of action.anyOf??[action]) {
    assert.deepEqual(branch.required,['type','magnitude']);
    assert.equal(branch.additionalProperties,false);
    const {type,magnitude}=branch.properties;
    for(const id of type.enum) {
      assert.equal(Object.hasOwn(options,id),false);
      options[id]=[magnitude.minimum,magnitude.maximum];
    }
  }
  return options;
}

test('constrain both fields of the Gemini action to this exact ledger, without contaminating another turn',async t=>{
  const f=setup(t);
  const one={...state,deal_index:1,deals_left_act:3,streak_success:1,tag_uses_act:{magnet:1}};
  const ask=(s,claim)=>f.send({state:s,claim},response('none',0,'아직 자네를 지켜보고 있지.'),req,'/v1/boss/talk');
  assert.equal((await ask(one,utterance)).status,200);
  assert.deepEqual(menu(f.requests[0].body),{none:[0,0]});
  assert.equal((await ask({...state,run_seed_bucket:18},'자성 쓴 적이 없습니다.')).status,200);
  const lie=menu(f.requests[1].body);
  assert.deepEqual(Object.keys(lie).sort(),['lower_stake','none','shorten_countdown','suspicion_pressure','watch_tag']);
  assert.equal((await turn(f,19)).status,200);
  const standard=menu(f.requests[2].body);
  assert.deepEqual(standard.raise_stake,[1,2]);
  assert.deepEqual(standard.shorten_countdown,[1,1]);
  assert.ok(!standard.mercy);
  const permitted={allowed:actions,remaining:1,recent:[]};
  const short=menu(talkPrompt(state,permitted,utterance));
  assert.deepEqual(short.raise_stake,[1,1]);
  assert.deepEqual(short.lower_stake,[1,2]);
  const violation=menu(talkPrompt(state,{...permitted,pledge:{tag:'ice',status:'broken'}},utterance));
  assert.deepEqual(violation,lie);
  assert.deepEqual(outputSchema.properties.action.properties.type.enum,actions);
});

test('the demon also reads the player style and previous offer on typed turns',()=>{
  const s={...state,act:5,boss_id:'demon',deal_index:19};
  const line=(greed,previous)=>talkPrompt({...s,player_style:{greed,caution:.8,variety:.6}},
    {recent:[],allowed:actions,remaining:2,previous},utterance).systemInstruction.parts[0].text;
  assert.match(line(.01,'none'),/신중함이 두드러진다/);
  assert.match(line(.04,'none'),/탐욕이 두드러진다/);
  assert.match(line(.04,'lower_stake'),/방금 유인했다/);
  assert.ok(!line(.04,'none').includes(utterance));
});

test('the reviewed model is pinned server-side and its cost reservation covers the chosen Flash-Lite version',async t=>{
  for (const [model,cost] of [['2.5',3000],['3.1',3000],['3.5',4000]]) {
    const id='gemini-'+model+'-flash-lite';
    const f=setup(t,{BOSS_MODEL:id,BOSS_MONTHLY_MICRO_USD:String(2*cost-1)});
    assert.equal((await turn(f)).status,200);
    assert.equal((await turn(f,18)).status,429);
    assert.equal(f.requests.length,1);
    assert.equal(f.requests[0].url,'https://generativelanguage.googleapis.com/v1beta/models/'+id+':generateContent');
    assert.equal(f.requests[0].body.generationConfig.temperature,model==='2.5'?.72:undefined);
  }
  for (const model of ['gemini-3.5-flash-lite-preview','gemini-9.1-flash-lite','gemini-3.1-flash-lite/']) {
    const f=setup(t,{BOSS_MODEL:model});
    assert.equal((await turn(f)).status,503);
    assert.equal(f.requests.length,0);
  }
});

test('one fewer ledger trip per leg while every decision and audio request is counted exactly once',async t=>{
  const f=setup(t), get=f.env.VOICE_LIMIT.get, ops=[];
  f.env.VOICE_LIMIT.get=k=>({fetch:(url,init)=>{
    ops.push(JSON.parse(init.body).op);
    return get(k).fetch(url,init);
  }});
  const now=Date.now();
  t.mock.method(Date,'now',()=>now);
  for(let i=0;i<10;i++){
    const r=await turn(f,i);
    assert.equal(r.status,200);
    const v=await clip(f,r.headers.get('X-RS-Cue'));
    assert.equal(v.status,200);
    assert.equal(v.headers.get('X-RS-Cache'),i?'hit':'miss');
    assert.deepEqual(ops.splice(0),['boss-reserve','boss-accept','boss-audio',...(!i?['charge']:[])]);
  }
  assert.equal((await turn(f,11)).status,429);
  assert.equal(f.requests.length,11);
  const counts=f.db.prepare("SELECT n FROM usage WHERE k LIKE 'i%' OR k LIKE 'd%'").all();
  assert.deepEqual(counts.map(r=>r.n),[20,20]);
});

test('a model that took most of the deadline cannot leave an expensive TTS request after it',async t=>{
  const now=Date.now();
  let elapsed=0;
  t.mock.method(Date,'now',()=>now+elapsed);
  const f=setup(t);
  const r=await turn(f);
  const cue=r.headers.get('X-RS-Cue');
  elapsed=2501;
  assert.equal((await clip(f,cue)).status,504);
  assert.equal((await clip(f,cue)).status,404);
  assert.equal(f.requests.length,1);
  assert.equal(f.db.prepare("SELECT COUNT(*) AS n FROM usage WHERE k LIKE 'm%'").get().n,0);
  elapsed=3000;
  const second=await turn(f,18);
  f.env.VOICE_KV.get=()=>{elapsed+=2550; return null;};
  assert.equal((await clip(f,second.headers.get('X-RS-Cue'))).status,504);
  assert.equal(f.requests.length,2);
});
