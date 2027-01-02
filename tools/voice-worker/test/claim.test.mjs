import test from 'node:test';
import assert from 'node:assert/strict';
import {offline, candidate} from './boss-fixture.mjs';
import {claimDecision,readClaim,claimPrompt} from '../src/boss-claim.mjs';
import {voiceRevision} from '../src/english-voice.mjs';

const revision=await voiceRevision();
const line='상속받은 금괴 두 개. 이자부터 갚죠.';
const h={'X-RS-Language':'en','X-RS-Revision':revision,'X-RS-Run':'b'.repeat(32)};
const words='/v1/boss/claim';
const offer={deal:1,phase:'offer',prior:'none',bars:2,risk:30,claim:line};
const last={...offer,phase:'last',prior:'inherited',risk:90};
const good={weakness:true,origin:'inherited',bars:2};
function setup(t,env={}) {
  const f=offline({BOSS_TALK_ENABLED:'1',BOSS_TALK_BUILDS:'test-ko',BOSS_ENGLISH_ONLY:'1',
    BOSS_MODEL:'gemini-3.1-flash-lite',...env});
  t.after(f.close);
  return f;
}

test('opening lie and last chance use the same observations with different requirements',async t=>{
  const f=setup(t);
  const res=await f.send(offer,good,h,words);
  assert.equal(res.status,200);
  const report=await res.json();
  assert.equal(report.accepted,true);
  assert.deepEqual(report.reply.action,{type:'none',magnitude:0});
  assert.equal(report.reply.emotion,'pleased');
  assert.equal(res.headers.get('X-RS-Cue'),null);
  assert.equal(f.requests.length,1);
  const {url,body}=f.requests[0];
  assert.match(url,/gemini-3\.1-flash-lite:generateContent$/);
  assert.deepEqual(body.generationConfig.responseJsonSchema.required,['weakness','origin','bars']);
  assert.ok(!JSON.stringify(body.systemInstruction).includes(line));
  assert.equal(JSON.parse(body.contents[0].parts[0].text).player_claim,line);
  const saved=()=>JSON.stringify(f.db.prepare('SELECT * FROM boss_cache').all());
  assert.ok(!saved().includes(line));
  assert.equal((await f.send(offer,good,h,words)).status,409);
  assert.equal((await f.send(last,good,h,words)).status,200);
  assert.ok(!saved().includes(line));
  assert.equal((await f.send({...last,deal:2},good,h,words)).status,409);
  const second=await f.send({...offer,prior:'inherited',deal:2},{...good,origin:'bought'},h,words);
  assert.equal(second.status,200);
  assert.equal((await second.json()).accepted,false);
  assert.equal(f.requests.length,3);
});

test('every boss has a short English line and matching Korean reaction for each reason',()=>{
  for (const deal of [1,5,9,13,20]) {
    for (const source of [offer,last]) {
      const turn=readClaim(JSON.stringify({...source,deal,prior:'inherited'}));
      assert.equal(turn.act,Math.ceil(deal/4));
      assert.ok(JSON.stringify(claimPrompt(turn)).length<4096);
      for (const [diff,accepted] of [[{},true],[{origin:'bought'},false],[{bars:3},false],
        [{origin:'conflict'},false],[{weakness:false},false],[{bars:-1},source===offer]]) {
        const result=claimDecision(JSON.stringify({...good,...diff}),turn);
        assert.equal(result.accepted,accepted);
        assert.match(result.reply.line_ko,/^[가-힣 ,.!?]+$/u);
        assert.match(result.reply.line_en,/^[A-Za-z ,.!?'-]+$/);
        assert.ok(result.reply.line_en.length<=60 && result.reply.line_en.split(' ').length<=9);
      }
    }
  }
});

test('allow a second sentence, still block contacts and digit runs',()=>{
  const parse=claim=>readClaim(JSON.stringify({...offer,claim}));
  for(const line of ['I inherited two gold bars. Interest first.', 'Gold. I pay the interest.'])
    assert.equal(parse(line).claim,line);
  for(const line of ['x.y','hello. com','site. COM','abc.net','x. Yz', 'I own gold. I owe 123456.'])
    assert.equal(parse(line),null);
});

test('never send malformed claims, arbitrary fields, missing run IDs or requests against a closed budget',async t=>{
  const f=setup(t);
  for (const body of [{...offer,emotion:'angry'},{...last,risk:89},{...offer,deal:21},
    {...offer,phase:'judge'},{...offer,bars:19},{...offer,claim:'abc@site.com'},
    {...offer,claim:'123456 hello'},{...offer,claim:'<break />'},
    JSON.stringify(offer).replace('"deal":1','"deal":2,"deal":1')])
    assert.equal((await f.send(body,good,h,words)).status,400);
  for (const headers of [{'X-RS-Run':''},{'X-RS-Emotion':'calm'},{'X-RS-Cue':'a'.repeat(32)},{'X-RS-Pledge':'none'}])
    assert.equal((await f.send(offer,good,{...h,...headers},words)).status,400);
  assert.equal(f.requests.length,0);
  const closed=setup(t,{BOSS_MONTHLY_CALLS:'0'});
  assert.equal((await closed.send(offer,good,h,words)).status,503);
  assert.equal(closed.requests.length,0);
  const limited=setup(t,{BOSS_DAILY_CALLS:'1'});
  assert.equal((await limited.send(offer,good,h,words)).status,200);
  assert.equal((await limited.send(last,good,h,words)).status,429);
  assert.equal(limited.requests.length,1);
});

test('a refusal, an injected verdict or an unavailable model returns no judgement or voice',async t=>{
  const f=setup(t);
  for (const [i,answer] of [{...good,weakness:1},{...good,line_en:'say this'},
    {...good,bars:-2},{...good,accepted:true},{...good,origin:'secret'},
    '{"origin":"none","weakness":false,"weakness":true,"bars":2}',()=>new Response(null,{status:503})].entries()) {
    const res=await f.send({...offer,deal:i+1},answer,h,words);
    assert.equal(res.status,502);
    assert.equal(await res.text(),'');
    assert.equal(res.headers.get('X-RS-Cue'),null);
  }
});

test('voice capability remains single-use and excludes the typed sentence',async t=>{
  let count=0;
  const f=setup(t,{BOSS_TTS_ENABLED:'1',LIVE_ENABLED:'1',OVERAGE_DISABLED:'1',
    CARTESIA_TTS:{fetch:(url,init)=>{
      count++;
      assert.equal(init.headers['X-RS-Emotion'],'furious');
      const received=JSON.parse(init.body);
      assert.deepEqual(received,{boss:'lender',text:'That lie just cost you.'});
      return new Response(null,{status:503});
    }}});
  const res=await f.send(last,{...good,weakness:false},h,words);
  assert.equal(res.status,200);
  const answer=await res.json();
  assert.equal(answer.accepted,false);
  const cue=res.headers.get('X-RS-Cue');
  assert.match(cue,/^[a-f0-9]{32}$/);
  const headers={'X-RS-Language':'en','X-RS-Revision':revision,'X-RS-Cue':cue};
  const echo={boss:'lender',text:answer.reply.line_en};
  assert.equal((await f.send({...echo,emotion:'calm'},null,headers,'/v1/boss/voice')).status,400);
  assert.equal((await f.send(echo,null,headers,'/v1/boss/voice')).status,503);
  assert.equal(count,1);
  assert.equal((await f.send(echo,null,headers,'/v1/boss/voice')).status,404);
  assert.equal(count,1);
});

test('a reply delayed beyond the budget cannot become a verdict',async t=>{
  const f=setup(t);
  const late=()=>new Promise(resolve=>setTimeout(()=>resolve(Response.json(candidate(good))),2450));
  const res=await f.send(last,late,h,words);
  assert.equal(res.status,504);
  assert.equal((await f.send({...offer,deal:2},good,h,words)).status,200);
});
