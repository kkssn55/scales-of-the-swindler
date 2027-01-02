#if RIGGEDSCALE_COMON
using System;

namespace RiggedScale.Core
{
    public enum PledgeProof : byte { None, Kept, Broken }

    // This is a promise about a category, never a claim that a specific prop was present.
    // It lasts for one consecutive deal with the same opponent, and carries no new penalty.
    public readonly struct BossPledge
    {
        public readonly ItemTag Tag;
        readonly int from, act, count;

        BossPledge(ItemTag tag, int deal, int ownerAct, int uses)
        {
            Tag = tag;
            from = deal;
            act = ownerAct;
            count = uses;
        }

        internal bool Due(RunController rc) => Tag != ItemTag.None &&
            rc.DealNumber == from + 1 && rc.ActIndex + 1 == act;

        internal ItemTag Reminder(RunController rc)
        {
            if (rc.ShopOpen && rc.DealNumber == from) return Tag;
            return Due(rc) && (rc.State == DealState.DealIntro || rc.State == DealState.Placement)
                ? Tag : ItemTag.None;
        }

        // An oath can only concern the preceding ledger's dominant family.
        // The existing checkpoint already stores the count and recency of each
        // family. No statement, answer, transcript hash or device ID is needed.
        internal static BossPledge Restore(RunController rc, ItemTag tag)
        {
            if (tag == ItemTag.None || rc.RoundIndex < 1 || rc.DealNumber > 19 ||
                tag != BossState.Dominant(rc.memory)) throw new System.IO.InvalidDataException();
            int uses = rc.memory.usesInAct[BossMemory.BitIndex(tag)];
            if (uses < 1 || uses > rc.RoundIndex) throw new System.IO.InvalidDataException();
            return new BossPledge(tag,rc.DealNumber-1,rc.ActIndex+1,uses);
        }

        public static string Name(ItemTag tag)
        {
            switch (tag)
            {
                case ItemTag.IceHeat: return "온도 조작";
                case ItemTag.Magnetic: return "자성";
                case ItemTag.Forgery: return "위조";
                case ItemTag.Hollow: return "속 비우기";
                case ItemTag.Conceal: return "은폐";
                default: return "";
            }
        }

        public static bool Offerable(BossState state) => state.DealsLeftAct > 0 && state.DealIndex < 19 &&
            state.DominantTag != ItemTag.None;

        public static string Example(BossState state) => !Offerable(state) ? "" :
            "다음엔 " + TalkWords.PlainPledges[BossMemory.BitIndex(state.DominantTag)][0] + ".";

        static bool Stop(char c) => c=='.' || c=='!' || c=='?' || c=='…';

        static bool Matches(ItemTag tag, string claim, bool denial)
        {
            if (string.IsNullOrEmpty(claim) || claim.Length > BossTalk.Limit) return false;
            int index = BossMemory.BitIndex(tag);
            if (index < 0 || index >= TalkWords.Families.Length) return false;
            var normalized = claim.Replace(" ", "");
            // Read a whole run of punctuation before deciding whether the
            // preceding clause was a statement. "안 쓸게!?" is a question.
            int pos = 0;
            while (pos < normalized.Length)
            {
                int first = pos;
                while (pos < normalized.Length && !Stop(normalized[pos])) pos++;
                int count = pos-first;
                bool question = false;
                while (pos < normalized.Length && Stop(normalized[pos]))
                    question |= normalized[pos++] == '?';
                if (!question && count > 0 && MatchesStatement(index,normalized.Substring(first,count),denial))
                    return true;
            }
            return false;
        }

        static bool MatchesStatement(int index, string segment, bool denial)
        {
            string[] starts = denial ? TalkWords.DenialStarts : TalkWords.PromiseStarts;
            foreach (var start in starts)
            {
                if (!segment.StartsWith(start,StringComparison.Ordinal)) continue;
                if (!denial)
                    foreach (var phrase in TalkWords.PlainPledges[index])
                        if (segment == start + phrase.Replace(" ","")) return true;
                foreach (var name in TalkWords.Families[index])
                {
                    if (!segment.StartsWith(start+name,StringComparison.Ordinal)) continue;
                    string rest = segment.Substring(start.Length+name.Length);
                    foreach (var p in TalkWords.Particles)
                    {
                        if (!rest.StartsWith(p,StringComparison.Ordinal)) continue;
                        string tail = rest.Substring(p.Length);
                        if (!denial && Array.IndexOf(TalkWords.PromiseEnds,tail) >= 0) return true;
                        if (!denial) continue;
                        if (Array.IndexOf(TalkWords.EverDenials,tail) >= 0) return true;
                        foreach (var word in TalkWords.DenialWords)
                            if (tail.StartsWith(word,StringComparison.Ordinal) &&
                                Array.IndexOf(TalkWords.DenialEnds,tail.Substring(word.Length)) >= 0) return true;
                    }
                }
            }
            return false;
        }

        public static BossPledge From(BossState state, string claim) =>
            Offerable(state) && Matches(state.DominantTag,claim,false)
                ? new BossPledge(state.DominantTag,state.DealIndex,state.Act,state.Uses(state.DominantTag)) : default;

        public static bool Denies(BossState state, string claim) => DeniedTag(state,claim) != ItemTag.None;

        // A player can deny a less common trick while the boss is asking about
        // a different one. Show the actual contradiction, never the prop name.
        public static ItemTag DeniedTag(BossState state, string claim)
        {
            ItemTag primary = state.DominantTag;
            if (primary != ItemTag.None && state.Uses(primary) > 0 && Matches(primary,claim,true)) return primary;
            for (int i = 0; i < 5; i++)
            {
                ItemTag tag = (ItemTag)(1 << i);
                if (tag != primary && state.Uses(tag) > 0 && Matches(tag,claim,true)) return tag;
            }
            return ItemTag.None;
        }

        public PledgeProof Check(BossState state)
        {
            if (Tag == ItemTag.None || state.DealIndex != from+1 || state.Act != act) return PledgeProof.None;
            int delta = state.Uses(Tag)-count;
            return delta == 1 ? PledgeProof.Broken : delta == 0 ? PledgeProof.Kept : PledgeProof.None;
        }
    }
}
#endif
