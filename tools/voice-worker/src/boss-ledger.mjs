import { actions } from './boss-schema.mjs';
import {checkPledge} from './boss-pledge.mjs';

// Model budget and last two accepted lines live in the same SQLite Durable Object as the voice gate.
// No raw IP, installation ID, game state, credentials or recordings are persisted here.
const positive = (value, cap) => typeof value === 'string' && /^[1-9][0-9]{0,7}$/.test(value) &&
  Number(value) <= cap ? Number(value) : 0;
export const accountLimits = env => ({
  daily:positive(env.BOSS_DAILY_CALLS, 10000),
  monthly:positive(env.BOSS_MONTHLY_CALLS, 100000),
  budget:positive(env.BOSS_MONTHLY_MICRO_USD, 10000000),
});
// No refunds. At 8192 input bytes + 512 output tokens, estimate one input token per byte.
// Reserve more for Flash-Lite 3.5 ($0.30 / $2.50 per million, versus $0.25 / $1.50 for 3.1).
// Neither estimate verifies credit balances or replaces provider billing controls.
export const reservation = model => model === 'gemini-3.5-flash-lite' ? 4000 : 3000;

function available(s, h) {
  const remaining = Math.min(2, 3 - h.raises);
  const allowed = actions.filter(type => {
    if (type === 'none') return true;
    if (s.deal_index <= 2 || s.deal_index >= 20 || s.suspicion >= 100) return false;
    if (type === 'raise_stake') return remaining > 0;
    if (type === 'shorten_countdown') return !h.shortened;
    if (type === 'extend_countdown') return !h.extended;
    if (type === 'mercy') return !h.mercy && s.streak_collapse >= 2;
    if (type === 'watch_tag') return !h.watch && s.dominant_tag !== 'none' && s.deals_left_act > 0;
    return true;
  });
  return {recent:h.recent, previous:h.previous, watch:!!h.watch, remaining, allowed};
}

const json = data => new Response(JSON.stringify(data), {headers:{'Content-Type':'application/json'}});
const reject = status => new Response(null, {status});
const digest = s => typeof s === 'string' && /^[a-f0-9]{64}$/.test(s);
const token = s => typeof s === 'string' && /^[a-f0-9]{32}$/.test(s);

export function bossOperation(storage, env, data, now, day, month, get, add, admit) {
  const caps = accountLimits(env);
  if (env.BOSS_ENABLED !== '1' || env.BOSS_CREDITS_ONLY !== '1' ||
      !caps.daily || !caps.monthly || !caps.budget) return reject(503);
  if (!digest(data.device)) return reject(400);
  const sql = storage.sql;
  return storage.transactionSync(() => {
    if (data.op === 'boss-reserve' || data.op === 'boss-audio' || data.op === 'boss-claim-reserve') {
      const status = admit();
      if (status !== 204) return reject(status);
    }
    sql.exec('CREATE TABLE IF NOT EXISTS boss_cache (k TEXT PRIMARY KEY, value TEXT NOT NULL, expiry INTEGER NOT NULL)');
    sql.exec('CREATE INDEX IF NOT EXISTS boss_expiry ON boss_cache(expiry)');
    sql.exec('DELETE FROM boss_cache WHERE k IN (SELECT k FROM boss_cache WHERE expiry <= ? ORDER BY expiry LIMIT 64)', now);
    const read = key => {
      const entry = sql.exec('SELECT value FROM boss_cache WHERE k = ? AND expiry > ?', key, now).toArray()[0];
      return entry ? JSON.parse(entry.value) : null;
    };
    const write = (key, value, until) => sql.exec(
      'INSERT INTO boss_cache (k,value,expiry) VALUES (?,?,?) ON CONFLICT(k) DO UPDATE SET value=excluded.value, expiry=excluded.expiry',
      key, JSON.stringify(value), until);
    if (data.op === 'boss-audio') {
      if (!token(data.cue)) return reject(400);
      const k = 'clip:' + data.device + ':' + data.cue;
      const clip = read(k);
      if (!clip || clip.scope !== data.scope) return reject(404);
      sql.exec('DELETE FROM boss_cache WHERE k = ?', k);
      return json(clip);
    }

    const reserve = () => {
      const reserveMicroUsd = reservation(env.BOSS_MODEL);
      if (get('bd' + day) >= caps.daily || get('bm' + month) >= caps.monthly ||
          get('cost' + month) + reserveMicroUsd > caps.budget) return false;
      add('bd' + day, 1, day);
      add('bm' + month, 1, month);
      add('cost' + month, reserveMicroUsd, month);
      return true;
    };
    const issue = (reply,deadline) => {
      if (!reply.line_ko || !token(data.cue)) return;
      write('clip:' + data.device + ':' + data.cue,
        {actor:data.actor, text:reply.line_ko, emotion:reply.emotion, revision:data.revision, deadline,
         ...(reply.line_en ? {speech:reply.line_en, scope:data.scope} : {})}, now + 3000);
    };
    // One offer per deal, one emergency plea across the whole run. Keep this
    // apart from end-of-deal negotiations so neither can reset the other.
    if (data.op === 'boss-claim-reserve' || data.op === 'boss-claim-answer') {
      const {campaign,deal,phase,id}=data;
      if (!digest(campaign) || !token(id) || !Number.isInteger(deal) || deal<1 || deal>20 ||
          !['offer','last'].includes(phase)) return reject(400);
      const record='run:claim:'+campaign;
      const c=read(record) || {last:0,offer:0,spent:false};
      if (data.op === 'boss-claim-reserve') {
        if (deal<c.last || (phase==='last' ? c.spent : deal<=c.offer)) return reject(409);
        if (!reserve()) return reject(429);
        c.last=deal;
        if (phase==='last') c.spent=true;
        else c.offer=deal;
        c.pending=id;
        c.phase=phase;
        c.until=Math.min(now,data.started ?? now)+2500;
        write(record,c,now+86400000);
        return json({});
      }
      if (c.pending!==id || c.last!==deal || c.phase!==phase || now>=c.until || !data.reply) return reject(409);
      issue(data.reply,c.until);
      delete c.pending; delete c.phase; delete c.until;
      write(record,c,now+86400000);
      return json({});
    }

    const state = data.state;
    if (!token(data.id) || !state || !Number.isInteger(state.run_seed_bucket)) return reject(400);
    // A 0..63 seed bucket is a gameplay hint, not a campaign identity. Keep the
    // legacy key for state-only traffic and clients without a campaign header.
    if (data.campaign !== undefined && !digest(data.campaign)) return reject(400);
    const key = data.campaign ? 'run:talk:' + data.campaign : 'run:' + data.device + ':' + state.run_seed_bucket;
    const old = read(key);
    if (old && data.campaign && old.bucket !== state.run_seed_bucket) return reject(409);
    const h = !old || (!data.campaign && state.deal_index === 1 && old.last > 1 && data.op === 'boss-reserve')
      ? {last:0, calls:0, recent:[], previous:'none', raises:0} : old;
    if (data.op === 'boss-reserve') {
      if (data.campaign) h.bucket = state.run_seed_bucket;
      if (state.deal_index <= h.last || h.calls >= 20) return reject(409);
      // A successful write here does not mean Unity saw the preceding reply.
      // A cancellation, lost response or local cap can all leave an unconfirmed oath.
      // Older clients omit the receipt. Never derive a pledge or its verdict from it.
      const pledge = data.talk && data.receipt !== 'none' ? checkPledge(h, state) : null;
      if (data.talk && data.receipt != null && data.receipt !== 'none' &&
          (!pledge || data.receipt !== pledge.tag + '-' + pledge.status)) return reject(409);
      if (!reserve()) return reject(429);
      const receiving = state.act + (state.deals_left_act === 0 ? 1 : 0);
      if (receiving !== h.act) { h.act = receiving; h.raises = 0; h.watch = false; }
      delete h.pledge;
      h.last = state.deal_index;
      h.calls++;
      h.pending = data.id;
      h.until = Math.min(now, data.started ?? now) + 2500;
      write(key, h, now + 86400000);
      return json({...available(state, h), ...(pledge ? {pledge} : {})});
    }
    if (data.op !== 'boss-accept' || !data.reply) return reject(400);
    if (h.pending !== data.id || state.deal_index !== h.last || now > h.until) return reject(409);
    const opt = available(state, h);
    const reply = data.reply;
    const action = reply.action;
    if (!opt.allowed.includes(action.type)) {
      reply.action = {type:'none', magnitude:0};
      reply.line_ko = '';
    } else if (action.type === 'raise_stake' && action.magnitude > opt.remaining) {
      action.magnitude = opt.remaining;
      reply.line_ko = '';
    }
    switch (reply.action.type) {
      case 'raise_stake': h.raises += reply.action.magnitude; break;
      case 'shorten_countdown': h.shortened = true; break;
      case 'extend_countdown': h.extended = true; break;
      case 'watch_tag': h.watch = true; break;
      case 'mercy': h.mercy = true; break;
    }
    h.previous = reply.action.type;
    const deadline = h.until;
    delete h.pending;
    delete h.until;
    if (reply.line_ko) h.recent = [...h.recent, reply.line_ko].slice(-2);
    if (reply.line_ko && data.pledge && data.pledge === state.dominant_tag &&
        state.deals_left_act > 0 && state.deal_index < 19 && state.tag_uses_act[data.pledge]) {
      h.pledge = {act:state.act, tag:data.pledge, count:state.tag_uses_act[data.pledge]};
    }
    write(key, h, now + 86400000);
    issue(reply,deadline);
    return json(reply);
  });
}
