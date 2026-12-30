import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync,mkdtempSync,writeFileSync,rmSync} from 'node:fs';
import {join} from 'node:path';
import {tmpdir} from 'node:os';
import {opening,pack} from './pack-opening.mjs';
import {readVoice} from '../src/english-voice.mjs';

function bytes(n=48000,zeros=0) {
  const wav=Buffer.alloc(n+44);
  Buffer.from('52494646e45d000057415645666d74201000000001000100c05d000080bb00000200100064617461c05d0000','hex').copy(wav);
  wav.writeUInt32LE(n+36,4);wav.writeUInt32LE(n,40);
  wav.fill(5,44+zeros);
  return wav;
}

test('approved opening request is English and matches the fixed Korean intro id',()=>{
  const line=readVoice(readFileSync(new URL('opening.json',import.meta.url),'utf8'));
  assert.deepEqual(line,{boss:'lender',text:"Two bars. Two kilos. Your hand's shaking. Want me to ring the bell for you?"});
  const catalog=readFileSync(new URL('../../../Voice/lines.tsv',import.meta.url),'utf8');
  assert.match(catalog,/^lender_intro_first\tko\tlender\tintro\tfirst\tfile\t금 두 덩이에 이 킬로\./m);
});

test('opener requires audible, bounded, mono 24 kHz PCM without a delayed start',()=>{
  assert.equal(opening(bytes(480000)).length,480044);
  for (const bad of [bytes(480002),bytes(48000,4802),bytes(48000,48000),bytes(2000),
    bytes().subarray(0,120),Uint8Array.of(0,1,2)]) assert.equal(opening(bad),null);
  const stereo=bytes();
  stereo.writeUInt16LE(2,22);
  assert.equal(opening(stereo),null);
});

test('explicit private installation preserves samples, checks the staged bytes and never overwrites',t=>{
  const tmp=mkdtempSync(join(tmpdir(),'rs-opening-'));
  t.after(()=>rmSync(tmp,{recursive:true,force:true}));
  const input=join(tmp,'lender_intro_first.wav'), out=join(tmp,'EnglishOpening');
  const args=['--install-approved',input];
  const packed=join(out,'lender_intro_first.bytes');
  writeFileSync(input,bytes());
  assert.throws(()=>pack([],out));
  assert.throws(()=>pack(['--check'],out));
  assert.throws(()=>pack(['--install-approved',join(tmp,'other.wav')],out));
  assert.equal(pack(args,out),1);
  assert.equal(pack(['--check'],out),1);
  assert.deepEqual(readFileSync(packed),bytes());
  assert.throws(()=>pack(args,out),{code:'EEXIST'});
  writeFileSync(packed,bytes(48000,48000));
  assert.throws(()=>pack(['--check'],out));
});
