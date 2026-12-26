using NUnit.Framework;
using RiggedScale.Core;

namespace RiggedScale.Core.Tests
{
    public class DuelTests
    {
        static RunController Ready(RushRun table, uint seed = 404)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(),
                PrototypeContent.Rules().Quicken(), seed, null);
            rc.StartRush(table);
            rc.Tick(rc.rules.dealIntroSkipAfterSec);
            Assert.IsTrue(rc.SkipIntro());
            Assert.False(rc.CanRingBell(out _), "stock must be on the pan");
            Assert.AreEqual(table.Stage >= 3 ? 3 : 2, rc.layout.placed.Count);
            while (rc.layout.placed.Count < rc.bag.items.Count)
            {
                int before = rc.layout.placed.Count;
                Assert.IsTrue(rc.AssistRush(), "stage " + table.Stage);
                Assert.AreEqual(before + 1, rc.layout.placed.Count);
            }
            Assert.False(rc.AssistRush());
            Assert.AreEqual("", table.Hint(rc.layout));
            Assert.IsTrue(rc.CanRingBell(out string why), why);
            Assert.True(rc.RingBell(out why));
            return rc;
        }

        static void Finish(RunController rc, Parry want)
        {
            if (want == Parry.Safe) Assert.True(rc.TryDistract());
            for (int i = 0; i < 500 && rc.State == DealState.Countdown; i++)
            {
                if (want == Parry.Counter && rc.CounterNow) Assert.True(rc.TryDistract());
                rc.Tick(.01f);
            }
            Assert.AreEqual(want, rc.Guard);
            Assert.False(rc.CanDistract);
            Assert.False(rc.TryDistract());
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            Assert.IsTrue(rc.Result.committed);
            Assert.IsTrue(rc.Rush.Settled);
            Assert.IsFalse(rc.ConfirmResult());
            Assert.False(rc.CanRewind);
        }

        [TestCase(0u)]
        [TestCase(404u)]
        [TestCase(20261220u)]
        [TestCase(4294967295u)]
        public void FiveTablesAreSolvableAndAllRaisesReallyCompound(uint seed)
        {
            RushRun table = new RushRun();
            int atRisk = 0;
            for (int i = 0; i < 5; i++)
            {
                RunController rc = Ready(table, seed);
                Assert.AreEqual(new[] { Raid.Lift, Raid.Listen, Raid.Heel, Raid.Ember, Raid.Claw }[i], rc.Threat);
                Assert.AreEqual(i, table.Stage);
                Assert.AreEqual(1 << i, table.Multiplier);
                Finish(rc, Parry.Counter);
                Assert.AreEqual(DealOutcome.Success, rc.Result.outcome, "stage " + i + " max " + rc.Result.maxAbsDeg);
                Assert.AreEqual((rc.Result.payoutG + RushRun.CounterG) * (1 << i), table.Earned);
                atRisk += table.Earned;
                rc.Tick(120f);
                Assert.AreEqual(DealState.CollapseJudge, rc.State);
                Assert.AreEqual(atRisk, table.Total);
                Assert.AreEqual(i == 4 ? atRisk : 0, table.Bank);
                Assert.AreEqual(i == 4, table.Cleared);
                Assert.AreEqual(i + 1, table.Counters);
                Assert.False(rc.InFall);
                table = table.Next(true);
            }
            Assert.IsNull(table);
        }

        [Test]
        public void LiftIsRealExposureAndBalancedGoldAloneDoesNotPass()
        {
            var rc = Ready(new RushRun());
            Assert.AreEqual(0, rc.CountdownModel.CountExposed(false));
            Finish(rc, Parry.Beaten);
            Assert.True(rc.ClothStripped);
            Assert.True(rc.Result.clothStripped);
            Assert.AreEqual(2, rc.Result.exposedCount);
            Assert.AreEqual(DealOutcome.Voided, rc.Result.outcome);
            Assert.Greater(rc.Result.suspicionAdded, 40);
            Assert.True(rc.Rush.Lost);
            Assert.AreEqual(Fall.Muzzle, rc.LossKind);
            Assert.True(rc.InFall);
            Assert.False(rc.SkipFall());
            Assert.AreEqual(Fate.None, rc.FinalFate);
            rc.Tick(.45f);
            Assert.True(rc.SkipFall());
            Assert.False(rc.InFall);
            Assert.AreEqual(0, rc.Rush.Next(false).Stage);
            var ok = Ready(new RushRun());
            Finish(ok, Parry.Safe);
            Assert.False(ok.ClothStripped);
            Assert.AreEqual(0, ok.Result.exposedCount);
            Assert.Greater(ok.Result.maxAbsDeg, .25f, "there must still be a physical wobble");
            Assert.Greater(rc.Result.maxAbsDeg, ok.Result.maxAbsDeg + .5f);
        }

        [Test]
        public void ProtectedMoneySurvivesTheDevilAndRetryCannotFarmTheBank()
        {
            var t = new RushRun();
            int bank = 0;
            for (int i = 0; i < 4; i++)
            {
                var rc = Ready(t);
                Finish(rc, Parry.Safe);
                Assert.AreEqual(rc.Result.payoutG * t.Multiplier, t.Earned);
                if (i == 0) bank = t.Total;
                t = t.Next(i != 0);
            }
            Assert.Greater(t.Pot, 0);
            int stake = t.Pot;
            var last = Ready(t);
            Finish(last, Parry.Beaten);
            Assert.AreEqual(Fall.Abyss, last.LossKind);
            Assert.AreEqual(stake, t.LostG);
            Assert.AreEqual(bank, t.Total);
            last.Tick(RunController.FallDuration + .02f);
            Assert.False(last.InFall);
            var retry = t.Next(true);
            Assert.AreEqual(4, retry.Stage);
            Assert.AreEqual(2, retry.Attempts);
            Assert.AreEqual(1, retry.Multiplier);
            Assert.AreEqual(0, retry.Pot);
            Assert.AreEqual(bank, retry.Bank);
            Finish(Ready(retry), Parry.Safe);
            Assert.True(retry.Cleared);
            Assert.AreEqual(retry.Earned + bank, retry.Total);
        }

        [Test]
        public void EarlyDiversionPlusGreedProvokesOneMoreInspection()
        {
            var t = new RushRun();
            Finish(Ready(t), Parry.Safe);
            var rc = Ready(t.Next(true));
            Assert.True(rc.TryDistract());
            Assert.True(rc.WillLookBack);
            int wait = 350;
            while (!rc.InGold && wait-- > 0) rc.Tick(.01f);
            Assert.True(rc.TrySleight());
            Assert.True(rc.Returning);
            Assert.True(rc.CanDistract);
            Assert.GreaterOrEqual(rc.StrikeStep - rc.StepIndex, 79);
            Assert.False(rc.WillLookBack);
            Finish(rc, Parry.Counter);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.AreEqual(RunController.SingleG, rc.Result.sleightG);
            Assert.AreEqual(1, rc.Rush.Counters);
        }

        [Test]
        public void GreedMovesTheDeadlineAndRewindRestoresTheCloth()
        {
            var rc = Ready(new RushRun());
            int strike = rc.StrikeStep;
            int wait = 600;
            while (!rc.InGold && wait-- > 0) rc.Tick(.01f);
            Assert.True(rc.TrySleight());
            Assert.True(rc.SpottedHand);
            Assert.Less(rc.StrikeStep, strike);
            while (!rc.ClothStripped && wait-- > 0) rc.Tick(.01f);
            Assert.True(rc.ClothStripped);
            Assert.True(rc.CanRewind);
            rc.RequestRewind();
            while (rc.State == DealState.Countdown && wait-- > 0) rc.Tick(.02f);
            Assert.AreEqual(DealState.Placement, rc.State);
            Assert.AreEqual(5, rc.layout.placed.Count);
            Assert.AreEqual(Raid.None, rc.Threat);
            Assert.False(rc.ClothStripped);
            Assert.False(rc.Rush.Settled);
            Assert.True(rc.RingBell(out _));
            Assert.AreEqual(strike, rc.StrikeStep);
            Finish(rc, Parry.Counter);
        }
    }
}
