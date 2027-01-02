// Private module Worker. Use a service binding from the game Worker.
// No Node runtime, startup I/O, credentials in the request, or public proxy routes.
import {bindingUrl, bodyLimit, configured, directions, parseWav, readLimited, readVoice, synthesize, voiceRevision}
  from '../src/english-voice.mjs';

const jsonType = /^application\/json(?:\s*;\s*charset=(?:utf-8|"utf-8"))?$/i;
const errors = {400:'invalid_request',403:'forbidden',404:'not_found',405:'method_not_allowed',
  413:'body_too_large',415:'expected_json',429:'rate_limited',502:'synthesis_failed',
  503:'not_configured',504:'synthesis_timeout'};
const voicePaths = new Set(['/tts','/v1/boss/voice']);
const allowHeaders = 'Content-Type, X-RS-Revision, X-RS-Language';
const forbidden = ['authorization','x-api-key','cartesia-api-key','x-cartesia-api-key'];
const ttl = 86400;
const encoder = new TextEncoder();

async function read(request) {
  const length=request.headers.get('Content-Length');
  if (length!==null && (!/^\d+$/.test(length) || Number(length)>bodyLimit)) return 413;
  if (!request.body) return 400;
  const reader=request.body.getReader();
  const bytes=new Uint8Array(bodyLimit);
  let size=0;
  try {
    for (;;) {
      const {value,done}=await reader.read();
      if (done) break;
      if (size+value.byteLength>bodyLimit) {
        reader.cancel().catch(()=>{});
        return 413;
      }
      bytes.set(value,size);
      size+=value.byteLength;
    }
    if (length!==null && size!==Number(length)) return 400;
    return readVoice(new TextDecoder('utf-8',{fatal:true}).decode(bytes.subarray(0,size))) || 400;
  } catch { return 400; }
  finally { reader.releaseLock(); }
}

async function keyFor(origin,revision,line) {
  // Keep the original ledger enum even for moods that share a preset.
  const id=JSON.stringify([revision,line.boss,line.text,line.emotion]);
  const hash=await crypto.subtle.digest('SHA-256',encoder.encode(id));
  const name=Array.from(new Uint8Array(hash),b=>b.toString(16).padStart(2,'0')).join('');
  return new Request(origin+'/.rs-private/en-v2/'+name);
}

// Cache API entries live in the serving Cloudflare location. No user headers or
// origin response headers are stored. A definite miss returns immediately.
// Reserve the normal 800 ms synthesis budget before granting extra time to a
// cold lookup or a WAV known to have been stored successfully.
async function cached(cache,key,remainingMs,lookupLimit) {
  if (!cache || remainingMs<=0) return null;
  const limit=Math.max(200,Math.min(lookupLimit,remainingMs-800));
  let timer;
  try {
    return await Promise.race([
      (async()=>{
        const response=await cache.match(key);
        if (response?.status!==200 || response.headers.get('Content-Type')!=='audio/wav') return null;
        return parseWav(await readLimited(response))?.wav ?? null;
      })(),
      new Promise(resolve=>{timer=setTimeout(()=>resolve(null),Math.min(limit,remainingMs));}),
    ]);
  } catch { return null; }
  finally { clearTimeout(timer); }
}

function save(cache,key,wav,ctx,written) {
  if (!cache || !ctx?.waitUntil) return;
  try {
    const entry=new Response(wav.slice(),{headers:{
      'Content-Type':'audio/wav','Cache-Control':'public, max-age='+ttl,
    }});
    ctx.waitUntil(cache.put(key,entry).then(written).catch(()=>{}));
  } catch { /* The caller already has a valid clip. */ }
}

// Keep only timestamps and opaque hashes in an isolate. Never share promises,
// request streams, user text or secrets between Worker invocations. The game
// Worker's ledger, not this local burst guard, enforces its global budget.
export function createVoiceHandler({transport=fetch,clock=Date.now,timeoutMs=2300,cache}={}) {
  const starts=[], active=new Set(), storedUntil=new Map();
  function remember(digest) {
    storedUntil.delete(digest);
    if (storedUntil.size>=32) storedUntil.delete(storedUntil.keys().next().value);
    storedUntil.set(digest,clock()+ttl*1000);
  }
  let revision,firstLookup=true;
  return async function handle(request,env,ctx) {
    const headers=new Headers({'Cache-Control':'no-store','X-Content-Type-Options':'nosniff',Vary:'Origin'});
    const emotion=request.headers.get('X-RS-Emotion');
    function json(status,payload={error:errors[status]}) {
      headers.set('Content-Type','application/json; charset=utf-8');
      if (status===429) headers.set('Retry-After','1');
      return new Response(JSON.stringify(payload),{status,headers});
    }
    function audio(wav,source) {
      headers.set('Content-Type','audio/wav');
      headers.set('X-RS-Cache',source);
      headers.set('X-RS-Revision',revision);
      if (emotion!==null) headers.set('X-RS-Emotion',emotion);
      return new Response(wav,{status:200,headers});
    }
    try {
      const url=new URL(request.url), h=request.headers;
      if (url.protocol!=='https:' || url.search || url.hash) return json(404);
      if (forbidden.some(k=>h.has(k))) return json(403);
      const origin=h.get('Origin');
      if (origin!==null) {
        const allowed=String(env.ALLOWED_ORIGINS||'').split(',').map(s=>s.trim());
        if (!origin.startsWith('https://') || (origin!==url.origin && !allowed.includes(origin))) return json(403);
        headers.set('Access-Control-Allow-Origin',origin);
        headers.set('Access-Control-Expose-Headers','X-RS-Revision, X-RS-Cache');
      }
      if (request.method==='GET' && url.pathname==='/healthz')
        return configured(env) ? json(200,{ready:true}) : json(503);
      if (!voicePaths.has(url.pathname)) return json(404);
      if (request.method==='OPTIONS' && origin!==null) {
        if (h.get('Access-Control-Request-Method')!=='POST') return json(403);
        headers.set('Access-Control-Allow-Methods','POST');
        headers.set('Access-Control-Allow-Headers',allowHeaders);
        headers.set('Access-Control-Max-Age','3600');
        return new Response(null,{status:204,headers});
      }
      if (request.method!=='POST') { headers.set('Allow','POST');return json(405); }
      if (!jsonType.test(h.get('Content-Type')||'') || h.has('Content-Encoding')) return json(415);
      if (h.has('X-RS-Language') && h.get('X-RS-Language')!=='en') return json(400);
      // Internal game binding only. Plain POST /tts keeps its local timeout.
      // A supplied time can shorten that window but can never extend it.
      const expires=h.get('X-RS-Deadline-Ms');
      if (expires!==null && !/^[1-9]\d{12}$/.test(expires)) return json(400);
      // There are no public routes. Only the private /tts binding sets this
      // header. A standalone two-field POST stays in its own undirected bucket.
      if (emotion!==null) {
        if (url.href!==bindingUrl || origin!==null || expires===null ||
            h.get('X-RS-Language')!=='en' || !h.has('X-RS-Revision')) return json(403);
        if (!Object.hasOwn(directions,emotion)) return json(400);
      }
      const deadline=Math.min(clock()+timeoutMs,expires===null ? Infinity : Number(expires));
      const expired=()=>clock()>=deadline || request.signal?.aborted;
      const line=await read(request);
      if (typeof line==='number') return json(line);
      // A disabled secret must also disable cache hits. Only the Worker binding is authoritative.
      if (!configured(env)) return json(503);
      if (expired()) return json(504);
      revision ??= await voiceRevision();
      if (h.has('X-RS-Revision') && h.get('X-RS-Revision')!==revision) return json(403);
      line.emotion=emotion;
      const key=await keyFor(url.origin,revision,line);
      const store=cache===undefined ? globalThis.caches?.default : cache;
      // An isolate restart loses only this timing hint. Every response still
      // requires the current binding and a fresh lookup plus WAV validation.
      const digest=key.url.slice(-64);
      const recent=storedUntil.get(digest)>clock();
      const lookupLimit=recent ? 1000 : firstLookup ? 500 : 200;
      firstLookup=false;
      const hit=await cached(store,key,deadline-clock(),lookupLimit);
      if (expired()) return json(504);
      if (hit) {
        remember(digest);
        return audio(hit,'hit');
      }
      const now=clock();
      while (starts.length && starts[0]<=now-60000) starts.shift();
      if (active.has(key.url) || active.size>=2 || starts.length>=12) return json(429);
      active.add(key.url);
      try {
        if (env.TTS_LIMIT) {
          const {success}=await env.TTS_LIMIT.limit({key:'english-voice'});
          if (!success) return json(429);
        }
        const left=deadline-clock();
        if (left<=0 || request.signal?.aborted) return json(504);
        starts.push(clock());
        const result=await synthesize(env,line,transport,left);
        if (result.status!==200) return json(result.status);
        if (expired()) return json(504);
        save(store,key,result.wav,ctx,()=>remember(digest));
        return audio(result.wav,'miss');
      } finally { active.delete(key.url); }
    } catch { return json(503); }
  };
}

const handle=createVoiceHandler();
export default {
  async fetch(request,env,ctx) { return handle(request,env,ctx); },
};
