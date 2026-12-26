using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>저울 시각: 바늘과 눈금판, 흔들림 표시, 무게중심 자, 화면 아래 게이지의 글과 방향.</summary>
    public class ScaleDialTests
    {
        [Test]
        public void Needle_LeansTowardTheHeavySide_LikeTheBeam()
        {
            // 양수 각도는 보스 쪽(−x)이 내려가는 것이다 (프리뷰의 부호). 바늘은 위로 뻗어 있으니 끝이 −x로 간다
            Vec3f level = ScaleDial.NeedleTip(0f);
            Assert.AreEqual(0f, level.x, 1e-6f);
            Assert.AreEqual(ScaleDial.NeedleLength, level.y, 1e-6f);
            Assert.Less(ScaleDial.NeedleTip(3f).x, 0f, "보스 쪽이 무거우면 바늘이 왼쪽으로");
            Assert.Greater(ScaleDial.NeedleTip(-3f).x, 0f, "내 쪽이 무거우면 오른쪽으로");
            Assert.AreEqual(-ScaleDial.NeedleTip(3f).x, ScaleDial.NeedleTip(-3f).x, 1e-6f);

            // 빔을 그리는 회전(z축으로 θ)을 피벗 위의 점 (0, L)에 걸면 같은 자리가 나온다
            double a = 7.5 * Math.PI / 180.0;
            Vec3f tip = ScaleDial.NeedleTip(7.5f);
            Assert.AreEqual(-ScaleDial.NeedleLength * Math.Sin(a), tip.x, 1e-5);
            Assert.AreEqual(ScaleDial.NeedleLength * Math.Cos(a), tip.y, 1e-5);

            // 경첩이 막는 ±15° 밖으로는 그리지 않고, 계산이 안 된 값은 수평으로 본다
            Assert.AreEqual(ScaleDial.NeedleTip(15f).x, ScaleDial.NeedleTip(40f).x);
            Assert.AreEqual(0f, ScaleDial.NeedleTip(float.NaN).x);
        }

        [Test]
        public void Dial_ZonesUseTheJudgingValues()
        {
            var rules = PrototypeContent.Moneylender();
            float tol = rules.toleranceDeg, collapse = rules.collapseDeg;
            Assert.AreEqual(3f, tol);
            Assert.AreEqual(10f, collapse);
            Assert.AreEqual(DialZone.Band, ScaleDial.ZoneOf(0f, tol, collapse));
            Assert.AreEqual(DialZone.Band, ScaleDial.ZoneOf(-3f, tol, collapse), "띠의 끝은 안이다 (판정과 같다)");
            Assert.AreEqual(DialZone.Between, ScaleDial.ZoneOf(3.01f, tol, collapse));
            Assert.AreEqual(DialZone.Between, ScaleDial.ZoneOf(10f, tol, collapse), "붕괴는 그 각도를 넘어야 한다");
            Assert.AreEqual(DialZone.Collapse, ScaleDial.ZoneOf(-10.01f, tol, collapse));
            // 시계공의 띠는 ±1.2°
            Assert.AreEqual(DialZone.Between, ScaleDial.ZoneOf(1.3f, PrototypeContent.Rules().watchToleranceDeg, collapse));

            // 눈금은 −15°부터 +15°까지 5°마다 일곱 개
            Assert.AreEqual(7, ScaleDial.TickCount);
            Assert.AreEqual(-15f, ScaleDial.TickDeg(0));
            Assert.AreEqual(0f, ScaleDial.TickDeg(3));
            Assert.AreEqual(15f, ScaleDial.TickDeg(6));

            // 띠 조각: 가운데는 눈금 띠의 가운데 반지름, 길이는 그 호의 현
            float mid = ScaleDial.DialRadius + ScaleDial.BandThickness * 0.5f;
            Vec3f c = ScaleDial.SegmentCenter(-3f, 3f);
            Assert.AreEqual(0f, c.x, 1e-6f);
            Assert.AreEqual(mid, c.y, 1e-6f);
            Assert.AreEqual(2.0 * mid * Math.Sin(3.0 * Math.PI / 180.0), ScaleDial.SegmentLength(-3f, 3f), 1e-6);
            Assert.Less(ScaleDial.SegmentCenter(10f, 15f).x, 0f, "양수 각도의 조각은 왼쪽에 있다");
            Assert.Greater(ScaleDial.DialRadius, ScaleDial.NeedleLength, "눈금 띠는 바늘 끝 바깥에 있다");
            Assert.Less(ScaleDial.DialRadius - ScaleDial.NeedleLength, 0.005f, "바늘 끝과 띠 사이가 벌어지지 않는다");
        }

        [Test]
        public void Dial_ShowsTheVerdict_OnlyOnTheJudgeScreenOfACountdownDeal()
        {
            // 붕괴 연출로 빔이 넘어가는 판정 화면에서만 구역을 흐리게 하고 판정 표시를 세운다
            Assert.IsTrue(ScaleDial.ShowsVerdict(DealState.CollapseJudge, true));
            Assert.IsFalse(ScaleDial.ShowsVerdict(DealState.CollapseJudge, false), "포기처럼 3초 없이 끝난 거래는 빔이 넘어가지 않는다");
            Assert.IsFalse(ScaleDial.ShowsVerdict(DealState.Countdown, true), "3초 도중의 구역은 그대로 읽혀야 한다");
            Assert.IsFalse(ScaleDial.ShowsVerdict(DealState.Placement, false));
            Assert.IsFalse(ScaleDial.ShowsVerdict(DealState.Maintenance, true));
            Assert.Greater(ScaleDial.VerdictDim, 0.5f);
            Assert.Less(ScaleDial.VerdictDim, 1f, "구역은 흐려질 뿐 사라지지 않는다");
        }

        [Test]
        public void Dial_StaysOnScreen_WhenTheCountdownNarrowsTheView()
        {
            // 3초의 끝에는 카메라가 다가서며 시야각이 40°에서 36°로 좁아진다. 그때도 가장 바깥의 0° 눈금 끝이 화면 안에 남는다
            float wide = ScaleDial.ScreenHeight01(ScaleDial.OuterRadius, HudLayout.BaseFovDeg, CameraPlan.Place);
            float narrow = ScaleDial.ScreenHeight01(ScaleDial.OuterRadius, HudLayout.BaseFovDeg - CountdownFx.FovNarrowDeg, CameraPlan.Tense);
            float band = ScaleDial.ScreenHeight01(ScaleDial.DialRadius + ScaleDial.BandThickness, HudLayout.BaseFovDeg - CountdownFx.FovNarrowDeg, CameraPlan.Tense);
            Console.WriteLine("[눈금판] 0° 눈금 끝의 화면 높이: 시야각 40°에서 " + wide.ToString("0.000") + ", 36°에서 " + narrow.ToString("0.000")
                + " (1이 화면 위쪽 끝). 띠의 위쪽은 36°에서 " + band.ToString("0.000"));
            Assert.Less(wide, 0.9f);
            Assert.Less(narrow, 0.97f, "좁아진 시야에서도 눈금 끝이 화면 안이다");
            Assert.Less(band, 0.93f);
            Assert.Greater(wide, 0.5f, "피벗보다는 한참 위다");
            // 피벗(반지름 0)은 화면 가운데보다 위, 눈금보다 아래
            Assert.Less(ScaleDial.ScreenHeight01(0f, HudLayout.BaseFovDeg, CameraPlan.Place), wide);
        }

        [Test]
        public void Needle_IsReadableOnSmallWindows()
        {
            // 허용 띠의 끝(3°)과 붕괴(10°)에서 바늘 끝이 화면에서 몇 픽셀 움직이는가
            float[] heights = { 450f, 720f, 1080f };
            float[] widths = { 800f, 1280f, 1920f };
            for (int i = 0; i < heights.Length; i++)
            {
                float fov = HudLayout.FovDeg(widths[i], heights[i]);
                float at3 = ScaleDial.TipShiftPx(3f, heights[i], fov), at10 = ScaleDial.TipShiftPx(10f, heights[i], fov);
                Console.WriteLine("[눈금판] " + widths[i] + "x" + heights[i] + " (시야각 " + fov.ToString("0.0") + "°): 3°에 " + at3.ToString("0.0")
                    + "픽셀, 10°에 " + at10.ToString("0.0") + "픽셀");
                Assert.Greater(at3, 4f, heights[i] + ": 3°가 4픽셀은 넘게 움직인다");
                Assert.Greater(at10, 3f * at3 - 1f, "10°는 3°의 세 배쯤");
            }
            Assert.AreEqual(ScaleDial.NeedleLength * Math.Sin(3.0 * Math.PI / 180.0), ScaleDial.TipShift(-3f), 1e-6);
        }

        [Test]
        public void SwingTrack_KeepsBothExtremes()
        {
            var swing = new SwingTrack();
            Assert.IsFalse(swing.any);
            Assert.AreEqual(0f, swing.MaxAbs);
            swing.Add(1.5f);
            swing.Add(-4f);
            swing.Add(float.NaN);
            swing.Add(2f);
            Assert.IsTrue(swing.any);
            Assert.AreEqual(-4f, swing.minDeg);
            Assert.AreEqual(2f, swing.maxDeg);
            Assert.AreEqual(4f, swing.MaxAbs);
            swing.Reset();
            Assert.IsFalse(swing.any);
        }

        [Test]
        public void SwingTrack_OverARealCountdown_MatchesTheJudgedSwing()
        {
            // 납 없이 금괴만 올린 첫 거래: 3초의 기록에서 센 가장 큰 각도가 판정이 본 값과 같다
            var rc = new RunController(PrototypeContent.Items(), PrototypeContent.Moneylender(), PrototypeContent.Rules(), 7, null);
            rc.StartRun();
            rc.Tick(3f);
            string reason;
            int golds = 0;
            foreach (ItemInstance it in rc.bag.items)
            {
                if (it.data.id != PrototypeContent.FakeGold || golds >= 2) continue;
                bool ok = golds == 0 ? rc.TryPlace(it.uid, 2, 0, false, 1, out reason) : rc.TryPlace(it.uid, 1, 2, true, 1, out reason);
                Assert.IsTrue(ok, reason);
                golds++;
            }
            Assert.AreEqual(2, golds);
            Assert.IsTrue(rc.RingBell(out reason), reason);
            for (int i = 0; i < 6000 && rc.State != DealState.CollapseJudge; i++) rc.Tick(0.01f);
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            var swing = new SwingTrack();
            for (int s = 0; s < rc.recorder.Count; s++) swing.Add(rc.recorder.ThetaAt(s));
            Assert.IsTrue(swing.any);
            Assert.AreEqual(rc.Result.maxAbsDeg, swing.MaxAbs, 1e-4f);
        }

        [Test]
        public void ComRuler_DotFollowsThePreview_AndStaysOnTheRuler()
        {
            var p = default(PreviewResult);
            p.xCom = -0.116f;
            Assert.AreEqual(-0.116f, ComRuler.DotX(p));
            p.xCom = 0.9f;
            Assert.AreEqual(ComRuler.HalfLength, ComRuler.DotX(p));
            p.xCom = float.NaN;
            Assert.AreEqual(0f, ComRuler.DotX(p));
            Assert.AreEqual(ScaleGeometry.BeamLength * 0.5f, ComRuler.HalfLength, 1e-6f, "자는 빔 길이만큼이다");
            Assert.AreEqual(ScaleGeometry.CellSize, ComRuler.TickStepM, 1e-6f, "눈금은 칸 하나의 폭마다");
            Assert.AreEqual(13, ComRuler.TickCount);
            Assert.AreEqual(0f, ComRuler.TickX(6), 1e-6f);
        }

        [Test]
        public void Gauge_RunsTheSameWayAsTheDial()
        {
            // 양수 각도(보스 쪽이 내려감)는 눈금판에서도 게이지에서도 왼쪽이다
            Assert.Less(GaugeText.Position(4f), 0f);
            Assert.Less(ScaleDial.NeedleTip(4f).x, 0f);
            Assert.Greater(GaugeText.Position(-4f), 0f);
            Assert.AreEqual(-1f, GaugeText.Position(30f));
            Assert.AreEqual(1f, GaugeText.Position(-30f));
            Assert.AreEqual(0f, GaugeText.Position(float.NaN));
            Assert.AreEqual(-0.25f, GaugeText.Position(3f), 1e-6f);

            Assert.AreEqual("수평 0.0°", GaugeText.Readout(0.04f));
            Assert.AreEqual("보스 쪽 ▼ 2.4°", GaugeText.Readout(2.44f));
            Assert.AreEqual("내 쪽 ▼ 0.8°", GaugeText.Readout(-0.8f));
            Assert.AreEqual("보스 쪽 ▼ 45.0°", GaugeText.Readout(45f));
            StringAssert.Contains("보스", GaugeText.LeftEnd);
            StringAssert.Contains("내 쪽", GaugeText.RightEnd);
        }
    }
}
