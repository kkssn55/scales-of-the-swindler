// Read completed paired trials only. Never interpret a missing act as a zero debt or a win.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {gunzipSync} from 'node:zlib';
import {resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {modes} from './policy.mjs';
import {actions} from '../voice-worker/src/boss-schema.mjs';

export const profiles = ['ordinary','careful','pocket'];
const count = (list, fn) => list.filter(fn).length;
const sum = (list, fn) => list.reduce((n,x)=>n+fn(x),0);
const range = (n, fn) => Array.from({length:n},(_,i)=>fn(i));

function checkRow(r) {
  assert.ok(Number.isInteger(r.index) && r.index>=0 && r.index<10000000 && r.seed===1+13*r.index);
  assert.ok(profiles.includes(r.style) && modes.includes(r.mode));
  assert.ok(r.unplaced===0 && r.deals.length>=1 && r.deals.length<=20);
  assert.equal(r.calls,count(r.deals,d=>d.request));
  assert.equal(r.wins,count(r.deals,d=>d.outcome==='Success'));
  for (const value of [r.filtered,r.limited]) assert.ok(Number.isInteger(value) && value>=0 && value<=r.calls);
  r.deals.forEach((d,i)=>{
    assert.ok(d.n===i+1 && actions.includes(d.type) && actions.includes(d.accepted));
    assert.equal(d.type,i ? r.deals[i-1].accepted : 'none');
    assert.equal(d.amount,i ? r.deals[i-1].magnitude : 0);
    if (i<3 || r.mode==='off') assert.equal(d.type,'none');
    if (r.mode==='off') assert.ok(!d.request && d.accepted==='none');
  });
  r.books.forEach((book,i)=>{
    assert.equal(book.act,i+1);
    assert.ok(r.deals.length>=4*book.act && Number.isInteger(book.debt) && book.debt>=0);
  });
  assert.equal(r.won,r.books.some(b=>b.act===5 && b.paid));
}

function summarize(rows, off) {
  const deals=rows.flatMap(r=>r.deals);
  const books=rows.flatMap(r=>r.books);
  return {
    runs:rows.length, clears:count(rows,r=>r.won),
    gained:count(rows,(r,i)=>r.won && !off[i].won), lost:count(rows,(r,i)=>!r.won && off[i].won),
    causes:Object.fromEntries([...new Set(rows.map(r=>r.cause))].sort().map(k=>[k,count(rows,r=>r.cause===k)])),
    calls:sum(rows,r=>r.calls), fileOnly:sum(rows,r=>r.filtered), capped:sum(rows,r=>r.limited),
    deals:deals.length, successes:sum(rows,r=>r.wins), effects:count(deals,d=>d.type!=='none'||d.watch!=='none'),
    actions:Object.fromEntries(actions.map(a=>[a,count(deals,d=>d.type===a)])),
    guarded:count(deals,d=>d.guard==='Safe'), parries:count(deals,d=>d.guard==='Counter'),
    watchedAgain:count(deals,d=>d.reused), bonusG:sum(deals,d=>d.bonus),
    changedPayoutG:sum(deals,d=>d.outcome==='Success' ? d.promised-d.basic : 0),
    rounds:range(20,i=>{
      const slice=deals.filter(d=>d.n===i+1);
      return {n:i+1,played:slice.length,success:count(slice,d=>d.outcome==='Success')};
    }),
    acts:range(5,i=>{
      const slice=deals.filter(d=>d.n>4*i && d.n<=4*(i+1));
      const ledger=books.filter(b=>b.act===i+1);
      // Report the unconditional sample size AND a same-index comparison among common survivors.
      const pairs=rows.map((r,j)=>[r.books[i],off[j].books[i]]).filter(([a,b])=>a && b);
      return {act:i+1,entered:count(slice,d=>d.n===4*i+1),played:slice.length,
        success:count(slice,d=>d.outcome==='Success'),caught:count(slice,d=>d.caught),
        settled:ledger.length,paid:count(ledger,b=>b.paid),totalDue:sum(ledger,b=>b.due),
        totalDebt:sum(ledger,b=>b.debt),common:pairs.length,
        commonDebtDelta:sum(pairs,([a,b])=>a.debt-b.debt)};
    })
  };
}

export function report(rows) {
  const seeds=new Map();
  for (const r of rows) {
    checkRow(r);
    if (!seeds.has(r.index)) seeds.set(r.index,new Map());
    const key=r.style+'-'+r.mode, seed=seeds.get(r.index);
    assert.ok(!seed.has(key),'Duplicate run '+r.index+' '+key);
    seed.set(key,r);
  }
  assert.ok(seeds.size,'Empty trial');
  for (const [index,seed] of seeds)
    assert.equal(seed.size,profiles.length*modes.length,'Incomplete pairs at index '+index);
  const indices=[...seeds.keys()].sort((a,b)=>a-b);
  const result={source:'offline_policy_simulation', externalCalls:0, runs:rows.length,indices,profiles:{}};
  for (const style of profiles) {
    const group=mode=>indices.map(i=>seeds.get(i).get(style+'-'+mode));
    const off=group('off');
    const prefix=r=>r.deals.slice(0,3).map(({request,accepted,magnitude,...d})=>d);
    result.profiles[style]={};
    for (const mode of modes) {
      const batch=group(mode);
      batch.forEach((r,i)=>assert.deepEqual(prefix(r),prefix(off[i]),'Unpaired opening at '+r.index+' '+style+' '+mode));
      result.profiles[style][mode]=summarize(batch,off);
    }
  }
  return result;
}

export function readRows(paths) {
  return paths.flatMap(path=>{
    const raw=readFileSync(path);
    const data=(path.endsWith('.gz') ? gunzipSync(raw) : raw).toString('utf8').trim();
    assert.ok(data,'Empty input '+path);
    return data.split(/\r?\n/).map(line=>JSON.parse(line));
  });
}
if (process.argv[1] && resolve(process.argv[1])===fileURLToPath(import.meta.url)) {
  const paths=process.argv.slice(2);
  if (!paths.length) throw Error('Usage: node report.mjs <run.jsonl[.gz]> [...]');
  console.log(JSON.stringify(report(readRows(paths)),null,2));
}
