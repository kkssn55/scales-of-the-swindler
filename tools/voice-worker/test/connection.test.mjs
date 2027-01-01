import test from 'node:test';
import assert from 'node:assert/strict';
import {spawnSync} from 'node:child_process';
import {mkdtempSync, readFileSync, rmSync, writeFileSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {reservation, accountLimits} from '../src/boss-ledger.mjs';
import {voiceRevision} from '../src/english-voice.mjs';

const here = fileURLToPath(new URL('../', import.meta.url));
const inactive = readFileSync(join(here,'wrangler.example.toml'),'utf8');
const voice = readFileSync(join(here,'english/wrangler.toml'),'utf8');
const cli = join(here,'check_connection.py');
const revision = await voiceRevision();
const build = 'proof-only';
const profile = JSON.stringify({endpoint:'https://offline.no-dns.dev/v1/boss', build, revision});
const cfg = {
  ALLOWED_BUILDS:'other,'+build, ALLOWED_PLATFORMS:'windows', BOSS_TALK_BUILDS:build,
  BOSS_ENABLED:'1', BOSS_TALK_ENABLED:'1', BOSS_TTS_ENABLED:'1', LIVE_ENABLED:'1',
  BOSS_CREDITS_ONLY:'1', OVERAGE_DISABLED:'1', BOSS_DAILY_CALLS:'1', BOSS_MONTHLY_CALLS:'1',
  BOSS_MONTHLY_MICRO_USD:'3000', MONTHLY_CHARACTERS:'60',
};
function setup(overrides={}) {
  const values = {...cfg,...overrides};
  return inactive.replace(/^([A-Z_]+) = "[^"]*"/gm,
    (line,key)=>Object.hasOwn(values,key) ? key+' = '+JSON.stringify(values[key]) : line)
    + '\n[[kv_namespaces]]\nbinding = "VOICE_KV"\nid = "'+'0'.repeat(32)+'"\n';
}

function probe(t,{game=setup(),tts=voice,client=profile,proof=false}={},...errors) {
  const dir=mkdtempSync(join(tmpdir(),'rs-pair-'));
  t.after(()=>rmSync(dir,{recursive:true,force:true}));
  const names=['game.toml','tts.toml','client.json'].map(p=>join(dir,p));
  [game,tts,client].forEach((data,i)=>{
    if (data!==null) writeFileSync(names[i],data,{mode:0o600});
  });
  const cmd=['-I','-B',cli,...names,...(proof?['--proof']:[])];
  const out=spawnSync(process.platform==='win32'?'python':'python3',cmd,{encoding:'utf8'});
  assert.equal(out.error,undefined);
  assert.equal(out.stderr,'');
  assert.doesNotMatch(out.stdout,/PRIVATE-NOTE|offline\.no-dns|proof-only|rs-pair-/);
  assert.equal(out.status,errors.length?1:0,out.stdout);
  const r=JSON.parse(out.stdout);
  assert.equal(r.status,errors.length?'BLOCKED':'CONFIG_ONLY');
  assert.equal(r.proofMode,proof);
  assert.equal(r.providerVerified,false);
  assert.equal(r.networkCalls,0);
  for (const flag of errors) assert.ok(r.checks.includes(flag),flag+' '+out.stdout);
}

test('offline check blocks the unchanged starter kit and missing client', t=>{
  probe(t,{game:inactive,client:null}, 'BossTalk.json','VOICE_KV','BOSS_ENABLED','LIVE_ENABLED');
  probe(t,{});
  probe(t,{proof:true},'BOSS_PROOF_BUILD');
  probe(t,{game:setup({BOSS_PROOF_BUILD:build}),proof:true});
  probe(t,{game:setup({BOSS_PROOF_BUILD:build})},'BOSS_PROOF_BUILD');
});

test('preflight matches the deployed English revision and canonical Unity profile', t=>{
  for (const client of [profile.replace(revision,'0'.repeat(64)),profile.replace('offline.no-dns.dev','demo.invalid'),
    profile.replace('https://','http://'),profile.replace('boss"','boss?note=PRIVATE-NOTE"'),
    profile.replace('{','{"arg":"PRIVATE-NOTE",'),profile+'x'.repeat(1024)]) {
    probe(t,{client},'BossTalk.json');
  }
  probe(t,{client:profile+'\r\n'});
  probe(t,{game:setup({ALLOWED_BUILDS:'other',BOSS_TALK_BUILDS:'other',ALLOWED_PLATFORMS:'webgl'})},
    'ALLOWED_BUILDS','BOSS_TALK_BUILDS','windows');
});

test('private topology, English-only setting and speech budget are checked together', t=>{
  const game=setup({BOSS_ENGLISH_ONLY:'0',MONTHLY_CHARACTERS:'59',BOSS_DAILY_CALLS:'10001',
    BOSS_TTS_ENABLED:'0'}).replace('class_name = "VoiceLimit"','class_name = "Other"');
  const tts='routes = ["PRIVATE-NOTE"]\n'+voice.replace('riggedscale-english','other')
    .replace('TTS_LIMIT','OTHER').replace('workers_dev = false','workers_dev = true');
  probe(t,{game,tts},'BOSS_ENGLISH_ONLY','one-full-reply','BOSS_DAILY_CALLS','BOSS_TTS_ENABLED',
    'VOICE_LIMIT','TTS_LIMIT','CARTESIA_TTS','voice.binding-only','voice.public-preview');
  probe(t,{game:setup({MONTHLY_CHARACTERS:'1000001',OVERAGE_DISABLED:1,BOSS_CREDITS_ONLY:'0'})},
    'MONTHLY_CHARACTERS','OVERAGE_DISABLED','BOSS_CREDITS_ONLY');
});

test('positive budgets below the deployed model reservation still block the first turn', t=>{
  for (const model of ['gemini-2.5-flash-lite','gemini-3.1-flash-lite','gemini-3.5-flash-lite']) {
    const amount=reservation(model);
    const pair={...cfg,BOSS_MODEL:model,BOSS_MONTHLY_MICRO_USD:String(amount)};
    assert.equal(accountLimits(pair).budget,amount);
    probe(t,{game:setup(pair)});
    probe(t,{game:setup({...pair,BOSS_MONTHLY_MICRO_USD:String(amount-1)})}, 'one-turn-reservation');
  }
  probe(t,{game:setup({BOSS_MODEL:'other',BOSS_MONTHLY_CALLS:'001'})},'BOSS_MODEL','BOSS_MONTHLY_CALLS');
});

test('diagnostics never include caller paths, malformed values or private settings',t=>{
  probe(t,{game:setup()+'\n[env.private]\nname = "PRIVATE-NOTE"\n'},'game.unsupported-layout');
  probe(t,{tts:voice+'\n[vars]\nNOTE = "PRIVATE-NOTE"\n'},'remove-unexpected-vars');
  probe(t,{game:setup().replace('[vars]','[vars]\nNOTE = "PRIVATE-NOTE"')},'remove-unexpected-vars');
  probe(t,{game:'[PRIVATE-NOTE'},'unreadable-worker-config');
  probe(t,{client:'PRIVATE-NOTE',tts:null},'BossTalk.json','unreadable-worker-config');
  probe(t,{game:'x'.repeat(65537)},'unreadable-worker-config');
});
