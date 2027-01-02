using NUnit.Framework;
using System;

namespace RiggedScale.Core.Tests
{
    public class InspectionLineTests
    {
        static RunController First(uint seed = 20261220)
        {
            var rules = PrototypeContent.Rules().Quicken();
            rules.openInspection = true;
            var game = new RunController(Stage2Items.All(), Stage2Content.Campaign(), rules, seed, null);
            game.DuelsEnabled = true;
            game.StartRun();
            game.Tick(2.1f);
            return game;
        }

        static RunController Begin(TrickKind kind = TrickKind.Gem, int choice = 0, uint seed = 20261220)
        {
            var game = First(seed);
            var table = game.Table;
            Assert.True(table.Say(choice));
            if (kind != TrickKind.None) Assert.True(table.Play(kind));
            Assert.True(game.RingBell(out var reason), reason);
            game.Tick(1.1f);
            Assert.True(table.Running);
            return game;
        }

        static void To(RunController rc, int step)
        {
            for (int i = 0; rc.Table.Running && rc.StepIndex < step && i < 360; i++) rc.Tick(.01f);
        }

        static void Guard(RunController game)
        {
            To(game, 118);
            Assert.True(game.TryDistract());
            Assert.True(game.Table.Protect());
            Assert.False(game.Table.Protect());
            To(game, 200);
        }

        [TestCase(0,90,InspectionStamp.Pass)]
        [TestCase(59,90,InspectionStamp.Pass)]
        [TestCase(60,90,InspectionStamp.Watch)]
        [TestCase(89,90,InspectionStamp.Watch)]
        [TestCase(90,90,InspectionStamp.Expose)]
        [TestCase(100,90,InspectionStamp.Expose)]
        public void InspectionUsesOneInclusiveLine(int value, int line, InspectionStamp expected) =>
            Assert.AreEqual(expected, CounterTable.Rate(value,line));

        [Test]
        public void FirstOfferLeavesTheDecisionAndTheLast600gWithThePlayer()
        {
            var r = First();
            var t = r.Table;
            Assert.AreEqual(2, r.VisibleBars);
            Assert.AreEqual(1.4f, r.PreviewNow.startKg,.001f);
            Assert.AreEqual(30, t.Now);
            Assert.AreEqual(220, t.Goal);
            Assert.False(r.RingBell(out _));
            var offer = t.Check(0);
            Assert.AreEqual(-25, offer.Delta);
            Assert.AreEqual(30, t.Now);
            Assert.True(t.Say(0));
            Assert.False(t.Say(1));
            Assert.AreEqual(5, t.Now);
            Assert.AreEqual(15,t.Price(TrickKind.Gem));
            Assert.True(t.Play(TrickKind.Gem));
            Assert.False(t.Play(TrickKind.Cloth));
            Assert.AreEqual(2f, r.PreviewNow.startKg,.001f);
            Assert.AreEqual(20,t.Now);
            r.Tick(100);
            Assert.AreEqual(DealState.Placement, r.State);
            Assert.AreEqual(0,t.Checkup.Age);
        }

        [Test]
        public void StockCanBeEditedButTheSpokenCountIsBinding()
        {
            var r = First();
            Assert.True(r.Table.Say(0));
            Assert.True(r.RemoveFromPan(1));
            Assert.AreEqual(30,r.Table.Claim.Goods);
            Assert.False(r.RingBell(out _));
            Assert.True(r.TryPlace(1,2,0,false,1,out _));
            Assert.AreEqual(-5,r.Table.Claim.Goods);
        }

        [Test]
        public void ARealStopPaysTheDisplayedQuoteExactlyOnceAndActuallyReducesDebt()
        {
            var r = Begin();
            var t = r.Table;
            Assert.False(t.Stop());
            Guard(r);
            Assert.AreEqual(20,t.Now);
            int gold = t.Value;
            Assert.Greater(gold,t.Goal);
            Assert.True(t.Stop());
            Assert.False(t.Stop());
            Assert.AreEqual(DealOutcome.Success,r.Result.outcome);
            Assert.AreEqual(gold,r.Result.payoutG);
            Assert.AreEqual(300 + gold - 30,r.bag.cashG);
            Assert.AreEqual(970,r.DebtG);
            Assert.True(r.TryGetBossState(out var ledger));
            Assert.AreEqual(-30,ledger.DebtDeltaLast);
            Assert.AreEqual(-10,ledger.SuspicionDeltaLast);
            Assert.AreEqual(20,r.Suspicion);
            Assert.AreEqual(330,r.NextPromisedGold);
            r.Tick(60);
            Assert.AreEqual(DealState.CollapseJudge,r.State);
            Assert.AreEqual(gold,t.Value);
            Assert.True(r.ConfirmResult());
            Assert.AreEqual(DealState.Maintenance,r.State);
            Assert.AreEqual(970,r.DebtG);
        }

        [Test]
        public void CardTimingChangesTheActualMomentAndAngle()
        {
            var early = Begin();
            var late = Begin(TrickKind.None);
            Assert.True(late.Table.OpeningSupport);
            To(early,90);
            To(late,90);
            Assert.False(late.Table.OpeningSupport);
            Assert.Greater(Math.Abs(early.CurrentThetaDeg-late.CurrentThetaDeg),1f);
            Assert.True(late.Table.Play(TrickKind.Gem));
            Assert.AreEqual(90,late.Table.CardStep);
            Assert.Zero(late.Table.Checkup.Age);
            Assert.Greater(early.Table.Checkup.Age,late.Table.Checkup.Age);
            To(late,110);
            To(early,110);
            Assert.Greater(Math.Abs(early.CurrentThetaDeg-late.CurrentThetaDeg),2f);
            Assert.AreNotEqual(early.Table.Value,late.Table.Value);
        }

        [Test]
        public void WaitingOutTheClockCannotWinAndNeverCountsAsExposureBelowLine()
        {
            var r=Begin();
            Guard(r);
            To(r,300);
            Assert.AreEqual(StopReason.Timeout,r.Table.Reason);
            Assert.AreEqual(0,r.Result.payoutG);
            Assert.False(r.Result.busted);
            Assert.True(r.CanRewind);
            r.Tick(20f);
            Assert.False(r.Result.committed);
            Assert.True(r.CanRewind);
            r.RequestRewind();
            r.Tick(.01f); r.Tick(1);
            Assert.AreEqual(DealState.Placement,r.State);
            Assert.False(r.Table.Checkup.Active);
            Assert.AreEqual(-1,r.Table.Choice);
            Assert.AreEqual(TrickKind.None,r.Table.Card.Kind);
            Assert.AreEqual(30,r.Table.Now);
            Assert.AreEqual(300,r.bag.cashG);
            Assert.AreEqual(1000,r.DebtG);
        }

        [TestCase(1u)]
        [TestCase(273u)]
        [TestCase(9001u)]
        public void LensReachesTheLineAfterWarningAndARejectedPleaEndsTheRun(uint seed)
        {
            var r=Begin(TrickKind.Gem,0,seed);
            var t=r.Table;
            Assert.True(r.TryDistract());
            To(r,45);
            Assert.False(t.Checkup.Warning);
            To(r,46);
            Assert.True(t.Checkup.Warning);
            To(r,140);
            Assert.AreEqual(20,t.Now);
            Assert.False(t.Asking);
            r.Tick(.01f);
            Assert.AreEqual(141,r.StepIndex);
            Assert.AreEqual(70,t.Checkup.Added);
            Assert.True(t.Asking);
            Assert.AreEqual(t.Line,t.Now);
            Assert.False(t.Protect());
            Assert.IsNull(r.Result);
            Assert.True(t.Say(t.Check(0).LastChance ? 1 : 0));
            Assert.True(t.Spent);
            Assert.True(t.Rejected);
            Assert.AreEqual(StopReason.Found,t.Reason);
            Assert.GreaterOrEqual(t.Now,t.Line);
            Assert.True(r.Result.busted);
            Assert.AreEqual(t.Now,r.Suspicion);
            Assert.AreEqual(0,r.Result.payoutG);
            r.Tick(12f);
            Assert.AreEqual(DealState.CollapseJudge, r.State);
            Assert.True(r.ConfirmResult());
            Assert.AreEqual(Fate.Caught,r.FinalFate);

        }

        [TestCase(TrickKind.Gem,140,25)]
        [TestCase(TrickKind.Lead,120,0)]
        [TestCase(TrickKind.Hollow,105,15)]
        [TestCase(TrickKind.Magnet,160,10)]
        [TestCase(TrickKind.Cloth,105,0)]
        public void LastSafeSampleCanProtectOnlyOnce(TrickKind kind,int contact,int fee)
        {
            var r=Begin(kind);
            var t=r.Table;
            Assert.False(t.Protect());
            Assert.True(r.TryDistract());
            To(r,contact);
            int before=t.Peak, risk=t.Now;
            Assert.True(t.Protect());
            Assert.False(t.Protect());
            Assert.AreEqual(before-fee,t.Peak);
            To(r,285);
            Assert.Zero(t.Checkup.Strikes);
            Assert.AreEqual(risk,t.Now);
            Assert.False(t.Asking);
        }
        [TestCase("moneylender","이자")]
        [TestCase("appraiser","순도")]
        [TestCase("captain","항구")]
        [TestCase("zealot","헌금")]
        [TestCase("devil","영혼")]
        public void OnlyEvidenceMovesTrust(string id,string word)
        {
            string line = "상속받은 금괴 2개. " + word + " 얘기요.";
            var good = CounterClaim.Read(id,Provenance.Inherited,2,line);
            var longOne = CounterClaim.Read(id,Provenance.Inherited,2,line+" 믿어 주십시오.");
            Assert.AreEqual(-20,good.Weakness);
            Assert.AreEqual(-5,good.Story);
            Assert.AreEqual(-5,good.Goods);
            Assert.True(good.Persuaded);
            Assert.AreEqual(good.Delta,longOne.Delta);
            Assert.Greater(CounterClaim.Read(id,Provenance.Bought,2,line).Delta,0);
            Assert.Greater(CounterClaim.Read(id,Provenance.Inherited,3,line).Delta,0);
            Assert.Greater(CounterClaim.Read(id,Provenance.Inherited,2,line.Replace(word,"돈")).Delta,0);
            Assert.AreEqual(0,CounterClaim.Read(id,Provenance.Inherited,2,"").Delta);
        }

        [Test]
        public void YellowTightensOnlyTheNextContractAndSurvivesResume()
        {
            var r=Begin(TrickKind.Gem,2);
            Guard(r);
            Assert.AreEqual(60,r.Table.Now);
            Assert.True(r.Table.Stop());
            Assert.AreEqual(InspectionStamp.Watch, r.Table.Stamp);
            Assert.False(r.Result.busted);
            Assert.Greater(r.Result.payoutG,220);
            Assert.True(r.ConfirmResult());
            Assert.True(r.TryPickLoot(0,out _));
            for (int i=0;i<3;i++) Assert.True(r.TryBuy(PrototypeContent.FakeGold,out _));
            Assert.True(r.NextDeal());
            Assert.AreEqual(90,r.Table.Line);
            Assert.AreEqual(20,r.Table.HandCost);
            var save=r.SaveDeal();
            Assert.IsNotEmpty(save);
            var loaded=RunController.ResumeDeal(save,Stage2Items.All(),Stage2Content.Campaign(),r.rules,null,1,false);
            Assert.NotNull(loaded);
            Assert.AreEqual(90,loaded.Table.Line);
            Assert.AreEqual(20,loaded.Table.HandCost);
            Assert.AreEqual(Provenance.Inherited,loaded.Table.Earlier);
            Assert.AreEqual(r.DebtG,loaded.DebtG);
            Assert.AreEqual(60,loaded.Table.Now);
        }
    }
}
