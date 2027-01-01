using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 종을 울리고 이번 배치로 정산할 때 피할 수 없는 의심의 하한.
    /// 검사 예고와 별개로 움직임과 방어 결과는 비용에 넣지 않는다. 파손은 실제로 저울을 돌렸을 때만 따로 센다.
    /// </summary>
    public readonly struct BellRisk
    {
        public readonly RunController.Inspection Inspection;
        public readonly ItemTag Repeated, Watched;
        public readonly int RepeatCost, RewindCost, WatchCost, Minimum, IfUnlevel;
        public readonly int BreakCost, FragileCount, FragileUid;
        public int IfWeighed => Math.Min(100, Minimum + BreakCost);

        internal BellRisk(RunController rc, ItemTag used, ItemTag repeated)
        {
            Inspection = rc.InspectionAtBell;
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

            // Commit removes visible bars on success, then consumes job items
            // before charging wear. An unlevel deal hands over no bars.
            FragileCount = FragileUid = 0;
            int fragileBars = 0;
            foreach (var p in rc.layout.placed)
            {
                if (p.uid == rc.BurnUid || p.uid == rc.ThrowUid || Bag.IsCashUid(p.uid)) continue;
                var it = rc.bag.Find(p.uid);
                if (it == null || !it.BreaksOnUse) continue;
                if (it.data.Bars > 0) { fragileBars++; continue; }
                FragileCount++;
                FragileUid = it.uid;
            }
            // Round the combined charge, just like the judge. The flat watch
            // surcharge must be paid once, outside the percentage calculation.
            int weighed = fixedRaw + FragileCount * rc.boss.breakAdd;
            BreakCost = terms.SuspicionAdded(weighed, scale, ItemTag.None) - RepeatCost - RewindCost;
            int unlevel = weighed + fragileBars * rc.boss.breakAdd + rc.FailAddNow(false);
            IfUnlevel = Math.Min(100, previous + terms.SuspicionAdded(unlevel, scale, used));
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
