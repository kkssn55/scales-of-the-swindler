import test from 'node:test';
import assert from 'node:assert/strict';
import {mkdtempSync,readFileSync,writeFileSync,rmSync,mkdirSync,existsSync,symlinkSync} from 'node:fs';
import {dirname,join} from 'node:path';
import {tmpdir} from 'node:os';
import {script,plan,install,check} from './pack-boss.mjs';
import {voices} from '../src/english-voice.mjs';

// Numeric PCM fixtures exist under the test runner's private temp directory
// only. They never enter the project or the delivery folder.
function fixture(samples,seed=1,delay=0) {
  const w=Buffer.alloc(44+samples*2);
  w.write('RIFF',0); w.writeUInt32LE(w.length-8,4); w.write('WAVEfmt ',8);
  w.writeUInt32LE(16,16); w.writeUInt16LE(1,20); w.writeUInt16LE(1,22);
  w.writeUInt32LE(24000,24); w.writeUInt32LE(48000,28); w.writeUInt16LE(2,32);
  w.writeUInt16LE(16,34); w.write('data',36); w.writeUInt32LE(samples*2,40);
  for(let i=delay;i<samples;i++)w.writeInt16LE((i%2?1:-1)*(200+seed),44+2*i);
  return w;
}
function setup(t) {
  const base=mkdtempSync(join(tmpdir(),'scales-pack-'));
  t.after(()=>rmSync(base,{recursive:true,force:true}));
  const source=join(base,'input'),target=join(base,'build');
  function put(row,bytes) {
    const file=join(source,row.file);
    mkdirSync(dirname(file),{recursive:true});
    writeFileSync(file,bytes);
  }
  return {source,target,put};
}
const info=await script();

test('the hand-off uses 124 existing captions in the same order and only five assigned actors',t=>{
  const {target}=setup(t);
  plan(info,target);
  const jobs=JSON.parse(readFileSync(join(target,'Navi-124.json')));
  assert.equal(jobs.lines.length,124);
  assert.equal(jobs.lines.filter(l=>l.max_ms===780).length,20);
  assert.equal(jobs.lines.filter(l=>l.max_ms===1000).length,30);
  assert.equal(jobs.lines.filter(l=>l.category==='ending').length,4);
  assert.equal(jobs.lines.filter(l=>l.boss==='devil').length,28);
  assert.equal(Object.keys(voices).length,5);
  for(const l of jobs.lines) {
    assert.equal(l.voice_id,voices[l.boss]);
    assert.equal(l.file,'en/'+l.boss+'/'+l.id+'.wav');
    assert.match(l.subtitle_ko,/[가-힣]/);
    assert.doesNotMatch(l.text,/[가-힣]/);
  }
  assert.equal(readFileSync(join(target,'Navi-124.csv'),'utf8').trim().split('\n').length,125);
  assert.throws(()=>plan(info,target),/new output folder/);
});

test('full export round trips with hashes, placement, passage limits and repeat phrasing',t=>{
  const {source,target,put}=setup(t);
  for(const [i,line] of info.lines.entries()) {
    const repeat=line.boss==='appraiser' && line.text==='Again.';
    put(line,repeat?fixture(18720,367):fixture(line.max_ms*24,i));
  }
  assert.equal(install(info,source,target),124);
  assert.equal(check(info,target),124);
  const index=JSON.parse(readFileSync(join(target,'EnglishBoss/manifest.json')));
  assert.equal(index.entries.length,124);
  assert.ok(existsSync(join(target,'EnglishOpening/lender_intro_first.bytes')));
  assert.ok(!existsSync(join(target,'EnglishBoss/lender_intro_first.bytes')));
  assert.throws(()=>install(info,source,target),/new output folder/);
  const file=join(target,'EnglishBoss/'+info.lines[1].id+'.bytes');
  const raw=readFileSync(file);
  raw[110]^=1;
  writeFileSync(file,raw);
  assert.throws(()=>check(info,target),/index/);
});

test('selection is explicit, requires the entrance, and cannot include unknown or cross-assigned files',t=>{
  const {source,target,put}=setup(t);
  put(info.lines[1],fixture(10000));
  assert.throws(()=>install(info,source,target,true),/opening/);
  put(info.lines[0],fixture(10000));
  assert.throws(()=>install(info,source,target,true),/Duplicate audio/);
  put(info.lines[0],fixture(10001));
  assert.throws(()=>install(info,source,target),/Missing approved/);
  assert.equal(install(info,source,target,true),2);
  assert.equal(check(info,target,true),2);
  assert.throws(()=>check(info,target),/Missing approved/);
  put({file:'en/lender/other.wav'},fixture(8000));
  assert.throws(()=>install(info,source,target,true),/Unknown/);
});

test('invalid timing, delayed speech and untrusted links fail before writing an output',t=>{
  const {source,target,put}=setup(t);
  put(info.lines[0],fixture(3000));
  for(const max of [780,1000,10000]) {
    const line=info.lines.find((l,i)=>i>0 && l.max_ms===max);
    put(line,fixture(max*24+1));
    assert.throws(()=>install(info,source,target,true),/Over/);
    put(line,fixture(max*24,max));
  }
  put(info.lines[0],fixture(3600,1,2401));
  assert.throws(()=>install(info,source,target,true),/Invalid/);
  put(info.lines[0],fixture(6000,1,2400));
  if(process.platform!=='win32') {
    const third=info.lines[3];
    symlinkSync(join(source,info.lines[0].file),join(source,third.file));
    assert.throws(()=>install(info,source,target,true),/regular/);
  }
  assert.ok(!existsSync(target));
});
