// Player sees this exact line in the Unity panel. Generate the client mirror with sync-questions.mjs.
export const questions = [
  {
    opening:'내 돈은 어디서 갚을 셈이지? 날 한번 납득시켜 봐.',
    ice:'금에서 물이 떨어지던데. 내 돈도 녹여 먹게?',
    magnet:'자석값까지 이자로 쳐 줄까? 용도부터 불어.',
    living:'네 금은 숨도 쉬나 보지. 무슨 조화야?',
    hollow:'금괴 속 빈 데엔 뭘 채웠지? 네 신용이라도?',
    conceal:'내 눈앞에서 천을 덮어? 밑에 뭐가 있었지?',
    rewind:'같은 장부를 또 쓰게 됐군. 무슨 짓을 한 거야?',
    collapse:'거래가 줄줄이 깨지는데 뭘 믿고 더 빌려 주지?',
    none:'손이 제법 빠르더군. 어디서 배운 솜씨지?',
  },
  {
    ice:'물방울 소리가 났다. 금 말고 뭘 올렸느냐?',
    magnet:'쇠가 딸려 오는 소리다. 자석은 왜 가져왔지?',
    living:'금 사이에서 숨소리가 들렸다. 누구 것이냐?',
    hollow:'통 비어 울더구나. 속을 왜 파냈느냐?',
    conceal:'천 스치는 소리 뒤에 뭘 감췄느냐?',
    rewind:'종소리가 되감겼다. 내 귀까지 속일 셈이냐?',
    collapse:'또 같은 파열음이구나. 다음엔 뭐가 다르지?',
    none:'네 심장이 저울보다 먼저 기울더구나. 무엇이 두렵지?',
  },
  {
    ice:'얼음은 선창에 두랬지. 왜 내 저울까지 왔지?',
    magnet:'자석으로 항로를 틀 셈이냐? 어디에 썼지?',
    living:'살아 있는 짐은 운임이 달라. 정체부터 밝혀.',
    hollow:'금괴를 비워서 뭘 실어 날랐지?',
    conceal:'세관도 아닌데 천을 씌워? 화주가 누구냐?',
    rewind:'방금 그 파도를 두 번 봤다. 누가 키를 잡았지?',
    collapse:'이대로면 난파야. 손해는 누가 메울 거지?',
    none:'이 짐이 무사히 닿는다고? 담보로 뭘 걸지?',
  },
  {
    ice:'제단에 얼음을 바쳤느냐? 무슨 뜻으로?',
    magnet:'자석으로 신의 추를 당겨? 누구의 계시였지?',
    living:'금 속의 생명은 누구에게 바치는 제물이냐?',
    hollow:'황금에 빈자리를 냈구나. 무엇을 모실 참이지?',
    conceal:'성물을 천으로 가리다니. 누구의 눈이 두려운가?',
    rewind:'이미 끝난 기도를 돌이켰지. 무슨 죄를 지웠나?',
    collapse:'거듭 거절당한 제물이다. 다시 받을 까닭이 있나?',
    none:'금보다 무거운 맹세를 해라. 무엇을 바치겠느냐?',
  },
  {
    ice:'여긴 불지옥인데 얼음을 들였구나. 누굴 식혀 주려고?',
    magnet:'자석이 끌어당긴 게 쇳조각뿐일까? 뭘 노렸지?',
    living:'금에 심장이 뛰던데. 네 목숨 대신 내놓은 거니?',
    hollow:'금괴가 비었더구나. 영혼을 담아 갈 생각이었니?',
    conceal:'천 한 장이면 내가 못 볼 줄 알았니? 뭘 가렸지?',
    rewind:'시간을 훔친 값은 누가 치르지?',
    collapse:'자꾸 무너지는군. 이젠 네 목숨을 걸 차례니?',
    none:'내가 왜 널 살려 보내야 하지? 달콤한 거짓말도 좋아.',
  },
];

export function questionFor(s) {
  const key = s.deal_index === 1 ? 'opening' : s.dominant_tag !== 'none' ? s.dominant_tag :
    s.streak_collapse >= 2 ? 'collapse' : s.rewind_uses_run ? 'rewind' : 'none';
  return questions[s.act-1][key];
}
