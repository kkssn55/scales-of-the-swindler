using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>2단계 묶음 4: 직군 3종 (2단계 명세 3.2).</summary>
    public class Stage2JobTests
    {
        /// <summary>양쪽 3 kg 균형 배치 (명세가 직군 수치를 잰 조건). 보스 추는 B1·B2, 플레이어 추는 B1·B2에 1.5 kg씩.</summary>
        static Lab Balanced()
        {
            var lab = new Lab();
            lab.round = new RoundDef { weights = new[] { new BossWeight(1.5f, 1, 0), new BossWeight(1.5f, 1, 1) } };
            lab.Place(lab.Weight(1.5f), "B1");
            lab.Place(lab.Weight(1.5f), "B2");
            return lab;
        }

        static float[] Run(Lab lab, int steps, out int collapseStep)
        {
            lab.model.Build(lab.round, lab.layout.placed, lab.bag, lab.rules, lab.rolls, lab.mods);
            var solver = new AnalyticScaleSolver();
            solver.Begin(lab.model, 1f);
            var angles = new float[steps];
            collapseStep = -1;
            for (int s = 0; s < steps; s++)
            {
                angles[s] = solver.Step(s);
                if (collapseStep < 0 && Math.Abs(angles[s]) >= 10f) collapseStep = s;
            }
            return angles;
        }

        static bool Passes(float[] a, int from, float tol)
        {
            for (int s = from; s < a.Length; s++) if (Math.Abs(a[s]) > tol + 0.01f) return false;
            return true;
        }

        static float MaxAbs(float[] a)
        {
            float m = 0f;
            foreach (float v in a) m = Math.Max(m, Math.Abs(v));
            return m;
        }

        static Lab WithThrow(float kg, float t, out ItemInstance thrown)
        {
            Lab lab = Balanced();
            lab.Place(lab.Weight(kg), "B3");                // 던진 뒤에 균형이 맞게: 내 쪽에도 같은 무게
            thrown = lab.Weight(kg);
            lab.mods.throwUid = thrown.uid;
            lab.mods.throwCol = 1;
            lab.mods.throwRow = 2;                          // 보스 접시 B3 (빈칸)
            lab.mods.throwT = t;
            lab.mods.throwSpeed = lab.rules.throwSpeedMps;
            return lab;
        }

        static Lab WithBurn(float kg, out ItemInstance burn)
        {
            Lab lab = Balanced();
            burn = lab.Place(lab.Weight(kg), "B3");
            lab.mods.burnUid = burn.uid;
            lab.mods.burnSec = lab.rules.burnSec;
            lab.mods.burnCoverSec = lab.rules.burnCoverSec;
            return lab;
        }

        static int ThrownPoint(ScaleModel model, int uid)
        {
            for (int p = 0; p < model.PointCount; p++)
                if (model.UidOf(p) == uid && model.IsBossPoint(p) && !model.IsCorePoint(p)) return p;
            return -1;
        }

        // ───── 시계공: 저울 식 ─────

        [Test]
        public void Watchmaker_30g_Passes_40g_Fails()
        {
            // 명세: 정적 평형각 0.9° 이하만 통과하고, 양쪽 3 kg에서 약 ±30 g이다
            foreach (float kg in new[] { 0.03f, 0.04f })
            {
                Lab lab = Balanced();
                lab.Place(lab.Weight(kg), "B3");
                int collapse;
                float[] a = Run(lab, 150, out collapse);
                Composite c;
                float still = Math.Abs(lab.model.StaticAngleDeg(0f, out c));
                Assert.AreEqual(kg < 0.035f, Passes(a, 100, 1.2f), kg + " kg");
                Assert.AreEqual(kg < 0.035f, still <= 0.9f, "정적 평형각 " + still);
            }
        }

        [Test]
        public void Watchmaker_IceMeltsForOnlyOneAndAHalfSeconds()
        {
            ItemDef ice = new Lab().Def(PrototypeContent.Ice);
            Assert.AreEqual(0.546f, ice.massKg * ice.massMultiplier.Evaluate(1.5f), 1e-3f, "명세: 0.60 → 0.546 kg");
        }

        // ───── 도굴꾼: 저울 식 ─────

        [Test]
        public void Throw_MassAppearsAtT_OnTheBossPan()
        {
            ItemInstance thrown;
            Lab lab = WithThrow(0.2f, 1.0f, out thrown);
            int collapse;
            Run(lab, 300, out collapse);
            Composite c;
            Assert.Less(lab.model.StaticAngleDeg(0.9f, out c), -2f, "던지기 전에는 내 쪽이 0.2 kg 무겁다");
            Assert.AreEqual(0f, lab.model.StaticAngleDeg(1.0f, out c), 1e-3f, "던진 뒤에는 균형");
            int p = ThrownPoint(lab.model, thrown.uid);
            Assert.GreaterOrEqual(p, 0);
            ItemFrame f;
            lab.model.Evaluate(2f, 0f);
            lab.model.GetFrame(p, out f);
            Assert.AreEqual(0.2f, f.mass, 1e-5f);
            Assert.AreEqual(-ScaleGeometry.ArmOfColumn(1), f.localPos.x, 1e-5f, "보스 접시 B열");
            Assert.AreEqual(0, lab.model.CountExposed(false), "보스 접시에서는 노출을 따지지 않는다");
        }

        [Test]
        public void Throw_LandingImpulse_PushesTheBossSideDown()
        {
            ItemInstance thrown;
            Lab lab = WithThrow(0.6f, 0f, out thrown);
            lab.model.Build(lab.round, lab.layout.placed, lab.bag, lab.rules, null, lab.mods);
            Composite c = lab.model.Evaluate(0f, 0f);
            Assert.AreEqual(0.6f * 1.5f * ScaleGeometry.ArmOfColumn(1), c.Impulse, 1e-4f, "m × 1.5 m/s × 팔 길이");
            Assert.AreEqual(0f, lab.model.Evaluate(0.01f, 0f).Impulse, 1e-6f, "한 번만");
            int collapse;
            float[] a = Run(lab, 300, out collapse);
            Assert.Greater(a[20], 0f, "보스 쪽이 내려간다 (θ > 0)");
        }

        /// <summary>
        /// 던진 뒤에 균형이 맞는 배치에서 통과하는 무게. 명세는 T = 0에 0.6 kg, 0.5초에 0.3 kg, 1.0초에 0.2 kg까지라고 적었다.
        /// 명세의 식(T에 질량, 착지 각충격 m × 1.5 × 팔)대로 돌리면 1.0초는 같고, 0초와 0.5초는 더 무거운 것도 통과한다 (README).
        /// </summary>
        [TestCase(1.0f, 0.2f, true)]
        [TestCase(1.0f, 0.3f, false)]
        [TestCase(0.5f, 0.5f, true)]
        [TestCase(0.5f, 0.6f, false)]
        [TestCase(0f, 0.6f, true)]
        [TestCase(0f, 0.7f, true)]
        public void Throw_PassLimits(float t, float kg, bool passes)
        {
            ItemInstance thrown;
            Lab lab = WithThrow(kg, t, out thrown);
            int collapse;
            float[] a = Run(lab, 300, out collapse);
            Assert.AreEqual(passes, collapse < 0 && Passes(a, 250, 3f), "T=" + t + " " + kg + " kg, 붕괴 스텝 " + collapse);
            if (!passes && t >= 1f) Assert.Less(collapse, (int)(t * 100f), "던지기 전에 붕괴한다");
        }

        [Test]
        public void Throw_CoinRoll_StaysWhereItLands()
        {
            Lab lab = Balanced();
            ItemInstance roll = lab.Add(PrototypeContent.CoinRoll);
            lab.mods.throwUid = roll.uid;
            lab.mods.throwCol = 0;                          // 보스 접시 A3 착지
            lab.mods.throwRow = 2;
            lab.mods.throwT = 0.5f;
            lab.mods.throwSpeed = 1.5f;
            lab.model.Build(lab.round, lab.layout.placed, lab.bag, lab.rules, null, lab.mods);
            int p = ThrownPoint(lab.model, roll.uid);
            ItemFrame f;
            lab.model.Evaluate(0.4f, 0f);
            lab.model.GetFrame(p, out f);
            Assert.AreEqual(0f, f.mass, 1e-6f, "아직 던지지 않았다");
            lab.model.Evaluate(0.6f, 0f);
            lab.model.GetFrame(p, out f);
            Assert.AreEqual(-ScaleGeometry.ArmOfColumn(0), f.localPos.x, 1e-5f, "A열에 떨어졌다");
            lab.model.Evaluate(2.99f, 0f);
            lab.model.GetFrame(p, out f);
            Assert.AreEqual(-ScaleGeometry.ArmOfColumn(0), f.localPos.x, 1e-5f, "놓인 칸에서 움직이지 않는다");
            Assert.Zero(lab.model.CountAudibleFakes(300),"보스 접시 위의 물건");
        }

        [Test]
        public void Throw_Gunpowder_BlastPressesTheBossSide()
        {
            Lab lab = Balanced();
            ItemInstance powder = lab.Add(Stage2Items.Gunpowder);
            powder.timer = 2.0f;
            lab.mods.throwUid = powder.uid;
            lab.mods.throwCol = 1;
            lab.mods.throwRow = 2;
            lab.mods.throwT = 0f;
            lab.mods.throwSpeed = 0f;
            lab.model.Build(lab.round, lab.layout.placed, lab.bag, lab.rules, null, lab.mods);
            Assert.Greater(lab.model.Evaluate(2.0f, 0f).Impulse, 0f, "보스 접시의 화약은 보스 쪽을 누른다");
        }

        [Test]
        public void Throw_IntoATakenCell_DoesNothing()
        {
            ItemInstance thrown;
            Lab lab = WithThrow(0.2f, 0f, out thrown);
            lab.mods.throwRow = 0;                          // B1에는 보스의 추가 있다
            lab.model.Build(lab.round, lab.layout.placed, lab.bag, lab.rules, null, lab.mods);
            Assert.AreEqual(-1, ThrownPoint(lab.model, thrown.uid));
        }

        // ───── 방화범: 저울 식 ─────

        [Test]
        public void Burn_300g_Passes_WithA7Point9DegreeSwing()
        {
            ItemInstance burn;
            Lab lab = WithBurn(0.3f, out burn);
            int collapse;
            float[] a = Run(lab, 300, out collapse);
            Assert.AreEqual(-1, collapse);
            Assert.IsTrue(Passes(a, 250, 3f));
            Assert.AreEqual(7.9f, MaxAbs(a), 0.1f, "명세: 최대 흔들림 7.9°");
        }

        [Test]
        public void Burn_600g_CollapsesAtHalfASecond()
        {
            ItemInstance burn;
            Lab lab = WithBurn(0.6f, out burn);
            int collapse;
            Run(lab, 300, out collapse);
            Assert.That(collapse, Is.InRange(45, 59), "명세: 0.5초에 붕괴");
        }

        [Test]
        public void Burn_MassFallsLinearly_ToZeroAtTwoSeconds()
        {
            ItemInstance burn;
            Lab lab = WithBurn(0.4f, out burn);
            lab.model.Build(lab.round, lab.layout.placed, lab.bag, lab.rules, null, lab.mods);
            float[] times = { 0f, 0.5f, 1f, 2f, 2.5f };
            float[] want = { 0.4f, 0.3f, 0.2f, 0f, 0f };
            for (int i = 0; i < times.Length; i++)
                Assert.AreEqual(3f + 3f + want[i], lab.model.Evaluate(times[i], 0f).MassTotal, 1e-4f, times[i] + "초");
        }

        [Test]
        public void Burn_NextToIce_DoublesTheMelt_AndBurnsTheClothAt1Point5()
        {
            Lab lab = Balanced();
            ItemInstance cloth = lab.Place(lab.Add(PrototypeContent.Cloth), "A1");      // A1~B2
            ItemInstance ice = lab.Place(lab.Add(PrototypeContent.Ice), "A3");
            ItemInstance leaf = lab.Place(lab.Add(Stage2Items.GiltLeaf), "B3");           // 얼음 옆, 천의 둘레
            lab.model.Build(lab.round, lab.layout.placed, lab.bag, lab.rules, null, lab.mods);
            float plain = lab.model.Evaluate(3f, 0f).MassTotal;
            Assert.Greater(lab.model.CoverBurnTimeOf(cloth.uid), 100f, "불이 없으면 천은 타지 않는다");

            lab.mods.burnUid = leaf.uid;
            lab.mods.burnSec = 2f;
            lab.mods.burnCoverSec = 1.5f;
            lab.model.Build(lab.round, lab.layout.placed, lab.bag, lab.rules, null, lab.mods);
            float burned = lab.model.Evaluate(3f, 0f).MassTotal;
            float iceLoss = ice.data.massKg * (1f - ice.data.massMultiplier.Evaluate(3f));
            Assert.AreEqual(plain - leaf.data.massKg - iceLoss, burned, 1e-4f, "금박이 다 타고, 얼음은 두 배로 녹는다");
            Assert.AreEqual(1.5f, lab.model.CoverBurnTimeOf(cloth.uid), 1e-5f);
        }

        [Test]
        public void Burn_TheClothItself_CoversUntilTwoSeconds()
        {
            Lab lab = Balanced();
            ItemInstance cloth = lab.Place(lab.Add(PrototypeContent.Cloth), "A2");      // A2~B3
            ItemInstance lead = lab.Place(lab.Add(PrototypeContent.Lead), "A3");
            lab.mods.burnUid = cloth.uid;
            lab.mods.burnSec = 2f;
            lab.mods.burnCoverSec = 1.5f;
            lab.model.Build(lab.round, lab.layout.placed, lab.bag, lab.rules, null, lab.mods);
            Assert.AreEqual(2f, lab.model.CoverBurnTimeOf(cloth.uid), 1e-5f);
            lab.model.Evaluate(1.9f, 0f);
            Assert.AreEqual(0, lab.model.CountExposed(false));
            lab.model.Evaluate(2.1f, 0f);
            Assert.AreEqual(1, lab.model.CountExposed(false), "천이 다 타면 아래 납이 보인다");
            Assert.IsNotNull(lead);
        }

        [Test]
        public void Burn_NextToGunpowder_BlowsItAtZero()
        {
            Lab lab = Balanced();
            ItemInstance powder = lab.Place(lab.Add(Stage2Items.Gunpowder), "A3");
            powder.timer = 2.0f;
            ItemInstance leaf = lab.Place(lab.Add(Stage2Items.GiltLeaf), "B3");
            lab.mods.burnUid = leaf.uid;
            lab.mods.burnSec = 2f;
            lab.mods.burnCoverSec = 1.5f;
            lab.model.Build(lab.round, lab.layout.placed, lab.bag, lab.rules, null, lab.mods);
            Assert.Less(lab.model.Evaluate(0f, 0f).Impulse, 0f, "0초에 터진다");
            Assert.AreEqual(0f, lab.model.Evaluate(2.0f, 0f).Impulse, 1e-6f, "설정한 2.0초에는 터지지 않는다");
        }

        // ───── 한 판의 흐름 ─────

        static RunController NewRun(JobKind job, uint seed = 1)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), S2.Rules(), seed, null);
            rc.SetJob(job);
            rc.StartRun();
            rc.bag.items.Clear();
            rc.DebugJumpToAct(0);
            S2.ToPlacement(rc);
            return rc;
        }

        /// <summary>R1의 기준 해: 납 심 금괴 두 개를 B1에 2층으로.</summary>
        static void PlaceR1(RunController rc)
        {
            S2.Place(rc, S2.GiveBar(rc, S2.Lead), "B1");
            S2.Place(rc, S2.GiveBar(rc, S2.Lead), "B1");
        }

        [Test]
        public void NoJob_KeepsThreeSeconds()
        {
            RunController rc = NewRun(JobKind.None);
            Assert.AreEqual(300, rc.CountdownSteps);
            Assert.AreEqual(250, rc.StampStartStep);
            Assert.AreEqual(3f, rc.ToleranceDeg);
            Assert.AreEqual(0, rc.PreviewTrajectory(new float[300]));
            string reason;
            Assert.IsFalse(rc.CanPlanBurn(1, out reason));
            Assert.IsFalse(rc.CanPlanThrow(1, 0, 0, 0f, out reason));
        }

        [Test]
        public void Watchmaker_RunsHalfTheCountdown()
        {
            RunController rc = NewRun(JobKind.Watchmaker);
            Assert.AreEqual(150, rc.CountdownSteps);
            Assert.AreEqual(100, rc.StampStartStep);
            Assert.AreEqual(1.2f, rc.ToleranceDeg, 1e-6f);
            PlaceR1(rc);
            var curve = new float[300];
            Assert.AreEqual(150, rc.PreviewTrajectory(curve), "프리뷰가 1.5초 궤적을 그린다");
            Assert.AreEqual(0f, curve[149], 0.05f);
            DealResult r = S2.RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(150, r.stepsRun);
        }

        [Test]
        public void Watchmaker_FailsOutsideOnePointTwoDegrees()
        {
            // 3° 안이지만 1.2° 밖인 배치: 다른 직군이면 성사, 시계공이면 수평 실패
            foreach (JobKind job in new[] { JobKind.None, JobKind.Watchmaker })
            {
                RunController rc = NewRun(job);
                PlaceR1(rc);
                S2.Place(rc, rc.bag.Add(S2.TestWeight(0.06f)), "A3");               // 0.06 kg × 0.24 m만큼 무겁다
                DealResult r = S2.RingAndResolve(rc);
                Assert.Less(Math.Abs(r.windowMinDeg), 3f);
                Assert.Greater(Math.Abs(r.windowMinDeg), 1.2f);
                Assert.AreEqual(job == JobKind.None ? DealOutcome.Success : DealOutcome.Unlevel, r.outcome, job.ToString());
            }
        }

        [Test]
        public void Watchmaker_SetsTimersInTenths()
        {
            string reason;
            RunController plain = NewRun(JobKind.None);
            ItemInstance p1 = S2.Give(plain, Stage2Items.Gunpowder);
            Assert.IsTrue(plain.TrySetTimer(p1.uid, 0, 1.3f, 0f, out reason), reason);
            Assert.AreEqual(1.5f, p1.Timer, 1e-5f, "0.5초 단위로 맞춘다");

            RunController rc = NewRun(JobKind.Watchmaker);
            ItemInstance p2 = S2.Give(rc, Stage2Items.Gunpowder);
            Assert.IsTrue(rc.TrySetTimer(p2.uid, 0, 1.3f, 0f, out reason), reason);
            Assert.AreEqual(1.3f, p2.Timer, 1e-5f, "0.1초 단위");
        }

        [Test]
        public void GraveRobber_PlanRules()
        {
            RunController rc = NewRun(JobKind.GraveRobber);
            string reason;
            ItemInstance bar = S2.GiveBar(rc);
            ItemInstance lead = S2.Give(rc, S2.Lead);
            ItemInstance cloth = S2.Give(rc, S2.Cloth);
            ItemInstance hook = S2.Give(rc, Stage2Items.UnderWeight);
            int freeCol = -1, freeRow = -1, takenCol = -1, takenRow = -1;
            for (int c = 0; c < 3; c++)
                for (int r = 0; r < 3; r++)
                {
                    if (rc.BossCellTaken(c, r)) { takenCol = c; takenRow = r; }
                    else { freeCol = c; freeRow = r; }
                }
            Assert.IsFalse(rc.CanPlanThrow(bar.uid, freeCol, freeRow, 0f, out reason), "금괴는 두 칸이다");
            Assert.IsFalse(rc.CanPlanThrow(cloth.uid, freeCol, freeRow, 0f, out reason));
            Assert.IsFalse(rc.CanPlanThrow(hook.uid, freeCol, freeRow, 0f, out reason));
            Assert.IsFalse(rc.CanPlanThrow(Bag.CashUid(0), freeCol, freeRow, 0f, out reason));
            Assert.IsFalse(rc.CanPlanThrow(lead.uid, takenCol, takenRow, 0f, out reason), "보스의 추가 있는 칸");
            Assert.IsFalse(rc.CanPlanThrow(lead.uid, 3, 0, 0f, out reason));
            Assert.IsFalse(rc.CanPlanThrow(lead.uid, freeCol, freeRow, 0.3f, out reason), "0.5초 단위");
            Assert.IsFalse(rc.CanPlanThrow(lead.uid, freeCol, freeRow, 3.0f, out reason), "2.5초까지");
            Assert.IsTrue(rc.TryPlanThrow(lead.uid, freeCol, freeRow, 1.5f, out reason), reason);
            Assert.IsTrue(rc.ThrowPlanned);
            Assert.AreEqual(lead.uid, rc.Mods.throwUid);

            // 던지기로 한 소품을 제 접시에 올리면 예약이 풀린다
            S2.Place(rc, lead, "A3");
            Assert.IsFalse(rc.ThrowPlanned);
            Assert.IsFalse(rc.CanPlanThrow(lead.uid, freeCol, freeRow, 0f, out reason));
            Assert.IsTrue(rc.RemoveFromPan(lead.uid));
            Assert.IsTrue(rc.TryPlanThrow(lead.uid, freeCol, freeRow, 0f, out reason), reason);
            Assert.IsTrue(rc.CancelThrow());
            Assert.IsFalse(rc.ThrowPlanned);
        }

        [TestCase(0, 10)]
        [TestCase(1, 20)]
        [TestCase(4, 15)]
        public void GraveRobber_ThrowCostsTheItem_AndSuspicion(int act, int add)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), S2.Rules(), 1, null);
            rc.SetJob(JobKind.GraveRobber);
            rc.StartRun();
            rc.bag.items.Clear();
            // 던지기의 의심만 보려고 다른 증가분을 끈다
            S2.Lenient(rc.acts[act]);
            rc.acts[act].forgeryTapAdd = 0;
            rc.DebugJumpToAct(act);
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            ItemInstance weight = S2.Give(rc, Stage2Items.HollowWeight);
            int col = -1, row = -1;
            for (int c = 0; c < 3 && col < 0; c++)
                for (int r = 0; r < 3 && col < 0; r++)
                    if (!rc.BossCellTaken(c, r)) { col = c; row = r; }
            string reason;
            Assert.IsTrue(rc.TryPlanThrow(weight.uid, col, row, 0f, out reason), reason);
            int before = rc.Suspicion;
            DealResult r1 = S2.RingAndResolve(rc);
            Assert.IsTrue(r1.thrown);
            Assert.IsNull(rc.bag.Find(weight.uid), "던진 소품은 돌아오지 않는다");
            Assert.AreEqual(before + add, rc.Suspicion, "액트 " + (act + 1));
        }

        [Test]
        public void GraveRobber_ForfeitKeepsTheItem()
        {
            RunController rc = NewRun(JobKind.GraveRobber);
            ItemInstance lead = S2.Give(rc, S2.Lead);
            string reason;
            Assert.IsTrue(rc.TryPlanThrow(lead.uid, 2, 2, 0f, out reason), reason);
            Assert.IsTrue(rc.Forfeit());
            Assert.IsTrue(rc.ConfirmResult());
            Assert.IsNotNull(rc.bag.Find(lead.uid));
            Assert.IsFalse(rc.ThrowPlanned, "거래가 끝나면 예약도 사라진다");
        }

        [Test]
        public void Arsonist_PlanRules()
        {
            RunController rc = NewRun(JobKind.Arsonist);
            string reason;
            ItemInstance bar = S2.GiveBar(rc);
            S2.Place(rc, bar, "B1");
            ItemInstance leaf = S2.Give(rc, Stage2Items.GiltLeaf);
            ItemInstance c4 = S2.Give(rc, Stage2Items.C4);
            Assert.IsFalse(rc.CanPlanBurn(bar.uid, out reason), "금괴");
            Assert.IsFalse(rc.CanPlanBurn(leaf.uid, out reason), "저울에 올린 것만");
            S2.Place(rc, leaf, "A3");
            S2.Place(rc, c4, "C3");
            Assert.IsFalse(rc.CanPlanBurn(c4.uid, out reason), "C4");
            Assert.IsTrue(rc.TryPlanBurn(leaf.uid, out reason), reason);
            Assert.AreEqual(leaf.uid, rc.Mods.burnUid);
            Assert.IsTrue(rc.RemoveFromPan(leaf.uid));
            Assert.IsFalse(rc.BurnPlanned, "내리면 불도 꺼진다");
        }

        [Test]
        public void Arsonist_FullCountdown_ResetsSuspicion_ToThisDealsIncrease()
        {
            RunController rc = NewRun(JobKind.Arsonist);
            PlaceR1(rc);
            ItemInstance cloth = rc.bag.Add(S2.TestWeight(0.05f));
            S2.Place(rc, cloth, "B3");                      // 가벼운 것을 태운다: 끝 상태가 균형이다
            string reason;
            Assert.IsTrue(rc.TryPlanBurn(cloth.uid, out reason), reason);
            rc.DebugSetSuspicion(80);
            DealResult r = S2.RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.IsTrue(r.burned);
            Assert.IsTrue(r.suspicionReset);
            Assert.AreEqual(r.suspicionAdded, rc.Suspicion, "0으로 되돌린 뒤 이번 증가분만");
            Assert.Less(rc.Suspicion, 80);
            Assert.IsNull(rc.bag.Find(cloth.uid), "태운 소품은 소실된다");
        }

        [Test]
        public void Arsonist_Collapse_DoesNotReset()
        {
            RunController rc = NewRun(JobKind.Arsonist);
            S2.PlaceEmptyBars(rc);                          // 무게가 모자라 붕괴한다
            ItemInstance leaf = S2.Give(rc, Stage2Items.GiltLeaf);
            S2.Place(rc, leaf, "A3");
            string reason;
            Assert.IsTrue(rc.TryPlanBurn(leaf.uid, out reason), reason);
            rc.DebugSetSuspicion(30);
            DealResult r = S2.RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Collapse, r.outcome);
            Assert.IsTrue(r.burned);
            Assert.IsFalse(r.suspicionReset);
            Assert.GreaterOrEqual(rc.Suspicion, 30);
            Assert.IsNull(rc.bag.Find(leaf.uid));
        }
    }
}
