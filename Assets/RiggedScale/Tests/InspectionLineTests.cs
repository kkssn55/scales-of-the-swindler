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

        static RunController Begin(Animal kind = Animal.Frog, int choice = 0, uint seed = 20261220)
        {
            var game = First(seed);
            var table = game.Table;
            Assert.True(table.Say(choice));
            if (kind != Animal.None) Assert.True(table.Play(kind));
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
            Assert.True(game.Table.Respond(Mask.Cough));
            To(game, 174);
            Assert.True(game.Table.Respond(Mask.Lid));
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
            Assert.AreEqual(15,t.Price(Animal.Frog));
            Assert.True(t.Play(Animal.Frog));
            Assert.False(t.Play(Animal.Bird));
            Assert.AreEqual(2f, r.PreviewNow.startKg,.001f);
            Assert.AreEqual(20,t.Now);
            r.Tick(100);
            Assert.AreEqual(DealState.Placement, r.State);
            Assert.AreEqual(0,t.Noise.Level);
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
            Assert.AreEqual(25,t.Now);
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
            Assert.AreEqual(-5,ledger.SuspicionDeltaLast);
            Assert.AreEqual(25,r.Suspicion);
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
            var late = Begin(Animal.None);
            To(early,20);
            To(late,20);
            Assert.Greater(Math.Abs(early.CurrentThetaDeg-late.CurrentThetaDeg),2f);
            Assert.True(late.Table.Play(Animal.Frog));
            Assert.AreEqual(20,late.Table.CardStep);
            Assert.AreEqual(0,late.Table.Noise.Level);
            Assert.Greater(early.Table.Noise.Level,late.Table.Noise.Level);
            To(late,50);
            To(early,50);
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
            Assert.AreEqual(0,r.Table.Noise.Level);
            Assert.AreEqual(-1,r.Table.Choice);
            Assert.AreEqual(Animal.None,r.Table.Card.Kind);
            Assert.AreEqual(30,r.Table.Now);
            Assert.AreEqual(300,r.bag.cashG);
            Assert.AreEqual(1000,r.DebtG);
        }

        [TestCase(Animal.Frog, 179, 5)]
        [TestCase(Animal.Rat, 228, 4)]
        [TestCase(Animal.Bird, 148, 8)]
        public void WarningPrecedesSoundAndAnUnansweredEscapeFillsTheLine(Animal species, int escape, int charge)
        {
            foreach (uint seed in new uint[]{ 1, 7, 991, 3214567 })
            {
                var r = Begin(species,0,seed);
                var t = r.Table;
                var n = t.Noise;
                To(r,40);
                Assert.AreEqual(0,n.Added);
                To(r,70);
                Assert.True(n.Warned);
                Assert.AreEqual(0,n.Added);
                To(r,140);
                Assert.AreEqual(charge*n.Sounds,n.Added);
                Assert.Greater(n.SoundStep,n.WarningStep+35);
                To(r,300);
                Assert.AreEqual(escape,r.StepIndex);
                Assert.True(n.Escaped);
                Assert.True(t.Asking);
                Assert.AreEqual(90,t.Now);
                Assert.IsNull(r.Result);
                Assert.True(t.Say(t.Check(0).LastChance ? 1 : 0));
                Assert.True(t.Spent);
                Assert.True(t.Rejected);
                Assert.AreEqual(StopReason.Escape,t.Reason);
                Assert.GreaterOrEqual(t.Now,t.Line);
                Assert.True(r.Result.busted);
                Assert.AreEqual(t.Now,r.Suspicion);
                Assert.AreEqual(0,r.Result.payoutG);
                r.Tick(12f);
                Assert.AreEqual(DealState.CollapseJudge, r.State);
                Assert.True(r.ConfirmResult());
                Assert.AreEqual(Fate.Caught,r.FinalFate);
            }
        }

        [TestCase(Mask.Cough,40)]
        [TestCase(Mask.Lid,50)]
        [TestCase(Mask.Chime,30)]
        public void TimedResponsesBuySpaceOnce(Mask response, int expected)
        {
            var r=Begin();
            var t=r.Table;
            Assert.False(t.Respond(response));
            To(r,100);
            int before = t.Noise.Level;
            Assert.True(t.Respond(response));
            Assert.AreEqual(before-expected,t.Noise.Level);
            Assert.False(t.Respond(response));
            int rate = t.Noise.Rate;
            Assert.AreEqual(response == Mask.Lid ? 28 : 56,rate);
            To(r,180);
            Assert.False(t.Noise.Escaped);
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
            var r=Begin(Animal.Frog,2);
            Guard(r);
            Assert.AreEqual(65,r.Table.Now);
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
            Assert.AreEqual(65,loaded.Table.Now);
        }
    }
}
