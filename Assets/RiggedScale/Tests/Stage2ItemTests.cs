using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>2단계 소품 30종으로 저울만 돌려 보는 작업대.</summary>
    public sealed class Lab
    {
        public readonly ItemDef[] items = Stage2Items.All();
        public readonly RunRules rules = PrototypeContent.Rules();
        public readonly Bag bag = new Bag();
        public readonly PanLayout layout;
        public readonly ScaleModel model = new ScaleModel();
        public RoundDef round = new RoundDef();
        public RoundMods mods = RoundMods.None;
        public RampageRoll[] rolls;

        public Lab() { layout = new PanLayout(bag, rules); }

        public ItemDef Def(string id)
        {
            foreach (ItemDef d in items) if (d.id == id) return d;
            throw new ArgumentException(id);
        }

        public ItemInstance Add(string id) { return bag.Add(Def(id)); }

        /// <summary>내구도 1(폭주 상태)로 넣는다.</summary>
        public ItemInstance AddWorn(string id)
        {
            ItemInstance it = Add(id);
            it.durability = 1;
            return it;
        }

        public ItemInstance Weight(float kg) { return bag.Add(S2.TestWeight(kg)); }

        /// <summary>겉 소품에 속을 채운다 (금괴 틀, 대형 틀, 속 빈 추).</summary>
        public ItemInstance Filled(string shellId, params string[] coreIds)
        {
            ItemInstance shell = Add(shellId);
            foreach (string id in coreIds)
            {
                ItemInstance core = Add(id);
                Assert.IsTrue(shell.TryInsertCore(core), shellId + " ← " + id);
                bag.Remove(core.uid);
            }
            return shell;
        }

        public ItemInstance Place(ItemInstance it, string cell, bool rotated = false, int dir = 1)
        {
            int col, row;
            Bench.Cell(cell, out col, out row);
            string reason;
            Assert.IsTrue(layout.TryPlace(it.uid, col, row, rotated, dir, out reason), cell + ": " + reason);
            return it;
        }

        /// <summary>보스 추를 B열에 올린다.</summary>
        public Lab Boss(float kg, int col = 1)
        {
            var list = new List<BossWeight>();
            if (round.weights != null) list.AddRange(round.weights);
            list.Add(new BossWeight(kg, col, list.Count % 3));
            round.weights = list.ToArray();
            return this;
        }

        /// <summary>uid의 주사위를 정한다 (0~1). 확률보다 작으면 폭주 효과가 터진다.</summary>
        public Lab Roll(ItemInstance it, float u0, float u1 = 1f, float u2 = 1f)
        {
            var list = new List<RampageRoll>();
            if (rolls != null) list.AddRange(rolls);
            list.Add(new RampageRoll { uid = it.uid, rolled = true, u0 = u0, u1 = u1, u2 = u2 });
            rolls = list.ToArray();
            return this;
        }

        public void Build() { model.Build(round, layout.placed, bag, rules, rolls, mods); }

        public float Static(float t)
        {
            Build();
            Composite c;
            return model.StaticAngleDeg(t, out c);
        }

        public float MassAt(float t)
        {
            Build();
            Composite c = model.Evaluate(t, 0f);
            float bossKg = 0f;
            if (round.weights != null) foreach (BossWeight w in round.weights) bossKg += w.massKg;
            return c.MassTotal - bossKg;
        }

        /// <summary>플레이어 쪽 Σ m·x (kg·m).</summary>
        public float TorqueAt(float t)
        {
            Build();
            Composite c = model.Evaluate(t, 0f);
            float boss = 0f;
            if (round.weights != null) foreach (BossWeight w in round.weights) boss += w.massKg * ScaleGeometry.ArmOfColumn(w.cell.x);
            return c.Sx + boss;
        }

        public float[] Run()
        {
            Build();
            var solver = new AnalyticScaleSolver();
            solver.Begin(model, 1f);
            var angles = new float[ScaleGeometry.Steps];
            for (int s = 0; s < ScaleGeometry.Steps; s++) angles[s] = solver.Step(s);
            return angles;
        }

        public static bool WindowOk(float[] a, float tol = 3.01f)
        {
            for (int s = 250; s < a.Length; s++) if (Math.Abs(a[s]) > tol) return false;
            return true;
        }
    }

    /// <summary>2단계 소품 24종의 수치와 저울 위 동작 (2단계 명세 1.1).</summary>
    public class Stage2ItemTests
    {
        [Test]
        public void Catalog_Has30Items_FivePerTag_SixContraband()
        {
            ItemDef[] all = Stage2Items.All();
            Assert.AreEqual(30, all.Length);
            var ids = new HashSet<string>();
            foreach (ItemDef d in all) Assert.IsTrue(ids.Add(d.id), "중복 id " + d.id);

            int none = 0, contraband = 0;
            var perTag = new Dictionary<ItemTag, int>();
            foreach (ItemDef d in all)
            {
                // 금괴 틀과 대형 틀은 속을 채워야 태그가 붙는다. 명세는 둘을 [속 파내기]로 센다
                ItemTag t = d.tags != ItemTag.None ? d.tags : d.tagsWhenFilled;
                if (t == ItemTag.None) none++;
                else perTag[t] = (perTag.ContainsKey(t) ? perTag[t] : 0) + 1;
                if (d.contraband) contraband++;
            }
            Assert.AreEqual(5, none, "무태그");
            foreach (ItemTag t in new[] { ItemTag.IceHeat, ItemTag.Magnetic, ItemTag.Living, ItemTag.Hollow, ItemTag.Conceal })
                Assert.AreEqual(5, perTag[t], t.ToString());
            Assert.AreEqual(6, contraband);
        }

        [TestCase(Stage2Items.DryIce, 40, 0.50f, 2)]
        [TestCase(Stage2Items.HotIron, 70, 0.80f, 3)]
        [TestCase(Stage2Items.Coolant, 55, 0.15f, 2)]
        [TestCase(Stage2Items.Gunpowder, 120, 0.30f, 2)]
        [TestCase(Stage2Items.IronPlate, 50, 0.30f, 3)]
        [TestCase(Stage2Items.Electromagnet, 140, 0.35f, 3)]
        [TestCase(Stage2Items.RepelMagnet, 90, 0.20f, 3)]
        [TestCase(Stage2Items.MilitaryMagnet, 260, 0.25f, 3)]
        [TestCase(Stage2Items.Crab, 60, 0.45f, 2)]
        [TestCase(Stage2Items.Snail, 30, 0.15f, 2)]
        [TestCase(Stage2Items.Toad, 75, 0.35f, 2)]
        [TestCase(Stage2Items.Snake, 85, 0.50f, 2)]
        [TestCase(Stage2Items.BigGold, 95, 0.70f, 3)]
        [TestCase(Stage2Items.HollowWeight, 55, 0.20f, 3)]
        [TestCase(Stage2Items.Drill, 100, 0.40f, 3)]
        [TestCase(Stage2Items.Acid, 150, 0.30f, 2)]
        [TestCase(Stage2Items.Rug, 110, 0.30f, 3)]
        [TestCase(Stage2Items.Smoke, 65, 0.10f, 2)]
        [TestCase(Stage2Items.Polish, 80, 0.20f, 2)]
        [TestCase(Stage2Items.Ghost, 180, 0.50f, 3)]
        [TestCase(Stage2Items.Sponge, 45, 0.10f, 3)]
        [TestCase(Stage2Items.UnderWeight, 70, 0.50f, 3)]
        [TestCase(Stage2Items.C4, 400, 0.50f, 2)]
        [TestCase(Stage2Items.LeadShot, 300, 3.00f, 3)]
        public void Catalog_PriceWeightDurability_MatchSpec(string id, int price, float kg, int durability)
        {
            ItemDef d = new Lab().Def(id);
            Assert.AreEqual(price, d.priceG);
            Assert.AreEqual(kg, d.massKg, 1e-4f);
            Assert.AreEqual(durability, d.maxDurability);
            Assert.AreEqual(d.category == ItemCategory.General ? 3 : 2, d.maxDurability, "일반 3, 생물·화학 2");
        }

        [TestCase(Stage2Items.Gunpowder, 2)]
        [TestCase(Stage2Items.Ghost, 2)]
        [TestCase(Stage2Items.MilitaryMagnet, 3)]
        [TestCase(Stage2Items.Acid, 3)]
        [TestCase(Stage2Items.LeadShot, 4)]
        [TestCase(Stage2Items.C4, 5)]
        public void Contraband_FirstActs_MatchSpec(string id, int act)
        {
            ItemDef d = new Lab().Def(id);
            Assert.IsTrue(d.contraband);
            Assert.AreEqual(act, d.firstAct);
        }

        // ───── [얼음/열] ─────

        [Test]
        public void DryIce_InBar_Weighs090Then072()
        {
            var lab = new Lab();
            lab.Place(lab.Filled(S2.FakeGold, Stage2Items.DryIce), "B1");
            Assert.AreEqual(0.90f, lab.MassAt(0f), 1e-3f);
            Assert.AreEqual(0.72f, lab.MassAt(3f), 1e-3f);
        }

        [Test]
        public void DryIce_Rampage_IsGoneAtOneSecond()
        {
            var lab = new Lab();
            lab.Place(lab.AddWorn(Stage2Items.DryIce), "B1");
            Assert.AreEqual(0.25f, lab.MassAt(0.5f), 1e-3f);
            Assert.AreEqual(0f, lab.MassAt(1.0f), 1e-3f);
        }

        [Test]
        public void HotIron_DoublesLossOfAdjacentIce_NotDiagonal_NotInsideBar()
        {
            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.HotIron), "B2");
            lab.Place(lab.Add(S2.Ice), "B1");                       // 인접: 0.6 × 0.06 × 3 × 2 = 0.216 손실
            lab.Place(lab.Add(S2.Ice), "A1");                       // 대각선: 0.108 손실
            lab.Place(lab.Filled(S2.FakeGold, S2.Ice), "C2");       // 속 아이템은 인접 효과를 받지 않는다: 0.108 손실
            float lost = lab.MassAt(0f) - lab.MassAt(3f);
            Assert.AreEqual(0.216f + 0.108f + 0.108f, lost, 1e-3f);
        }

        [Test]
        public void LossMultiplier_HeatLampTimesHotIron_IsCappedAtSix()
        {
            var lab = new Lab();
            lab.mods = RoundMods.Melt(3f);
            lab.Place(lab.Add(Stage2Items.HotIron), "B2");
            lab.Place(lab.Add(Stage2Items.HotIron), "A1");
            lab.Place(lab.Add(S2.Ice), "B1");                       // 3 × 2 × 2 = 12배가 아니라 6배
            float lostAt1 = lab.MassAt(0f) - lab.MassAt(1f);
            Assert.AreEqual(0.6f * 0.06f * 6f, lostAt1, 1e-3f);
        }

        [Test]
        public void HotIron_Rampage_BurnsAdjacentClothAtOnePointFive()
        {
            var lab = new Lab();
            lab.Place(lab.Add(S2.Cloth), "A1");
            lab.Place(lab.Add(S2.Lead), "A1");
            lab.Place(lab.AddWorn(Stage2Items.HotIron), "C1");      // 천(A1~B2) 옆 칸
            lab.Build();
            lab.model.Evaluate(1.4f, 0f);
            Assert.IsFalse(lab.model.CoverBurned);
            Assert.AreEqual(1, lab.model.CountExposed(false), "달군 쇳덩이만 보인다");
            lab.model.Evaluate(1.5f, 0f);
            Assert.IsTrue(lab.model.CoverBurned);
            Assert.AreEqual(2, lab.model.CountExposed(false), "천이 타서 납도 보인다");
        }

        [Test]
        public void Coolant_StopsAdjacentLoss_ButOnlyToNormalRateUnderHeatLamp()
        {
            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.Coolant), "B2");
            lab.Place(lab.Add(S2.Ice), "B1");
            lab.Place(lab.Add(Stage2Items.DryIce), "B3");
            Assert.AreEqual(lab.MassAt(0f), lab.MassAt(3f), 1e-4f, "손실 0");

            lab.mods = RoundMods.Melt(3f);
            float lost = lab.MassAt(0f) - lab.MassAt(3f);
            Assert.AreEqual(0.6f * 0.18f + 0.5f * 0.36f, lost, 1e-3f, "백열등이 켜져 있으면 기본 속도까지만");
        }

        [Test]
        public void Coolant_BeatsHotIron()
        {
            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.Coolant), "A1");
            lab.Place(lab.Add(S2.Ice), "B1");
            lab.Place(lab.Add(Stage2Items.HotIron), "C1");
            Assert.AreEqual(lab.MassAt(0f), lab.MassAt(3f), 1e-4f);
        }

        [Test]
        public void Coolant_Rampage_FreezesAdjacentAnimals()
        {
            var lab = new Lab();
            lab.Place(lab.AddWorn(Stage2Items.Coolant), "A2");
            lab.Place(lab.Add(S2.Rat), "A1");
            lab.Run();
            Assert.AreEqual(0, lab.model.LivingMoves);

            var free = new Lab();
            free.Place(free.Add(Stage2Items.Coolant), "A2");
            free.Place(free.Add(S2.Rat), "A1");
            free.Run();
            Assert.AreEqual(2, free.model.LivingMoves, "폭주가 아니면 쥐는 1초, 2초에 걷는다");
        }

        [TestCase(1.5f, false)]
        [TestCase(2.0f, true)]
        [TestCase(2.5f, false)]
        public void Gunpowder_AtTwoSeconds_HidesFourAndAHalfDegrees(float T, bool passes)
        {
            // 양쪽 3 kg에서 플레이어 쪽이 150 g 모자라면 정적 평형각이 4.5°다 (2단계 명세 1.1)
            var lab = new Lab();
            lab.Boss(1f).Boss(1f).Boss(1f);
            ItemInstance powder = lab.Add(Stage2Items.Gunpowder);
            powder.timer = T;
            lab.Place(lab.Weight(3f - 0.15f - 0.30f), "B1");
            lab.Place(powder, "B2");
            Assert.AreEqual(4.5f, lab.Static(0f), 0.1f);
            Assert.AreEqual(passes, Lab.WindowOk(lab.Run()), "T = " + T);
        }

        [Test]
        public void Gunpowder_WithoutIt_SameShortageFails_AndSixteenGramsMoreFails()
        {
            var plain = new Lab();
            plain.Boss(1f).Boss(1f).Boss(1f);
            plain.Place(plain.Weight(3f - 0.15f), "B1");
            Assert.IsFalse(Lab.WindowOk(plain.Run()));

            var more = new Lab();
            more.Boss(1f).Boss(1f).Boss(1f);
            more.Place(more.Weight(3f - 0.17f - 0.30f), "B1");
            more.Place(more.Add(Stage2Items.Gunpowder), "B2");
            Assert.IsFalse(Lab.WindowOk(more.Run()), "170 g은 가리지 못한다");
        }

        [TestCase("A1", 0.24f)]
        [TestCase("B1", 0.30f)]
        [TestCase("C1", 0.36f)]
        public void Gunpowder_Impulse_ScalesWithArm_AndPressesOwnPan(string cell, float arm)
        {
            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.Gunpowder), cell);        // 기본 T = 2.0
            lab.Build();
            Assert.AreEqual(0f, lab.model.Evaluate(1.99f, 0f).Impulse, 1e-6f);
            Assert.AreEqual(-0.25f * arm / 0.30f, lab.model.Evaluate(2.00f, 0f).Impulse, 1e-4f);
            Assert.AreEqual(0f, lab.model.Evaluate(2.01f, 0f).Impulse, 1e-6f);
        }

        [Test]
        public void Gunpowder_ZeroesAdjacentIce_AtBlast_AndWorksInsideBar()
        {
            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.Gunpowder), "B2");
            lab.Place(lab.Add(S2.Ice), "B1");
            float before = lab.MassAt(1.99f), after = lab.MassAt(2.0f);
            Assert.AreEqual(0.6f * (1f - 0.06f * 1.99f), before - 0.30f, 1e-3f);
            Assert.AreEqual(0.30f, after, 1e-3f, "얼음은 사라지고 화약 무게만 남는다");

            var inBar = new Lab();
            inBar.Place(inBar.Filled(S2.FakeGold, Stage2Items.Gunpowder), "B1");
            inBar.Build();
            Assert.AreEqual(-0.25f, inBar.model.Evaluate(2.0f, 0f).Impulse, 1e-4f, "틀 속에서도 각충격은 그대로 전달된다");
        }

        [TestCase(0.2f, 1.5f)]
        [TestCase(0.8f, 2.5f)]
        public void Gunpowder_Rampage_ShiftsHalfSecondEitherWay(float u, float blast)
        {
            var lab = new Lab();
            ItemInstance p = lab.Place(lab.AddWorn(Stage2Items.Gunpowder), "B1");
            lab.Roll(p, u).Build();
            Assert.AreEqual(-0.25f, lab.model.Evaluate(blast, 0f).Impulse, 1e-4f);
            lab.Build();
            Assert.AreEqual(0f, lab.model.Evaluate(2.0f, 0f).Impulse, 1e-6f);
        }

        // ───── [자성] ─────

        [Test]
        public void IronPlate_RemovesAngleGainOfAdjacentMagnets()
        {
            var lab = new Lab();
            lab.Place(lab.Add(S2.Magnet), "B1");
            lab.Build();
            Composite alone = lab.model.Evaluate(0f, 0f);
            Assert.AreEqual(0.30f * 3.9f / 30f * 57.2958f, alone.KMag, 0.01f);

            lab.Place(lab.Add(Stage2Items.IronPlate), "B2");
            lab.Build();
            Composite steady = lab.model.Evaluate(0f, 0f);
            Assert.AreEqual(0f, steady.KMag, 1e-5f, "불안정이 사라진다");
            Assert.AreEqual(alone.ForceMoment, steady.ForceMoment, 1e-5f, "힘은 그대로");
            Assert.AreEqual(steady.ForceMoment, lab.model.Evaluate(0f, -8f).ForceMoment, 1e-5f, "각도가 변해도 일정하다");
        }

        [Test]
        public void IronPlate_Rampage_PullsWithOnePointNine()
        {
            var lab = new Lab();
            lab.Place(lab.AddWorn(Stage2Items.IronPlate), "B1");
            lab.Build();
            Assert.AreEqual(0.30f * 1.9f, lab.model.Evaluate(0f, 0f).ForceMoment, 1e-4f);
        }

        [Test]
        public void Electromagnet_PullsOnlyInsideItsWindow()
        {
            var lab = new Lab();
            ItemInstance em = lab.Place(lab.Add(Stage2Items.Electromagnet), "B1");
            em.timer = 1.0f;
            em.timer2 = 2.0f;
            lab.Build();
            Assert.AreEqual(0f, lab.model.Evaluate(0.99f, 0f).ForceMoment, 1e-5f);
            Assert.AreEqual(0.30f * 5.9f, lab.model.Evaluate(1.0f, 0f).ForceMoment, 1e-4f);
            Assert.AreEqual(0.30f * 5.9f, lab.model.Evaluate(1.99f, 0f).ForceMoment, 1e-4f);
            Assert.AreEqual(0f, lab.model.Evaluate(2.0f, 0f).ForceMoment, 1e-5f);
        }

        [Test]
        public void Electromagnet_Rampage_TurnsOnHalfSecondLate()
        {
            var lab = new Lab();
            ItemInstance em = lab.Place(lab.AddWorn(Stage2Items.Electromagnet), "B1");
            em.timer = 1.0f;
            em.timer2 = 2.0f;
            lab.Build();
            Assert.AreEqual(0f, lab.model.Evaluate(1.49f, 0f).ForceMoment, 1e-5f);
            Assert.AreEqual(0.30f * 5.9f, lab.model.Evaluate(1.5f, 0f).ForceMoment, 1e-4f);
        }

        [Test]
        public void RepelMagnet_PushesUp_AndAddsRestoringStiffness()
        {
            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.RepelMagnet), "B1");
            lab.Build();
            Composite c = lab.model.Evaluate(0f, 0f);
            Assert.AreEqual(-0.30f * 2.9f, c.ForceMoment, 1e-4f, "위로 2.9 N: 약 0.30 kg분 가벼워진다");
            Assert.AreEqual(-1.7f, c.KMag, 0.05f, "B열 기준 복원 강성 +1.7 N·m/rad");
            // 접시가 내려가면 (θ < 0) 더 세게 민다
            Assert.Less(lab.model.Evaluate(0f, -5f).ForceMoment, c.ForceMoment);
        }

        [Test]
        public void RepelMagnet_Rampage_ThirtyPercentTurnsIntoPull()
        {
            var lab = new Lab();
            ItemInstance m = lab.Place(lab.AddWorn(Stage2Items.RepelMagnet), "B1");
            lab.Roll(m, 0.29f).Build();
            Assert.AreEqual(0.30f * 2.9f, lab.model.Evaluate(0f, 0f).ForceMoment, 1e-4f);

            var ok = new Lab();
            ItemInstance m2 = ok.Place(ok.AddWorn(Stage2Items.RepelMagnet), "B1");
            ok.Roll(m2, 0.31f).Build();
            Assert.AreEqual(-0.30f * 2.9f, ok.model.Evaluate(0f, 0f).ForceMoment, 1e-4f);
        }

        [Test]
        public void MilitaryMagnet_IsTwoMagnetsStrong_AndFlipsNeighbours()
        {
            var one = new Lab();
            one.Place(one.Add(S2.Magnet), "B1");
            one.Build();
            float kOne = one.model.Evaluate(0f, 0f).KMag;

            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.MilitaryMagnet), "B1");
            lab.Build();
            Composite c = lab.model.Evaluate(0f, 0f);
            Assert.AreEqual(0.30f * 7.8f, c.ForceMoment, 1e-4f);
            Assert.AreEqual(2f * kOne, c.KMag, 0.01f, "불안정도 자석 2개분");

            var flip = new Lab();
            ItemInstance mil = flip.Place(flip.AddWorn(Stage2Items.MilitaryMagnet), "B1");
            flip.Place(flip.Add(S2.Magnet), "B2");                  // 인접
            flip.Place(flip.Add(S2.Magnet), "A3");                  // 인접 아님
            flip.Roll(mil, 0.1f).Build();
            Assert.AreEqual(-0.30f * 7.8f - 0.30f * 3.9f + 0.24f * 3.9f, flip.model.Evaluate(0f, 0f).ForceMoment, 1e-3f);
        }

        // ───── [생물] ─────

        [Test]
        public void Crab_WalksEvery075_AndBouncesBack()
        {
            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.Crab), "C1", false, 1);   // 바깥으로 가려다 끝이라 돌아선다
            Assert.AreEqual(0.45f * 0.36f, lab.TorqueAt(0.7f), 1e-4f);
            Assert.AreEqual(0.45f * 0.30f, lab.TorqueAt(1.2f), 1e-4f, "0.75초에 B열로");
            Assert.AreEqual(0.45f * 0.24f, lab.TorqueAt(2.0f), 1e-4f, "1.5초에 A열로");
            Assert.AreEqual(0.45f * 0.30f, lab.TorqueAt(2.9f), 1e-4f, "2.25초에 다시 B열로");
            Assert.AreEqual(3, lab.model.LivingMoves);
        }

        [Test]
        public void Crab_Rampage_WalksEvery04()
        {
            var lab = new Lab();
            lab.Place(lab.AddWorn(Stage2Items.Crab), "A1", false, 1);
            lab.Run();
            Assert.AreEqual(7, lab.model.LivingMoves, "0.4초부터 2.8초까지 일곱 번");
        }

        [Test]
        public void Snail_SlidesOneCellOverThreeSeconds()
        {
            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.Snail), "A1", false, 1);
            Assert.AreEqual(0.15f * 0.24f, lab.TorqueAt(0f), 1e-5f);
            Assert.AreEqual(0.15f * 0.27f, lab.TorqueAt(1.5f), 1e-5f);
            Assert.AreEqual(0.15f * 0.30f, lab.TorqueAt(3.0f), 1e-5f);
            Assert.AreEqual(1, lab.model.LivingMoves, "이동 1회로 센다");
        }

        [Test]
        public void Snail_LeavingTheCloth_IsExposedAfterHalfway()
        {
            var lab = new Lab();
            lab.Place(lab.Add(S2.Cloth), "A1");                     // A1~B2
            lab.Place(lab.Add(Stage2Items.Snail), "B1", false, 1);  // 천 밖 C1로 나간다
            lab.Build();
            lab.model.Evaluate(1.4f, 0f);
            Assert.AreEqual(0, lab.model.CountExposed(false));
            lab.model.Evaluate(1.6f, 0f);
            Assert.AreEqual(1, lab.model.CountExposed(false));
        }

        [Test]
        public void Snail_Rampage_AddsOneTraceForThisDeal()
        {
            var lab = new Lab();
            ItemInstance snail = lab.Place(lab.AddWorn(Stage2Items.Snail), "A1");
            Assert.AreEqual(1, lab.layout.TraceSum());
            Assert.AreEqual(0, snail.trace, "소품에 남는 흔적은 아니다");
        }

        [Test]
        public void Toad_JumpsTwoCellsOverTheMiddle_AndLandsWithImpulse()
        {
            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.Toad), "A1", false, 1);
            lab.Place(lab.Add(S2.Lead), "B1");                      // 가운데 칸의 소품을 넘는다
            lab.Build();
            Assert.AreEqual(0f, lab.model.Evaluate(1.49f, 0f).Impulse, 1e-6f);
            Assert.AreEqual(-0.05f, lab.model.Evaluate(1.5f, 0f).Impulse, 1e-5f);
            Assert.AreEqual(0.35f * 0.36f + 0.6f * 0.30f, lab.TorqueAt(2.0f), 1e-4f);
        }

        [Test]
        public void Toad_StaysWhenLandingCellIsTaken()
        {
            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.Toad), "A1", false, 1);
            lab.Place(lab.Add(S2.Lead), "C1");
            lab.Build();
            Assert.AreEqual(0f, lab.model.Evaluate(1.5f, 0f).Impulse, 1e-6f);
            Assert.AreEqual(0.35f * 0.24f + 0.6f * 0.36f, lab.TorqueAt(2.0f), 1e-4f);
            Assert.AreEqual(0, lab.model.LivingMoves);
        }

        [TestCase(0.2f, 1.0f)]
        [TestCase(0.7f, 2.0f)]
        public void Toad_Rampage_JumpsAtOneOrTwoSeconds(float u, float at)
        {
            var lab = new Lab();
            ItemInstance toad = lab.Place(lab.AddWorn(Stage2Items.Toad), "A1", false, 1);
            lab.Roll(toad, u).Build();
            Assert.AreEqual(-0.05f, lab.model.Evaluate(at, 0f).Impulse, 1e-5f);
        }

        [Test]
        public void Snake_HoldsAnimalsThatEnterNextToIt()
        {
            var free = new Lab();
            free.Place(free.Add(Stage2Items.Crab), "A1", false, 1);
            free.Run();
            Assert.AreEqual(3, free.model.LivingMoves);

            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.Snake), "C2");            // C2~C3. 옆 칸은 C1, B2, B3
            lab.Place(lab.Add(Stage2Items.Crab), "A1", false, 1);
            lab.Run();
            Assert.AreEqual(2, lab.model.LivingMoves, "1.5초에 C1에 들어와서 멈춘다");
            Assert.AreEqual(0.5f * 0.36f + 0.45f * 0.36f, lab.TorqueAt(2.9f), 1e-4f);
        }

        [Test]
        public void Snake_Rampage_AdvancesOneCellWhenLaidAcross()
        {
            var lab = new Lab();
            lab.Place(lab.AddWorn(Stage2Items.Snake), "A1", true, 1);       // A1~B1, 머리는 바깥쪽
            Assert.AreEqual(0.5f * 0.27f, lab.TorqueAt(1.4f), 1e-4f);
            Assert.AreEqual(0.5f * 0.33f, lab.TorqueAt(2.0f), 1e-4f, "1.5초에 B1~C1로");
        }

        // ───── [속 파내기] ─────

        [Test]
        public void BigGold_CountsAsTwoBars_HoldsTwoCores_AndIsTall()
        {
            var lab = new Lab();
            ItemInstance big = lab.Filled(Stage2Items.BigGold, S2.Lead, S2.Lead);
            Assert.AreEqual(2, lab.bag.BarCount);
            Assert.AreEqual(2, big.data.bagSlots);
            Assert.AreEqual(215, big.BaseCostG, "95 + 60 + 60");
            lab.Place(big, "B1");
            Assert.AreEqual(1.90f, lab.MassAt(0f), 1e-3f);
            Assert.AreEqual(2, lab.layout.VisibleBarCount(false));
            lab.Build();
            Assert.AreEqual(2, lab.model.VisibleBarCount(false));

            // 위에 올릴 수 없고, 옆 금괴 위 2층도 이 칸은 막는다
            ItemInstance bar = lab.Add(S2.FakeGold);
            Cell3 cell;
            string reason;
            Assert.IsFalse(lab.layout.CanPlace(bar.uid, 1, 0, false, out cell, out reason));

            ItemInstance third = lab.Add(S2.Lead);
            Assert.IsFalse(big.TryInsertCore(third), "속칸은 2개");
        }

        [Test]
        public void BigGold_CanBeTakenOffThePanAgain()
        {
            var lab = new Lab();
            ItemInstance big = lab.Place(lab.Add(Stage2Items.BigGold), "B1");
            lab.Place(lab.Add(S2.Lead), "A1");
            Assert.AreEqual(1, lab.layout.Remove(big.uid));
            Assert.AreEqual(1, lab.layout.placed.Count);
            Assert.IsFalse(lab.layout.IsPlaced(big.uid));
            lab.Place(big, "C2");
        }

        [Test]
        public void UnderWeight_MovesBetweenColumns_AndComesOff()
        {
            RunController rc = S2.Full(PrototypeContent.Moneylender());
            S2.ToPlacement(rc);
            ItemInstance under = S2.Give(rc, Stage2Items.UnderWeight);
            S2.Place(rc, under, "A1");
            string reason;
            Assert.IsTrue(rc.TryMove(under.uid, 2, 2, false, 1, out reason), reason);
            Assert.AreEqual(2, rc.layout.placed[rc.layout.IndexOf(under.uid)].cell.x);
            Assert.AreEqual(PlacedItem.HangLayer, rc.layout.placed[rc.layout.IndexOf(under.uid)].cell.z);
            Assert.IsTrue(rc.RemoveFromPan(under.uid));
            Assert.AreEqual(0, rc.layout.placed.Count);
        }

        [Test]
        public void BigGold_CannotStandOnCoveredCells()
        {
            var lab = new Lab();
            lab.Place(lab.Add(S2.Cloth), "A1");
            ItemInstance big = lab.Add(Stage2Items.BigGold);
            Cell3 cell;
            string reason;
            Assert.IsFalse(lab.layout.CanPlace(big.uid, 0, 0, false, out cell, out reason));
            Assert.IsTrue(lab.layout.CanPlace(big.uid, 2, 0, false, out cell, out reason), reason);
        }

        [Test]
        public void HollowWeight_IsNeverExposed_AndCarriesItsCoreTags()
        {
            var lab = new Lab();
            ItemInstance w = lab.Filled(Stage2Items.HollowWeight, S2.Magnet);
            lab.Place(w, "B1");
            lab.Run();
            Assert.AreEqual(0, lab.model.CountExposed(false));
            Assert.AreEqual(0, lab.model.CountExposed(true));
            Assert.AreEqual(ItemTag.Hollow | ItemTag.Magnetic, w.Tags);
            Assert.AreEqual(0.40f, lab.MassAt(0f), 1e-4f);
        }

        [Test]
        public void Acid_InsideBar_EatsFifteenPercentPerSecond_OfShellPlusAcid()
        {
            var lab = new Lab();
            lab.Place(lab.Filled(S2.FakeGold, Stage2Items.Acid), "B1");
            Assert.AreEqual(0.70f, lab.MassAt(0f), 1e-4f);
            Assert.AreEqual(0.70f * 0.70f, lab.MassAt(2f), 1e-3f);
            Assert.AreEqual(0.70f * 0.55f, lab.MassAt(3f), 1e-3f);

            var worn = new Lab();
            ItemInstance bar = worn.Add(S2.FakeGold);
            ItemInstance acid = worn.AddWorn(Stage2Items.Acid);
            Assert.IsTrue(bar.TryInsertCore(acid));
            worn.bag.Remove(acid.uid);
            worn.Place(bar, "B1");
            Assert.AreEqual(0.70f * 0.40f, worn.MassAt(2f), 1e-3f, "폭주는 2배");
        }

        [Test]
        public void Acid_OutsideBar_EatsFivePercentOfNeighbours_ShellOnly()
        {
            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.Acid), "B2");
            lab.Place(lab.Add(S2.Lead), "B1");                          // 0.60 → 0.51
            lab.Place(lab.Filled(S2.FakeGold, S2.Lead), "A2");          // 틀 0.40 → 0.34, 속 납은 그대로
            lab.Place(lab.Add(S2.Lead), "A1");                          // 대각선: 그대로
            float lost = lab.MassAt(0f) - lab.MassAt(3f);
            Assert.AreEqual(0.60f * 0.15f + 0.40f * 0.15f, lost, 1e-3f);
        }

        [Test]
        public void Stethoscope_HearsAcidAndDryIceCores_NotLead()
        {
            var lab = new Lab();
            lab.Place(lab.Filled(S2.FakeGold, Stage2Items.Acid), "A1");
            lab.Place(lab.Filled(S2.FakeGold, Stage2Items.DryIce), "B1");
            lab.Place(lab.Filled(S2.FakeGold, S2.Lead), "C1");
            lab.Build();
            Assert.AreEqual(2, lab.model.CountChangingCores(1f, 2f));
        }

        // ───── [은폐/천] ─────

        [Test]
        public void Rug_HidesSixCells()
        {
            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.Rug), "A1");                  // A1~C2
            lab.Place(lab.Add(S2.Lead), "C2");
            lab.Place(lab.Add(S2.Rat), "A1", false, 1);
            lab.Place(lab.Add(S2.Lead), "C3");                          // 융단 밖
            lab.Run();
            Assert.AreEqual(1, lab.model.CountExposed(false));
            Assert.AreEqual(0f, lab.Def(Stage2Items.Rug).massCountsOnScale ? 1f : 0f, "저울 계산 0");
            Assert.AreEqual(2, lab.Def(Stage2Items.Rug).bagSlots);
        }

        [Test]
        public void Smoke_HidesItselfAndEightNeighbours_AndBarsInsideDoNotCount()
        {
            var lab = new Lab();
            lab.Place(lab.Add(Stage2Items.Smoke), "A1");                // A1, B1, A2, B2를 가린다
            lab.Place(lab.Add(S2.Lead), "A2");
            lab.Place(lab.Add(S2.FakeGold), "B1");                      // B1~B2, 대각선 칸까지 연기 속: 수량에서 빠진다
            lab.Place(lab.Add(S2.FakeGold), "C1");
            lab.Place(lab.Add(S2.Lead), "C3");                          // 연기 밖
            Assert.AreEqual(1, lab.layout.VisibleBarCount(false));
            lab.Run();
            Assert.AreEqual(1, lab.model.CountExposed(false), "C3의 납만");
            Assert.AreEqual(1, lab.model.VisibleBarCount(false));
            Assert.AreEqual(1, lab.model.VisibleBarCount(true), "천을 벗겨도 연기는 그대로다");
            Assert.AreEqual(1, lab.model.CountExposed(true));
        }

        [Test]
        public void Smoke_Rampage_ClearsAtOnePointFive()
        {
            var lab = new Lab();
            lab.Place(lab.AddWorn(Stage2Items.Smoke), "A1");
            lab.Place(lab.Add(S2.Lead), "B2");
            lab.Place(lab.Add(S2.FakeGold), "B1", true);                // B1~C1 가로
            lab.Build();
            lab.model.Evaluate(1.4f, 0f);
            Assert.AreEqual(0, lab.model.CountExposed(false));
            Assert.AreEqual(0, lab.model.VisibleBarCount(false));
            lab.model.Evaluate(1.5f, 0f);
            Assert.AreEqual(2, lab.model.CountExposed(false), "연막 향과 납");
            Assert.AreEqual(1, lab.model.VisibleBarCount(false), "걷히면 금괴도 다시 센다");
        }

        [Test]
        public void Smoke_DoesNothingUnderHolyFire()
        {
            var lab = new Lab();
            lab.mods.smokeDisabled = true;
            lab.layout.SmokeDisabled = true;
            lab.Place(lab.Add(Stage2Items.Smoke), "A1");
            lab.Place(lab.Add(S2.FakeGold), "B1");
            Assert.AreEqual(1, lab.layout.VisibleBarCount(false));
            lab.Run();
            Assert.AreEqual(1, lab.model.CountExposed(false), "향 자신이 보인다");
        }

        [Test]
        public void Ghost_IsInvisible_UnlessHolyFireOrRampageRoll()
        {
            var lab = new Lab();
            ItemInstance g = lab.Place(lab.Add(Stage2Items.Ghost), "B1");
            lab.Run();
            Assert.AreEqual(0, lab.model.CountExposed(false));
            Assert.AreEqual(0, lab.model.CountExposed(true), "천을 벗겨도 안 보인다");

            lab.mods.ghostRevealed = true;
            lab.Run();
            Assert.AreEqual(1, lab.model.CountExposed(false));
            Assert.AreEqual(1, lab.model.CountExposedContraband(false));

            var worn = new Lab();
            ItemInstance w = worn.Place(worn.AddWorn(Stage2Items.Ghost), "B1");
            worn.Roll(w, 0.29f).Build();
            worn.model.Evaluate(1.4f, 0f);
            Assert.AreEqual(0, worn.model.CountExposed(false));
            worn.model.Evaluate(1.5f, 0f);
            Assert.AreEqual(1, worn.model.CountExposed(false), "30% 확률로 1.5초에 드러난다");

            var lucky = new Lab();
            ItemInstance l = lucky.Place(lucky.AddWorn(Stage2Items.Ghost), "B1");
            lucky.Roll(l, 0.31f);
            lucky.Run();
            Assert.AreEqual(0, lucky.model.CountExposed(false));
            Assert.AreEqual(g.data.massKg, 0.5f, 1e-5f);
        }

        // ───── 무태그 ─────

        [Test]
        public void Sponge_MovesMeltedIceWeightToItsOwnColumn()
        {
            var lab = new Lab();
            lab.Place(lab.Add(S2.Ice), "B1");
            lab.Place(lab.Add(Stage2Items.Sponge), "C1");
            Assert.AreEqual(0.70f, lab.MassAt(3f), 1e-4f, "녹은 물을 그대로 받아 전체 무게는 같다");
            float lost = 0.6f * 0.18f;
            Assert.AreEqual(0.6f * 0.30f + 0.1f * 0.36f + lost * (0.36f - 0.30f), lab.TorqueAt(3f), 1e-4f);
        }

        [Test]
        public void Sponge_Rampage_AbsorbsHalf_AndNeverDryIce()
        {
            var lab = new Lab();
            lab.Place(lab.Add(S2.Ice), "B1");
            lab.Place(lab.AddWorn(Stage2Items.Sponge), "C1");
            Assert.AreEqual(0.70f - 0.054f, lab.MassAt(3f), 1e-4f);

            var dry = new Lab();
            dry.Place(dry.Add(Stage2Items.DryIce), "B1");
            dry.Place(dry.Add(Stage2Items.Sponge), "C1");
            Assert.AreEqual(0.32f + 0.10f, dry.MassAt(3f), 1e-4f, "드라이아이스는 물이 남지 않는다");
        }

        [Test]
        public void UnderWeight_LowersTheCentre_ToleranceGoesFrom101To123Grams()
        {
            // 양쪽 3 kg. 허용 무게 차 = |Sy| × tan 3° ÷ 0.30
            var lab = new Lab();
            lab.Boss(1f).Boss(1f).Boss(1f);
            lab.Place(lab.Weight(3f), "B1");
            lab.Build();
            float tan3 = (float)Math.Tan(3.0 * Math.PI / 180.0);
            Assert.AreEqual(0.101f, Math.Abs(lab.model.Evaluate(0f, 0f).Sy) * tan3 / 0.30f, 0.001f);

            ItemInstance under = lab.Add(Stage2Items.UnderWeight);
            lab.Place(under, "B1");                                     // 칸을 차지하지 않는다. 추가 놓인 B1에도 건다
            lab.Build();
            Assert.AreEqual(0.123f, Math.Abs(lab.model.Evaluate(0f, 0f).Sy) * tan3 / 0.30f, 0.001f);
            lab.Run();
            Assert.AreEqual(0, lab.model.CountExposed(true), "접시 밑이라 노출이 아니다");

            ItemInstance second = lab.Add(Stage2Items.UnderWeight);
            Cell3 cell;
            string reason;
            Assert.IsFalse(lab.layout.CanPlace(second.uid, 0, 0, false, out cell, out reason), "접시당 1개");
        }

        [Test]
        public void UnderWeight_Rampage_LosesTheHeightEffect()
        {
            var lab = new Lab();
            lab.Place(lab.AddWorn(Stage2Items.UnderWeight), "C1");
            lab.Build();
            Composite c = lab.model.Evaluate(0f, 0f);
            Assert.AreEqual(-0.10f + 0.5f * -0.08f, c.Sy, 1e-4f);
            Assert.AreEqual(0.5f * 0.36f, c.Sx, 1e-4f, "고른 열의 팔 길이");
        }

        [Test]
        public void LeadShot_FitsInsideBar_AndRampagePressesThePan()
        {
            var lab = new Lab();
            ItemInstance bar = lab.Filled(S2.FakeGold, Stage2Items.LeadShot);
            lab.Place(bar, "B1");
            Assert.AreEqual(3.40f, lab.MassAt(0f), 1e-3f);
            Assert.AreEqual(0, lab.layout.TraceSum());
            bar.core.durability = 1;
            Assert.AreEqual(1, lab.layout.TraceSum(), "이 거래의 흔적 합 +1");
            Assert.IsTrue(lab.layout.HasContraband(), "틀 속에 숨겨도 밀수품이다");
            lab.Run();
            Assert.AreEqual(0, lab.model.CountExposedContraband(true), "틀 속이면 노출은 아니다");
        }

        /// <summary>
        /// 여러 소품이 한 접시에서 같이 도는 배치: 게, 두꺼비, 염산 심 금괴, 화약.
        /// PhysX 테스트도 같은 배치를 돌려 해석 적분기와 비교한다.
        /// </summary>
        public static Lab Zoo(float secondBossKg = 0.8f)
        {
            var lab = new Lab();
            lab.Boss(1f).Boss(secondBossKg);
            lab.Place(lab.Add(Stage2Items.Crab), "A1", false, 1);
            lab.Place(lab.Add(Stage2Items.Toad), "A2", false, 1);
            lab.Place(lab.Filled(S2.FakeGold, Stage2Items.Acid), "B2");
            lab.Place(lab.Add(Stage2Items.Gunpowder), "C3");
            return lab;
        }

        [Test]
        public void MixedLayout_RunsThreeSecondsWithoutCollapse()
        {
            Lab lab = Zoo();
            float[] a = lab.Run();
            Assert.Less(S2.Peak(a), 10f);
            Assert.AreEqual(4, lab.model.LivingMoves, "게 세 번, 두꺼비 한 번");
        }

        [Test]
        public void ItemLook_EveryItemHasItsOwnColour()
        {
            var seen = new HashSet<string>();
            foreach (ItemDef d in Stage2Items.All())
            {
                Vec3f c = ItemLook.Rgb(d);
                Assert.IsTrue(seen.Add(c.x + "," + c.y + "," + c.z), d.id + ": 다른 소품과 색이 같다");
            }
        }

        [Test]
        public void RotateAndDirection_Flags()
        {
            var lab = new Lab();
            foreach (string id in new[] { S2.FakeGold, Stage2Items.BigGold, Stage2Items.Snake })
                Assert.IsTrue(lab.Def(id).CanRotate, id);
            foreach (string id in new[] { S2.Lead, S2.Cloth, Stage2Items.Rug, Stage2Items.Crab })
                Assert.IsFalse(lab.Def(id).CanRotate, id);
            foreach (string id in new[] { S2.Rat, Stage2Items.Crab, Stage2Items.Snail, Stage2Items.Toad, Stage2Items.Snake })
                Assert.IsTrue(lab.Def(id).HasDirection, id);
            Assert.IsFalse(lab.Def(S2.Lead).HasDirection);
        }

        [Test]
        public void Tools_CannotGoOnThePan()
        {
            var lab = new Lab();
            Cell3 cell;
            string reason;
            Assert.IsFalse(lab.layout.CanPlace(lab.Add(Stage2Items.Drill).uid, 0, 0, false, out cell, out reason));
            Assert.IsFalse(lab.layout.CanPlace(lab.Add(Stage2Items.Polish).uid, 0, 0, false, out cell, out reason));
        }

        [Test]
        public void Cores_OnlySolidOneByOneItems()
        {
            var lab = new Lab();
            string[] no = { S2.Rat, Stage2Items.Crab, Stage2Items.Snail, Stage2Items.Toad, Stage2Items.Snake, S2.Cloth, Stage2Items.Rug,
                Stage2Items.Drill, Stage2Items.Polish, Stage2Items.UnderWeight, S2.FakeGold, Stage2Items.BigGold, Stage2Items.HollowWeight };
            foreach (string id in no)
                Assert.IsFalse(lab.Add(S2.FakeGold).TryInsertCore(lab.Add(id)), id);
            string[] yes = { Stage2Items.DryIce, Stage2Items.HotIron, Stage2Items.Gunpowder, Stage2Items.Electromagnet,
                Stage2Items.Acid, Stage2Items.Ghost, Stage2Items.C4, Stage2Items.LeadShot };
            foreach (string id in yes)
                Assert.IsTrue(lab.Add(S2.FakeGold).TryInsertCore(lab.Add(id)), id);
        }
    }
}
