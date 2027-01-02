// The ledger counts categories once per deal. It cannot prove which individual
// prop was used. Match only explicit statements about an entire category.
export const families = {
  ice: ['온도조작','온도수법','얼음과열','냉기와열기'],
  magnet: ['자성','자력','자석수법'],
  forgery: ['위조','위조품','위조수법'],
  hollow: ['속비우기','속파내기','속을비우는수법'],
  conceal: ['은폐','가리는수법','숨기는수법'],
};

// The first line in each family is also a playable example. Keep every variant
// a promise covering the whole tag. Promising to stop using one prop is narrower.
// Expand a closed vocabulary once, including the honorific forms players use
// with a creditor. Do not trim arbitrary suffixes off a player's actual words.
const polite = phrases => phrases.flatMap(s=>/[게어해써]$/u.test(s) ? [s,s+'요'] : [s]);
export const plainPledges = {
  ice:polite(['온도에 손 안 댈게','온도 안 바꿀게','온도는 안 건드릴게','온도에 손 안 대겠습니다','온도를 바꾸지 않겠습니다']),
  magnet:polite(['자력은 안 쓸게','자력 안 쓸게','자력은 쓰지 않을게']),
  forgery:polite(['위조품은 안 올릴게','위조는 안 할게','위조품 안 넣을게','위조품은 올리지 않겠습니다']),
  hollow:polite(['속 비운 건 안 쓸게','속 빈 건 안 쓸게','속 파낸 건 안 쓸게','속 비운 건 안 쓰겠습니다']),
  conceal:polite(['아무것도 안 가릴게','아무것도 안 숨길게','안 가릴게','숨기지 않을게',
    '아무것도 안 가리겠습니다','아무것도 숨기지 않겠습니다','가리지 않겠습니다']),
};

export const promiseStarts = ['다음엔','다음에','다음에는','다음판엔','다음판에','다음판에는','다음판에서는',
  '다음거래엔','다음거래에','다음거래에는','다음거래에서는','저는다음엔','전다음엔','난다음엔','나는다음엔'];
export const promiseEnds = polite(['안쓸게','안써','안쓸거야','안쓰겠다','안할게','안하겠다','안해',
  '쓰지않을게','쓰지않겠다','하지않을게','하지않겠다','안쓰겠습니다','안하겠습니다','쓰지않겠습니다',
  '하지않겠습니다','사용하지않겠습니다','안쓸거예요']);
export const particles = ['','은','는','을','를','도'];

export const denialStarts = ['','난','나는','나도','전','저는','저도','이번막엔','이번막에','이번막에는','이번막에서는'];
export const denialWords = ['한번도','단한번도','절대','결코','전혀'];
// "한 적이 없다" is exhaustive on its own. "안 했다" on its own can refer
// to just one deal, so it still needs an explicit qualifier such as "한 번도".
export const everDenials = ['한','쓴','사용한','해본','써본'].flatMap(verb=>
  ['적','적이'].flatMap(noun=>['없어','없어요','없다','없습니다'].map(end=>verb+noun+end)));
export const denialEnds = polite(['안썼어','안했다','안했어','안썼다','쓰지않았어','쓰지않았다',
  '하지않았어','사용하지않았어','하지않았다','안했습니다','안썼습니다','쓰지않았습니다',
  '하지않았습니다','사용하지않았습니다']).concat(everDenials);

// Match a whole clause, never a conditional, quotation fragment, or question.
function complete(tag, claim, denial) {
  const leads = denial ? denialStarts : promiseStarts;
  const endings = denial ? denialEnds : promiseEnds;
  for (const [,segment,stops] of claim.replaceAll(' ','').matchAll(/([^.!?…]+)([.!?…]*)/gu)) {
    if (stops.includes('?')) continue;
    for (const pre of leads) {
      if (!segment.startsWith(pre)) continue;
      if (!denial && plainPledges[tag].some(x=>segment===pre+x.replaceAll(' ',''))) return true;
      for (const word of families[tag]) {
        if (!segment.startsWith(pre+word)) continue;
        const rest = segment.slice(pre.length + word.length);
        for (const p of particles) {
          if (!rest.startsWith(p)) continue;
          const tail = rest.slice(p.length);
          if (!denial && endings.includes(tail)) return true;
          if (denial && everDenials.includes(tail)) return true;
          if (denial && denialWords.some(w => tail.startsWith(w) && endings.includes(tail.slice(w.length)))) return true;
        }
      }
    }
  }
  return false;
}

export function pledgeOf(state, claim) {
  if (!state.deals_left_act || state.deal_index >= 19 || state.dominant_tag === 'none') return null;
  const tag = state.dominant_tag;
  return complete(tag,claim,false) ? tag : null;
}

export function flatDenial(state, claim) {
  return deniedTag(state,claim) !== null;
}

// Match the Unity ledger even if a client orders the tag keys differently.
export function deniedTag(state, claim) {
  const hits = tag => state.tag_uses_act[tag] > 0 && complete(tag,claim,true);
  if (state.dominant_tag !== 'none' && hits(state.dominant_tag)) return state.dominant_tag;
  return Object.keys(families).find(tag=>tag!==state.dominant_tag && hits(tag)) ?? null;
}

// Private, short-lived ledger input. Keep only the category and the running count
// needed to evaluate the very next deal of the same act.
export function checkPledge(h, state) {
  const p = h.pledge;
  if (!p || h.last+1 !== state.deal_index || p.act !== state.act || !Object.hasOwn(families,p.tag)) return null;
  const delta = (state.tag_uses_act[p.tag] ?? 0)-p.count;
  if (delta !== 0 && delta !== 1) return null;
  return {tag:p.tag, status:delta===1?'broken':'kept'};
}
