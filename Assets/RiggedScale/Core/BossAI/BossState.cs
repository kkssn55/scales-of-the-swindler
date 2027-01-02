using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace RiggedScale.Core
{
    /// <summary>Closed wire vocabulary. Never serialize item names, a run seed, IDs or user text.</summary>
    public static class BossVocabulary
    {
        public static string Boss(string id)
        {
            switch (id)
            {
                case PrototypeContent.MoneylenderId: return "loan_shark";
                case Stage2Content.AppraiserId: return "blind_appraiser";
                case Stage2Content.CaptainId: return "smuggler_captain";
                case Stage2Content.ZealotId: return "cultist";
                case Stage2Content.DevilId: return "demon";
                default: return null;
            }
        }

        public static string Tag(ItemTag tag)
        {
            switch (tag)
            {
                case ItemTag.IceHeat: return "ice";
                case ItemTag.Magnetic: return "magnet";
                case ItemTag.Forgery: return "forgery";
                case ItemTag.Hollow: return "hollow";
                case ItemTag.Conceal: return "conceal";
                case ItemTag.None: return "none";
                default: return null;
            }
        }
    }

    /// <summary>A scalar copy taken after Commit. No retained references to mutable game objects.</summary>
    public readonly struct BossState
    {
        public readonly string BossId, LastOutcome;
        public readonly int Act, DealIndex, DebtG, DebtDeltaLast, Suspicion, SuspicionDeltaLast;
        public readonly int StreakSuccess, StreakCollapse, RewindUsesRun, DealsLeftAct, RunSeedBucket;
        public readonly bool CounterActive;
        public readonly ItemTag DominantTag;
        public readonly double Greed, Caution, Variety;
        readonly int ice, magnet, forgery, hollow, conceal;

        public int Uses(ItemTag tag)
        {
            switch (tag)
            {
                case ItemTag.IceHeat: return ice;
                case ItemTag.Magnetic: return magnet;
                case ItemTag.Forgery: return forgery;
                case ItemTag.Hollow: return hollow;
                case ItemTag.Conceal: return conceal;
                default: return 0;
            }
        }

        internal BossState(RunController rc, BossHistory history, int before, int debtDelta)
        {
            BossId = BossVocabulary.Boss(rc.boss.id);
            Act = rc.ActIndex + 1;
            DealIndex = rc.DealNumber;
            DebtG = rc.DebtG;
            DebtDeltaLast = debtDelta;
            var r = rc.Result;
            Suspicion = r.suspicionAfter;
            SuspicionDeltaLast = Suspicion - before;
            LastOutcome = r.busted || r.outcome == DealOutcome.Voided ? "caught"
                : r.outcome != DealOutcome.Success ? "collapse"
                : (r.feats & (DealFeat.Hairline | DealFeat.NearCollapse)) != 0 ? "narrow_success" : "success";
            StreakSuccess = history.Success;
            StreakCollapse = history.Collapse;
            RewindUsesRun = history.Rewinds;
            CounterActive = rc.memory.counterActive;
            DealsLeftAct = rc.boss.rounds.Length - rc.RoundIndex - 1;
            RunSeedBucket = (int)(rc.Seed % 64u);
            var a = rc.memory.usesInAct;
            ice = a[0]; magnet = a[1]; forgery = a[2]; hollow = a[3]; conceal = a[4];
            int varieties = 0;
            var runUses = rc.memory.dealsInRun;
            for (int i = 0; i < a.Length; i++)
                if (runUses[i] > 0) varieties++;
            DominantTag = Dominant(rc.memory);
            Greed = Math.Min(1.0, history.Excess / history.Observed);
            Caution = (double)history.Cautious / history.Observed;
            Variety = (double)varieties / runUses.Length;
        }

        internal static ItemTag Dominant(BossMemory memory)
        {
            int best = -1;
            var a = memory.usesInAct;
            var recent = memory.lastDealInRun;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] == 0) continue;
                if (best == -1 || a[i] > a[best] || (a[i] == a[best] && recent[i] > recent[best])) best = i;
            }
            return best < 0 ? ItemTag.None : (ItemTag)(1 << best);
        }

        // The core also runs in Unity without System.Text.Json. Every string above is a constant.
        public string ToJson()
        {
            if (BossId == null) throw new InvalidOperationException("No committed campaign result.");
            var inv = CultureInfo.InvariantCulture;
            var b = new StringBuilder(480);
            b.AppendFormat(inv, "{{\"boss_id\":\"{0}\",\"act\":{1},\"deal_index\":{2}", BossId, Act, DealIndex);
            b.AppendFormat(inv, ",\"debt_g\":{0},\"debt_delta_last\":{1},\"suspicion\":{2},\"suspicion_delta_last\":{3}",
                DebtG, DebtDeltaLast, Suspicion, SuspicionDeltaLast);
            b.AppendFormat(inv, ",\"last_outcome\":\"{0}\",\"streak_success\":{1},\"streak_collapse\":{2},\"tag_uses_act\":{{",
                LastOutcome, StreakSuccess, StreakCollapse);
            bool comma = false;
            for (int i = 0; i < 5; i++)
            {
                var tag = (ItemTag)(1 << i);
                int count = Uses(tag);
                if (count == 0) continue;
                if (comma) b.Append(',');
                b.AppendFormat(inv, "\"{0}\":{1}", BossVocabulary.Tag(tag), count);
                comma = true;
            }
            b.AppendFormat(inv, "}},\"dominant_tag\":\"{0}\",\"rewind_uses_run\":{1},\"counter_active\":{2}",
                BossVocabulary.Tag(DominantTag), RewindUsesRun, CounterActive ? "true" : "false");
            b.AppendFormat(inv, ",\"player_style\":{{\"greed\":{0:0.####},\"caution\":{1:0.####},\"variety\":{2:0.####}}}", Greed, Caution, Variety);
            b.AppendFormat(inv, ",\"deals_left_act\":{0},\"run_seed_bucket\":{1}}}", DealsLeftAct, RunSeedBucket);
            return b.ToString();
        }
    }

    internal struct BossHistory
    {
        internal int Observed, Cautious, Rewinds, Success, Collapse, PreviousDebt;
        internal double Excess;

        internal void Record(RunController rc, int target)
        {
            var r = rc.Result;
            bool success = r.outcome == DealOutcome.Success && !r.busted;
            Observed++;
            if (r.suspicionAfter < 40) Cautious++;
            if (target > 0 && success) Excess += Math.Max(0.0, (double)(r.payoutG - target) / target);
            Rewinds += Math.Max(0, rc.RewindsThisDeal - rc.RewindLeft);
            Success = success ? Success + 1 : 0;
            // Physical collapses only. Walking away or missing the band is not a collapse streak.
            Collapse = !r.busted && r.outcome == DealOutcome.Collapse ? Collapse + 1 : 0;
            PreviousDebt = rc.DebtG;
        }

        internal void Write(BinaryWriter writer)
        {
            writer.Write(Observed); writer.Write(Cautious); writer.Write(Rewinds); writer.Write(Success);
            writer.Write(Collapse); writer.Write(PreviousDebt); writer.Write(Excess);
        }

        internal void Read(BinaryReader reader, int played)
        {
            Observed = reader.ReadInt32(); Cautious = reader.ReadInt32(); Rewinds = reader.ReadInt32();
            Success = reader.ReadInt32(); Collapse = reader.ReadInt32(); PreviousDebt = reader.ReadInt32();
            Excess = reader.ReadDouble();
            if (Observed < 0 || Observed > played || Cautious < 0 || Cautious > Observed ||
                Rewinds < 0 || Rewinds > 10 * Observed || Success < 0 || Success > Observed ||
                Collapse < 0 || Collapse > Observed || (Success > 0 && Collapse > 0) ||
                PreviousDebt < 0 || PreviousDebt > 99999 || !(Excess >= 0 && Excess <= Observed * 100.0))
                throw new InvalidDataException();
        }
    }

    public sealed partial class RunController
    {
        BossHistory bossHistory;
        BossState bossObservation;
        void RecordBossState()
        {
            if (Rush != null || DealNumber > 20 || BossVocabulary.Boss(boss.id) == null) return;
            int delta = DebtG - (bossHistory.Observed == 0 ? rules.startDebtG : bossHistory.PreviousDebt);
            bossHistory.Record(this, TargetGold);
            bossObservation = new BossState(this, bossHistory, replaySuspicionBefore, delta);
        }

        public bool TryGetBossState(out BossState snapshot)
        {
            snapshot = default;
            if (Result == null || !Result.committed || bossObservation.BossId == null ||
                bossObservation.DealIndex != DealNumber || State == DealState.Countdown || Rush != null) return false;
            snapshot = bossObservation;
            return true;
        }
    }
}
