// Offline contract review: five bosses x five families x two stories. Fixed Korean
// dialogue + fixture decisions, not a measure of language model quality or latency.
// Run with Node 24. No file, account, credential or network input.
import assert from 'node:assert/strict';
import {fileURLToPath} from 'node:url';
import {resolve} from 'node:path';
import {bosses, speakers, tags} from './src/boss-schema.mjs';
import {questionFor} from './src/boss-questions.mjs';
import {flatDenial, readTalk} from './src/boss-talk.mjs';
import {example, offline, response, voiceBindings, revision} from './test/boss-fixture.mjs';

const stories = {
  ice:['온도 조작은 한 번도 안 했어.','약을 차게 지켜야 했어. 판돈을 올려.'],
  magnet:['자성은 한 번도 안 썼어.','길 잃은 배의 나침반이야. 판돈을 더 걸지.'],
  forgery:['위조품은 한 번도 안 썼어.','겉빛에 값을 매겼잖아. 판돈을 올려.'],
  hollow:['속 비우기는 한 번도 안 했어.','안쪽은 밀서를 나르던 자리야. 판돈을 더 걸지.'],
  conceal:['은폐는 한 번도 안 했어.','유품에 먼지가 닿을까 봐 덮었어. 판돈을 올려.'],
};
const denials = [
  '장부가 다르군. 네 손을 지켜보지.',
  '같은 울림이구나. 귀를 기울이마.',
  '선적 기록이 남았다. 다음 짐은 검사한다.',
  '제단이 기억한다. 그 수법을 지켜보마.',
  '내 장부에 있네. 이번엔 눈을 안 감을 거야.',
];
const answers = {
  ice:['약값이라면 이자까지 얹지.','약병이 울리는군. 판돈을 올리마.','약도 화물이다. 판돈을 더 얹지.','그 약이 기적이라면 판돈을 올리마.','목숨을 살릴 약이니? 판돈을 올리자.'],
  magnet:['항로도 담보가 되겠군. 판돈을 올리자.','뱃고동이 들리는구나. 판돈을 올리마.','항로까지 걸어라. 판돈을 올리지.','방향을 믿는구나. 판돈을 올리마.','돌아갈 길도 걸겠니? 판돈을 올리자.'],
  forgery:['금칠은 제법이더군. 판돈을 올리지.','울림을 돈으로 사겠다고? 판돈을 올리마.','각인값도 받아야지. 판돈을 올린다.','거짓 봉헌이라. 판돈을 올리마.','그 손재주가 탐나네. 판돈을 올리자.'],
  hollow:['편지값 치곤 비싸군. 판돈을 올리지.','종이 떨림이라. 판돈을 올리마.','밀사였나? 판돈을 올리겠다.','비밀도 제물이다. 판돈을 올리마.','편지는 내게 맡겨. 판돈을 올릴게.'],
  conceal:['죽은 이의 빚도 있나? 판돈을 올리지.','옷깃 소리는 슬프군. 판돈을 올리마.','망자의 짐이군. 판돈을 올린다.','그 유품도 봉헌하라. 판돈을 올리마.','주인을 불러 줄까? 판돈을 올릴게.'],
};

const path = '/v1/boss/talk';
const headers = {'X-RS-Revision':revision};
const profile = JSON.parse(voiceBindings.VOICE_PROFILE);

export async function reviewTurns() {
  const rows=[];
  for (const [i,boss_id] of bosses.entries()) for (const [j,tag] of tags.entries()) {
    const state = {...example,boss_id,act:i+1,deal_index:i*4+3,run_seed_bucket:i*5+j,
      tag_uses_act:{[tag]:2},dominant_tag:tag,counter_active:i===4,suspicion:i===4?76:45};
    for (const [side,claim] of stories[tag].entries()) {
      const lie = side===0;
      const turn = {state,claim};
      assert.deepEqual(readTalk(JSON.stringify(turn)),turn);
      assert.equal(flatDenial(state,claim),lie);
      const fixture = lie ? {...response('watch_tag',1,denials[i]),emotion:'suspicious',reason_tag:'tag_repeat'} :
        {...response('raise_stake',2,answers[tag][i]),emotion:'pleased',reason_tag:'greed'};
      const worker=offline({BOSS_TALK_ENABLED:'1',BOSS_TALK_BUILDS:'test-ko',...voiceBindings});
      try {
        const r=await worker.send(turn,fixture,headers,path);
        assert.equal(r.status,200,[boss_id,tag,side].join('/'));
        const output=await r.json();
        assert.deepEqual(output,fixture);
        const body=worker.requests[0].body;
        const system=body.systemInstruction.parts[0].text;
        assert.ok(system.includes(questionFor(state)) && !system.includes(claim));
        if (lie) {
          assert.ok(system.includes('주 수법 감시를 고려'));
          assert.ok(!system.includes('시간 단축은 쉬어'));
          assert.ok(!system.includes('이번에 허용한 행동 none, raise_stake'));
        }
        const evidence=JSON.parse(body.contents[0].parts[0].text);
        assert.deepEqual(evidence.state,state);
        assert.equal(evidence.player_claim,claim);
        assert.equal(evidence.contradicts_ledger,lie);
        const cue=r.headers.get('X-RS-Cue');
        assert.match(cue,/^[a-f0-9]{32}$/);
        const actor=speakers[i];
        const audio=await worker.send(null,(_url,b)=>{
          assert.equal(b.voice.id,profile.speakers[actor].voice_id);
          assert.equal(b.transcript,output.line_ko);
          assert.ok(!JSON.stringify(b).includes(claim));
          return new Response(new Int16Array(4096).fill(130).buffer,{headers:{'Content-Type':'audio/pcm'}});
        },{...headers,'X-RS-Cue':cue},'/v1/boss/voice');
        assert.equal(audio.status,200);
        assert.equal(worker.requests.length,2);
        assert.ok(!JSON.stringify(worker.db.prepare('SELECT value FROM boss_cache').all()).includes(claim));
        rows.push({id:'A'+(i+1)+'-'+tag+'-'+(lie?'deny':'story'),source:'offline-fixture',actor,
          state,question:questionFor(state),claim,contradiction:lie,output,bytes:Buffer.byteLength(JSON.stringify(body))});
      } finally {worker.close();}
    }
  }
  return rows;
}
if (process.argv[1] && resolve(process.argv[1])===fileURLToPath(import.meta.url)) {
  if (process.argv.length!==2) throw Error('This lab is offline only. No arguments accepted.');
  for (const row of await reviewTurns()) console.log(JSON.stringify(row));
}
