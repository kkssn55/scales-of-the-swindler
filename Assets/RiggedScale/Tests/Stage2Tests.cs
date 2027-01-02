using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>2단계 테스트가 같이 쓰는 도구: 런을 원하는 액트까지 보내고, 거래 하나를 돌린다.</summary>
    public static class S2
    {
        public const string FakeGold = PrototypeContent.FakeGold, Ice = PrototypeContent.Ice, Magnet = PrototypeContent.Magnet,
            CoinRoll = PrototypeContent.CoinRoll, Lead = PrototypeContent.Lead, Cloth = PrototypeContent.Cloth;

        /// <summary>
        /// 테스트용 런 규칙. 수색 예고는 꺼 둔다: 40% 확률로 끼어들면 다른 규칙을 보는 테스트의 의심과 가방이 흔들린다.
        /// 수색을 보는 테스트는 searchNoticePercent를 직접 올린다.
        /// </summary>
        public static RunRules Rules()
        {
            RunRules rules = PrototypeContent.Rules();
            rules.searchNoticePercent = 0;
            rules.searchNoticePercentLater = 0;
            return rules;
        }

        public static RunController Campaign(uint seed = 1)
        {
            var rc = new RunController(PrototypeContent.Items(), Stage2Content.Campaign(), Rules(), seed, null);
            rc.StartRun();
            return rc;
        }

        public static RunController Solo(BossDef boss, uint seed = 1)
        {
            var rc = new RunController(PrototypeContent.Items(), boss, Rules(), seed, null);
            rc.StartRun();
            return rc;
        }

        /// <summary>소품 30종을 다 쓰는 런 (보스 한 명).</summary>
        public static RunController Full(BossDef boss, uint seed = 1)
        {
            var rc = new RunController(Stage2Items.All(), boss, Rules(), seed, null);
            rc.StartRun();
            return rc;
        }

        /// <summary>소품 30종을 다 쓰는 5액트 런.</summary>
        public static RunController FullCampaign(uint seed = 1)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), Rules(), seed, null);
            rc.StartRun();
            return rc;
        }

        /// <summary>거래를 포기하고 정비까지 간다.</summary>
        public static void ToMaintenance(RunController rc)
        {
            ForfeitDeal(rc);
            Assert.AreEqual(DealState.Maintenance, rc.State);
        }

        public static void TickUntil(RunController rc, Func<bool> done, float maxSec = 200f)
        {
            float t = 0f;
            while (!done())
            {
                rc.Tick(0.05f);
                t += 0.05f;
                Assert.Less(t, maxSec, "상태가 넘어가지 않는다: " + rc.State);
            }
        }

        public static void ToPlacement(RunController rc)
        {
            TickUntil(rc, () => rc.State == DealState.Placement);
        }

        public static ItemInstance Give(RunController rc, string id)
        {
            return rc.bag.Add(rc.FindDef(id));
        }

        /// <summary>가방에 금괴를 하나 넣는다. coreId가 있으면 속을 채운다.</summary>
        public static ItemInstance GiveBar(RunController rc, string coreId = null)
        {
            ItemInstance bar = Give(rc, FakeGold);
            if (coreId != null)
            {
                ItemInstance core = Give(rc, coreId);
                Assert.IsTrue(bar.TryInsertCore(core));
                rc.bag.Remove(core.uid);
            }
            return bar;
        }

        public static void Place(RunController rc, ItemInstance it, string cell, bool rotated = false, int dir = 1)
        {
            int col, row;
            Bench.Cell(cell, out col, out row);
            string reason;
            Assert.IsTrue(rc.TryPlace(it.uid, col, row, rotated, dir, out reason), cell + ": " + reason);
        }

        public static DealResult RingAndResolve(RunController rc)
        {
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge && rc.Result.committed);
            return rc.Result;
        }

        /// <summary>거래를 포기하고 다음 화면(정비 또는 정산)까지 간다.</summary>
        public static void ForfeitDeal(RunController rc)
        {
            ToPlacement(rc);
            Assert.IsTrue(rc.Forfeit());
            Assert.IsTrue(rc.ConfirmResult());
        }

        /// <summary>다른 규칙을 시험하기 위해 거래를 건너뛸 때도 다음 주문의 금괴를 갖춘다.</summary>
        public static bool NextWithStock(RunController rc)
        {
            int missing = rc.MissingNextBars;
            for (int i = 0; i < missing; i++) GiveBar(rc);
            return rc.NextDeal();
        }

        /// <summary>지금 액트의 남은 거래를 전부 포기하고 정산 화면까지 간다. 정산 전에 현금을 cashG로 맞춘다.</summary>
        public static void ForfeitToSettlement(RunController rc, int cashG)
        {
            while (true)
            {
                bool last = rc.IsLastRoundOfAct;
                ToPlacement(rc);
                Assert.IsTrue(rc.Forfeit());
                if (last) rc.bag.cashG = cashG;
                Assert.IsTrue(rc.ConfirmResult());
                if (last) break;
                Assert.IsTrue(NextWithStock(rc));
            }
            Assert.AreEqual(DealState.ActSettlement, rc.State);
        }

        /// <summary>정산을 내고 정비를 지나 다음 액트의 첫 거래 소개까지 간다.</summary>
        public static void NextAct(RunController rc)
        {
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.AreEqual(DealState.Maintenance, rc.State);
            Assert.IsTrue(NextWithStock(rc));
            Assert.AreEqual(DealState.DealIntro, rc.State);
        }

        /// <summary>요구 수량만큼의 빈 금괴를 한쪽에 몰아 놓는다. 무게가 모자라 실패하는 배치다.</summary>
        public static void PlaceEmptyBars(RunController rc, string coreIdForFirst = null)
        {
            string[] cells = { "C1", "B1", "A1", "C1", "B1", "A1", "A3", "A3" };
            bool[] rotated = { false, false, false, false, false, false, true, true };
            int need = rc.Round.requiredBars;
            for (int i = 0; i < need; i++)
                Place(rc, GiveBar(rc, i == 0 ? coreIdForFirst : null), cells[i], rotated[i]);
        }

        /// <summary>
        /// 천을 쓰는 배치: 천이 A1~B2를 덮고, 금괴는 천 밖(C열 세로 2층, A3 가로 2층)에 최대 4개.
        /// hiddenId가 있으면 천 아래 A1에 그 소품을 숨긴다.
        /// </summary>
        public static void PlaceWithCloth(RunController rc, string coreIdForFirst = null, string hiddenId = null)
        {
            string[] cells = { "C1", "C1", "A3", "A3" };
            bool[] rotated = { false, false, true, true };
            int need = rc.Round.requiredBars;
            Assert.LessOrEqual(need, 4, "천을 깔면 보이는 금괴는 4개까지다");
            Place(rc, Give(rc, Cloth), "A1");
            for (int i = 0; i < need; i++)
                Place(rc, GiveBar(rc, i == 0 ? coreIdForFirst : null), cells[i], rotated[i]);
            if (hiddenId != null) Place(rc, Give(rc, hiddenId), "A1");
        }

        /// <summary>모든 거래의 요구 금괴 수를 n개로 줄인다 (천을 깔 자리를 내려는 테스트용).</summary>
        public static BossDef FewBars(BossDef boss, int n)
        {
            for (int i = 0; i < boss.rounds.Length; i++) boss.rounds[i].requiredBars = n;
            return boss;
        }

        /// <summary>의심이 100%에 닿아 런이 끝나지 않게, 실패·붕괴·Lv.1·포기·흔들림의 의심을 0으로 둔다.</summary>
        public static BossDef Lenient(BossDef boss)
        {
            boss.failAdd = 0;
            boss.collapseAdd = 0;
            boss.lv1SuspicionAdd = 0;
            boss.forfeitAdd = 0;
            boss.swingAdd = 0;
            boss.exposedAddPerItem = 0;
            boss.traceKnockAdd = 0;
            return boss;
        }

        public static ItemDef TestWeight(float kg)
        {
            return new ItemDef { id = "test_weight_" + kg, displayName = "시험용 추", massKg = kg, curve = PhysicsCurve.Constant };
        }

        /// <summary>양쪽 B열에 같은 무게를 올린 균형 배치로 3초를 돌린다 (명세가 수치를 잰 조건).</summary>
        public static float[] RunBalanced(float perSideKg, RoundMods mods, float extraPlayerKg = 0f)
        {
            var b = new Bench();
            float each = perSideKg / 3f;
            var round = new RoundDef
            {
                weights = new[] { new BossWeight(each, 1, 0), new BossWeight(each, 1, 1), new BossWeight(each, 1, 2) }
            };
            string[] cells = { "B1", "B2", "B3" };
            for (int i = 0; i < 3; i++) b.Place(b.bag.Add(TestWeight(each + (i == 0 ? extraPlayerKg : 0f))), cells[i]);
            b.model.Build(round, b.layout.placed, b.bag, b.rules, null, mods);
            var solver = new AnalyticScaleSolver();
            solver.Begin(b.model, 1f);
            var angles = new float[ScaleGeometry.Steps];
            for (int s = 0; s < ScaleGeometry.Steps; s++) angles[s] = solver.Step(s);
            return angles;
        }

        public static float Peak(float[] angles)
        {
            float peak = 0f;
            for (int i = 0; i < angles.Length; i++) peak = Math.Max(peak, Math.Abs(angles[i]));
            return peak;
        }
    }

    /// <summary>환경 토크와 카운터의 물리 (2단계 명세 2.4, 2.5). 명세가 적어 둔 각도와 맞는지 본다.</summary>
    public class Stage2PhysicsTests
    {
        static RoundMods Tram(float t0)
        {
            RoundMods m = RoundMods.None;
            m.env = EnvKind.Basement;
            m.envT0 = t0;
            return m;
        }

        static RoundMods Ship(int phaseDeg)
        {
            RoundMods m = RoundMods.None;
            m.env = EnvKind.Ship;
            m.envPhase = (float)(phaseDeg * Math.PI / 180.0);
            return m;
        }

        [TestCase(0.5f, -0.6f, 0.4f)]
        [TestCase(1.0f, -1.6f, -0.6f)]
        [TestCase(1.5f, -1.6f, 0.0f)]
        [TestCase(2.0f, 0.0f, 1.9f)]
        public void Tram_StampWindow_MatchesSpec(float t0, float min, float max)
        {
            float[] a = S2.RunBalanced(3f, Tram(t0));
            float lo, hi;
            Bench.Window(a, out lo, out hi);
            Assert.That(lo, Is.EqualTo(min).Within(0.06f), "t0 " + t0);
            Assert.That(hi, Is.EqualTo(max).Within(0.06f), "t0 " + t0);
            Assert.IsTrue(Bench.Passes(a), "균형 배치는 어느 전차 시각에도 통과한다");
        }

        [Test]
        public void Tram_HeavierScale_SwingsLess()
        {
            Assert.That(S2.Peak(S2.RunBalanced(3f, Tram(1f))), Is.EqualTo(1.9f).Within(0.06f));
            Assert.That(S2.Peak(S2.RunBalanced(5f, Tram(1f))), Is.EqualTo(1.3f).Within(0.06f), "양쪽 5 kg이면 최대 1.3°");
        }

        [Test]
        public void Tram_NoTorqueOutsideItsSecond()
        {
            var b = new Bench();
            b.model.Build(new RoundDef { weights = new BossWeight[0] }, b.layout.placed, b.bag, b.rules, null, Tram(1f));
            Composite c = b.model.Evaluate(0f, 0f);
            Assert.AreEqual(0f, b.model.EnvTorque(0.99f, c, 0f));
            Assert.That(b.model.EnvTorque(1.25f, c, 0f), Is.EqualTo(0.4f).Within(1e-4f), "1/4 주기에서 진폭 0.4 N·m");
            Assert.That(b.model.EnvTorque(1.75f, c, 0f), Is.EqualTo(-0.4f).Within(1e-4f));
            Assert.AreEqual(0f, b.model.EnvTorque(2.0f, c, 0f));
            Assert.IsTrue(b.model.InTram(1.5f));
            Assert.IsFalse(b.model.InTram(2.0f));
        }

        [TestCase(135, -0.5f, 1.5f)]
        [TestCase(315, -1.5f, 0.5f)]
        [TestCase(45, 2.2f, 2.6f)]
        [TestCase(225, -2.6f, -2.2f)]
        public void Ship_StampWindow_MatchesSpec(int phaseDeg, float min, float max)
        {
            float[] a = S2.RunBalanced(3f, Ship(phaseDeg));
            float lo, hi;
            Bench.Window(a, out lo, out hi);
            Assert.That(lo, Is.EqualTo(min).Within(0.06f), "ψ " + phaseDeg);
            Assert.That(hi, Is.EqualTo(max).Within(0.06f), "ψ " + phaseDeg);
        }

        [Test]
        public void Ship_BalancedLayout_StaysInsideThreeDegreesAtEveryPhase()
        {
            for (int k = 0; k < 8; k++)
            {
                float[] a = S2.RunBalanced(3f, Ship(k * 45));
                Assert.IsTrue(Bench.Passes(a), "ψ " + k * 45);
                Assert.LessOrEqual(S2.Peak(a), 2.75f, "나쁜 위상에서 ±2.6° 남짓");
            }
        }

        [Test]
        public void Ship_EquivalentTorque_MatchesSpecAmplitude()
        {
            // 등가 토크 진폭은 g × |Sy| × sin 2°: 양쪽 3 kg에서 0.20 N·m
            var b = new Bench();
            var round = new RoundDef { weights = new[] { new BossWeight(3f, 1, 1) } };
            b.Place(b.bag.Add(S2.TestWeight(3f)), "B2");
            b.model.Build(round, b.layout.placed, b.bag, b.rules, null, Ship(90));
            Composite c = b.model.Evaluate(0f, 0f);
            Assert.That(c.Sy, Is.EqualTo(-0.58f).Within(1e-4f));
            Assert.That(Math.Abs(b.model.EnvTorque(0f, c, 0f)), Is.EqualTo(0.20f).Within(0.005f));
        }

        [Test]
        public void Ship_BadPhase_LeaningTheOtherWayBringsItBack()
        {
            // ψ = 45°: 도장 구간이 2.2°~2.6°로 치우치지만 폭이 좁다. 2.4°만큼 반대로 치우쳐 두면 ±0.2° 근처로 들어온다
            float extra = 0.58f * (float)Math.Tan(2.4 * Math.PI / 180.0) / 0.30f;       // B열에 약 81 g
            float[] a = S2.RunBalanced(3f, Ship(45), extra);
            float lo, hi;
            Bench.Window(a, out lo, out hi);
            Assert.That(lo, Is.GreaterThan(-0.45f));
            Assert.That(hi, Is.LessThan(0.45f));
        }

        [Test]
        public void Stethoscope_PressesPlayerPanForOneSecond()
        {
            RoundMods m = RoundMods.None;
            m.probeMassKg = 0.10f;
            m.probeFromStep = 100;
            m.probeToStep = 200;
            Assert.IsFalse(m.ProbeActive(99));
            Assert.IsTrue(m.ProbeActive(100));
            Assert.IsTrue(m.ProbeActive(199));
            Assert.IsFalse(m.ProbeActive(200));

            float[] a = S2.RunBalanced(3f, m);
            Assert.That(S2.Peak(a), Is.EqualTo(3.6f).Within(0.06f), "균형 배치에서 최대 3.6°");
            float lo, hi;
            Bench.Window(a, out lo, out hi);
            Assert.That(lo, Is.EqualTo(-1.8f).Within(0.06f));
            Assert.That(hi, Is.EqualTo(0.6f).Within(0.06f));
            for (int s = 0; s < 100; s++) Assert.AreEqual(0f, a[s], 1e-5f, "1.0초 전에는 누르지 않는다");
        }

        [Test]
        public void WoodPlank_WeakensMagnetsAndLowersCenterOfMass()
        {
            var b = new Bench();
            RoundDef round = b.boss.rounds[0];
            b.Place(b.Add(PrototypeContent.Magnet), "C2");
            b.model.Build(round, b.layout.placed, b.bag, b.rules, null, RoundMods.None);
            Composite plain = b.model.Evaluate(0f, 0f);

            RoundMods m = RoundMods.None;
            m.magnetForceMul = 0.4f;
            m.boardMassKg = 0.40f;
            b.model.Build(round, b.layout.placed, b.bag, b.rules, null, m);
            Composite board = b.model.Evaluate(0f, 0f);

            Assert.That(board.ForceMoment, Is.EqualTo(plain.ForceMoment * 0.4f).Within(1e-4f), "자석 힘 0.4배");
            Assert.That(board.KMag, Is.EqualTo(plain.KMag * 0.4f).Within(1e-4f), "불안정도도 0.4배");
            Assert.That(board.Sx, Is.EqualTo(plain.Sx).Within(1e-5f), "판 무게는 양쪽이 상쇄된다");
            Assert.That(board.MassTotal, Is.EqualTo(plain.MassTotal + 0.80f).Within(1e-4f));
            Assert.That(board.Sy, Is.EqualTo(plain.Sy - 0.80f * 0.10f).Within(1e-4f), "판은 접시 면 높이에 있다");
            Assert.AreEqual(b.model.PointCount, 2 + round.weights.Length + 1);
            Assert.IsTrue(b.model.IsBoardPoint(0));
            Assert.IsTrue(b.model.IsBoardPoint(1));
        }

        [Test]
        public void HolyFire_BurnsClothAtOnePointFiveSeconds()
        {
            var b = new Bench();
            RoundDef round = b.boss.rounds[0];
            b.Place(b.Add(PrototypeContent.Cloth), "A1");
            b.Place(b.Add(PrototypeContent.Lead), "A1");
            b.Place(b.Add(PrototypeContent.Lead), "B2");
            RoundMods m = RoundMods.None;
            m.coverBurnStep = 150;
            b.model.Build(round, b.layout.placed, b.bag, b.rules, null, m);

            b.model.Evaluate(1.49f, 0f);
            Assert.IsFalse(b.model.CoverBurned);
            Assert.AreEqual(0, b.model.CountExposed(false));
            b.model.Evaluate(1.50f, 0f);
            Assert.IsTrue(b.model.CoverBurned, "스텝 150에 소실");
            Assert.AreEqual(2, b.model.CountExposed(false), "그때부터 숨겼던 소품이 전부 노출");

            // 되감으면 천이 돌아온다
            b.model.Evaluate(0f, 0f);
            Assert.IsFalse(b.model.CoverBurned);
            Assert.AreEqual(0, b.model.CountExposed(false));
        }

        [Test]
        public void ChangingCores_OnlyMeltingOnesAreHeard()
        {
            var b = new Bench();
            RoundDef round = b.boss.rounds[0];
            b.Place(b.Bar(PrototypeContent.Ice), "A1");
            b.Place(b.Bar(PrototypeContent.Lead), "B1");
            b.Place(b.Bar(), "C1");
            b.Place(b.Add(PrototypeContent.Ice), "A3");         // 틀 밖의 얼음은 속 아이템이 아니다
            b.model.Build(round, b.layout.placed, b.bag, b.rules, null, RoundMods.None);
            Assert.AreEqual(1, b.model.CountChangingCores(1f, 2f));
        }

        [Test]
        public void Preview_IgnoresEnvironmentAndProbe_ButKeepsBoards()
        {
            var b = new Bench();
            RoundDef round = b.boss.rounds[0];
            b.Place(b.Bar(PrototypeContent.Lead), "B1");
            b.Place(b.Bar(PrototypeContent.Lead), "B3", rotated: true);
            PreviewResult plain = Preview.Compute(round, b.layout, b.bag, b.rules, RoundMods.None, 3f, new ScaleModel());

            RoundMods m = Ship(45);
            m.probeMassKg = 0.10f;
            m.probeFromStep = 0;
            m.probeToStep = 300;
            m.coverBurnStep = 0;
            PreviewResult env = Preview.Compute(round, b.layout, b.bag, b.rules, m, 3f, new ScaleModel());
            Assert.That(env.theta0, Is.EqualTo(plain.theta0).Within(1e-5f));
            Assert.That(env.theta30, Is.EqualTo(plain.theta30).Within(1e-5f));

            m = RoundMods.None;
            m.boardMassKg = 0.40f;
            PreviewResult board = Preview.Compute(round, b.layout, b.bag, b.rules, m, 3f, new ScaleModel());
            Assert.That(board.kGrav, Is.GreaterThan(plain.kGrav), "판이 무게중심을 내려 복원력이 는다");
        }
    }

    /// <summary>보스 5명 20거래 데이터 (2단계 명세 2.1~2.3).</summary>
    public class Stage2ContentTests
    {
        // 거래 번호, 요구 금괴, 보스 추 합계, 보스 토크, 최대 지급
        static readonly object[] Table =
        {
            new object[] { 1, 2, 2.00f, 0.600f, 220 }, new object[] { 2, 3, 3.00f, 0.900f, 330 },
            new object[] { 3, 4, 4.00f, 1.260f, 440 }, new object[] { 4, 5, 5.00f, 1.560f, 550 },
            new object[] { 5, 3, 3.15f, 0.95f, 363 }, new object[] { 6, 4, 4.20f, 1.22f, 484 },
            new object[] { 7, 5, 5.25f, 1.63f, 605 }, new object[] { 8, 6, 6.30f, 1.83f, 726 },
            new object[] { 9, 4, 4.40f, 1.32f, 528 }, new object[] { 10, 5, 5.50f, 1.60f, 660 },
            new object[] { 11, 6, 6.60f, 2.05f, 792 }, new object[] { 12, 6, 6.60f, 1.85f, 792 },
            new object[] { 13, 4, 4.60f, 1.43f, 572 }, new object[] { 14, 5, 5.75f, 1.67f, 715 },
            new object[] { 15, 6, 6.90f, 2.07f, 858 }, new object[] { 16, 7, 8.05f, 2.33f, 1001 },
            new object[] { 17, 5, 6.00f, 1.80f, 825 }, new object[] { 18, 6, 7.20f, 2.23f, 990 },
            new object[] { 19, 7, 8.40f, 2.44f, 1155 }, new object[] { 20, 8, 9.60f, 2.78f, 1320 }
        };

        static RoundDef Deal(int number, out BossDef boss)
        {
            BossDef[] acts = Stage2Content.Campaign();
            boss = acts[(number - 1) / 4];
            return boss.rounds[(number - 1) % 4];
        }

        [TestCaseSource("Table")]
        public void Deal_MatchesSpecTable(int number, int bars, float massKg, float torque, int payoutG)
        {
            BossDef boss;
            RoundDef round = Deal(number, out boss);
            Assert.AreEqual(bars, round.requiredBars);
            Assert.AreEqual(payoutG, round.requiredBars * round.payoutPerBarG);

            float[] pieces = { 2f, 1f, 0.5f, 0.2f, 0.1f, 0.05f };
            var seen = new bool[3, 3];
            float mass = 0f, tq = 0f;
            foreach (BossWeight w in round.weights)
            {
                Assert.Contains(w.massKg, pieces, "보스 추는 정해진 조각으로만 만든다");
                Assert.IsFalse(seen[w.cell.x, w.cell.y], "한 칸에 추 하나");
                seen[w.cell.x, w.cell.y] = true;
                mass += w.massKg;
                tq += w.massKg * ScaleGeometry.ArmOfColumn(w.cell.x);
            }
            Assert.That(mass, Is.EqualTo(massKg).Within(1e-3f));
            Assert.That(tq, Is.EqualTo(torque).Within(0.0025f), "명세 표의 토크");
            Assert.LessOrEqual(round.weights.Length + 2 + 18, ScaleModel.MaxPoints, "나무판과 가득 찬 접시까지 들어가야 한다");
        }

        [Test]
        public void Bosses_HaveTheirOwnRules()
        {
            BossDef[] acts = Stage2Content.Campaign();
            Assert.AreEqual(5, acts.Length);
            string[] names = { "고리대금업자", "맹인 감정사", "밀수선장", "광신도", "악마" };
            int[] payout = { 110, 121, 132, 143, 165 };
            float[] perBarKg = { 1.00f, 1.05f, 1.10f, 1.15f, 1.20f };
            CounterKind[] counters = { CounterKind.HeatLamp, CounterKind.Stethoscope, CounterKind.WoodPlank, CounterKind.HolyFire, CounterKind.SealTopTwoTags };
            ItemTag[] triggers = { ItemTag.IceHeat, ItemTag.Hollow, ItemTag.Magnetic, ItemTag.Conceal, ItemTag.None };
            EnvKind[] envs = { EnvKind.None, EnvKind.Basement, EnvKind.Ship, EnvKind.None, EnvKind.None };
            for (int a = 0; a < 5; a++)
            {
                Assert.AreEqual(names[a], acts[a].displayName);
                Assert.AreEqual(4, acts[a].rounds.Length);
                Assert.AreEqual(counters[a], acts[a].counter.kind);
                Assert.AreEqual(triggers[a], acts[a].counter.triggerTag);
                Assert.AreEqual(envs[a], acts[a].env);
                Assert.AreEqual(a == 4, acts[a].fullRepay, "전액 상환은 악마만");
                foreach (RoundDef r in acts[a].rounds)
                {
                    Assert.AreEqual(payout[a], r.payoutPerBarG);
                    float mass = 0f;
                    foreach (BossWeight w in r.weights) mass += w.massKg;
                    Assert.That(mass / r.requiredBars, Is.EqualTo(perBarKg[a]).Within(1e-3f), "금괴당 요구 무게");
                }
            }
            Assert.IsTrue(acts[1].noExposure);
            Assert.AreEqual(5, acts[1].forgeryTapAdd);
            Assert.AreEqual(30, acts[1].collapseAdd);
            Assert.AreEqual(6f, acts[2].swingLimitDeg);
            Assert.AreEqual(10, acts[2].swingAdd);
            Assert.AreEqual(40, acts[3].exposedForgeryAdd);
            Assert.AreEqual(150, acts[4].suspicionMulPercent);
            Assert.AreEqual(10, acts[4].rewindAdd);
        }

        [Test]
        public void MaxPayoutPerAct_MatchesSpec()
        {
            BossDef[] acts = Stage2Content.Campaign();
            int[] expected = { 1540, 2178, 2772, 3146, 4290 };
            for (int a = 0; a < 5; a++)
            {
                int sum = 0;
                foreach (RoundDef r in acts[a].rounds) sum += r.requiredBars * r.payoutPerBarG;
                Assert.AreEqual(expected[a], sum, "액트 " + (a + 1));
            }
        }

        [Test]
        public void MaintenanceEvents_FollowDealNumbers()
        {
            // 장물아비는 짝수 거래 뒤 (액트 마지막 거래 뒤에는 정산 다음), 첩보는 3의 배수 거래 뒤
            for (int n = 1; n <= 20; n++)
            {
                BossDef boss;
                RoundDef r = Deal(n, out boss);
                bool last = n % 4 == 0;
                bool intel = n % 3 == 0;
                if (last)
                {
                    Assert.AreEqual(MaintenanceEvent.ActSettlement, r.eventAfter, "R" + n);
                    Assert.AreEqual(intel, r.intelAfter, "R" + n);
                }
                else if (n % 2 == 0)
                {
                    Assert.AreEqual(MaintenanceEvent.FenceHalfPrice, r.eventAfter, "R" + n);
                    Assert.AreEqual(intel, r.intelAfter, "R" + n);
                }
                else
                {
                    Assert.AreEqual(intel ? MaintenanceEvent.Intel : MaintenanceEvent.BasicShop, r.eventAfter, "R" + n);
                    Assert.IsFalse(r.intelAfter, "R" + n);
                }
            }
        }
    }
    /// <summary>화면 배치: 어떤 창 크기에서도 저울이 화면 안에 있고, 아래쪽 가방 판이 접시를 가리지 않아야 한다.</summary>
    public class HudLayoutTests
    {
        const float ShelfTop = 146f;        // 가방 판의 높이와 밑의 틈 (Hud.Deal.cs의 ShelfH + 12)

        [TestCase(1920, 1080)]
        [TestCase(1280, 720)]
        [TestCase(960, 540)]
        [TestCase(800, 450)]
        [TestCase(640, 360)]
        [TestCase(1280, 800)]       // 16:10
        [TestCase(1024, 768)]       // 4:3
        [TestCase(800, 600)]
        [TestCase(1280, 1024)]      // 5:4
        [TestCase(2560, 1080)]      // 21:9
        public void NothingCoversTheScale(int w, int h)
        {
            float k = HudLayout.Scale(w, h), fov = HudLayout.FovDeg(w, h), uw = w / k, uh = h / k;
            Assert.IsTrue(HudLayout.Fits(w, h));
            Assert.LessOrEqual(HudLayout.StageEdgePx(h, fov), w * 0.5f - HudLayout.Margin * k + 0.5f);
            Assert.GreaterOrEqual(fov, HudLayout.BaseFovDeg);
            Assert.Less(fov, HudLayout.MaxFovDeg);
            CameraPose cam = CameraPlan.Place;
            float pan = cam.Screen(new Vec3f(ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop - StageGeometry.PanSink - 0.02f, -StageGeometry.PanRimR), fov, uw, uh).y;
            float foot = cam.Screen(new Vec3f(0f, StageGeometry.TableY, -0.07f), fov, uw, uh).y;
            float dial = cam.Screen(new Vec3f(0f, ScaleDial.OuterRadius, ScaleDial.DialZ), fov, uw, uh).y;
            Assert.Less(pan, uh - ShelfTop - 60f, "접시와 가방 판 사이에 평형계의 자리가 남는다");
            Assert.Less(foot, uh - ShelfTop + 10f, "저울의 발이 가방 판에 묻히지 않는다");
            Assert.Greater(dial, 8f, "눈금판이 화면 위로 나가지 않는다");
        }

        [Test]
        public void OnlyTallWindows_WidenTheFieldOfView()
        {
            Assert.AreEqual(40f, HudLayout.FovDeg(1920, 1080), 1e-3f);
            Assert.AreEqual(40f, HudLayout.FovDeg(1280, 720), 1e-3f);
            Assert.AreEqual(40f, HudLayout.FovDeg(1024, 768), 1e-3f);
            Assert.Greater(HudLayout.FovDeg(700, 900), 40f, "세로로 긴 창에서는 시야각을 넓혀 두 접시를 다 넣는다");
            Assert.Greater(HudLayout.FovDeg(600, 900), HudLayout.FovDeg(700, 900));
        }

        [Test]
        public void StageEdge_MatchesTheCamera()
        {
            // 시야각을 정하는 어림과 실제 카메라가 같은 점을 같은 자리에 놓는다
            var rim = new Vec3f(ScaleGeometry.PanCenterX + StageGeometry.PanRimR, -ScaleGeometry.PanDrop - StageGeometry.PanSink, -0.06f);
            Assert.That(CameraPlan.Place.Screen(rim, 40f, 1280f, 720f).x - 640f, Is.EqualTo(HudLayout.StageEdgePx(720f, 40f)).Within(0.5f));
            Vec2f middle = CameraPlan.Place.Screen(CameraPlan.Place.target, 40f, 1280f, 720f);
            Assert.That(middle.x, Is.EqualTo(640f).Within(0.01f));
            Assert.That(middle.y, Is.EqualTo(360f).Within(0.01f));
        }

        [Test]
        public void Scale_FollowsTheSmallerSide()
        {
            Assert.That(HudLayout.Scale(1280, 720), Is.EqualTo(0.8f).Within(1e-4f));
            Assert.That(HudLayout.Scale(1920, 1080), Is.EqualTo(1.2f).Within(1e-4f));
            Assert.That(HudLayout.Scale(1024, 768), Is.EqualTo(768f / 900f).Within(1e-4f));
            Assert.That(HudLayout.Scale(1000, 1000), Is.EqualTo(1000f / HudLayout.MinWidth).Within(1e-4f), "가로가 좁으면 가로에 맞춘다");
            Assert.That(HudLayout.Scale(320, 180), Is.EqualTo(HudLayout.MinScale).Within(1e-4f), "글자를 읽을 수 있게 더 줄이지는 않는다");
        }

        [Test]
        public void TooNarrowWindow_IsReportedAsNotFitting()
        {
            Assert.IsFalse(HudLayout.Fits(300, 900), "세로로 아주 긴 창은 맞추지 못한다");
            Assert.AreEqual(HudLayout.MaxFovDeg, HudLayout.FovDeg(300, 900), 1e-3f);
            Assert.IsTrue(HudLayout.Fits(640, 480));
        }
    }
}
