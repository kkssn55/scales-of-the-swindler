namespace RiggedScale.Core
{
    public sealed partial class RunController
    {
        BossLimits bossLimits;
        BossTerms scheduledTerms;
        bool bossOfferConsumed, restoredBossTerms, endBossWatch;
        int activeTermsDeal;

        public BossTerms Terms { get; private set; }
        public int SuspicionPercent => Terms.SuspicionPercent(boss.suspicionMulPercent);
        public int TargetGold => Terms.Target(Round);
        public int PromisedGold => Terms.Reward(Round);
        public int NextPromisedGold => NextTerms.Reward(NextRound);

#if RIGGEDSCALE_COMON
        // Read from the same limits as TryOfferBossAction. Reading a prompt
        // must never spend a raise, a timer change or the one offer itself.
        internal BossTerms Forecast(BossState ledger, BossActionKind kind) =>
            bossLimits.Limit(new BossAction(kind,2), ledger, Job == JobKind.Watchmaker);

        // Remove the flat watch charge BEFORE the 100% clamp. It is wrong
        // to subtract ten from an already saturated suspicion meter.
        public int RiskWithoutWatch
        {
            get
            {
                var r = Result;
                if (r == null || !r.committed) return Suspicion;
                int before = r.suspicionReset ? 0 : replaySuspicionBefore;
                return System.Math.Min(100,before + r.suspicionAdded - Terms.SuspicionAdded(0,100,r.tags));
            }
        }
#endif

        // Read the next contract while shopping, including an existing watch
        // even when the next reply is missing. Activate only a copy of the caps.
        public BossTerms NextTerms
        {
            get
            {
                if (!HasNextDeal || activeTermsDeal != DealNumber) return default;
                var copy = bossLimits;
                if (endBossWatch) copy.ClearWatch();
                int act = ActIndex + (actAdvancePending || IsLastRoundOfAct ? 2 : 1);
                return copy.Activate(act, scheduledTerms);
            }
        }

        void ResetBossRules()
        {
            bossLimits = default;
            Terms = scheduledTerms = default;
            activeTermsDeal = 0;
            restoredBossTerms = endBossWatch = false;
        }

        // A response is scoped to one committed transaction and expires before the next intro.
        public bool TryOfferBossAction(int sourceDeal, BossAction proposal, out BossTerms next)
        {
            next = default;
            if (bossOfferConsumed || sourceDeal != DealNumber || !HasNextDeal ||
                !TryGetBossState(out var from) || Result.busted || FinalFate != Fate.None ||
                (State != DealState.CollapseJudge && State != DealState.Maintenance && State != DealState.ActSettlement))
                return false;
            bossOfferConsumed = true;
            next = scheduledTerms = bossLimits.Limit(proposal, from, Job == JobKind.Watchmaker);
            return true;
        }

        void BeginBossDeal()
        {
            bossOfferConsumed = false;
            int deal = DealNumber;
            if (restoredBossTerms)
            {
                restoredBossTerms = false;
                activeTermsDeal = deal;
                return; // The saved suspicion already includes any mercy.
            }
            if (deal == activeTermsDeal) return;
            bool sequential = deal == activeTermsDeal + 1;
            if (endBossWatch) bossLimits.ClearWatch();
            endBossWatch = false;
            Terms = bossLimits.Activate(ActIndex + 1, sequential ? scheduledTerms : default);
            activeTermsDeal = deal;
            scheduledTerms = default;
            if (Terms.Action.Kind == BossActionKind.Mercy) Suspicion = System.Math.Max(0, Suspicion - 10);
        }

        // Never mutate the physical deal after it has been announced, even on a settings change.
        public void CancelFutureBossOffers()
        {
            scheduledTerms = default;
            bossOfferConsumed = true;
            endBossWatch = true;
        }
    }
}
