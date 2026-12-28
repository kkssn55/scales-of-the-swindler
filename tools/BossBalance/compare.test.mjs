import test from 'node:test';
import assert from 'node:assert/strict';
import {example} from '../voice-worker/test/boss-fixture.mjs';
import {modes,propose} from './policy.mjs';
import {verify} from './compare.mjs';
import {profiles,report} from './report.mjs';

test('only the modeled pressure decisions change when following the prompt guidance',()=>{
  const repeat={...example,boss_id:'blind_appraiser',act:2,deal_index:6,deals_left_act:2,suspicion:32};
  assert.equal(propose('paced',repeat).type,'watch_tag');
  for (const s of [{...repeat,suspicion:40},{...repeat,last_outcome:'narrow_success'},{...repeat,counter_active:true}]) {
    assert.equal(propose('character',s).type,'watch_tag');
    assert.equal(propose('paced',s).type,'none');
  }
  const demon={...repeat,boss_id:'demon',act:5,deal_index:18,suspicion:76,counter_active:true};
  assert.equal(propose('paced',demon).type,'lower_stake');
  assert.deepEqual(propose('paced',{...demon,player_style:{greed:0,caution:.89,variety:.6}}),
    {type:'raise_stake',magnitude:2});
  assert.equal(propose('paced',{...demon,streak_collapse:2,streak_success:0,last_outcome:'collapse'}).type,'mercy');
  assert.equal(propose('paced',demon,'lower_stake').type,'none');
  assert.equal(propose('paced',repeat,'none',true).type,'none');
  assert.equal(propose('pressure',demon).type,'watch_tag');
  for(const mode of modes)
    for(const deal_index of [1,2,20]) assert.equal(propose(mode,{...example,deal_index}).type,'none');
});

// Minimal synthetic ledger for the aggregation tests. Gameplay evidence comes from compare.mjs.
function row(index, style, mode, win) {
  const deals=Array.from({length:win?20:6},(_,i)=>({
    n:i+1, outcome:'Success', type:'none', amount:0, accepted:'none', magnitude:0, request:mode!=='off',
    watch:'none', reused:false, added:0, start:0, suspicion:0, caught:false, guard:'Safe',
    basic:100, promised:100, bonus:0, payout:100, steps:300, ran:300, rate:i>=16?150:100
  }));
  const books=Array.from({length:win?5:1},(_,i)=>({
    act:i+1, debt:i===4?0:1000, due:100, paid:true
  }));
  return {index,seed:1+13*index,style,mode,unplaced:0,calls:mode==='off'?0:deals.length,limited:0,
    filtered:0,won:win,wins:deals.length,cause:win?'완주':'금괴 부족',deals,books};
}
function trial() {
  return [11,37].flatMap(i=>profiles.flatMap(p=>modes.map(m=>row(i,p,m,(i===11)===(m==='off')))));
}

test('paired results keep reverse flips, actual act denominators and common debt samples',()=>{
  const rows=trial().reverse();
  rows.find(r=>r.style==='ordinary' && r.mode==='paced' && r.index===11).books[0].debt=1050;
  const summary=report(rows);
  const a=summary.profiles.ordinary.paced;
  assert.deepEqual(summary.indices,[11,37]);
  assert.deepEqual([a.runs,a.clears,a.gained,a.lost],[2,1,1,1]);
  assert.deepEqual([a.acts[0].common,a.acts[0].commonDebtDelta],[2,50]);
  assert.deepEqual([a.acts[1].entered,a.acts[1].played,a.acts[1].settled,a.acts[1].common],[2,6,1,0]);
  assert.equal(a.rounds[19].played,1);
});

test('a partial output, duplicate seed or mismatched tutorial cannot become a report',()=>{
  const rows=trial();
  assert.throws(()=>report([]),/Empty/);
  assert.throws(()=>report(rows.slice(1)),/Incomplete/);
  assert.throws(()=>report([...rows,rows[0]]),/Duplicate/);
  rows[0].deals[2].payout++;
  assert.throws(()=>report(rows),/Unpaired/);
});

test('the offline comparison stops on wrong rewards, pressure or countdown length',()=>{
  const baseline=row(1,'careful','off',true);
  verify(baseline,new Map());
  for(const change of [{payout:120},{rate:195},{steps:270},{ran:299},{watch:'ice'}]){
    const run=structuredClone(baseline);
    Object.assign(run.deals[19],change);
    assert.throws(()=>verify(run,new Map()));
  }
});
