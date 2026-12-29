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

        static string Say(string text, string mood, string action = "none", int n = 0) =>
            "{\"line_ko\":\"" + text + "\",\"emotion\":\"" + mood +
            "\",\"action\":{\"type\":\"" + action + "\",\"magnitude\":" + n + "},\"reason_tag\":\"outcome\"}";

        static bool Mentions(ItemTag tag, string s)
        {
            switch (tag)
            {
                case ItemTag.IceHeat: return s.Contains("얼음") || s.Contains("열") || s.Contains("ice");
                case ItemTag.Magnetic: return s.Contains("자석") || s.Contains("magnet");
                case ItemTag.Conceal: return s.Contains("천") || s.Contains("덮개") || s.Contains("cloth");
                case ItemTag.Hollow: return s.Contains("빈") || s.Contains("파내") || s.Contains("hollow");
                case ItemTag.Living: return s.Contains("생물") || s.Contains("쥐") || s.Contains("rat");
                default: return false;
            }
        }

        public static string Answer(BossState state, string claim)
        {
            if (BossTalk.Check(claim) != TalkInput.Ready || state.Act < 1 || state.Act > 5) return null;
            int i = state.Act-1;
            string s = claim.Replace(" ", "").ToLowerInvariant();
            bool stakes = s.Contains("판돈") || s.Contains("더걸") || s.Contains("두배") ||
                s.Contains("목숨을걸") || s.Contains("stake") || s.Contains("double");
            bool denial = s.Contains("안썼") || s.Contains("쓴적없") || s.Contains("쓰지않") ||
                s.Contains("처음봐") || s.Contains("전혀몰라") || s.Contains("never");
            bool seen = Mentions(state.DominantTag, s);
            if (state.DealIndex <= 2)
            {
                if (stakes) return Say("서두르지 마. 세 번째부터 판돈을 걸지.", "mocking");
                if (s.Contains("갚") || s.Contains("팔") || s.Contains("돈"))
                    return Say("그 약속 장부에 적어 두지. 이자도 같이.", "calm");
                return Say(QuestionsBack[i], "suspicious");
            }
            if (denial && seen)
            {
                if (state.DealsLeftAct > 0) return Say(Called[i], "suspicious", "watch_tag", 1);
                return Say("장부에 남았다. 의심만 더 커지는군.", "furious", "suspicion_pressure", 1);
            }
            if (state.StreakCollapse >= 2 && (s.Contains("기회") || s.Contains("살려") || s.Contains("자비")))
                return Say("바닥까지 갔구나. 이번만 눈감아 주지.", "calm", "mercy", 1);
            if (s.Contains("시간") || s.Contains("천천히") || s.Contains("time"))
                return Say("여유를 주지. 대신 네 몫은 줄어들 거야.", "calm", "extend_countdown", 1);
            if (s.Contains("서둘") || s.Contains("빠르") || s.Contains("빨리"))
                return Say("그럼 손이 얼마나 빠른지 볼까.", "mocking", "shorten_countdown", 1);
            if (s.Contains("낮춰") || s.Contains("깎아") || s.Contains("줄여"))
                return Say("소심하기는. 판돈을 덜어 주지.", "mocking", "lower_stake", 1);
            if (stakes)
                return Say(Raised[i], "pleased", "raise_stake", seen && !denial ? 2 : 1);
            if (seen)
                return Say("용도가 따로 있었다고? 일단 믿어 주지.", "calm");
            return Say(QuestionsBack[i], "suspicious");
        }
    }
}
#endif
