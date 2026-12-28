// Node 24. Always in memory, with an injected response from policy.mjs. No keys or live option.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {createInterface} from 'node:readline';
import {fileURLToPath} from 'node:url';
import {resolve} from 'node:path';
import {offline, response} from '../voice-worker/test/boss-fixture.mjs';
import {fileLines} from '../voice-worker/simulate-boss.mjs';
import {readState, speakers} from '../voice-worker/src/boss-schema.mjs';
import {modes, propose} from './policy.mjs';

const table = fileLines();
const assembly = fileURLToPath(new URL('./bin/Release/net8.0/BossBalance.dll', import.meta.url));

export function verify(run, replies) {
  const deals = run.deals;
  assert.ok(deals.length > 0 && deals.length <= 20);
  assert.equal(run.wins, deals.filter(d=>d.outcome==='Success').length);
  assert.equal(run.won, run.books.some(b=>b.act===5 && b.paid));
  assert.equal(run.unplaced, 0, 'Bot purchase / bag plan diverged from the core');
  let raised = 0, watched = 'none';
  const once = new Set();
  for (const [i,d] of deals.entries()) {
    assert.equal(d.n, i+1);
    if (i % 4 === 0) { raised = 0; watched = 'none'; }
    assert.equal(d.type, i ? deals[i-1].accepted : 'none');
    assert.equal(d.amount, i ? deals[i-1].magnitude : 0);
    if (i < 3) assert.equal(d.type, 'none');
    if (d.type === 'raise_stake') raised += d.amount;
    assert.ok(raised <= 3);
    if (d.type === 'watch_tag') {
      assert.equal(watched, 'none');
      watched = replies.get(i).tag;
      assert.notEqual(watched, 'none');
    }
    assert.equal(d.watch, watched);
    if (d.reused) {
      assert.notEqual(watched,'none');
      assert.ok(d.added>=10);
    }
    assert.equal(d.rate,d.type==='suspicion_pressure' ? (d.n>16 ? 180 : 130) : (d.n>16 ? 150 : 100));
    assert.equal(d.suspicion, Math.min(100,d.start+d.added));
    assert.equal(d.caught,d.suspicion===100);
    if (d.caught) assert.equal(d.request,false);
    if (['shorten_countdown','extend_countdown','mercy'].includes(d.type)) {
      assert.ok(!once.has(d.type));
      if (d.type==='mercy') assert.ok(replies.get(i).collapses>=2);
      once.add(d.type);
    }
    assert.equal(d.steps, d.type==='shorten_countdown' ? 270 : d.type==='extend_countdown' ? 330 : 300);
    const pct = d.type==='extend_countdown' ? 95 : d.type==='raise_stake' ? 100+10*d.amount :
      d.type==='lower_stake' ? 100-10*d.amount : 100;
    assert.equal(d.promised, Math.ceil(d.basic*pct/100));
    if (d.outcome==='Success') {
      assert.equal(d.ran, d.steps);
      assert.ok([0,10,30].includes(d.bonus));
      assert.equal(d.payout, d.promised + d.bonus);
    }
    assert.equal(d.request, replies.has(i+1));
    if (d.request) {
      const reply = replies.get(i+1);
      assert.equal(d.accepted, reply.action.type);
      assert.equal(d.magnitude, reply.action.magnitude);
      assert.equal(d.suspicion, reply.suspicion);
    }
  }
}

// A fresh in-memory ledger belongs to one run. It persists through all 20 deals.
async function simulate(proc, lines, index, style, mode) {
  const worker = mode==='off' ? null : offline();
  const replies = new Map();
  try {
    proc.stdin.write([worker ? 'on' : 'off',style,index].join(' ')+'\n');
    let previous = 'none', watch = false;
    while (true) {
      const {done,value:line} = await lines.next();
      if (done) throw Error('Balance player closed early.');
      if (line.startsWith('RESULT ')) {
        const run = JSON.parse(line.slice(7));
        assert.equal(run.seed, 1 + 13*index);
        verify(run, replies);
        return {index,style,mode,...run,calls:replies.size,
          filtered:[...replies.values()].filter(d=>d.file).length,
          limited:[...replies.values()].filter(d=>d.constrained).length};
      }
      assert.ok(worker && line.startsWith('STATE '), 'Unexpected simulation output');
      const raw = line.slice(6), s = readState(raw);
      assert.ok(s && !replies.has(s.deal_index));
      if (s.deals_left_act===0) watch=false;
      const p = propose(mode,s,previous,watch);
      const cue = s.last_outcome==='collapse' ? 'collapse' : s.counter_active ? 'counter' : 'success';
      const text = table.get(speakers[s.act-1]+'_judge_'+cue);
      assert.ok(text);
      const mock = response(p.type,p.magnitude,text);
      mock.reason_tag = 'outcome';
      const r = await worker.send(raw,mock);
      assert.equal(r.status,200,'Local Worker returned '+r.status+' at deal '+s.deal_index);
      assert.deepEqual(JSON.parse(worker.requests.at(-1).body.contents[0].parts[0].text).state,s);
      const rawReply = await r.text(), action = JSON.parse(rawReply).action;
      const file = r.headers.get('X-RS-Fallback')==='file';
      replies.set(s.deal_index,{action,file,tag:s.dominant_tag,suspicion:s.suspicion,collapses:s.streak_collapse,
        constrained:action.type!==p.type || action.magnitude!==p.magnitude});
      previous = action.type;
      if (previous==='watch_tag') watch=true;
      proc.stdin.write((file?'F':'T')+rawReply+'\n');
    }
  } finally { worker?.close(); }
}

async function main(count, start) {
  if (!Number.isInteger(count) || count<1 || count>2000 || !Number.isInteger(start) ||
      start<0 || start+count>10000000) throw Error('Expected 1..2000 seeds and a nonnegative first index.');
  const proc = spawn('dotnet',[assembly],{stdio:['pipe','pipe','inherit']});
  const lines = createInterface({input:proc.stdout,terminal:false})[Symbol.asyncIterator]();
  const status = new Promise((yes,no)=>{ proc.once('close',yes); proc.once('error',no); });
  let current;
  try {
    for (let i=start; i<start+count; i++) {
      for (const style of ['ordinary','careful','pocket']) {
        let baseline;
        for (const mode of modes) {
          current = {index:i,style,mode};
          const run = await simulate(proc,lines,i,style,mode);
          // Only responses may differ through deal 3. The first changed contract can be deal 4.
          const prefix = run.deals.slice(0,3).map(({request,accepted,magnitude,...d})=>d);
          if (!baseline) baseline = prefix;
          else assert.deepEqual(prefix,baseline);
          console.log(JSON.stringify(run));
        }
      }
      if ((i+1-start)%10===0) console.error('Completed '+(i+1-start)+' paired seeds of '+count);
    }
    proc.stdin.end();
    assert.equal(await status,0);
  } catch (err) {
    console.error('Stopped at',current);
    throw err;
  } finally {
    if (proc.exitCode===null && !proc.killed) proc.kill();
  }
}

if (process.argv[1] && resolve(process.argv[1])===fileURLToPath(import.meta.url)) {
  if (process.argv.length>4) throw Error('Usage: node compare.mjs [count] [first-index]');
  await main(Number(process.argv[2] ?? 10), Number(process.argv[3] ?? 0));
}
