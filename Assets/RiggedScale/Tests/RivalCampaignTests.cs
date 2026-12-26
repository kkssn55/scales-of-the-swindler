using NUnit.Framework;
using RiggedScale.Core;

namespace RiggedScale.Core.Tests
{
    public class RivalCampaignTests
    {
        static RunController Offer(int suspicion = 0, int trace = 0)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules().Quicken(), 20261220, null);
            rc.DuelsEnabled = true;
            rc.StartRun();
            rc.DebugSetSuspicion(suspicion);
            rc.Tick(rc.DealIntroSec);
            rc.bag.Find(5).trace = trace;
            Assert.True(rc.TryPlace(1, 2, 0, false, 1, out _));
            Assert.True(rc.TryPlace(2, 1, 2, true, 1, out _));
            Assert.True(rc.TryPlace(3, 0, 0, false, 1, out _));
            Assert.True(rc.TryPlace(4, 1, 0, false, 1, out _));
            Assert.True(rc.TryPlace(5, 0, 0, false, 1, out _));
            Assert.True(rc.RingBell(out _));
            return rc;
        }

        static void Judge(RunController rc)
        {
            for (int i = 0; i < 500 && rc.State == DealState.Countdown; ++i) rc.Tick(.01f);
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
        }

        [Test]
        public void CampaignSeparatesTheWeightFromTheLie()
        {
            var good = Offer();
            var bad = Offer();
            Assert.True(good.TryDistract());
            Judge(good);
            Judge(bad);
            Assert.False(good.CanRewind);
            Assert.True(bad.CanRewind);
            StringAssert.Contains("시선", ItemText.FailHint(bad));
            int before = bad.bag.cashG;
            Assert.True(good.ConfirmResult());
            Assert.True(bad.ConfirmResult());
            Assert.AreEqual(DealOutcome.Voided, bad.Result.outcome);
            Assert.AreEqual(0, bad.Result.payoutG);
            Assert.AreEqual(0, bad.Result.barsTaken);
            Assert.AreEqual(before, bad.bag.cashG);
            Assert.AreEqual(DealOutcome.Success, good.Result.outcome);
            Assert.AreEqual(0, good.Suspicion);
            Assert.AreEqual(45, bad.Suspicion);
            Assert.True(bad.ClothStripped);
            Assert.False(good.ClothStripped);
            Assert.AreEqual(DealState.Maintenance, bad.State);
            Assert.Greater(bad.MissingNextBars, 0);
        }

        [Test]
        public void UndoBeforeSettlementRestoresTheSameInspectionWithoutDebtOrExtraPayout()
        {
            var rc = Offer();
            int strike = rc.StrikeStep, wallet = rc.bag.cashG;
            Judge(rc);
            Assert.True(rc.CanRewind);
            rc.RequestRewind();
            rc.Tick(.01f);
            rc.Tick(rc.RewindPlaybackSec + .01f);
            Assert.AreEqual(DealState.Placement, rc.State);
            Assert.AreEqual(0, rc.Suspicion);
            Assert.AreEqual(wallet, rc.bag.cashG);
            Assert.AreEqual(0, rc.RewindLeft);
            Assert.False(rc.ClothStripped);
            Assert.True(rc.RingBell(out _));
            Assert.AreEqual(strike, rc.StrikeStep);
            Assert.True(rc.TryDistract());
            Judge(rc);
            Assert.True(rc.ConfirmResult());
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.AreEqual(wallet + rc.Result.payoutG, rc.bag.cashG);
            Assert.AreEqual(0, rc.Suspicion);
        }

        [Test]
        public void ForcedInspectionStillBeatsTheNewMove()
        {
            var expose = Offer(trace: 4);
            Assert.AreEqual(Raid.Tap, expose.Threat);
            Assert.True(expose.TryDistract());
            Judge(expose);
            Assert.True(expose.ClothStripped);
            Assert.AreEqual(0, expose.LiftStep);
            Assert.AreEqual(2, expose.Result.exposedCount);
            var voided = Offer(trace: 5);
            Assert.False(voided.CanDistract);
            Judge(voided);
            Assert.AreEqual(DealOutcome.Voided, voided.Result.outcome);
            Assert.True(voided.CanRewind);
            Assert.False(voided.InFall);
        }

        [Test]
        public void ACommittedBustImmediatelyStartsTheShotAndCannotBeRewound()
        {
            var rc = Offer(70);
            Assert.Less(rc.StrikeStep, Offer().StrikeStep);
            Judge(rc);
            Assert.False(rc.InFall);
            rc.Tick(rc.rules.rewindWindowSec + .01f);
            Assert.AreEqual(DealState.RunOver, rc.State);
            Assert.AreEqual(Fate.Caught, rc.FinalFate);
            Assert.AreEqual(100, rc.Suspicion);
            Assert.True(rc.InFall);
            Assert.AreEqual(Fall.Muzzle, rc.LossKind);
            Assert.False(rc.CanRewind);
        }
    }
}
