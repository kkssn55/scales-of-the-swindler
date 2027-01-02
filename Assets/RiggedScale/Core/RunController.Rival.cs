using System;

namespace RiggedScale.Core
{
    public enum Raid { None, Lift, Listen, Heel, Ember, Claw, Tap }
    public enum Parry { Waiting, Safe, Counter, Beaten }
    public enum Fall { None, Muzzle, Abyss }

    // The hand, touch window and torque all use the solver's clock. No new random
    // draws: rewinding a layout does not give a different tell or change the shop.
    public sealed partial class RunController
    {
        public bool DuelsEnabled { get; set; }
        public Raid Threat { get; private set; }
        public Parry Guard { get; private set; }
        public int StrikeStep { get; private set; }
        public int GuardStep { get; private set; }
        public int RecallStep { get; private set; }
        public float DistractedAt { get; private set; }
        public int TargetUid { get; private set; }
        public bool ReadTrick { get; private set; }
        public bool SpottedHand { get; private set; }
        public int LiftStep { get { return Threat == Raid.Lift && ClothStripped && traceSumAtBell < boss.traceUncoverAt ? StrikeStep : 0; } }
        public bool Returning { get; private set; }
        // The bosses heard a coin. Only a hurried, early diversion can be
        // read, and only once per bell. A clean counter buys the full window.
        public bool WillLookBack
        {
            get
            {
                return Guard == Parry.Safe && !Returning && Hand == Sleight.Waiting &&
                    (ReadTrick || (Rush != null && Rush.Multiplier >= 2));
            }
        }
        public bool HasRaid { get { return Threat != Raid.None; } }
        public bool Defended { get { return Guard == Parry.Safe || Guard == Parry.Counter; } }
        public int CounterStart { get { return Math.Max(8, StrikeStep - (Rush == null ? 45 : 58)); } }
        public bool CanDistract
        {
            get
            {
                return HasRaid && State == DealState.Countdown && !rewindRequested && Guard == Parry.Waiting &&
                    (Phase == CountdownPhase.Inspection || (Phase == CountdownPhase.Running && StepIndex <= StrikeStep));
            }
        }
        public bool CounterNow { get { return CanDistract && StepIndex >= CounterStart; } }
        public int RaidPenalty { get { return Guard != Parry.Beaten ? 0 : (ReadTrick ? 10 : 5); } }

        void ClearRaid()
        {
            Threat = Raid.None;
            activeInspection = default;
            Guard = Parry.Waiting;
            Returning = ReadTrick = SpottedHand = false;
            StrikeStep = GuardStep = RecallStep = TargetUid = 0;
            DistractedAt = 0;
        }

        // Preview the same physical target the boss will reach for. No strike
        // time, random draw or memory write until the player rings the bell.
        public readonly struct Inspection
        {
            public readonly int Trace;
            public readonly bool Voids, ForcedLift, ReadTrick;
            public readonly Raid Threat;
            internal readonly int Target, Depth;
            internal readonly bool Cloth;

            internal Inspection(RunController run, int trace)
            {
                this = default;
                Trace = trace;
                var boss = run.boss;
                Voids = run.Table == null && trace >= boss.traceVoidAt;
                if (Voids) return;

                var layout = run.layout;
                Depth = -2;
                for (int i = 0; i < layout.placed.Count; i++)
                {
                    PlacedItem p = layout.placed[i];
                    if (p.onBossPan) continue;
                    ItemDef def = layout.DefOf(p.uid);
                    if (def != null && def.IsCover)
                    {
                        Cloth = true;
                        Target = p.uid;
                        break;
                    }
                    if (p.cell.z > Depth) { Depth = p.cell.z; Target = p.uid; }
                }

                // The trace check happens before the timed reaction. A
                // successful diversion cannot undo an automatic uncover.
                ForcedLift = Cloth && trace >= boss.traceUncoverAt;
                if (!run.DuelsEnabled || run.rules.demo) return;
                Threat = boss.noExposure ? Raid.Listen : Cloth && !ForcedLift ? Raid.Lift :
                    boss.id == Stage2Content.CaptainId ? Raid.Heel :
                    boss.id == Stage2Content.ZealotId ? Raid.Ember :
                    boss.id == Stage2Content.DevilId ? Raid.Claw : Raid.Tap;
                ItemTag tags = Cloth ? ItemTag.Conceal : layout.TagsOnScale();
                var memory = run.memory;
                ReadTrick = (tags & (memory.lastRoundTags | memory.inspectTags)) != 0 ||
                    (Cloth && memory.dealsInRun[4] >= 2);
            }
        }

        Inspection activeInspection;
        public Inspection InspectionAtBell => State == DealState.Placement
            ? new Inspection(this, TraceSumNow)
            : State == DealState.Countdown && Phase == CountdownPhase.Inspection ? activeInspection : default;

        void PrepareRaid()
        {
            ClearRaid();
            // Keep the exact decision for the inspection HUD. The trace stored
            // at the bell already includes single-use inspector modifiers.
            activeInspection = new Inspection(this, traceSumAtBell);
            var plan = activeInspection;
            if (plan.Threat == Raid.None) return;
            TargetUid = plan.Target;
            Threat = plan.Threat;
            ReadTrick = plan.ReadTrick;
            int haste = (ReadTrick ? 25 : 0) + Math.Min(18, Suspicion / 4) + Math.Min(10, traceSumAtBell * 3);
            if (!plan.Cloth && plan.Depth > 0) haste += 6;
            // A repeat customer remembers both covered goods and conspicuous stacks.
            uint tell = unchecked((runSeed ^ (uint)DealNumber * 0x9E3779B9u) * 2654435761u);
            int reach = (DealNumber == 1 ? 153 : 128 - ActIndex * 5 + (Table == null ? (int)((tell >> 16) % 25) : 12)) - haste;
            // A sightless inspector listens in the gap before the tram, or
            // waits for its tail. The captain hits with the strongest tilt.
            if (Threat == Raid.Listen && Mods.env == EnvKind.Basement)
            {
                int start = (int)(Mods.envT0 / ScaleGeometry.Dt + .5f);
                if (reach >= start && reach < start + 100)
                    reach = start < 90 ? start + 104 - haste / 3 : start - 9;
            }
            int full = ScaleGeometry.Steps;
            StrikeStep = Math.Max(68, reach) * CountdownSteps / full;
            if (Threat == Raid.Heel && Mods.env == EnvKind.Ship)
            {
                float best = -1f;
                int first = Math.Max(65 * CountdownSteps / full, StrikeStep - 21 * CountdownSteps / full);
                int last = StrikeStep + 21 * CountdownSteps / full;
                for (int step = first; step <= last; step++)
                {
                    float tilt = Math.Abs(ScaleModel.FloorTiltRad(step * ScaleGeometry.Dt, Mods.envPhase));
                    if (tilt <= best) continue;
                    best = tilt;
                    StrikeStep = step;
                }
            }
            model.TouchPan = true;
        }

        public bool TryDistract()
        {
            if (!CanDistract) return false;
            Guard = CounterNow ? Parry.Counter : Parry.Safe;
            GuardStep = StepIndex;
            DistractedAt = StateTime;
            return true;
        }

        void NoticeSleight()
        {
            if (WillLookBack && StepIndex <= CountdownSteps - 70)
            {
                Returning = SpottedHand = true;
                RecallStep = StepIndex;
                Guard = Parry.Waiting;
                StrikeStep = Math.Min(CountdownSteps - 10, StepIndex + (ReadTrick ? 79 : 93));
                return;
            }
            if (!CanDistract || SpottedHand) return;
            SpottedHand = true;
            // The first reach for the money draws their eye. Never steal the
            // player's last 0.35 s of reaction time or move a hit into the past.
            StrikeStep = Math.Min(StrikeStep, Math.Max(StepIndex + 35, StrikeStep - 18));
        }

        void ResolveRaid()
        {
            if (!HasRaid || Guard != Parry.Waiting || StepIndex != StrikeStep) return;
            Guard = Parry.Beaten;
            GuardStep = StepIndex;
            if (Threat == Raid.Lift && !CoverGone) ClothStripped = true;
            QuietHand = false;
            model.StrikeStep = StepIndex;
            float speed = Threat == Raid.Listen ? .24f : Threat == Raid.Lift ? .38f :
                Threat == Raid.Ember ? .29f : Threat == Raid.Claw ? .44f : .36f;
            if (Threat == Raid.Heel && ScaleModel.FloorTiltRad(StepIndex * ScaleGeometry.Dt, Mods.envPhase) > 0f)
                speed = -speed;
            model.StrikeSpeed = speed * (ReadTrick ? 1.25f : 1f);
        }

        public const float FallDuration = 3.6f;
        bool skippedFall;
        public Fall LossKind
        {
            get
            {
                if (!DuelsEnabled) return Fall.None;
                if (Rush != null ? !Rush.Lost : (FinalFate != Fate.Caught && FinalFate != Fate.Defaulted))
                    return Fall.None;
                return FinalFate == Fate.Defaulted || boss.id == Stage2Content.DevilId ? Fall.Abyss : Fall.Muzzle;
            }
        }
        public bool InFall { get { return !skippedFall && LossKind != Fall.None && StateTime < FallDuration; } }
        public bool SkipFall()
        {
            if (!InFall || StateTime < .3f) return false;
            skippedFall = true;
            return true;
        }
    }
}
