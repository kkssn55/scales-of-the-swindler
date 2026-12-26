using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    public class LedgerTests
    {
        static RunController Read(string text, RunRules rules = null, int cycle = 3, bool jobs = true)
        {
            return RunController.ResumeDeal(text, Stage2Items.All(), Stage2Content.Campaign(),
                rules ?? S2.Rules(), null, cycle, jobs);
        }

        [Test]
        public void OnlyTheNextIntroCanBeSaved()
        {
            var rc = S2.FullCampaign();
            Assert.AreEqual("", rc.SaveDeal());
            S2.ToMaintenance(rc);
            Assert.IsTrue(rc.TryBuy(S2.FakeGold, out _));
            Assert.AreEqual("", rc.SaveDeal());
            Assert.IsTrue(rc.NextDeal());
            string snapshot = rc.SaveDeal();
            var resumed = Read(snapshot);
            Assert.IsNotNull(resumed);
            Assert.AreEqual(DealOutcome.Forfeit, resumed.PastDeal(1));
            Assert.AreEqual(DealOutcome.None, resumed.PastDeal(2));
            Assert.AreEqual(snapshot, resumed.SaveDeal());
            S2.ToPlacement(resumed);
            Assert.AreEqual("", resumed.SaveDeal());
        }

        [Test]
        public void TruncatedOrDamagedLocalDataNeverBecomesADeal()
        {
            var rc = S2.FullCampaign();
            S2.ToMaintenance(rc);
            Assert.IsTrue(rc.TryBuy(S2.FakeGold, out _));
            rc.NextDeal();
            string good = rc.SaveDeal();
            Assert.IsNotEmpty(good);
            foreach (string bad in new[] { null, "", "RS1.", "RS1.00000000.AAAAAAA!", "RS1.00000001.AA==",
                good.Substring(0, good.Length - 4), good + "A", good.Substring(0, 28) + "!" + good.Substring(29),
                "RS2" + good.Substring(3), new string('x', 20000) })
                Assert.IsNull(Read(bad));
            Assert.IsNotNull(Read(good));
        }

        [Test]
        public void CoreItemsAndTheNextIDSurviveAVisitToTheShop()
        {
            var rc = S2.FullCampaign(77);
            S2.ToMaintenance(rc);
            Assert.IsTrue(rc.TryBuy(S2.FakeGold, out _));
            var first = rc.bag.items.Find(i => i.data.id == PrototypeContent.FakeGold);
            var lead = rc.bag.items.Find(i => i.data.id == PrototypeContent.Lead);
            Assert.IsTrue(rc.TryCombine(first.uid, lead.uid, out var why), why);
            first.trace = 1;
            first.polished = true;
            first.core.durability = 1;
            int removed = rc.bag.Add(rc.FindDef(PrototypeContent.Lead)).uid;
            rc.bag.items.RemoveAt(rc.bag.items.Count - 1);
            Assert.IsTrue(rc.NextDeal());
            var resumed = Read(rc.SaveDeal());
            Assert.IsNotNull(resumed);
            var bar = resumed.bag.Find(first.uid);
            Assert.IsTrue(bar.polished);
            Assert.AreEqual(1, bar.trace);
            Assert.AreEqual(lead.uid, bar.core.uid);
            Assert.AreEqual(1, bar.core.durability);
            Assert.AreEqual(removed + 1, resumed.bag.Add(resumed.FindDef(PrototypeContent.Lead)).uid);
        }

        [Test]
        public void DemoAndLockedProfilesCannotResumeAFullCampaign()
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), S2.Rules(), 90u, null);
            rc.SetCycle(2);
            rc.SetJob(JobKind.Watchmaker);
            rc.StartRun();
            S2.ToMaintenance(rc);
            Assert.IsTrue(rc.TryBuy(S2.FakeGold, out _));
            rc.NextDeal();
            string save = rc.SaveDeal();
            Assert.IsNotNull(Read(save));
            Assert.IsNull(Read(save, DemoContent.Rules()));
            Assert.IsNull(Read(save, S2.Rules(), 1));
            Assert.IsNull(Read(save, S2.Rules(), 2, false));
            var demo = new RunController(DemoContent.Items(), DemoContent.Campaign(), DemoContent.Rules(), 90u, null);
            demo.StartRun();
            S2.ToMaintenance(demo);
            Assert.IsTrue(demo.TryBuy(S2.FakeGold, out _));
            demo.NextDeal();
            Assert.IsNull(Read(demo.SaveDeal()));
            Assert.IsNotNull(RunController.ResumeDeal(demo.SaveDeal(), DemoContent.Items(), DemoContent.Campaign(),
                DemoContent.Rules(), null, 1, false));
        }

        [Test]
        public void RecordingOutcomesDoesNotGrantCyclesOrCountOneTwice()
        {
            var m = new MetaProgress();
            Assert.IsFalse(m.NoteFate(Fate.None));
            foreach (Fate fate in new[] { Fate.Caught, Fate.Paid, Fate.Free, Fate.Defaulted })
            {
                Assert.IsTrue(m.NoteFate(fate));
                Assert.IsFalse(m.NoteFate(fate));
                m = MetaProgress.FromText(m.ToText());
            }
            Assert.AreEqual(15, m.seenFates);
            Assert.AreEqual(1, m.HighestCycle);
            Assert.AreEqual(0, m.clears);
            Assert.AreEqual(9, MetaProgress.FromText("1,1,1,4,0,1,350").seenFates);
        }

        [Test]
        public void DebtDefaultIsDifferentFromDetection()
        {
            var debt = S2.FullCampaign();
            for (int i = 0; i < debt.rules.overdueRunOverAt; i++)
            {
                if (i > 0) S2.NextAct(debt);
                Assert.AreEqual(Fate.None, debt.FinalFate);
                S2.ForfeitToSettlement(debt, 0);
            }
            Assert.AreEqual(Fate.Defaulted, debt.FinalFate);
            var caught = S2.FullCampaign();
            S2.ToPlacement(caught);
            caught.DebugSetSuspicion(99);
            Assert.IsTrue(caught.Forfeit());
            Assert.IsTrue(caught.ConfirmResult());
            Assert.AreEqual(Fate.Caught, caught.FinalFate);
        }
    }
}
