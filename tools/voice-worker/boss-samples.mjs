// 5 × 10 fixed, synthetic state snapshots for prompt review. These are not measurements or replays.
import {bosses, readState, tags} from './src/boss-schema.mjs';

const themes=[
  ['start','첫 거래와 초기 보호',1,'success','none'],
  ['repeat','주 수법 반복',2,'success','watch_tag'],
  ['narrow','아슬아슬한 성사',3,'narrow_success','shorten_countdown'],
  ['pressure','의심이 한계에 근접',3,'success','suspicion_pressure'],
  ['greed','탐욕이 큰 경우',2,'success','lower_stake'],
  ['follow','유인 다음의 압박',3,'success','suspicion_pressure'],
  ['caution','신중한 손님',3,'success','raise_stake'],
  ['fall','두 번 연속 물리 붕괴',3,'collapse','mercy'],
  ['rewind','되감기 후 물리 붕괴',3,'collapse','extend_countdown'],
  ['closing','막 끝과 적발',4,'caught','none'],
];

export function samples() {
  const items=[];
  for (let i=0; i<bosses.length;i++) {
    for(let j=0;j<themes.length;j++) {
      const [scene,title,round,outcome,proposed]=themes[j];
      const deal=i*4+round, count=['start','closing'].includes(scene)?0:
        ['repeat','follow','pressure'].includes(scene)?2:1;
      const tag=tags[(i+j)%tags.length];
      const uses=count?{[tag]:count}:{};
      if (['narrow','rewind','pressure'].includes(scene)) uses[tags[(i+j+1)%tags.length]]=1;
      const wins=outcome.includes('success');
      const greedy=scene==='greed'||scene==='follow';
      const success=wins ? Math.min(scene==='narrow'?1:round,deal) : 0;
      const collapse=scene==='fall'?2:scene==='rewind'?1:0;
      // "greed" and "follow" are the only deliberately linked pair in each group.
      const bucket=1+i*10+(scene==='follow'?4:j);
      const state={
        boss_id:bosses[i], act:i+1, deal_index:deal,
        debt_g:Math.max(0,1000-i*127-(scene==='follow'?200:scene==='greed'?160:j*31)),
        debt_delta_last:scene==='follow'?-40:scene==='start'&&i===0?0:wins?-40:0,
        suspicion:scene==='closing'?100:scene==='pressure'?94:scene==='caution'?6:scene==='fall'?57:
          scene==='start'?4:18+3*i+2*j,
        suspicion_delta_last:scene==='closing'?19:scene==='pressure'?24:scene==='caution'?0:
          scene==='start'?4:scene==='follow'?2:8,
        last_outcome:outcome, streak_success:success, streak_collapse:collapse,
        tag_uses_act:uses, dominant_tag:count?tag:'none',
        rewind_uses_run:scene==='rewind'?2:0, counter_active:scene==='pressure'||scene==='repeat',
        player_style:{
          greed:greedy ? .045 : scene==='caution' ? 0 : scene==='narrow' ? .012 : .004,
          caution:scene==='caution' ? 1 : scene==='start' ? .8 : scene==='pressure' ? .15 : .4,
          variety:Math.min(5,i+Object.keys(uses).length)/5,
        },
        deals_left_act:4-round, run_seed_bucket:bucket,
      };
      if(!readState(JSON.stringify(state))) throw Error('Invalid case '+i+'/'+j);
      const action=deal<=2||deal===20?'none':proposed;
      const magnitude=action==='none'?0:action==='raise_stake'?2:1;
      const cue=scene==='closing'?'voided':collapse?'collapse':scene==='pressure'?'suspicion':
        scene==='repeat'||scene==='follow'?'counter':'success';
      items.push({id:'A'+(i+1)+'-'+String(j+1).padStart(2,'0'),scene,title,state,cue,
        fixture:{type:action,magnitude}});
    }
  }
  return items;
}
