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

        static void ReturnToPan(RunController rc)
        {
            Assert.True(rc.RingBell(out var why), why);
            rc.RequestRewind();
            S2.TickUntil(rc, () => rc.State == DealState.Placement, 3f);
            rc.Tick(.9f);
        }

        [TestCase(25, 85)]
        [TestCase(48, 100)]
        public void DevilRewindCanTurnALevelPanIntoCertainArrest(int start, int expected)
        {
            var rc = Fresh();
            rc.DebugJumpToAct(4);
            Resolve(rc, S2.Ice);
            Next(rc);
            Ready(rc, S2.Ice);
            rc.DebugSetSuspicion(start);
            Assert.AreEqual(45, rc.RiskAtBell.RepeatCost);
            Assert.AreEqual(start + 45, rc.RiskAtBell.Minimum);
            ReturnToPan(rc);
            Assert.AreEqual(start, rc.Suspicion, "Rewind cost must not be booked before the verdict.");
            Assert.AreEqual(expected, rc.RiskAtBell.Minimum);
            Assert.AreEqual(100, rc.RiskAtBell.IfUnlevel);
            foreach (var size in HudLint.Sizes.Concat(new[] { new[] { 568, 320 }, new[] { 800, 600 } }))
            {
                var bad = HudLint.Look(rc, size, (v, _) => v.lockLevel = LockOn.Locked, 1f, out var hud, out _);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                Assert.True(hud.g.hits.Single(h => h.act == HudAct.Bell).on);
                var text = hud.g.draws.Select(d => d.text).Where(t => t != null).ToArray();
                CollectionAssert.Contains(text, "되감기 사용   ·   의심 +15");
                Assert.False(text.Any(t => t.Contains("되감기를 쓰면")));
                Assert.AreEqual(expected == 100, text.Contains("의심 100%  ·  적발"));
                Assert.AreEqual(expected < 100, text.Contains("기울기 실패 시 적발"));
            }
            var r = S2.RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(60, r.suspicionAdded);
            Assert.AreEqual(expected, r.suspicionAfter);
            Assert.AreEqual(expected == 100, r.busted);
        }

        [TestCase(true, false, 70)]
        [TestCase(false, true, 72)]
        [TestCase(false, false, 60)]
        public void TwoRewindsChargeOnceWithAWatchOrPressure(bool watch, bool pressure, int cost)
        {
            var rc = Fresh();
            rc.rules.rewindsPerRound = 2;
            rc.DebugJumpToAct(4);
            Resolve(rc, S2.Ice);
            if (watch || pressure)
                Assert.True(rc.TryOfferBossAction(17, new BossAction(watch ? BossActionKind.WatchTag
                    : BossActionKind.SuspicionPressure), out _));
            Next(rc);
            Ready(rc, S2.Ice);
            rc.DebugSetSuspicion(0);
            Assert.AreEqual(2, rc.RewindLeft);
            Assert.AreEqual(pressure ? 18 : 15, ItemText.NextRewindCost(rc));
            for (int i = 1; i >= 0; i--)
            {
                ReturnToPan(rc);
                Assert.AreEqual(i, rc.RewindLeft);
                Assert.Zero(ItemText.NextRewindCost(rc));
                Assert.AreEqual(pressure ? 18 : 15, rc.RiskAtBell.RewindCost);
                Assert.AreEqual(cost, rc.RiskAtBell.Minimum);
                Assert.AreEqual(watch ? 10 : 0, rc.RiskAtBell.WatchCost);
            }
            Assert.AreEqual(pressure ? 27 : 23, ItemText.ForfeitCost(rc));
            Assert.AreEqual(cost, S2.RingAndResolve(rc).suspicionAdded);
        }

        [Test]
        public void FailureRewindExplainsTheChargeEvenWithoutARepeatedTrick()
        {
            var rc = Fresh();
            rc.DebugJumpToAct(4);
            rc.SetSolver(new ScriptedSolver { script = _ => 5f });
            Ready(rc, null);
            rc.DebugSetSuspicion(10);
            Assert.Zero(rc.RiskAtBell.RepeatCost);
            int onFailure = rc.RiskAtBell.IfUnlevel;
            Assert.True(rc.RingBell(out var why), why);
            S2.TickUntil(rc, () => rc.Phase == CountdownPhase.Running);
            foreach (var size in HudLint.Sizes)
            {
                Assert.IsEmpty(HudLint.Look(rc, size, null, 1f, out var hud, out _));
                Assert.True(hud.g.draws.Any(d => d.text == "남은 1번  ·  의심 +15"));
            }
            S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.True(rc.CanRewind);
            rc.Tick(.6f);
            foreach (var size in HudLint.Sizes)
            {
                Assert.IsEmpty(HudLint.Look(rc, size, null, 1f, out var hud, out _));
                Assert.True(hud.g.draws.Any(d => d.text != null && d.text.Contains("되감으면 의심")));
            }
            rc.RequestRewind();
            S2.TickUntil(rc, () => rc.State == DealState.Placement);
            Assert.AreEqual(25, rc.RiskAtBell.Minimum);
            Assert.AreEqual(onFailure + 15, rc.RiskAtBell.IfUnlevel);
            Assert.AreEqual(10, rc.Suspicion);
            var result = S2.RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Unlevel, result.outcome);
            Assert.AreEqual(onFailure + 15, result.suspicionAfter);
        }

        [Test]
        public void CombinedCostRoundsOnceAndAnOrdinaryBossDoesNotChargeForRewind()
        {
            var rc = Fresh();
            Ready(rc, null);
            ReturnToPan(rc);
            Assert.Zero(rc.RiskAtBell.RewindCost);
            Assert.Zero(rc.RiskAtBell.Minimum);

            rc = Fresh();
            rc.DebugJumpToAct(4);
            Resolve(rc, S2.Ice);
            Next(rc);
            Ready(rc, S2.Ice);
            rc.boss.lv1SuspicionAdd = rc.boss.rewindAdd = 1;
            rc.DebugSetSuspicion(0);
            ReturnToPan(rc);
            Assert.AreEqual(2, rc.RiskAtBell.RepeatCost);
            Assert.AreEqual(1, rc.RiskAtBell.RewindCost);
            Assert.AreEqual(3, rc.RiskAtBell.Minimum);
            Assert.AreEqual(3, S2.RingAndResolve(rc).suspicionAdded);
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

#if RIGGEDSCALE_COMON
        [TestCase(true)]
        [TestCase(false)]
        public void LastReceiptDistinguishesAnAppliedWatchFromMerelyHavingOne(bool watched)
        {
            var rc = Watch();
            rc.DebugSetSuspicion(99);
            if (!watched) rc.SetSolver(new ScriptedSolver { script = i => 5f });
            var result = Resolve(rc, watched ? S2.Ice : S2.Magnet);
            Assert.True(result.busted);
            S2.TickUntil(rc, () => rc.State == DealState.RunOver && !rc.InFall, 10);
            foreach (var size in HudLint.Sizes)
            {
                var bad = HudLint.Look(rc, size, null, 2, out var hud, out _);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                var labels = hud.g.draws.Where(d => d.text != null).Select(d => d.text).ToArray();
                Assert.AreEqual(watched, labels.Any(t => t.Contains("온도 조작 감시 +10 포함")));
                Assert.True(labels.Any(t => t.Contains("의심 100%")));
            }
        }
#endif

        [Test]
        public void LastUseHookWarnsBeforeRingingAndClearsWhenLifted()
        {
            var rc = Fresh();
            rc.DebugJumpToAct(4);
            Ready(rc,null);
            rc.DebugSetSuspicion(73);
            var hook = S2.Give(rc,Stage2Items.UnderWeight);
            hook.durability = 1;
            S2.Place(rc,hook,"C2");
            foreach (var size in HudLint.Sizes.Concat(new[] { new[] { 568,320 },new[] { 800,600 } }))
            {
                var bad = HudLint.Look(rc,size,(v,_) => { v.lockLevel=LockOn.Locked; v.lockAt=.7f; },
                    2f,out var hud,out _);
                Assert.IsEmpty(bad,string.Join("\n",bad));
                Assert.True(hud.g.hits.Single(h => h.act==HudAct.Bell).on);
                var labels = hud.g.draws.Select(d => d.text).ToArray();
                CollectionAssert.Contains(labels,"73% → 100%");
                CollectionAssert.Contains(labels,"밑걸이 추 파손   ·   의심 +60");
                CollectionAssert.Contains(labels,"파손 시 적발");
                CollectionAssert.DoesNotContain(labels,"맞물렸다!");
            }
            Assert.AreEqual(73,rc.Suspicion);
            Assert.AreEqual(1,hook.durability);
            Assert.AreEqual(60,rc.RiskAtBell.BreakCost);
            Assert.AreEqual(73,rc.RiskAtBell.Minimum,"A cancelled or voided deal need not wear down the hook.");
            Assert.True(rc.RemoveFromPan(hook.uid));
            Assert.AreEqual(73,rc.RiskAtBell.IfWeighed);
            HudLint.Look(rc,new[] {960,540},null,2f,out var clean,out _);
            Assert.False(clean.g.draws.Any(d => d.text?.Contains("파손") == true));
            S2.Place(rc,hook,"C2");
            var result = S2.RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success,result.outcome);
            Assert.AreEqual(60,result.suspicionAdded);
            Assert.True(result.busted);
            Assert.AreEqual(1,result.brokenCount);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AHandedOverBarDoesNotBreakButAFailedOneWearsOnce(bool miss)
        {
            var rc = Fresh();
            Ready(rc,S2.Ice);
            var bar = rc.bag.items.Single(it => it.IsFilled);
            bar.durability = bar.core.durability = 1;
            if (miss) rc.SetSolver(new ScriptedSolver { script = i => 5f });
            var risk = rc.RiskAtBell;
            Assert.Zero(risk.BreakCost);
            Assert.Zero(risk.IfWeighed);
            Assert.GreaterOrEqual(risk.IfUnlevel,rc.boss.breakAdd);
            var r = S2.RingAndResolve(rc);
            Assert.AreEqual(miss ? 1 : 0,r.brokenCount);
            Assert.AreEqual(miss ? risk.IfUnlevel : risk.IfWeighed,r.suspicionAfter);
        }

        [Test]
        public void BreakageSharesRoundingWithTheRepeatCharge()
        {
            var rc = Fresh();
            rc.DebugJumpToAct(4);
            Resolve(rc,S2.Ice);
            Next(rc);
            Ready(rc,S2.Ice);
            rc.boss.lv1SuspicionAdd = rc.boss.breakAdd = 1;
            rc.DebugSetSuspicion(0);
            var hook = S2.Give(rc,Stage2Items.UnderWeight);
            hook.durability = 1;
            S2.Place(rc,hook,"C2");
            var risk = rc.RiskAtBell;
            Assert.AreEqual(2,risk.RepeatCost);
            Assert.AreEqual(1,risk.BreakCost);
            Assert.AreEqual(3,risk.IfWeighed);
            Assert.AreEqual(3,S2.RingAndResolve(rc).suspicionAdded);
        }

        [Test]
        public void WearDoesNotMultiplyTheWatchOrSurviveARepair()
        {
            var rc = Watch();
            Resolve(rc,S2.Ice);
            Assert.True(rc.TryOfferBossAction(6,new BossAction(BossActionKind.SuspicionPressure),out _));
            Next(rc);
            Ready(rc,S2.Ice);
            var hook = S2.Give(rc,Stage2Items.UnderWeight);
            hook.durability = 1;
            S2.Place(rc,hook,"A2");
            rc.DebugSetSuspicion(0);
            var risk = rc.RiskAtBell;
            Assert.AreEqual(10,risk.WatchCost);
            Assert.AreEqual(52,risk.BreakCost);
            Assert.AreEqual(risk.Minimum + 52,risk.IfWeighed);
            Assert.True(rc.RemoveFromPan(hook.uid));
            hook.Repair();
            S2.Place(rc,hook,"A2");
            Assert.Zero(rc.RiskAtBell.BreakCost);
            Assert.AreEqual(risk.Minimum,rc.RiskAtBell.IfWeighed);
            Assert.AreEqual(10,rc.RiskAtBell.WatchCost);
        }

        [Test]
        public void WearPreviewCountsEachPropOnceAndSkipsCashAndCompressedGold()
        {
            var rc = Fresh();
            Ready(rc,null);
            var gold = rc.bag.Add(Bag.CompressedGoldDef);
            gold.durability = 1;
            S2.Place(rc,gold,"A1");
            Assert.Zero(rc.RiskAtBell.BreakCost);
            Assert.True(rc.RemoveFromPan(gold.uid));
            rc.bag.cashG = 500;
            Assert.True(rc.TryPlace(Bag.CashUid(0),0,0,false,1,out _));
            Assert.Zero(rc.RiskAtBell.FragileCount);
            var hook = S2.Give(rc,Stage2Items.UnderWeight);
            var lead = S2.Give(rc,S2.Lead);
            hook.durability = lead.durability = 1;
            S2.Place(rc,hook,"C2");
            S2.Place(rc,lead,"A2");
            Assert.AreEqual(2,rc.RiskAtBell.FragileCount);
            Assert.AreEqual(2*rc.boss.breakAdd,rc.RiskAtBell.BreakCost);
            Assert.AreEqual(2,S2.RingAndResolve(rc).brokenCount);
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
            cloth.durability = 1;
            S2.Place(rc, cloth, "A1");
            S2.Place(rc, S2.GiveBar(rc, S2.Ice), "C1");
            S2.Place(rc, S2.GiveBar(rc), "A3", true);
            Assert.AreEqual(100, rc.RiskAtBell.Minimum);
            Assert.Greater(rc.RiskAtBell.BreakCost,0);
            Assert.True(rc.TryPlanBurn(cloth.uid, out var why), why);
            Assert.Zero(rc.RiskAtBell.BreakCost);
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
