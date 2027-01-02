using System;

namespace RiggedScale.Core
{
    public enum InspectionStamp { Pass, Watch, Expose }
    public enum StopReason { None, Player, Timeout, Tilt, Found, Pass, Rejected }

    /// <summary>One open ledger for the campaign. Action previews, the live
    /// counter and the final receipt all use the same prices and inspection.</summary>
    public sealed partial class CounterTable
    {
        public const int UsualLine = 90, WarnWithin = 30, MissedGuard = 10;
        // The introductory offer is deliberately short by one swap. The pan
        // rests on a visible brass stop for at most 0.75 s of the same 3 s.
        // No extra mass, reward, extra time or input is granted.
        public const int SupportSteps = 75;
        public const int OpeningSuspicion = 30, HandGold = 10, Repayment = 30;
        readonly RunController run;
        internal CounterTable(RunController owner) { run = owner; }

        // The inspection line never moves. A yellow receipt raises the visible cost of missing the next hand.
        public bool Tight { get; internal set; }
        public Provenance Earlier { get; internal set; }
        public int Line => UsualLine;
        public int WarningAt => Line - WarnWithin;
        public int HandCost => Tight ? 2 * MissedGuard : MissedGuard;

        public readonly MaterialCheck Checkup = new MaterialCheck();
        public Trick Card => Checkup.Card;
        public int CardStep { get; private set; }
        public ClaimScore Claim { get; private set; }
        public int Choice { get; private set; }
        public int StatedBars { get; private set; }
        public int Bars { get; private set; }
        public int DebtBefore { get; private set; }
        public int Repaid { get; internal set; }
        public int Opening { get; private set; }
        public int Stopped { get; private set; }
        public StopReason Reason { get; private set; }
        public bool Final => Reason != StopReason.None;
        public bool Running => run.State == DealState.Countdown && run.Phase == CountdownPhase.Running && !Final;
        public int StopFrom => run.CountdownSteps / 2;
        public bool CanStop => Running && !Held && run.StepIndex >= StopFrom && run.StepIndex > CardStep;
        public bool CanPlay => Choice >= 0 && !Held && !Final && Card.Kind == TrickKind.None &&
            (run.State == DealState.Placement || Running && run.StepIndex < run.CountdownSteps-1 ||
             run.State == DealState.Countdown && run.Phase == CountdownPhase.Inspection);
        internal bool SupportedAtBell { get; private set; }
        public bool OpeningSupport
        {
            get
            {
                if (Checkup.Active || Final) return false;
                if (bell) return SupportedAtBell && run.StepIndex < SupportSteps;
                if (run.DealNumber!=1 || run.layout.placed.Count!=3 || run.bag.items.Count<3) return false;
                int match=0;
                foreach (var p in run.layout.placed)
                {
                    // A rearrangement, a filled shell or any other load uses
                    // the ordinary unassisted solver from sample zero.
                    if (p.cell.z!=0 || p.onBossPan) return false;
                    if (p.uid==run.bag.items[0].uid && p.cell.x==2 && p.cell.y==0 && !p.rotated) match|=1;
                    if (p.uid==run.bag.items[1].uid && p.cell.x==1 && p.cell.y==2 && p.rotated) match|=2;
                    if (p.uid==run.bag.items[2].uid && p.cell.x==0 && p.cell.y==0) match|=4;
                }
                return match==7 && run.bag.items[0].data.id==PrototypeContent.FakeGold &&
                    run.bag.items[1].data.id==PrototypeContent.FakeGold && run.bag.items[2].data.id==PrototypeContent.Lead &&
                    Math.Abs(run.PreviewNow.startKg-1.4f)<.001f;
            }
        }
        public int Goal => run.PromisedGold;
        public int Peak => Goal + HandGold + Card.Gold - Checkup.Fee;
        public int Value => Final ? resultGold : CurrentValue();
        public int CardCost => Final ? resultCard : Card.Kind == TrickKind.None ? 0 : Price(Card.Kind);
        public int GuardCost => run.Guard == Parry.Beaten ? HandCost : 0;
        public int StockCost => Final ? resultStock : StockPrice();
        public int Now => Final ? resultSuspicion : Project(Claim);
        public InspectionStamp Stamp => Rate(Now, Line);
        public bool ForSale(TrickKind kind)
        {
            var card = Trick.Of(kind);
            return card.Kind != TrickKind.None && (run.Mods.sealedTags & card.Tag) == 0;
        }

        public static InspectionStamp Rate(int risk, int line) => risk >= line ? InspectionStamp.Expose :
            risk >= line - WarnWithin ? InspectionStamp.Watch : InspectionStamp.Pass;
        static int Clamp(int risk) => Math.Max(0, Math.Min(UsualLine, risk));
        int resultGold, resultSuspicion, resultStock, resultCard;
        bool bell;
        int fixedStock;
        Provenance pledged;

        internal int NewDeal(int opening, bool restored)
        {
            if (!restored && Final)
            {
                Tight = Stamp == InspectionStamp.Watch;
                Earlier = pledged;
            }
            if (!restored) Switched = false;
            Opening = opening = Clamp(opening);
            DebtBefore = run.DebtG;
            Repaid = 0;
            Attempt();
            return opening;
        }

        internal void Attempt()
        {
            ResetStatement();
            Choice = -1;
            StatedBars = Bars = Stopped = fixedStock = 0;
            CardStep = -1;
            Claim = default;
            Reason = StopReason.None;
            SupportedAtBell = bell = false;
            pledged = Earlier;
            Checkup.Begin(TrickKind.None,0);
        }

        public int Price(TrickKind kind)
        {
            var card = Trick.Of(kind);
            var placed = run.layout.TagsOnScale();
            int baseCost = run.Terms.SuspicionAdded(card.Cost, run.boss.suspicionMulPercent, ItemTag.None);
            return baseCost + (((placed & card.Tag) == 0 && (run.Terms.WatchedTag & card.Tag) != 0)
                ? BossTerms.WatchCost : 0);
        }

        int StockPrice()
        {
            if (bell) return fixedStock;
            int raw = 5 * run.TraceSumNow + run.PendingRewindAdd + (run.ThrowUid == 0 ? 0 : run.ThrowSuspicionAdd);
            return run.Terms.SuspicionAdded(raw, run.boss.suspicionMulPercent, run.layout.TagsOnScale());
        }

        // Persuasion may erase the risk already on the table. It cannot
        // leave a negative balance to spend on a swap, a missed hand or a tell.
        static int AfterClaim(int before, ClaimScore score) => Math.Max(0,before+score.Delta);
        public int ClaimChange(ClaimScore score)
        {
            int before=Opening+StockCost;
            return AfterClaim(before,score)-before;
        }

        int Raw(ClaimScore score,int card)
        {
            int risk=AfterClaim(Opening+StockCost,score);
            // If the pan is rearranged after a successful plea, floor the
            // revised amount at the same point, before any later charges.
            risk=Math.Max(0,risk-claimRelief);
            risk=Math.Max(0,risk+card-cardRelief);
            return risk+GuardCost+Checkup.Added-checkRelief;
        }
        int Raw(ClaimScore score) => Raw(score,CardCost);
        public int Project(ClaimScore score) => Clamp(Raw(score));
        public int WithCard(TrickKind kind) => Clamp(Raw(Claim,Price(kind)));

        public bool Play(TrickKind kind)
        {
            if (!CanPlay || !ForSale(kind)) return false;
            CardStep = bell ? run.StepIndex : -1;
            Checkup.Begin(kind,CardStep);
            if (bell) run.CountdownModel.Hook(Checkup.Plan);
            else run.RecomputePreview();
            CheckLine();
            return true;
        }

        internal void AtBell()
        {
            RecheckGoods();
            fixedStock = StockPrice();
            SupportedAtBell=OpeningSupport;
            bell = true;
        }

        internal void SampleCheck(float angle)
        {
            if (Checkup.Active)
                Checkup.Step(run.StepIndex-1,angle,Now,Line);
        }

        public int WeightG => Checkup.Plan.Grams(Checkup.Sample,run.Mods.meltRateMul);
        public int PullG => Checkup.Plan.PullGrams(Checkup.Sample,run.Mods.magnetForceMul);
        public bool CanProtect => Running && !Held && Checkup.Warning;
        public bool Protect()
        {
            if (!CanProtect || !Checkup.Protect(run.StepIndex)) return false;
            run.CountdownModel.Hook(Checkup.Plan);
            return true;
        }

        public bool Stop()
        {
            if (!CanStop) return false;
            run.StopCounter();
            return true;
        }

        int CurrentValue()
        {
            int shown = Running ? run.CountdownModel.VisibleBarCount(run.ClothStripped) : run.layout.VisibleBarCount(false);
            if (shown < run.Round.requiredBars) return 0;
            // Never quote the momentary rest on the stop as a winning price.
            float angle = Running && !OpeningSupport ? run.CurrentThetaDeg : run.PreviewNow.theta30;
            if (float.IsNaN(angle) || float.IsInfinity(angle)) return 0;
            // Inside tolerance the hand earns up to 10G plus its card. At
            // the edge the quote equals the goal. Equality does not win.
            int margin = Peak - Goal;
            int lost = (int)Math.Floor(margin * Math.Abs(angle) / Math.Max(.01f,run.ToleranceDeg));
            return Math.Max(0, Peak - lost);
        }

        internal DealOutcome Seal(DealOutcome proposed)
        {
            Stopped = run.StepIndex;
            Bars = Running ? run.CountdownModel.VisibleBarCount(run.ClothStripped) : run.layout.VisibleBarCount(false);
            resultStock = StockPrice();
            resultCard = CardCost;
            resultSuspicion = Project(Claim);
            resultGold = CurrentValue();
            Reason = Checkup.Strikes > 0 && Card.Kind == TrickKind.Gem && !Plea.LastChance ? StopReason.Found :
                Rejected || Stamp == InspectionStamp.Expose && proposed == DealOutcome.Voided ? StopReason.Rejected :
                proposed == DealOutcome.Forfeit ? StopReason.Pass :
                proposed == DealOutcome.Collapse ? StopReason.Tilt :
                proposed == DealOutcome.Success ? StopReason.Player : StopReason.Timeout;
            if (Stamp == InspectionStamp.Expose) return DealOutcome.Voided;
            if (Reason != StopReason.Player) return proposed;
            if (Bars < run.Round.requiredBars) return DealOutcome.BarShortage;
            return Value > Goal ? DealOutcome.Success : DealOutcome.Unlevel;
        }
    }
}
