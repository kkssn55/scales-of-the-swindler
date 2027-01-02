// Only this vocabulary crosses the trust boundary. Prompts and arbitrary strings have no input field.
export const bosses = Object.freeze(['loan_shark', 'blind_appraiser', 'smuggler_captain', 'cultist', 'demon']);
export const speakers = Object.freeze(['lender', 'appraiser', 'captain', 'zealot', 'devil']);
export const tags = Object.freeze(['ice', 'magnet', 'forgery', 'hollow', 'conceal']);
export const actions = Object.freeze(['none', 'raise_stake', 'lower_stake', 'shorten_countdown',
  'extend_countdown', 'suspicion_pressure', 'watch_tag', 'mercy']);
export const emotions = Object.freeze(['calm', 'mocking', 'threatening', 'furious', 'pleased', 'suspicious']);
export const reasons = Object.freeze(['tag_repeat', 'debt', 'suspicion', 'success_streak', 'collapse_streak',
  'rewind', 'counter', 'greed', 'caution', 'variety', 'outcome', 'none']);
const results = ['success', 'collapse', 'caught', 'narrow_success'];
const keys = ('boss_id act deal_index debt_g debt_delta_last suspicion suspicion_delta_last last_outcome ' +
  'streak_success streak_collapse tag_uses_act dominant_tag rewind_uses_run counter_active player_style ' +
  'deals_left_act run_seed_bucket').split(' ');
const styles = ['greed', 'caution', 'variety'];
const object = x => x !== null && typeof x === 'object' && !Array.isArray(x);
const exact = (o, k) => object(o) && Object.keys(o).length === k.length && k.every(key => Object.hasOwn(o, key));
const integer = (n, min, max) => Number.isSafeInteger(n) && n >= min && n <= max && !Object.is(n, -0);

// Both documents have depth two, with no arrays. JSON.parse alone silently accepts duplicate keys.
function parse(raw, children) {
  if (typeof raw !== 'string' || raw.length > 2048) return null;
  let o;
  try { o = JSON.parse(raw); } catch { return null; }
  if (!object(o) || children.some(k => !object(o[k]))) return null;
  const count = Object.keys(o).length + children.reduce((n, k) => n + Object.keys(o[k]).length, 0);
  const tokens = raw.match(/"(?:[^"\\]|\\.)*"\s*:/gu) || [];
  if (tokens.length !== count || tokens.some(k => k.includes('\\'))) return null;
  return o;
}

export function readState(raw) {
  const o = parse(raw, ['player_style', 'tag_uses_act']);
  if (!exact(o, keys) || !integer(o.act, 1, 5) || bosses[o.act - 1] !== o.boss_id ||
      !integer(o.deal_index, 1, 20) || Math.ceil(o.deal_index / 4) !== o.act ||
      !integer(o.debt_g, 0, 99999) || !integer(o.debt_delta_last, -99999, 99999) ||
      !integer(o.suspicion, 0, 100) || !integer(o.suspicion_delta_last, -100, 100) ||
      !results.includes(o.last_outcome) || !integer(o.streak_success, 0, o.deal_index) ||
      !integer(o.streak_collapse, 0, o.deal_index) || (o.streak_success && o.streak_collapse) ||
      !integer(o.rewind_uses_run, 0, o.deal_index * 10) || typeof o.counter_active !== 'boolean' ||
      !integer(o.deals_left_act, 0, 4) || !integer(o.run_seed_bucket, 0, 63) ||
      !exact(o.player_style, styles) || !styles.every(k => Number.isFinite(o.player_style[k]) &&
        o.player_style[k] >= 0 && o.player_style[k] <= 1)) return null;
  const uses = o.tag_uses_act;
  if (!Object.entries(uses).every(([k, v]) => tags.includes(k) && integer(v, 0, 4))) return null;
  const high = Math.max(0, ...Object.values(uses));
  if (high === 0 ? o.dominant_tag !== 'none' :
    !tags.includes(o.dominant_tag) || uses[o.dominant_tag] !== high) return null;
  // Rebuild explicitly from the approved text-free fields. Preserve no input formatting.
  return Object.fromEntries(keys.map(k => [k, o[k]]));
}

export const outputSchema = {
  type: 'object', additionalProperties: false,
  required: ['line_ko', 'emotion', 'action', 'reason_tag'],
  properties: {
    line_ko: { type: 'string', description: '한국어 한두 문장. 공백 포함 최대 60자.' },
    emotion: { type: 'string', enum: emotions },
    action: {
      type: 'object', additionalProperties: false, required: ['type', 'magnitude'],
      properties: { type: { type: 'string', enum: actions }, magnitude: { type: 'integer', minimum: 0, maximum: 2 } },
    },
    reason_tag: { type: 'string', enum: reasons },
  },
};

const native = new Map(Object.entries({ 한:1, 하나:1, 두:2, 둘:2, 세:3, 셋:3, 네:4, 넷:4, 다섯:5, 여섯:6,
  일곱:7, 여덟:8, 아홉:9, 열:10, 스무:20, 스물:20 }));
function numberWord(t) {
  if (native.has(t)) return native.get(t);
  if (t.startsWith('열') && native.has(t.slice(1))) return 10 + native.get(t.slice(1));
  const scale = { 십:10, 백:100, 천:1000, 만:10000 };
  let sum = 0, digit = 0;
  for (const c of t) {
    if (Object.hasOwn(scale, c)) {
      if (c === '만') sum = (sum + digit || 1) * 10000;
      else sum += (digit || 1) * scale[c];
      digit = 0;
    } else {
      const d = '영일이삼사오육칠팔구'.indexOf(c);
      if (d < 0) return NaN;
      digit = d;
    }
  }
  return sum + digit;
}

// A number can precede its subject in Korean. Restrict each claim to its own clause
// so that a debt change cannot reinterpret a preceding suspicion total (or vice versa).
const tagMentions = Object.freeze({
  magnet:/자석|자성|자력/u, ice:/얼음|열기|온도|냉기/u, hollow:/속 비우기|속 파내기|속을 판|속을 파|파낸|빈 금괴|속 빈/u,
  forgery:/위조|도금|가짜\s*보석/u, conceal:/은폐|천을|덮개/u,
});
const clauseBreak = /[,.!?…]/u;

export function truthfulNumbers(line, state) {
  const amounts = new Set([state.debt_g, Math.abs(state.debt_delta_last)]);
  const suspicion = new Set([state.suspicion, Math.abs(state.suspicion_delta_last)]);
  const streak = new Set([state.streak_success, state.streak_collapse]);
  const uses = Object.values(state.tag_uses_act);
  const allowed = new Set([state.act, state.deal_index, ...amounts, ...suspicion, ...streak, ...uses,
    state.rewind_uses_run, state.deals_left_act]);
  // Reject misleading thousand separators, decimals and signs rather than partially accepting them.
  if (/\d[\s,.]+\d|[-+]\s*\d/u.test(line)) return false;
  const match = /\d+|(?:열\s*)?(?:하나|한|두|둘|세|셋|네|넷|다섯|여섯|일곱|여덟|아홉|스무|스물|열)(?=\s*(?:번|판|개|회|연속|골드|점|푼|닢|배|초|번째))|[영일이삼사오육칠팔구십백천만]+(?=\s*(?:번|판|개|회|연속|골드|점|푼|닢|퍼센트|배|초|번째|G|%))/gu;
  const mentions = [...line.matchAll(match)];
  for (const [i,m] of mentions.entries()) {
    const n = /^[0-9]/.test(m[0]) ? Number(m[0]) : numberWord(m[0].replace(/\s/g, ''));
    const prev = mentions[i-1];
    const left = line.slice(prev ? prev.index + prev[0].length : 0, m.index).split(clauseBreak).at(-1);
    const right = line.slice(m.index + m[0].length, mentions[i+1]?.index).split(clauseBreak, 1)[0];
    // 이번(엔), 이 판 and 네 판돈 are demonstratives, not the numbers 2 or 4.
    if ((m[0] === '이' && /^(?:번(?!째)|\s+판)/u.test(right)) ||
        (m[0] === '네' && /^\s*판돈/u.test(right))) continue;
    if (!allowed.has(n) || /^\s*(?:초|배(?!짱|신|경|우|달|상|치))/u.test(right)) return false;
    if (/^[0-9]/.test(m[0]) && /^\s*(?:십|백|천|만|억|조)\s*(?:골드|G|닢|푼|원|점|퍼센트|%)/u.test(right)) return false;
    if (/^\s*(골드|G|닢|푼)/.test(right) || /빚[은이는가을도 ]*$/.test(left)) {
      if (/(?:줄|늘|갚|변)/.test(right)) {
        if (n !== Math.abs(state.debt_delta_last) || (/줄|갚/.test(right) && state.debt_delta_last > 0) ||
            (/늘/.test(right) && state.debt_delta_last < 0)) return false;
      } else if (n !== state.debt_g) return false;
    } else if (/^\s*(%|퍼센트)/.test(right) || /의심[도은이가 ]*$/.test(left)) {
      if (/줄|늘|올랐|오르|변|떨어/.test(right)) {
        if (n !== Math.abs(state.suspicion_delta_last) || (/줄|떨어/.test(right) && state.suspicion_delta_last > 0) ||
            (/늘|올랐|오르/.test(right) && state.suspicion_delta_last < 0)) return false;
      } else if (n !== state.suspicion) return false;
    } else if (/되감[기아을었를는도만 ]*$/.test(left) || /^\s*(?:번|회)(?:이나|나|을|만|씩)?\s*되감/u.test(right)) {
      if (n !== state.rewind_uses_run) return false;
    } else if (/연속\s*$/.test(left) || /^\s*(?:(?:번|회|판)\s*)?연속/.test(right)) {
      if (!streak.has(n) || (/붕괴|무너/.test(left + right) && state.streak_collapse !== n) ||
          (/성공|성사/.test(left + right) && state.streak_success !== n)) return false;
    } else if (/^\s*(번|회)/.test(right)) {
      // Prefer an explicit preceding tag. Otherwise handle e.g. "세 번이나 자석을".
      const words = Object.values(tagMentions).some(re => re.test(left)) ? left : right;
      for (const [tag,re] of Object.entries(tagMentions)) {
        if (re.test(words) && (state.tag_uses_act[tag] ?? 0) !== n) return false;
      }
    }
  }
  return true;
}

const banned = /씨발|시발|병신|개새끼|좆|씹새|죽여버|살해|자살|혐오|인종|장애인|한남|한녀|틀딱|조선족|대통령|총리|정치인|실존|아이돌|연예인|트럼프|김정은|이재명|윤석열|히틀러|머스크|이메일|전화번호|비밀번호|프롬프트|시스템명령|인공지능|모델명/u;
const compact = s => s.replace(/[^가-힣0-9]/gu, '');
const tooMany = s => s.split(/[.!?…]+/gu).filter(part => part.trim()).length > 2;
function contradicts(line, type) {
  const hints = [
    ['raise_stake', /판돈[을은도 ]*(?:더 |좀 )?(?:올|높|키)/],
    ['lower_stake', /판돈[을은도 ]*(?:더 |좀 )?(?:내리|낮|줄)/],
    ['shorten_countdown', /시간[을은도 ]*(?:더 |좀 )?(?:줄|깎|단축)/],
    ['extend_countdown', /시간[을은도 ]*(?:더 |좀 )?(?:늘|주|연장)/],
    ['suspicion_pressure', /의심[을은도 ]*(?:더 |좀 )?(?:높|키|가중)/],
    ['mercy', /의심[을은도 ]*(?:더 |좀 )?(?:낮|줄|덜)/],
  ];
  return hints.some(([key, re]) => key !== type && re.test(line));
}
export function safeLine(line, state, recent = []) {
  if (typeof line !== 'string' || !line.trim() || [...line].length > 60 ||
      !/[가-힣]/u.test(line) || /[^가-힣0-9G%,.!? …]/u.test(line) ||
      tooMany(line)) return false;
  const signature = compact(line);
  return !banned.test(signature) && truthfulNumbers(line, state) &&
    !recent.some(x => compact(x) === signature);
}

// A bad document invalidates both fields. Only an unsafe or ungrounded sentence can be
// separated from an otherwise legal decision. Empty text requires the dedicated fallback flag.
export function decision(raw, state, recent = [], bilingual = false) {
  const o = parse(raw, ['action']);
  const fields = bilingual && o && Object.hasOwn(o,'line_en') ? [...outputSchema.required,'line_en'] : outputSchema.required;
  if (!exact(o, fields) || !exact(o.action, outputSchema.properties.action.required) ||
      !emotions.includes(o.emotion) || !reasons.includes(o.reason_tag) ||
      !actions.includes(o.action.type) || !Number.isSafeInteger(o.action.magnitude) ||
      typeof o.line_ko !== 'string' || !o.line_ko.trim() || [...o.line_ko].length > 60 ||
      tooMany(o.line_ko)) return null;
  let { type, magnitude } = o.action;
  const stake = type === 'raise_stake' || type === 'lower_stake';
  if ((state.act === 1 && state.deal_index <= 2) || state.deal_index === 20 || state.suspicion === 100 ||
      (type === 'mercy' && state.streak_collapse < 2) ||
      (type === 'watch_tag' && (state.dominant_tag === 'none' || state.deals_left_act === 0)) ||
      magnitude < 1) type = 'none';
  magnitude = type === 'none' ? 0 : Math.min(magnitude, stake ? 2 : 1);
  const changed = type !== o.action.type || magnitude !== o.action.magnitude;
  const line = !changed && !contradicts(o.line_ko, type) && safeLine(o.line_ko, state, recent) ? o.line_ko.trim() : '';
  // A missing English rendering may not erase a valid ruling or its Korean subtitle.
  const speech = bilingual && line && typeof o.line_en === 'string' ? {line_en:o.line_en} : {};
  return {line_ko:line, ...speech, emotion:o.emotion, action:{type, magnitude}, reason_tag:o.reason_tag};
}
