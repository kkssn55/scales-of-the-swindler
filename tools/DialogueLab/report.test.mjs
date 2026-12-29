import {test} from 'node:test';
import assert from 'node:assert/strict';
import {report} from './report.mjs';

function cases(){
  const rows=[];
  for (const style of ['ordinary','careful','pocket']) {
    for(const mode of ['silent','decline','oath','deny','bluff']){
      const deals=[1,2,3,4].map(n=>({n,request:false,accepted:'none',magnitude:0,type:'none',amount:0,
        proof:'None',pledge:'none',caught:false,payout:220,added:0,outcome:'Success'}));
      if (mode==='oath') {
        Object.assign(deals[0],{request:true,pledge:'conceal'});
        Object.assign(deals[1],{request:true,proof:'Kept'});
      }
      if (mode==='deny') {
        Object.assign(deals[2],{request:true,accepted:'watch_tag',magnitude:1});
        Object.assign(deals[3],{type:'watch_tag',amount:1,watch:'conceal',reused:true,added:10});
      }
      if (mode==='bluff') {
        Object.assign(deals[2],{request:true,accepted:'raise_stake',magnitude:2});
        Object.assign(deals[3],{type:'raise_stake',amount:2,basic:220,promised:264,payout:264,bonus:0});
      }
      rows.push({index:0,seed:1,style,mode,won:false,cause:'stopped',deals});
    }
  }
  return rows;
}

test('separates accepted actions from actually triggered watches and paid bonuses',()=>{
  const rows=cases();
  rows[3].deals.at(-1).reused=false;
  rows[4].deals.at(-1).outcome='Collapse';
  const actual=report(rows);
  assert.equal(actual.runs,15);
  assert.equal(actual.deals,60);
  assert.equal(actual.stats.oath.kept,3);
  assert.equal(actual.stats.deny.watch,3);
  assert.equal(actual.stats.deny.triggered,2);
  assert.equal(actual.stats.bluff.raises,3);
  assert.equal(actual.stats.bluff.paidExtraG,88);
});
test('rejects unmatched campaigns, leaked costs and a missing proof',()=>{
  for (const mutate of [
    a=>a.pop(),a=>a.push(a[0]),a=>a.splice(0,5),
    a=>a[1].deals[1].added++,a=>a[2].deals[1].payout--,
    a=>a[2].deals[1].proof='None',a=>a[4].deals[3].payout++,
  ]) {
    const rows=cases();mutate(rows);
    assert.throws(()=>report(rows));
  }
});
