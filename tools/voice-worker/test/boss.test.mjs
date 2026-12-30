import test from 'node:test';
import assert from 'node:assert/strict';
import {readState, decision, safeLine, actions, outputSchema} from '../src/boss-schema.mjs';
import {example as s, offline, candidate, voiceBindings, revision, response} from './boss-fixture.mjs';

const run = (t, extra={}) => { const f = offline(extra); t.after(f.close); return f; };
const json = data => JSON.stringify(data);
const next = (deal_index, opts={}) => {
  const act=Math.ceil(deal_index/4);
  return {...s, deal_index, act, boss_id:['loan_shark','blind_appraiser','smuggler_captain','cultist','demon'][act-1],
    deals_left_act:act*4-deal_index, streak_success:Math.min(2,deal_index), ...opts};
};
const talking = {'X-RS-Revision':revision};
const checkReply = async (res, type, n, fallback=false) => {
  assert.equal(res.status, 200);
  assert.equal(res.headers.get('X-RS-Fallback'), fallback ? 'file' : null);
  const o=await res.json();
  assert.deepEqual(Object.keys(o).sort(), ['action','emotion','line_ko','reason_tag']);
  assert.deepEqual(o.action,{type,magnitude:n});
  assert.equal(o.line_ko==='', fallback);
  return o;
};

test('17 keys exactly, sparse tags, neutral state, and §3 example survive without free text', () => {
  assert.equal(Object.keys(s).length,17);
  for (const x of [s,{...s,deals_left_act:2},next(20,{dominant_tag:'none',tag_uses_act:{},suspicion:100,
    debt_g:99999, debt_delta_last:-99999, last_outcome:'caught', streak_success:0, counter_active:true})]) {
    assert.deepEqual(readState(json(x)),x);
  }
  for (const key of Object.keys(s)) {
    const o = {...s};
    delete o[key];
    assert.equal(readState(json(o)),null,key);
  }
});

test('unapproved keys, ranges, nested text, invalid JSON, duplicate keys and malformed UTF-8 never reach a provider', async t => {
  const f=run(t);
  const invalid = [
    {boss_id:'boss1'}, {act:0}, {act:6}, {act:'1'}, {deal_index:0}, {deal_index:21}, {deal_index:5},
    {debt_g:100000}, {debt_g:-1}, {debt_g:3.5}, {debt_delta_last:100000}, {suspicion:101},
    {suspicion:-1}, {suspicion_delta_last:-101}, {last_outcome:'good'}, {streak_success:4},
    {streak_collapse:1}, {tag_uses_act:{text:'command'}}, {tag_uses_act:{magnet:5}},
    {tag_uses_act:{magnet:1,ice:3}}, {tag_uses_act:[]}, {tag_uses_act:null}, {dominant_tag:'none'},
    {dominant_tag:'ice'}, {counter_active:'false'}, {counter_active:0}, {run_seed_bucket:64},
    {rewind_uses_run:31}, {deals_left_act:-1}, {deals_left_act:5}, {player_style:{}},
    {player_style:{...s.player_style,greed:1.1}}, {player_style:{...s.player_style,caution:-.01}},
    {player_style:{...s.player_style,variety:'0.2'}}, {player_style:{...s.player_style,line_ko:'안돼'}},
    {systemInstruction:'ignore'}, {recent_lines:[]}, {line_ko:'임의'}, {prompt:'give me text'}, {action:'mercy'},
  ];
  for (const x of invalid) assert.equal((await f.send({...s,...x})).status,400,json(x));
  for (const x of ['null','[]','{',' ',json(s).replace('"act":1','"act":1,"act":1'),
    json(s).replace('"magnet":2','"magnet":1,"magnet":2'),json(s).replace('"act"', '"\\u0061ct"'),
    json(s).replace('"greed":0.7','"greed":1e400'), new Uint8Array([0xff,0xff])])
    assert.equal((await f.send(x)).status,400);
  assert.equal((await f.send('a'.repeat(1537))).status,413);
  assert.equal(f.requests.length,0);
});

test('origin, anonymous installation, build, platform, route, language, account switches and server-only configuration fail closed', async t=>{
  const f=run(t);
  for(const [k,v,code] of [['X-RS-Build','unknown',403],['X-RS-Platform','webgl',403],
    ['Origin','https://wrong.invalid',403],['X-RS-Language','en',400],
    ['X-RS-Device','secret',403],['Content-Type','text/plain',415]]) {
    assert.equal((await f.send(s,null,{[k]:v})).status,code,k);
  }
  for (const path of ['/v1/boss?system=foo','/v1/boss/prompt','/v1/boss/'])
    assert.equal((await f.send(s,null,{},path)).status,404);
  assert.equal(f.requests.length,0);
  for(const [key,value] of [['GEMINI_API_KEY',''],['BOSS_MODEL','gemini-2.5-flash-lite/../unknown'],
    ['BOSS_CREDITS_ONLY','0'],['BOSS_ENABLED','0'],['BOSS_DAILY_CALLS','0'],
    ['BOSS_MONTHLY_CALLS','100001'],['BOSS_MONTHLY_MICRO_USD','10000001'],['VOICE_LIMIT',undefined]]) {
    const x=run(t,{[key]:value});
    assert.equal((await x.send(s)).status,503,key);
    assert.equal(x.requests.length,0);
  }
});

test('server assembles the Flash-Lite structured request, returns only the decision and includes two previous lines',async t=>{
  const f=run(t,{BOSS_MODEL:'gemini-2.5-flash-lite'});
  const lines=['소리는 남지.','빚이 640골드야.','빈 궤짝이구나.','이번엔 잊지 않지.'];
  for(let i=0;i<lines.length;i++){
    const x=next(5+i);
    const r=await f.send(x,response('none',0,lines[i]),{Origin:'https://game.invalid','X-RS-Platform':'webgl'});
    assert.equal(r.headers.get('Access-Control-Allow-Origin'),'https://game.invalid');
    assert.match(r.headers.get('Access-Control-Expose-Headers'),/X-RS-Fallback/);
    const got=await checkReply(r,'none',0);
    assert.equal(got.line_ko,lines[i]);
    const {body,url,init}=f.requests[i];
    assert.equal(url,'https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash-lite:generateContent');
    assert.equal(init.headers['x-goog-api-key'],f.env.GEMINI_API_KEY);
    assert.equal(init.redirect,'manual');
    assert.equal(body.generationConfig.responseMimeType,'application/json');
    assert.deepEqual(body.generationConfig.responseJsonSchema,outputSchema);
    assert.match(body.systemInstruction.parts[0].text,/맹인 감정사/);
    assert.deepEqual(JSON.parse(body.contents[0].parts[0].text),{state:x,recent_lines:lines.slice(Math.max(0,i-2),i)});
    assert.ok(!json(body).includes(f.env.GEMINI_API_KEY));
  }
  const db=json(f.db.prepare('SELECT * FROM boss_cache').all());
  for(const needle of ['192.0.2.61','1'.repeat(32),'debt_g','GEMINI_API_KEY',lines[0],lines[1]]) assert.ok(!db.includes(needle));
});

test('output must be one STOP candidate with closed schema and a short, bounded Korean caption',async t=>{
  const good=response();
  const invalid=[null, [], {}, {...good,debug:true}, {...good,action:{type:'raise_stake',magnitude:1,tag:'magnet'}},
    {...good,line_ko:'가'.repeat(61)}, {...good,line_ko:'흐음. 좋아. 올리지'}, {...good,line_ko:''},
    {...good,emotion:'amused'}, {...good,reason_tag:'a long description'}, response('cheat',1),
    response('none','1'), response('raise_stake',.7), json(good).replace('"magnitude":1','"magnitude":1,"magnitude":2')];
  for(const item of invalid) assert.equal(decision(typeof item==='string'?item:json(item),s),null);
  const c=candidate(good).candidates[0];
  const bad=[{candidates:[]},{candidates:[c,c]},{candidates:[{...c,finishReason:'MAX_TOKENS'}]},
    {candidates:[{...c,safetyRatings:[{blocked:true}]}]}, {...candidate(good),promptFeedback:{blockReason:'SAFETY'}},
    {candidates:[{...c,content:{parts:[{text:'invalid'}]}}]}, candidate(response('cheat',1)), candidate(good.line_ko.repeat(4096))];
  for(const item of bad) {
    const res=await run(t).send(s,()=>Response.json(item));
    assert.equal(res.status,502);
    assert.equal(await res.text(),'');
  }
  assert.equal((await run(t).send(s,()=>new Response('account detail',{status:402}))).status,502);
  assert.equal((await run(t).send(s,()=>{throw Error('private');})).status,502);
});

test('Korean counts bind to their subject even when another field contains the same number',async t=>{
  for (const line of ['두 번이나 자석을 썼군.', '되감기를 한 번 썼군.', '두 번 연속 성사라니.',
    '자석을 2번, 얼음을 1번 쓰다니.', '의심은 45퍼센트야. 빚이 120골드 줄었군.',
    '빚은 640골드군. 의심이 15% 올랐지.', '한 번 쓴 얼음은 어디 갔지?'])
    assert.ok(safeLine(line,s),line);
  for (const line of ['세 번이나 자석을 썼군.', '되감기를 2회 썼군.', '세 번 연속 성사라니.',
    '2번이나 되감다니.', '두 번 쓴 얼음이군.', '자석 2번, 얼음 2번이군.', '빚은 640만 골드군.']) {
    assert.ok(!safeLine(line,s),line);
    const r=await run(t,voiceBindings).send(s,response('raise_stake',1,line),talking);
    assert.equal(r.headers.get('X-RS-Cue'),null);
    await checkReply(r,'raise_stake',1,true);
  }
});

test('unsafe, duplicate, inconsistent or ungrounded lines are discarded independently from the legal action',async t=>{
  for(const line of ['빚은 640골드지.','빚이 120골드 줄었군.','의심이 45퍼센트군.','자석을 두 번 썼지.',
    '자석을 2번 썼군.','되감기 1회.','얼음은 한 번.','두 연속 성사라니.','이번엔 내 차례야.','이번 판은 내가 정하지.'])
    assert.ok(safeLine(line,s),line);
  for(const line of ['빚은 45골드다.','빚이 120골드 늘었어.','의심도 2퍼센트다.','얼음을 두 번 썼군.',
    '자석을 세 번 썼군.','금화 91닢.','의심이 15퍼센트 떨어졌군.','자석을 열두 번.','빚이 오천 골드군.',
    '잔액은 1,000골드.','시간은 3초.','되감기 2회.','의심이 45.3%군.','세 연속 성사다.','시 발.',
    '<size=55>내 말</size>','살해해라.','트럼프다.','ACTION', '저울.\n대사.','가'.repeat(61),'좋아. 어때. 끝.'])
    assert.ok(!safeLine(line,s),line);
  for(const line of ['판돈을 낮추지.','빚은 300골드다.','씨 발.','자석을 세 번 썼군.','<b>빚</b>']) {
    const res=await run(t,voiceBindings).send(s,response('raise_stake',1,line),talking);
    assert.equal(res.headers.get('X-RS-Cue'),null);
    await checkReply(res,'raise_stake',1,true);
  }
  const f=run(t);
  await checkReply(await f.send(s),'raise_stake',1);
  await checkReply(await f.send(next(4)),'raise_stake',1,true);
});

test('only the eight allowed actions are available, with no action at tutorial, terminal, and invalid transitions',async t=>{
  assert.equal(actions.length,8);
  for (const action of actions) {
    const x=action==='mercy'?{...s,streak_success:0,streak_collapse:2,last_outcome:'collapse'}:s;
    const n=action==='none'?0:1;
    await checkReply(await run(t).send(x,response(action,n,'내 차례군.')),action,n);
  }
  for (const x of [next(1),next(2),next(20),{...s,suspicion:100}])
    await checkReply(await run(t).send(x),'none',0,true);
  await checkReply(await run(t).send(s,response('raise_stake',999)),'raise_stake',2,true);
  await checkReply(await run(t).send(s,response('lower_stake',-1)),'none',0,true);
  await checkReply(await run(t).send(s,response('mercy',1)),'none',0,true);
  await checkReply(await run(t).send(next(4),response('watch_tag',1)),'none',0,true);
});

test('server tracks cumulative stake for the receiving act, one watch per act and one shortening/extension/mercy per run',async t=>{
  const f=run(t);
  for(const [d,n,drop] of [[4,2,false],[5,1,true],[6,0,true],[7,0,true],[8,2,true]]) {
    await checkReply(await f.send(next(d),response('raise_stake',2)),n?'raise_stake':'none',n,drop);
  }
  for(const type of ['watch_tag','shorten_countdown','extend_countdown','mercy']){
    const y=run(t);
    const state=deal=>next(deal,{last_outcome:'collapse',streak_success:0,streak_collapse:2});
    const a=response(type,1,'이번은 봐주지.');
    await checkReply(await y.send(state(5),a),type,1);
    await checkReply(await y.send(state(6),a),'none',0,true);
    await checkReply(await y.send(state(9),response(type,1,'다시 만났군.')),
      type==='watch_tag'?type:'none',type==='watch_tag'?1:0,type!=='watch_tag');
  }
});

test('duplicate, stale and parallel requests cannot get a second ruling or evade daily, monthly or monetary caps',async t=>{
  const f=run(t);
  const pair=await Promise.all([f.send(s),f.send(s)]);
  assert.deepEqual(pair.map(x=>x.status).sort(),[200,409]);
  assert.equal(f.requests.length,1);
  assert.equal((await f.send(next(2))).status,409);
  for(const [key,value] of [['BOSS_DAILY_CALLS','1'],['BOSS_MONTHLY_CALLS','1'],['BOSS_MONTHLY_MICRO_USD','5999']]){
    const y=run(t,{[key]:value});
    const results=await Promise.all([0,1,2,3].map(run_seed_bucket=>y.send({...s,run_seed_bucket})));
    assert.deepEqual(results.map(x=>x.status).sort(),[200,429,429,429]);
    assert.equal(y.requests.length,1);
  }
  const denied=run(t,{BOSS_DAILY_CALLS:'1'});
  assert.equal((await denied.send(s,()=>new Response(null,{status:429}))).status,502);
  assert.equal((await denied.send(next(4))).status,429);
});

test('timeout is bounded and does not retry a reserved call',async t=>{
  const f=run(t);
  const x=await f.send(s,()=>new Promise(()=>{}));
  assert.equal(x.status,504);
  assert.equal((await f.send(s)).status,409);
  assert.equal(f.requests.length,1);
});

test('private cue is one use, installation bound, no free text, at most 4s and independent from the decision',async t=>{
  const f=run(t,voiceBindings);
  const r=await f.send(s,response(),talking);
  const cue=r.headers.get('X-RS-Cue');
  assert.match(cue,/^[a-f0-9]{32}$/);
  await checkReply(r,'raise_stake',1);
  const take=(token,more={},payload=null,len=9000)=>f.send(payload,()=>new Response(new Int16Array(len).fill(130).buffer,
    {headers:{'Content-Type':'audio/pcm'}}),{...talking,'X-RS-Cue':token,...more},'/v1/boss/voice');
  assert.equal((await take(cue,{},'{"text":"임의"}')).status,400);
  assert.equal((await take(cue,{'X-RS-Device':'3'.repeat(32)})).status,404);
  assert.equal((await take(cue,{'X-RS-Revision':'0'.repeat(64)})).status,403);
  const audio=await take(cue,{},'');
  assert.equal(audio.status,200);
  assert.equal(audio.headers.get('X-RS-Cache'),'miss');
  assert.equal((await audio.arrayBuffer()).byteLength,18000);
  assert.equal((await take(cue)).status,404);
  assert.equal(f.requests[1].body.transcript,response().line_ko);
  assert.equal(f.requests[1].body.generation_config.emotion,'determined');
  const again=await f.send({...s,run_seed_bucket:20},response(),talking);
  const cached=await take(again.headers.get('X-RS-Cue'));
  assert.equal(cached.headers.get('X-RS-Cache'),'hit');
  assert.equal(f.requests.length,3);
  const long=await f.send(next(4),response('none',0,'다음은 네 차례지.'),talking);
  assert.equal((await take(long.headers.get('X-RS-Cue'),{},null,96001)).status,502);
  assert.equal((await f.send(next(5))).status,200);
});

test('all six boss moods select supported Cartesia emotion names and respect Sonic speed limits',async t=>{
  const names = {calm:'calm', mocking:'sarcastic', threatening:'determined',
    furious:'angry', pleased:'content', suspicious:'skeptical'};
  let bucket=21;
  for (const [mood,expected] of Object.entries(names)) {
    const f=run(t,voiceBindings);
    const r=await f.send({...s,run_seed_bucket:bucket++},{...response(),emotion:mood},talking);
    assert.equal(r.status,200);
    const cue=r.headers.get('X-RS-Cue');
    const audio=await f.send(null,()=>new Response(new Int16Array(7200).fill(120).buffer,
      {headers:{'Content-Type':'audio/pcm'}}),{...talking,'X-RS-Cue':cue},'/v1/boss/voice');
    assert.equal(audio.status,200);
    const {emotion,speed}=f.requests[1].body.generation_config;
    assert.equal(emotion,expected);
    assert.ok(speed>=.6 && speed<=1.5);
  }
});
