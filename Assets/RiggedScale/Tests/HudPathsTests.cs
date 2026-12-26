using NUnit.Framework;
using RiggedScale.Core;
using RiggedScale.Core.Tests;

namespace RiggedScale.Tests
{
    public sealed class HudPathsTests
    {
        static RunController Game(int cycle)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), S2.Rules(), 20261220u, null);
            rc.SetCycle(cycle);
            rc.StartRun();
            return rc;
        }

        [Test]
        public void MapDoesNotOpenOnAnUnsettledTrade()
        {
            var v = new HudView { rc = Game(1) };
            HudCommands.Run(v, new HudHit { act = HudAct.Route });
            Assert.IsFalse(v.route);
            Assert.IsFalse(v.routeSeen);
        }

        [Test]
        public void SixWindowSizesAndPhoneShowOnlyTheRightEnding([Values(false, true)] bool paid)
        {
            var rc = Game(1);
            rc.DebugJumpToAct(4);
            S2.ForfeitToSettlement(rc, paid ? 9999 : 0);
            Assert.AreEqual(paid ? Fate.Paid : Fate.Defaulted, rc.FinalFate);
            Verify(rc);
        }

        [Test]
        public void EarlyCaptureHasNoInventedDeals()
        {
            var rc = Game(1);
            S2.ToPlacement(rc);
            rc.DebugSetSuspicion(99);
            S2.ForfeitDeal(rc);
            Assert.AreEqual(Fate.Caught, rc.FinalFate);
            Verify(rc);
            Assert.AreEqual(DealOutcome.None, rc.PastDeal(2));
        }

        [Test]
        public void NoSecretMapUntilTheLastCard()
        {
            var rc = Game(3);
            rc.bag.items.Clear();
            rc.DebugJumpToAct(4);
            for (int i = 0; i < 3; i++) { S2.ForfeitDeal(rc); Assert.IsTrue(S2.NextWithStock(rc)); }
            S2.ToPlacement(rc);
            S2.Place(rc, S2.Give(rc, Stage2Items.C4), "A3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "B3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "C3");
            Assert.IsTrue(rc.Detonate(out string why), why);
            Assert.AreEqual(Fate.None, rc.FinalFate);
            for (int i = 0; i < 300 && !rc.EndingReached; i++) rc.Tick(.1f);
            Assert.AreEqual(Fate.Free, rc.FinalFate);
            Verify(rc);
        }

        static void Verify(RunController rc)
        {
            var sizes = new System.Collections.Generic.List<int[]>(HudLint.Sizes) { new[] { 844, 390 }, new[] { 390, 244 } };
            foreach (var size in sizes)
            {
                HudLint.Look(rc, size, null, 12f, out var hud, out var v);
                Assert.IsTrue(HudCommands.Run(v, new HudHit { act = HudAct.Route }));
                Assert.IsTrue(v.route && v.routeSeen);
                Assert.AreEqual(rc.FinalFate, v.focusFate);
                Assert.AreEqual(HudAct.CloseRoute, HudCommands.Primary(v));
                int seen = v.meta.seenFates;
                for (int i = 1; i <= 4; i++)
                {
                    hud.Build(v, .016f);
                    var hit = hud.g.hits.Find(h => h.act == HudAct.InspectFate && h.a == i);
                    Assert.IsTrue(hit.on);
                    Assert.IsTrue(HudCommands.Run(v, hit));
                    Assert.AreEqual((Fate)i, v.focusFate);
                    Assert.AreEqual(seen, v.meta.seenFates);
                    hud.Build(v, .016f);
                    Assert.IsFalse(hud.g.hits.Exists(h => h.act == HudAct.SameSeed));
                    Assert.IsTrue(hud.g.hits.Exists(h => h.act == HudAct.NewRun));
                    var lint = HudLint.Check(hud.g, v.w, v.h);
                    Assert.IsEmpty(lint, string.Join(" / ", lint));
                }
                var coins = hud.g.hits.Find(h => h.act == HudAct.CoinBook && h.on);
                Assert.IsTrue(coins.on);
                HudCommands.Run(v, coins);
                hud.Build(v, .016f);
                Assert.IsTrue(v.coinBook && v.route);
                Assert.IsFalse(hud.g.hits.Exists(h => h.act == HudAct.NewRun || h.act == HudAct.InspectFate));
                Assert.AreEqual(HudAct.CloseCoins, HudCommands.Primary(v));
                HudCommands.Run(v, new HudHit { act = HudAct.CloseCoins });
                Assert.IsFalse(v.coinBook);
                Assert.IsTrue(v.route);
                Assert.AreEqual(Fate.Free, v.focusFate);
                Assert.AreEqual(seen, v.meta.seenFates);
                HudCommands.Run(v, new HudHit { act = HudAct.CloseRoute });
                Assert.IsFalse(v.route);
                Assert.IsTrue(v.routeSeen);
            }
        }
    }
}
