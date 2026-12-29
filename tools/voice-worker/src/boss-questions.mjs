// Player sees this exact line in the Unity panel. Generate the client mirror with sync-questions.mjs.
export const questions = [
  {
    opening:'첫 이자부터 밀리면 손가락으로 받아. 뭘로 갚을 거지?',
    ice:'금의 온도까지 손댔군. 내 이자도 녹일 셈인가?',
    magnet:'쇠가 제멋대로 붙더군. 그 힘은 어디서 났지?',
    living:'네 금은 숨도 쉬나 보지. 무슨 조화야?',
    hollow:'속을 비웠군. 빈자리엔 네 신용을 채울까?',
    conceal:'금 거래에 내 눈은 왜 가려? 뭘 숨겼지?',
    rewind:'같은 장부를 또 쓰게 됐군. 무슨 짓을 한 거야?',
    collapse:'거래가 줄줄이 깨지는데 뭘 믿고 더 빌려 주지?',
    none:'손이 제법 빠르더군. 어디서 배운 솜씨지?',
  },
  {
    ice:'금이 수축하는 소리다. 온도를 왜 바꿨느냐?',
    magnet:'쇠가 딸려 오는 소리다. 무슨 수를 썼느냐?',
    living:'금 사이에서 숨소리가 들렸다. 누구 것이냐?',
    hollow:'통 비어 울더구나. 속을 왜 파냈느냐?',
    conceal:'내 눈은 어차피 어둡다. 왜 더 가리려 드느냐?',
    rewind:'종소리가 되감겼다. 내 귀까지 속일 셈이냐?',
    collapse:'또 같은 파열음이구나. 다음엔 뭐가 다르지?',
    none:'네 심장이 저울보다 먼저 기울더구나. 무엇이 두렵지?',
  },
  {
    ice:'짐의 온도까지 손댔군. 대체 뭘 실었지?',
    magnet:'쇠가 끌려가던데. 누구의 항로를 틀 셈이지?',
    living:'살아 있는 짐은 운임이 달라. 정체부터 밝혀.',
    hollow:'속을 비워서 뭘 실어 날랐지?',
    conceal:'세관도 아닌데 뭘 숨기지? 화주가 누구냐?',
    rewind:'방금 그 파도를 두 번 봤다. 누가 키를 잡았지?',
    collapse:'이대로면 난파야. 손해는 누가 메울 거지?',
    none:'이 짐이 무사히 닿는다고? 담보로 뭘 걸지?',
  },
  {
    ice:'제물의 온도를 바꿨구나. 누구의 지시냐?',
    magnet:'자력으로 신의 추를 당겨? 누구의 계시였지?',
    living:'금 속의 생명은 누구에게 바치는 제물이냐?',
    hollow:'빈자리를 냈구나. 무엇을 모실 참이지?',
    conceal:'제물을 가리다니. 누구의 눈이 두려운가?',
    rewind:'이미 끝난 기도를 돌이켰지. 무슨 죄를 지웠나?',
    collapse:'거듭 거절당한 제물이다. 다시 받을 까닭이 있나?',
    none:'금보다 무거운 맹세를 해라. 무엇을 바치겠느냐?',
  },
  {
    ice:'지옥에서 온도로 장난을 쳤구나. 누굴 위해서지?',
    magnet:'쇠붙이만 끌어당긴 게 맞니? 뭘 노렸지?',
    living:'금에 심장이 뛰던데. 네 목숨 대신 내놓은 거니?',
    hollow:'속이 비었더구나. 영혼을 담아 갈 생각이었니?',
    conceal:'내 눈을 피할 수 있겠니? 뭘 숨겼지?',
    rewind:'시간을 훔친 값은 누가 치르지?',
    collapse:'자꾸 무너지는군. 이젠 네 목숨을 걸 차례니?',
    none:'내가 왜 널 살려 보내야 하지? 달콤한 거짓말도 좋아.',
  },
];

// Same five voices as the ordinary interrogation. No extra client fields.
export const retorts = [
  {kept:'약속은 지켰군. 그래, 얼마를 더 맡겨 보라고?',broken:'첫 약속부터 부도야. 내게 뭘 더 맡길 수 있지?'},
  {kept:'약속대로군. 이제 네 숨소리를 믿어도 될까?',broken:'안 쓰겠다던 소리가 또 들리더라. 왜지?'},
  {kept:'약속은 지켰어. 다음 배엔 뭘 실을 거지?',broken:'서약을 바다에 버렸나? 변명은 있겠지?'},
  {kept:'맹세를 지켰구나. 다음엔 무엇을 바치겠느냐?',broken:'네 맹세가 깨졌다. 누구의 거짓을 대신 짊어졌지?'},
  {kept:'말을 지켰네. 목숨 말고 다른 걸 걸어 볼래?',broken:'약속을 어겼구나. 이제 뭘 믿고 널 살려 줄까?'},
];

export function questionFor(s, proof) {
  if (proof === 'kept' || proof === 'broken') return retorts[s.act-1][proof];
  const key = s.dominant_tag !== 'none' ? s.dominant_tag : s.deal_index === 1 ? 'opening' :
    s.streak_collapse >= 2 ? 'collapse' : s.rewind_uses_run ? 'rewind' : 'none';
  return questions[s.act-1][key];
}
