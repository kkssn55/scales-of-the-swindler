// Offline, operator-only. Install an approved take, never synthesize or fetch one.
import {readFileSync,statSync,mkdirSync,writeFileSync} from 'node:fs';
import {resolve,dirname,join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {parseWav,wavLimit} from '../src/english-voice.mjs';

const folder=resolve(dirname(fileURLToPath(import.meta.url)),'../../../Assets/RiggedScale/Resources/EnglishOpening');
const name='lender_intro_first.bytes';
const usage='node tools/voice-worker/english/pack-opening.mjs --install-approved <lender_intro_first.wav> | --check';

export function opening(wav) {
  const take=parseWav(wav);
  return take && take.pcm.length<=480000 && promptAudio(take.pcm) ? take.wav : null;
}

export function promptAudio(pcm) {
  if (pcm.length<3360) return false;
  const v=new DataView(pcm.buffer,pcm.byteOffset,pcm.byteLength);
  if ([0x52494646,0x4f676753,0x664c6143].includes(v.getUint32(0))) return false;
  // Catch accidental silence and leading gaps, without editing the approved performance.
  let above=0, first=-1;
  for (let i=0;i<v.byteLength;i+=2) {
    if (Math.abs(v.getInt16(i,true))<80) continue;
    if (first<0) first=i;
    if (++above===120) break;
  }
  return above===120 && first<=4800;
}

export function pack(args,destination=folder) {
  const [mode,path]=args;
  const check=mode==='--check' && args.length===1;
  if (!check && (mode!=='--install-approved' || args.length!==2 ||
      !/(?:^|[\\/])lender_intro_first\.wav$/i.test(path))) throw Error(usage);
  const target=join(destination,name);
  const input=check ? target : path;
  const info=statSync(input);
  if (!info.isFile() || info.size>wavLimit) throw Error('Invalid opening file.');
  const raw=readFileSync(input);
  const take=opening(raw);
  if (!take || (check && !raw.equals(take)))
    throw Error('Need canonical 24 kHz mono 16-bit PCM WAV, audible within 100 ms, at most 10 s.');
  if (!check) {
    mkdirSync(destination,{recursive:true});
    writeFileSync(target,take,{flag:'wx',mode:0o600});
  }
  return (take.length-44)/48000;
}

if (process.argv[1] && resolve(process.argv[1])===fileURLToPath(import.meta.url)) {
  try {
    const seconds=pack(process.argv.slice(2));
    console.log('PASS',name,seconds.toFixed(3)+' s. Verify the English line and speaker by ear.');
  } catch (error) {
    console.error(error.code==='EEXIST' ? 'Take already installed. Archive the old file before replacing it.' :
      error.code ? 'Cannot access the opening file. '+usage : error.message);
    process.exitCode=1;
  }
}
