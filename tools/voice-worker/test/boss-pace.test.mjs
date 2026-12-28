import test from 'node:test';
import assert from 'node:assert/strict';
import {canPress, prompt} from '../src/boss-model.mjs';
import {actions} from '../src/boss-schema.mjs';
import {example, offline, response} from './boss-fixture.mjs';

const free = {...example, suspicion:39};
const session = {recent:[],previous:'none',watch:false,allowed:actions,remaining:2};
const instruction = (state, last=session) => prompt(state,last).systemInstruction.parts[0].text;

test('pressure guidance protects a narrow win, unsettled act and a player already under scrutiny',()=>{
  assert.ok(canPress(free,session));
  for (const changes of [{streak_success:1},{last_outcome:'collapse'},{last_outcome:'narrow_success'},
    {suspicion:40},{counter_active:true},{deals_left_act:0}]) {
    const s = {...free,...changes};
    assert.equal(canPress(s,session),false);
    assert.match(instruction(s),/말로만/);
  }
  for (const changes of [{previous:'suspicion_pressure'},{watch:true}])
    assert.equal(canPress(free,{...session,...changes}),false);
  assert.match(instruction({...free,streak_collapse:2,streak_success:0,last_outcome:'collapse'}),/mercy를 우선/);
  assert.doesNotMatch(instruction({...free,streak_collapse:2},
    {...session,allowed:['none']}),/mercy를 우선/);
  assert.match(instruction({...free,deals_left_act:0}),/막의 끝/);
  assert.doesNotMatch(instruction({...free,deal_index:20,deals_left_act:0}),/막의 끝/);
});

test('pressure advice follows an actual watch for the act, without silently vetoing valid proposals',async t=>{
  const w=offline();
  t.after(()=>w.close());
  const ask=async (deal_index,type)=>{
    const s={...free,boss_id:'blind_appraiser',deal_index,act:2,deals_left_act:8-deal_index};
    const r=await w.send(s,response(type,type==='none'?0:1,'울림이 달라졌군.'));
    assert.equal(r.status,200);
    assert.equal((await r.json()).action.type,type);
    const request=w.requests.at(-1).body;
    assert.deepEqual(JSON.parse(request.contents[0].parts[0].text).state,s);
    return request.systemInstruction.parts[0].text;
  };
  assert.doesNotMatch(await ask(5,'watch_tag'),/말로만/);
  assert.match(await ask(6,'none'),/말로만/);
  assert.match(await ask(7,'suspicion_pressure'),/말로만/);
});
