// Local desktop proxy. Node 22+; no packages, .env loader, CLI key or browser SDK.
import {createServer} from 'node:http';
import {createHash} from 'node:crypto';
import {pathToFileURL} from 'node:url';
import {bodyLimit, configured, readVoice, synthesize, voiceRevision} from '../src/english-voice.mjs';

const revision = await voiceRevision();
const allowedType = /^application\/json(?:\s*;\s*charset=(?:utf-8|"utf-8"))?$/i;
const errors = {400:'invalid_request',403:'forbidden',404:'not_found',405:'method_not_allowed',
  413:'body_too_large',415:'expected_json',429:'rate_limited',502:'synthesis_failed',
  503:'not_configured',504:'synthesis_timeout'};

function respond(res,status,body,extra = {}) {
  if (res.destroyed || res.writableEnded) return;
  const data = body ?? JSON.stringify({error:errors[status]});
  res.writeHead(status, {
    'Cache-Control':'no-store', 'X-Content-Type-Options':'nosniff',
    'Content-Type':'application/json; charset=utf-8', 'Content-Length':Buffer.byteLength(data),
    ...extra,
  });
  res.end(data);
}

// An incomplete payload must never trigger synthesis. Bound chunked bodies as well.
async function read(req,res) {
  const chunks = [];
  let size = 0;
  for await (const part of req.iterator({destroyOnReturn:false})) {
    size += part.length;
    if (size > bodyLimit) {
      respond(res,413,null,{Connection:'close'});
      req.resume();
      return null;
    }
    chunks.push(part);
  }
  if (!req.complete) return null;
  try { return readVoice(new TextDecoder('utf-8',{fatal:true}).decode(Buffer.concat(chunks))); }
  catch { return null; }
}

export function createProxy({transport=fetch,timeoutMs=2300,now=Date.now} = {}) {
  const cache = new Map(), pending = new Map(), calls = [];
  // No raw text on disk or in cache keys. A restart clears all success entries.
  async function speak(line,res) {
    if (!configured(process.env)) return respond(res,503);
    const key = createHash('sha256').update(JSON.stringify(line)).digest('hex');
    const t = now();
    for (const [k,v] of cache) if (v.until<=t) cache.delete(k);
    const cached = cache.get(key);
    const send = (wav,hit) => respond(res,200,wav,{
      'Content-Type':'audio/wav','X-RS-Cache':hit,'X-RS-Revision':revision,
    });
    if (cached) return send(cached.wav,'hit');
    let task = pending.get(key);
    const shared = !!task;
    if (!task) {
      while (calls.length && calls[0]<=t-60000) calls.shift();
      if (calls.length>=12 || pending.size>=2) return respond(res,429);
      calls.push(t);
      task = synthesize(process.env,line,transport,timeoutMs).then(result => {
        if (result.status===200) {
          // At most 16 bounded clips, up to 10 minutes. Failures are never cached.
          if (cache.size>=16) cache.delete(cache.keys().next().value);
          cache.set(key,{wav:result.wav,until:now()+600000});
        }
        return result;
      }).finally(()=>pending.delete(key));
      pending.set(key,task);
    }
    const result = await task;
    if (result.status!==200) return respond(res,result.status);
    send(result.wav,shared?'shared':'miss');
  }

  async function dispatch(req,res) {
    const port=req.socket.localPort;
    const allowed = new Set(['127.0.0.1:'+port, 'localhost:'+port]);
    if (port===80) { allowed.add('127.0.0.1'); allowed.add('localhost'); }
    // No wildcard CORS. Reject DNS rebinding, cross-site posts and client credentials.
    if (!allowed.has(req.headers.host) ||
        ['authorization','x-api-key','cartesia-api-key','x-cartesia-api-key'].some(k => req.headers[k]!==undefined) ||
        (req.headers['x-rs-revision']!==undefined && req.headers['x-rs-revision']!==revision) ||
        (req.headers.origin !== undefined && req.headers.origin !== 'http://'+req.headers.host))
      return respond(res,403);
    if (req.url==='/healthz' && req.method==='GET')
      return configured(process.env) ? respond(res,200,'{"ready":true}') : respond(res,503);
    if (req.url!=='/v1/boss/voice' && req.url!=='/tts') return respond(res,404);
    if (req.method!=='POST') return respond(res,405,null,{Allow:'POST'});
    if (!allowedType.test(req.headers['content-type'] || '') || req.headers['content-encoding'] !== undefined)
      return respond(res,415);
    if (Number(req.headers['content-length'])>bodyLimit)
      return respond(res,413,null,{Connection:'close'});
    const line=await read(req,res);
    if (!line || res.destroyed) return respond(res,400);
    await speak(line,res);
  }
  const server = createServer({maxHeaderSize:8192,requestTimeout:5000,headersTimeout:5000,
    connectionsCheckingInterval:1000},(req,res)=>{dispatch(req,res).catch(()=>respond(res,400));});
  server.maxConnections=32;
  server.setTimeout(6000,s=>s.destroy());
  return server;
}

async function main() {
  // The only config Unity needs for the existing, protected Worker. Not a secret.
  if (process.argv[2]==='--config') {
    const [endpoint,build]=process.argv.slice(3);
    const url=new URL(endpoint);
    if (process.argv.length!==5 || endpoint!=='https://'+url.hostname+'/v1/boss' ||
        !/^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$/.test(url.hostname) ||
        !build || !/^[a-zA-Z0-9._-]{1,48}$/.test(build)) throw new Error();
    console.log(JSON.stringify({endpoint,build,revision}));
    return;
  }
  const port=process.env.PORT ?? '8787';
  if (process.argv.length!==2 || !/^[1-9]\d{0,4}$/.test(port) || Number(port)>65535) throw new Error();
  const server=createProxy();
  server.on('error',()=>{console.error('Unable to bind loopback port.'); process.exitCode=1;});
  server.listen(Number(port),'127.0.0.1',()=>{
    console.log('Local English voice proxy on http://127.0.0.1:'+port+'/v1/boss/voice');
    if (!configured(process.env)) console.warn('Server environment variable CARTESIA_API_KEY is missing or invalid. Voice requests will return 503.');
  });
}
if (process.argv[1] && import.meta.url===pathToFileURL(process.argv[1]).href) {
  main().catch(()=>{console.error('Invalid server options. See README.');process.exitCode=1;});
}
