using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>숏츠용 핵심 연출 5가지의 박자와 크기 (2단계 명세 4.1). 화면과 소리로 옮기는 쪽은 Unity 테스트가 본다.</summary>
    public class FxTests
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

        static void Place(RunController rc, ItemInstance it, string cell, bool rotated = false)
        {
            int col, row;
            Bench.Cell(cell, out col, out row);
            string reason;
            Assert.IsTrue(rc.TryPlace(it.uid, col, row, rotated, 1, out reason), cell + ": " + reason);
        }

        /// <summary>R1의 기준 해: 천 아래 납 둘, 금괴 둘. 성사한다.</summary>
        static void PlaceR1(RunController rc)
        {
            Place(rc, First(rc, Cloth), "A1");
            Place(rc, First(rc, FakeGold, 0), "C1");
            Place(rc, First(rc, FakeGold, 1), "B3", rotated: true);
            Place(rc, First(rc, Lead, 0), "A1");
            Place(rc, First(rc, Lead, 1), "B1");
        }

        static void Ring(RunController rc)
        {
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
        }

        static void TickUntil(RunController rc, Func<bool> done)
        {
            float t = 0f;
            while (!done())
            {
                rc.Tick(0.01f);
                t += 0.01f;
                Assert.Less(t, 60f, "상태가 넘어가지 않는다: " + rc.State);
            }
        }

        // ───────────── 1. 3초 카운트다운 ─────────────

        [Test]
        public void Countdown_Vignette_And_Fov_FollowTheSteps()
        {
            RunController rc = AtPlacement();
            Assert.AreEqual(0f, CountdownFx.Level(rc), "배치에서는 조여 오지 않는다");
            PlaceR1(rc);
            Ring(rc);
            Assert.AreEqual(0f, CountdownFx.Level(rc), "보스 검사 0.8초 동안에도 아직이다");

            TickUntil(rc, () => rc.Phase == CountdownPhase.Running && rc.StepIndex >= 150);
            float half = CountdownFx.Level(rc);
            Assert.AreEqual(rc.StepIndex / 300f, half, 1e-5f);
            Assert.AreEqual(0.35f * half, CountdownFx.Vignette(half), 1e-5f);
            Assert.AreEqual(40f - 4f * half, CountdownFx.FovDeg(40f, half), 1e-4f);

            // 끝: 비네트 35%, 시야각 36°
            Assert.AreEqual(0.35f, CountdownFx.Vignette(1f), 1e-6f);
            Assert.AreEqual(36f, CountdownFx.FovDeg(40f, 1f), 1e-5f);
            // 창이 좁아 시야각을 넓힌 화면에서도 같은 4°를 좁힌다
            Assert.AreEqual(46f, CountdownFx.FovDeg(50f, 1f), 1e-5f);

            // 판정 화면에 들어서면 0.3초에 풀린다
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.Greater(CountdownFx.Level(rc), 0.9f);
            rc.Tick(0.15f);
            Assert.AreEqual(0.5f, CountdownFx.Level(rc), 0.05f);
            rc.Tick(0.2f);
            Assert.AreEqual(0f, CountdownFx.Level(rc), 1e-6f);
        }

        [Test]
        public void Countdown_Heartbeat_Goes60To150Bpm()
        {
            Assert.AreEqual(60f, CountdownFx.Bpm(0f, 3f), 1e-4f);
            Assert.AreEqual(105f, CountdownFx.Bpm(1.25f, 3f), 1e-3f);
            Assert.AreEqual(150f, CountdownFx.Bpm(2.5f, 3f), 1e-3f);
            Assert.AreEqual(150f, CountdownFx.Bpm(2.9f, 3f), 1e-4f);
            // 2.5초까지 4.375번, 3초까지 5.625번 뛴다
            Assert.AreEqual(4.375f, CountdownFx.Beats(2.5f, 3f), 1e-4f);
            Assert.AreEqual(5.625f, CountdownFx.Beats(3f, 3f), 1e-4f);

            var beats = new List<int>();
            for (int s = 0; s < 300; s++)
                if (CountdownFx.IsBeatStep(s, 300, 250)) beats.Add(s);
            Console.WriteLine("[연출] 심박이 뛰는 스텝: " + string.Join(", ", beats));
            Assert.AreEqual(new[] { 0, 81, 141, 191, 235, 275 }, beats.ToArray());
            for (int i = 2; i < beats.Count; i++)
                Assert.Less(beats[i] - beats[i - 1], beats[i - 1] - beats[i - 2] + 1, "박동 간격은 줄어들기만 한다");
        }

        [Test]
        public void Countdown_Silence_IsTenStepsFromTheStampWindow()
        {
            Assert.IsFalse(CountdownFx.IsSilentStep(249, 250));
            for (int s = 250; s < 260; s++) Assert.IsTrue(CountdownFx.IsSilentStep(s, 250), "스텝 " + s);
            Assert.IsFalse(CountdownFx.IsSilentStep(260, 250));
            // 무음 구간에서는 심장도 뛰지 않는다
            for (int s = 250; s < 260; s++) Assert.IsFalse(CountdownFx.IsBeatStep(s, 300, 250));
            // 시계공: 1.5초 거래의 도장 구간은 스텝 100에서 시작한다
            Assert.IsTrue(CountdownFx.IsSilentStep(100, 100));
            Assert.IsFalse(CountdownFx.IsSilentStep(110, 100));
            Assert.AreEqual(150f, CountdownFx.Bpm(1.25f, 1.5f), 1e-3f, "1.5초 거래는 1.25초에 150 BPM");
        }

        [Test]
        public void Countdown_LowPass_OnlyWhileTheThreeSecondsRun()
        {
            RunController rc = AtPlacement();
            Assert.AreEqual(CountdownFx.OpenHz, CountdownFx.LowPassCutoffHz(rc));
            PlaceR1(rc);
            Ring(rc);
            TickUntil(rc, () => rc.Phase == CountdownPhase.Running);
            Assert.AreEqual(1000f, CountdownFx.LowPassCutoffHz(rc));
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.AreEqual(CountdownFx.OpenHz, CountdownFx.LowPassCutoffHz(rc));
        }

        // ───────────── 2. 도장 쾅과 0.5초 붕괴 ─────────────

        [Test]
        public void Impact_HitStop_ThenSlowMotion_ThenNormal()
        {
            Assert.AreEqual(0f, ImpactFx.TimeScale(0f));
            Assert.AreEqual(0f, ImpactFx.TimeScale(0.079f));
            Assert.AreEqual(0.3f, ImpactFx.TimeScale(0.08f));
            Assert.AreEqual(0.3f, ImpactFx.TimeScale(0.57f));
            Assert.AreEqual(1f, ImpactFx.TimeScale(0.58f));

            Assert.AreEqual(0f, ImpactFx.FxTime(0.08f), 1e-6f);
            Assert.AreEqual(0.075f, ImpactFx.FxTime(0.33f), 1e-5f);
            Assert.AreEqual(0.15f, ImpactFx.FxTime(0.58f), 1e-5f, "0.5초 동안 0.3배속이면 0.15초 분량이 흐른다");
            Assert.AreEqual(0.57f, ImpactFx.FxTime(1.0f), 1e-5f);
            // 시간은 거꾸로 가지 않는다
            float before = 0f;
            for (float t = 0f; t < 1.2f; t += 0.01f)
            {
                float now = ImpactFx.FxTime(t);
                Assert.GreaterOrEqual(now, before);
                before = now;
            }
        }

        [Test]
        public void Impact_Shake_Is4cm_AndGoneIn300ms()
        {
            Assert.AreEqual(0.04f, ImpactFx.ShakeAmplitude(0f), 1e-6f);
            Assert.AreEqual(0.02f, ImpactFx.ShakeAmplitude(0.15f), 1e-6f);
            Assert.AreEqual(0f, ImpactFx.ShakeAmplitude(0.3f), 1e-6f);
            float largest = 0f;
            for (float t = 0f; t < 0.4f; t += 0.002f)
            {
                Vec3f o = ImpactFx.ShakeOffset(t, 20261220u);
                float len = (float)Math.Sqrt(o.x * o.x + o.y * o.y);
                Assert.LessOrEqual(len, ImpactFx.ShakeAmplitude(t) + 1e-6f, "t = " + t);
                if (len > largest) largest = len;
                Vec3f again = ImpactFx.ShakeOffset(t, 20261220u);
                Assert.AreEqual(o.x, again.x);
                Assert.AreEqual(o.y, again.y);
            }
            Assert.Greater(largest, 0.02f, "실제로 흔들린다");
            Vec3f after = ImpactFx.ShakeOffset(0.31f, 20261220u);
            Assert.AreEqual(0f, after.x);
            Assert.AreEqual(0f, after.y);
        }

        [Test]
        public void Impact_Applies_OnlyWhenTheCountdownRan()
        {
            // 포기: 3초가 없었으니 충격도 없다
            RunController rc = AtPlacement();
            Assert.IsTrue(rc.Forfeit());
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            Assert.IsFalse(ImpactFx.Applies(rc));
            Assert.IsFalse(ImpactFx.Stamped(rc));

            // 성사: 도장이 찍혔고, 성사여도 붕괴 연출을 재생한다
            rc = AtPlacement();
            PlaceR1(rc);
            Ring(rc);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.IsTrue(ImpactFx.Applies(rc));
            Assert.IsTrue(ImpactFx.Stamped(rc));

            // 3초 도중 붕괴: 충격과 슬로모는 있지만 도장은 내려오지 않았다
            rc = AtPlacement();
            Place(rc, First(rc, FakeGold, 0), "A1");
            Place(rc, First(rc, FakeGold, 1), "A3", rotated: true);
            Place(rc, First(rc, Ice), "C1");
            Ring(rc);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Console.WriteLine("[연출] 기운 저울: " + rc.Result.outcome + ", " + rc.Result.stepsRun + "스텝");
            Assert.IsTrue(ImpactFx.Applies(rc));
            Assert.AreEqual(rc.Result.outcome != DealOutcome.Collapse, ImpactFx.Stamped(rc));
            Assert.AreEqual(rc.Result.stepsRun >= 300, ImpactFx.Stamped(rc));
        }

        // ───────────── 3. 내구도 1 경고 ─────────────

        [Test]
        public void Wear_Pulse_Is2Hz()
        {
            Assert.AreEqual(0f, WearFx.Pulse(0f), 1e-6f);
            Assert.AreEqual(1f, WearFx.Pulse(0.25f), 1e-5f);
            Assert.AreEqual(0f, WearFx.Pulse(0.5f), 1e-5f);
            Assert.AreEqual(1f, WearFx.Pulse(0.75f), 1e-5f);
            Assert.IsTrue(WearFx.Active(DealState.Placement));
            Assert.IsTrue(WearFx.Active(DealState.Maintenance));
            Assert.IsFalse(WearFx.Active(DealState.Countdown));
            Assert.IsFalse(WearFx.Active(DealState.CollapseJudge));
        }

        [Test]
        public void Wear_Outline_IsAThinBandThatPulsesRed()
        {
            // 2단계 명세 4.1: 소품 외곽선이 2 Hz로 붉게 뛴다. 띠의 폭은 소품 크기와 상관없이 한쪽 4 mm
            Assert.AreEqual(1f + 2f * 0.004f / 0.052f, WearFx.OutlineScale(0.052f), 1e-6f);
            Assert.AreEqual(1f + 2f * 0.004f / 0.112f, WearFx.OutlineScale(0.112f), 1e-6f);
            Assert.AreEqual(1f, WearFx.OutlineScale(0f), "크기가 없는 축은 그대로");
            Assert.AreEqual(1f, WearFx.OutlineScale(float.NaN));
            float small = 0.036f * (WearFx.OutlineScale(0.036f) - 1f) * 0.5f, big = 0.112f * (WearFx.OutlineScale(0.112f) - 1f) * 0.5f;
            Assert.AreEqual(small, big, 1e-6f, "크기가 달라도 띠의 폭이 같다");
            // 색: 맥동이 0이어도 어두운 붉은 띠는 남고(어느 소품인지 보인다), 맥동이 1이면 밝은 붉은색
            Vec3f dark = WearFx.OutlineRgb(0f), bright = WearFx.OutlineRgb(0.25f);
            Assert.Greater(dark.x, 0.3f);
            Assert.Greater(bright.x, 0.95f);
            Assert.Greater(bright.x, bright.y * 5f);
            Assert.Greater(bright.x, bright.z * 5f);
            Assert.AreEqual(dark.x, WearFx.OutlineRgb(0.5f).x, 1e-5f, "2 Hz: 0.5초마다 같은 색");
        }

        [Test]
        public void Wear_Warns_AtDurabilityOne_AndCountsRampageOnThePan()
        {
            RunController rc = AtPlacement();
            ItemInstance ice = First(rc, Ice);
            ItemInstance lead = First(rc, Lead);
            Assert.IsFalse(WearFx.Warns(ice), "새 소품에는 경고가 없다");
            Assert.AreEqual(0, WearFx.RampageOnPan(rc));

            ice.durability = 1;
            lead.durability = 1;
            Assert.IsTrue(WearFx.Warns(ice));
            Assert.IsTrue(WearFx.Warns(lead), "폭주가 없는 소품도 다음에 부서지니 경고한다");
            Assert.AreEqual(0, WearFx.RampageOnPan(rc), "가방에만 있으면 종에 점이 붙지 않는다");

            Place(rc, ice, "A1");
            Place(rc, lead, "B1");
            Assert.AreEqual(1, WearFx.RampageOnPan(rc), "저울 위의 폭주 소품은 얼음 하나다 (납은 폭주가 없다)");
            Assert.AreEqual(1, WearFx.Dots(1));
            Assert.AreEqual(WearFx.MaxDots, WearFx.Dots(40));
            Assert.AreEqual(0, WearFx.Dots(-1));
        }

        // ───────────── 4. 되감기 ─────────────

        [Test]
        public void Rewind_Flash_IsTheLastTenthOfASecond()
        {
            Assert.AreEqual(0f, RewindFx.FlashAlpha(0.3f, 0.6f));
            Assert.AreEqual(0f, RewindFx.FlashAlpha(0.49f, 0.6f));
            Assert.AreEqual(1f, RewindFx.FlashAlpha(0.55f, 0.6f), 1e-4f);
            Assert.AreEqual(0f, RewindFx.FlashAlpha(0.6f, 0.6f), 1e-4f);
            Assert.AreEqual(0f, RewindFx.FlashAlpha(0.7f, 0.6f));
            // 3초를 0.2초만 돌리고 되감으면 재생이 0.04초뿐이다: 그 전체가 플래시다
            Assert.AreEqual(1f, RewindFx.FlashAlpha(0.02f, 0.04f), 1e-4f);
        }

        [Test]
        public void Rewind_Effect_OnlyDuringPlayback_AndTheTensionUnwinds()
        {
            RunController rc = AtPlacement();
            PlaceR1(rc);
            Assert.IsFalse(RewindFx.Active(rc));
            Assert.AreEqual(1f, RewindFx.Saturation(rc));
            Assert.AreEqual(0f, RewindFx.ChromaticNow(rc));

            Ring(rc);
            TickUntil(rc, () => rc.Phase == CountdownPhase.Running && rc.StepIndex >= 280);
            Assert.IsFalse(RewindFx.Active(rc));
            float tight = CountdownFx.Level(rc);

            rc.RequestRewind();
            rc.Tick(0.01f);
            Assert.IsTrue(RewindFx.Active(rc));
            Assert.AreEqual(0.6f, RewindFx.Saturation(rc), 1e-6f, "채도 −40%");
            Assert.AreEqual(0.6f, RewindFx.ChromaticNow(rc), 1e-6f);
            var rig = new NoirRig();
            LightPlan.Apply(rc, rig, 1f);
            Assert.That(rig.Fx.x, Is.InRange(0.004f, 0.015f), "셰이더에 넘기는 색 갈라짐은 화면 폭의 1% 안팎이다");
            Assert.AreEqual(0.56f, rc.RewindPlaybackSec, 0.011f, "280스텝을 5배속으로 되감는다");

            // 거꾸로 재생하는 동안 비네트와 시야각도 거꾸로 풀린다
            rc.Tick(0.2f);
            float mid = CountdownFx.Level(rc);
            Assert.Less(mid, tight);
            Assert.Greater(mid, 0f);
            Assert.AreEqual(0f, RewindFx.FlashAlpha(rc), "아직 끝의 0.1초가 아니다");

            // 끝의 0.1초: 화이트 플래시
            float left = rc.RewindPlaybackSec - rc.StateTime;
            rc.Tick(left - 0.05f);
            Assert.Greater(RewindFx.FlashAlpha(rc), 0.9f);

            rc.Tick(0.1f);
            Assert.AreEqual(DealState.Placement, rc.State);
            Assert.IsFalse(RewindFx.Active(rc));
            Assert.AreEqual(0f, RewindFx.FlashAlpha(rc));
            Assert.AreEqual(0f, CountdownFx.Level(rc));
        }

        // ───────────── 5. 보스 양손 리액션 ─────────────

        [Test]
        public void Boss_Knock_IsThreeTaps()
        {
            Assert.AreEqual(0, BossFx.KnocksBy(0.39f));
            Assert.AreEqual(1, BossFx.KnocksBy(0.40f));
            Assert.AreEqual(2, BossFx.KnocksBy(0.54f));
            Assert.AreEqual(3, BossFx.KnocksBy(0.68f));
            Assert.AreEqual(3, BossFx.KnocksBy(2f));
            Assert.AreEqual(0f, BossFx.KnockDip(0.3f));
            Assert.AreEqual(0f, BossFx.KnockDip(0.4f), 1e-5f);
            Assert.AreEqual(1f, BossFx.KnockDip(0.4f + 0.4f / 6f), 1e-4f, "한 번 두드릴 때마다 끝까지 내려간다");
            Assert.AreEqual(0f, BossFx.KnockDip(0.8f));
        }

        [Test]
        public void Boss_Knocks_ThePan_WhenTraceIsTwo()
        {
            RunController rc = AtPlacement();
            PlaceR1(rc);
            rc.boss.traceKnockAt = 0;       // 흔적이 없어도 두드리게 해서 손만 본다
            Ring(rc);
            rc.Tick(0.47f);
            HandPose left, right;
            BossChoreography.Hands(rc, out left, out right);
            Assert.IsTrue(left.tapping);
            Assert.Less(left.pos.y, BossChoreography.PlayerPanHover.y - 0.02f, "두드리는 손이 접시로 내려가 있다");
        }

        [Test]
        public void Boss_Snatches_TheCloth_WhenTraceIsFour()
        {
            RunController rc = AtPlacement();
            PlaceR1(rc);
            rc.boss.traceUncoverAt = 0;     // 흔적이 없어도 천을 벗기게 한다
            Ring(rc);
            TickUntil(rc, () => rc.Phase == CountdownPhase.Running);
            Assert.IsTrue(rc.ClothStripped);
            rc.Tick(0.1f);
            HandPose left, right;
            BossChoreography.Hands(rc, out left, out right);
            Assert.IsTrue(left.snatching, "천을 잡아채 물러나는 중이다");
            Assert.Greater(left.pos.y, BossChoreography.LeftRest.y, "천을 들고 위로 호를 그린다");

            rc.Tick(0.3f);
            BossChoreography.Hands(rc, out left, out right);
            Assert.IsFalse(left.snatching, "0.25초 뒤에는 제자리다");
            Assert.AreEqual(BossChoreography.LeftRest.x, left.pos.x, 1e-5f);
            Assert.IsTrue(right.holdingStamp, "오른손은 그동안에도 도장을 들고 있다");
        }

        [Test]
        public void Boss_SnapsFingers_AtSuspicion75()
        {
            Assert.AreEqual(1, BossFx.SnapsBy(0f));
            Assert.AreEqual(2, BossFx.SnapsBy(0.18f));
            Assert.AreEqual(2, BossFx.SnapsBy(1.19f));
            Assert.AreEqual(3, BossFx.SnapsBy(1.2f));
            Assert.AreEqual(1f, BossFx.SnapPulse(0f), 1e-6f);
            Assert.AreEqual(0f, BossFx.SnapPulse(0.1f), 1e-6f);
            Assert.AreEqual(1f, BossFx.SnapPulse(0.18f), 1e-4f);
            Assert.AreEqual(0f, BossFx.SnapPulse(0.6f), 1e-6f);

            RunController rc = AtPlacement();
            HandPose left, right;
            rc.DebugSetSuspicion(74);
            Assert.IsFalse(BossFx.Snapping(rc));
            BossChoreography.Hands(rc, out left, out right);
            Assert.IsFalse(right.snapping);
            Assert.AreEqual(BossChoreography.RightRest.y, right.pos.y, 1e-6f);

            rc.DebugSetSuspicion(75);
            Assert.IsTrue(BossFx.Snapping(rc));
            BossChoreography.Hands(rc, out left, out right);
            Assert.IsTrue(right.snapping);
            Assert.Greater(right.pos.y, BossChoreography.RightRest.y, "튕기는 순간 손이 들린다");

            // 3초 동안에는 튕기지 않는다: 도장을 든다
            PlaceR1(rc);
            Ring(rc);
            Assert.IsFalse(BossFx.Snapping(rc));
        }

        [Test]
        public void Boss_Presents_TheCounter_InTheDealIntro()
        {
            RunController rc = NewRun();
            Assert.AreEqual(CounterKind.None, BossFx.Presenting(rc), "카운터가 꺼져 있으면 꺼낼 것이 없다");
            HandPose left, right;
            BossChoreography.Hands(rc, out left, out right);
            Assert.AreEqual(CounterKind.None, left.presenting);

            rc.DebugForceCounter();
            Assert.AreEqual(DealState.DealIntro, rc.State);
            rc.Tick(0.5f);
            Assert.AreEqual(CounterKind.HeatLamp, BossFx.Presenting(rc));
            BossChoreography.Hands(rc, out left, out right);
            Assert.AreEqual(CounterKind.HeatLamp, left.presenting);
            Vec3f spot = BossFx.PresentSpot(CounterKind.HeatLamp);
            Assert.AreEqual(spot.x, left.pos.x, 1e-5f, "0.3~0.8초에는 백열등 자리에 손이 가 있다");
            Assert.AreEqual(spot.y, left.pos.y, 1e-5f);

            rc.Tick(0.7f);
            Assert.AreEqual(CounterKind.None, BossFx.Presenting(rc), "1.1초에 손이 돌아온다");
            BossChoreography.Hands(rc, out left, out right);
            Assert.AreEqual(BossChoreography.LeftRest.x, left.pos.x, 1e-5f);

            Assert.AreEqual(0f, BossFx.PresentReach(0f));
            Assert.AreEqual(1f, BossFx.PresentReach(0.5f));
            Assert.AreEqual(0f, BossFx.PresentReach(1.1f));
            // 카운터 다섯 가지의 자리는 서로 다르다
            var kinds = new[] { CounterKind.HeatLamp, CounterKind.Stethoscope, CounterKind.WoodPlank, CounterKind.HolyFire, CounterKind.SealTopTwoTags };
            for (int i = 0; i < kinds.Length; i++)
                for (int j = i + 1; j < kinds.Length; j++)
                {
                    Vec3f a = BossFx.PresentSpot(kinds[i]), b = BossFx.PresentSpot(kinds[j]);
                    Assert.Greater(Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y) + Math.Abs(a.z - b.z), 0.05f, kinds[i] + " / " + kinds[j]);
                }
        }

        [Test]
        public void Cue_Crossed_DoesNotMissOrRepeat()
        {
            Assert.IsTrue(FxCue.Crossed(0.38f, 0.42f, 0.4f));
            Assert.IsFalse(FxCue.Crossed(0.42f, 0.46f, 0.4f), "한 번 지난 시점은 다시 울리지 않는다");
            Assert.IsFalse(FxCue.Crossed(0.30f, 0.38f, 0.4f));
            Assert.IsTrue(FxCue.Crossed(0.38f, 0.40f, 0.4f));
            // 상태가 바뀌어 시각이 0으로 돌아갔다: 0초의 소리는 낸다
            Assert.IsTrue(FxCue.Crossed(2.4f, 0.02f, 0f));
            Assert.IsFalse(FxCue.Crossed(2.4f, 0.02f, 0.4f));
        }

        // ───────────── 소리 ─────────────

        [Test]
        public void Synth_EverySound_IsFiniteBoundedAndRepeatable()
        {
            Assert.AreEqual(FxSynth.SoundCount, Enum.GetValues(typeof(FxSound)).Length);
            foreach (FxSound sound in Enum.GetValues(typeof(FxSound)))
            {
                float[] a = FxSynth.Make(sound);
                float[] b = FxSynth.Make(sound);
                Assert.Greater(a.Length, FxSynth.SampleRate / 50, sound + ": 너무 짧다");
                // 배경 소리와 3초의 긴장은 길이가 곧 쓰임새다. 나머지는 2초를 넘지 않는다
                if (!FxSynth.IsLoop(sound) && sound != FxSound.Riser) Assert.Less(a.Length, FxSynth.SampleRate * 2, sound + ": 너무 길다");
                float peak = FxSynth.Peak(a);
                Assert.Greater(peak, 0.3f, sound + ": 소리가 난다");
                Assert.LessOrEqual(peak, 1f, sound + ": 클리핑하지 않는다");
                Assert.AreEqual(a.Length, b.Length);
                for (int i = 0; i < a.Length; i++)
                {
                    Assert.IsFalse(float.IsNaN(a[i]) || float.IsInfinity(a[i]), sound + " 샘플 " + i);
                    if (a[i] != b[i]) Assert.Fail(sound + ": 만들 때마다 달라진다 (샘플 " + i + ")");
                }
            }
        }

        [Test]
        public void Synth_Stamp_HasThe50HzSubBass()
        {
            float[] stamp = FxSynth.Make(FxSound.StampImpact);
            float sub = FxSynth.Magnitude(stamp, 50f);
            Console.WriteLine("[연출] 도장 소리 성분: 50 Hz " + sub.ToString("0.0000") + ", 200 Hz " + FxSynth.Magnitude(stamp, 200f).ToString("0.0000")
                + ", 1 kHz " + FxSynth.Magnitude(stamp, 1000f).ToString("0.0000"));
            Assert.Greater(sub, 5f * FxSynth.Magnitude(stamp, 200f));
            Assert.Greater(sub, 20f * FxSynth.Magnitude(stamp, 1000f));
            Assert.Greater(sub, 3f * FxSynth.Magnitude(stamp, 25f));
            Assert.Greater(sub, 3f * FxSynth.Magnitude(stamp, 100f));
        }

        [Test]
        public void Synth_LowPass1kHz_KeepsTheHeartbeat_AndDullsTheRest()
        {
            // 심박은 100 Hz 아래가 주성분이다
            float[] beat = FxSynth.Make(FxSound.Heartbeat);
            Assert.Greater(FxSynth.Magnitude(beat, 55f), 10f * FxSynth.Magnitude(beat, 1000f));

            // 손가락 튕김(2.4 kHz)은 1 kHz 로우패스를 거치면 절반 아래로 준다
            float[] snap = FxSynth.Make(FxSound.Snap);
            float[] dull = FxSynth.LowPass(snap, CountdownFx.LowPassHz);
            float before = FxSynth.Magnitude(snap, 2400f), after = FxSynth.Magnitude(dull, 2400f);
            Console.WriteLine("[연출] 1 kHz 로우패스: 2.4 kHz 성분 " + before.ToString("0.0000") + " → " + after.ToString("0.0000"));
            Assert.Less(after, 0.5f * before);
            // 같은 필터가 낮은 소리는 거의 그대로 둔다
            float[] beatDull = FxSynth.LowPass(beat, CountdownFx.LowPassHz);
            Assert.Greater(FxSynth.Magnitude(beatDull, 55f), 0.9f * FxSynth.Magnitude(beat, 55f));
        }

        [Test]
        public void Synth_Heartbeat_KeepsTheLowThump_AndCarriesOvertonesForSmallSpeakers()
        {
            // 휴대폰과 노트북 스피커는 100 Hz 아래를 거의 내지 못한다. 밑음만 있으면 숏츠에서 심박이 안 들린다
            float[] beat = FxSynth.Make(FxSound.Heartbeat);
            float above100 = FxSynth.BandShare(beat, 100f, 4000f), above150 = FxSynth.BandShare(beat, 150f, 4000f);
            Console.WriteLine("[연출] 심박 에너지: 100 Hz 위 " + (above100 * 100f).ToString("0") + "%, 150 Hz 위 " + (above150 * 100f).ToString("0") + "%");
            Assert.Greater(above100, 0.2f, "100 Hz 위가 5분의 1은 넘어야 작은 스피커에서 들린다");
            Assert.Greater(above150, 0.05f);
            Assert.Less(above100, 0.5f, "그래도 주성분은 100 Hz 아래의 쿵 소리다");
            Assert.Greater(FxSynth.Magnitude(beat, 55f), FxSynth.Magnitude(beat, 110f), "밑음이 2배음보다 크다");
        }

        [Test]
        public void Synth_EverySound_StaysBelowFullScale_AndEndsQuietly()
        {
            for (int i = 0; i < FxSynth.SoundCount; i++)
            {
                var sound = (FxSound)i;
                float[] b = FxSynth.Make(sound);
                Assert.Greater(b.Length, 0, sound.ToString());
                float peak = 0f;
                for (int k = 0; k < b.Length; k++)
                {
                    Assert.IsFalse(float.IsNaN(b[k]) || float.IsInfinity(b[k]), sound + ": 숫자가 아닌 샘플 " + k);
                    peak = Math.Max(peak, Math.Abs(b[k]));
                }
                Assert.LessOrEqual(peak, 0.951f, sound + ": 넘치지 않는다");
                Assert.GreaterOrEqual(peak, 0.4f, sound + ": 너무 작지 않다");
                // 끝이 큰 값에서 잘리면 딸깍 소리가 난다. 배경 소리는 끝이 처음으로 이어지면 된다 (SoundMixTests가 본다)
                if (!FxSynth.IsLoop(sound)) Assert.Less(Math.Abs(b[b.Length - 1]), 0.05f, sound + ": 끝이 0 가까이에서 끝난다");
            }
            // 되감기 소리는 0.6초에서 자르므로 양 끝 5 ms를 줄여 둔다
            float[] scrub = FxSynth.Make(FxSound.TapeScrub);
            Assert.AreEqual(0f, scrub[0]);
            int edge = (int)(FxSynth.EdgeFadeSec * FxSynth.SampleRate);
            float lastMs = 0f;
            for (int k = scrub.Length - edge / 5; k < scrub.Length; k++) lastMs = Math.Max(lastMs, Math.Abs(scrub[k]));
            Assert.Less(lastMs, 0.2f, "마지막 1 ms");
        }

        [Test]
        public void Synth_Reverse_AndLengths_MatchTheChoreography()
        {
            float[] beat = FxSynth.Make(FxSound.Heartbeat);
            float[] back = FxSynth.Reverse(beat);
            Assert.AreEqual(beat[0], back[back.Length - 1]);
            float[] again = FxSynth.Reverse(back);
            for (int i = 0; i < beat.Length; i++) Assert.AreEqual(beat[i], again[i]);

            // 되감기 소리는 재생 길이 0.6초, 두드림은 검사의 0.4초 박자, 천 소리는 잡아채는 0.25초에 맞춘다
            Assert.AreEqual(0.6f, FxSynth.Make(FxSound.TapeScrub).Length / (float)FxSynth.SampleRate, 0.001f);
            Assert.AreEqual(0.48f, FxSynth.Make(FxSound.Knock).Length / (float)FxSynth.SampleRate, 0.001f);
            Assert.AreEqual(0.30f, FxSynth.Make(FxSound.ClothSwish).Length / (float)FxSynth.SampleRate, 0.001f);

            // 카운터 다섯 가지는 효과음이 서로 다르다
            var seen = new HashSet<FxSound>();
            var kinds = new[] { CounterKind.HeatLamp, CounterKind.Stethoscope, CounterKind.WoodPlank, CounterKind.HolyFire, CounterKind.SealTopTwoTags };
            foreach (CounterKind kind in kinds) Assert.IsTrue(seen.Add(FxSynth.CounterSound(kind)), kind.ToString());
        }
    }
}
