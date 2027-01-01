using System.Linq;
using NUnit.Framework;
using RiggedScale.Tests;

namespace RiggedScale.Core.Tests
{
    public class PanLoadTests
    {
        static RunController Table(int iceColumn = 1, bool cover = true)
        {
            var r = S2.FullCampaign(20261220u);
            S2.ToPlacement(r);
            r.Tick(.6f);
            void Put(int id, int col, int row = 0, bool turned = false) =>
                Assert.IsTrue(r.TryPlace(id, col, row, turned, 1, out var why), why);
            Put(1, 2);
            Put(2, 1, 2, true);
            Put(3, 1 - iceColumn);
            Put(6, iceColumn);
            if (cover) Put(5, 0);
            return r;
        }

        static string Desk(RunController r, DragSession d = null)
        {
            string text = null;
            foreach (var size in HudLint.Sizes.Concat(new[] { new[] {844,390}, new[] {667,375} }))
            {
                var errors = HudLint.Look(r, size, (v,h) => { v.drag = d; v.touch = size[0] < 960; },
                    4f, out var hud, out _);
                Assert.IsEmpty(errors, string.Join("\n", errors));
                text = string.Join("/", hud.g.draws.Where(x => x.kind == HudKind.Text).Select(x => x.text));
            }
            return text;
        }

        [TestCase(0, "A1")]
        [TestCase(1, "B1")]
        public void ShowNetLoadAndOnlySuggestAReplacementThePlayerCanMake(int col, string cell)
        {
            var r = Table(col);
            var start = r.layout.placed.ToArray();
            float t = r.StateTime;
            Assert.AreEqual(2f, r.PreviewNow.startKg, 1e-5f);
            Assert.AreEqual(1.892f, r.PreviewNow.finalKg, 1e-5f);
            Assert.Greater(r.PreviewNow.theta30, r.ToleranceDeg);
            var text = Desk(r);
            StringAssert.Contains("1.89kg", text);
            StringAssert.Contains(cell + " 얼음을 납으로", text);
            StringAssert.Contains(cell + " 수정", text);
            StringAssert.DoesNotContain("무게를 바깥쪽으로", text);
            CollectionAssert.AreEqual(start, r.layout.placed);
            Assert.AreEqual(t, r.StateTime);

            var drag = new DragSession(r);
            Assert.IsTrue(drag.Begin(6));
            drag.Carry();
            StringAssert.Contains("가방으로 보낸 뒤 " + cell, Desk(r,drag));
            drag.DropOnBag();
            Assert.AreEqual(2,r.VisibleBars);
            Assert.IsFalse(r.layout.IsPlaced(6));
            StringAssert.DoesNotContain("얼음이 녹으면", Desk(r));
            Assert.IsTrue(drag.Begin(4));
            drag.Carry();
            Assert.IsTrue(drag.DropAt(col,0,out var why), why);
            Assert.IsFalse(r.PreviewNow.LoadChanges);
            Assert.AreEqual(2f, r.PreviewNow.finalKg, 1e-5f);
            Assert.IsTrue(r.layout.IsCovered(col,0));
            Assert.IsTrue(r.RingBell(out why), why);
            S2.TickUntil(r, () => r.State == DealState.CollapseJudge);
            Assert.AreEqual(DealOutcome.Success, r.Result.outcome);
        }

        [Test]
        public void NoSwapOfferForAUsedUpOrMissingLead()
        {
            var r = Table();
            r.bag.Find(4).durability = 1;
            StringAssert.DoesNotContain("납으로 바꾸자",Desk(r));
            r.bag.Remove(4);
            StringAssert.DoesNotContain("납으로 바꾸자",Desk(r));
        }

        [TestCase(1.5f)]
        [TestCase(2.7f)]
        [TestCase(3f)]
        [TestCase(3.3f)]
        public void PreviewUsesAgreedTimeAndIgnoresBossAndBoards(float sec)
        {
            var r = Table();
            var mods = r.Mods;
            mods.boardMassKg = .4f;
            var p = Preview.Compute(r.Round, r.layout, r.bag, r.rules, mods, r.ToleranceDeg, new ScaleModel(), sec);
            Assert.AreEqual(2f,p.startKg,1e-5f);
            Assert.AreEqual(1.4f + r.bag.Find(6).MassAt(sec,1f),p.finalKg,1e-5f);
            Assert.AreEqual(1.892f, r.PreviewNow.finalKg, 1e-5f);
        }

        [Test]
        public void CollectedMeltWaterChangesTorqueWithoutFakingAWeightLoss()
        {
            var r = S2.FullCampaign(20261220u);
            S2.ToPlacement(r);
            var sponge = S2.Give(r,Stage2Items.Sponge);
            Assert.IsTrue(r.TryPlace(6,1,0,false,1,out _));
            Assert.IsTrue(r.TryPlace(sponge.uid,2,0,false,1,out _));
            var p = r.PreviewNow;
            Assert.IsFalse(p.LoadChanges);
            Assert.AreEqual(.7f,p.finalKg,1e-5f);
            Assert.Greater(p.playerTorque30,p.playerTorque0);
        }
    }
}
