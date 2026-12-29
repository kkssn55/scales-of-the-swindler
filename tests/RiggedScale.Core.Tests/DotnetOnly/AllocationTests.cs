using System;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>.NET에서만 도는 검사. Unity의 Mono에서는 할당량 측정 API가 달라서 Assets 밖에 둔다.</summary>
    public class AllocationTests
    {
        static RunController Prepared(bool withIce)
        {
            var rc = new RunController(PrototypeContent.Items(), PrototypeContent.Moneylender(), PrototypeContent.Rules(), 1, null);
            rc.StartRun();
            rc.Tick(3f);
            string reason;
            // 명세 R1 기준 해. withIce면 얼음을 하나 더 얹어 붕괴하게 한다.
            rc.TryPlace(rc.bag.items[4].uid, 0, 0, false, 1, out reason);       // 천 A1~B2
            rc.TryPlace(rc.bag.items[0].uid, 2, 0, false, 1, out reason);       // 금괴 C1–C2
            rc.TryPlace(rc.bag.items[1].uid, 1, 2, true, 1, out reason);        // 금괴 B3–C3
            rc.TryPlace(rc.bag.items[2].uid, 0, 0, false, 1, out reason);       // 납 A1
            rc.TryPlace(rc.bag.items[3].uid, 1, 0, false, 1, out reason);       // 납 B1
            if (withIce) rc.TryPlace(rc.bag.items[5].uid, 0, 1, false, 1, out reason);     // 얼음 A2
            if (rc.layout.placed.Count != (withIce ? 6 : 5)) throw new InvalidOperationException("배치 실패: " + reason);
            return rc;
        }

        static int ReadGrid(RunController rc, int uid)
        {
            int cells = 0;
            for (int col = 0; col < 3; col++)
                for (int row = 0; row < 3; row++)
                    if (rc.TryPreviewMove(uid, col, row, false, 1, out var move, out _))
                        cells += 1 + move.VisibleBars;
            return cells + rc.RiskAtBell.Minimum;
        }

        // In an optimized .NET 8 build the JIT can allocate the boxed argument
        // to Assert.AreEqual before the final GC sample. Keep both samples and
        // the entire 100-query loop in a method with no assertion arguments.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static long MeasureQueries(RunController rc, int uid, out int count)
        {
            count = 0;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) count += ReadGrid(rc, uid);
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        [Test]
        public void RepeatedDropQueriesReuseTheirScratchSpace()
        {
            var rc = Prepared(false);
            int uid = rc.layout.placed[1].uid;
            int first = ReadGrid(rc, uid);
            Assert.Positive(first);
            long delta = MeasureQueries(rc, uid, out int count);
            Assert.AreEqual(first * 100, count);
            Assert.Zero(delta);
        }

        static long CountdownAndRewind(RunController rc, int ticks)
        {
            string reason;
            rc.RingBell(out reason);            // 스냅샷은 종을 칠 때 1회 저장한다
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < ticks; i++) rc.Tick(0.05f);
            rc.RequestRewind();
            for (int i = 0; i < 20 && rc.State != DealState.Placement; i++) rc.Tick(0.05f);
            long after = GC.GetAllocatedBytesForCurrentThread();
            if (rc.State != DealState.Placement) throw new InvalidOperationException("배치로 돌아오지 못했다: " + rc.State);
            return after - before;
        }

        [Test]
        public void RewindRoundTrip_AllocatesNothing()
        {
            CountdownAndRewind(Prepared(false), 50);            // JIT 예열
            RunController rc = Prepared(false);
            long bytes = CountdownAndRewind(rc, 50);
            Assert.AreEqual(0, bytes, "3초 도중 되감기 → 배치 복귀까지 GC 할당 0 B");
            Assert.IsNull(rc.Result, "3초 도중에 되감았다");
        }

        [Test]
        public void RewindAfterFailure_AllocatesNothing()
        {
            // 얼음 때문에 붕괴한 뒤, 되감기 창 2초 안에서 되감는다
            CountdownAndRewind(Prepared(true), 40);
            RunController rc = Prepared(true);
            string reason;
            rc.RingBell(out reason);
            for (int i = 0; i < 40; i++) rc.Tick(0.05f);
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            Assert.AreEqual(DealOutcome.Collapse, rc.Result.outcome);
            rc.RequestRewind();
            for (int i = 0; i < 20 && rc.State != DealState.Placement; i++) rc.Tick(0.05f);
            rc = Prepared(true);
            long bytes = CountdownAndRewind(rc, 40);
            Assert.AreEqual(0, bytes, "붕괴 판정 → 되감기 → 배치 복귀까지 GC 할당 0 B");
            Assert.AreEqual(0, rc.RewindLeft);
        }
    }
}
