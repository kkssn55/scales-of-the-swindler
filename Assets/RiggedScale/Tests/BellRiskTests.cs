using System.Linq;
using NUnit.Framework;
using RiggedScale.Tests;
using static RiggedScale.Core.Tests.BossAIStateTests;

namespace RiggedScale.Core.Tests
{
    public class BellRiskTests
    {
        static RunController Watch()
        {
            var rc = Fresh();
            rc.DebugJumpToAct(1);
            Resolve(rc, S2.Ice);
            Assert.True(rc.TryOfferBossAction(5, new BossAction(BossActionKind.WatchTag), out var next));
            Assert.AreEqual(ItemTag.IceHeat, next.WatchedTag);
            Next(rc);
            return rc;
        }

        static void Ready(RunController rc, string core)
        {
            S2.ToPlacement(rc);
            rc.bag.items.Clear();
            S2.PlaceEmptyBars(rc, core);
            rc.Tick(.9f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MultipleMatchingTagsChargeOnceAndTheWatchIsFlatAfterRounding(bool miss)
        {
            var rc = Watch();
            Resolve(rc, S2.Ice);
            Assert.True(rc.TryOfferBossAction(6, new BossAction(BossActionKind.SuspicionPressure), out _));
            Next(rc);
            if (miss) rc.SetSolver(new ScriptedSolver { script = i => 5f });
            Ready(rc, S2.Ice);
            var risk = rc.RiskAtBell;
            Assert.AreEqual(130, rc.SuspicionPercent);
            Assert.AreEqual(ItemTag.Hollow | ItemTag.IceHeat, risk.Repeated);
            Assert.AreEqual(ItemTag.IceHeat, risk.Watched);
            Assert.AreEqual(10, risk.WatchCost);
            Assert.AreEqual(Money.CeilPercent(rc.RepeatAddNow(rc.boss), 130), risk.RepeatCost);
            Assert.AreEqual(rc.Suspicion + risk.RepeatCost + 10, risk.Minimum);
            var result = S2.RingAndResolve(rc);
            Assert.AreEqual(miss ? DealOutcome.Unlevel : DealOutcome.Success, result.outcome);
            Assert.AreEqual(miss ? risk.IfUnlevel : risk.Minimum, result.suspicionAfter);
            Assert.Zero(rc.RiskAtBell.Minimum);
        }

        [Test]
        public void ChangingTheTechniqueRemovesTheWarningWithoutLockingTheBell()
        {
            var rc = Watch();
            Ready(rc, S2.Ice);
            rc.DebugSetSuspicion(95);
            Assert.AreEqual(100, rc.RiskAtBell.Minimum);
            foreach (var size in HudLint.Sizes.Concat(new[] { new[] { 568, 320 }, new[] { 800, 600 } }))
            {
                var bad = HudLint.Look(rc, size, (v, _) => { v.lockLevel = LockOn.Locked; v.lockAt = .7f; },
                    1f, out var hud, out _);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                Assert.True(hud.g.hits.Single(h => h.act == HudAct.Bell).on);
                var text = hud.g.draws.Select(d => d.text).Where(t => t != null).ToArray();
                CollectionAssert.Contains(text, "거래 종");
                CollectionAssert.Contains(text, "95% → 100%");
                CollectionAssert.Contains(text, "의심 100%  ·  적발");
                CollectionAssert.DoesNotContain(text, "맞물렸다!");
                Assert.True(text.Any(t => t.Contains("얼음/열 감시 발동")));
            }
            foreach (var p in rc.layout.Snapshot()) rc.RemoveFromPan(p.uid);
            Assert.False(rc.CanRingBell(out _));
            S2.PlaceEmptyBars(rc);
            Assert.True(rc.CanRingBell(out _));
            Assert.Zero(rc.RiskAtBell.WatchCost);
            Assert.Zero(rc.RiskAtBell.RepeatCost);
            Assert.AreEqual(95, rc.RiskAtBell.Minimum);
            Assert.False(S2.RingAndResolve(rc).busted);
        }

        [TestCase(false, false, false)]
        [TestCase(false, true, false)]
        [TestCase(true, false, false)]
        [TestCase(false, false, true)]
        public void WatchReceiptIsOnlyCelebratedOnALiveSuccess(bool watched, bool miss, bool caught)
        {
            var rc = Watch();
            if (miss) rc.SetSolver(new ScriptedSolver { script = i => 5f });
            if (caught) rc.DebugSetSuspicion(99);
            var result = Resolve(rc, watched ? S2.Ice : S2.Magnet);
            Assert.AreEqual(caught, result.busted);
            Assert.AreEqual(miss ? DealOutcome.Unlevel : DealOutcome.Success, result.outcome);
            int cash = rc.bag.cashG, points = result.payoutG;
            rc.Tick(1.4f);
            foreach (var size in HudLint.Sizes)
            {
                var bad = HudLint.Look(rc, size, (v, _) => v.landed = 1f, 1.5f, out var hud, out _);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                var labels = hud.g.draws.Where(d => d.text != null).Select(d => d.text).ToArray();
                Assert.AreEqual(!watched && !miss && !caught, labels.Contains("얼음/열 감시 회피!"));
                Assert.AreEqual(watched, labels.Any(t => t.Contains("감시 적중")));
            }
            Assert.AreEqual(cash, rc.bag.cashG);
            Assert.AreEqual(points, result.payoutG);
        }

        [Test]
        public void APlannedBurnDoesNotFalselyPredictArrest()
        {
            var rc = Fresh();
            rc.SetJob(JobKind.Arsonist);
            rc.StartRun();
            Resolve(rc, S2.Ice);
            Next(rc);
            S2.ToPlacement(rc);
            rc.bag.items.Clear();
            rc.DebugSetSuspicion(99);
            var cloth = S2.Give(rc, S2.Cloth);
            S2.Place(rc, cloth, "A1");
            S2.Place(rc, S2.GiveBar(rc, S2.Ice), "C1");
            S2.Place(rc, S2.GiveBar(rc), "A3", true);
            Assert.AreEqual(100, rc.RiskAtBell.Minimum);
            Assert.True(rc.TryPlanBurn(cloth.uid, out var why), why);
            Assert.AreEqual(rc.RiskAtBell.RepeatCost, rc.RiskAtBell.Minimum);
            Assert.True(rc.TryPreviewMove(cloth.uid, 0, 1, false, 1, out _, out _));
            Assert.True(rc.BurnPlanned);
            Assert.True(rc.RemoveFromPan(cloth.uid));
            Assert.AreEqual(100, rc.RiskAtBell.Minimum);
        }

        [Test]
        public void LookingAtTheShopDoesNotSpendTheOfferAndAnOldWatchNeedsNoNewResponse()
        {
            var rc = Watch();
            S2.ForfeitDeal(rc);
            Assert.AreEqual(ItemTag.IceHeat, rc.NextTerms.WatchedTag);
            Assert.AreEqual(BossActionKind.None, rc.NextTerms.Action.Kind);
            Assert.True(rc.TryOfferBossAction(6, new BossAction(BossActionKind.ShortenCountdown), out var next));
            rc.Tick(.75f);
            Assert.True(rc.ShopOpen);
            foreach (var size in HudLint.Sizes.Concat(new[] { new[] { 568, 320 }, new[] { 800, 600 } }))
            {
                var bad = HudLint.Look(rc, size, (v, _) => v.touch = true, 2f, out var hud, out _);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                var labels = hud.g.draws.Where(d => d.text != null).Select(d => d.text).ToArray();
                CollectionAssert.Contains(labels, "다음 거래 조건");
                CollectionAssert.Contains(labels, "감시");
                Assert.True(labels.Any(t => t.Contains("얼음/열 사용 시 의심 +10")));
                Assert.True(labels.Any(t => t.Contains("2.7초")));
                Assert.AreEqual(300, rc.CountdownSteps);
                Assert.AreEqual(next, rc.NextTerms);
            }
            Next(rc);
            Assert.AreEqual(next, rc.Terms);
            Assert.AreEqual(270, rc.CountdownSteps);
            S2.ForfeitDeal(rc);
            Assert.AreEqual(ItemTag.IceHeat, rc.NextTerms.WatchedTag);
            Assert.AreEqual(300, rc.NextTerms.Steps);
            Next(rc);
            Assert.AreEqual(ItemTag.IceHeat, rc.Terms.WatchedTag);
            Assert.False(rc.NextTerms.Changed);
        }

        [Test]
        public void DisablingFutureOffersClearsOnlyTheShoppingPreview()
        {
            var rc = Watch();
            S2.ForfeitDeal(rc);
            Assert.True(rc.TryOfferBossAction(6, new BossAction(BossActionKind.LowerStake, 2), out _));
            Assert.AreEqual(80, rc.NextTerms.StakePercent);
            rc.CancelFutureBossOffers();
            Assert.False(rc.NextTerms.Changed);
            Assert.AreEqual(ItemTag.IceHeat, rc.Terms.WatchedTag);
            Next(rc);
            Assert.False(rc.Terms.Changed);
        }
    }
}
