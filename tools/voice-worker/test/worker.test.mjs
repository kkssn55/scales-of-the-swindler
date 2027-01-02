import assert from 'node:assert/strict';
import { test } from 'node:test';
import { DatabaseSync } from 'node:sqlite';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { mkdtempSync, readFileSync, writeFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { handle, configure, assemble, VoiceLimit } from '../src/index.mjs';
import spec from '../src/reactions.generated.mjs';

const body = { template_id: 'boss1_judge_success_amount', params: { amount: 330, debt: 412 } };
const raw = JSON.stringify(body);
const config = {
  model: 'sonic-3', api_version: spec.provider.api_version, speakers: Object.fromEntries(
    spec.actors.map((k, i) => [k, { voice_id: '00000000-0000-4000-8000-' + String(i + 1).padStart(12, '0'), speed: 1 }]))
};
config.speakers.lender.speed = .93;
config.speakers.lender.emotion = 'calm';
const profile = JSON.stringify(config);
const { revision } = await configure(profile);
test('only the supported Sonic emotion names reach the recording and live voice routes', async () => {
  assert.equal(new Set(spec.provider.emotions).size,58);
  for (const mood of [...spec.provider.emotions,'serious','bad_voice',null,'',4]) {
    const copy=JSON.parse(profile);
    copy.speakers.lender.emotion=mood;
    const result=await configure(JSON.stringify(copy));
    assert.equal(!!result,spec.provider.emotions.includes(mood));
  }
});
const signal = new Int16Array(5000).fill(150).buffer;
const edge = 'https://voice.invalid/v1/voice';
const requestHeaders = {
  'Content-Type': 'application/json', 'CF-Connecting-IP': '192.0.2.1',
  'X-RS-Device': '1'.repeat(32), 'X-RS-Platform': 'linux', 'X-RS-Build': 'test-ko',
  'X-RS-Language': 'ko', 'X-RS-Revision': revision,
};

function storage(test) {
  // The actual production SQL and transactional path run against in-memory SQLite.
  const db = new DatabaseSync(':memory:');
  test.after(() => db.close());
  return {
    sql: { exec(query, ...args) { const rows = db.prepare(query).all(...args); return { toArray: () => rows }; } },
    transactionSync(fn) {
      db.exec('BEGIN IMMEDIATE');
      try { const result = fn(); db.exec('COMMIT'); return result; }
      catch (e) { db.exec('ROLLBACK'); throw e; }
    },
    rows: () => db.prepare('SELECT * FROM usage').all(),
  };
}

function setup(test, extra = {}) {
  const stats = { calls: [], get: 0, put: 0, charged: 0, gated: 0 };
  const kv = new Map();
  const sqlStore = storage(test);
  const env = {
    BOSS_ENGLISH_ONLY: '0', // Explicitly test the legacy protocol.
    LIVE_ENABLED: '1', OVERAGE_DISABLED: '1', MONTHLY_CHARACTERS: '1000000',
    ALLOWED_BUILDS: 'test-ko', ALLOWED_PLATFORMS: 'linux,webgl',
    ALLOWED_ORIGINS: 'https://game.invalid', VOICE_PROFILE: profile,
    CARTESIA_API_KEY: 'local-placeholder',
    VOICE_KV: {
      async get(key, mode) { stats.get++; assert.equal(mode, 'arrayBuffer'); return kv.get(key) || null; },
      async put(key, value, opts) {
        stats.put++; assert.equal(typeof opts.expirationTtl, 'number'); kv.set(key, value);
      }
    }, ...extra,
  };
  const budget = new VoiceLimit({ storage: sqlStore }, env);
  env.VOICE_LIMIT = {
    idFromName: (s) => s,
    get(id) {
      assert.equal(id, 'ko-account-v1');
      return { fetch: (url, init) => {
        const payload = JSON.parse(init.body);
        if (payload.op === 'gate') stats.gated++;
        else stats.charged++;
        return budget.fetch(new Request(url, init));
      } };
    },
  };
  async function provider(url, init) {
    stats.calls.push([url, init]);
    return new Response(signal.slice(0), { headers: { 'Content-Type': 'audio/pcm' } });
  }
  const send = async (b = raw, headers = {}, custom = provider, url = edge, method = 'POST') => {
    const pending = [];
    const req = new Request(url, { method, headers: { ...requestHeaders, ...headers },
      body: method !== 'POST' ? null : typeof b === 'string' ? b : JSON.stringify(b) });
    const response = await handle(req, env, { waitUntil: (p) => pending.push(p) }, custom);
    await Promise.all(pending);
    return response;
  };
  return { env, send, kv, stats, rows: sqlStore.rows, budget };
}

test('Korean file batch and Worker use the same cast and configuration fingerprint', () => {
  const temp = mkdtempSync(join(tmpdir(), 'rigged-voice-test-'));
  try {
    const tool = fileURLToPath(new URL('../../voice.py', import.meta.url));
    const speakers = JSON.parse(readFileSync(new URL('../../../Voice/speakers.json', import.meta.url)));
    for (const k of spec.actors) Object.assign(speakers[k], config.speakers[k]);
    const privateCast = join(temp, 'private.json');
    writeFileSync(privateCast, JSON.stringify(speakers));
    const run = (command, ...args) => {
      const result = spawnSync('python3', [tool, command, '--model', config.model, '--cast', privateCast,
        '--out', join(temp, command), ...args], { encoding: 'utf8' });
      assert.equal(result.status, 0, result.stderr);
    };
    run('live-config', '--build', 'test-ko', '--endpoint', edge);
    run('batch');
    const publicConfig = JSON.parse(readFileSync(join(temp, 'live-config/VoiceLive.json')));
    const offline = JSON.parse(readFileSync(join(temp, 'batch/batch.json')));
    assert.equal(offline.api_version, spec.provider.api_version);
    assert.equal(offline.cast, publicConfig.cast);
    assert.equal(offline.count, 212);
    assert.equal(publicConfig.revision, revision);
    assert.deepEqual(Object.keys(publicConfig).sort(), ['build','cast','endpoint','revision','templates']);
    assert.deepEqual(JSON.parse(readFileSync(join(temp, 'live-config/worker-profile.json'))), config);
  } finally {
    rmSync(temp, { recursive: true, force: true });
  }
});

test('17 templates use only their own integer keys and reject unknown, duplicate and invalid input', () => {
  assert.equal(spec.templates.length, 17);
  for (const t of spec.templates) {
    const p = Object.fromEntries(t.params.map((k) => [k, spec.ranges[k][1]]));
    const serialized = JSON.stringify({ template_id: t.template_id, params: p });
    const line = assemble(serialized);
    assert.equal(line.actor, t.speaker);
    assert.equal(line.body, serialized);
    assert(!line.text.includes('{'));
    for (const key of t.params) {
      const [lo, hi] = spec.ranges[key];
      for (const bad of [lo - 1, hi + 1, 0.5, true, null, '12', {}, [], undefined])
        assert.equal(assemble(JSON.stringify({template_id:t.template_id, params:{...p, [key]:bad}})), null);
    }
  }
  for (const input of ['null', '{', '[]', '{}', '0', '{"text":"x"}',
    '{"template_id":"anything","params":{"amount":0}}',
    raw.replace('330', '3.30e2'), raw.replace('330', '12,"amount":3'),
    raw.replace('"debt":412', '"text":"test"'), raw.replace('"amount"', '"__proto__"'),
    JSON.stringify({ ...body, transcript: '외부 대사' }), JSON.stringify({ ...body, params: [] })])
    assert.equal(assemble(input), null, input);
});

test('exact payload, model, server credentials and speaker. KV hit never charges twice', async (t) => {
  const { send, stats, rows, kv } = setup(t);
  const a = await send();
  assert.equal(a.status, 200);
  assert.equal(a.headers.get('X-RS-Cache'), 'miss');
  assert.equal(a.headers.get('X-RS-Revision'), revision);
  assert.deepEqual(await a.arrayBuffer(), signal);
  const b = await send({ params: { debt: 412, amount: 330 }, template_id: body.template_id });
  assert.equal(b.headers.get('X-RS-Cache'), 'hit');
  assert.deepEqual(await b.arrayBuffer(), signal);
  assert.equal(kv.size, 1);
  assert.equal(stats.calls.length, 1);
  assert.equal(stats.charged, 1);
  assert.equal(stats.gated, 2);
  assert.equal(stats.put, 1);
  const [url, init] = stats.calls[0];
  assert.equal(url, 'https://api.cartesia.ai/tts/bytes');
  assert.equal(init.redirect, 'manual');
  assert.equal(init.headers.Authorization, 'Bearer local-placeholder');
  assert.equal(init.headers['Cartesia-Version'], config.api_version);
  const sent = JSON.parse(init.body);
  assert.deepEqual(sent.voice, { id: config.speakers.lender.voice_id });
  assert.deepEqual(sent.generation_config, { speed: .93, emotion: 'calm' });
  assert.equal(sent.transcript, '여기 330골드. 장부엔 아직 412골드일세.');
  assert.equal(sent.language, 'ko');
  assert.deepEqual(sent.output_format, {container:'raw', encoding:'pcm_s16le', sample_rate:24000});
  assert.equal(rows().find((r) => r.k.startsWith('m')).n, Array.from(sent.transcript).length);
  assert(!JSON.stringify(rows()).includes('192.0.2.1'));
  assert(!JSON.stringify(rows()).includes('1'.repeat(32)));
});

test('only HTTPS, one route, allowlisted builds, platforms, language and CORS', async (t) => {
  const { send, stats } = setup(t);
  const web = { 'X-RS-Platform': 'webgl', Origin: 'https://game.invalid' };
  for (const h of [
    { 'X-RS-Device': '' }, { 'X-RS-Revision': 'old' }, {'CF-Connecting-IP':''},
    { 'X-RS-Platform': 'macos' }, { 'X-RS-Platform': 'webgl' },
    { 'X-RS-Build': 'old' }, { ...web, Origin:'null' }, { ...web, Origin:'https://other.invalid' }])
    assert.equal((await send(raw, h)).status, 403);
  assert.equal((await send(raw, { 'X-RS-Language':'en' })).status, 400);
  assert.equal((await send(raw, { 'Content-Type':'text/plain' })).status, 415);
  assert.equal((await send('x'.repeat(500))).status, 413);
  assert.equal((await send(raw, {}, undefined, edge+'?text=a')).status, 404);
  assert.equal((await send(raw, {}, undefined, edge.replace('https:','http:'))).status, 404);
  assert.equal((await send(raw, {}, undefined, edge, 'GET')).status, 405);
  assert.equal((await send({ ...body, text: 'x' })).status, 400);
  const pre = await send(raw, web, undefined, edge, 'OPTIONS');
  assert.equal(pre.status, 204);
  assert.equal(pre.headers.get('Access-Control-Allow-Origin'), web.Origin);
  assert.equal(stats.gated, 0);
  assert.equal((await send(raw, web)).status, 200);
});

test('KV store failure is non-fatal. Unavailable reads and rate storage fail closed', async (t) => {
  const { send, env, stats } = setup(t);
  env.VOICE_KV.put = async () => { throw Error('KV full'); };
  assert.equal((await send()).status, 200);
  env.VOICE_KV.get = async () => { throw Error('KV unavailable'); };
  assert.equal((await send()).status, 503);
  env.VOICE_LIMIT = undefined;
  assert.equal((await send()).status, 503);
  assert.equal(stats.calls.length, 1);
});

test('failed upstream, overlong, wrong format and silent streams do not reach the player or KV', async (t) => {
  const { send, kv } = setup(t);
  const response = (n, type = 'audio/pcm') => () => new Response(new Uint8Array(n), {headers:{'Content-Type':type}});
  for (const f of [() => new Response('provider details', { status: 401 }), response(2), response(7001),
    () => Response.redirect('https://elsewhere.invalid/never-follow', 302),
    response(4000), response(900000), response(6000,'text/html'), () => { throw Error('provider details'); }]) {
    const r = await send(raw, {}, f);
    assert(r.status >= 500);
    assert.equal(await r.text(), '');
  }
  assert.equal(kv.size, 0);
});

test('20 per IP per UTC minute including hits', async (t) => {
  t.mock.timers.enable({apis:['Date'],now:Date.UTC(2026,11,27,0,0,5)});
  const { send, stats } = setup(t);
  for (let n=0;n<20;n++) assert.equal((await send()).status, 200);
  assert.equal((await send(raw,{'X-RS-Device':'2'.repeat(32)})).status, 429);
  assert.equal(stats.calls.length,1);
  t.mock.timers.tick(60000);
  assert.equal((await send()).status,200);
});

test('200 per installation across addresses per UTC day', async (t) => {
  t.mock.timers.enable({apis:['Date'],now:Date.UTC(2026,11,27,0,0,5)});
  const { send, stats } = setup(t);
  for(let n=0;n<200;n++)
    assert.equal((await send(raw,{'CF-Connecting-IP':'192.0.2.'+(n+1)})).status,200);
  assert.equal((await send(raw,{'CF-Connecting-IP':'192.0.2.201'})).status,429);
  t.mock.timers.tick(86400000);
  assert.equal((await send()).status,200);
  assert.equal(stats.calls.length,1);
});

test('concurrent generation stays within the exact monthly cap, cache hits survive and UTC month rolls', async (t) => {
  t.mock.timers.enable({apis:['Date'],now:Date.UTC(2026,11,31,23,58)});
  const n = Array.from(assemble(raw).text).length;
  const { send, stats } = setup(t,{MONTHLY_CHARACTERS:String(n*2)});
  const requests = Array.from({length:12}, (_,i) => send({ ...body, params: { amount:330+i, debt:412 } }));
  const responses = await Promise.all(requests);
  assert.equal(responses.filter(x=>x.status===200).length,2);
  assert.equal(responses.filter(x=>x.status===429).length,10);
  assert.equal(stats.calls.length,2);
  const hit = responses.findIndex(x=>x.status===200);
  assert.equal((await send({...body,params:{amount:330+hit,debt:412}})).headers.get('X-RS-Cache'),'hit');
  t.mock.timers.tick(180000);
  assert.equal((await send({...body,params:{amount:500,debt:412}})).status,200);
});

test('not configured, overage unknown, invalid profile or increased cap never synthesizes', async (t) => {
  for(const changed of [{LIVE_ENABLED:'0'},{OVERAGE_DISABLED:'0'},{MONTHLY_CHARACTERS:'1000001'},
    {MONTHLY_CHARACTERS:''},{CARTESIA_API_KEY:undefined},{VOICE_PROFILE:'{}'},
    {VOICE_PROFILE:profile.replace('sonic-3','sonic-latest')}]) {
    const {send,stats}=setup(t,changed);
    assert.equal((await send()).status,503);
    assert.equal(stats.calls.length,0);
  }
});
