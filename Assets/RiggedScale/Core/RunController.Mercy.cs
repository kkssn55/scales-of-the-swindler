using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 몰린 사람에게 틈을 주는 규칙 둘 (docs/03-balance.md). 누가 노는지는 모르고, 판에서 보이는 것만 본다.
    /// 얕보임: 저울에서 두 번째로 들킨 뒤부터 보스가 얕봐서, 들킬 때마다 다음 의심이 덜 오른다.
    /// 외상: 현금이 다 떨어지면 장물아비가 모자란 값을 달아 두고 물건을 준다. 다음에 받는 거래값에서 뗀다.
    /// </summary>
    public sealed partial class RunController
    {
        // ───────────── 얕보임 ─────────────

        int dealContempt;       // 이 거래가 시작될 때의 얕보임

        /// <summary>이 판에서 저울에 올렸다가 들킨 거래의 수. 처음 rules.slipFreeDeals거래는 세지 않는다. 포기한 거래와 금괴를 덜 올린 거래는 세지 않는다.</summary>
        public int Slips { get; private set; }

        /// <summary>외상을 빼고 가진 돈이 이자 붙은 빚의 rules.richPercent%를 넘는가.</summary>
        public bool LooksRich { get { return Rich(FundsG + StashG - TabG, DebtG, rules); } }

        public static bool Rich(int wealthG, int debtG, RunRules rules)
        {
            return wealthG * 100 >= (debtG + Money.CeilPercent(debtG, rules.compoundPercent)) * rules.richPercent;
        }

        /// <summary>
        /// 보스가 얕보는 정도: 들킨 횟수에서 처음 rules.slipsBefore번을 뺀 것. 돈이 많은 손님은 아무리 져도 얕보지 않는다.
        /// 돈이 넉넉한데 일부러 져서 얕보인 채 악마를 만나는 것이 이득이면 안 된다.
        /// 거래가 시작될 때 정해져 끝날 때까지 그대로다: 거래값을 받는 순간 부자가 되어 화면에 적힌 의심과 달라지지 않게.
        /// </summary>
        public int Contempt { get { return State == DealState.Maintenance || State == DealState.ActSettlement ? ContemptNow : dealContempt; } }

        int ContemptNow { get { return ContemptOf(Slips, LooksRich, rules); } }

        public static int ContemptOf(int slips, bool rich, RunRules rules) { return rich ? 0 : Math.Max(0, slips - rules.slipsBefore); }

        /// <summary>얕보임 level의 비율. 표의 끝을 넘으면 끝의 값이다.</summary>
        public static int At(int[] percents, int level) { return percents[Math.Min(level, percents.Length - 1)]; }

        /// <summary>지금 저울에서 들키면 오르는 의심. 보스가 곱하는 배수는 빼고.</summary>
        public int FailAddNow(bool collapsed) { return FailAddNow(boss, collapsed); }

        public int FailAddNow(BossDef b, bool collapsed)
        {
            return Money.CeilPercent(collapsed && b.collapseAdd > 0 ? b.collapseAdd : b.failAdd, At(rules.slipFailPercent, Contempt));
        }

        /// <summary>아는 수(같은 수를 이어 쓴 것, 흔적을 두드린 것)의 의심이 지금 오르는 비율(%).</summary>
        public int TrickPercentNow { get { return At(rules.slipTrickPercent, Contempt); } }

        /// <summary>보스 b 앞에서 같은 수를 이어 쓰면 지금 오르는 의심. 배수는 빼고.</summary>
        public int RepeatAddNow(BossDef b) { return Money.CeilPercent(b.lv1SuspicionAdd, TrickPercentNow); }

        /// <summary>흔적이 보여 두드리면 지금 오르는 의심. 배수는 빼고.</summary>
        public int KnockAddNow { get { return Money.CeilPercent(boss.traceKnockAdd, TrickPercentNow); } }

        void NoteSlip(DealResult r)
        {
            // 속이려 들지도 않은 거래는 세지 않는다: 빈 접시로 종만 쳐서 얕보일 수는 없다
            bool slip = r.outcome == DealOutcome.Unlevel || r.outcome == DealOutcome.Collapse || r.outcome == DealOutcome.Voided;
            if (slip && (ActIndex > 0 || RoundIndex >= rules.slipFreeDeals)) Slips++;
            r.slipped = slip && At(rules.slipFailPercent, ContemptNow) < At(rules.slipFailPercent, dealContempt);
        }

        // ───────────── 외상 ─────────────

        /// <summary>장물아비에게 달아 둔 외상. 다음에 받는 거래값에서 떼고, 남으면 정산에 얹힌다.</summary>
        public int TabG { get; private set; }

        /// <summary>외상으로 달아 둘 수 있는 한도: 다음 거래에서 받을 돈의 일부.</summary>
        public int TabLimitG
        {
            get
            {
                if (State != DealState.Maintenance || !HasNextDeal || rules.tabPercent <= 0) return 0;
                RoundDef next = NextRound;
                return next.requiredBars * next.payoutPerBarG * rules.tabPercent / 100;
            }
        }

        /// <summary>앞으로 더 달 수 있는 외상.</summary>
        public int TabLeftG { get { return Math.Max(0, TabLimitG - TabG); } }

        void ResetMercy()
        {
            Slips = dealContempt = 0;
            TabG = 0;
        }
    }
}
