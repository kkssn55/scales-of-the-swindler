using System;
using System.IO;

namespace RiggedScale.Core
{
    public enum BossActionKind : byte
    {
        None, RaiseStake, LowerStake, ShortenCountdown, ExtendCountdown, SuspicionPressure, WatchTag, Mercy
    }

    /// <summary>Untrusted proposal. Neither a gold amount nor a tag can be supplied by the transport.</summary>
    public readonly struct BossAction
    {
        public readonly BossActionKind Kind;
        public readonly int Magnitude;
        public BossAction(BossActionKind kind, int magnitude = 1)
        {
            Kind = kind;
            Magnitude = magnitude;
        }
        public string Type => Wire(Kind);
        public static string Wire(BossActionKind kind)
        {
            switch (kind)
            {
                case BossActionKind.None: return "none";
                case BossActionKind.RaiseStake: return "raise_stake";
                case BossActionKind.LowerStake: return "lower_stake";
                case BossActionKind.ShortenCountdown: return "shorten_countdown";
                case BossActionKind.ExtendCountdown: return "extend_countdown";
                case BossActionKind.SuspicionPressure: return "suspicion_pressure";
                case BossActionKind.WatchTag: return "watch_tag";
                case BossActionKind.Mercy: return "mercy";
                default: return null;
            }
        }

        public static bool TryParse(string type, int magnitude, out BossAction value)
        {
            value = default;
            if (type == null) return false;
            for (int k = 0; k <= (int)BossActionKind.Mercy; k++)
            {
                if (type != Wire((BossActionKind)k)) continue;
                if (k == 0) return magnitude == 0;
                if (magnitude <= 0) return false;
                value = new BossAction((BossActionKind)k, magnitude);
                return true;
            }
            return false;
        }
    }

    /// <summary>The only terms read by the real judge, preview and HUD. Amounts use whole gold.</summary>
    public readonly struct BossTerms
    {
        public readonly BossAction Action;
        public readonly ItemTag WatchedTag;
        public bool Changed => Action.Kind != BossActionKind.None || WatchedTag != ItemTag.None;
        internal BossTerms(BossAction action, ItemTag tag) { Action = action; WatchedTag = tag; }

        public int StakePercent => Action.Kind == BossActionKind.RaiseStake ? 100 + Action.Magnitude * 10 :
            Action.Kind == BossActionKind.LowerStake ? 100 - Action.Magnitude * 10 : 100;
        public int RewardPercent => Action.Kind == BossActionKind.ExtendCountdown ? 95 : StakePercent;
        public int Target(RoundDef round) => Money.CeilPercent(round.requiredBars * round.payoutPerBarG, StakePercent);
        public int Reward(RoundDef round) => Money.CeilPercent(round.requiredBars * round.payoutPerBarG, RewardPercent);
        public int Steps => Action.Kind == BossActionKind.ShortenCountdown ? 270 :
            Action.Kind == BossActionKind.ExtendCountdown ? 330 : ScaleGeometry.Steps;
        public int SuspicionPercent(int original) => Action.Kind == BossActionKind.SuspicionPressure
            ? Math.Min(180, original * 130 / 100) : original;

        public const int WatchCost = 10;

        public int SuspicionAdded(int raw, int original, ItemTag used)
        {
            int percent = SuspicionPercent(original);
            int modified = raw > 0 && percent != 100 ? Money.CeilPercent(raw, percent) : raw;
            // Watching a tag is a flat +10 exactly once, after the multiplier.
            return modified + ((used & WatchedTag) != 0 ? WatchCost : 0);
        }
    }

    /// <summary>Campaign-scoped limits. Preview is pure. Spend a cap only at the next DealIntro.</summary>
    internal struct BossLimits
    {
        int act, raises;
        bool shortened, extended, forgiven;
        ItemTag watched;

        internal BossTerms Limit(BossAction proposal, BossState from, bool watchmaker)
        {
            int targetAct = from.Act + (from.DealsLeftAct == 0 ? 1 : 0);
            bool same = targetAct == act;
            ItemTag watch = same ? watched : ItemTag.None;
            var unchanged = new BossTerms(default, watch);
            if (from.DealIndex < 1 || from.DealIndex >= 20 || targetAct > 5 ||
                (from.Act == 1 && from.DealIndex <= 2) || proposal.Magnitude <= 0) return unchanged;

            int n = 1;
            switch (proposal.Kind)
            {
                case BossActionKind.RaiseStake:
                    n = Math.Min(Math.Min(2, proposal.Magnitude), same ? 3 - raises : 3);
                    if (n < 1) return unchanged;
                    break;
                case BossActionKind.LowerStake:
                    n = Math.Min(2, proposal.Magnitude);
                    break;
                case BossActionKind.ShortenCountdown:
                    if (shortened || watchmaker) return unchanged;
                    break;
                case BossActionKind.ExtendCountdown:
                    if (extended || watchmaker) return unchanged;
                    break;
                case BossActionKind.SuspicionPressure:
                    break;
                case BossActionKind.WatchTag:
                    if (watch != ItemTag.None || from.DealsLeftAct == 0 ||
                        from.DominantTag == ItemTag.None || from.Uses(from.DominantTag) == 0) return unchanged;
                    watch = from.DominantTag;
                    break;
                case BossActionKind.Mercy:
                    if (forgiven || from.StreakCollapse < 2) return unchanged;
                    break;
                default:
                    return unchanged;
            }
            return new BossTerms(new BossAction(proposal.Kind, n), watch);
        }

        internal BossTerms Activate(int number, BossTerms incoming)
        {
            if (act != number) { act = number; raises = 0; watched = ItemTag.None; }
            switch (incoming.Action.Kind)
            {
                case BossActionKind.RaiseStake: raises += incoming.Action.Magnitude; break;
                case BossActionKind.ShortenCountdown: shortened = true; break;
                case BossActionKind.ExtendCountdown: extended = true; break;
                case BossActionKind.WatchTag: watched = incoming.WatchedTag; break;
                case BossActionKind.Mercy: forgiven = true; break;
            }
            return new BossTerms(incoming.Action, watched);
        }

        internal void ClearWatch() { watched = ItemTag.None; }

        internal void Write(BinaryWriter w, BossTerms terms)
        {
            w.Write(raises); w.Write(shortened); w.Write(extended); w.Write(forgiven);
            w.Write((int)watched); w.Write((int)terms.Action.Kind); w.Write(terms.Action.Magnitude);
        }

        internal BossTerms Read(BinaryReader r, RunController rc)
        {
            act = rc.ActIndex + 1;
            raises = r.ReadInt32();
            byte s = r.ReadByte(), e = r.ReadByte(), f = r.ReadByte();
            shortened = s == 1; extended = e == 1; forgiven = f == 1;
            watched = (ItemTag)r.ReadInt32();
            int k = r.ReadInt32(), n = r.ReadInt32();
            if (raises < 0 || raises > 3 || s > 1 || e > 1 || f > 1 || BossVocabulary.Tag(watched) == null ||
                k < 0 || k > (int)BossActionKind.Mercy || (rc.DealNumber <= 3 && (s + e + f + raises + k != 0 || watched != ItemTag.None)))
                throw new InvalidDataException();
            var kind = (BossActionKind)k;
            bool stake = kind == BossActionKind.RaiseStake || kind == BossActionKind.LowerStake;
            if ((stake ? n < 1 || n > 2 : n != (k == 0 ? 0 : 1)) ||
                (kind == BossActionKind.RaiseStake && n > raises) ||
                (kind == BossActionKind.ShortenCountdown && (!shortened || rc.Job == JobKind.Watchmaker)) ||
                (kind == BossActionKind.ExtendCountdown && (!extended || rc.Job == JobKind.Watchmaker)) ||
                (kind == BossActionKind.Mercy && !forgiven) ||
                (watched != ItemTag.None && (rc.RoundIndex == 0 || rc.memory.usesInAct[BossMemory.BitIndex(watched)] == 0)) ||
                (kind == BossActionKind.WatchTag && watched == ItemTag.None)) throw new InvalidDataException();
            return new BossTerms(new BossAction(kind, n), watched);
        }
    }
}
