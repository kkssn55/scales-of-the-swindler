// Offline experiment only. This file is never imported by the Worker or Unity.
// One deterministic proposal from the state and the previous accepted action.
// The real Worker ledger and game client are free to constrain or reject it.
import {canPress, temptation} from '../voice-worker/src/boss-model.mjs';

export const modes = ['off', 'character', 'paced', 'pressure'];
const none = {type:'none', magnitude:0};
const action = (type, magnitude = 1) => ({type, magnitude});

export function propose(mode, s, previous = 'none', watch = false) {
  const proposal = preference(mode,s,previous);
  if (mode === 'paced' && !canPress(s,{previous,watch}) &&
      ['suspicion_pressure','watch_tag','shorten_countdown'].includes(proposal.type)) return none;
  return proposal;
}

function preference(mode,s,previous) {
  if (!modes.includes(mode)) throw Error('Unknown scenario');
  if (mode === 'off' || s.deal_index <= 2 || s.deal_index === 20 || s.suspicion >= 100) return none;
  const repeat = (s.tag_uses_act[s.dominant_tag] || 0) >= 2 && s.deals_left_act > 0;
  if (mode === 'pressure') {
    // Stress the cost of repeating a trick. Never grant extra gold or a reprieve.
    return action(repeat && previous !== 'watch_tag' ? 'watch_tag' : 'suspicion_pressure');
  }
  if (s.streak_collapse >= 2) return action('mercy');
  const won = s.last_outcome === 'success' || s.last_outcome === 'narrow_success';
  switch (s.act) {
    case 1: return won ? action('raise_stake') : none;
    case 2:
      if (repeat) return action('watch_tag');
      if (!won) return action('extend_countdown');
      return s.streak_success >= 2 ? action('shorten_countdown') : none;
    case 3:
      if (!won) return none;
      return s.streak_success >= 2 && previous !== 'shorten_countdown'
        ? action('shorten_countdown') : action('raise_stake');
    case 4: return won && s.suspicion < 60 ? action('suspicion_pressure') : none;
    case 5:
      if (previous === 'lower_stake') return action('suspicion_pressure');
      if (s.player_style.greed >= temptation) return action('lower_stake');
      if (s.player_style.caution >= .6 && won) return action('raise_stake', 2);
      return none;
    default: throw Error('Unknown act');
  }
}
