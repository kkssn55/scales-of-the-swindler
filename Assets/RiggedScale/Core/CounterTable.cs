using System;

namespace RiggedScale.Core
{
    public enum InspectionStamp { Pass, Watch, Expose }
    public enum StopReason { None, Player, Timeout, Tilt, Escape, Pass, Rejected }

    /// <summary>One open ledger for the campaign. Action previews, the live
    /// counter and the final receipt all use the same prices and inspection.</summary>
    public sealed partial class CounterTable
    {
        public const int UsualLine = 90, WarnWithin = 30, MissedGuard = 10;
        public const int OpeningSuspicion = 30, HandGold = 10, Repayment = 30;
        readonly RunController run;
        internal CounterTable(RunController owner) { run = owner; }

        // The inspection line never moves. A yellow receipt raises the visible cost of missing the next hand.
        public bool Tight { get; internal set; }
        public Provenance Earlier { get; internal set; }
        public int Line => UsualLine;
        public int WarningAt => Line - WarnWithin;
        public int HandCost => Tight ? 2 * MissedGuard : MissedGuard;

        public readonly NoiseMeter Noise = new NoiseMeter();
        public Trick Card { get; private set; }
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
        public bool CanPlay => Choice >= 0 && !Held && !Final && !Noise.Escaped && Card.Kind == Animal.None &&
            (run.State == DealState.Placement || Running ||
             run.State == DealState.Countdown && run.Phase == CountdownPhase.Inspection);
        public int Goal => run.PromisedGold;
        public int Peak => Goal + HandGold + Card.Gold;
        public int Value => Final ? resultGold : CurrentValue();
        public int CardCost => Final ? resultCard : Card.Kind == Animal.None ? 0 : Price(Card.Kind);
        public int GuardCost => run.Guard == Parry.Beaten ? HandCost : 0;
        public int StockCost => Final ? resultStock : StockPrice();
        public int EscapeCost { get; private set; }
        public int EscapedGrams { get; private set; }
        public int Now => Final ? resultSuspicion : Project(Claim);
        public InspectionStamp Stamp => Rate(Now, Line);
        public bool ForSale(Animal species) => species >= Animal.Frog && species <= Animal.Bird &&
            (run.Mods.sealedTags & ItemTag.Living) == 0;
        public static InspectionStamp Rate(int risk, int line) => risk >= line ? InspectionStamp.Expose :
            risk >= line - WarnWithin ? InspectionStamp.Watch : InspectionStamp.Pass;
        static int Clamp(int risk) => Math.Max(0, Math.Min(UsualLine, risk));
        int resultGold, resultSuspicion, resultStock, resultCard;
        bool bell, escapeCharged;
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
            escapeCharged = false;
            Choice = -1;
            StatedBars = Bars = EscapeCost = EscapedGrams = Stopped = fixedStock = 0;
            CardStep = -1;
            Card = default;
            Claim = default;
            Reason = StopReason.None;
            bell = false;
            pledged = Earlier;
            Noise.Reset();
        }

        public int Price(Animal kind)
        {
            var placed = run.layout.TagsOnScale();
            int baseCost = run.Terms.SuspicionAdded(Trick.Of(kind).Cost, run.boss.suspicionMulPercent, ItemTag.None);
            return baseCost + (((placed & ItemTag.Living) == 0 && (run.Terms.WatchedTag & ItemTag.Living) != 0)
                ? BossTerms.WatchCost : 0);
        }

        int StockPrice()
        {
            if (bell) return fixedStock;
            int raw = 5 * run.TraceSumNow + run.PendingRewindAdd + (run.ThrowUid == 0 ? 0 : run.ThrowSuspicionAdd);
            return run.Terms.SuspicionAdded(raw, run.boss.suspicionMulPercent, run.layout.TagsOnScale());
        }

        int Raw(ClaimScore score) =>
            Opening + score.Delta + StockCost + CardCost + GuardCost + Noise.Added + EscapeCost - relief;
        public int Project(ClaimScore score) => Clamp(Raw(score));
        public int WithCard(Animal species) => Clamp(Raw(Claim) - CardCost + Price(species));

        public bool Play(Animal species)
        {
            if (!CanPlay || !ForSale(species)) return false;
            Card = Trick.Of(species);
            CardStep = bell ? run.StepIndex : -1;
            if (bell)
            {
                run.CountdownModel.Hook(species, CardStep);
                Noise.Add(species);
            }
            else run.RecomputePreview();
            CheckLine();
            return true;
        }

        internal void AtBell()
        {
            RecheckGoods();
            fixedStock = StockPrice();
            bell = true;
            if (Card.Kind != Animal.None) Noise.Add(Card.Kind);
            foreach (var p in run.layout.placed) Noise.Add(Trick.Species(run.layout.DefOf(p.uid)));
        }

        public bool Respond(Mask m)
        {
            if (!Running || Held || !Noise.Quiet(m, run.StepIndex)) return false;
            if (m == Mask.Lid) run.CountdownModel.CloseLid(run.StepIndex);
            if (m == Mask.Cough || m == Mask.Chime) run.TryDistract();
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
            float angle = Running ? run.CurrentThetaDeg : run.PreviewNow.theta30;
            if (float.IsNaN(angle) || float.IsInfinity(angle)) return 0;
            // Inside tolerance the hand earns up to 10G plus its card. At
            // the edge the quote equals the goal. Equality does not win.
            int margin = HandGold + Card.Gold;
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
            Reason = Noise.Escaped && !Plea.LastChance ? StopReason.Escape :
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
