using System.Linq;
using NUnit.Framework;
using RiggedScale.Tests;

namespace RiggedScale.Core.Tests
{
    public class MovePreviewTests
    {
        [Test]
        public void ACloseMissDoesNotLookIdenticalToTheTarget()
        {
            Assert.AreEqual("보스 쪽 ▼ >3.0°", GaugeText.Readout(3.003f, 3f));
            Assert.AreEqual("내 쪽 ▼ >1.2°", GaugeText.Readout(-1.2001f, 1.2f));
            Assert.AreEqual("보스 쪽 ▼ 3.0°", GaugeText.Readout(3f, 3f));
            Assert.AreEqual("내 쪽 ▼ 3.0°", GaugeText.Readout(-2.999f, 3f));
        }

        static RunController Empty(JobKind job = JobKind.None)
        {
            var rc = S2.FullCampaign();
            rc.SetJob(job);
            rc.StartRun();
            rc.bag.items.Clear();
            S2.ToPlacement(rc);
            rc.Tick(.7f);
            return rc;
        }

        [TestCase(JobKind.None, 0f, 3f)]
        [TestCase(JobKind.None, 0f, 2.5f)]
        [TestCase(JobKind.Watchmaker, 0f, 1.5f)]
        [TestCase(JobKind.Watchmaker, 1.5f, 3f)]
        [TestCase(JobKind.Watchmaker, 0f, 3f)]
        public void EndOfDealSwitchUsesTheLastJudgedStep(JobKind job, float on, float off)
        {
            var rc = Empty(job);
            var bar = S2.GiveBar(rc, Stage2Items.Electromagnet);
            Assert.True(rc.TrySetTimer(bar.uid, 1, on, off, out var reason), reason);
            Compare(rc, bar.uid, 1, 0, false, 1);
            var model = new ScaleModel();
            model.Build(rc.Round, rc.layout.placed, rc.bag, rc.rules, null, rc.Mods);
            float last = (rc.CountdownSteps - 1) * ScaleGeometry.Dt;
            float expected = model.StaticAngleDeg(last, out var c);
            var p = rc.PreviewNow;
            Assert.That(p.theta30, Is.EqualTo(expected).Within(0.0001f), "the stamp never samples the next switch");
            float net = c.Sx + c.ForceMoment / ScaleGeometry.G;
            Assert.That(LockOn.Fill(p), Is.EqualTo(1f + net / p.bossTorque).Within(0.0001f),
                "the meter and the beam must include the same magnetic force");
            Assert.That(p.playerTorque30, Is.EqualTo(p.bossTorque + c.Sx).Within(0.0001f),
                "force is not extra mass on the pan");
        }

        [TestCase(270, true)]
        [TestCase(300, true)]
        [TestCase(330, false)]
        public void BossClockAndAdjacentMeltingUseTheirOwnTimes(int steps, bool pulls)
        {
            var rc = Empty();
            Compare(rc, S2.GiveBar(rc, Stage2Items.Electromagnet).uid, 1, 0, false, 1);
            Compare(rc, S2.GiveBar(rc, S2.Ice).uid, 2, 0, false, 1);
            float duration = steps * ScaleGeometry.Dt;
            var model = new ScaleModel();
            var p = Preview.Compute(rc.Round, rc.layout, rc.bag, rc.rules, rc.Mods, 3f, model, duration);
            var last = model.Evaluate((steps - 1) * ScaleGeometry.Dt, 0);
            var end = model.Evaluate(duration, 0);
            Assert.AreEqual(pulls, last.ForceMoment > 0f);
            Assert.That(p.playerTorque30, Is.EqualTo(p.bossTorque + end.Sx).Within(0.000001f));
            Assert.That(p.theta30, Is.EqualTo(model.StaticAngleDeg((steps - 1) * ScaleGeometry.Dt, out _)).Within(.03f));
            Assert.AreEqual(steps < 300, end.ForceMoment > 0f, "the physics switch itself remains half-open");
        }

        static void Compare(RunController rc, int uid, int x, int y, bool rotate, int dir)
        {
            var before = rc.layout.Snapshot();
            var angle = rc.PreviewNow;
            var mods = rc.Mods;
            Assert.True(rc.TryPreviewMove(uid, x, y, rotate, dir, out var expected, out string reason), reason);
            CollectionAssert.AreEqual(before, rc.layout.placed);
            Assert.AreEqual(angle, rc.PreviewNow);
            Assert.AreEqual(mods, rc.Mods);
            Assert.True(rc.TryMove(uid, x, y, rotate, dir, out reason), reason);
            Assert.AreEqual(expected.Cell, rc.layout.placed[rc.layout.IndexOf(uid)].cell);
            Assert.AreEqual(expected.Tags, rc.layout.TagsOnScale());
            Assert.AreEqual(expected.VisibleBars, rc.VisibleBars);
            Assert.AreEqual(expected.Preview, rc.PreviewNow);
            Assert.AreEqual(expected.RemovedSupport, before.Length > rc.layout.placed.Count);
        }

        [Test]
        public void CheckingTheGridDoesNotInvalidateALivePanIterator()
        {
            var rc = Empty();
            S2.PlaceEmptyBars(rc);
            int checkedCells = 0;
            foreach (var p in rc.layout.placed)
                for (int x = 0; x < 3; x++)
                    for (int y = 0; y < 3; y++)
                    {
                        bool legal = rc.CanMove(p.uid, x, y, p.rotated, out var cell, out var why);
                        Assert.AreEqual(legal, rc.TryPreviewMove(p.uid, x, y, p.rotated, p.walkDir, out var move, out var reason));
                        Assert.AreEqual(why, reason);
                        if (legal) Assert.AreEqual(cell, move.Cell);
                        else Assert.False(rc.TryMove(p.uid, x, y, p.rotated, p.walkDir, out _));
                        checkedCells++;
                    }
            Assert.AreEqual(18, checkedCells);
            Assert.True(rc.RingBell(out _));
            int uid = rc.layout.placed[0].uid;
            Assert.False(rc.TryPreviewMove(uid, 1, 0, false, 1, out _, out _));
        }

        [Test]
        public void MovingASupportCountsReturnedBarsBeforeCommittingTheDrop()
        {
            var rc = Empty();
            var lower = S2.GiveBar(rc);
            var upper = S2.GiveBar(rc, S2.Ice);
            S2.Place(rc, lower, "A1");
            S2.Place(rc, upper, "A1");
            Assert.True(rc.TryPreviewMove(lower.uid, 1, 0, false, 1, out var move, out _));
            Assert.True(move.RemovedSupport);
            Assert.AreEqual(1, move.VisibleBars);
            Assert.AreEqual(ItemTag.None, move.Tags);
            var drag = new DragSession(rc);
            Assert.True(drag.Begin(lower.uid));
            drag.Carry();
            var bad = HudLint.Look(rc, new[] { 568, 320 }, (v, _) => v.drag = drag, 1f, out var hud, out _);
            Assert.IsEmpty(bad, string.Join("\n", bad));
            Assert.True(hud.g.draws.Any(d => d.text == "금괴 1/2"));
            Assert.True(rc.CanRingBell(out _));
            Compare(rc, lower.uid, 1, 0, false, 1);
            Assert.False(rc.CanRingBell(out _));
            Assert.False(rc.layout.IsPlaced(upper.uid));
            Assert.AreSame(upper, rc.bag.Find(upper.uid));
        }

        [TestCase(JobKind.None)]
        [TestCase(JobKind.Watchmaker)]
        public void RotationDirectionStackAndCoverUseTheCurrentClock(JobKind job)
        {
            var rc = Empty(job);
            Compare(rc, S2.GiveBar(rc, S2.Ice).uid, 0, 0, true, 1);
            var upper = S2.GiveBar(rc);
            Compare(rc, upper.uid, 0, 0, true, 1);
            Compare(rc, S2.Give(rc, S2.CoinRoll).uid, 2, 1, false, -1);
            var cloth = S2.Give(rc, S2.Cloth);
            Assert.False(rc.TryPreviewMove(cloth.uid, 0, 0, false, 1, out _, out _));
            Assert.True(rc.RemoveFromPan(upper.uid));
            Compare(rc, cloth.uid, 0, 0, false, 1);
            Assert.Zero(rc.VisibleBars);
        }

        [Test]
        public void ASealedCoreIsNeverSuggestedAndEmptyCashCannotBeDropped()
        {
            var rc = Empty();
            rc.memory.dealsInRun[BossMemory.BitIndex(ItemTag.IceHeat)] = 5;
            rc.DebugJumpToAct(4);
            S2.ToPlacement(rc);
            var ice = S2.GiveBar(rc, S2.Ice);
            Assert.True(rc.IsSealed(ice.uid));
            Assert.False(rc.TryPreviewMove(ice.uid, 0, 0, false, 1, out _, out var reason));
            StringAssert.Contains("봉인", reason);
            rc.bag.cashG = 0;
            Assert.False(rc.TryPreviewMove(Bag.CashUid(0), 0, 0, false, 1, out _, out _));
            rc.bag.cashG = 40;
            Compare(rc, Bag.CashUid(0), 0, 0, false, 1);
            Compare(rc, S2.Give(rc, Stage2Items.UnderWeight).uid, 0, 0, false, 1);
            Assert.False(rc.CanRingBell(out _));
        }

        [Test]
        public void TryingAThrowOnThePlayersPanDoesNotSpendThePlan()
        {
            var rc = Empty(JobKind.GraveRobber);
            var lead = S2.Give(rc, S2.Lead);
            Assert.True(rc.TryPlanThrow(lead.uid, 2, 2, 0f, out _));
            Assert.True(rc.TryPreviewMove(lead.uid, 1, 0, false, 1, out _, out _));
            Assert.True(rc.ThrowPlanned);
            Compare(rc, lead.uid, 1, 0, false, 1);
            Assert.False(rc.ThrowPlanned);
        }

        [Test]
        public void HoverAndGridShowTheSameStaticAngleWithoutMovingThePiece()
        {
            var rc = Empty();
            rc.DebugJumpToAct(4);
            S2.ToPlacement(rc);
            rc.Tick(.8f);
            var item = S2.GiveBar(rc, S2.Ice);
            S2.Place(rc, item, "A1");
            Assert.True(rc.TryPreviewMove(item.uid, 2, 0, false, 1, out var move, out _));
            var drag = new DragSession(rc);
            Assert.True(drag.Begin(item.uid));
            foreach (var size in HudLint.Sizes)
            {
                var bad = HudLint.Look(rc, size, (v, _) => { v.drag = drag; v.dropPreview = move; v.mouseX = 800; v.mouseY = 425; },
                    1f, out var hud, out _);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                string hover = hud.g.draws.Single(d => d.text != null && d.text.StartsWith("여기에 놓으면")).text;
                drag.Carry();
                bad = HudLint.Look(rc, size, (v, _) => { v.drag = drag; v.touch = true; }, 1f, out var grid, out _);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                Assert.True(grid.g.draws.Any(d => d.text != null && d.text.Contains("°") && hover.Contains(d.text)));
                Assert.AreEqual(9, grid.g.hits.Count(h => h.act == HudAct.PlaceCell));
                Assert.True(drag.Begin(item.uid));
            }
            Assert.AreEqual(0, rc.layout.placed[0].cell.x);
        }
    }
}
