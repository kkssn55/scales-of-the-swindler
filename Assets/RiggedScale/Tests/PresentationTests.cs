using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>드래그, 보스 손, 붕괴 연출, 일시정지의 규칙 (명세 2.1, 2.2, 3.1, 3.4).</summary>
    public class PresentationTests
    {
        const string FakeGold = PrototypeContent.FakeGold, Ice = PrototypeContent.Ice,
            Lead = PrototypeContent.Lead, Cloth = PrototypeContent.Cloth;

        static RunController NewRun()
        {
            var rc = new RunController(PrototypeContent.Items(), PrototypeContent.Moneylender(), PrototypeContent.Rules(), 7, null);
            rc.StartRun();
            return rc;
        }

        static RunController AtPlacement()
        {
            RunController rc = NewRun();
            rc.Tick(3f);
            Assert.AreEqual(DealState.Placement, rc.State);
            return rc;
        }

        static ItemInstance First(RunController rc, string id, int skip = 0)
        {
            foreach (ItemInstance it in rc.bag.items)
            {
                if (it.data.id != id) continue;
                if (skip-- == 0) return it;
            }
            Assert.Fail("가방에 없다: " + id);
            return null;
        }

        // ───────────── 반투명 예측 빔 (명세 3.5) ─────────────

        [Test]
        public void PreviewBeam_ShowsOnlyWhilePlacing_AtTheThreeSecondAngle()
        {
            RunController rc = NewRun();
            Assert.IsFalse(PreviewBeam.Visible(rc.State), "거래 소개 중에는 없다");
            rc.Tick(3f);
            Assert.AreEqual(DealState.Placement, rc.State);
            Assert.IsTrue(PreviewBeam.Visible(rc.State));

            // 금괴 둘만: 3초 뒤 평형각이 허용 띠(±3°) 밖이라 붉게 그린다
            Place(rc, First(rc, FakeGold), "C1");
            Place(rc, First(rc, FakeGold, 1), "B3", rotated: true);
            PreviewResult p = rc.PreviewNow;
            Console.WriteLine("[프리뷰] 금괴만: θ*(3.0) " + p.theta30.ToString("0.00") + "°, 그리는 각도 " + PreviewBeam.AngleDeg(p).ToString("0.00") + "°");
            Assert.IsFalse(PreviewBeam.InBand(p, rc.ToleranceDeg));
            Assert.Greater(Math.Abs(PreviewBeam.AngleDeg(p)), rc.ToleranceDeg);
            Assert.LessOrEqual(Math.Abs(PreviewBeam.AngleDeg(p)), ScaleGeometry.HingeLimitDeg, "경첩이 막는 각도 밖으로는 그리지 않는다");
            Assert.AreEqual(Math.Sign(p.theta30), Math.Sign(PreviewBeam.AngleDeg(p)), "기우는 쪽은 그대로다");

            // 기준 해: 띠 안이고, 그리는 각도는 3초 평형각 그대로다
            Place(rc, First(rc, Cloth), "A1");
            Place(rc, First(rc, Lead), "A1");
            Place(rc, First(rc, Lead, 1), "B1");
            p = rc.PreviewNow;
            Assert.IsTrue(PreviewBeam.InBand(p, rc.ToleranceDeg));
            Assert.AreEqual(p.theta30, PreviewBeam.AngleDeg(p));

            // 종을 치면 실제 빔이 움직이므로 예측 빔은 사라진다
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            Assert.IsFalse(PreviewBeam.Visible(rc.State));
        }

        [Test]
        public void PreviewBeam_ClampsToTheHinge_AndTreatsNaNAsLevel()
        {
            var p = default(PreviewResult);
            p.theta30 = 40f;
            Assert.AreEqual(ScaleGeometry.HingeLimitDeg, PreviewBeam.AngleDeg(p));
            p.theta30 = -40f;
            Assert.AreEqual(-ScaleGeometry.HingeLimitDeg, PreviewBeam.AngleDeg(p));
            p.theta30 = float.NaN;
            Assert.AreEqual(0f, PreviewBeam.AngleDeg(p));
            Assert.IsFalse(PreviewBeam.InBand(p, 3f), "계산이 안 된 값은 띠 안으로 치지 않는다");
            p.theta30 = -3f;
            Assert.IsTrue(PreviewBeam.InBand(p, 3f), "띠의 끝은 안이다");
            Assert.AreEqual(0.35f, PreviewBeam.Alpha);
        }

        static void Place(RunController rc, ItemInstance it, string cell, bool rotated = false)
        {
            int col, row;
            Bench.Cell(cell, out col, out row);
            string reason;
            Assert.IsTrue(rc.TryPlace(it.uid, col, row, rotated, 1, out reason), cell + ": " + reason);
        }

        static void PlaceR1(RunController rc)
        {
            Place(rc, First(rc, Cloth), "A1");
            Place(rc, First(rc, FakeGold, 0), "C1");
            Place(rc, First(rc, FakeGold, 1), "B3", rotated: true);
            Place(rc, First(rc, Lead, 0), "A1");
            Place(rc, First(rc, Lead, 1), "B1");
        }

        static void TickUntil(RunController rc, Func<bool> done)
        {
            float t = 0f;
            while (!done())
            {
                rc.Tick(0.05f);
                t += 0.05f;
                Assert.Less(t, 60f, "상태가 넘어가지 않는다: " + rc.State);
            }
        }

        // ───────────── 드래그 ─────────────

        [TestCase(0f, 25.488f, 1, true)]  // Wine: down and up straddled one stalled frame.
        [TestCase(2f, 0.52f, 1, true)]
        [TestCase(8f, 25.488f, 1, false)]
        [TestCase(90f, 0.03f, 1, false)]
        [TestCase(0f, 0.35f, 2, false)]
        [TestCase(3f, 0.34f, 19, true)]
        [TestCase(0f, 1.4f, 84, false)]
        public void Drag_Tap_RequiresStillPointerAndNoObservedHold(float distance, float seconds, int frames, bool expected)
        {
            Assert.AreEqual(expected, DragSession.IsTap(false, distance, 720, seconds, frames));
        }

        [Test]
        public void Drag_Tap_KeepsTouchSlopAndLongPress()
        {
            Assert.IsTrue(DragSession.IsTap(true, 12f, 720, 2f, 120));
            Assert.IsFalse(DragSession.IsTap(true, 13f, 720, 0.02f, 1));
            Assert.IsTrue(DragSession.IsTap(true, 7f, 320, 2f, 120));
            Assert.IsFalse(DragSession.IsTap(true, 8f, 320, 0.02f, 1));
        }

        [Test]
        public void Drag_FromBag_DropsOnPan()
        {
            RunController rc = AtPlacement();
            var drag = new DragSession(rc);
            ItemInstance bar = First(rc, FakeGold);
            Assert.IsTrue(drag.Begin(bar.uid));
            Assert.IsFalse(drag.FromPan);
            int cols, rows;
            drag.Footprint(out cols, out rows);
            Assert.AreEqual(1, cols);
            Assert.AreEqual(2, rows);
            drag.Rotate();
            drag.Footprint(out cols, out rows);
            Assert.AreEqual(2, cols);
            Assert.AreEqual(1, rows);

            Cell3 cell;
            string reason;
            Assert.IsFalse(drag.CanDropAt(2, 0, out cell, out reason), "가로 금괴는 C열에서 시작할 수 없다");
            Assert.IsTrue(drag.CanDropAt(1, 2, out cell, out reason), reason);
            Assert.IsTrue(drag.DropAt(1, 2, out reason), reason);
            Assert.IsFalse(drag.Active);
            Assert.IsTrue(rc.layout.placed[rc.layout.IndexOf(bar.uid)].rotated);
        }

        [Test]
        public void Drag_InvalidDrop_LeavesItemWhereItWas()
        {
            RunController rc = AtPlacement();
            PlaceR1(rc);
            var drag = new DragSession(rc);
            ItemInstance lead = First(rc, Lead, 0);        // A1
            PlacedItem before = rc.layout.placed[rc.layout.IndexOf(lead.uid)];

            Assert.IsTrue(drag.Begin(lead.uid));
            Assert.IsTrue(drag.FromPan);
            Assert.AreEqual(5, rc.layout.placed.Count, "드래그하는 동안에는 배치가 바뀌지 않는다");
            string reason;
            Assert.IsFalse(drag.DropAt(1, 0, out reason), "B1에는 다른 납이 있다");
            Assert.AreEqual("점유된 칸", reason);
            PlacedItem after = rc.layout.placed[rc.layout.IndexOf(lead.uid)];
            Assert.AreEqual(before.cell.x, after.cell.x);
            Assert.AreEqual(before.cell.y, after.cell.y);
            Assert.AreEqual(5, rc.layout.placed.Count);

            // 격자 밖이나 보스 접시에 놓으면 취소: 그대로
            Assert.IsTrue(drag.Begin(lead.uid));
            drag.Cancel();
            Assert.IsTrue(rc.layout.IsPlaced(lead.uid));
        }

        [Test]
        public void Drag_MoveWithinPan_AndBackToBag()
        {
            RunController rc = AtPlacement();
            PlaceR1(rc);
            var drag = new DragSession(rc);
            ItemInstance lead = First(rc, Lead, 0);        // A1
            string reason;
            Assert.IsTrue(drag.Begin(lead.uid));
            Cell3 cell;
            Assert.IsTrue(drag.CanDropAt(0, 0, out cell, out reason), "제자리에 다시 놓는 것은 된다");
            Assert.IsTrue(drag.DropAt(0, 1, out reason), reason);       // A2로
            Assert.AreEqual(1, rc.layout.placed[rc.layout.IndexOf(lead.uid)].cell.y);
            Assert.That(rc.PreviewNow.playerTorque0, Is.EqualTo(0.600f).Within(1e-4f), "같은 열이라 토크는 그대로");

            Assert.IsTrue(drag.Begin(lead.uid));
            drag.DropOnBag();
            Assert.IsFalse(rc.layout.IsPlaced(lead.uid));
            Assert.That(rc.PreviewNow.playerTorque0, Is.EqualTo(0.600f - 0.6f * 0.24f).Within(1e-4f));

            // 가방에서 집었다가 가방에 놓으면 아무 일도 없다
            Assert.IsTrue(drag.Begin(lead.uid));
            drag.DropOnBag();
            Assert.IsFalse(rc.layout.IsPlaced(lead.uid));
        }

        [Test]
        public void Drag_MovingLowerBar_SendsUpperBarBackToBag()
        {
            RunController rc = AtPlacement();
            ItemInstance lower = First(rc, FakeGold, 0), upper = First(rc, FakeGold, 1);
            Place(rc, lower, "C1");
            Place(rc, upper, "C1");
            Assert.AreEqual(1, rc.layout.placed[rc.layout.IndexOf(upper.uid)].cell.z);

            var drag = new DragSession(rc);
            string reason;
            Assert.IsTrue(drag.Begin(lower.uid));
            Assert.IsTrue(drag.DropAt(0, 0, out reason), reason);
            Assert.IsTrue(rc.layout.IsPlaced(lower.uid));
            Assert.IsFalse(rc.layout.IsPlaced(upper.uid), "위에 얹힌 금괴는 가방으로 돌아간다");
        }

        [Test]
        public void Drag_IsCancelledWhenPlacementEnds()
        {
            RunController rc = AtPlacement();
            PlaceR1(rc);
            var drag = new DragSession(rc);
            ItemInstance lead = First(rc, Lead, 0);
            Assert.IsTrue(drag.Begin(lead.uid));
            Assert.IsFalse(drag.CancelIfNotPlacing());

            // 드래그 중에 종: 소품은 원래 자리에 있는 채로 3초가 시작된다
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            Assert.IsTrue(drag.CancelIfNotPlacing());
            Assert.IsFalse(drag.Active);
            Assert.AreEqual(5, rc.layout.placed.Count);
            Assert.IsFalse(drag.Begin(lead.uid), "배치 단계가 아니면 집을 수 없다");
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
        }

        [Test]
        public void Drag_CarriedItem_IsLetGoWhateverEndsTheDrag()
        {
            RunController rc = AtPlacement();
            PlaceR1(rc);
            var drag = new DragSession(rc);
            ItemInstance lead = First(rc, Lead, 0);
            drag.Carry();
            Assert.IsFalse(drag.Carried, "들고 있지 않으면 붙여 둘 것도 없다");

            Assert.IsTrue(drag.Begin(lead.uid));
            Assert.IsFalse(drag.Carried, "막 집은 것은 단추를 떼면 놓는다");
            drag.Carry();
            Assert.IsTrue(drag.Carried);
            drag.Cancel();
            Assert.IsFalse(drag.Carried);
            Assert.IsTrue(drag.Begin(lead.uid));
            Assert.IsFalse(drag.Carried, "앞에 들고 있던 것이 다음 드래그로 넘어오지 않는다");

            // 눌러서 집어 든 채로 종이 울린다: 풀리지 않으면 판정 화면의 첫 번째 누르기(되감기)를 놓는 것으로 알고 삼킨다
            drag.Carry();
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            Assert.IsTrue(drag.CancelIfNotPlacing());
            Assert.IsFalse(drag.Carried);
        }

        [Test]
        public void Drag_CashSack()
        {
            RunController rc = AtPlacement();
            var drag = new DragSession(rc);
            Assert.IsTrue(drag.Begin(Bag.CashUid(0)));
            Assert.IsFalse(new DragSession(rc).Begin(Bag.CashUid(1)), "둘째 자루는 비어 있다");
            string reason;
            Assert.IsTrue(drag.DropAt(1, 1, out reason), reason);
            Assert.That(rc.PreviewNow.playerTorque0, Is.EqualTo(0.6f * 0.30f).Within(1e-4f));
        }

        // ───────────── 보스 손 ─────────────

        [Test]
        public void BossHand_PlacesWeightsOneByOneDuringIntro()
        {
            RunController rc = NewRun();
            Assert.AreEqual(DealState.DealIntro, rc.State);
            Assert.That(BossChoreography.WeightProgress(rc, 0), Is.EqualTo(0f));
            Assert.That(BossChoreography.WeightProgress(rc, 1), Is.EqualTo(0f));
            Vec3f start = BossChoreography.WeightPosition(rc, 0);
            Assert.That(start.z, Is.EqualTo(BossChoreography.WeightTray.z).Within(1e-4f), "추 자리에서 출발");

            rc.Tick(0.2f);          // 추 2개: 한 개에 1.0초. 앞의 0.4초는 빈손이 추 자리로 간다
            Assert.That(BossChoreography.WeightProgress(rc, 0), Is.EqualTo(0f));
            HandPose reaching, idle;
            BossChoreography.Hands(rc, out idle, out reaching);
            Assert.That(reaching.pos.x, Is.InRange(BossChoreography.WeightTray.x, BossChoreography.RightRest.x), "추를 가지러 간다");
            rc.Tick(0.5f);
            float p0 = BossChoreography.WeightProgress(rc, 0);
            Assert.That(p0, Is.EqualTo(0.5f).Within(1e-3f));
            Assert.That(BossChoreography.WeightProgress(rc, 1), Is.EqualTo(0f));
            HandPose left, right;
            BossChoreography.Hands(rc, out left, out right);
            Vec3f w = BossChoreography.WeightPosition(rc, 0);
            Assert.That(right.pos.x, Is.EqualTo(w.x).Within(1e-4f), "오른손이 추를 들고 간다");
            Assert.Greater(w.y, BossChoreography.WeightTray.y, "호를 그리며 옮긴다");

            rc.Tick(0.3f);
            Assert.That(BossChoreography.WeightProgress(rc, 0), Is.EqualTo(1f).Within(1e-3f), "닿는 때는 WeightLandSec 그대로다");
            Assert.That(BossChoreography.WeightLandSec(rc, 0), Is.EqualTo(rc.StateTime).Within(1e-3f));
            rc.Tick(0.7f);
            Assert.That(BossChoreography.WeightProgress(rc, 0), Is.EqualTo(1f));
            Assert.That(BossChoreography.WeightProgress(rc, 1), Is.EqualTo(0.5f).Within(1e-3f));

            rc.Tick(0.4f);
            Assert.That(BossChoreography.WeightProgress(rc, 1), Is.EqualTo(1f), "연출의 앞 80% 안에 다 놓는다");
            Vec3f placed = BossChoreography.WeightPosition(rc, 1);
            Assert.That(placed.x, Is.EqualTo(-0.30f).Within(1e-5f));
            Assert.That(placed.z, Is.EqualTo(0f).Within(1e-5f), "R1 둘째 추는 B열 2행");
        }

        [Test]
        public void BossHand_SkipJumpsToPlacedWeights()
        {
            RunController rc = NewRun();
            rc.Tick(0.6f);
            Assert.Less(BossChoreography.WeightProgress(rc, 1), 1f);
            Assert.IsTrue(rc.SkipIntro());
            Assert.That(BossChoreography.WeightProgress(rc, 0), Is.EqualTo(1f));
            Assert.That(BossChoreography.WeightProgress(rc, 1), Is.EqualTo(1f));
            HandPose left, right;
            BossChoreography.Hands(rc, out left, out right);
            Assert.That(right.pos.x, Is.EqualTo(BossChoreography.RightRest.x));
            Assert.IsFalse(right.holdingStamp);
        }

        [Test]
        public void BossHand_StampTouchesDuringStampWindow()
        {
            RunController rc = AtPlacement();
            PlaceR1(rc);
            string reason;
            rc.RingBell(out reason);
            HandPose left, right;

            rc.Tick(0.2f);
            BossChoreography.Hands(rc, out left, out right);
            Assert.AreEqual(CountdownPhase.Inspection, rc.Phase);
            Assert.Greater(left.pos.x, BossChoreography.LeftRest.x, "왼손이 플레이어 접시 쪽으로 온다");
            Assert.IsFalse(left.tapping, "흔적이 없으면 두드리지 않는다");

            TickUntil(rc, () => rc.Phase == CountdownPhase.Running && rc.StepIndex >= 100);
            BossChoreography.Hands(rc, out left, out right);
            Assert.IsTrue(right.holdingStamp);
            Assert.That(right.pos.y, Is.EqualTo(BossChoreography.StampUpY).Within(1e-4f), "도장 구간 전에는 들고 있다");

            bool sawWindow = false;
            while (rc.State == DealState.Countdown)
            {
                if (rc.StepIndex >= rc.StampStartStep && rc.CountdownSteps - rc.StepIndex >= BossChoreography.StampSlamSteps)
                {
                    BossChoreography.Hands(rc, out left, out right);
                    Assert.That(right.pos.y, Is.EqualTo(BossChoreography.StampHoverY).Within(0.0025f), "도장 구간 내내 도장이 종이에 닿을 듯 떠 있다");
                    sawWindow = true;
                }
                rc.Tick(0.05f);
            }
            Assert.IsTrue(sawWindow);

            // 3초가 끝나는 순간(도장 쾅)에는 종이에 닿아 있고, 히트스톱 동안 눌러 있다가 뗀다
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            BossChoreography.Hands(rc, out left, out right);
            Assert.IsTrue(right.holdingStamp);
            Assert.That(right.pos.y, Is.EqualTo(BossChoreography.StampDownY).Within(1e-4f), "찍은 채로 멈춘다");
            rc.Tick(0.2f);
            BossChoreography.Hands(rc, out left, out right);
            Assert.Greater(right.pos.y, BossChoreography.StampDownY + 0.02f, "도장을 뗀다");
            rc.Tick(0.1f);
            BossChoreography.Hands(rc, out left, out right);
            Assert.IsTrue(right.holdingStamp, "오른손은 도장을 쥔 채 물러난다");
            Assert.Greater(left.pos.x, BossChoreography.LeftRest.x + 0.2f, "왼손이 금괴를 잡으러 간다");
            rc.Tick(0.3f);
            BossChoreography.Hands(rc, out left, out right);
            Assert.IsFalse(right.holdingStamp, "0.54초에는 도장을 놓았다");
            Assert.IsTrue(left.taking);
        }

        [TestCase(250, 300)]
        [TestCase(100, 150)]        // 시계공: 1.5초
        public void Stamp_HoversThenSlams_ExactlyAtTheEnd(int start, int steps)
        {
            Assert.AreEqual(BossChoreography.StampUpY, BossChoreography.StampY(0, start, steps), 1e-5f);
            Assert.AreEqual(BossChoreography.StampUpY, BossChoreography.StampY(start - BossChoreography.StampDescendSteps, start, steps), 1e-5f);
            Assert.AreEqual(BossChoreography.StampHoverY, BossChoreography.StampY(start, start, steps), 1e-4f, "도장 구간이 시작될 때 종이 바로 위");
            Assert.AreEqual(BossChoreography.StampDownY, BossChoreography.StampY(steps, start, steps), 1e-4f, "3초가 끝나는 스텝에 닿는다");
            float top = -1f;
            for (int s = steps - BossChoreography.StampSlamSteps; s < steps; s++)
            {
                float y = BossChoreography.StampY(s, start, steps);
                Assert.Greater(y, BossChoreography.StampDownY, "끝나기 전에는 찍지 않는다: 스텝 " + s);
                top = Math.Max(top, y);
            }
            Assert.Greater(top, BossChoreography.StampHoverY + 0.03f, "내리찍기 전에 살짝 든다");
        }

        [Test]
        public void BossHand_KnocksWhenTraceIsTwoOrThree()
        {
            RunController rc = AtPlacement();
            First(rc, Lead, 0).trace = 1;
            First(rc, Cloth).trace = 1;
            PlaceR1(rc);
            string reason;
            rc.RingBell(out reason);
            Assert.AreEqual(2, rc.TraceSumAtBell);
            rc.Tick(0.5f);
            HandPose left, right;
            BossChoreography.Hands(rc, out left, out right);
            Assert.IsTrue(left.tapping);
            Assert.Less(left.pos.y, BossChoreography.PlayerPanHover.y);
        }

        [Test]
        public void BossHand_TakesBarsOnSuccess_BeforeCommit()
        {
            RunController rc = AtPlacement();
            PlaceR1(rc);
            string reason;
            rc.RingBell(out reason);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.That(BossChoreography.TakeProgress(rc), Is.EqualTo(0f));
            rc.Tick(0.7f);
            Assert.That(BossChoreography.TakeProgress(rc), Is.EqualTo(0.5f).Within(0.01f));
            HandPose left, right;
            BossChoreography.Hands(rc, out left, out right);
            Assert.IsTrue(left.taking, "왼손이 가져간다. 오른손은 기둥 너머에 있다");
            rc.Tick(0.3f);
            Assert.IsFalse(rc.Result.committed, "커밋(1.5초) 전에 다 가져간다");
            Assert.That(BossChoreography.TakeProgress(rc), Is.EqualTo(1f).Within(1e-4f));
            BossChoreography.Hands(rc, out left, out right);
            Assert.That(left.pos.x, Is.EqualTo(BossChoreography.TakeTarget.x).Within(1e-3f));
            Assert.That(left.pos.z, Is.EqualTo(BossChoreography.TakeTarget.z).Within(1e-3f));
            rc.Tick(0.4f);
            BossChoreography.Hands(rc, out left, out right);
            Assert.That(left.pos.x, Is.EqualTo(BossChoreography.LeftRest.x).Within(1e-4f), "금괴를 놓고 제자리로 돌아간다");
        }

        // ───────────── 붕괴 연출 ─────────────

        [Test]
        public void Collapse_OnSuccess_HiddenPropsFall_VisibleBarsStay()
        {
            RunController rc = AtPlacement();
            PlaceR1(rc);
            var uids = new List<int>();
            Assert.AreEqual(0, CollapsePlan.Collect(rc, uids), "판정 전에는 붕괴하지 않는다");
            string reason;
            rc.RingBell(out reason);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.AreEqual(3, CollapsePlan.Collect(rc, uids), "천과 납 두 개");
            Assert.IsFalse(uids.Contains(First(rc, FakeGold, 0).uid), "보스가 가져갈 금괴는 접시에 남는다");
            Assert.IsTrue(uids.Contains(First(rc, Cloth).uid));

            // 붕괴 연출은 결과를 바꾸지 않는다
            TickUntil(rc, () => rc.Result.committed);
            Assert.AreEqual(520, rc.bag.cashG);
            Assert.AreEqual(0, CollapsePlan.Collect(rc, uids), "커밋 뒤에는 저울이 비어 있다");
        }

        [Test]
        public void Collapse_OnFailure_EverythingFalls_ButNotWithoutCountdown()
        {
            RunController rc = AtPlacement();
            Place(rc, First(rc, FakeGold, 0), "A1");
            Place(rc, First(rc, FakeGold, 1), "A3", rotated: true);
            Place(rc, First(rc, Ice), "C1");
            string reason;
            rc.RingBell(out reason);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.AreNotEqual(DealOutcome.Success, rc.Result.outcome);
            var uids = new List<int>();
            Assert.AreEqual(3, CollapsePlan.Collect(rc, uids));

            RunController forfeit = AtPlacement();
            PlaceR1(forfeit);
            forfeit.Forfeit();
            Assert.AreEqual(0, CollapsePlan.Collect(forfeit, uids), "3초가 진행되지 않은 거래는 붕괴하지 않는다");
        }

        [Test]
        public void Collapse_ThenRewind_PutsEverythingBack()
        {
            // 납 없이 금괴만: 보스 쪽이 무거워 실패한다. 되감으면 붕괴는 없던 일이 된다.
            RunController rc = AtPlacement();
            Place(rc, First(rc, FakeGold, 0), "C1");
            Place(rc, First(rc, FakeGold, 1), "B3", rotated: true);
            int cash = rc.bag.cashG;
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.AreNotEqual(DealOutcome.Success, rc.Result.outcome);
            var uids = new List<int>();
            Assert.AreEqual(2, CollapsePlan.Collect(rc, uids));
            Assert.IsTrue(rc.CanRewind);

            rc.RequestRewind();
            TickUntil(rc, () => rc.State == DealState.Placement);
            Assert.AreEqual(0, CollapsePlan.Collect(rc, uids));
            Assert.AreEqual(2, rc.layout.placed.Count);
            Assert.AreEqual(cash, rc.bag.cashG);
        }

        [Test]
        public void Collapse_LaunchIsDeterministic_AndRecycleBelowMinusOneMetre()
        {
            Vec3f a = CollapsePlan.LaunchVelocity(42, 3), b = CollapsePlan.LaunchVelocity(42, 3), c = CollapsePlan.LaunchVelocity(42, 4);
            Assert.AreEqual(a.x, b.x);
            Assert.AreEqual(a.y, b.y);
            Assert.AreEqual(a.z, b.z);
            Assert.AreNotEqual(a.x, c.x);
            for (int i = 0; i < 16; i++)
            {
                Vec3f v = CollapsePlan.LaunchVelocity(9, i);
                Assert.That(v.x, Is.InRange(0.35f, 0.75f), "플레이어 접시 바깥쪽으로");
                Assert.That(v.y, Is.InRange(0.5f, 0.9f), "위로");
                Assert.That(v.z, Is.InRange(-0.25f, 0.25f));
            }
            Assert.IsFalse(CollapsePlan.ShouldRecycle(-0.99f));
            Assert.IsTrue(CollapsePlan.ShouldRecycle(-1.01f));
        }

        [Test]
        public void Collapse_BeamTiltsToHingeLimit()
        {
            Assert.That(CollapsePlan.BeamAngle(-10.2f, 0f), Is.EqualTo(-10.2f));
            Assert.That(CollapsePlan.BeamAngle(-10.2f, 0.5f), Is.EqualTo(-15f).Within(1e-4f));
            Assert.That(CollapsePlan.BeamAngle(10.1f, 2f), Is.EqualTo(15f).Within(1e-4f));
            Assert.That(CollapsePlan.BeamAngle(0.1f, 0.5f), Is.EqualTo(15f).Within(1e-4f), "수평이었으면 비워진 플레이어 접시가 올라간다");
        }

        // ───────────── 일시정지 ─────────────

        [Test]
        public void Pause_UserAndFocus()
        {
            var pause = new PauseState();
            Assert.IsFalse(pause.IsPaused);
            pause.ToggleUser();
            Assert.IsTrue(pause.IsPaused);
            pause.ToggleUser();
            Assert.IsFalse(pause.IsPaused);

            pause.OnFocusChanged(false, DealState.Maintenance);
            Assert.IsFalse(pause.IsPaused, "포커스 상실로 멈추는 것은 3초 도중뿐");
            pause.OnFocusChanged(false, DealState.Countdown);
            Assert.IsTrue(pause.ByFocus);
            pause.OnFocusChanged(true, DealState.Countdown);
            Assert.IsFalse(pause.IsPaused, "복귀하면 이어서 진행한다");

            pause.SetUser(true);
            pause.OnFocusChanged(true, DealState.Countdown);
            Assert.IsTrue(pause.IsPaused, "메뉴로 멈춘 것은 포커스가 돌아와도 풀리지 않는다");
            pause.Clear();
            Assert.IsFalse(pause.IsPaused);
        }

        [Test]
        public void Pause_NotTicking_FreezesEveryTimer()
        {
            // 멈춘 동안에는 Tick을 부르지 않는다: 정비 60초도, 3초 스텝도 그대로다
            RunController rc = AtPlacement();
            PlaceR1(rc);
            string reason;
            rc.RingBell(out reason);
            TickUntil(rc, () => rc.StepIndex >= 120);
            int step = rc.StepIndex;
            float theta = rc.CurrentThetaDeg;
            Assert.AreEqual(step, rc.StepIndex);
            Assert.AreEqual(theta, rc.CurrentThetaDeg);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome, "멈췄다 이어 가도 결과는 같다");
            rc.ConfirmResult();
            float left = rc.MaintenanceTimeLeft;
            Assert.AreEqual(left, rc.MaintenanceTimeLeft);
            rc.Tick(1f);
            Assert.That(rc.MaintenanceTimeLeft, Is.EqualTo(left - 1f).Within(1e-3f));
        }
    }
}
