// Server-only. Shared by the TTS Worker and the ticketed COM:ON Worker.
// Nothing in the request can select credentials, URLs, voice IDs, models or output options.
export const model = 'sonic-3.6';
export const apiVersion = '2026-08-14';
export const voices = Object.freeze({
  lender: 'b24f41fd-00a3-4cd8-992a-a0c9f13f3ef1',
  appraiser: 'aa2cafe9-97ba-4052-ac3c-875000f95212',
  captain: '55f006ff-520f-4413-8c01-b37d4555b194',
  zealot: '630ed21c-2c5c-41cf-9d82-10a7fd668370',
  devil: '5ee9feff-1265-424a-9d7f-8e4d431a12c7',
});
const output = Object.freeze({container:'wav', encoding:'pcm_s16le', sample_rate:24000});
// The cast revision is pinned by Unity. Delivery is a server-side choice,
// partitioned by the original ledger emotion in both v2 audio caches.
export const bindingUrl = 'https://riggedscale-english.internal/tts';
const measured = Object.freeze({emotion:'mysterious', speed:0.82});
const angry = Object.freeze({emotion:'angry', speed:0.90, volume:1.15});
export const directions = Object.freeze({
  suspicious: Object.freeze({emotion:'mysterious', speed:0.78}),
  calm: measured,
  pleased: measured,
  threatening: angry,
  furious: angry,
  mocking: Object.freeze({emotion:'sarcastic', speed:0.85}),
});

const endpoint = 'https://api.cartesia.ai/tts/bytes';
export const bodyLimit = 1024;
export const wavLimit = 20 * 48000 + 4096;
const mimes = new Set(['audio/wav','audio/wave','audio/x-wav','audio/vnd.wave','application/octet-stream']);

export async function voiceRevision() {
  const identity = JSON.stringify(['en', model, apiVersion, output, voices]);
  const sum = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(identity));
  return Array.from(new Uint8Array(sum), b => b.toString(16).padStart(2, '0')).join('');
}

// Ordinary English punctuation, including typographic apostrophes and em dashes.
// No tags, SSML, cue overrides, URLs, other scripts, or invisible/control characters.
export function englishText(text) {
  return typeof text === 'string' && text.length <= 160 && text.trim() === text &&
    /[A-Za-z]/.test(text) && !/[^A-Za-z0-9 ,.!?'":;%$()&“”‘’…–—-]/u.test(text);
}

export function readVoice(raw) {
  if (typeof raw !== 'string' || raw.length > bodyLimit) return null;
  let body;
  try { body = JSON.parse(raw); } catch { return null; }
  if (!body || typeof body !== 'object' || Array.isArray(body) || Object.keys(body).length !== 2 ||
      !Object.hasOwn(body,'boss') || !Object.hasOwn(body,'text') ||
      typeof body.boss !== 'string' || !Object.hasOwn(voices,body.boss) || !englishText(body.text)) return null;
  // This is a flat document of two strings. JSON.parse alone accepts duplicate fields.
  const names = Array.from(raw.matchAll(/("(?:[^"\\]|\\.)*")\s*:/gu), m => m[1]);
  if (names.length !== 2 || names.some(n => n !== '"boss"' && n !== '"text"')) return null;
  return {boss:body.boss, text:body.text};
}

export function configured(env) {
  return typeof env.CARTESIA_API_KEY === 'string' && /^[\x21-\x7e]+$/.test(env.CARTESIA_API_KEY);
}

export async function readLimited(reply) {
  const len = reply.headers.get('content-length');
  if (!reply.body || (len !== null && (!/^\d+$/.test(len) || +len > wavLimit))) return null;
  const reader = reply.body.getReader(), pieces = [];
  let size = 0;
  try {
    for (;;) {
      const {done,value} = await reader.read();
      if (done) break;
      size += value.byteLength;
      if (size > wavLimit || pieces.length >= 4096) return null;
      pieces.push(value);
    }
    if (len !== null && +len !== size) return null;
    const wav = new Uint8Array(size);
    let at = 0;
    for (const bytes of pieces) { wav.set(bytes,at); at += bytes.byteLength; }
    return wav;
  } finally {
    reader.releaseLock();
  }
}

// Parse RIFF chunks, including padding and optional metadata. Some streamed WAVs
// have unknown RIFF/data lengths until EOF. Resolve only streaming sentinels.
// Reply with a canonical 44-byte header and exactly the original PCM samples.
export function parseWav(bytes) {
  if (!(bytes instanceof Uint8Array) || bytes.length < 46 || bytes.length > wavLimit) return null;
  const d = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  const id = i => d.getUint32(i), u16 = i => d.getUint16(i,true), u32 = i => d.getUint32(i,true);
  const unknown = n => n === 0xffffffff || n === 0;
  if (id(0) !== 0x52494646 || id(8) !== 0x57415645 ||
      (!unknown(u32(4)) && u32(4) !== bytes.length - 8)) return null;
  let fmt = false, part = null;
  for (let p = 12; p < bytes.length;) {
    if (p+8 > bytes.length) return null;
    const tag = id(p), start = p+8;
    let size = u32(p+4);
    if (tag === 0x64617461 && unknown(size) && unknown(u32(4))) size = bytes.length - start;
    const end = start+size;
    p = end+(size&1);
    if (p > bytes.length) return null;
    if (tag === 0x666d7420) {
      if (fmt || size < 16 || u16(start)!==1 || u16(start+2)!==1 || u32(start+4)!==24000 ||
          u32(start+8)!==48000 || u16(start+12)!==2 || u16(start+14)!==16) return null;
      fmt = true;
    } else if (tag === 0x64617461) {
      if (!fmt || part || !size || size%2 || size > 20*48000) return null;
      part = bytes.subarray(start,end);
    }
  }
  if (!part) return null;
  const wav = new Uint8Array(44+part.length), h = new DataView(wav.buffer);
  h.setUint32(0,0x52494646); h.setUint32(4,wav.length-8,true); h.setUint32(8,0x57415645);
  h.setUint32(12,0x666d7420); h.setUint32(16,16,true); h.setUint16(20,1,true);
  h.setUint16(22,1,true); h.setUint32(24,24000,true); h.setUint32(28,48000,true);
  h.setUint16(32,2,true); h.setUint16(34,16,true); h.setUint32(36,0x64617461);
  h.setUint32(40,part.length,true); wav.set(part,44);
  return {wav, pcm:wav.subarray(44)};
}

// Only bounded status codes cross this boundary. Never log request headers, lines,
// upstream bodies, exception messages or redirects. No automatic paid retries.
export async function synthesize(env, line, transport = fetch, timeoutMs = 2300, meta) {
  if (!configured(env)) return {status:503};
  if (!line || typeof line.boss !== 'string' || !Object.hasOwn(voices,line.boss) ||
      !englishText(line.text)) return {status:400};
  if (line.emotion != null && (typeof line.emotion !== 'string' || !Object.hasOwn(directions,line.emotion)))
    return {status:400};
  if (timeoutMs <= 0) return {status:504};
  const controller = new AbortController();
  let timer;
  async function send() {
    const reply = await transport(endpoint, {
      method:'POST', redirect:'manual', signal:controller.signal,
      headers:{
        'Content-Type':'application/json', 'Cartesia-Version':apiVersion,
        Authorization:'Bearer ' + env.CARTESIA_API_KEY,
      },
      body:JSON.stringify({model_id:model, transcript:line.text, language:'en',
        voice:{id:voices[line.boss]}, output_format:output,
        generation_config:line.emotion == null ? undefined : directions[line.emotion]}),
    });
    if (meta) meta.status = reply.status;
    if (reply.status !== 200) return {status:reply.status === 429 ? 429 : 502};
    if (!mimes.has((reply.headers.get('content-type') || '').split(';')[0].trim().toLowerCase()))
      return {status:502};
    const result = parseWav(await readLimited(reply));
    return result ? {status:200,...result} : {status:502};
  }
  try {
    return await Promise.race([send(),new Promise(resolve => {
      timer = setTimeout(() => { resolve({status:504}); controller.abort(); },timeoutMs);
    })]);
  } catch {
    return {status:controller.signal.aborted ? 504 : 502};
  } finally {
    clearTimeout(timer);
    controller.abort();
  }
}
