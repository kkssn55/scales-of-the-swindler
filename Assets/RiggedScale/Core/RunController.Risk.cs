using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 종을 울리고 이번 배치로 정산할 때 피할 수 없는 의심의 하한.
    /// 숨은 소품, 검사, 파손, 움직임은 예측하지 않는다. 되감으면 배치부터 다시 계산한다.
    /// </summary>
    public readonly struct BellRisk
    {
        public readonly ItemTag Repeated, Watched;
        public readonly int RepeatCost, RewindCost, WatchCost, Minimum, IfUnlevel;

        internal BellRisk(RunController rc, ItemTag used, ItemTag repeated)
        {
            Repeated = repeated;
            Watched = used & rc.Terms.WatchedTag;
            int repeat = repeated != ItemTag.None ? rc.RepeatAddNow(rc.boss) : 0;
            int scale = rc.boss.suspicionMulPercent;
            var terms = rc.Terms;
            RepeatCost = terms.SuspicionAdded(repeat, scale, ItemTag.None);
            // The judge rounds the combined charge once. Rewinding more than once
            // in one trade never incurs a second charge.
            int fixedRaw = repeat + rc.PendingRewindAdd;
            RewindCost = terms.SuspicionAdded(fixedRaw, scale, ItemTag.None) - RepeatCost;
            WatchCost = terms.SuspicionAdded(0, scale, used);
            // A completed burn can erase the old meter. A void before the burn
            // may cost more. Apply rounding once to the same full raw sum as the judge.
            int previous = rc.BurnPlanned ? 0 : rc.Suspicion;
            Minimum = Math.Min(100, previous + RepeatCost + RewindCost + WatchCost);
            IfUnlevel = Math.Min(100, previous + terms.SuspicionAdded(fixedRaw + rc.FailAddNow(false), scale, used));
        }
    }

    public sealed partial class RunController
    {
        ItemTag RepeatedTags(ItemTag used) => used & memory.lastRoundTags;

        internal int PendingRewindAdd => RewindLeft < RewindsThisDeal && boss.rewindAdd > 0 ? boss.rewindAdd : 0;

        public BellRisk RiskAtBell
        {
            get
            {
                if (State != DealState.Placement || Rush != null) return default;
                ItemTag used = layout.TagsOnScale();
                return new BellRisk(this, used, RepeatedTags(used));
            }
        }
    }
}
