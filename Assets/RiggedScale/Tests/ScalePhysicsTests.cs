using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>명세 1.2, 1.5, 1.6, 3.5의 수치를 해석 적분기로 대조한다.</summary>
    public class ScalePhysicsTests
    {
        [Test]
        public void EmptyScale_HasSpecInertiaAndSy()
        {
            var b = new Bench();
            var round = new RoundDef { weights = new BossWeight[0] };
            b.model.Build(round, b.layout.placed, b.bag, b.rules, null, 1f);
            Composite c = b.model.Evaluate(0f, 0f);
            Assert.That(c.Iz, Is.EqualTo(0.186f).Within(1e-6f));
            Assert.That(c.Sy, Is.EqualTo(-0.10f).Within(1e-6f));
            Assert.That(c.Sx, Is.EqualTo(0f).Within(1e-6f));
        }

        [Test]
        public void BossTorque_MatchesRoundTable()
        {
            float[] expected = { 0.600f, 0.900f, 1.260f, 1.560f };
            var b = new Bench();
            for (int r = 0; r < 4; r++)
                Assert.That(b.PreviewOf(r).bossTorque, Is.EqualTo(expected[r]).Within(1e-4f), "R" + (r + 1));
        }

        [Test]
        public void SignConvention_LeadOnPlayerPanTiltsNegative()
        {
            var b = new Bench();
            b.Place(b.Add(PrototypeContent.Lead), "B2");
            var round = new RoundDef { weights = new BossWeight[0] };
            b.model.Build(round, b.layout.placed, b.bag, b.rules, null, 1f);
            var solver = new AnalyticScaleSolver();
            solver.Begin(b.model, 1f);
            float th = 0f;
            for (int s = 0; s < 20; s++) th = solver.Step(s);
            Assert.Less(th, 0f, "플레이어 접시가 내려가면 θ는 음수");
        }

        [Test]
        public void R1_Reference_Succeeds()
        {
            Bench b = Bench.R1();
            PreviewResult p = b.PreviewOf(0);
            Assert.That(p.playerTorque0, Is.EqualTo(0.600f).Within(1e-4f));
            Assert.That(p.theta0, Is.EqualTo(0f).Within(0.02f));
            Assert.That(p.toleranceSx / 0.30f, Is.EqualTo(0.073f).Within(0.001f), "허용 무게 차 ±73 g");
            int collapse;
            float[] a = b.Run(0, out collapse);
            float min, max;
            Bench.Window(a, out min, out max);
            Assert.IsTrue(Bench.Passes(a));
            Assert.That(min, Is.EqualTo(0f).Within(0.05f));
            Assert.That(max, Is.EqualTo(0f).Within(0.05f));
        }

        [Test]
        public void R1_LeadMovedFromAToB_Fails()
        {
            var b = new Bench();
            b.Place(b.Add(PrototypeContent.Cloth), "A1");
            b.Place(b.Bar(), "C1");
            b.Place(b.Bar(), "B3", rotated: true);
            b.Place(b.Add(PrototypeContent.Lead), "B2");
            b.Place(b.Add(PrototypeContent.Lead), "B1");
            int collapse;
            float[] a = b.Run(0, out collapse);
            float min, max;
            Bench.Window(a, out min, out max);
            Assert.IsFalse(Bench.Passes(a));
            Assert.That(min, Is.InRange(-5.3f, -4.2f), "명세: 약 −4.6°");
        }

        [Test]
        public void R2_Reference_Succeeds()
        {
            ItemInstance ice;
            Bench b = Bench.R2(out ice);
            PreviewResult p = b.PreviewOf(1);
            Assert.That(p.playerTorque0, Is.EqualTo(0.924f).Within(1e-3f));
            Assert.That(p.playerTorque30, Is.EqualTo(0.898f).Within(1e-3f));
            Assert.That(p.theta0, Is.EqualTo(-2.4f).Within(0.15f));
            Assert.That(p.theta30, Is.EqualTo(0.2f).Within(0.15f));
            int collapse;
            float[] a = b.Run(1, out collapse);
            float min, max;
            Bench.Window(a, out min, out max);
            Assert.IsTrue(Bench.Passes(a));
            Assert.That(min, Is.InRange(-0.5f, -0.1f), "명세: −0.3°");
            Assert.That(max, Is.InRange(-0.2f, 0.2f), "명세: 0.0°");
        }

        [Test]
        public void R2_IceRampage_CollapsesNear1_9s()
        {
            ItemInstance ice;
            Bench b = Bench.R2(out ice);
            ice.durability = 1;
            int collapse;
            b.Run(1, out collapse);
            Assert.That(collapse * ScaleGeometry.Dt, Is.InRange(1.8f, 2.0f), "명세: 1.9초에 붕괴");
        }

        [Test]
        public void R2_HeatLamp_Fails()
        {
            ItemInstance ice;
            Bench b = Bench.R2(out ice);
            int collapse;
            float[] a = b.Run(1, out collapse, melt: 3f);
            float min, max;
            Bench.Window(a, out min, out max);
            Assert.IsFalse(Bench.Passes(a));
            Assert.That(min, Is.EqualTo(3.8f).Within(0.3f));
            Assert.That(max, Is.EqualTo(5.0f).Within(0.3f));
        }

        [Test]
        public void R3_Reference_Succeeds()
        {
            Bench b = Bench.R3();
            PreviewResult p = b.PreviewOf(2);
            Assert.That(p.playerTorque0, Is.EqualTo(1.296f).Within(1e-3f));
            Assert.That(p.playerTorque30, Is.EqualTo(1.256f).Within(1e-3f));
            Assert.That(p.theta0, Is.EqualTo(-2.9f).Within(0.15f));
            Assert.That(p.theta30, Is.EqualTo(0.3f).Within(0.15f));
            int collapse;
            float[] a = b.Run(2, out collapse);
            float min, max;
            Bench.Window(a, out min, out max);
            Assert.IsTrue(Bench.Passes(a));
            Assert.That(min, Is.InRange(-1.3f, -0.7f), "명세: −1.0°");
            Assert.That(max, Is.InRange(-0.4f, 0.2f), "명세: −0.1°");
        }

        [Test]
        public void R4_Reference_Succeeds()
        {
            Bench b = Bench.R4();
            PreviewResult p = b.PreviewOf(3);
            Assert.That(p.playerTorque0, Is.EqualTo(1.620f).Within(1e-3f));
            Assert.That(p.playerTorque30, Is.EqualTo(1.555f).Within(1e-3f));
            Assert.That(p.theta0, Is.EqualTo(-4.2f).Within(0.15f));
            Assert.That(p.theta30, Is.EqualTo(0.3f).Within(0.15f));
            Assert.That(p.toleranceSx / 0.30f, Is.EqualTo(0.143f).Within(0.002f), "2층에 쌓으면 ±143 g");
            int collapse;
            float[] a = b.Run(3, out collapse);
            float min, max;
            Bench.Window(a, out min, out max);
            Assert.IsTrue(Bench.Passes(a));
            Assert.That(min, Is.InRange(-0.9f, -0.3f), "명세: −0.6°");
            Assert.That(max, Is.InRange(-0.2f, 0.4f), "명세: +0.1°");
        }

        [Test]
        public void R4_HeatLamp_ReferenceFails_LeadOnlySucceeds()
        {
            Bench b = Bench.R4();
            int collapse;
            float[] a = b.Run(3, out collapse, melt: 3f);
            float min, max;
            Bench.Window(a, out min, out max);
            Assert.IsFalse(Bench.Passes(a));
            Assert.That(min, Is.EqualTo(6.3f).Within(0.4f));
            Assert.That(max, Is.EqualTo(8.5f).Within(0.4f));

            Bench lead = Bench.R4LeadOnly();
            Assert.That(lead.PreviewOf(3, 3f).playerTorque0, Is.EqualTo(1.560f).Within(1e-4f));
            Assert.IsTrue(Bench.Passes(lead.Run(3, out collapse, melt: 3f)));
        }

        [Test]
        public void ToleranceTable_AllLayerOne()
        {
            // 양쪽 3 kg, 전부 1층: 팔 0.30 m에서 약 101 g
            var b = new Bench();
            b.Place(b.Bar(PrototypeContent.Lead), "A1");
            b.Place(b.Bar(PrototypeContent.Lead), "B1");
            b.Place(b.Bar(PrototypeContent.Lead), "C1");
            Assert.That(b.PreviewOf(1).toleranceSx / 0.30f, Is.EqualTo(0.101f).Within(0.001f));
        }

        [Test]
        public void SameLayout_100Runs_Identical()
        {
            Bench b = Bench.R3();
            int collapse;
            float first = b.Run(2, out collapse)[ScaleGeometry.Steps - 1];
            for (int i = 0; i < 100; i++)
            {
                float again = b.Run(2, out collapse)[ScaleGeometry.Steps - 1];
                Assert.That(Math.Abs(again - first), Is.LessThanOrEqualTo(0.01f));
            }
        }

        [Test]
        public void Preview_MatchesStampWindowMean_WithoutIceRatMagnet()
        {
            // 일부러 조금 어긋난 배치: 정적 평형각과 도장 구간 평균의 차이가 0.3° 이하
            var b = new Bench();
            b.Place(b.Add(PrototypeContent.Cloth), "A1");
            b.Place(b.Bar(), "C1");
            b.Place(b.Bar(), "B3", rotated: true);
            b.Place(b.Add(PrototypeContent.Lead), "A1");
            b.Place(b.Add(PrototypeContent.Lead), "A2");
            PreviewResult p = b.PreviewOf(0);
            int collapse;
            float[] a = b.Run(0, out collapse);
            float sum = 0f;
            for (int s = 250; s < 300; s++) sum += a[s];
            Assert.That(Math.Abs(sum / 50f - p.theta30), Is.LessThanOrEqualTo(0.3f));
            Assert.Greater(Math.Abs(p.theta30), 1f, "어긋난 배치여야 의미가 있다");
        }

        [Test]
        public void Ice_MassCurves()
        {
            var b = new Bench();
            ItemInstance ice = b.Add(PrototypeContent.Ice);
            Assert.That(ice.MassAt(0f, 1f), Is.EqualTo(0.60f).Within(1e-5f));
            Assert.That(ice.MassAt(3f, 1f), Is.EqualTo(0.492f).Within(1e-4f));
            Assert.That(ice.MassAt(3f, 3f), Is.EqualTo(0.60f * (1f - 0.54f)).Within(1e-4f), "백열등 3배");
            ice.durability = 1;
            Assert.That(ice.MassAt(1f, 1f), Is.EqualTo(0.30f).Within(1e-4f));
            Assert.That(ice.MassAt(2f, 1f), Is.EqualTo(0f).Within(1e-5f), "폭주: 2초에 전부 녹는다");
        }

        [Test]
        public void Magnet_ForceAndStiffness()
        {
            var b = new Bench();
            ItemInstance m = b.Add(PrototypeContent.Magnet);
            Assert.That(m.ExtraForceN(0f, false), Is.EqualTo(3.9f).Within(1e-5f));
            Assert.That(m.ExtraForceN(-15f, false), Is.EqualTo(3.9f * 1.5f).Within(1e-4f));
            Assert.That(m.ExtraForceN(-60f, false), Is.EqualTo(3.9f * 1.5f).Within(1e-4f), "1.5배로 제한");
            Assert.That(m.ExtraForceN(60f, false), Is.EqualTo(3.9f * 0.5f).Within(1e-4f), "0.5배로 제한");
            Assert.That(m.ExtraForceN(0f, true), Is.EqualTo(-3.9f).Within(1e-5f), "역극성");

            b.Place(b.Add(PrototypeContent.Cloth), "A1");
            b.Place(m, "B1");
            PreviewResult p = b.PreviewOf(1);
            // K_mag = x·F0·180/(30π) = 0.30 × 3.9 × 1.9099
            Assert.That(p.kMag, Is.EqualTo(2.2346f).Within(0.01f));
            // 자석 하나는 0.20 kg + 약 0.40 kg분
            Assert.That(p.playerTorque0 + 0.30f * 3.9f / ScaleGeometry.G, Is.EqualTo(0.30f * (0.20f + 0.3976f)).Within(1e-3f));
        }

        [Test]
        public void Magnet_ManyMagnets_RaiseUnstableWarning()
        {
            var b = new Bench();
            b.Place(b.Bar(PrototypeContent.Magnet), "C1");
            b.Place(b.Bar(PrototypeContent.Magnet), "C1");
            b.Place(b.Bar(PrototypeContent.Magnet), "B1");
            Assert.IsTrue(b.PreviewOf(0).unstable);

            var one = new Bench();
            one.Place(one.Bar(PrototypeContent.Magnet), "B1");
            Assert.IsFalse(one.PreviewOf(0).unstable);
        }

        [Test]
        public void Rat_WalksAtOneAndTwoSeconds_AndStopsWhenBlocked()
        {
            var b = new Bench();
            b.Place(b.Add(PrototypeContent.Cloth), "A1");
            b.Place(b.Bar(), "C1");
            ItemInstance rat = b.Place(b.Add(PrototypeContent.Rat), "A2", walkDir: 1);
            var round = new RoundDef { weights = new BossWeight[0] };
            b.model.Build(round, b.layout.placed, b.bag, b.rules, null, 1f);
            int ratPoint = 1;
            ItemFrame f;
            b.model.Evaluate(0.99f, 0f); b.model.GetFrame(ratPoint, out f);
            Assert.That(f.localPos.x, Is.EqualTo(0.24f).Within(1e-5f));
            b.model.Evaluate(1.125f, 0f); b.model.GetFrame(ratPoint, out f);
            Assert.That(f.localPos.x, Is.EqualTo(0.27f).Within(1e-3f), "0.25초 보간의 중간");
            b.model.Evaluate(1.5f, 0f); b.model.GetFrame(ratPoint, out f);
            Assert.That(f.localPos.x, Is.EqualTo(0.30f).Within(1e-5f));
            b.model.Evaluate(2.9f, 0f); b.model.GetFrame(ratPoint, out f);
            Assert.That(f.localPos.x, Is.EqualTo(0.30f).Within(1e-5f), "C2는 금괴가 막고 있다");
            Assert.AreEqual(0, b.model.CountExposed(false), "천 안에서만 움직였다");
            Assert.AreEqual(rat.uid, b.model.UidOf(ratPoint));
        }

        [Test]
        public void Rat_LeavingCloth_IsExposed_AndRampageWalksEveryHalfSecond()
        {
            var b = new Bench();
            b.Place(b.Add(PrototypeContent.Cloth), "A1");
            ItemInstance rat = b.Place(b.Add(PrototypeContent.Rat), "A1", walkDir: 1);
            rat.durability = 1;
            var round = new RoundDef { weights = new BossWeight[0] };
            b.model.Build(round, b.layout.placed, b.bag, b.rules, null, 1f);
            ItemFrame f;
            b.model.Evaluate(0.8f, 0f); b.model.GetFrame(0, out f);
            Assert.That(f.localPos.x, Is.EqualTo(0.30f).Within(1e-5f), "폭주: 0.5초에 첫 이동");
            Assert.AreEqual(0, b.model.CountExposed(false));
            b.model.Evaluate(1.3f, 0f); b.model.GetFrame(0, out f);
            Assert.That(f.localPos.x, Is.EqualTo(0.36f).Within(1e-5f));
            Assert.AreEqual(1, b.model.CountExposed(false), "C1은 천 밖이다");
            // 되돌리면 처음 자리로
            b.model.Evaluate(0f, 0f); b.model.GetFrame(0, out f);
            Assert.That(f.localPos.x, Is.EqualTo(0.24f).Within(1e-5f));
            Assert.AreEqual(0, b.model.CountExposed(false));
        }

        [Test]
        public void RustyAxis_OnlyChangesInertiaBeyondThreeDegrees()
        {
            Bench b = Bench.R1();
            int collapse;
            float[] plain = b.Run(0, out collapse);
            float[] rusty = b.Run(0, out collapse, rustyMul: 1.5f);
            Assert.That(rusty[299], Is.EqualTo(plain[299]).Within(1e-4f), "3°를 넘지 않으면 차이가 없다");

            ItemInstance ice;
            Bench r2 = Bench.R2(out ice);
            float[] p2 = r2.Run(1, out collapse, melt: 3f);
            float[] q2 = r2.Run(1, out collapse, melt: 3f, rustyMul: 1.5f);
            Assert.That(Math.Abs(p2[299] - q2[299]), Is.GreaterThan(0.01f));
        }

        [Test]
        public void RewindBuffer_RecordsEveryStep()
        {
            Bench b = Bench.R3();
            int collapse;
            float[] a = b.Run(2, out collapse);
            Assert.AreEqual(300, b.recorder.Count);
            Assert.That(b.recorder.ThetaAt(120), Is.EqualTo(a[120]));
            Assert.That(b.recorder.ThetaAt(999), Is.EqualTo(a[299]));
            Assert.AreEqual(b.model.PointCount, b.recorder.ItemCount);
        }
    }
}
