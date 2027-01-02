// Loopback only. A one-process canary is generated in memory, never printed or saved.
// The injected transport never opens a provider connection and produces no speech.
import test from 'node:test';
import assert from 'node:assert/strict';
import {once} from 'node:events';
import {createServer} from 'node:http';
import {createHash,randomBytes} from 'node:crypto';
import {execFileSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import worker,{createVoiceHandler} from './server.mjs';
import {parseWav, voiceRevision, voices, wavLimit} from '../src/english-voice.mjs';

const proof = 'c4239eb2502dc1a1b622782d8ca1fc7a53cdf5878701e351ac4b7313251609fc';
const line = {boss:'lender',text:"You're short on gold."};
const demo = (pad=false) => {
  const pcm = Buffer.alloc(24000);
  for (let i=0; i<12000; i++) pcm.writeInt16LE(((i*571)%2001)-1000,i*2);
  const piece = (name,b) => {
    const h=Buffer.alloc(8); h.write(name); h.writeUInt32LE(b.length,4);
    return Buffer.concat([h,b,Buffer.alloc(b.length&1)]);
  };
  return piece('RIFF',Buffer.concat([Buffer.from('WAVE'),
    piece('fmt ',Buffer.from('01000100c05d000080bb000002001000','hex')),
    ...(pad ? [piece('JUNK',Buffer.from([1,2,3]))] : []),piece('data',pcm)]));
};
const wav=(data=demo(),type='audio/wav') => new Response(data,{headers:{'Content-Type':type}});

const host='https://voice.invalid';
function simulatedCache(now) {
  const entries=new Map();
  return {
    entries,
    async put(request,response){
      assert.ok(/^https:\/\/(?:voice\.invalid|riggedscale-english\.internal)\/\.rs-private\/en-v2\/[a-f0-9]{64}$/.test(request.url));
      assert.equal(request.method,'GET');
      const [,seconds]=response.headers.get('cache-control').match(/^public, max-age=(\d+)$/);
      entries.set(request.url,{until:now()+Number(seconds)*1000,bytes:await response.arrayBuffer()});
    },
    async match(request) {
      const entry=entries.get(request.url);
      return entry && entry.until>now() ? wav(entry.bytes.slice(0)) : undefined;
    },
  };
}
function open(t,transport,opts={}) {
  const env={CARTESIA_API_KEY:randomBytes(32).toString('hex')};
  const cache=simulatedCache(opts.clock||Date.now);
  const handler=createVoiceHandler({cache,transport,...opts});
  async function send(path,init) {
    const waiting=[];
    const result=await handler(new Request(new URL(path,host),init),env,{waitUntil:p=>waiting.push(p)});
    await Promise.all(waiting);
    return result;
  }
  function post(value=line,headers={},path='/v1/boss/voice'){
    return send(path,{method:'POST',headers:{'Content-Type':'application/json',...headers},
      body:typeof value==='string'||Buffer.isBuffer(value)?value:JSON.stringify(value)});
  }
  return {post,send,env,cache};
}

test('only internal ledger moods can direct a take. Edge hits keep the original mood',async t=>{
  const target='https://riggedscale-english.internal/tts';
  const base={'X-RS-Revision':proof,'X-RS-Language':'en','X-RS-Deadline-Ms':String(Date.now()+60000)};
  const directed={...base,'X-RS-Emotion':'suspicious'};
  const sent=[];
  const {post,cache}=open(t,async (url,init)=>{
    sent.push(JSON.parse(init.body).generation_config);
    return wav();
  });
  assert.equal((await post(line,directed)).status,403);
  assert.equal((await post(line,directed,'/tts')).status,403);
  for(const emotion of ['anxious','','__proto__','constructor','angry','suspicious, calm']){
    assert.equal((await post(line,{...base,'X-RS-Emotion':emotion},target)).status,400);
  }
  assert.equal((await post({...line,emotion:'calm'},directed,target)).status,400);
  assert.equal((await post(line,{...directed,Origin:new URL(target).origin},target)).status,403);
  assert.equal(sent.length,0);
  const hash=parts=>createHash('sha256').update(JSON.stringify(parts)).digest('hex');
  const parts=[proof,line.boss,line.text];
  const prefix=new URL(target).origin+'/.rs-private/';
  cache.entries.set(prefix+'en-v1/'+hash(parts),{until:Date.now()+60000,bytes:demo()});
  for(const mood of ['suspicious','calm','pleased','threatening','furious','mocking']){
    const headers={...base,'X-RS-Emotion':mood};
    for(const status of ['miss','hit']){
      const clip=await post(line,headers,target);
      assert.equal(clip.status,200);
      assert.equal(clip.headers.get('X-RS-Emotion'),mood);
      assert.equal(clip.headers.get('X-RS-Cache'),status);
    }
    assert.ok(cache.entries.has(prefix+'en-v2/'+hash([...parts,mood])));
  }
  assert.equal(sent.length,6);
  assert.equal((await post(line,base,target)).headers.get('X-RS-Cache'),'miss');
  assert.equal(sent.length,7);
  assert.equal(sent.at(-1),undefined);
});

test('Worker POST boss + text reaches precisely the five pinned Sonic 3.6 voices, in English',async t=>{
  let count=0;
  assert.deepEqual(Object.keys(voices),['lender','appraiser','captain','zealot','devil']);
  assert.equal(new Set(Object.values(voices)).size,5);
  assert.equal(await voiceRevision(),proof);
  const {post,send,env}=await open(t,async (url,init)=>{
    const boss=Object.keys(voices)[count++];
    assert.equal(url,'https://api.cartesia.ai/tts/bytes');
    assert.equal(init.method,'POST');
    assert.equal(init.redirect,'manual');
    assert.equal(init.headers['Cartesia-Version'],'2026-08-14');
    assert.ok(init.headers.Authorization==='Bearer '+env.CARTESIA_API_KEY);
    assert.ok(!init.body.includes(env.CARTESIA_API_KEY));
    assert.deepEqual(JSON.parse(init.body),{model_id:'sonic-3.6',language:'en',voice:{id:voices[boss]},
      transcript:line.text,output_format:{container:'wav',encoding:'pcm_s16le',sample_rate:24000}});
    return wav(demo(true),'audio/x-wav; rate=24000');
  });
  assert.deepEqual(await (await send('/healthz')).json(),{ready:true});
  for(const boss of Object.keys(voices)){
    const res=await post({...line,boss});
    assert.equal(res.status,200);assert.equal(res.headers.get('Content-Type'),'audio/wav');
    assert.equal(res.headers.get('x-rs-cache'),'miss');
    assert.equal(res.headers.get('x-rs-revision'),proof);
    assert.equal(res.headers.get('cache-control'),'no-store');
    assert.deepEqual(Buffer.from(await res.arrayBuffer()),demo());
    assert.equal((await post({text:line.text,boss},{},'/tts')).headers.get('x-rs-cache'),'hit');
  }
  assert.equal(count,5);
});

test('loopback upstream receives a fixed English request and streams chunked WAV to the Worker',async t=>{
  let fields,auth=false;
  const upstream=createServer((req,res)=>{
    const data=[];
    req.on('data',part=>data.push(part)).on('end',()=>{
      fields=JSON.parse(Buffer.concat(data));
      auth=req.headers.authorization==='Bearer '+env.CARTESIA_API_KEY;
      const source=demo(true);
      res.writeHead(200,{'Content-Type':'audio/x-wav; charset=binary'});
      res.write(source.subarray(0,13));
      setImmediate(()=>res.end(source.subarray(13)));
    });
  });
  upstream.listen(0,'127.0.0.1');
  await once(upstream,'listening');
  t.after(()=>{upstream.close();upstream.closeAllConnections();});
  const url='http://127.0.0.1:'+upstream.address().port;
  const {post,env}=await open(t,(_,init)=>fetch(url,init));
  const text='Is that “gold”? I’ll weigh it — twice.';
  const res=await post({text,boss:'zealot'},{'X-RS-Revision':proof,'Content-Type':'application/json; charset="utf-8"'});
  assert.equal(res.status,200);
  assert.deepEqual(Buffer.from(await res.arrayBuffer()),demo());
  assert.ok(auth);
  assert.deepEqual(fields,{language:'en',model_id:'sonic-3.6',transcript:text,voice:{id:voices.zealot},
    output_format:{container:'wav',encoding:'pcm_s16le',sample_rate:24000}});
});

test('missing/empty key is fail-closed, including readiness, and does not trigger a provider call',async t=>{
  let calls=0;
  const {send,post,env}=await open(t,()=>{calls++;return wav()});
  delete env.CARTESIA_API_KEY;
  assert.equal((await send('/healthz')).status,503);
  assert.equal((await post()).status,503);
  env.CARTESIA_API_KEY=' ';
  assert.equal((await post()).status,503);
  assert.equal(calls,0);
});

test('refuse extra/duplicate fields, wrong language and malformed, encoded or too large requests',async t=>{
  let calls=0;
  const {send,post,env}=await open(t,()=>{calls++;return wav()});
  const bad=[null,[],1,false,{},[],line.text,'{','{"boss":"captain","boss":"lender","text":"Hello"}',
    '{"boss":"lender","text":"A","\\u0074ext":"B"}',Buffer.from([0xff,0xd8]),
    ...['','Lender','__proto__','toString','demon','lender ',null,{},['lender']].map(boss=>({...line,boss})),
    ...[null,{},[],12,'',' ',' Fine.','No. ','금괴','Gold 한 개','<break/>','hello\nthere',
      'a'.repeat(161),'123...','이름?', 'Hi\u0000', 'Hi\u202e.'].map(text=>({...line,text})),
    ...['url','api_key','voice_id','voice','model_id','language','output_format','__proto__'].map(x=>({...line,[x]:'extra'}))];
  for (const b of bad) assert.equal((await post(b)).status,400);
  assert.equal((await post(' '.repeat(1025))).status,413);
  const over=await send('/tts',{method:'POST',headers:{'Content-Type':'application/json'},duplex:'half',
    body:new ReadableStream({start(c){
      c.enqueue(Buffer.alloc(1000,32));c.enqueue(Buffer.from(JSON.stringify(line)));c.close();
    }})});
  assert.equal(over.status,413);
  assert.equal((await post(line,{'Content-Type':'text/plain'})).status,415);
  assert.equal((await post(line,{'Content-Encoding':'gzip'})).status,415);
  assert.equal((await post(line,{Origin:'https://foreign.invalid'})).status,403);
  for (const name of ['Authorization','X-Api-Key','Cartesia-Api-Key','X-Cartesia-Api-Key','X-RS-Revision'])
    assert.equal((await post(line,{[name]:'unwanted'})).status,403);
  for (const type of ['application/json; charset="utf-8', 'application/json; charset=utf-8"'])
    assert.equal((await post(line,{'Content-Type':type})).status,415);
  assert.equal((await post(line,{},'/tts?boss=devil')).status,404);
  assert.equal((await send('/tts')).status,405);
  assert.equal(calls,0);
});

test('WAV parsing respects the PCM size, padding, format and chunk boundaries',()=>{
  for(const pad of [true,false]){
    const original=demo(pad);
    const stream=Buffer.from(original);
    stream.writeUInt32LE(0xffffffff,4);stream.writeUInt32LE(0xffffffff,pad?52:40);
    for(const b of [original,stream]){
      const got=parseWav(b);
      assert.deepEqual(Buffer.from(got.wav),demo());assert.equal(got.pcm.byteLength,24000);
    }
  }
  for(const bad of [0,4,8,12,16,20,22,24,28,32,34,36,40]){
    const b=demo();b[bad]^=7;assert.equal(parseWav(b),null);
  }
  assert.equal(parseWav(demo().subarray(1)),null);
  assert.equal(parseWav(demo().subarray(0,-1)),null);
});

test('upstream errors, redirects, response bodies and internal errors cannot escape or poison cache',async t=>{
  let count=0;
  function intercept() {
    const secret=env.CARTESIA_API_KEY;
    switch (count++){
      case 0: return new Response(secret,{status:401});
      case 1: return new Response(secret,{status:429});
      case 2: return new Response(secret,{status:307,headers:{location:'https://foreign.invalid'}});
      case 3: throw new Error(secret);
      case 4: return wav(Buffer.from(secret));
      case 5: return wav(demo(),'text/html');
      case 6: return wav(Buffer.alloc(wavLimit+1));
      case 7: return new Response(demo(),{headers:{'Content-Length':String(wavLimit+1),'Content-Type':'audio/wav'}});
      default: return wav();
    }
  }
  const {post,env}=await open(t,intercept);
  for (const code of [502,429,502,502,502,502,502,502]){
    const r=await post();assert.equal(r.status,code);
    const safe=await r.text()+JSON.stringify([...r.headers]);
    assert.ok(!safe.includes(env.CARTESIA_API_KEY)&&!safe.includes(line.text));
  }
  assert.equal((await post()).status,200);assert.equal(count,9);
});

test('no duplicate synthesis, no cross-request stream sharing, and a bounded per-isolate burst',async t=>{
  const started=Promise.withResolvers(), startedTwo=Promise.withResolvers(), pause=Promise.withResolvers();
  let now=0,calls=0;
  const {post}=open(t,async()=>{
    if (++calls===1) started.resolve();
    if (calls===2) startedTwo.resolve();
    await pause.promise;
    return wav();
  },{clock:()=>now});
  const a=post();
  await started.promise;
  assert.equal((await post()).status,429);
  const b=post({...line,boss:'devil'});
  await startedTwo.promise;
  assert.equal((await post({...line,boss:'zealot'})).status,429);
  pause.resolve();
  for(const result of await Promise.all([a,b])) assert.equal(result.status,200);
  assert.equal(calls,2);
  for(let i=0;i<10;i++) assert.equal((await post({...line,text:'Item '+i})).status,200);
  assert.equal((await post({...line,text:'Another.'})).status,429);
  assert.equal((await post()).headers.get('X-RS-Cache'),'hit');
  now=16*60000;
  assert.equal((await post()).headers.get('X-RS-Cache'),'hit');
  now=86400001;
  assert.equal((await post()).headers.get('X-RS-Cache'),'miss');
  assert.equal(calls,13);
});

test('the deadline covers the response body, even if a stream never closes',async t=>{
  // Give the hanging transport the full 40 ms timer even on a busy test runner.
  // Lookup and rate-limit time are covered separately with an advancing clock.
  let signal;
  const {post}=await open(t,async(_,init)=>{
    signal=init.signal;
    return wav(new ReadableStream({start(c){c.enqueue(demo());}}));
  },{timeoutMs:40,clock:()=>0,cache:null});
  assert.equal((await post()).status,504);assert.ok(signal.aborted);
});

test('Unity config emits only public metadata without a server secret',()=>{
  const run=execFileSync(process.execPath,[fileURLToPath(new URL('./config.mjs',import.meta.url)),
    'https://private.invalid/v1/boss','english-1'],{encoding:'utf8',env:{}});
  assert.deepEqual(JSON.parse(run),{endpoint:'https://private.invalid/v1/boss',build:'english-1',revision:proof});
});

test('module entry is safe without a secret and rejects all public routes except documented paths',async()=>{
  assert.equal((await worker.fetch(new Request(host+'/healthz'),{},{})).status,503);
  for(const path of ['/','/raw','/v1/voice','/voice','/tts/','/tts?unused=1','/.rs-private/en-v1/xyz','/.rs-private/en-v2/xyz'])
    assert.equal((await worker.fetch(new Request(host+path),{},{})).status,404);
  assert.equal((await worker.fetch(new Request('http://voice.invalid/tts'),{},{})).status,404);
});

test('cache holds only WAV and hashes. Clearing the Secret disables both old and new requests immediately',async t=>{
  let calls=0;
  const {post,env,cache}=open(t,async()=>{calls++;return wav()});
  assert.equal((await post()).status,200);
  assert.equal(cache.entries.size,1);
  const key=[...cache.entries.keys()][0];
  assert.ok(!key.includes(line.text)&&!key.includes(env.CARTESIA_API_KEY)&&!key.includes('lender'));
  assert.deepEqual(Buffer.from(cache.entries.get(key).bytes),demo());
  delete env.CARTESIA_API_KEY;
  assert.equal((await post()).status,503);
  assert.equal((await post({...line,text:'One more.'})).status,503);
  assert.equal(calls,1);
});

test('a valid 130 ms edge hit does not spend a second synthesis after an idle period',async t=>{
  t.mock.timers.enable({apis:['setTimeout']});
  const entered=Promise.withResolvers();
  const cache={match(){
    entered.resolve();
    return new Promise(resolve=>setTimeout(()=>resolve(wav()),130));
  }};
  let calls=0;
  const {post}=open(t,async()=>{calls++;return wav()},{cache});
  const result=post();
  await entered.promise;
  t.mock.timers.tick(100);
  await new Promise(resolve=>setImmediate(resolve));
  t.mock.timers.tick(30);
  const res=await result;
  assert.equal(calls,0);
  assert.equal(res.status,200);
  assert.equal(res.headers.get('x-rs-cache'),'hit');
  assert.deepEqual(Buffer.from(await res.arrayBuffer()),demo());
});

test('a new isolate can recover an existing edge entry without extending unrelated lookups',async t=>{
  t.mock.timers.enable({apis:['setTimeout']});
  let calls=0,entered;
  const cache={match(){
    entered.resolve();
    return new Promise(resolve=>setTimeout(()=>resolve(wav()),340));
  }};
  const {post}=open(t,async()=>{calls++;return wav()},{cache,clock:()=>Date.UTC(2027,0,1)});
  async function request(value){
    entered=Promise.withResolvers();
    const result=post(value);
    await entered.promise;
    t.mock.timers.tick(250);
    await new Promise(resolve=>setImmediate(resolve));
    t.mock.timers.tick(90);
    return (await result).headers.get('x-rs-cache');
  }
  assert.equal(await request(line),'hit');
  assert.equal(calls,0);
  assert.equal(await request({...line,text:'What is under there?'}),'miss');
  assert.equal(calls,1);
});

test('after 15 minutes a stored WAV that takes 680 ms to read still avoids another provider call',async t=>{
  t.mock.timers.enable({apis:['setTimeout']});
  const entered=Promise.withResolvers();
  let now=Date.UTC(2027,0,1),calls=0,delay=false;
  const store=simulatedCache(()=>now);
  const {post}=open(t,async()=>{calls++;return wav()},{clock:()=>now,cache:{
    put:store.put,
    match(key){
      if (!delay) return store.match(key);
      entered.resolve();
      return new Promise(resolve=>setTimeout(()=>resolve(store.match(key)),680));
    },
  }});
  assert.equal((await post()).headers.get('x-rs-cache'),'miss');
  now+=910000;
  delay=true;
  const result=post();
  await entered.promise;
  t.mock.timers.tick(300);
  await new Promise(resolve=>setImmediate(resolve));
  t.mock.timers.tick(380);
  const res=await result;
  assert.equal(calls,1);
  assert.equal(res.headers.get('x-rs-cache'),'hit');
  assert.deepEqual(Buffer.from(await res.arrayBuffer()),demo());
});

test('a slow cache gets extra time only for recent successful writes, within the ledger budget',async t=>{
  t.mock.timers.enable({apis:['setTimeout']});
  let now=Date.UTC(2027,0,1),calls=0,blocked,fail=false;
  const cache={
    match(){ if (blocked) {blocked.resolve();return new Promise(()=>{});} },
    async put(){if (fail) throw Error('no storage');},
  };
  const {post}=open(t,async()=>{calls++;return wav()},{cache,clock:()=>now});
  const a={...line,text:'The scales are yours.'}, b={...line,text:'One more deal.'};
  for(let i=0;i<33;i++){
    now+=60001;
    await post({...line,text:'Count the gold '+(i+1)+'.'});
  }
  fail=true;await post(a);fail=false;
  assert.equal(calls,34);
  async function check(value,budget,wait){
    const before=calls;
    blocked=Promise.withResolvers();
    const request=post(value,{'X-RS-Deadline-Ms':String(now+budget)});
    await blocked.promise;
    t.mock.timers.tick(wait-1);
    await new Promise(resolve=>setImmediate(resolve));
    assert.equal(calls,before);
    t.mock.timers.tick(1);
    assert.equal((await request).status,200);
    assert.equal(calls,before+1);
  }
  await check(b,2300,200); // unknown
  await check(a,2300,200); // failed write
  await check({...line,text:'Count the gold 1.'},2300,200); // oldest of 33
  await check(b,2300,1000);
  await check(b,1100,300); // still reserve 800 ms to synthesize
  now+=86400001;
  await check(b,2300,200); // expired
});

test('a private ticket cannot outlive its deadline during lookup, rate check or synthesis',async t=>{
  const start=Date.UTC(2027,0,1), header='X-RS-Deadline-Ms';
  let now=start,calls=0,reads=0;
  const {env,post}=open(t,async()=>{calls++;now+=50;return wav()},{
    clock:()=>now,cache:{match(){reads++;now+=50;return null;}},
  });
  env.TTS_LIMIT={limit(){now+=50;return {success:true};}};
  const issue=expiry=>post(line,{[header]:String(expiry)});
  for(const malformed of ['-1','1e15','soon',start+','+start])
    assert.equal((await issue(malformed)).status,400);
  assert.equal((await issue(start)).status,504);
  assert.equal(reads,0);
  for(const budget of [50,100,150]){
    now=start;
    assert.equal((await issue(start+budget)).status,504);
    assert.equal(calls,budget===150?1:0);
  }
  assert.equal((await issue(now+151)).status,200);
  assert.equal(calls,2);
});

test('a disconnected caller or a later header cannot extend the local synthesis budget',async t=>{
  const abort=new AbortController();
  let now=Date.UTC(2027,0,1),calls=0;
  const {post,send,env}=open(t,async()=>{calls++;return wav()},{clock:()=>now,timeoutMs:100});
  env.TTS_LIMIT={limit(){now+=101;return {success:true};}};
  assert.equal((await post(line,{'X-RS-Deadline-Ms':String(now+90000)})).status,504);
  env.TTS_LIMIT={limit(){abort.abort();return {success:true};}};
  const res=await send('/tts',{method:'POST',headers:{'Content-Type':'application/json'},
    signal:abort.signal,body:JSON.stringify(line)});
  assert.equal(res.status,504);
  assert.equal(calls,0);
});

test('invalid cache, unsupported Cache API, delayed lookup and failed write never suppress healthy synthesis',async t=>{
  const bad = async()=>{throw Error('outage')};
  for(const cache of [null,{match:bad,put:bad},
    {match:()=>wav(Buffer.alloc(333)),put:bad},
    {match:()=>new Promise(()=>{}),put:bad}]){
    let calls=0;
    const {post}=open(t,async()=>{calls++;return wav()},{cache});
    const res=await post();
    assert.equal(res.status,200);assert.equal(res.headers.get('X-RS-Cache'),'miss');
    assert.equal(calls,1);
  }
});

test('CORS for browser development requires an exact HTTPS origin. OPTIONS is free of synthesis',async t=>{
  const {post,send,env}=open(t,async()=>wav());
  env.ALLOWED_ORIGINS='https://jury.invalid, https://demo.invalid';
  const preflight=(origin,method)=>send('/tts',{method:'OPTIONS',headers:{
    Origin:origin,'Access-Control-Request-Method':method}});
  for(const origin of ['http://jury.invalid','https://jury.invalid.more','null','*'])
    assert.equal((await preflight(origin,'POST')).status,403);
  const approved='https://jury.invalid';
  assert.equal((await preflight(approved,'DELETE')).status,403);
  const reply=await preflight(approved,'POST');
  assert.equal(reply.status,204);
  assert.equal(reply.headers.get('Access-Control-Allow-Origin'),approved);
  assert.equal(reply.headers.get('Access-Control-Allow-Methods'),'POST');
  assert.ok(!reply.headers.get('Access-Control-Allow-Headers').toLowerCase().includes('authorization'));
  const clip=await post(line,{Origin:approved});
  assert.equal(clip.status,200);
  assert.equal(clip.headers.get('Access-Control-Allow-Origin'),approved);
  assert.equal((await post(line,{Origin:'https://other.invalid'})).status,403);
  assert.equal((await post(line,{'X-RS-Language':'ko'})).status,400);
});

test('location limit failures never invoke synthesis, even after an isolate restart',async t=>{
  const {post,env}=open(t,()=>{assert.fail('provider must not be called')});
  env.TTS_LIMIT={limit:async()=>({success:false})};
  assert.equal((await post()).status,429);
  env.TTS_LIMIT={limit:async()=>{throw Error('internal')}};
  const response=await post();
  assert.equal(response.status,503);
  assert.ok(!(await response.text()).includes('internal'));
});
