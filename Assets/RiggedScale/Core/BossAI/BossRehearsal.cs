#if RIGGEDSCALE_COMON && RIGGEDSCALE_COMON_REHEARSAL
using System;

namespace RiggedScale.Core
{
    // Optional, clearly labelled local rehearsal. No model, persistence, TTS or automatic
    // fallback. The response must pass the exact same decoder and controller caps.
    public static class BossRehearsal
    {
        static readonly string[] QuestionsBack = {
            "말은 좋군. 이자는 말로 못 갚아.",
            "숨 고르는 소리까지 들린다.",
            "그 얘긴 부두에서 지겹게 들었지.",
            "혀끝의 맹세는 제물이 못 된다.",
            "그 뻔뻔함은 꽤 마음에 드는구나."
        };
        static readonly string[] Called = {
            "장부에 다 적혔다. 손부터 보지.",
            "귀는 못 속인다. 그 소릴 기억하마.",
            "선하증권에 찍혔다. 짐을 뒤지겠다.",
            "제단이 기억한다. 그 수법을 지켜보마.",
            "내 장부는 안 타거든. 그 수법은 지켜볼게."
        };
        static readonly string[] Raised = {
            "좋아. 그 배짱에 판돈을 더 얹지.",
            "목소리가 안 떨리는군. 판돈을 올리마.",
            "큰물에서 놀겠다고? 판돈을 올리지.",
            "네 맹세만큼 판돈을 키워 주마.",
            "그 목숨값이면 되겠네. 판돈을 올리자."
        };
        static readonly string[] Acknowledged = {
            "다음 장부에서 그 흔적이 없어야 할 거야.",
            "그 울림이 다시 들리면 알겠지.",
            "다음 짐을 열어 보면 알겠군.",
            "그 맹세를 제단 앞에 새겨라.",
            "그 말도 네 계약서에 새길게."
        };
        static readonly string[] Broken = {
            "부도난 약속도 빚이야. 더 의심스럽군.",
            "맹세와 울림이 다르구나. 경계하마.",
            "빈말을 실어 왔나. 똑똑히 보겠다.",
            "맹세가 깨졌다. 더욱 엄하게 심판하마.",
            "깨진 약속도 내 거야. 지켜볼게."
        };
        static readonly string[] Kept = {
            "말은 지켰군. 돈도 지켜 봐.",
            "들리는 대로 믿어 주마.",
            "약속은 지켰군. 배에 올라.",
            "그 맹세를 받아 두겠다.",
            "네가 약속을 지키니 더 궁금하네."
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
                case ItemTag.Living: return s.Contains("생물") || s.Contains("쥐") || s.Contains("살아있");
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
                if (denial) return Say("장부를 다시 봐. 네 손자국이 남았잖아.", "suspicious");
                if (prior == PledgeProof.Broken)
                    return Say(s.Contains("유품") ? "죽은 사람 뒤에 숨지 마. 이번만이다." :
                        "약속이 싸구려군. 이번만 눈감아 주지.", "suspicious");
                if (promise && s.Contains("유품")) return Say("고인 이름까지 걸었군. 다음 판에 보지.", "threatening");
                if (promise) return Say(Acknowledged[i], "threatening");
                if (prior == PledgeProof.Kept)
                    return Say(s.Contains("손") ? "그 손, 다음에도 잘 보이게 둬." :
                        "신용은 생겼군. 배짱도 있는지 보자.", "pleased");
                if (stakes && !refuse) return Say("서두르지 마. 세 번째부터 판돈을 걸지.", "mocking");
                if (s.Contains("유품")) return Say("그리 귀한 물건을 왜 내게 맡겨?", "suspicious");
                if (seen && state.DominantTag == ItemTag.Conceal)
                    return Say("가릴 건 네 빚이지, 내 눈이 아니야.", "mocking");
                if (s.Contains("갚") || s.Contains("팔") || s.Contains("돈"))
                    return Say("그 약속 장부에 적어 두지. 이자도 같이.", "calm");
                return Say(QuestionsBack[i], "suspicious");
            }
            if (prior == PledgeProof.Broken)
                return Say(Broken[i], "furious", "suspicion_pressure", 1);
            if (denial)
            {
                if (state.DealsLeftAct > 0 && denied == state.DominantTag && outlook?.Watch != false)
                    return Say(Called[i], "suspicious", "watch_tag", 1);
                return Say("장부에 남았다. 의심만 더 커지는군.", "furious", "suspicion_pressure", 1);
            }
            if (promise) return Say(Acknowledged[i], "suspicious");
            // The rehearsal is deliberately conservative with negation and mixed asks.
            if (refuse || (stakes && smaller) || (time && mention)) return Say(QuestionsBack[i], "suspicious");
            if (prior == PledgeProof.Kept && !stakes)
                return Say(Kept[i], "pleased");
            if (outlook?.Mercy != false && state.StreakCollapse >= 2 &&
                (s.Contains("기회") || s.Contains("살려") || s.Contains("자비")))
                return Say("바닥까지 갔구나. 이번만 눈감아 주지.", "calm", "mercy", 1);
            if (hurry || (time && smaller))
            {
                if (outlook?.Shorten == false) return Say("재촉해 봐야 내 시계는 안 빨라져.", "mocking");
                return Say("그럼 손이 얼마나 빠른지 볼까.", "mocking", "shorten_countdown", 1);
            }
            if (s.Contains("천천히") || (time && (s.Contains("줘") || s.Contains("늘") || s.Contains("더") ||
                s.Contains("연장") || s.Contains("moretime"))))
            {
                if (outlook?.Extend == false) return Say("시간까지 외상으로 달라고?", "mocking");
                return Say("여유를 주지. 대신 네 몫은 줄어들 거야.", "calm", "extend_countdown", 1);
            }
            if (mention && smaller)
                return Say("소심하기는. 판돈을 덜어 주지.", "mocking", "lower_stake", 1);
            int room = outlook?.Raises ?? 2;
            if (stakes && room == 0) return Say("이미 충분히 걸었어. 이번엔 네 차례야.", "threatening");
            if (stakes && i == 4 && seen && s.Contains("화물"))
                return Say("화물보다 네 배짱이 비싸겠네. 더 얹어 줄게.", "pleased", "raise_stake", room);
            if (stakes)
                return Say(Raised[i], "pleased", "raise_stake", seen && !denial ? room : 1);
            if (seen)
                return Say("용도가 따로 있었다고? 일단 믿어 주지.", "calm");
            return Say(QuestionsBack[i], "suspicious");
        }
    }
}
#endif
