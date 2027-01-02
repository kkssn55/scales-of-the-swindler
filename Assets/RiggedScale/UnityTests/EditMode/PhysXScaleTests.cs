using System;
using NUnit.Framework;
using RiggedScale.Core;
using RiggedScale.Core.Tests;
using UnityEngine;

namespace RiggedScale.Tests
{
    /// <summary>
    /// PhysX 빔 시뮬레이터(ScaleSimulator)를 에디터에서 직접 돌려 명세 1.8의 완료 기준과 대조한다.
    /// 같은 배치를 해석 적분기로도 돌려 차이를 로그에 남긴다.
    /// </summary>
    public class PhysXScaleTests
    {
        GameObject pivot;
        ScaleSimulator sim;
        SimulationMode oldMode;
        bool oldAutoSync;
        float oldFixedDelta;

        [SetUp]
        public void SetUp()
        {
            oldMode = Physics.simulationMode;
            oldAutoSync = Physics.autoSyncTransforms;
            oldFixedDelta = Time.fixedDeltaTime;
            ScaleSimulator.ConfigureProject();
            pivot = new GameObject("Test Pivot");
            sim = ScaleSimulator.Create(pivot.transform);
            sim.compareWithAnalytic = true;
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(sim.gameObject);
            UnityEngine.Object.DestroyImmediate(pivot);
            Physics.simulationMode = oldMode;
            Physics.autoSyncTransforms = oldAutoSync;
            Time.fixedDeltaTime = oldFixedDelta;
        }

        float[] Run(Bench b, int round, out int collapseStep, float melt = 1f)
        {
            b.model.Build(b.boss.rounds[round], b.layout.placed, b.bag, b.rules, null, melt);
            sim.Begin(b.model, 1f);
            var angles = new float[ScaleGeometry.Steps];
            int n = 0;
            collapseStep = -1;
            for (int s = 0; s < ScaleGeometry.Steps; s++)
            {
                float th = sim.Step(s);
                angles[n++] = th;
                if (Math.Abs(th) >= b.boss.collapseDeg) { collapseStep = s; break; }
            }
            sim.Park();
            if (n < angles.Length) Array.Resize(ref angles, n);
            return angles;
        }

        void Report(string name, float[] angles)
        {
            float min = 0f, max = 0f;
            if (angles.Length > 250) Bench.Window(angles, out min, out max);
            Debug.Log("[PhysX] " + name + ": 도장 구간 " + min.ToString("+0.000;-0.000") + "° ~ " + max.ToString("+0.000;-0.000")
                + "°, 해석 적분기와 최대 차이 " + sim.MaxDiffDeg.ToString("0.0000") + "°");
        }

        [Test]
        public void SignConvention_LeadOnPlayerPanTiltsNegative()
        {
            var b = new Bench();
            b.Place(b.Add(PrototypeContent.Lead), "B2");
            var round = new RoundDef { weights = new BossWeight[0] };
            b.model.Build(round, b.layout.placed, b.bag, b.rules, null, 1f);
            sim.Begin(b.model, 1f);
            float th = 0f;
            for (int s = 0; s < 20; s++) th = sim.Step(s);
            sim.Park();
            Assert.Less(th, -0.1f, "플레이어 접시에만 납을 올리면 θ가 음수로 가야 한다");
            Assert.That(sim.ThetaDeg, Is.EqualTo(0f).Within(1e-3f), "Park 뒤에는 0°");
        }

        [Test]
        public void ReferenceSolutions_AllSucceed()
        {
            ItemInstance ice;
            int collapse;
            float[] r1 = Run(Bench.R1(), 0, out collapse);
            Report("R1", r1);
            Assert.IsTrue(Bench.Passes(r1), "R1");
            float[] r2 = Run(Bench.R2(out ice), 1, out collapse);
            Report("R2", r2);
            Assert.IsTrue(Bench.Passes(r2), "R2");
            float[] r3 = Run(Bench.R3(), 2, out collapse);
            Report("R3", r3);
            Assert.IsTrue(Bench.Passes(r3), "R3");
            float[] r4 = Run(Bench.R4(), 3, out collapse);
            Report("R4", r4);
            Assert.IsTrue(Bench.Passes(r4), "R4");
        }

        [Test]
        public void MatchesAnalyticIntegrator_WithinTenthOfDegree()
        {
            ItemInstance ice;
            int collapse;
            float worst = 0f;
            Run(Bench.R2(out ice), 1, out collapse);
            worst = Math.Max(worst, sim.MaxDiffDeg);
            Run(Bench.R3(), 2, out collapse);
            worst = Math.Max(worst, sim.MaxDiffDeg);
            float[] lamp = Run(Bench.R4(), 3, out collapse, 3f);
            Report("R4 백열등", lamp);
            worst = Math.Max(worst, sim.MaxDiffDeg);
            Debug.Log("[PhysX] 해석 적분기와의 최대 차이 " + worst.ToString("0.0000") + "°");
            Assert.LessOrEqual(worst, 0.1f);
        }

        [Test]
        public void SameLayout_100Runs_WithinHundredthOfDegree()
        {
            Bench b = Bench.R3();
            int collapse;
            float first = Run(b, 2, out collapse)[ScaleGeometry.Steps - 1];
            float worst = 0f;
            for (int i = 0; i < 100; i++)
            {
                float again = Run(b, 2, out collapse)[ScaleGeometry.Steps - 1];
                worst = Math.Max(worst, Math.Abs(again - first));
            }
            Debug.Log("[PhysX] 같은 배치 100회, 3.0초 각도 편차 " + worst.ToString("0.00000") + "°");
            Assert.LessOrEqual(worst, 0.01f);
        }

        [Test]
        public void Preview_MatchesStampWindowMean_WithClothAndTwoLeadWeights()
        {
            var b = new Bench();
            b.Place(b.Add(PrototypeContent.Cloth), "A1");
            b.Place(b.Bar(), "C1");
            b.Place(b.Bar(), "B3", rotated: true);
            b.Place(b.Add(PrototypeContent.Lead), "A1");
            b.Place(b.Add(PrototypeContent.Lead), "A2");
            PreviewResult p = b.PreviewOf(0);
            int collapse;
            float[] a = Run(b, 0, out collapse);
            float sum = 0f;
            for (int s = 250; s < 300; s++) sum += a[s];
            float mean = sum / 50f;
            Debug.Log("[PhysX] 프리뷰 " + p.theta30.ToString("0.000") + "°, 도장 구간 평균 " + mean.ToString("0.000") + "°");
            Assert.LessOrEqual(Math.Abs(mean - p.theta30), 0.3f);
        }

        [Test]
        public void IceRampage_CollapsesNear1_9s()
        {
            ItemInstance ice;
            Bench b = Bench.R2(out ice);
            ice.durability = 1;
            int collapse;
            Run(b, 1, out collapse);
            Assert.That(collapse * ScaleGeometry.Dt, Is.InRange(1.8f, 2.0f));
        }

        // ───────────── 2단계: 환경 토크와 카운터 ─────────────

        float[] RunBalanced(float perSideKg, RoundMods mods)
        {
            var b = new Bench();
            float each = perSideKg / 3f;
            var round = new RoundDef
            {
                weights = new[] { new BossWeight(each, 1, 0), new BossWeight(each, 1, 1), new BossWeight(each, 1, 2) }
            };
            string[] cells = { "B1", "B2", "B3" };
            for (int i = 0; i < 3; i++) b.Place(b.bag.Add(S2.TestWeight(each)), cells[i]);
            b.model.Build(round, b.layout.placed, b.bag, b.rules, null, mods);
            sim.Begin(b.model, 1f);
            var angles = new float[ScaleGeometry.Steps];
            for (int s = 0; s < ScaleGeometry.Steps; s++) angles[s] = sim.Step(s);
            sim.Park();
            return angles;
        }

        [Test]
        public void Stage2_Tram_MatchesSpecAndAnalytic()
        {
            float[] t0s = { 0.5f, 1.0f, 1.5f, 2.0f };
            float[] mins = { -0.6f, -1.6f, -1.6f, 0.0f };
            float[] maxs = { 0.4f, -0.6f, 0.0f, 1.9f };
            for (int i = 0; i < t0s.Length; i++)
            {
                RoundMods m = RoundMods.None;
                m.env = EnvKind.Basement;
                m.envT0 = t0s[i];
                float[] a = RunBalanced(3f, m);
                Report("지하실 전차 " + t0s[i] + "초", a);
                float lo, hi;
                Bench.Window(a, out lo, out hi);
                Assert.That(lo, Is.EqualTo(mins[i]).Within(0.1f), "t0 " + t0s[i]);
                Assert.That(hi, Is.EqualTo(maxs[i]).Within(0.1f), "t0 " + t0s[i]);
                Assert.LessOrEqual(sim.MaxDiffDeg, 0.1f, "해석 적분기와의 차이");
            }
        }

        [Test]
        public void Stage2_Ship_MatchesSpecAndAnalytic()
        {
            for (int k = 0; k < 8; k++)
            {
                RoundMods m = RoundMods.None;
                m.env = EnvKind.Ship;
                m.envPhase = Mathf.PI / 4f * k;
                float[] a = RunBalanced(3f, m);
                Report("밀수선 위상 " + k * 45 + "°", a);
                Assert.IsTrue(Bench.Passes(a), "균형 배치는 어느 위상에서도 ±3° 안: ψ " + k * 45);
                Assert.LessOrEqual(sim.MaxDiffDeg, 0.1f, "해석 적분기와의 차이");
            }
            RoundMods good = RoundMods.None;
            good.env = EnvKind.Ship;
            good.envPhase = Mathf.PI * 0.75f;
            float lo, hi;
            Bench.Window(RunBalanced(3f, good), out lo, out hi);
            Assert.That(lo, Is.EqualTo(-0.5f).Within(0.1f));
            Assert.That(hi, Is.EqualTo(1.5f).Within(0.1f));
        }

        [Test]
        public void Stage2_StethoscopeAndBoards_MatchAnalytic()
        {
            RoundMods probe = RoundMods.None;
            probe.probeMassKg = 0.10f;
            probe.probeFromStep = 100;
            probe.probeToStep = 200;
            float[] a = RunBalanced(3f, probe);
            Report("청진기", a);
            float peak = 0f;
            for (int i = 0; i < a.Length; i++) peak = Math.Max(peak, Math.Abs(a[i]));
            Assert.That(peak, Is.EqualTo(3.6f).Within(0.1f));
            Assert.LessOrEqual(sim.MaxDiffDeg, 0.1f);

            // 나무판 위의 자석: 판 무게와 0.4배 힘이 PhysX 쪽에도 그대로 들어간다
            var b = new Bench();
            b.Place(b.Bar(PrototypeContent.Lead), "B1");
            b.Place(b.Bar(PrototypeContent.Lead), "B3", rotated: true);
            b.Place(b.Add(PrototypeContent.Magnet), "C2");
            RoundMods board = RoundMods.None;
            board.magnetForceMul = 0.4f;
            board.boardMassKg = 0.40f;
            b.model.Build(b.boss.rounds[0], b.layout.placed, b.bag, b.rules, null, board);
            sim.Begin(b.model, 1f);
            for (int s = 0; s < ScaleGeometry.Steps; s++)
                if (Math.Abs(sim.Step(s)) >= b.boss.collapseDeg) break;     // 리밋에 닿기 전까지만 비교한다
            sim.Park();
            Debug.Log("[PhysX] 나무판과 자석: 해석 적분기와 최대 차이 " + sim.MaxDiffDeg.ToString("0.0000") + "°");
            Assert.LessOrEqual(sim.MaxDiffDeg, 0.1f);
        }

        float[] RunLab(Lab lab)
        {
            lab.Build();
            sim.Begin(lab.model, 1f);
            var angles = new float[ScaleGeometry.Steps];
            for (int s = 0; s < ScaleGeometry.Steps; s++) angles[s] = sim.Step(s);
            sim.Park();
            return angles;
        }

        [Test]
        public void Stage2_Gunpowder_HidesShortageUnderPhysXToo()
        {
            // 150 g 모자란 배치에서 T = 2.0의 각충격이 PhysX에도 같은 크기로 들어간다
            var lab = new Lab();
            lab.Boss(1f).Boss(1f).Boss(1f);
            lab.Place(lab.Weight(3f - 0.15f - 0.30f), "B1");
            lab.Place(lab.Add(Stage2Items.Gunpowder), "B2");
            float[] a = RunLab(lab);
            Report("화약 T=2.0, 150 g 부족", a);
            Assert.IsTrue(Lab.WindowOk(a), "도장 구간 ±3° 안");
            Assert.LessOrEqual(sim.MaxDiffDeg, 0.1f, "해석 적분기와의 차이");
        }

        [Test]
        public void Stage2_Jobs_ThrowAndBurn_MatchAnalytic()
        {
            // 도굴꾼: 1.0초에 0.2 kg이 보스 접시에 떨어진다 (질량이 갑자기 생기고 각충격이 한 번 들어간다)
            var lab = new Lab();
            lab.round = new RoundDef { weights = new[] { new BossWeight(1.5f, 1, 0), new BossWeight(1.5f, 1, 1) } };
            lab.Place(lab.Weight(1.5f), "B1");
            lab.Place(lab.Weight(1.5f), "B2");
            lab.Place(lab.Weight(0.2f), "B3");
            ItemInstance thrown = lab.Weight(0.2f);
            lab.mods.throwUid = thrown.uid;
            lab.mods.throwCol = 1;
            lab.mods.throwRow = 2;
            lab.mods.throwT = 1.0f;
            lab.mods.throwSpeed = lab.rules.throwSpeedMps;
            float[] a = RunLab(lab);
            Report("도굴꾼 0.2 kg, T=1.0", a);
            Assert.IsTrue(Lab.WindowOk(a), "도장 구간 ±3° 안");
            Assert.LessOrEqual(sim.MaxDiffDeg, 0.1f, "해석 적분기와의 차이");

            // 방화범: 0.3 kg이 2.0초에 걸쳐 탄다. 최대 흔들림 7.9°
            lab = new Lab();
            lab.round = new RoundDef { weights = new[] { new BossWeight(1.5f, 1, 0), new BossWeight(1.5f, 1, 1) } };
            lab.Place(lab.Weight(1.5f), "B1");
            lab.Place(lab.Weight(1.5f), "B2");
            ItemInstance fuel = lab.Place(lab.Weight(0.3f), "B3");
            lab.mods.burnUid = fuel.uid;
            lab.mods.burnSec = lab.rules.burnSec;
            lab.mods.burnCoverSec = lab.rules.burnCoverSec;
            a = RunLab(lab);
            Report("방화범 0.3 kg", a);
            Assert.AreEqual(7.9f, S2.Peak(a), 0.15f, "최대 흔들림");
            Assert.IsTrue(Lab.WindowOk(a), "도장 구간 ±3° 안");
            Assert.LessOrEqual(sim.MaxDiffDeg, 0.1f, "해석 적분기와의 차이");
        }

        [Test]
        public void Stage2_MixedItems_MatchAnalytic()
        {
            // 주석판, 각인틀, 염산 심 금괴, 화약이 함께 놓인 배치
            float[] a = RunLab(Stage2ItemTests.Workshop());
            Report("주석판·각인틀·염산·화약", a);
            Assert.Less(S2.Peak(a), 10f);
            Assert.LessOrEqual(sim.MaxDiffDeg, 0.1f, "해석 적분기와의 차이");

            // 자석류: 전자석이 1~2초만 켜지고, 반발 자석과 쇠 받침이 같이 있다
            var lab = new Lab();
            lab.Boss(1f).Boss(0.2f);
            ItemInstance em = lab.Place(lab.Add(Stage2Items.Electromagnet), "A1");
            em.timer = 1.0f;
            em.timer2 = 2.0f;
            lab.Place(lab.Add(Stage2Items.RepelMagnet), "B2");
            lab.Place(lab.Add(Stage2Items.IronPlate), "B3");
            lab.Place(lab.Weight(0.6f), "C1");
            lab.Build();
            sim.Begin(lab.model, 1f);
            for (int s = 0; s < ScaleGeometry.Steps; s++)
                if (Math.Abs(sim.Step(s)) >= 10f) break;        // 리밋에 닿기 전까지만 비교한다
            sim.Park();
            Debug.Log("[PhysX] 전자석·반발 자석·쇠 받침: 해석 적분기와 최대 차이 " + sim.MaxDiffDeg.ToString("0.0000") + "°");
            Assert.LessOrEqual(sim.MaxDiffDeg, 0.1f);
        }

        [Test]
        public void ManualDamping_AlsoSucceeds()
        {
            sim.manualDamping = true;
            int collapse;
            float[] r3 = Run(Bench.R3(), 2, out collapse);
            Report("R3 (감쇠 토크 직접)", r3);
            Assert.IsTrue(Bench.Passes(r3));
            Assert.LessOrEqual(sim.MaxDiffDeg, 0.1f);
        }
    }
}
