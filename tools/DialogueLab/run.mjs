// Deterministic offline campaign regression. The bot never sees the Worker or
// dialogue mode. All speech in this harness is fixed test text, never generated.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {createInterface} from 'node:readline';
import {fileURLToPath} from 'node:url';
import {offline,response} from '../voice-worker/test/boss-fixture.mjs';
import {reviewTurns} from '../voice-worker/simulate-talk.mjs';
import {questionFor} from '../voice-worker/src/boss-questions.mjs';
import {pledgeOf} from '../voice-worker/src/boss-pledge.mjs';
import {verify} from '../BossBalance/compare.mjs';

const count=Number(process.argv[2] ?? 1),first=Number(process.argv[3] ?? 0);
assert.ok(Number.isInteger(count) && count>0 && count<=400 && Number.isInteger(first) && first>=0 && first+count<=10000);
const pairs=await reviewTurns();
const promise={ice:'온도 조작',magnet:'자성',forgery:'위조',hollow:'속 비우기',conceal:'은폐'};
const accepted=['다음 장부에서 확인하지.','다음 울림을 듣고 판단하마.','다음 짐에 이름을 걸어.','다음 제물이 증언할 것이다.','다음 장에 네 약속을 새길게.'];
const broken=['파기한 약속도 빚이야.','그 어긋난 소리를 기억하마.','네 짐은 이제 못 믿겠군.','맹세를 저버렸구나.','깨진 약속도 좋은 먹잇감이야.'];
const kept=['말은 지켰군. 돈도 지켜 봐.','들리는 대로 믿어 주마.','약속은 지켰군. 배에 올라.','그 맹세를 받아 두겠다.','네가 약속을 지키니 더 궁금하네.'];
const formalPromise={ice:'온도에 손 안 대겠습니다',magnet:'자력은 쓰지 않겠습니다',
  forgery:'위조품은 올리지 않겠습니다',hollow:'속 비운 건 안 쓰겠습니다',conceal:'아무것도 안 가리겠습니다'};
const formalDenial={ice:'온도 조작을 한 적이 없습니다',magnet:'자성을 한 번도 안 썼어요',
  forgery:'위조품을 쓴 적이 없습니다',hollow:'속 비우기를 전혀 안 했습니다',conceal:'은폐를 단 한 번도 하지 않았습니다'};
const script=(mode,s,prior,formal)=>{
  const tag=s.dominant_tag;
  if (prior) return {claim:'내 사정도 들어 봐.',output:response('none',0,
    (prior.broken?broken:kept)[s.act-1])};
  if (mode==='oath' && promise[tag]) return {
    claim:formal?'다음 거래에는 '+formalPromise[tag]+'.':'다음엔 '+promise[tag]+' 안 쓸게.',
    output:response('none',0,accepted[s.act-1])};
  if (mode!=='oath' && s.deal_index>2 && promise[tag]) {
    const sample=pairs.find(r=>r.state.act===s.act && r.state.dominant_tag===tag && r.contradiction===(mode==='deny'));
    return formal && mode==='deny'?{...sample,claim:'저는 '+formalDenial[tag]+'. 판돈을 올려 주세요.'}:sample;
  }
  return {claim:'이번 이자는 내가 책임지지.',output:response('none',0,
    ['좋아. 장부에 적어 두지.','그 떨림은 기억하마.','말은 부두에 두고 가라.','기도가 짧구나.','네 이자라면 기대할게.'][s.act-1])};
};
const assembly=fileURLToPath(new URL('./bin/Release/net8.0/DialogueLab.dll',import.meta.url));
const child=spawn('dotnet',[assembly],{stdio:['pipe','pipe','inherit']});
const lines=createInterface({input:child.stdout,crlfDelay:Infinity})[Symbol.asyncIterator]();
const exit=new Promise(resolve=>child.once('exit',resolve));
const write=line=>child.stdin.write(line+'\n');
const next=async()=>{const row=await lines.next();assert.ok(!row.done,'dialogue client stopped');return row.value;};

async function campaign(mode,style,index){
  const worker=offline({BOSS_TALK_ENABLED:'1',BOSS_TALK_BUILDS:'test-ko'});
  const replies=new Map();
  let oath;
  try {
    write([mode,style,index].join(' '));
    for (;;) {
      const line=await next();
      if (line.startsWith('RESULT ')){
        const run=JSON.parse(line.slice(7));
        assert.equal(run.seed,1+index*13);
        verify(run,replies);
        assert.equal(worker.requests.length,replies.size);
        assert.ok(replies.size<=19);
        for (const d of run.deals) if (d.request) {
          const r=replies.get(d.n);
          assert.equal(d.pledge,r.promised);
          assert.equal(d.proof,r.proof);
        }
        return run;
      }
      assert.ok(line.startsWith('STATE ') && mode!=='silent' && mode!=='decline');
      const state=JSON.parse(line.slice(6)),n=state.deal_index;
      assert.ok(n<20 && !replies.has(n));
      if (oath) {
        assert.equal(n,oath.n+1);assert.equal(state.act,oath.act);
        const difference=(state.tag_uses_act[oath.tag]??0)-oath.before;
        assert.ok([0,1].includes(difference));oath.broken=difference===1;
      }
      const proof=oath?oath.broken?'Broken':'Kept':'None';
      const formal=(index+state.act+(style==='careful'?1:0))%2===1;
      const {claim,output}=script(mode,state,oath,formal);
      write(claim);
      const turn=await next(),receipt=await next(),ask=await next();
      assert.ok(turn.startsWith('TURN '));
      assert.deepEqual(JSON.parse(turn.slice(5)),{state,claim});
      assert.equal(receipt,'RECEIPT '+(oath?oath.tag+'-'+proof.toLowerCase():'none'));
      assert.equal(ask,'ASK '+questionFor(state,proof.toLowerCase()));
      const result=await worker.send(turn.slice(5),output,{'X-RS-Pledge':receipt.slice(8)},'/v1/boss/talk');
      assert.equal(result.status,200,[mode,style,index,n,state.dominant_tag].join('/'));
      const raw=await result.text();
      assert.deepEqual(JSON.parse(raw),output);
      const model=worker.requests.at(-1).body;
      assert.ok(model.systemInstruction.parts[0].text.includes(ask.slice(4)));
      const user=JSON.parse(model.contents[0].parts[0].text);
      assert.deepEqual(user.previous_pledge,oath?{tag:oath.tag,status:proof.toLowerCase()}:undefined);
      const dominant=state.dominant_tag;
      if (mode==='deny' && n>2 && promise[dominant]) assert.equal(user.denied_tag,dominant);
      if (mode==='oath' && !oath && promise[dominant]) assert.equal(user.offered_pledge,dominant);
      const tag=pledgeOf(state,claim);
      oath=tag?{tag,n,act:state.act,before:state.tag_uses_act[tag]}:null;
      replies.set(n,{action:output.action,suspicion:state.suspicion,collapses:state.streak_collapse,
        tag:state.dominant_tag,proof,promised:tag??'none'});
      write(raw);
    }
  } finally {worker.close();}
}

// One isolated ledger per scripted scene. The provider only supplies the
// three observations. The game parses the exact body returned by the Worker.
async function counterTurns() {
  write('inspections');
  for (let act=0;act<5;act++) for (let sample=0;sample<8;sample++) {
    const row=await next();
    assert.ok(row.startsWith('INSPECT '));
    const raw=row.slice(8);
    const input=JSON.parse(raw);
    assert.equal(input.deal,act*4+1);
    assert.equal(input.phase,sample>=4?'last':'offer');
    const worker=offline({BOSS_TALK_ENABLED:'1',BOSS_TALK_BUILDS:'test-ko',
      BOSS_ENGLISH_ONLY:'1',BOSS_MODEL:'gemini-3.1-flash-lite'});
    try {
      const observation={weakness:sample!==1&&sample!==5,origin:sample===3?'conflict':'inherited',
        bars:input.bars+(sample===2?1:0)};
      const source=sample===6 ? ()=>new Response(null,{status:503}) : observation;
      const result=await worker.send(raw,source,{'X-RS-Language':'en','X-RS-Run':'b'.repeat(32)},'/v1/boss/claim');
      assert.equal(result.status,sample===6?502:200,[act,sample].join('/'));
      write(sample===6?'UNAVAILABLE':await result.text());
    } finally { worker.close(); }
  }
  assert.equal(await next(),'INSPECTIONS OK');
}

try {
  await counterTurns();
  for (let i=first;i<first+count;i++) for (const style of ['ordinary','careful','pocket']) {
    let baseline;
    for (const mode of ['silent','decline','oath','deny','bluff']) {
      const run=await campaign(mode,style,i);
      if (mode==='silent') baseline=run;
      if (mode==='decline') assert.deepEqual(run,baseline,'skipping changed gameplay');
      if (mode==='oath') assert.deepEqual(run.deals.map(x=>[x.outcome,x.payout,x.added]),
        baseline.deals.map(x=>[x.outcome,x.payout,x.added]),'a pledge changed the numeric rules by itself');
      console.log(JSON.stringify({index:i,style,mode,...run}));
    }
  }
  child.stdin.end();
  assert.equal(await exit,0);
} finally {if (child.exitCode===null && !child.killed) child.kill();}
