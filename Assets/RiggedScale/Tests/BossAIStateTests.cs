using System;
using System.Globalization;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    public class BossAIStateTests
    {
        internal static RunController Fresh(uint seed = 17)
        {
            var rc = S2.FullCampaign(seed);
            rc.SetSolver(new ScriptedSolver());
            return rc;
        }

        internal static DealResult Resolve(RunController rc, string core = null)
        {
            S2.ToPlacement(rc);
            rc.bag.items.Clear();
            S2.PlaceEmptyBars(rc, core);
            return S2.RingAndResolve(rc);
        }

        internal static void Next(RunController rc)
        {
            if (rc.State == DealState.CollapseJudge) Assert.True(rc.ConfirmResult());
            if (rc.State == DealState.ActSettlement) Assert.True(rc.ContinueAfterSettlement());
            rc.bag.items.Clear();
            Assert.True(S2.NextWithStock(rc));
        }

        internal static BossState Read(RunController rc)
        {
            Assert.True(rc.TryGetBossState(out var s));
            return s;
        }

        [Test]
        public void ReadsArePure_OnlyFinalizedDealsAreVisible()
        {
            var rc = Fresh(987654321);
            Assert.False(rc.TryGetBossState(out _));
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            Assert.True(rc.RingBell(out _));
            Assert.False(rc.TryGetBossState(out _));
            S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.False(rc.TryGetBossState(out _));
            S2.TickUntil(rc, () => rc.Result.committed);
            var original = Read(rc);
            string wire = original.ToJson();
            Assert.That(wire, Does.Not.Contain("987654321"));
            Assert.AreEqual(987654321 % 64, original.RunSeedBucket);
            Assert.AreEqual(1, original.StreakSuccess);
            Assert.AreEqual(3, original.DealsLeftAct);
            Assert.AreEqual(0, original.DebtDeltaLast);
            Assert.AreEqual(1000, original.DebtG);
            int gold = rc.bag.cashG;
            for (int i = 0; i < 10; i++) Assert.AreEqual(wire, Read(rc).ToJson());
            Assert.AreEqual(gold, rc.bag.cashG);
            Assert.True(rc.ConfirmResult());
            Assert.AreEqual(wire, Read(rc).ToJson());
            Next(rc);
            Assert.False(rc.TryGetBossState(out _));
            Assert.AreEqual(wire, original.ToJson());
            rc.StartRun();
            Assert.False(rc.TryGetBossState(out _));
        }

        [TestCase(0, "loan_shark")]
        [TestCase(1, "blind_appraiser")]
        [TestCase(2, "smuggler_captain")]
        [TestCase(3, "cultist")]
        [TestCase(4, "demon")]
        public void WireNameAndCounterReflectTheRealAct(int act, string id)
        {
            var rc = Fresh();
            rc.DebugJumpToAct(act);
            rc.DebugForceCounter();
            S2.ForfeitDeal(rc);
            var s = Read(rc);
            Assert.True(s.CounterActive);
            Assert.AreEqual(id, s.BossId);
            Assert.AreEqual(act + 1, s.Act);
            Assert.AreEqual(4 * act + 1, s.DealIndex);
            Assert.AreEqual(ItemTag.None, s.DominantTag);
            Assert.AreEqual(0, s.StreakCollapse);
            Assert.AreEqual(s.Suspicion, s.SuspicionDeltaLast);
        }

        [Test]
        public void SnapshotUsesRecordedTagsAndStyleEvenAfterThePlayerBuysRelief()
        {
            var rc = Fresh();
            rc.DebugSetSuspicion(42);
            var result = Resolve(rc, S2.Ice);
            var s = Read(rc);
            Assert.AreEqual(1, s.Uses(ItemTag.IceHeat));
            Assert.AreEqual(1, s.Uses(ItemTag.Hollow));
            Assert.AreEqual(ItemTag.IceHeat, s.DominantTag);
            Assert.AreEqual(0.4, s.Variety, 0.00001);
            Assert.AreEqual(0, s.Caution);
            Assert.AreEqual(result.suspicionAfter - 42, s.SuspicionDeltaLast);
            rc.DebugSetSuspicion(0);
            Assert.AreEqual(s.ToJson(), Read(rc).ToJson());
            Next(rc);
            Resolve(rc, S2.Magnet);
            var next = Read(rc);
            Assert.AreEqual(2, next.StreakSuccess);
            Assert.AreEqual(2, next.Uses(ItemTag.Hollow));
            Assert.AreEqual(ItemTag.Hollow, next.DominantTag);
            Assert.AreEqual(0.5, next.Caution, 0.0001);
            Assert.AreEqual(0.6, next.Variety, 0.0001);
            Assert.AreEqual(1, s.Uses(ItemTag.Hollow));
            var culture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                StringAssert.Contains("\"caution\":0.5", next.ToJson());
            }
            finally { CultureInfo.CurrentCulture = culture; }
        }

        [Test]
        public void RewindDoesNotMakeAnObservationOrDoubleCountADeal()
        {
            var rc = Fresh();
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            Assert.True(rc.RingBell(out _));
            rc.RequestRewind();
            S2.TickUntil(rc, () => rc.State == DealState.Placement);
            Assert.False(rc.TryGetBossState(out _));
            S2.RingAndResolve(rc);
            Assert.AreEqual(1, Read(rc).RewindUsesRun);
            Next(rc);
            var save = rc.SaveDeal();
            Assert.That(save, Is.Not.Empty);
            var other = RunController.ResumeDeal(save, rc.catalog, rc.acts, rc.rules, new ScriptedSolver(), 1, false);
            Assert.NotNull(other);
            Assert.AreEqual(save, other.SaveDeal());
            Assert.False(other.TryGetBossState(out _));
            Resolve(other);
            Assert.AreEqual(1, Read(other).RewindUsesRun);
            Assert.AreEqual(2, Read(other).StreakSuccess);
        }

        [Test]
        public void StreaksAreBasedOnCommittedResults()
        {
            var rc = Fresh();
            rc.SetSolver(new ScriptedSolver { script = i => 90f });
            for (int n = 1; n <= 2; n++)
            {
                Assert.AreEqual(DealOutcome.Collapse, Resolve(rc).outcome);
                Assert.AreEqual("collapse", Read(rc).LastOutcome);
                Assert.AreEqual(n, Read(rc).StreakCollapse);
                Next(rc);
            }
            rc.SetSolver(new ScriptedSolver { script = i => rc.ToleranceDeg * 0.999f });
            Resolve(rc);
            Assert.AreEqual("narrow_success", Read(rc).LastOutcome);
            Assert.AreEqual(0, Read(rc).StreakCollapse);
            Assert.AreEqual(1, Read(rc).StreakSuccess);
            Next(rc);
            rc.DebugSetSuspicion(99);
            S2.ForfeitDeal(rc);
            Assert.AreEqual("caught", Read(rc).LastOutcome);
            Assert.AreEqual(0, Read(rc).StreakSuccess);
        }

        [Test]
        public void GreedAveragesOnlyThePremiumOverTheStatedTarget()
        {
            var rc = Fresh();
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            Assert.True(rc.RingBell(out _));
            S2.TickUntil(rc, () => rc.InGold);
            Assert.True(rc.TrySleight());
            S2.TickUntil(rc, () => rc.Result != null && rc.Result.committed);
            Assert.AreEqual(230, rc.Result.payoutG);
            Assert.AreEqual(10.0 / 220, Read(rc).Greed, 0.000001);
            Next(rc);
            S2.ForfeitDeal(rc);
            Assert.AreEqual(5.0 / 220, Read(rc).Greed, 0.000001);
        }

        [Test]
        public void DebtSampleOnlyChangesWhenTheLedgerHasSettled()
        {
            var rc = Fresh();
            S2.ForfeitToSettlement(rc, 3000);
            int now = rc.DebtG;
            Assert.AreEqual(1000, Read(rc).DebtG);
            Assert.AreNotEqual(1000, now);
            S2.NextAct(rc);
            S2.ForfeitDeal(rc);
            Assert.AreEqual(now, Read(rc).DebtG);
            Assert.AreEqual(now - 1000, Read(rc).DebtDeltaLast);
        }
    }
}
