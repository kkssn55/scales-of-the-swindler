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

        BossPledge(BossState state)
        {
            Tag = state.DominantTag;
            from = state.DealIndex;
            act = state.Act;
            count = state.Uses(Tag);
        }

        public static string Name(ItemTag tag)
        {
            switch (tag)
            {
                case ItemTag.IceHeat: return "온도 조작";
                case ItemTag.Magnetic: return "자성";
                case ItemTag.Living: return "생물";
                case ItemTag.Hollow: return "속 비우기";
                case ItemTag.Conceal: return "은폐";
                default: return "";
            }
        }

        public static bool Offerable(BossState state) => state.DealsLeftAct > 0 && state.DealIndex < 19 &&
            state.DominantTag != ItemTag.None;

        public static string Example(BossState state) => !Offerable(state) ? "" :
            "다음엔 " + TalkWords.PlainPledges[BossMemory.BitIndex(state.DominantTag)][0] + ".";

        static bool Matches(ItemTag tag, string claim, bool denial)
        {
            if (string.IsNullOrEmpty(claim) || claim.Length > BossTalk.Limit) return false;
            int index = BossMemory.BitIndex(tag);
            if (index < 0 || index >= TalkWords.Families.Length) return false;
            string[] starts = denial ? TalkWords.DenialStarts : TalkWords.PromiseStarts;
            var normalized = claim.Replace(" ", "");
            foreach (var segment in normalized.Split('.','!','…'))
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
                        foreach (var word in TalkWords.DenialWords)
                            if (tail.StartsWith(word,StringComparison.Ordinal) &&
                                Array.IndexOf(TalkWords.DenialEnds,tail.Substring(word.Length)) >= 0) return true;
                    }
                }
            }
            return false;
        }

        public static BossPledge From(BossState state, string claim) =>
            Offerable(state) && Matches(state.DominantTag,claim,false) ? new BossPledge(state) : default;

        public static bool Denies(BossState state, string claim)
        {
            for (int i = 0; i < 5; i++)
            {
                ItemTag tag = (ItemTag)(1 << i);
                if (state.Uses(tag) > 0 && Matches(tag,claim,true)) return true;
            }
            return false;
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
