// Loopback only. A one-process canary is generated in memory, never printed or saved.
// The injected transport never opens a provider connection and produces no speech.
import test from 'node:test';
import assert from 'node:assert/strict';
import {once} from 'node:events';
import {createServer, request as http} from 'node:http';
import {randomBytes} from 'node:crypto';
import {execFileSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {createProxy} from './server.mjs';
import {parseWav, voiceRevision, voices, wavLimit} from '../src/english-voice.mjs';

delete process.env.CARTESIA_API_KEY;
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

async function open(t,transport,opts={}) {
  const server = createProxy({transport,...opts});
  server.listen(0,'127.0.0.1');
  await once(server,'listening');
  t.after(()=>{delete process.env.CARTESIA_API_KEY;server.close();server.closeAllConnections();});
  const base='http://127.0.0.1:'+server.address().port;
  process.env.CARTESIA_API_KEY=randomBytes(24).toString('hex');
  function post(value=line,headers={},path='/v1/boss/voice'){
    return fetch(base+path,{method:'POST',headers:{'Content-Type':'application/json',...headers},
      body:typeof value==='string'||Buffer.isBuffer(value)?value:JSON.stringify(value)});
  }
  return {post,base,server};
}

test('POST boss + text over real HTTP reaches precisely the five pinned Sonic 3.6 voices, in English',async t=>{
  let count=0;
  assert.deepEqual(Object.keys(voices),['lender','appraiser','captain','zealot','devil']);
  assert.equal(new Set(Object.values(voices)).size,5);
  assert.equal(await voiceRevision(),proof);
  const {post,base}=await open(t,async (url,init)=>{
    const boss=Object.keys(voices)[count++];
    assert.equal(url,'https://api.cartesia.ai/tts/bytes');
    assert.equal(init.method,'POST');
    assert.equal(init.redirect,'manual');
    assert.equal(init.headers['Cartesia-Version'],'2026-08-14');
    assert.ok(init.headers.Authorization==='Bearer '+process.env.CARTESIA_API_KEY);
    assert.ok(!init.body.includes(process.env.CARTESIA_API_KEY));
    assert.deepEqual(JSON.parse(init.body),{model_id:'sonic-3.6',language:'en',voice:{id:voices[boss]},
      transcript:line.text,output_format:{container:'wav',encoding:'pcm_s16le',sample_rate:24000}});
    return wav(demo(true),'audio/x-wav; rate=24000');
  });
  assert.deepEqual(await (await fetch(base+'/healthz')).json(),{ready:true});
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

test('loopback upstream receives a fixed English request and streams chunked WAV back to a real HTTP client',async t=>{
  let fields,auth=false;
  const upstream=createServer((req,res)=>{
    const data=[];
    req.on('data',part=>data.push(part)).on('end',()=>{
      fields=JSON.parse(Buffer.concat(data));
      auth=req.headers.authorization==='Bearer '+process.env.CARTESIA_API_KEY;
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
  const {post}=await open(t,(_,init)=>fetch(url,init));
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
  const {base,post}=await open(t,()=>{calls++;return wav()});
  delete process.env.CARTESIA_API_KEY;
  assert.equal((await fetch(base+'/healthz')).status,503);
  assert.equal((await post()).status,503);
  process.env.CARTESIA_API_KEY=' ';
  assert.equal((await post()).status,503);
  assert.equal(calls,0);
});

test('refuse extra/duplicate fields, wrong language and malformed, encoded or too large requests',async t=>{
  let calls=0;
  const {base,post}=await open(t,()=>{calls++;return wav()});
  const bad=[null,[],1,false,{},[],line.text,'{','{"boss":"captain","boss":"lender","text":"Hello"}',
    '{"boss":"lender","text":"A","\\u0074ext":"B"}',Buffer.from([0xff,0xd8]),
    ...['','Lender','__proto__','toString','demon','lender ',null,{},['lender']].map(boss=>({...line,boss})),
    ...[null,{},[],12,'',' ',' Fine.','No. ','금괴','Gold 한 개','<break/>','hello\nthere',
      'a'.repeat(161),'123...','이름?', 'Hi\u0000', 'Hi\u202e.'].map(text=>({...line,text})),
    ...['url','api_key','voice_id','voice','model_id','language','output_format','__proto__'].map(x=>({...line,[x]:'extra'}))];
  for (const b of bad) assert.equal((await post(b)).status,400);
  assert.equal((await post(' '.repeat(1025))).status,413);
  const over = await new Promise((resolve,reject)=>{
    const req=http(base+'/tts',{method:'POST',headers:{'content-type':'application/json'}},res=>{
      res.resume();resolve(res.statusCode);
    });
    req.on('error',reject);req.write(' '.repeat(1000));req.end(JSON.stringify(line));
  });
  assert.equal(over,413);
  assert.equal((await post(line,{'Content-Type':'text/plain'})).status,415);
  assert.equal((await post(line,{'Content-Encoding':'gzip'})).status,415);
  assert.equal((await post(line,{Origin:'https://foreign.invalid'})).status,403);
  for (const name of ['Authorization','X-Api-Key','Cartesia-Api-Key','X-Cartesia-Api-Key','X-RS-Revision'])
    assert.equal((await post(line,{[name]:'unwanted'})).status,403);
  for (const type of ['application/json; charset="utf-8', 'application/json; charset=utf-8"'])
    assert.equal((await post(line,{'Content-Type':type})).status,415);
  assert.equal((await post(line,{},'/tts?boss=devil')).status,404);
  assert.equal((await fetch(base+'/tts')).status,405);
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
    const secret=process.env.CARTESIA_API_KEY;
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
  const {post}=await open(t,intercept);
  for (const code of [502,429,502,502,502,502,502,502]){
    const r=await post();assert.equal(r.status,code);
    const safe=await r.text()+JSON.stringify([...r.headers]);
    assert.ok(!safe.includes(process.env.CARTESIA_API_KEY)&&!safe.includes(line.text));
  }
  assert.equal((await post()).status,200);assert.equal(count,9);
});

test('one paid attempt per identical in-flight pair. Bound concurrency, cache TTL and rate',async t=>{
  let unlock,now=0,calls=0;
  const wait=new Promise(resolve=>unlock=resolve);
  const {post,server}=await open(t,async()=>{calls++;await wait;return wav()},{now:()=>now});
  // Wait for the first three bodies before racing the third distinct line.
  // The order in which loopback sockets are scheduled is not guaranteed.
  let incoming=0;
  const ready=new Promise(resolve=>server.on('request',req=>req.once('end',()=>{
    if (++incoming===3) setImmediate(resolve);
  })));
  const group=[post(),post(),post({...line,boss:'devil'})];
  await ready;
  const other=await post({...line,boss:'zealot'});unlock();
  assert.equal(other.status,429);
  const responses=await Promise.all(group);
  assert.deepEqual(responses.map(r=>r.headers.get('x-rs-cache')).sort(),['miss','miss','shared']);
  assert.equal(calls,2);
  for(let i=0;i<10;i++)assert.equal((await post({...line,text:'Item '+i})).status,200);
  assert.equal((await post({...line,text:'Another.'})).status,429);
  now=60000;
  assert.equal((await post()).headers.get('x-rs-cache'),'hit');
  now=600001;
  assert.equal((await post()).headers.get('x-rs-cache'),'miss');
  assert.equal(calls,13);
});

test('the deadline covers the response body, even if a stream never closes',async t=>{
  let signal;
  const {post}=await open(t,async(_,init)=>{
    signal=init.signal;
    return wav(new ReadableStream({start(c){c.enqueue(demo());}}));
  },{timeoutMs:40});
  assert.equal((await post()).status,504);assert.ok(signal.aborted);
});

test('Unity config emits only public metadata without a server secret',()=>{
  const run=execFileSync(process.execPath,[fileURLToPath(new URL('./server.mjs',import.meta.url)),
    '--config','https://private.invalid/v1/boss','english-1'],{encoding:'utf8',env:{}});
  assert.deepEqual(JSON.parse(run),{endpoint:'https://private.invalid/v1/boss',build:'english-1',revision:proof});
});
