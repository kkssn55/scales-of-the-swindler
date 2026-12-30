// Private Node simulator only. Never import this module from the deployed Worker or from Unity.
// No real bindings, requests, audio recordings, or credentials. Traffic is intercepted in memory.
import {DatabaseSync} from 'node:sqlite';
import {handle, configure, VoiceLimit} from '../src/index.mjs';
import spec from '../src/reactions.generated.mjs';

export const example = {
  boss_id:'loan_shark', act:1, deal_index:3, debt_g:640, debt_delta_last:-120, suspicion:45,
  suspicion_delta_last:15, last_outcome:'success', streak_success:2, streak_collapse:0,
  tag_uses_act:{magnet:2, ice:1}, dominant_tag:'magnet', rewind_uses_run:1,
  counter_active:false, player_style:{greed:0.7, caution:0.3, variety:0.4},
  deals_left_act:1, run_seed_bucket:17,
};
export const response = (type='raise_stake', magnitude=1, line_ko='빚이 640골드군. 판돈을 올리지.') =>
  ({line_ko, emotion:'threatening', action:{type, magnitude}, reason_tag:'debt'});
export const fixtureBindings = {
  BOSS_ENGLISH_ONLY: '0', // Explicitly test the legacy protocol.
  BOSS_ENABLED:'1', BOSS_CREDITS_ONLY:'1', BOSS_DAILY_CALLS:'100', BOSS_MONTHLY_CALLS:'1000',
  BOSS_MONTHLY_MICRO_USD:'3000000', BOSS_MODEL:'gemini-2.5-flash-lite',
  GEMINI_API_KEY:'no-network', MONTHLY_CHARACTERS:'1000000',
  ALLOWED_BUILDS:'test-ko', ALLOWED_PLATFORMS:'linux,webgl', ALLOWED_ORIGINS:'https://game.invalid',
};
export const voiceBindings = {
  BOSS_TTS_ENABLED:'1', LIVE_ENABLED:'1', OVERAGE_DISABLED:'1', CARTESIA_API_KEY:'no-network',
  VOICE_PROFILE:JSON.stringify({model:'sonic-3', api_version:spec.provider.api_version,
    speakers:Object.fromEntries(spec.actors.map((s, k) =>
      [s, {voice_id:'00000000-0000-4000-8000-'+String(k+1).padStart(12,'0'), speed:1}]))}),
};
export const revision = (await configure(voiceBindings.VOICE_PROFILE)).revision;
export const defaultHeaders = {
  'Content-Type':'application/json', 'CF-Connecting-IP':'192.0.2.61',
  'X-RS-Device':'1'.repeat(32), 'X-RS-Platform':'linux', 'X-RS-Build':'test-ko', 'X-RS-Language':'ko',
};
export const candidate = value => ({candidates:[{finishReason:'STOP',
  content:{parts:[{text:typeof value === 'string' ? value : JSON.stringify(value)}]}}]});
export function offline(overrides = {}) {
  const db = new DatabaseSync(':memory:');
  const storage = {
    sql:{exec(query, ...args) {
      const rows = db.prepare(query).all(...args);
      return {toArray:() => rows};
    }},
    transactionSync(fn) {
      db.exec('BEGIN IMMEDIATE');
      try { const result=fn(); db.exec('COMMIT'); return result; }
      catch (e) { db.exec('ROLLBACK'); throw e; }
    },
  };
  const kv = new Map();
  const env = {...fixtureBindings, VOICE_KV:{get:k=>kv.get(k), put:(k,v)=>kv.set(k,v)}, ...overrides};
  const ledger = new VoiceLimit({storage}, env);
  if (!Object.hasOwn(overrides,'VOICE_LIMIT')) env.VOICE_LIMIT = {idFromName:k=>k, get:k=>k==='ko-account-v1' ?
    {fetch:(url,init)=>ledger.fetch(new Request(url,init))} : null};
  const requests = [];
  async function send(state, answer = response(), headers = {}, path = '/v1/boss') {
    const pending = [];
    const req = new Request('https://private.invalid'+path, {
      method:'POST', headers:{...defaultHeaders,...headers},
      body:state == null ? null : typeof state==='string' || state instanceof Uint8Array ? state : JSON.stringify(state),
    });
    const res = await handle(req, env, {waitUntil:p=>pending.push(p)}, async (url, init) => {
      const body=JSON.parse(init.body);
      requests.push({url,body,init});
      if (typeof answer === 'function') return answer(url, body, init);
      return Response.json(candidate(answer));
    });
    await Promise.all(pending);
    return res;
  }
  return {send, requests, kv, env, db, close:()=>db.close()};
}
