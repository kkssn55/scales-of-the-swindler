/* Embedded by pack-boss.mjs. The generated page never loads this file at runtime. */
const $=id=>document.getElementById(id);
const names={lender:'고리대금업자',appraiser:'감정사',captain:'선장',zealot:'광신도',devil:'악마'};
const scenes={intro:'등장',judge:'판정',inspect:'거래 직전 검사',bark:'카운트다운',ending:'엔딩'};
const labels={approve:'승인',check:'검수 대기',retake:'재녹음',absent:'미입고',bad:'파일 오류'};
const slots=info.lines.map((line,i)=>({line,i,memo:'',state:'absent'}));
const byFile=new Map(slots.map(s=>[s.line.id+'.wav',s]));
let current=slots[0],visible=slots,url=null,reading=false;
const audio=$('sound');
const changed=()=>{$('genuine').checked=false;};
const text=(id,value)=>{$(id).textContent=value;};
const status=value=>text('status',value);
const approvedSlots=()=>slots.filter(s=>s.state==='approve'&&!s.duplicate);
const state=s=>s.duplicate?'bad':s.state;
for(const [key,label] of Object.entries(names))$('actor').add(new Option(label,key));
function gate() {
  const n=approvedSlots().length;
  const why=reading?'파일 검사 중입니다.':state(slots[0])!=='approve'?'첫 대사 lender_intro_first.wav가 필요합니다.':
    n!==slots.length&&!$('partial').checked?'전체 설치까지 '+(slots.length-n)+'개 남았습니다.':
    !$('genuine').checked?'승인한 녹음의 출처를 확인하세요.':'';
  $('export').disabled=!!why;
  text('export','Unity용 ZIP 저장 · '+n+'개');
  text('gate',why||'압축을 푼 두 폴더를 새 심사판의 RiggedScale_Data/StreamingAssets 아래에 놓으세요.');
}
function updateActions() {
  const ok=!reading&&current?.entry&&!current.duplicate;
  $('confirm').disabled=!(ok&&current.heard);
  $('redo').disabled=$('hold').disabled=$('memo').disabled=!ok;
  text('help',ok&&!current.heard?'끝까지 들으면 승인할 수 있습니다.':'');
  gate();
}
function show(s) {
  audio.pause();
  if(url){audio.removeAttribute('src');audio.load();URL.revokeObjectURL(url);url=null;}
  current=s;
  document.querySelectorAll('#list button').forEach(b=>b.setAttribute('aria-current',String(s?.i===Number(b.value))));
  const row=$('list').querySelector('[aria-current=true]');
  if(row) {
    const parent=$('list'),y=row.getBoundingClientRect().top-parent.getBoundingClientRect().top;
    if(y<0 || y+row.offsetHeight>parent.clientHeight)parent.scrollTop+=y;
  }
  const l=s?.line,number=visible.indexOf(s);
  $('back').disabled=number<=0;
  $('next').disabled=!s||number+1>=visible.length;
  text('name',s?names[l.boss]:'검색 결과 없음');
  text('part',s?(l.id===intro?'첫 클릭 · ':'' )+scenes[l.category]:'필터를 바꾸세요.');
  text('position',s?String(s.i+1).padStart(3,'0')+' / '+slots.length:'');
  text('english',l?.text||''); text('subtitle',l?.subtitle_ko||'');
  text('path',l?.file||'—');text('voice',l?.voice_id||'—');
  $('memo').value=s?.memo||'';
  $('reason').dataset.state=s?state(s):'absent';
  text('reason',s?(s.duplicate?'다른 대사와 같은 녹음입니다.':s.error||labels[state(s)]):'');
  text('time',s?(s.entry?Math.ceil(s.entry.samples/24)+' / ':'상한 ')+l.max_ms+' ms':'');
  audio.hidden=!s?.entry;
  if(s?.entry){
    url=URL.createObjectURL(new Blob([s.bytes],{type:'audio/wav'}));
    audio.src=url;
  }
  updateActions();
}
function draw(prefer=current) {
  const actor=$('actor').value,filter=$('filter').value,q=$('search').value.trim().toLowerCase();
  const count=k=>slots.filter(s=>state(s)===k).length;
  text('summary','입고 '+(slots.length-count('absent'))+' / '+slots.length+'　·　승인 '+count('approve')+
    '　·　재녹음 '+count('retake')+'　·　오류 '+count('bad'));
  visible=slots.filter(s=>(!actor||actor===s.line.boss)&&(!filter||filter===state(s))&&
    (!q||[s.line.file,s.line.text,s.line.subtitle_ko].some(t=>t.toLowerCase().includes(q))));
  const nav=$('list');nav.replaceChildren();
  for(const s of visible){
    const line=s.line,b=document.createElement('button');
    b.value=String(s.i);
    const heading=document.createElement('span'),label=document.createElement('span'),phrase=document.createElement('span');
    heading.className='split';phrase.className='phrase';
    heading.textContent=String(s.i+1).padStart(3,'0')+'　'+names[line.boss]+' · '+scenes[line.category];
    label.dataset.state=state(s);label.textContent=labels[state(s)];
    phrase.textContent=line.text;phrase.lang='en';heading.append(label);b.append(heading,phrase);
    b.onclick=()=>show(s);nav.append(b);
  }
  text('hits',visible.length+'개 표시');
  show(visible.includes(prefer)?prefer:visible[0]);
}
audio.onended=()=>{
  if(current?.entry&&url&&audio.currentSrc===url&&audio.ended&&!reading){current.heard=true;updateActions();}
};
audio.onerror=()=>{if(url&&audio.currentSrc===url)status('이 브라우저에서 WAV 재생을 확인할 수 없습니다.');};
function decide(action) {
  if(reading||!current?.entry||current.duplicate||(action==='approve'&&!current.heard))return;
  current.state=action;
  status(names[current.line.boss]+' · '+String(current.i+1).padStart(3,'0')+'　'+labels[action]);
  changed();
  draw(current);
}
function duplicates() {
  const groups=new Map();
  for(const s of slots){
    s.duplicate=false;
    if(!s.entry)continue;
    if(!groups.has(s.entry.sha256))groups.set(s.entry.sha256,[]);
    groups.get(s.entry.sha256).push(s);
  }
  for(const group of groups.values()){
    const a=group[0].line;
    if(group.every(s=>s.line.boss===a.boss&&s.line.text===a.text))continue;
    for(const s of group)Object.assign(s,{duplicate:true,state:'check',heard:false});
  }
}
function busy(value){
  reading=value;changed();
  for(const id of ['open','folder','restore','report'])$(id).disabled=value;
  updateActions();
}
async function accept(files) {
  if(reading||!files.length)return;
  if(!globalThis.crypto?.subtle){status('이 브라우저에서 파일 검증 기능을 쓸 수 없습니다. 데스크톱 브라우저에서 파일을 직접 여세요.');return;}
  const chosen=new Map(),errors=[];
  if(files.length>512){status('파일이 너무 많습니다. en 폴더만 여세요.');return;}
  busy(true);audio.pause();status('녹음 파일을 확인하고 있습니다.');
  try {
    for(const f of files){
      if(f.name.endsWith('.meta')||f.name.startsWith('.'))continue;
      const s=byFile.get(f.name);
      if(!s){errors.push('원고에 없는 파일 · '+f.name);continue;}
      if(chosen.has(s))chosen.set(s,'이름이 같은 파일이 두 개 이상입니다.');
      else if(f.webkitRelativePath&&f.webkitRelativePath.split('/').at(-2)!==s.line.boss)
        chosen.set(s,'배역 폴더가 다릅니다.');
      else chosen.set(s,f);
    }
    for(const [s,file] of chosen){
      try {
        if(typeof file==='string')throw Error(file);
        if(file.size>wavLimit)throw Error('파일이 너무 큽니다.');
        const {samples,bytes}=approvedAudio(s.line,new Uint8Array(await file.arrayBuffer()));
        const hash=new Uint8Array(await crypto.subtle.digest('SHA-256',bytes));
        const sha256=Array.from(hash,b=>b.toString(16).padStart(2,'0')).join('');
        if(s.entry?.sha256!==sha256)
          Object.assign(s,{state:'check',bytes,error:'',memo:'',heard:false,entry:{id:s.line.id,samples,sha256}});
      }catch(e) {
        const message=String(e.message);
        const error=message.startsWith('Over ')?'발화가 '+s.line.max_ms+' ms를 넘습니다.':
          message.includes('delayed onset')?'시작 무음이나 녹음 길이를 확인하세요.':
          /[가-힣]/.test(message)?message:'24 kHz 모노 PCM 16비트 WAV를 확인하세요.';
        Object.assign(s,{state:'bad',bytes:null,entry:null,heard:false,memo:'',error});
        errors.push(s.line.id+' · '+error);
      }
    }
    duplicates();
    for(const s of slots)if(s.duplicate)errors.push(s.line.id+' · 다른 원고에 같은 녹음이 있습니다.');
    $('errors').hidden=!errors.length;text('errors',errors.join('\n'));
    status('선택한 대사 '+chosen.size+'개 확인　·　이전 파일은 같은 이름으로 교체됩니다.');
    for(const id of ['filter','actor','search'])$(id).value='';
    draw(chosen.has(slots[0])?slots[0]:chosen.keys().next().value);
  }finally{busy(false);}
}
function save(name,data) {
  const link=document.createElement('a');
  link.download=name;link.href=URL.createObjectURL(data);
  document.body.append(link);link.click();link.remove();
  setTimeout(()=>URL.revokeObjectURL(link.href),60000);
}
function report() {
  const rows=slots.filter(s=>s.entry&&!s.duplicate).map(s=>({...s.entry,decision:s.state,memo:s.memo}));
  const {script,cast,catalog}=info;
  save('Scales-review.json',new Blob([JSON.stringify({schema:1,script,cast,catalog,rows},null,2)],{type:'application/json'}));
}
async function restore(f) {
  if(reading||!f)return;
  busy(true);
  try {
    if(f.size>196608)throw Error();
    const data=JSON.parse(await f.text());
    if(data.schema!==1||['script','cast','catalog'].some(k=>data[k]!==info[k])||
      !Array.isArray(data.rows)||data.rows.length>slots.length)throw Error();
    const updates=new Map();
    for(const r of data.rows){
      const s=slots.find(t=>t.line.id===r.id);
      if(!s||updates.has(s)||!['approve','check','retake'].includes(r.decision)||typeof r.memo!=='string')throw Error();
      if(!s.duplicate&&s.entry&&s.entry.sha256===r.sha256&&s.entry.samples===r.samples)
        updates.set(s,{state:r.decision,memo:r.memo.slice(0,160),heard:r.decision==='approve'});
    }
    for(const [s,values] of updates)Object.assign(s,values);
    draw();status('같은 녹음 '+updates.size+'개의 검수 기록을 복원했습니다.');
  }catch{status('검수표 형식이나 원고 버전을 확인하세요.');}
  finally{busy(false);}
}
function pack(){
  gate();
  if($('export').disabled)return;
  const approved=approvedSlots(),entries=approved.map(s=>s.entry);
  try {
    validate(info,entries,$('partial').checked);
    const files=new Map(approved.map(s=>[bytesFile(s.line),s.bytes]));
    files.set('EnglishBoss/manifest.json',new TextEncoder().encode(JSON.stringify(manifest(info,entries))+'\n'));
    save('Scales-English-'+approved.length+'.zip',zipTakes(files));
    status('승인한 녹음 '+approved.length+'개를 ZIP으로 묶었습니다.');
  }catch{status('저장을 중단했습니다. 중복 파일과 첫 대사 승인을 확인하세요.');}
}
for(const [button,id] of [['open','files'],['folder','directory'],['restore','previous']]){
  $(button).onclick=()=>$(id).click();
  $(id).onchange=e=>{
    const files=Array.from(e.target.files);e.target.value='';
    if(id==='previous')restore(files[0]);else accept(files);
  };
}
$('folder').hidden=!('webkitdirectory' in $('directory'));
$('actor').onchange=$('filter').onchange=$('search').oninput=()=>draw();
$('back').onclick=()=>show(visible[visible.indexOf(current)-1]);
$('next').onclick=()=>show(visible[visible.indexOf(current)+1]);
$('memo').oninput=e=>{if(current)current.memo=e.target.value;};
$('partial').onchange=()=>{changed();gate();};
$('genuine').onchange=gate;
$('confirm').onclick=()=>decide('approve');
$('hold').onclick=()=>decide('check');
$('redo').onclick=()=>decide('retake');
$('report').onclick=report;
$('export').onclick=pack;
draw();
