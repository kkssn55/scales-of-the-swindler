// Node 24. Default: local Worker handler, real SQLite logic, in-memory transport, zero external calls.
import {readFileSync, writeFileSync, mkdirSync} from 'node:fs';
import {join, resolve} from 'node:path';
import {fileURLToPath} from 'node:url';
import {randomUUID} from 'node:crypto';
import {setTimeout as pause} from 'node:timers/promises';
import {samples} from './boss-samples.mjs';
import {speakers, decision, actions, emotions, reasons} from './src/boss-schema.mjs';

const lineTable = new URL('../../Voice/lines.tsv',import.meta.url);
export function fileLines() {
  const lines=readFileSync(lineTable,'utf8').trim().split(/\r?\n/);
  return new Map(lines.slice(1).map(line=>{
    const v=line.split('\t');
    return [v[0],v[6].match(/^[^.!?…]+[.!?…]?/u)[0].trim()];
  }));
}

function mockReply(x, table) {
  // A fragment of an approved, existing file line, not a synthetic model answer.
  const line_id=speakers[x.state.act-1]+'_judge_'+x.cue;
  const text=table.get(line_id);
  if(!text) throw Error('Missing approved line '+line_id);
  const emotion=['calm','suspicious','mocking','furious','pleased','threatening',
    'mocking','calm','suspicious','furious'][Number(x.id.slice(-2))-1];
  const reason=['outcome','tag_repeat','outcome','suspicion','greed','greed',
    'caution','collapse_streak','rewind','outcome'][Number(x.id.slice(-2))-1];
  return {line_id, body:{line_ko:text,emotion,action:x.fixture,reason_tag:reason}};
}

function proxySettings(env) {
  if(env.BOSS_REVIEW_APPROVED!=='1'||!/^https:\/\/[a-z0-9.-]+\/v1\/boss$/.test(env.BOSS_REVIEW_ENDPOINT||'') ||
      !/^[a-zA-Z0-9._-]{1,64}$/.test(env.BOSS_REVIEW_BUILD||'')) throw Error('Private review endpoint not enabled.');
  const id=randomUUID().replaceAll('-','');
  return {endpoint:env.BOSS_REVIEW_ENDPOINT, headers:{
    'Content-Type':'application/json', 'X-RS-Language':'ko', 'X-RS-Platform':'linux',
    'X-RS-Device':id, 'X-RS-Build':env.BOSS_REVIEW_BUILD,
  }};
}

function readResult(raw, state, file) {
  // The public decision resolver emits a blank only together with the explicit file header.
  const o=JSON.parse(raw);
  if(file && o.line_ko!=='') throw Error('Invalid fallback response');
  const temp=file?{...o,line_ko:'저울.'}:o;
  const checked=decision(JSON.stringify(temp),state);
  if(!checked?.line_ko || checked.action.type!==o.action.type ||
    checked.action.magnitude!==o.action.magnitude || o.line_ko!==(file?'':checked.line_ko) ||
    !emotions.includes(o.emotion) || !actions.includes(o.action.type) || !reasons.includes(o.reason_tag))
    throw Error('Unexpected proxy response');
  return checked;
}

export async function simulate(options={}) {
  const live=options.proxy===true;
  const remote=live?proxySettings(process.env):null;
  const table=live?null:fileLines();
  const f=live?null:(await import('./test/boss-fixture.mjs')).offline();
  const rows=[], states=samples();
  const requests=[];
  let stopped=false;
  try {
    for(const c of states){
      const mock=live?null:mockReply(c,table);
      const row={id:c.id,source:live?'proxy_unverified':'offline_file_excerpt',
        scene:c.scene,title:c.title,boss:c.state.boss_id,deal:c.state.deal_index,
        status:0,file_fallback:false,source_line:mock?.line_id||'',line_ko:'',emotion:'',
        action:'',magnitude:0,reason_tag:'',inspection:'',state:c.state};
      if(stopped) { row.inspection='skipped_after_error'; rows.push(row); continue; }
      if(live && rows.length>0) await pause(3200);
      try {
        const result=live ? await fetch(remote.endpoint,{method:'POST',redirect:'error',signal:AbortSignal.timeout(2500),
          headers:remote.headers,body:JSON.stringify(c.state)}) :
          await f.send(c.state,mock.body,{'CF-Connecting-IP':'192.0.2.'+c.state.act});
        row.status=result.status;
        if(!result.ok) throw Error('Proxy declined sample');
        row.file_fallback=result.headers.get('X-RS-Fallback')==='file';
        const raw=await result.text();
        if(raw.length>2048) throw Error('Oversize decision');
        const o=readResult(raw,c.state,row.file_fallback);
        row.line_ko=row.file_fallback?'':o.line_ko;
        row.emotion=o.emotion;
        row.action=o.action.type;
        row.magnitude=o.action.magnitude;
        row.reason_tag=o.reason_tag;
        row.inspection=row.file_fallback?'check_fallback':live?'human_review_required':'protocol_only';
        if(!live) {
          const actual=f.requests.at(-1).body;
          const parsed=JSON.parse(actual.contents[0].parts[0].text);
          requests.push({id:c.id,role:actual.systemInstruction.parts[0].text,context:parsed});
          if(JSON.stringify(parsed.state)!==JSON.stringify(c.state)||row.action!==c.fixture.type ||
             row.magnitude!==c.fixture.magnitude) throw Error('Fixture mismatch at '+c.id);
        }
      } catch(e) {
        if(!live) throw e;
        // No retries, error text or attempts to change the account. Leave a partial report.
        row.inspection='stopped_on_error';
        stopped=true;
      }
      rows.push(row);
    }
  } finally { if(f) f.close(); }
  const count=k=>Object.fromEntries([...new Set(rows.map(r=>r[k]))].map(x=>[x,rows.filter(r=>r[k]===x).length]));
  const summary={mode:live?'private_proxy_unverified':'offline_protocol_only',total:rows.length,
    success:rows.filter(x=>x.status===200&&x.inspection!=='stopped_on_error').length,
    by_boss:count('boss'),actions:count('action'),inspection:count('inspection'),
    external_calls:live?'check_server_ledger':0,quality_reviewed:false};
  return {summary,rows,requests};
}

// UTF-8 with BOM for spreadsheet review. No network destinations, keys, prompts or device IDs are exported.
const cell = x => {
  let s=typeof x==='object'?JSON.stringify(x):String(x);
  if(typeof x==='string' && /^\s*[=+\-@]/u.test(s)) s="'"+s;
  return '"'+s.replaceAll('"','""')+'"';
};
export function saveReview(path, result) {
  mkdirSync(path,{recursive:true});
  const {summary,rows}=result;
  const keys=Object.keys(rows[0]);
  const csv=[keys,...rows.map(row=>keys.map(k=>row[k]))].map(r=>r.map(cell).join(',')).join('\r\n');
  writeFileSync(join(path,'Review-50.csv'),'\ufeff'+csv+'\r\n');
  writeFileSync(join(path,'Review-50.json'),JSON.stringify({summary,rows},null,2)+'\n');
  const shell=readFileSync(new URL('./review-boss.html',import.meta.url),'utf8');
  const data=JSON.stringify({summary,rows}).replaceAll('<','\\u003c').replaceAll('>','\\u003e').replaceAll('&','\\u0026');
  writeFileSync(join(path,'Review-50.html'),shell.replace('__SCALES_BOSS_REVIEW__',()=>data));
  writeFileSync(join(path,'States-50.jsonl'),rows.map(r=>JSON.stringify(r.state)).join('\n')+'\n');
}

if(process.argv[1]&&fileURLToPath(import.meta.url)===resolve(process.argv[1])){
  const args=process.argv.slice(2);
  if(args[0]!=='--out'||!args[1]||args[1].startsWith('-')||args.length>3||
     (args.length===3&&args[2]!=='--through-proxy')) throw Error('Usage: node simulate-boss.mjs --out DIRECTORY [--through-proxy]');
  const result=await simulate({proxy:args[2]==='--through-proxy'});
  saveReview(args[1],result);
  console.log(JSON.stringify(result.summary,null,2));
  if(result.summary.success!==50) process.exitCode=1;
}
