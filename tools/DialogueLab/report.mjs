// Read local run.mjs output only. Reject incomplete pairs, duplicate samples and
// imbalanced coverage. Summaries are regression checks, never a model score.
import assert from 'node:assert/strict';
import {createReadStream} from 'node:fs';
import {createInterface} from 'node:readline';
import {resolve} from 'node:path';
import {fileURLToPath} from 'node:url';

const policies=['silent','decline','oath','deny','bluff'];
const styles=['ordinary','careful','pocket'];
const zero=()=>({runs:0,deals:0,cleared:0,caught:0,turns:0,watch:0,triggered:0,
  raises:0,paidExtraG:0,pledges:0,kept:0,broken:0,endedBeforeProof:0});
const physics=({proof,pledge,request,accepted,magnitude,...d})=>d;

export function report(rows) {
  const stats=Object.fromEntries(policies.map(mode=>[mode,zero()]));
  const actors=Array.from({length:5},(_,i)=>({act:i+1,turns:0,watch:0,raises:0,kept:0,broken:0}));
  const groups=new Map(), indices=new Set();
  const differences={differentOutcome:0,caughtOnlyAfterDenial:0,clearedOnlyWithBluff:0};
  for (const r of rows) {
    assert.ok(Number.isSafeInteger(r.index) && r.index>=0 && r.index<10000 && r.seed===1+13*r.index);
    assert.ok(policies.includes(r.mode) && styles.includes(r.style));
    assert.ok(Array.isArray(r.deals) && r.deals.length>0 && r.deals.length<=20);
    indices.add(r.index);
    const key=r.style+'/'+r.index;
    if(!groups.has(key))groups.set(key,new Map());
    const group=groups.get(key);
    assert.ok(!group.has(r.mode),'duplicate policy for '+key);
    group.set(r.mode,r);
    const a=stats[r.mode];
    a.runs++;
    a.cleared+=Number(r.won);
    a.caught+=Number(r.deals.at(-1).caught);
    for(const [i,d] of r.deals.entries()){
      const b=actors[Math.floor(i/4)];
      assert.equal(i+1,d.n);
      assert.equal(d.type,i?r.deals[i-1].accepted:'none');
      assert.equal(d.amount,i?r.deals[i-1].magnitude:0);
      if(i<3)assert.equal(d.type,'none');
      a.deals++;
      if(d.request){
        assert.ok(!d.caught && i<19 && !['silent','decline'].includes(r.mode));
        a.turns++;b.turns++;
      } else assert.equal(d.accepted,'none');
      if(d.accepted==='watch_tag'){
        assert.equal(r.mode,'deny');
        a.watch++;b.watch++;
      } else if(d.accepted==='raise_stake'){
        assert.equal(r.mode,'bluff');
        a.raises++;b.raises++;
      } else assert.equal(d.accepted,'none');
      if(d.reused){
        assert.ok(d.watch!=='none' && d.added>=10);
        a.triggered++;
      }
      if(d.type==='raise_stake' && d.outcome==='Success'){
        assert.equal(d.payout,d.promised+d.bonus);
        a.paidExtraG+=d.promised-d.basic;
      }
      if(d.pledge!=='none'){
        assert.ok(r.mode==='oath' && d.request && d.n<19 && d.n%4!==0);
        a.pledges++;
        const next=r.deals[i+1];
        if(next?.request)assert.notEqual(next.proof,'None');
        else {
          assert.ok(next?.caught || !next,'missing verification');
          a.endedBeforeProof++;
        }
      }
      if(d.proof!=='None'){
        assert.ok(i>0 && d.request && r.deals[i-1].pledge!=='none');
        const proof=d.proof.toLowerCase();
        assert.ok(['broken','kept'].includes(proof));
        a[proof]++;b[proof]++;
      }
    }
  }
  assert.ok(indices.size>0,'empty data');
  assert.equal(groups.size,indices.size*styles.length,'missing style');
  for(const [key,g] of groups){
    assert.equal(g.size,policies.length,'incomplete policy set for '+key);
    const silent=g.get('silent');
    assert.deepEqual(g.get('decline'),{...silent,mode:'decline'});
    assert.deepEqual(g.get('oath').deals.map(physics),silent.deals.map(physics));
    const deny=g.get('deny'),bluff=g.get('bluff');
    assert.deepEqual(deny.deals.slice(0,3).map(physics),bluff.deals.slice(0,3).map(physics));
    differences.differentOutcome+=Number(deny.cause!==bluff.cause);
    differences.caughtOnlyAfterDenial+=Number(deny.deals.at(-1).caught&&!bluff.deals.at(-1).caught);
    differences.clearedOnlyWithBluff+=Number(!deny.won&&bluff.won);
  }
  const oath=stats.oath;
  assert.equal(oath.pledges,oath.kept+oath.broken+oath.endedBeforeProof);
  const sum=k=>Object.values(stats).reduce((n,s)=>n+s[k],0);
  return {source:'scripted-local-worker-and-core',seeds:indices.size,styles,matchedGroups:groups.size,
    runs:sum('runs'),deals:sum('deals'),turns:sum('turns'),stats,actors,differences};
}

export async function load(files) {
  const rows=[];
  for(const file of files) {
    const input=createReadStream(file,{encoding:'utf8'});
    for await(const line of createInterface({input,crlfDelay:Infinity})) rows.push(JSON.parse(line));
  }
  return rows;
}
if(process.argv[1] && resolve(process.argv[1])===fileURLToPath(import.meta.url))
  console.log(JSON.stringify(report(await load(process.argv.slice(2))),null,2));
