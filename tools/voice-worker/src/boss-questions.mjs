// Player sees this exact line in the Unity panel. Generate the client mirror with sync-questions.mjs.
export const questions = [
  {
    opening:'첫 이자부터 받지. 뭘로 갚을 건가?',
    ice:'금 온도가 왜 이래? 오기 전에 뭘 했나?',
    magnet:'쇠가 혼자 움직이네. 밑에 뭐가 있나?',
    living:'저게 방금 꿈틀했지? 뭘 데려왔나?',
    hollow:'속이 빈 금이군. 거기 뭘 넣었지?',
    conceal:'금 파는 사람이 왜 가리나? 밑에 뭐가 있지?',
    rewind:'종은 또 울렸는데 장부는 같은 줄이야. 왜지?',
    collapse:'또 쏟았군. 이러고도 더 빌려 달라고?',
    none:'두 손 다 탁자에 올려 봐. 뭘 쥐고 있나?',
  },
  {
    ice:'금에 손을 대 보게. 온도가 왜 이렇지?',
    magnet:'쇠붙이가 끌리는군. 저울 밑에 뭘 뒀나?',
    living:'금 사이에서 달각거려. 뭐가 기어 다니나?',
    hollow:'속이 텅 비어 울려. 누가 파냈나?',
    conceal:'지금 덮은 건가? 스치는 소리가 났네.',
    rewind:'종이 거꾸로 울었어. 자넨 못 들었나?',
    collapse:'이번에도 바닥에 떨어졌네. 어디서 미끄러졌나?',
    none:'종을 칠 때 숨을 멈추더군. 왜 그랬나?',
  },
  {
    ice:'짐 온도가 이상해. 어디 뒀던 거야?',
    magnet:'쇠가 왜 저리 쏠려? 밑에 뭘 달았어?',
    living:'산 짐은 따로 신고해. 뭐가 기어 다녀?',
    hollow:'짐짝 안이 비었어. 뭘 빼돌렸지?',
    conceal:'짐 덮은 건 누구 지시야? 화주 이름 대.',
    rewind:'방금 그 파도, 아까도 봤어. 뭘 돌린 거야?',
    collapse:'또 쏟았어? 갑판 찍힌 건 누가 물어?',
    none:'짐값을 네가 보증해? 뭘 걸 건데?',
  },
  {
    ice:'제물의 온도를 왜 바꿨느냐?',
    magnet:'추가 저절로 움직인다. 무슨 짓이냐?',
    living:'제물 사이에 숨 쉬는 게 있다. 무엇이냐?',
    hollow:'금에 빈자리를 냈구나. 무얼 채웠느냐?',
    conceal:'내 앞에서 무얼 가렸느냐?',
    rewind:'끝난 기도를 돌려놓았구나. 어느 대목이 걸리더냐?',
    collapse:'또 무너졌구나. 이번엔 무엇을 받쳤느냐?',
    none:'손을 펴라. 그 손으로 무엇을 바치겠느냐?',
  },
  {
    ice:'여기까지 와서 온도를 바꿔? 뭐가 그리 급했어?',
    magnet:'쇠가 네 손을 따라가네. 어떻게 했어?',
    living:'저 조그만 숨소리, 네 건 아니지?',
    hollow:'속이 비었네. 네가 들어갈 자리야?',
    conceal:'그 손 좀 치워 볼래? 밑에 뭐가 있나 보게.',
    rewind:'네가 돌려놓은 시간도 외상으로 달까?',
    collapse:'또 떨어졌네. 다음엔 널 묶어 둘까?',
    none:'네 이름 옆에 한 칸 비었어. 뭘 걸래?',
  },
];

// Same five voices as the ordinary interrogation. No extra client fields.
export const retorts = [
  {kept:'약속은 지켰군. 얼마를 더 걸 텐가?',broken:'안 쓴다더니 또 썼군. 장부를 읽어 줄까?'},
  {kept:'이번엔 그 소리가 안 났네. 다음에도 그럴까?',broken:'안 쓰겠다던 소리가 또 났네. 설명해 보게.'},
  {kept:'말한 대로 뺐군. 다음 짐은 뭐야?',broken:'빼겠다던 짐이 왜 또 실렸어?'},
  {kept:'맹세를 지켰구나. 다음엔 무엇을 바치겠느냐?',broken:'맹세한 입으로 답해라. 어째서 또 썼느냐?'},
  {kept:'한 줄 지워 줄게. 다음 칸엔 뭘 적을까?',broken:'네가 서명한 줄이야. 벌써 잊었어?'},
];

export function questionFor(s, proof) {
  if (proof === 'kept' || proof === 'broken') return retorts[s.act-1][proof];
  const key = s.dominant_tag !== 'none' ? s.dominant_tag : s.deal_index === 1 ? 'opening' :
    s.streak_collapse >= 2 ? 'collapse' : s.rewind_uses_run ? 'rewind' : 'none';
  return questions[s.act-1][key];
}
