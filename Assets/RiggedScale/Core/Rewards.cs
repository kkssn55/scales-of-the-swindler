using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>성사한 거래의 등급. 도장 구간에서 가장 멀리 기운 각도로 정한다.</summary>
    public enum DealGrade { None, Pass, Good, Great, Perfect }

    /// <summary>성사한 거래에서 인정된 재주. 등급 아래에 하나씩 붙는다.</summary>
    [Flags]
    public enum DealFeat
    {
        None = 0,
        Clean = 1,              // 의심이 하나도 오르지 않았다
        NearCollapse = 2,       // 무너지는 각도의 80%를 넘겼다가 돌아왔다
        RewindSave = 4,         // 되감은 뒤에 성사했다
        Hairline = 8,           // 허용 띠의 끝 10%에서 버텼다
        LateReturn = 16,        // 도장 구간 직전 0.25초까지 띠 밖이었다
        BigSwindle = 32,        // 넘긴 금괴의 무게 절반 넘게 속였다
        NewCombo = 64,          // 처음 써 본 수법이 있다
        Swift = 128,            // 배치를 20초 안에 끝냈다
    }

    public enum LootKind { Coins, Item, Ease, Mend, Rewind }

    /// <summary>성사한 뒤 고르는 전리품 한 장.</summary>
    public struct LootOption
    {
        public LootKind kind;
        public string itemId;       // Item만
        public int amount;          // Coins: G, Ease: 의심 %, Mend: 내구도, Rewind: 횟수
        public int tier;            // 0 일반, 1 희귀, 2 대박
        public bool contraband;     // 밀수품이다 (걸리면 위험하다)
    }

    /// <summary>
    /// 보상의 규칙. 판정과 지급은 그대로 두고, 잘한 것을 알아보고 이름을 붙인다. 시각이나 프레임을 읽지 않는 순수 함수라서
    /// 되감기, 리플레이, 테스트에서 같은 값이 나온다.
    /// </summary>
    public static class Rewards
    {
        public const float SwiftSec = 20f;
        public const float PerfectDeg = 0.5f, GreatDeg = 1.2f, GoodDeg = 2.0f;          // 허용 ±3°일 때. 허용 띠가 좁으면 같은 비율로 좁아진다
        public const float BasementSlackDeg = 0.3f, ShipSlackDeg = 0.6f;                // 전차와 파도가 흔드는 만큼은 봐준다
        public const float HairlineRatio = 0.90f, NearCollapseRatio = 0.80f;
        public const int LateReturnSteps = 25, BigSwindlePercent = 50;
        public const float NearMissDeg = 0.5f;          // 이만큼 모자란 실패는 "아깝다"

        /// <summary>도장 구간에서 가장 멀리 기운 각도.</summary>
        public static float WorstDeg(DealResult r) { return Math.Max(Math.Abs(r.windowMinDeg), Math.Abs(r.windowMaxDeg)); }

        public static DealGrade Grade(DealOutcome outcome, float worstDeg, float toleranceDeg, EnvKind env)
        {
            if (outcome != DealOutcome.Success) return DealGrade.None;
            float k = toleranceDeg / 3f;
            float slack = env == EnvKind.Basement ? BasementSlackDeg : (env == EnvKind.Ship ? ShipSlackDeg : 0f);
            if (worstDeg <= (PerfectDeg + slack) * k) return DealGrade.Perfect;
            if (worstDeg <= (GreatDeg + slack) * k) return DealGrade.Great;
            if (worstDeg <= (GoodDeg + slack) * k) return DealGrade.Good;
            return DealGrade.Pass;
        }

        public static int Count(DealFeat f)
        {
            int n = 0;
            for (int b = (int)f; b != 0; b &= b - 1) n++;
            return n;
        }

        /// <summary>쏟아지는 금화에 섞이는 루비.</summary>
        public static int Gems(DealGrade grade)
        {
            switch (grade)
            {
                case DealGrade.Perfect: return Cascade.MaxGems;
                case DealGrade.Great: return 8;
                case DealGrade.Good: return 4;
                case DealGrade.Pass: return 1;
                default: return 0;
            }
        }

        public const int MaxLootScore = 8;

        /// <summary>전리품 운 (0~8): 잘 맞추고, 재주가 많고, 연달아 속일수록 좋다.</summary>
        public static int LootScore(DealGrade grade, DealFeat feats, int streak)
        {
            if (grade == DealGrade.None) return 0;
            return (int)grade - 1 + Math.Min(3, Count(feats)) + Math.Min(2, Math.Max(0, streak - 1));
        }

        /// <summary>전리품 한 장이 대박일 확률과 희귀일 확률 (%). 나머지는 일반이다. 카드마다 따로 굴린다.</summary>
        public static void LootOdds(int score, out int jackpot, out int rare)
        {
            score = Math.Max(0, Math.Min(MaxLootScore, score));
            jackpot = 2 + 3 * score;
            rare = 20 + 7 * score;
        }

        /// <summary>한 거래의 점수. 판이 끝났을 때 칭호를 정한다.</summary>
        public static int Points(DealGrade grade, DealFeat feats)
        {
            int[] by = { 0, 10, 15, 25, 40 };
            return by[(int)grade] + 5 * Count(feats);
        }
    }

    /// <summary>한 판의 성적. 판이 끝나면 요약 화면이 읽는다.</summary>
    public sealed class RunSummary
    {
        public readonly int[] grades = new int[5];      // DealGrade별 성사 수
        public int wins, deals, points, bestStreak, bestPayoutG, totalPayoutG, combosFound;
        public float swindledKg;

        /// <summary>칭호가 바뀌는 점수. 빚을 못 갚고 끝난 판의 점수는 거의 400을 넘지 않는다.</summary>
        public static readonly int[] RankAt = { 70, 200, 300 };

        /// <summary>점수로 정하는 칭호. 마지막 빚까지 갚았으면 언제나 가장 높은 칭호다.</summary>
        public string Rank(bool cleared)
        {
            if (cleared) return "저울의 주인";
            if (points >= RankAt[2]) return "황금 손";
            if (points >= RankAt[1]) return "저울 기술자";
            if (points >= RankAt[0]) return "동네 사기꾼";
            return "견습 사기꾼";
        }

        internal void Reset()
        {
            Array.Clear(grades, 0, grades.Length);
            wins = deals = points = bestStreak = bestPayoutG = totalPayoutG = combosFound = 0;
            swindledKg = 0f;
        }
    }

    /// <summary>
    /// 지금 배치가 평형에 얼마나 가까운가. 예측 빔은 띠에 가까워지기 전까지 한쪽 끝(±15°)에 붙어 있어서,
    /// 소품을 놓을 때마다 달라지는 것은 이 값으로 보여 준다. 프리뷰만 읽으므로 되감아도 어긋나지 않는다.
    /// </summary>
    public static class LockOn
    {
        public const int Locked = 4, DeadCenter = 5;

        /// <summary>보스 쪽을 1로 본 플레이어 쪽의 힘 (0~2). 1이면 평형이다.</summary>
        public static float Fill(PreviewResult p)
        {
            if (p.bossTorque <= 0f || float.IsNaN(p.playerTorque30)) return 0f;
            float k = (p.playerTorque30 + p.forceTorque30) / p.bossTorque;
            return k < 0f ? 0f : (k > 2f ? 2f : k);
        }

        /// <summary>0 멀다, 1~3 가까워진다, 4 맞았다, 5 한가운데. 금괴 수가 모자라면 4가 되지 않는다.</summary>
        public static int Level(PreviewResult p, float toleranceDeg, int visibleBars, int requiredBars)
        {
            if (PreviewBeam.InBand(p, toleranceDeg) && visibleBars >= requiredBars)
                return Math.Abs(p.theta30) <= Rewards.PerfectDeg * toleranceDeg / 3f ? DeadCenter : Locked;
            float off = Math.Abs(1f - Fill(p));
            return off <= 0.10f ? 3 : (off <= 0.30f ? 2 : (off <= 0.60f ? 1 : 0));
        }
    }

    /// <summary>도장 구간의 0.1초마다, 띠 안에 있으면 한 음씩 올라가는 딸깍 소리.</summary>
    public static class StampTicks
    {
        public const int EverySteps = 10;

        public static int Count(int steps, int stampStart) => Math.Max(0, steps - 1 - stampStart) / EverySteps;

        public static bool IsTickStep(int step, int steps, int stampStart)
        {
            int k = step - stampStart;
            return k >= EverySteps && step < steps && k % EverySteps == 0;
        }

        /// <summary>몇 번째 딸깍인가 (1부터).</summary>
        public static int Index(int step, int stampStart) { return (step - stampStart) / EverySteps; }
    }

    /// <summary>배치하는 동안의 똑딱임: 5초마다 한 번, 빠른 손이 끝나는 마지막 5초에는 1초마다. 망설이는 시간이 조용하지 않게 한다.</summary>
    public static class SwiftTicks
    {
        /// <summary>배치를 시작하고 sec초까지 난 똑딱임의 수 (5, 10, 15, 16, 17, 18, 19초).</summary>
        public static int By(float sec)
        {
            int s = (int)Math.Floor(Math.Min(sec, Rewards.SwiftSec - 1f));
            return s < 5 ? 0 : (s < 15 ? s / 5 : s - 12);
        }
    }

    /// <summary>정비 시간이 다 되어 갈 때의 똑딱임: 10초 남았을 때부터 1초마다.</summary>
    public static class ShopTicks
    {
        public const int Count = 10;

        /// <summary>leftSec초 남을 때까지 난 똑딱임의 수.</summary>
        public static int By(float leftSec)
        {
            return leftSec > Count ? 0 : Math.Min(Count, Count + 1 - (int)Math.Ceiling(Math.Max(0f, leftSec)));
        }
    }

    /// <summary>
    /// 성사한 순간부터의 시간표. 성사는 되감을 수 없으므로 도장이 찍히는 순간부터 바로 보여 준다:
    /// 도장, 등급, 승리의 화음, 금화가 쏟아지며 올라가는 돈, 재주 딱지.
    /// </summary>
    public static class RewardShow
    {
        public const float GradeAt = 0.10f, ChordAt = 0.16f, PerfectAt = 0.30f;
        public const float PourAt = 0.60f;              // 첫 금화가 접시에 닿기 직전 (Cascade.FirstSec + 떨어지는 시간)
        public const float CoinFrom = 0.72f, CoinEvery = 0.07f;
        public const float FeatFrom = 1.05f, FeatEvery = 0.12f;
        public const float FailWordAt = 0.10f, FailToneAt = 0.16f;

        public const float PopPeak = 1.7f;

        /// <summary>글자가 튀어나와 제자리에 앉는 크기 (처음 PopPeak배, 0.12초에 1배를 살짝 지나쳤다가 0.24초에 돌아온다).</summary>
        public static float Pop(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 0.24f) return 1f;
            if (t < 0.12f) return V3.Mix(PopPeak, 0.93f, V3.Step(0f, 0.12f, t));
            return V3.Mix(0.93f, 1f, V3.Step(0.12f, 0.24f, t));
        }

        /// <summary>돈이 오르는 동안 k번째 금화 소리의 때. 금화가 내려앉는 1초 남짓에 맞춘다.</summary>
        public static float CoinAt(int k) { return CoinFrom + CoinEvery * k; }

        /// <summary>판정 뒤 t초까지 난 금화 소리의 수.</summary>
        public static int CoinsBy(float t)
        {
            if (t < CoinFrom) return 0;
            return Math.Min(SoundMix.CoinCount, 1 + (int)((t - CoinFrom) / CoinEvery + 1e-4f));
        }

        /// <summary>재주 딱지 index가 나타나는 때.</summary>
        public static float FeatAt(int index) { return FeatFrom + FeatEvery * index; }

        /// <summary>
        /// 판정 뒤 t초에 화면에 보일 현금. 아직 받기 전(커밋 전)에도 금화가 내려앉는 만큼 올라간다.
        /// landed는 내려앉은 금화의 비율 (Cascade.Landed). tabG는 아직 안 갚은 외상: 거래값에서 떼이는 만큼은 올라가지 않는다.
        /// </summary>
        public static int CashShown(int cashG, DealResult r, float landed, int tabG = 0)
        {
            if (r == null || r.outcome != DealOutcome.Success) return cashG;
            int kept = r.payoutDueG - (r.committed ? r.tabPaidG : Math.Min(tabG, r.payoutDueG));
            int before = r.committed ? cashG - kept : cashG;
            return before + (int)Math.Round(kept * (double)V3.Clamp01(landed));
        }
    }

    /// <summary>보상의 이름들.</summary>
    public static class RewardText
    {
        public static string Grade(DealGrade g)
        {
            switch (g)
            {
                case DealGrade.Perfect: return "완벽한 사기!";
                case DealGrade.Great: return "감쪽같아!";
                case DealGrade.Good: return "그럴듯해!";
                case DealGrade.Pass: return "턱걸이!";
                default: return "";
            }
        }

        public static string Feat(DealFeat one)
        {
            switch (one)
            {
                case DealFeat.Clean: return "의심 +0";
                case DealFeat.NearCollapse: return "붕괴 직전";
                case DealFeat.RewindSave: return "되감기 역전";
                case DealFeat.Hairline: return "종이 한 장";
                case DealFeat.LateReturn: return "막판 뒤집기";
                case DealFeat.BigSwindle: return "절반 넘게 속임";
                case DealFeat.NewCombo: return "새 수법";
                case DealFeat.Swift: return "빠른 손";
                default: return "";
            }
        }

        public static string Tier(int tier) { return tier >= 2 ? "대박" : (tier == 1 ? "희귀" : "일반"); }

        /// <summary>전리품 카드의 이름과 설명. itemName은 소품 카드일 때 그 소품의 이름.</summary>
        public static string LootTitle(LootOption o, string itemName)
        {
            switch (o.kind)
            {
                case LootKind.Coins: return "덤 " + o.amount + "G";
                case LootKind.Item: return itemName;
                case LootKind.Ease: return "의심 −" + o.amount + "%";
                case LootKind.Mend: return "전부 손질 +" + o.amount;
                default: return "되감기 +" + o.amount;
            }
        }

        public static string LootNote(LootOption o)
        {
            switch (o.kind)
            {
                case LootKind.Coins: return "지금 받는 현금";
                case LootKind.Item: return o.contraband ? "공짜지만 밀수품이다" : "공짜로 가방에";
                case LootKind.Ease: return "보스가 눈감아 준다";
                case LootKind.Mend: return "닳은 소품의 내구도";
                default: return "다음 거래에서 한 번 더";
            }
        }

        /// <summary>실패한 거래에서 모자랐던 정도. 아깝지 않으면 빈 문자열.</summary>
        public static string NearMiss(DealResult r)
        {
            return r != null && r.nearMiss ? r.missDeg.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "° 차이" : "";
        }
    }
}
