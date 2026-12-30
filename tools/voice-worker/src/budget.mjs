import { bossOperation } from './boss-ledger.mjs';

// Single named SQLite Durable Object. KV is an audio cache, never a budget counter.
// All authorization decisions happen before a provider call. Never refund on an uncertain response.
export function monthlyCap(env) {
  const raw = env.MONTHLY_CHARACTERS;
  return typeof raw === 'string' && /^[1-9][0-9]{0,6}$/.test(raw) && Number(raw) <= 1000000 ?
    Number(raw) : 0;
}

const validHash = (value) => typeof value === 'string' && /^[0-9a-f]{64}$/.test(value);
const deny = (status) => new Response(null, { status });

export class VoiceLimit {
  constructor(state, env) {
    this.storage = state.storage;
    this.sql = state.storage.sql;
    this.env = env;
    this.sql.exec('CREATE TABLE IF NOT EXISTS usage (k TEXT PRIMARY KEY, n INTEGER NOT NULL, expiry INTEGER NOT NULL)');
    this.sql.exec('CREATE INDEX IF NOT EXISTS expired_usage ON usage(expiry)');
  }

  // Only the Worker service binding reaches this method. No external quota or reset route.
  async fetch(request) {
    if (request.method !== 'POST') return deny(405);
    const cap = monthlyCap(this.env);
    if (!cap) return deny(503);
    const data = await request.json();
    const now = Date.now();
    const start = new Date(now);
    const nextMonth = Date.UTC(start.getUTCFullYear(), start.getUTCMonth() + 1, 1);
    const month = 'm' + nextMonth;
    const minute = (Math.floor(now / 60000) + 1) * 60000;
    const day = (Math.floor(now / 86400000) + 1) * 86400000;
    const sql = this.sql;
    const get = (key) => sql.exec('SELECT n FROM usage WHERE k = ?', key).toArray()[0]?.n || 0;
    const add = (key, value, until) => sql.exec(
      'INSERT INTO usage (k,n,expiry) VALUES (?,?,?) ON CONFLICT(k) DO UPDATE SET n = n + excluded.n',
      key, value, until);
    // Charge the request limit inside the same transaction that reserves a
    // judgement or consumes a voice cue. No network gap between the two.
    const admit = () => {
      if (!validHash(data.ip) || !validHash(data.device)) return 400;
      const ip = 'i' + minute + data.ip;
      const device = 'd' + day + data.device;
      sql.exec('DELETE FROM usage WHERE k IN (SELECT k FROM usage WHERE expiry <= ? ORDER BY expiry LIMIT 64)', now);
      if (get(ip) >= 20 || get(device) >= 200) return 429;
      add(ip, 1, minute);
      add(device, 1, day);
      return 204;
    };
    if (typeof data.op === 'string' && data.op.startsWith('boss-')) {
      return bossOperation(this.storage, this.env, data, now, day, nextMonth, get, add, admit);
    }
    if (data.op === 'gate') return deny(this.storage.transactionSync(admit));
    if (data.op === 'charge' && Number.isSafeInteger(data.characters) &&
        data.characters > 0 && data.characters <= 128) {
      return deny(this.storage.transactionSync(() => {
        if (get(month) + data.characters > cap) return 429;
        add(month, data.characters, nextMonth);
        return 204;
      }));
    }
    return deny(400);
  }
}
