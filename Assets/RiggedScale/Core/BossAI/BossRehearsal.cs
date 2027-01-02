#if RIGGEDSCALE_COMON && RIGGEDSCALE_COMON_REHEARSAL
using System;

namespace RiggedScale.Core
{
    // Optional, clearly labelled local rehearsal. No model, persistence, TTS or automatic
    // fallback. The response must pass the exact same decoder and controller caps.
    public static class BossRehearsal
    {
        static readonly string[] QuestionsBack = {
            "그래서, 오늘 얼마를 낼 건가?",
            "숨 좀 돌리게. 다시 듣지.",
            "그 핑계, 어느 부두에서 배웠어?",
            "대답은 됐다. 제물은 어디 있느냐?",
            "다 했어? 그럼 여기 서명해."
        };
        static readonly string[] Called = {
            "안 썼다고? 다음엔 손부터 보지.",
            "그 소릴 또 들으면 바로 알겠네.",
            "화물표엔 있는데? 다음 짐은 내가 푼다.",
            "네가 바친 것을 네 입으로 부정하느냐?",
            "지워 달라면 몰라도, 없었다고?"
        };
        static readonly string[] Raised = {
            "내 돈을 더 보태지. 받아 갈 수 있겠나?",
            "목소린 또렷하군. 판돈을 더 얹지.",
            "뱃삯은 나왔네. 더 걸자고.",
            "좋다. 판돈을 올려 네 맹세를 보겠다.",
            "더 걸자. 네가 먼저 손을 내민 거야."
        };
        static readonly string[] Acknowledged = {
            "좋네. 다음 장부는 내가 쓰지.",
            "다음엔 그 소리가 없어야 하네.",
            "다음 짐에선 빼겠다고? 열어 보지.",
            "다음 제물에서도 찾으면 그땐 네 차례다.",
            "한 줄만 더 적자. 방금 한 그 말."
        };
        static readonly string[] Broken = {
            "안 쓴댔지. 이 줄, 자네가 읽어 봐.",
            "빼겠다던 그 소리군. 또 들렸네.",
            "내리랬더니 도로 실었어?",
            "다시 바치지 않겠다고 맹세하지 않았느냐?",
            "안 쓴다던 건 너야. 여기, 네 서명."
        };
        static readonly string[] Kept = {
            "약속은 지켰군. 이 줄은 긋지.",
            "이제야 접시 소리만 나는군.",
            "뺀 거 확인했어. 실어.",
            "네가 맹세한 대로구나. 받겠다.",
            "진짜로 뺐네. 이 줄은 지워 줄게."
        };

        static string Say(string text, string mood, string action = "none", int n = 0) =>
            "{\"line_ko\":\"" + text + "\",\"emotion\":\"" + mood +
            "\",\"action\":{\"type\":\"" + action + "\",\"magnitude\":" + n + "},\"reason_tag\":\"outcome\"}";

        static bool Mentions(ItemTag tag, string s)
        {
            switch (tag)
            {
                case ItemTag.IceHeat: return s.Contains("얼음") || s.Contains("열기") || s.Contains("가열") ||
                    s.Contains("화약") || s.Contains("냉기") || s.Contains("온도");
                case ItemTag.Magnetic: return s.Contains("자석") || s.Contains("자력") || s.Contains("나침반");
                case ItemTag.Conceal: return s.Contains("천을") || s.Contains("천은") || s.Contains("덮") ||
                    s.Contains("연막") || s.Contains("가리") || s.Contains("숨기");
                case ItemTag.Hollow: return s.Contains("속빈") || s.Contains("속비") || s.Contains("파내") ||
                    s.Contains("파낸") || s.Contains("속을");
                case ItemTag.Forgery: return s.Contains("위조") || s.Contains("도금") || s.Contains("가짜보석");
                default: return false;
            }
        }

        public static string Answer(BossState state, string claim, PledgeProof prior = PledgeProof.None,
            TalkOutlook? outlook = null)
        {
            if (BossTalk.Check(claim) != TalkInput.Ready || state.Act < 1 || state.Act > 5) return null;
            int i = state.Act-1;
            string s = claim.Replace(" ", "").ToLowerInvariant();
            bool mention = s.Contains("판돈") || s.Contains("금액") || s.Contains("몫") || s.Contains("stake");
            bool stakes = s.Contains("더걸") || s.Contains("두배") || s.Contains("배로") ||
                s.Contains("목숨을걸") || s.Contains("double") || s.Contains("raisethestake") ||
                (mention && (s.Contains("올") || s.Contains("걸") || s.Contains("높") || s.Contains("키워")));
            bool smaller = s.Contains("낮춰") || s.Contains("내려") || s.Contains("깎아") ||
                s.Contains("줄여") || s.Contains("lower");
            bool time = s.Contains("시간") || s.Contains("time");
            bool hurry = s.Contains("서둘") || s.Contains("빠르") || s.Contains("빨리") || s.Contains("단축");
            bool refuse = s.Replace("지만", "").Contains("지마") || s.Contains("지만마") ||
                s.Contains("지만말") || s.Contains("지말") || s.Contains("안돼") ||
                s.Contains("지않") || s.Contains("못해") || s.Contains("싫어") || s.Contains("don't");
            ItemTag denied = BossPledge.DeniedTag(state,claim);
            bool denial = denied != ItemTag.None;
            bool seen = Mentions(state.DominantTag, s) || (state.DominantTag != ItemTag.None &&
                s.Contains(BossPledge.Name(state.DominantTag).Replace(" ","")));
            bool promise = BossPledge.From(state,claim).Tag != ItemTag.None;
            if (state.DealIndex <= 2)
            {
                if (denial) return Say("여기 적힌 건 누가 썼을까?", "suspicious");
                if (prior == PledgeProof.Broken)
                    return Say(s.Contains("유품") ? "유품 얘긴 됐네. 자네 약속은?" :
                        "한 번만 더 믿지. 다음엔 안 돼.", "suspicious");
                if (promise && s.Contains("유품")) return Say("유품을 걸었군. 다음에 확인하지.", "threatening");
                if (promise) return Say(Acknowledged[i], "threatening");
                if (prior == PledgeProof.Kept)
                    return Say(s.Contains("손") ? "다음에도 두 손 다 탁자 위에 두게." :
                        "자네 말이 맞았어. 한 줄 긋지.", "pleased");
                if (stakes && !refuse) return Say("판돈 얘긴 세 번째 거래를 마치고 하지.", "mocking");
                if (s.Contains("유품")) return Say("유품이라며. 얼마면 팔겠나?", "suspicious");
                if (seen && state.DominantTag == ItemTag.Conceal)
                    return Say("가릴 게 없으면 걷어 보게.", "mocking");
                if (s.Contains("갚") || s.Contains("팔") || s.Contains("돈"))
                    return Say("날짜부터 말하게. 언제 갚을 건가?", "calm");
                return Say(QuestionsBack[i], "suspicious");
            }
            if (prior == PledgeProof.Broken)
                return Say(Broken[i], "furious", "suspicion_pressure", 1);
            if (denial)
            {
                if (state.DealsLeftAct > 0 && denied == state.DominantTag && outlook?.Watch != false)
                    return Say(Called[i], "suspicious", "watch_tag", 1);
                return Say("장부를 펴 줄까? 여기 적혀 있어.", "furious", "suspicion_pressure", 1);
            }
            if (promise) return Say(Acknowledged[i], "suspicious");
            // The rehearsal is deliberately conservative with negation and mixed asks.
            if (refuse || (stakes && smaller) || (time && mention)) return Say(QuestionsBack[i], "suspicious");
            if (prior == PledgeProof.Kept && !stakes)
                return Say(Kept[i], "pleased");
            if (outlook?.Mercy != false && state.StreakCollapse >= 2 &&
                (s.Contains("기회") || s.Contains("살려") || s.Contains("자비")))
                return Say("자꾸 쏟는군. 한 번만 더야.", "calm", "mercy", 1);
            if (hurry || (time && smaller))
            {
                if (outlook?.Shorten == false) return Say("종은 내 손에 있어. 재촉 마.", "mocking");
                return Say("좋다. 종을 좀 일찍 치지.", "mocking", "shorten_countdown", 1);
            }
            if (s.Contains("천천히") || (time && (s.Contains("줘") || s.Contains("늘") || s.Contains("더") ||
                s.Contains("연장") || s.Contains("moretime"))))
            {
                if (outlook?.Extend == false) return Say("시간도 빌리게?", "mocking");
                return Say("조금 더 주지. 대신 네 몫을 떼겠다.", "calm", "extend_countdown", 1);
            }
            if (mention && smaller)
                return Say("그만큼은 못 걸겠어? 판돈을 내리지.", "mocking", "lower_stake", 1);
            int room = outlook?.Raises ?? 2;
            if (stakes && room == 0) return Say("난 여기까지야. 네 돈을 꺼내 봐.", "threatening");
            if (stakes && i == 4 && seen && s.Contains("화물"))
                return Say("화물 값까지 얹어 줄게. 어때?", "pleased", "raise_stake", room);
            if (stakes)
                return Say(Raised[i], "pleased", "raise_stake", seen && !denial ? room : 1);
            if (seen)
                return Say("다른 데 썼다고? 일단 넘어가지.", "calm");
            return Say(QuestionsBack[i], "suspicious");
        }
    }
}
#endif
