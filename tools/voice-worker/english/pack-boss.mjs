// Local production tool. Never calls a service, reads a credential, or synthesizes audio.
import {createHash} from 'node:crypto';
import {readFileSync,writeFileSync,mkdirSync,lstatSync,readdirSync,existsSync} from 'node:fs';
import {dirname,resolve,join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {voices,model,voiceRevision,englishText,wavLimit,parseWav} from '../src/english-voice.mjs';
import {promptAudio} from './pack-opening.mjs';
import {reviewPage} from './review-desk.mjs';

const here=dirname(fileURLToPath(import.meta.url));
const root=resolve(here,'../../..');
const intro='lender_intro_first';
const maxIndex=32768;
const digest=b=>createHash('sha256').update(b).digest('hex');
const read=p=>readFileSync(p,'utf8').replaceAll('\r\n','\n');
const assert=(ok,error)=>{ if(!ok) throw Error(error); };
const table=s=>{
  const [header,...rows]=s.trimEnd().split('\n');
  const names=header.split('\t');
  return rows.map(row=>{
    const values=row.split('\t');
    assert(values.length===names.length,'Malformed TSV.');
    return Object.fromEntries(names.map((name,i)=>[name,values[i]]));
  });
};

export async function script() {
  const core=join(root,'Assets/RiggedScale/Core/Voice');
  const ko=table(read(join(root,'Voice/lines.tsv'))).filter(line=>Object.hasOwn(voices,line.speaker));
  const source=read(join(root,'Voice/english-boss.tsv'));
  const en=table(source);
  const script=digest(source);
  const catalog=read(join(core,'Dialogue.Generated.cs')).match(/CatalogHash = "([a-f0-9]{64})"/)?.[1];
  const cast=await voiceRevision();
  const pinned=read(join(core,'EnglishBossPack.cs'));
  const revision=read(join(core,'../BossAI/BossTalk.cs'));
  assert(catalog && pinned.includes('ScriptHash = "'+script+'"') &&
    revision.includes('EnglishRevision = "'+cast+'"'),'Stale script or cast. Review the new takes first.');
  assert(en.length===124 && ko.length===124 && new Set(en.map(l=>l.line_id)).size===124,'Unexpected line count.');
  const lines=ko.map(({line_id:id,speaker:boss,text:subtitle_ko,category,max_ms},i)=>{
    const text=en[i].text;
    assert(en[i].line_id===id && id.startsWith(boss+'_') && /^[a-z0-9_]+$/.test(id) &&
      englishText(text),'Invalid recording row '+id);
    const limit=Number(max_ms)||10000;
    assert(category==='inspect' ? limit===780 : category==='bark' ? limit===1000 : limit===10000,
      'Unapproved playback window '+id);
    return {id,boss,voice_id:voices[boss],text,subtitle_ko,category,max_ms:limit,file:'en/'+boss+'/'+id+'.wav'};
  });
  const front=JSON.parse(read(join(here,'opening.json')));
  assert(lines[0].id===intro && front.boss===lines[0].boss && front.text===lines[0].text,'Opening mismatch.');
  return {schema:1,lang:'en',model,cast,catalog,script,lines};
}

function fresh(target) {
  assert(!existsSync(target),'Use a new output folder. Existing takes were not overwritten.');
  mkdirSync(target,{recursive:false});
}

export function plan(info, target) {
  // The delivered HTML receives only the local take validators, never
  // the Worker source, transport code or any environment bindings.
  const desk=reviewPage(info,{intro,wavLimit,assert,parseWav,promptAudio,approvedAudio,bytesFile,manifest,validate});
  fresh(target);
  writeFileSync(join(target,'Navi-Review.html'),desk,{flag:'wx'});
  const columns=['id','boss','voice_id','text','subtitle_ko','category','max_ms','file'];
  const csv=[columns.join(','),...info.lines.map(l=>columns.map(k=>'"'+String(l[k]).replaceAll('"','""')+'"').join(','))];
  writeFileSync(join(target,'Navi-124.csv'),'\uFEFF'+csv.join('\r\n')+'\r\n',{flag:'wx'});
  writeFileSync(join(target,'Navi-124.json'),JSON.stringify({...info,rate:24000,channels:1,encoding:'pcm_s16le'},null,2)+'\n',{flag:'wx'});
}

function readBounded(file,limit) {
  const st=lstatSync(file);
  assert(st.isFile() && st.size>0 && st.size<=limit,'Missing, oversized or non-regular take.');
  return readFileSync(file);
}
function bytesFile(row) {
  return (row.id===intro?'EnglishOpening':'EnglishBoss')+'/'+row.id+'.bytes';
}
function approvedAudio(line,raw) {
  const parsed=parseWav(raw);
  assert(parsed,'Invalid WAV for '+line.id);
  assert(promptAudio(parsed.pcm),'Invalid or delayed onset for '+line.id);
  const bytes=parsed.wav, samples=parsed.pcm.byteLength/2;
  assert(samples<=line.max_ms*24,'Over '+line.max_ms+' ms for '+line.id);
  return {bytes,samples};
}
function take(line,raw,canonical) {
  const {bytes,samples}=approvedAudio(line,raw);
  assert(!canonical || raw.equals(bytes),'Invalid WAV container for '+line.id);
  return {bytes,entry:{id:line.id,samples,sha256:digest(bytes)}};
}
function dir(path) {
  assert(lstatSync(path).isDirectory(),'The recording tree must use regular folders.');
  return readdirSync(path).filter(name=>!name.endsWith('.meta'));
}
function manifest(info,entries) {
  const {schema,lang,model,cast,catalog,script}=info;
  return {schema,lang,model,cast,catalog,script,source:'navi-approved',entries};
}

// Only a reviewed selection can be incomplete. The first click always has a take.
function validate(info,entries,selection) {
  assert(entries.length>0 && entries[0].id===intro,'The opening take is required.');
  assert(selection || entries.length===info.lines.length,'Missing approved takes. Use --selection only for a partial pack.');
  const used=new Map();
  for(const entry of entries) {
    const line=info.lines.find(l=>l.id===entry.id);
    const prev=used.get(entry.sha256);
    assert(!prev || prev.boss===line.boss && prev.text===line.text,'Duplicate audio. Check the speaker and recording assignment.');
    used.set(entry.sha256,line);
  }
}

export function install(info,folder,target,selection=false) {
  const permitted=new Set(info.lines.map(l=>l.file));
  for(const boss of dir(join(folder,'en'))) {
    assert(Object.hasOwn(voices,boss),'Unassigned speaker in en/.');
    for(const f of dir(join(folder,'en',boss))) {
      assert(permitted.has('en/'+boss+'/'+f),'Unknown file in the recording folder.');
    }
  }
  const takes=[];
  for(const line of info.lines) {
    const path=join(folder,line.file);
    if(!existsSync(path))continue;
    takes.push({path:bytesFile(line),...take(line,readBounded(path,wavLimit),false)});
  }
  const entries=takes.map(t=>t.entry);
  validate(info,entries,selection);
  fresh(target);
  for(const d of ['EnglishOpening','EnglishBoss'])mkdirSync(join(target,d));
  for(const t of takes)writeFileSync(join(target,t.path),t.bytes,{flag:'wx'});
  writeFileSync(join(target,'EnglishBoss/manifest.json'),JSON.stringify(manifest(info,entries))+'\n',{flag:'wx'});
  return check(info,target,selection);
}

export function check(info,target,selection=false) {
  const recorded=JSON.parse(readBounded(join(target,'EnglishBoss/manifest.json'),maxIndex));
  const files=new Set();
  for(const d of ['EnglishOpening','EnglishBoss'])
    for(const f of dir(join(target,d))) files.add(d+'/'+f);
  files.delete('EnglishBoss/manifest.json');
  const entries=[];
  for(const line of info.lines) {
    const path=bytesFile(line);
    if(!files.delete(path))continue;
    const raw=readBounded(join(target,path),wavLimit);
    entries.push(take(line,raw,true).entry);
  }
  assert(files.size===0,'Unexpected files in the pack.');
  validate(info,entries,selection);
  assert(JSON.stringify(recorded)===JSON.stringify(manifest(info,entries)),'Pack does not match the approved index.');
  return entries.length;
}

if(process.argv[1] && resolve(process.argv[1])===fileURLToPath(import.meta.url)) {
  try {
    const info=await script();
    const args=process.argv.slice(2);
    const selection=args.at(-1)==='--selection';
    if(selection)args.pop();
    const [mode,folder,target]=args;
    if(mode==='--plan' && args.length===2 && !selection){
      plan(info,folder);
      console.log('Ready: 124 English boss cues for 5 assigned voices. No audio generated.');
    } else if(mode==='--pack-approved' && args.length===3) {
      console.log('Verified approved WAVs:',install(info,folder,target,selection));
    } else if(mode==='--check' && args.length===2) {
      console.log('Verified installed WAVs:',check(info,folder,selection));
    } else throw Error('Use --plan <new-dir>, --pack-approved <input> <new-dir> [--selection], or --check <dir> [--selection]');
  } catch(e) {
    console.error(e.code || e.message);
    process.exitCode=1;
  }
}
