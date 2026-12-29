using System.Linq;
using NUnit.Framework;
using RiggedScale.Core;

namespace RiggedScale.Core.Tests
{
    public class CounterHudTests
    {
        static readonly int[][] windows =
        {
            new[] { 1280, 720 }, new[] { 844, 390 }, new[] { 667, 375 },
            new[] { 800, 450 }, new[] { 1024, 768 }, new[] { 1920, 1080 }
        };

        [TestCase(800, 600, true)]
        [TestCase(1024, 768, false)]
        [TestCase(1280, 1024, false)]
        [TestCase(1280, 800, true)]
        [TestCase(1280, 720, false)]
        [TestCase(844, 390, true)]
        public void PlacementControlsLeaveTheEntireDialVisible(int width, int height, bool touch)
        {
            var rc = S2.FullCampaign();
            S2.ToPlacement(rc);
            rc.Tick(.6f);
            var bad = RiggedScale.Tests.HudLint.Look(rc, new[] { width, height }, (v, h) => v.touch = touch,
                1f, out var hud, out var view);
            Assert.IsEmpty(bad, string.Join("\n", bad));
            var zoom = hud.g.hits.Single(hit => hit.on && hit.act == HudAct.PanView);
            var menu = hud.g.hits.Single(hit => hit.on && hit.act == HudAct.Pause);
            Assert.GreaterOrEqual(zoom.w, 76f);
            Assert.Less(zoom.x + zoom.w, menu.x);
            foreach (var button in new[] { zoom, menu })
            {
                for (int i = -15; i <= 15; i++)
                {
                    var tick = ScaleDial.Point(i, ScaleDial.OuterRadius);
                    var at = view.project(new Vec3f(tick.x, tick.y, ScaleDial.DialZ));
                    Assert.True(button.x + button.w < at.x - 5f || button.x > at.x + 5f,
                        button.act + " covers dial at " + i + " degrees");
                }
            }
            if (width * 9 >= height * 16)
            {
                Assert.AreEqual(view.w - 666f, zoom.x, .01f);
                Assert.AreEqual(180f, zoom.w);
            }
            view.panZoom = true;
            hud.Build(view, .1f);
            var back = hud.g.hits.Single(hit => hit.on && hit.act == HudAct.PanView);
            Assert.AreEqual(zoom.x, back.x);
            Assert.AreEqual(zoom.w, back.w);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NarrowWindowKeepsTheFirstHintBelowTheLendersFace(bool rush)
        {
            var rc = S2.FullCampaign();
            if (rush) rc.StartRush(new RushRun());
            S2.ToPlacement(rc);
            rc.Tick(.6f);
            var bad = RiggedScale.Tests.HudLint.Look(rc, new[] { 800, 600 }, (v, h) => v.touch = true,
                1f, out var hud, out _);
            Assert.IsEmpty(bad, string.Join("\n", bad));
            var hint = hud.g.draws.First(t => t.text != null && t.text.StartsWith(rush ? "남은 소품" : "1/5"));
            Assert.GreaterOrEqual(hint.y - hint.h, 270f);
            if (rush)
            {
                var assist = hud.g.hits.Single(hit => hit.on && hit.act == HudAct.Assist);
                Assert.Less(assist.y + assist.h, 470f, "leave room for the weights");
            }
        }

        [Test]
        public void ShakyHandClockDoesNotCoverTheZoomButtonOnATablet()
        {
            var rc = S2.Campaign();
            for (int i = 0; i < 2; ++i)
            {
                S2.ForfeitToSettlement(rc, 0);
                S2.NextAct(rc);
                S2.ToPlacement(rc);
            }
            Assert.Greater(rc.PlacementLimitSec, 0f);
            rc.Tick(.6f); // Let the bag finish sliding up before checking hit boxes.
            var bad = RiggedScale.Tests.HudLint.Look(rc, new[] { 1024, 768 }, (v, h) => v.panZoom = true,
                1f, out var hud, out _);
            Assert.IsEmpty(bad, string.Join("\n", bad));
            var timer = hud.g.draws.First(t => t.kind == HudKind.Ring && t.w == 42f);
            foreach (var button in hud.g.hits.Where(hit => hit.act == HudAct.PanView || hit.act == HudAct.Pause))
                Assert.True(timer.x + timer.w < button.x || timer.x - timer.w > button.x + button.w);
        }

        [Test]
        public void EditingKeepsTheHeldItemAndRespectsManualWideUntilTheNextPlacement()
        {
            var rc = S2.FullCampaign();
            S2.ToPlacement(rc);
            rc.Tick(.6f);
            var v = new HudView { rc = rc, drag = new DragSession(rc) };
            int uid = rc.bag.items[0].uid;
            Assert.IsTrue(v.drag.Begin(uid));
            v.FocusHeldItem();
            v.drag.Carry();
            Assert.IsTrue(v.panZoom);
            foreach (int[] size in windows)
            {
                var bad = RiggedScale.Tests.HudLint.Look(rc, size, (view, h) =>
                {
                    view.drag = v.drag;
                    view.FocusHeldItem();
                }, 1f, out var hud, out _);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                Assert.IsTrue(hud.g.hits.Any(hit => hit.on && hit.act == HudAct.PanView));
            }
            HudCommands.Run(v, new HudHit { act = HudAct.PanView, on = true });
            Assert.IsFalse(v.panZoom);
            Assert.IsTrue(v.drag.Carried);
            Assert.AreEqual(uid, v.drag.Uid);
            v.drag.Rotate();
            Assert.IsTrue(v.drag.DropAt(1, 2, out _));
            Assert.IsTrue(v.drag.Begin(uid));
            v.FocusHeldItem();
            Assert.IsFalse(v.panZoom, "전체 보기를 고르면 매번 다시 확대하지 않는다");
            Assert.IsTrue(v.drag.FromPan);
            v.drag.Carry();
            foreach (int[] size in windows)
            {
                var bad = RiggedScale.Tests.HudLint.Look(rc, size, (view, h) =>
                {
                    view.drag = v.drag;
                    view.FocusHeldItem();
                }, 1f, out var hud, out _);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                Assert.IsTrue(hud.g.draws.Any(t => t.text != null && t.text.Contains("B3에서 옮길 칸 선택")));
            }
            Assert.IsTrue(v.drag.DropAt(0, 2, out _));
            v.ResetPanView();
            Assert.IsTrue(v.drag.Begin(uid));
            v.FocusHeldItem();
            Assert.IsTrue(v.panZoom);
            v.drag.Cancel();
            Assert.AreEqual(0, rc.layout.placed[0].cell.x);
            Assert.AreEqual(2, rc.layout.placed[0].cell.y);
        }

        [Test]
        public void CrossingBarsShowBothSupportsAndExplainWhichItemGoesBack()
        {
            var rc = S2.FullCampaign();
            S2.ToPlacement(rc);
            rc.Tick(.6f);
            var left = rc.bag.items[0];
            var right = rc.bag.items[1];
            var top = S2.GiveBar(rc);
            S2.Place(rc, left, "A1");
            S2.Place(rc, right, "B1");
            S2.Place(rc, top, "A2", true);
            var d = new DragSession(rc);
            var v = new HudView { rc = rc, panZoom = true, drag = d };
            var hud = new Hud();
            hud.Build(v, 1f);
            foreach (string label in new[] { "A1 1층", "B1 1층", "A2 2층" })
                Assert.IsTrue(hud.g.draws.Any(t => t.text == label), label);
            Assert.IsTrue(d.Begin(left.uid));
            d.Carry();
            hud.Build(v, 1f);
            Assert.IsTrue(hud.g.draws.Any(t => t.text == "A1 이동 시 위 금괴는 가방으로"));
            Assert.IsTrue(d.DropAt(2, 0, out _));
            Assert.IsFalse(rc.layout.IsPlaced(top.uid));
            Assert.IsTrue(rc.layout.IsPlaced(right.uid));
            Assert.IsNotNull(rc.bag.Find(top.uid));
        }

#if RIGGEDSCALE_COMON
        [Test]
        public void TheFeaturedContestButtonStartsTheCampaignWhereBossesCanTalk()
        {
            var rc = S2.FullCampaign();
            foreach (var size in windows)
            {
                var errors = RiggedScale.Tests.HudLint.Look(rc, size, (v, h) =>
                    v.bossAvailable = v.atDoor = true, 1f, out Hud hud, out var view);
                Assert.IsEmpty(errors, string.Join("\n",errors));
                Assert.AreEqual(HudAct.Enter, HudCommands.Primary(view));
                Assert.Less(hud.g.hits.Single(x=>x.act==HudAct.Enter).y,
                    hud.g.hits.Single(x=>x.act==HudAct.Rush).y);
                Assert.True(hud.g.draws.Any(x=>x.text != null && x.text.Contains("말로 보스를")));
            }
        }
#endif

        [Test]
        public void CoverShowsDebtAndCannotSpendTime()
        {
            var rc = S2.FullCampaign();
            foreach (int[] size in windows)
            {
                var bad = RiggedScale.Tests.HudLint.Look(rc, size, (v, h) => v.atDoor = true, 1f, out Hud hud, out HudView view);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                Assert.AreEqual(HudAct.Enter, HudCommands.Primary(view));
                Assert.IsTrue(hud.g.hits.Any(hit => hit.act == HudAct.Enter));
                Assert.IsTrue(hud.g.draws.Any(text => text.text != null && text.text.Contains(Hud.Money(rc.DebtG))));
                Assert.AreEqual(0f, rc.StateTime);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GridUsesTheSamePhysicalRulingAsThePan(bool spendRewind)
        {
            var rc = S2.FullCampaign(20261220u);
            S2.ToPlacement(rc);
            rc.Tick(.6f);
            var d = new DragSession(rc);
            int[] col = { 2, 1, 0, 1, 0 }, row = { 0, 2, 0, 0, 0 };
            string[] items = { S2.FakeGold, S2.FakeGold, S2.Lead, S2.Lead, S2.Cloth };
            for (int i = 0; i < items.Length; i++)
            {
                int uid = rc.bag.items.First(it => it.data.id == items[i] && !rc.layout.IsPlaced(it.uid)).uid;
                Assert.IsTrue(d.Begin(uid));
                d.Carry();
                var view = new HudView { rc = rc, drag = d };
                if (i == 1) Assert.IsTrue(HudCommands.Run(view, new HudHit { act = HudAct.TurnItem, on = true }));
                foreach (int[] size in windows)
                {
                    var bad = RiggedScale.Tests.HudLint.Look(rc, size, (v, h) => v.drag = d, 1f, out Hud hud, out _);
                    Assert.IsEmpty(bad, string.Join("\n", bad));
                    Assert.AreEqual(9, hud.g.hits.Count(hit => hit.act == HudAct.PlaceCell));
                    Assert.IsTrue(hud.g.hits.Any(hit => hit.act == HudAct.PlaceCell && hit.a == col[i] && hit.b == row[i] && hit.on));
                }
                Assert.IsTrue(HudCommands.Run(view, new HudHit { act = HudAct.PlaceCell, on = true, a = col[i], b = row[i] }));
                Assert.IsFalse(d.Active);
                Assert.AreEqual(i + 1, rc.layout.placed.Count);
                if (spendRewind && i == 1)
                {
                    // Match the recorded opening: two bars alone collapse, then rewind once.
                    Assert.IsTrue(rc.RingBell(out _));
                    S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge);
                    Assert.AreEqual(DealOutcome.Collapse, rc.Result.outcome);
                    Assert.IsTrue(rc.CanRewind);
                    rc.RequestRewind();
                    S2.TickUntil(rc, () => rc.State == DealState.Placement);
                    rc.Tick(.6f);
                    Assert.AreEqual(0, rc.RewindLeft);
                    Assert.AreEqual(2, rc.layout.placed.Count);
                }
                // Even a centred beam is unsafe while the lead is visible.
                // Only a covered stack should receive the ready-to-ring cue.
                if (i >= 3)
                    foreach (int[] size in windows)
                    {
                        var bad = RiggedScale.Tests.HudLint.Look(rc, size, (v, h) => v.lockLevel = LockOn.Locked,
                            1f, out Hud tips, out _);
                        Assert.IsEmpty(bad, string.Join("\n", bad));
                        var labels = tips.g.draws.Select(x => x.text).ToArray();
                        Assert.IsTrue(labels.Any(x => x == "B3 수정" || x == "B3"));
                        Assert.AreEqual(i == 4, labels.Contains("A1 덮개"));
                        Assert.AreEqual(i == 4, labels.Contains("평형이 맞았다. 종을 울리자."));
                        Assert.AreEqual(i == 4, labels.Any(x => x != null && x.Contains("3초를 버티면")));
                        Assert.AreEqual(i == 4 && !spendRewind, labels.Contains("흔들리면 되감기"));
                        Assert.AreEqual(i == 4 && spendRewind, labels.Contains("이번엔 되감을 수 없다."));
                        if (i == 3) Assert.IsTrue(labels.Any(x => x != null && x.Contains("납이 보이면")));
                    }
            }
            Assert.AreEqual(2, rc.VisibleBars);
            Assert.IsTrue(rc.RingBell(out _));
            S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.AreEqual(0, rc.Result.exposedCount);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OpeningGridExplainsTheTargetOrientationOnlyUntilItMatches(bool secondBar)
        {
            var rc = S2.FullCampaign(20261220u);
            S2.ToPlacement(rc);
            rc.Tick(.6f);
            int[] gold = rc.bag.items.Where(it => it.data.id == S2.FakeGold).Select(it => it.uid).ToArray();
            if (secondBar) Assert.IsTrue(rc.TryMove(gold[0], 2, 0, false, 1, out _));
            var drag = new DragSession(rc);
            Assert.IsTrue(drag.Begin(gold[secondBar ? 1 : 0]));
            drag.Carry();
            var view = new HudView { rc = rc, drag = drag };
            var rotate = new HudHit { act = HudAct.TurnItem, on = true };
            if (!secondBar) Assert.IsTrue(HudCommands.Run(view, rotate));
            for (int turn = 0; turn < 3; turn++)
            {
                bool right = drag.Rotated == secondBar;
                Assert.AreEqual(turn == 1, right);
                foreach (int[] size in windows)
                {
                    var bad = RiggedScale.Tests.HudLint.Look(rc, size, (v, h) => v.drag = drag, 1f, out Hud hud, out _);
                    Assert.IsEmpty(bad, string.Join("\n", bad));
                    string clue = right ? (secondBar ? "B3" : "C1") : (secondBar ? "가로로" : "세로로");
                    string wrong = right ? "돌려" : (secondBar ? "세로로" : "가로로");
                    Assert.IsTrue(hud.g.draws.Any(x => x.text != null && x.text.Length > 3 && x.text.Contains(clue)), clue);
                    Assert.IsFalse(hud.g.draws.Any(x => x.text != null && x.text.Contains(wrong)), wrong);
                }
                Assert.IsTrue(HudCommands.Run(view, rotate));
            }
            Assert.AreEqual(secondBar ? 1 : 0, rc.layout.placed.Count);
            Assert.AreEqual(0, rc.Suspicion);
        }

        [Test]
        public void InvalidTapPreservesTheCarriedItem()
        {
            var rc = S2.FullCampaign();
            S2.ToPlacement(rc);
            var view = new HudView { rc = rc, drag = new DragSession(rc) };
            Assert.IsTrue(view.drag.Begin(rc.bag.items.First(it => it.data.id == S2.FakeGold).uid));
            view.drag.Carry();
            HudCommands.Run(view, new HudHit { act = HudAct.PlaceCell, a = 2, b = 2, on = true });
            Assert.IsTrue(view.drag.Carried);
            Assert.IsTrue(view.noteBad);
            Assert.IsEmpty(rc.layout.placed);
            HudCommands.Run(view, new HudHit { act = HudAct.PutBack, on = true });
            Assert.IsFalse(view.drag.Active);
        }
    }
}
