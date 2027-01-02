using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>가방, 점유, 합성, 돈 계산 (명세 1.3, 1.4, 1.7, 3.4).</summary>
    public class RulesTests
    {
        static RunController NewRun(uint seed = 1)
        {
            var rc = new RunController(PrototypeContent.Items(), PrototypeContent.Moneylender(), PrototypeContent.Rules(), seed, null);
            rc.StartRun();
            return rc;
        }

        [Test]
        public void StartKit_SevenSlots_3_25kg()
        {
            RunController rc = NewRun();
            Assert.AreEqual(300, rc.bag.cashG);
            Assert.AreEqual(7, rc.bag.SlotsUsed(rc.rules));
            Assert.That(rc.bag.WeightKg(rc.rules), Is.EqualTo(3.25f).Within(1e-4f));
            Assert.AreEqual(1000, rc.DebtG);
        }

        [Test]
        public void Cash_SlotsAndSacks()
        {
            RunRules rules = PrototypeContent.Rules();
            Assert.AreEqual(0, Bag.CashSlots(0, rules));
            Assert.AreEqual(1, Bag.CashSlots(300, rules));
            Assert.AreEqual(1, Bag.CashSlots(500, rules));
            Assert.AreEqual(2, Bag.CashSlots(501, rules));
            var bag = new Bag { cashG = 1100 };
            Assert.AreEqual(500, bag.CashSackG(0, rules));
            Assert.AreEqual(100, bag.CashSackG(2, rules));
            Assert.AreEqual(0, bag.CashSackG(3, rules));
            Assert.That(new Bag { cashG = 300 }.CashSackKg(0, rules), Is.EqualTo(0.60f).Within(1e-5f), "300G = 0.60 kg");
        }

        [Test]
        public void CashSack_OnPan_AddsWeightWithoutExposure()
        {
            var b = new Bench();
            b.bag.cashG = 300;
            string reason;
            Assert.IsTrue(b.layout.TryPlace(Bag.CashUid(0), 1, 1, false, 1, out reason), reason);
            Assert.IsFalse(b.layout.TryPlace(Bag.CashUid(1), 0, 0, false, 1, out reason), "둘째 자루는 비어 있다");
            var round = new RoundDef { weights = new BossWeight[0] };
            b.model.Build(round, b.layout.placed, b.bag, b.rules, null, 1f);
            Composite c = b.model.Evaluate(0f, 0f);
            Assert.That(c.Sx, Is.EqualTo(0.60f * 0.30f).Within(1e-5f));
            Assert.AreEqual(0, b.model.CountExposed(false));
        }

        [Test]
        public void Combine_WeightsCostsTags()
        {
            var b = new Bench();
            ItemInstance empty = b.Bar();
            Assert.AreEqual(ItemTag.None, empty.Tags, "빈 금괴 틀은 태그 없음");
            Assert.That(empty.MassAt(0f, 1f), Is.EqualTo(0.40f).Within(1e-5f));

            ItemInstance lead = b.Bar(PrototypeContent.Lead);
            Assert.That(lead.MassAt(0f, 1f), Is.EqualTo(1.00f).Within(1e-5f));
            Assert.That(lead.MassAt(3f, 1f), Is.EqualTo(1.00f).Within(1e-5f));
            Assert.AreEqual(100, lead.BaseCostG);
            Assert.AreEqual(ItemTag.Hollow, lead.Tags);

            ItemInstance ice = b.Bar(PrototypeContent.Ice);
            Assert.That(ice.MassAt(0f, 1f), Is.EqualTo(1.00f).Within(1e-5f));
            Assert.That(ice.MassAt(3f, 1f), Is.EqualTo(0.892f).Within(1e-4f));
            Assert.AreEqual(65, ice.BaseCostG);
            Assert.AreEqual(ItemTag.Hollow | ItemTag.IceHeat, ice.Tags);

            ItemInstance magnet = b.Bar(PrototypeContent.Magnet);
            Assert.That(magnet.MassAt(0f, 1f), Is.EqualTo(0.60f).Within(1e-5f));
            Assert.That(magnet.ExtraForceN(0f, false), Is.EqualTo(3.9f).Within(1e-5f));
            Assert.AreEqual(120, magnet.BaseCostG);
            Assert.AreEqual(ItemTag.Hollow | ItemTag.Magnetic, magnet.Tags);

            Assert.AreEqual(4, b.bag.ItemSlots, "합성하면 가방 2칸이 1칸으로 준다");
        }

        [Test]
        public void Combine_RejectsBadPairs()
        {
            var b = new Bench();
            ItemInstance bar = b.Bar(PrototypeContent.Lead);
            Assert.IsFalse(bar.TryInsertCore(b.Add(PrototypeContent.Ice)), "이미 속이 찬 틀");
            Assert.IsFalse(b.Bar().TryInsertCore(b.Add(PrototypeContent.CoinRoll)), "동전 묶음은 속이 될 수 없다");
            Assert.IsFalse(b.Bar().TryInsertCore(b.Add(PrototypeContent.Cloth)));
            Assert.IsFalse(b.Add(PrototypeContent.Lead).TryInsertCore(b.Add(PrototypeContent.Ice)), "틀이 아니다");
        }

        [Test]
        public void Combined_DurabilityTraceRampage_FollowSpec()
        {
            var b = new Bench();
            ItemInstance bar = b.Add(PrototypeContent.FakeGold);
            ItemInstance ice = b.Add(PrototypeContent.Ice);
            ice.trace = 1;
            bar.trace = 2;
            Assert.IsTrue(bar.TryInsertCore(ice));
            Assert.AreEqual(2, bar.Durability, "틀 3, 얼음 2 중 작은 값");
            Assert.AreEqual(3, bar.TraceTotal, "흔적은 둘의 합");
            Assert.IsFalse(bar.IsRampage);
            ice.durability = 1;
            Assert.IsTrue(bar.IsRampage, "폭주는 속 아이템 기준");
            Assert.That(bar.MassAt(2f, 1f), Is.EqualTo(0.40f).Within(1e-5f));
        }

        [Test]
        public void Repair_CostsFortyPercentCeil_AndAddsTrace()
        {
            var b = new Bench();
            ItemInstance lead = b.Add(PrototypeContent.Lead);
            ItemInstance ice = b.Add(PrototypeContent.Ice);
            ItemInstance bar = b.Bar(PrototypeContent.Lead);
            ItemInstance cloth = b.Add(PrototypeContent.Cloth);
            Assert.AreEqual(24, lead.RepairCostG);
            Assert.AreEqual(10, ice.RepairCostG);
            Assert.AreEqual(40, bar.RepairCostG, "100G의 40%가 41G가 되면 안 된다");
            Assert.AreEqual(20, cloth.RepairCostG);
            Assert.IsFalse(lead.CanRepair);
            lead.durability = 1;
            Assert.IsTrue(lead.CanRepair);
            lead.Repair();
            Assert.AreEqual(3, lead.durability);
            Assert.AreEqual(1, lead.trace);
        }

        [Test]
        public void Layout_LayerRules()
        {
            var b = new Bench();
            ItemInstance bar1 = b.Bar(), bar2 = b.Bar(), bar3 = b.Bar();
            ItemInstance lead = b.Add(PrototypeContent.Lead), lead2 = b.Add(PrototypeContent.Lead);
            string reason;
            b.Place(bar1, "C1");
            b.Place(lead, "B1");
            Assert.IsFalse(b.layout.TryPlace(lead2.uid, 1, 0, false, 1, out reason), "납은 쌓을 수 없다");
            Assert.IsFalse(b.layout.TryPlace(bar2.uid, 1, 0, false, 1, out reason), "납 위에는 금괴를 올릴 수 없다");
            Assert.IsFalse(b.layout.TryPlace(bar2.uid, 2, 2, false, 1, out reason), "격자 밖");
            Assert.IsFalse(b.layout.TryPlace(bar2.uid, 1, 1, true, 1, out reason), "한쪽 칸만 금괴 위");
            b.Place(bar2, "C1");
            Assert.AreEqual(1, b.layout.placed[b.layout.IndexOf(bar2.uid)].cell.z, "금괴 위 2층");
            Assert.IsFalse(b.layout.TryPlace(bar3.uid, 2, 0, false, 1, out reason), "3층은 없다");

            // 1층 금괴를 빼면 위에 얹힌 금괴도 함께 빠진다
            Assert.AreEqual(2, b.layout.Remove(bar1.uid));
            Assert.IsFalse(b.layout.IsPlaced(bar2.uid));
        }

        [Test]
        public void Layout_ClothRules()
        {
            var b = new Bench();
            ItemInstance cloth = b.Add(PrototypeContent.Cloth);
            ItemInstance bar1 = b.Bar(), bar2 = b.Bar(), bar3 = b.Bar();
            string reason;
            Assert.IsFalse(b.layout.TryPlace(cloth.uid, 2, 0, false, 1, out reason), "2×2가 격자를 벗어난다");
            b.Place(bar1, "A1");
            b.Place(cloth, "A1");
            Assert.IsTrue(b.layout.IsCovered(1, 1));
            Assert.IsFalse(b.layout.IsCovered(2, 0));
            Assert.IsFalse(b.layout.TryPlace(bar2.uid, 0, 0, false, 1, out reason), "천이 덮은 칸 위 2층은 거부");
            Assert.AreEqual(0, b.layout.VisibleBarCount(false), "천 아래 금괴는 수량으로 인정되지 않는다");
            Assert.AreEqual(1, b.layout.VisibleBarCount(true), "천이 벗겨지면 보인다");
            b.Place(bar2, "C1");
            b.Place(bar3, "C1");
            Assert.AreEqual(2, b.layout.VisibleBarCount(false));

            ItemInstance cloth2 = b.Add(PrototypeContent.Cloth);
            Assert.IsFalse(b.layout.TryPlace(cloth2.uid, 1, 0, false, 1, out reason), "2층 금괴 위에는 천을 덮을 수 없다");
        }

        [Test]
        public void GridSnapper_FollowsSpecFormula_WithHysteresis()
        {
            var snap = new GridSnapper();
            int col, row;
            snap.Snap(0f, 0f, 1, 1, out col, out row);
            Assert.AreEqual(1, col);
            Assert.AreEqual(1, row);
            snap.Snap(0.035f, 0f, 1, 1, out col, out row);
            Assert.AreEqual(1, col, "경계(0.030)를 0.012 m 넘기 전에는 칸이 바뀌지 않는다");
            snap.Snap(0.045f, 0f, 1, 1, out col, out row);
            Assert.AreEqual(2, col);
            snap.Snap(0.2f, -0.2f, 1, 1, out col, out row);
            Assert.AreEqual(2, col);
            Assert.AreEqual(0, row, "격자 안으로 제한");

            // 세로 금괴 (열 1칸, 행 2칸): 행 기준 칸은 0~1
            var bar = new GridSnapper();
            bar.Snap(0f, 0.06f, 1, 2, out col, out row);
            Assert.AreEqual(1, row);
            bar.Reset();
            bar.Snap(0f, -0.03f, 1, 2, out col, out row);
            Assert.AreEqual(0, row);
        }

        [Test]
        public void PanLocalCenter_MatchesSpec()
        {
            Vec3f single = ScaleGeometry.PanLocalCenter(new Cell3(2, 0, 0), 1, 1);
            Assert.That(single.x, Is.EqualTo(0.06f).Within(1e-6f));
            Assert.That(single.y, Is.EqualTo(0.02f).Within(1e-6f));
            Assert.That(single.z, Is.EqualTo(-0.06f).Within(1e-6f));
            Vec3f bar = ScaleGeometry.PanLocalCenter(new Cell3(1, 2, 1), 2, 1);
            Assert.That(bar.x, Is.EqualTo(0.03f).Within(1e-6f), "금괴는 두 칸의 중간");
            Assert.That(bar.y, Is.EqualTo(0.06f).Within(1e-6f));
            Assert.That(ScaleGeometry.ArmOf(1, 2), Is.EqualTo(0.33f).Within(1e-6f));
            Assert.That(ScaleGeometry.ArmOf(0, 2), Is.EqualTo(0.27f).Within(1e-6f));
        }

        [Test]
        public void Money_Rounding()
        {
            Assert.AreEqual(13, Money.CeilPercent(25, 50), "얼음 반값은 올림");
            Assert.AreEqual(20, Money.CeilPercent(40, 50));
            Assert.AreEqual(350, Money.CeilPercent(1000, 35));
            Assert.AreEqual(338, Money.CeilPercent(1350, 25));
            Assert.AreEqual(40, Money.CeilMul(100, 0.4f));
            Assert.AreEqual(18, Money.CeilMul(45, 0.4f));
        }

        [Test]
        public void Rng_IsDeterministic()
        {
            var a = new XorShift32(1234);
            var b = new XorShift32(1234);
            for (int i = 0; i < 50; i++)
            {
                float v = a.NextFloat();
                Assert.AreEqual(v, b.NextFloat());
                Assert.That(v, Is.InRange(0f, 0.99999994f));
            }
        }

        [Test]
        public void Content_MatchesItemTable()
        {
            ItemDef[] items = PrototypeContent.Items();
            Assert.AreEqual(6, items.Length);
            int[] prices = { 40, 25, 80, 45, 60, 50 };
            int[] durability = { 3, 2, 3, 2, 3, 3 };
            float[] mass = { 0.40f, 0.60f, 0.20f, 0.30f, 0.60f, 0.05f };
            for (int i = 0; i < items.Length; i++)
            {
                Assert.AreEqual(prices[i], items[i].priceG, items[i].id);
                Assert.AreEqual(durability[i], items[i].maxDurability, items[i].id);
                Assert.That(items[i].massKg, Is.EqualTo(mass[i]).Within(1e-6f), items[i].id);
                Assert.AreEqual(1, items[i].bagSlots, "가방에서는 여섯 종 모두 1칸");
            }
            BossDef boss = PrototypeContent.Moneylender();
            Assert.AreEqual(4, boss.rounds.Length);
            int[] bars = { 2, 3, 4, 5 };
            for (int r = 0; r < 4; r++)
            {
                Assert.AreEqual(bars[r], boss.rounds[r].requiredBars);
                Assert.AreEqual(110, boss.rounds[r].payoutPerBarG);
            }
        }
    }
}
