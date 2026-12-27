import test from 'node:test';
import assert from 'node:assert/strict';
import {mkdtempSync, readFileSync, rmSync} from 'node:fs';
import {join} from 'node:path';
import {tmpdir} from 'node:os';
import {simulate, saveReview} from '../simulate-boss.mjs';
import {actions, bosses, readState} from '../src/boss-schema.mjs';
import {prompt, temptation} from '../src/boss-model.mjs';
import {samples} from '../boss-samples.mjs';

test('50 prompts use the Worker and ledger without a live provider, including a real file-number mismatch',async t=>{
  const dir=mkdtempSync(join(tmpdir(),'swindler-review-'));
  t.after(()=>rmSync(dir,{recursive:true,force:true}));
  const report=await simulate();
  const {summary,rows,requests}=report;
  assert.equal(summary.total,50);
  assert.equal(summary.success,50);
  assert.equal(summary.mode,'offline_protocol_only');
  assert.equal(summary.external_calls,0);
  assert.equal(summary.quality_reviewed,false);
  assert.equal(requests.length,50);
  assert.equal(new Set(rows.map(x=>x.id)).size,50);
  assert.equal(new Set(rows.map(x=>JSON.stringify(x.state))).size,50);
  assert.deepEqual(new Set(Object.keys(summary.actions)),new Set(actions));
  for(const [i,id] of bosses.entries()) {
    assert.equal(summary.by_boss[id],10);
    const group=requests.slice(i*10,i*10+10);
    const name=['고리대금업자','맹인 감정사','밀수선장','광신도','악마'][i];
    assert.ok(group.every(p=>p.role.includes(name)));
    assert.ok(group.every((p,j)=>p.context.recent_lines.length===(j===5?1:0)));
  }
  assert.equal(rows[0].action,'none');
  assert.equal(rows[1].action,'none');
  assert.equal(rows[49].action,'none');
  assert.equal(rows[49].state.deal_index,20);
  assert.match(requests[44].role,/탐욕이 두드러진다/);
  assert.match(requests[45].role,/방금 유인했다/);
  assert.match(requests[46].role,/신중함이 두드러진다/);
  assert.deepEqual(rows.filter(r=>r.file_fallback).map(r=>[r.id,r.line_ko,r.source_line]),
    [['A2-10','','appraiser_judge_voided']]);
  saveReview(dir,report);
  const csv=readFileSync(join(dir,'Review-50.csv'),'utf8');
  assert.equal(csv.trim().split('\r\n').length,51);
  const json=readFileSync(join(dir,'Review-50.json'),'utf8');
  assert.deepEqual(JSON.parse(json),{summary,rows});
  const html=readFileSync(join(dir,'Review-50.html'),'utf8');
  assert.deepEqual(JSON.parse(html.split('type="application/json">')[1].split('</script>')[0]),{summary,rows});
  assert.ok(!html.includes('__SCALES_BOSS_REVIEW__')&&!html.includes('https://'));
  assert.match(html,/default-src 'none'/);
  for(const key of ['systemInstruction','no-network','x-goog-api-key','X-RS-Device','GEMINI_API_KEY'])
    assert.ok(!json.includes(key)&&!csv.includes(key));
  assert.ok(readFileSync(join(dir,'States-50.jsonl'),'utf8').trim().split('\n').every(line=>readState(line)));
});

test('the demon switches strategy at a reachable excess while honoring a just-issued lure',()=>{
  const s=samples()[44].state;
  const choose=(greed,previous='none')=>prompt({...s,player_style:{greed,caution:1,variety:.4}},
    {recent:[],previous,remaining:2,allowed:actions}).systemInstruction.parts[0].text;
  assert.ok(temptation>10/550&&temptation<30/550);
  assert.match(choose(10/550),/신중함이 두드러진다/);
  assert.match(choose(30/550),/탐욕이 두드러진다/);
  assert.match(choose(temptation),/탐욕이 두드러진다/);
  assert.match(choose(1,'lower_stake'),/방금 유인했다/);
});
