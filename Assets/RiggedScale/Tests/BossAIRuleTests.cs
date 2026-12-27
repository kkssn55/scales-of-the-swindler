using System;
using NUnit.Framework;
using static RiggedScale.Core.Tests.BossAIStateTests;

namespace RiggedScale.Core.Tests
{
    public class BossAIRuleTests
    {
        static BossTerms Offer(RunController rc, BossActionKind kind, int amount = 1)
        {
            Assert.True(rc.TryOfferBossAction(rc.DealNumber, new BossAction(kind, amount), out var next));
            return next;
        }

        static RunController Shop(int act = 1)
        {
            var rc = Fresh();
            rc.DebugJumpToAct(act);
            S2.ForfeitDeal(rc);
            return rc;
        }

        [Test]
        public void OnlyTheEightActionNamesParse()
        {
            var names = new[] { "none", "raise_stake", "lower_stake", "shorten_countdown", "extend_countdown",
                "suspicion_pressure", "watch_tag", "mercy" };
            Assert.AreEqual(names.Length, Enum.GetValues(typeof(BossActionKind)).Length);
            foreach (string name in names)
            {
                Assert.True(BossAction.TryParse(name, name == "none" ? 0 : 1, out var parsed));
                Assert.AreEqual(name, parsed.Type);
            }
            Assert.False(BossAction.TryParse("gold", 1, out _));
            Assert.False(BossAction.TryParse("raise_stake", 0, out _));
            Assert.False(BossAction.TryParse("none", 1, out _));
            Assert.False(BossAction.TryParse("RaiseStake", 1, out _));
            Assert.False(BossAction.TryParse(null, 1, out _));
        }

        [Test]
        public void NoProposalWhilePlacingCountingOrStillRewindable()
        {
            var rc = Fresh();
            rc.DebugJumpToAct(1);
            var a = new BossAction(BossActionKind.RaiseStake, 2);
            Assert.False(rc.TryOfferBossAction(5, a, out _));
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            Assert.False(rc.TryOfferBossAction(5, a, out _));
            Assert.True(rc.RingBell(out _));
            S2.TickUntil(rc, () => rc.Phase == CountdownPhase.Running);
            Assert.False(rc.TryOfferBossAction(5, a, out _));
            S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.False(rc.TryOfferBossAction(5, a, out _));
            rc.ConfirmResult();
            Assert.False(rc.TryOfferBossAction(4, a, out _));
            Assert.True(rc.TryOfferBossAction(5, a, out _));
            Assert.False(rc.TryOfferBossAction(5, a, out _));
            Next(rc);
            Assert.False(rc.TryOfferBossAction(5, a, out _));
        }

        [Test]
        public void ProtectFirstTwoDecisions_ChangeOnlyTheNextPayout()
        {
            var rc = Fresh();
            for (int deal = 1; deal <= 3; deal++)
            {
                S2.ForfeitDeal(rc);
                var preview = Offer(rc, BossActionKind.RaiseStake, int.MaxValue);
                Assert.AreEqual(deal == 3 ? 120 : 100, preview.StakePercent);
                Assert.False(rc.Terms.Changed);
                Next(rc);
            }
            Assert.AreEqual(4, rc.DealNumber);
            Assert.AreEqual(550, rc.Round.requiredBars * rc.Round.payoutPerBarG);
            Assert.AreEqual(660, rc.TargetGold);
            var r = Resolve(rc);
            Assert.AreEqual(660, r.payoutDueG);
            Assert.AreEqual(660, r.payoutG);
            Assert.AreEqual(0, Read(rc).Greed);
            Next(rc);
            Assert.False(rc.Terms.Changed);
            Assert.AreEqual(100, rc.Terms.StakePercent);
        }

        [Test]
        public void RaisesCountAgainstTheReceivingActEvenWhenInterleavedWithLowering()
        {
            var rc = Shop();
            Assert.AreEqual(2, Offer(rc, BossActionKind.RaiseStake, 99).Action.Magnitude);
            Next(rc);
            S2.ForfeitDeal(rc);
            Assert.AreEqual(80, Offer(rc, BossActionKind.LowerStake, 99).StakePercent);
            int lower = rc.NextPromisedGold;
            Next(rc);
            Assert.AreEqual(lower, rc.PromisedGold);
            Assert.AreEqual(lower, Resolve(rc).payoutG);
            Assert.AreEqual(110, Offer(rc, BossActionKind.RaiseStake, 2).StakePercent);
            Next(rc);
            Assert.AreEqual(110, rc.Terms.StakePercent);
            S2.ForfeitDeal(rc);
            Assert.AreEqual(120, Offer(rc, BossActionKind.RaiseStake, 2).StakePercent);
            Next(rc);
            Assert.AreEqual(120, rc.Terms.StakePercent);
            S2.ForfeitDeal(rc);
            Assert.AreEqual(110, Offer(rc, BossActionKind.RaiseStake, 2).StakePercent);
            Next(rc);
            S2.ForfeitDeal(rc);
            Assert.False(Offer(rc, BossActionKind.RaiseStake).Changed);
        }

        [TestCase(BossActionKind.ShortenCountdown, 270, 100)]
        [TestCase(BossActionKind.ExtendCountdown, 330, 95)]
        public void ClockChangesOnce_ReplayAndRewardFollowTheSameBoundary(BossActionKind kind, int ticks, int pay)
        {
            var rc = Shop();
            Offer(rc, kind, int.MaxValue);
            Next(rc);
            Assert.AreEqual(ticks, rc.CountdownSteps);
            Assert.AreEqual(50, rc.CountdownSteps - rc.StampStartStep);
            int target = rc.Round.requiredBars * rc.Round.payoutPerBarG;
            Assert.AreEqual(target, rc.TargetGold);
            Assert.AreEqual(Money.CeilPercent(target, pay), rc.PromisedGold);
            var r = Resolve(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(ticks, r.stepsRun);
            Assert.AreEqual(ticks, rc.recorder.Count);
            Assert.AreEqual(ticks, rc.LastReplay.steps);
            Assert.AreEqual(ticks, rc.LastReplay.countdownSteps);
            Assert.AreEqual(rc.StampStartStep, rc.LastReplay.stampStartStep);
            Assert.AreEqual(rc.PromisedGold, r.payoutG);
            Assert.False(Offer(rc, kind).Changed);
            Next(rc);
            Assert.AreEqual(300, rc.CountdownSteps);
        }

        [Test]
        public void StampJudgesTheLastStepOfTheExtension()
        {
            var rc = Shop();
            Offer(rc, BossActionKind.ExtendCountdown);
            Next(rc);
            rc.SetSolver(new ScriptedSolver { script = i => i == 329 ? 6f : 0f });
            var r = Resolve(rc);
            Assert.AreEqual(330, r.stepsRun);
            Assert.AreEqual(DealOutcome.Unlevel, r.outcome);
            Assert.AreEqual(6f, rc.LastReplay.thetaDeg[329]);
            Assert.AreEqual(0, r.payoutG);
        }

        [Test]
        public void ShortClockRewindKeepsItsTermsWithoutSpendingAnotherTurn()
        {
            var rc = Shop();
            Offer(rc, BossActionKind.ShortenCountdown);
            Next(rc);
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            Assert.True(rc.RingBell(out _));
            S2.TickUntil(rc, () => rc.StepIndex >= 255);
            rc.RequestRewind();
            S2.TickUntil(rc, () => rc.State == DealState.Placement);
            Assert.AreEqual(270, rc.CountdownSteps);
            Assert.AreEqual(270, S2.RingAndResolve(rc).stepsRun);
            Assert.AreEqual(1, Read(rc).RewindUsesRun);
        }

        [Test]
        public void WatchmakerKeepsTheSeparateShortPuzzle()
        {
            var rc = Fresh();
            rc.SetJob(JobKind.Watchmaker);
            rc.StartRun();
            rc.DebugJumpToAct(1);
            S2.ForfeitDeal(rc);
            Assert.False(Offer(rc, BossActionKind.ShortenCountdown).Changed);
            Next(rc);
            Assert.AreEqual(rc.rules.watchSteps, rc.CountdownSteps);
            S2.ForfeitDeal(rc);
            Assert.False(Offer(rc, BossActionKind.ExtendCountdown).Changed);
        }

        [TestCase(1, 130)]
        [TestCase(4, 180)]
        public void PressureClampsTheCombinedMultiplierInTheJudge(int act, int percent)
        {
            var rc = Shop(act);
            Offer(rc, BossActionKind.SuspicionPressure, 22);
            Next(rc);
            Assert.AreEqual(percent, rc.Terms.SuspicionPercent(rc.boss.suspicionMulPercent));
            rc.boss.forfeitAdd = 10;
            S2.ForfeitDeal(rc);
            Assert.AreEqual(Money.CeilPercent(10, percent), rc.Result.suspicionAdded);
            Next(rc);
            Assert.False(rc.Terms.Changed);
        }

        [Test]
        public void WatchFromLocalHistory_AddsFlatTenOnceAndEndsAtTheActBoundary()
        {
            var rc = Fresh();
            rc.DebugJumpToAct(1);
            Resolve(rc, S2.Ice);
            var offered = Offer(rc, BossActionKind.WatchTag);
            Assert.AreEqual(ItemTag.IceHeat, offered.WatchedTag);
            Next(rc);
            Assert.AreEqual(10, rc.Terms.SuspicionAdded(0, 150, ItemTag.IceHeat | ItemTag.Hollow));
            Assert.AreEqual(0, rc.Terms.SuspicionAdded(0, 150, ItemTag.Magnetic));
            var r = Resolve(rc, S2.Ice);
            Assert.GreaterOrEqual(r.suspicionAdded, 10);
            Assert.AreEqual(BossActionKind.None, Offer(rc, BossActionKind.WatchTag).Action.Kind);
            Next(rc);
            Assert.AreEqual(ItemTag.IceHeat, rc.Terms.WatchedTag);
            S2.ForfeitDeal(rc);
            Next(rc);
            Assert.AreEqual(ItemTag.IceHeat, rc.Terms.WatchedTag);
            S2.ForfeitDeal(rc);
            Assert.False(Offer(rc, BossActionKind.WatchTag).Changed);
            Next(rc);
            Assert.False(rc.Terms.Changed);
        }

        [Test]
        public void MercyCannotRepeatOrBeAppliedTwiceOnResume()
        {
            var rc = Fresh();
            rc.DebugJumpToAct(1);
            rc.SetSolver(new ScriptedSolver { script = i => 90 });
            Resolve(rc);
            Assert.False(Offer(rc, BossActionKind.Mercy).Changed);
            Next(rc);
            Resolve(rc);
            int before = rc.Suspicion;
            Assert.Greater(before, 10);
            Assert.True(Offer(rc, BossActionKind.Mercy).Changed);
            Assert.AreEqual(before, rc.Suspicion);
            Next(rc);
            Assert.AreEqual(before - 10, rc.Suspicion);
            // A regular, non-debug campaign is used below to exercise resume independently.
            Resolve(rc);
            Assert.False(Offer(rc, BossActionKind.Mercy).Changed);
            Next(rc);
            Assert.False(rc.Terms.Changed);
        }

        [Test]
        public void ResumePreservesMercyAndTheSignedOffOfferDoesNotRepeat()
        {
            var rc = Fresh();
            S2.ForfeitDeal(rc);
            Next(rc);
            rc.SetSolver(new ScriptedSolver { script = i => 90 });
            Resolve(rc);
            Next(rc);
            Resolve(rc);
            Offer(rc, BossActionKind.Mercy);
            Next(rc);
            var checkpoint = rc.SaveDeal();
            Assert.That(checkpoint, Is.Not.Empty);
            var restored = RunController.ResumeDeal(checkpoint, rc.catalog, rc.acts, rc.rules, new ScriptedSolver(), 1, false);
            Assert.NotNull(restored);
            Assert.AreEqual(rc.Suspicion, restored.Suspicion);
            Assert.AreEqual(BossActionKind.Mercy, restored.Terms.Action.Kind);
            Assert.AreEqual(checkpoint, restored.SaveDeal());
        }

        [Test]
        public void NoTagNoWatch_NoFreshActionAfterTurningOff_AndNoActionAfterLastDeal()
        {
            var rc = Shop();
            Assert.False(Offer(rc, BossActionKind.WatchTag).Changed);
            Next(rc);
            S2.ForfeitDeal(rc);
            Offer(rc, BossActionKind.LowerStake);
            rc.CancelFutureBossOffers();
            Next(rc);
            Assert.False(rc.Terms.Changed);
            rc.DebugJumpToAct(4);
            for (int i = 0; i < 4; i++)
            {
                rc.DebugSetSuspicion(0);
                S2.ForfeitDeal(rc);
                if (i < 3) Next(rc);
            }
            Assert.AreEqual(20, rc.DealNumber);
            Assert.False(rc.TryOfferBossAction(20, new BossAction(BossActionKind.RaiseStake), out _));
        }

        [TestCase(-1, 1)]
        [TestCase(1, int.MinValue)]
        [TestCase(1, 0)]
        [TestCase(255, 99)]
        public void MalformedValuesCannotAlterTheNextDeal(int kind, int n)
        {
            var rc = Shop();
            Assert.False(Offer(rc, (BossActionKind)kind, n).Changed);
            Next(rc);
            Assert.False(rc.Terms.Changed);
        }
    }
}
