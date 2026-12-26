using System.Collections.Generic;
using NUnit.Framework;
using RiggedScale.Core;
using RiggedScale.Core.Tests;

namespace RiggedScale.Tests
{
    /// <summary>뒷막에서도 거래를 계속할 수 있는가: 돈이 가방을 막지 않고, 악마의 봉인을 뜯을 수 있고, 의심을 덜 길이 있다.</summary>
    public class BalanceTests
    {
        static RunController Shop(int act)
        {
            RunController rc = S2.FullCampaign();
            rc.DebugJumpToAct(act);
            S2.ToMaintenance(rc);
            rc.bag.items.Clear();
            return rc;
        }

        /// <summary>납 심은 금괴를 살 수 있는 만큼 산다.</summary>
        static int BuyLeadBars(RunController rc, int want)
        {
            string why;
            int got = 0;
            while (got < want)
            {
                if (!rc.TryBuy(S2.FakeGold, out why)) break;
                int shell = rc.bag.items[rc.bag.items.Count - 1].uid;
                if (!rc.TryBuy(S2.Lead, out why)) break;
                Assert.IsTrue(rc.TryCombine(shell, rc.bag.items[rc.bag.items.Count - 1].uid, out why), why);
                got++;
            }
            return got;
        }

        [Test]
        public void RichPlayer_CanMakeRoomForSevenBars()
        {
            // 악마의 넷째 거래 앞. 돈이 2,900G면 여섯 칸이라 금괴 셋도 못 채운다
            RunController rc = Shop(4);
            rc.bag.cashG = 2900;
            Assert.Less(BuyLeadBars(rc, 7), 7, "돈이 칸을 먹어서 금괴를 못 산다");

            rc = Shop(4);
            rc.bag.cashG = 2900;
            string why;
            for (int i = 0; i < 4; i++)
            {
                int slots = rc.bag.SlotsUsed(rc.rules);
                Assert.IsTrue(rc.TryStash(out why), why);
                Assert.AreEqual(slots - 1, rc.bag.SlotsUsed(rc.rules), "한 자루에 한 칸이 빈다");
            }
            Assert.AreEqual(2000, rc.StashG);
            Assert.AreEqual(900, rc.bag.cashG);
            Assert.AreEqual(4 * rc.rules.stashPoints, rc.Summary.points);
            Assert.AreEqual(MaintAction.Stash, rc.LastMaintAction);
            Assert.AreEqual(7, BuyLeadBars(rc, 7));
        }

        [Test]
        public void Stash_OpensInTheSecondAct_AndNeedsASack()
        {
            string why;
            RunController rc = Shop(0);
            rc.bag.cashG = 1500;
            Assert.IsFalse(rc.TryStash(out why), "첫 막에는 없다");
            rc = Shop(1);
            rc.bag.cashG = 499;
            Assert.IsFalse(rc.TryStash(out why));
            Assert.AreEqual("현금 부족", why);
            Assert.AreEqual(499, rc.bag.cashG);
            rc.StartRun();
            Assert.AreEqual(0, rc.StashG, "새 판은 빈손이다");
        }

        [Test]
        public void Settlement_TakesTheMissingPartFromTheStash()
        {
            RunController rc = Shop(1);
            rc.bag.cashG = 1000;
            string why;
            Assert.IsTrue(rc.TryStash(out why), why);
            Assert.IsTrue(rc.TryStash(out why), why);
            rc.bag.cashG = 100;
            int due = rc.DueG;
            while (rc.State != DealState.ActSettlement)
            {
                if (rc.State == DealState.Maintenance) Assert.IsTrue(S2.NextWithStock(rc));
                S2.ForfeitDeal(rc);
            }
            Assert.IsTrue(rc.Settlement.paid);
            Assert.AreEqual(due, rc.Settlement.mandatoryG);
            Assert.AreEqual(due - 100, rc.Settlement.fromStashG);
            Assert.AreEqual(1000 - (due - 100), rc.StashG);
            Assert.AreEqual(0, rc.bag.cashG);
        }

        static void Used(RunController rc, int bit, int deals)
        {
            rc.memory.dealsInRun[bit] = deals;
            rc.memory.lastDealInRun[bit] = deals;
        }

        [Test]
        public void Unseal_FreesTheMostUsedTag_ForTheWholeAct()
        {
            RunController rc = S2.FullCampaign();
            rc.DebugJumpToAct(3);
            S2.ForfeitToSettlement(rc, 2000);
            int hollow = BossMemory.BitIndex(ItemTag.Hollow), ice = BossMemory.BitIndex(ItemTag.IceHeat);
            Used(rc, hollow, 14);
            Used(rc, ice, 9);
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.AreEqual(ItemTag.Hollow | ItemTag.IceHeat, rc.NextSealedTags, "악마를 만나기 전에 무엇이 찍힐지 안다");
            Assert.AreEqual(ItemTag.Hollow, rc.SealToBreak);
            int cash = rc.bag.cashG;
            string why;
            Assert.IsTrue(rc.TryUnseal(out why), why);
            Assert.AreEqual(cash - rc.rules.unsealPriceG, rc.bag.cashG);
            Assert.AreEqual(ItemTag.IceHeat, rc.NextSealedTags);
            rc.NextDeal();
            Assert.AreEqual(ItemTag.IceHeat, rc.Mods.sealedTags);
            S2.ToPlacement(rc);
            ItemInstance bar = S2.GiveBar(rc, S2.Lead);
            Assert.IsTrue(rc.TryPlace(bar.uid, 0, 0, false, 1, out why), why);
            Assert.IsFalse(rc.TryPlace(S2.GiveBar(rc, S2.Ice).uid, 1, 0, false, 1, out why), "얼음은 아직 봉인이다");

            // 이 막에서 세 번 써도 뜯은 봉인은 다시 붙지 않는다
            rc.memory.usesInAct[hollow] = 5;
            S2.PlaceEmptyBars(rc, S2.Lead);
            DealResult r = S2.RingAndResolve(rc);
            Assert.AreNotEqual(ItemTag.None, r.tags & ItemTag.Hollow);
            Assert.AreEqual(ItemTag.None, rc.memory.sealedTags & ItemTag.Hollow);
            rc.StartRun();
            Assert.AreEqual(ItemTag.None, rc.memory.freedTags);
        }

        [Test]
        public void Unseal_OnlyForTheDevil()
        {
            RunController rc = Shop(2);
            rc.bag.cashG = 2000;
            Used(rc, BossMemory.BitIndex(ItemTag.Hollow), 9);
            string why;
            Assert.AreEqual(ItemTag.None, rc.SealToBreak);
            Assert.IsFalse(rc.TryUnseal(out why));
            Assert.AreEqual(2000, rc.bag.cashG);
        }

        [Test]
        public void Loot_WhenSuspicionIsHigh_AlwaysOffersRelief()
        {
            for (uint seed = 1; seed <= 40; seed++)
            {
                RunController rc = S2.Campaign(seed);
                S2.ToPlacement(rc);
                rc.DebugSetSuspicion(60);
                List<ItemInstance> bag = rc.bag.items;      // 금괴 틀 둘, 납 둘, 천, 얼음
                S2.Place(rc, bag[4], "A1");
                S2.Place(rc, bag[0], "C1");
                S2.Place(rc, bag[1], "B3", true);
                S2.Place(rc, bag[2], "A1");
                S2.Place(rc, bag[3], "B1");
                DealResult r = S2.RingAndResolve(rc);
                Assert.AreEqual(DealOutcome.Success, r.outcome);
                rc.ConfirmResult();
                LootOption o = rc.lootOffer[2];
                Assert.AreEqual(LootKind.Ease, o.kind, "시드 " + seed);
                Assert.GreaterOrEqual(o.amount, 8);
                int before = rc.Suspicion;
                string why;
                Assert.IsTrue(rc.TryPickLoot(2, out why), why);
                Assert.AreEqual(before - o.amount, rc.Suspicion);
            }
        }

        [Test]
        public void SwiftTicks_LeaveNoLongSilence()
        {
            Assert.AreEqual(0, SwiftTicks.By(4.9f));
            float last = 0f;
            int n = 0;
            for (float t = 0f; t < 40f; t += 0.05f)
            {
                int k = SwiftTicks.By(t);
                Assert.That(k - n, Is.InRange(0, 1));
                if (k == n) continue;
                Assert.LessOrEqual(t - last, 5.1f);
                last = t;
                n = k;
            }
            Assert.AreEqual(7, n);
            Assert.Less(last, Rewards.SwiftSec);
        }

        [Test]
        public void ShopTicks_CountDownTheLastTenSeconds()
        {
            Assert.AreEqual(0, ShopTicks.By(60f));
            Assert.AreEqual(0, ShopTicks.By(10.01f));
            int n = 0;
            for (float left = 12f; left > 0f; left -= 0.05f)
            {
                int k = ShopTicks.By(left);
                Assert.That(k - n, Is.InRange(0, 1), "남은 " + left);
                n = k;
            }
            Assert.AreEqual(ShopTicks.Count, n, "마지막 똑딱임은 1초 남았을 때다");
            Assert.AreEqual(ShopTicks.Count, ShopTicks.By(0f));
        }

        [Test]
        public void Loot_ItemCardIsWorthTheCoins()
        {
            // 세 장 가운데 한 장이 늘 꽝이면 고르는 재미가 없다: 공짜 소품의 값이 같은 등급의 현금 카드보다 작지 않다
            float items = 0f, coins = 0f;
            int n = 0;
            for (uint seed = 1; seed <= 60; seed++)
            {
                RunController rc = S2.Campaign(seed);
                S2.ToPlacement(rc);
                List<ItemInstance> bag = rc.bag.items;
                S2.Place(rc, bag[4], "A1");
                S2.Place(rc, bag[0], "C1");
                S2.Place(rc, bag[1], "B3", true);
                S2.Place(rc, bag[2], "A1");
                S2.Place(rc, bag[3], "B1");
                Assert.AreEqual(DealOutcome.Success, S2.RingAndResolve(rc).outcome);
                rc.ConfirmResult();
                LootOption item = rc.lootOffer[1];
                Assert.AreEqual(LootKind.Item, item.kind);
                items += rc.FindDef(item.itemId).priceG;
                coins += rc.lootOffer[0].amount;
                n++;
            }
            Assert.Greater(items / n, coins / n, "평균 소품 " + items / n + "G, 현금 " + coins / n + "G");
            Assert.Less(items / n, 160f);
        }

        [Test]
        public void Rank_EveryTitleHasItsPoints()
        {
            var seen = new HashSet<string>();
            var sum = new RunSummary();
            foreach (int p in new[] { 0, RunSummary.RankAt[0], RunSummary.RankAt[1], RunSummary.RankAt[2] }) { sum.points = p; seen.Add(sum.Rank(false)); }
            Assert.AreEqual(4, seen.Count);
        }

        [Test]
        public void ShopHud_StashAndUnseal_FitAndWork()
        {
            RunController rc = Shop(4);
            Used(rc, BossMemory.BitIndex(ItemTag.Hollow), 14);
            rc.memory.sealedTags = ItemTag.Hollow;
            ItemInstance worn = S2.Give(rc, S2.Lead);
            worn.durability = 1;
            S2.GiveBar(rc);
            rc.bag.cashG = 2000;
            rc.Tick(1f);
            var bad = new List<string>();
            foreach (int[] size in HudLint.Sizes) bad.AddRange(HudLint.Look(rc, size));
            Assert.IsEmpty(bad, string.Join("\n", bad));
            HudView v;
            Hud hud;
            HudLint.Look(rc, HudLint.Sizes[1], null, 12f, out hud, out v);
            foreach (HudAct act in new[] { HudAct.Stash, HudAct.Unseal })
            {
                int cash = rc.bag.cashG;
                HudHit hit = default(HudHit);
                foreach (HudHit x in hud.g.hits) if (x.act == act) hit = x;
                Assert.IsTrue(hit.act == act && hit.on, act.ToString());
                Assert.IsTrue(HudCommands.Run(v, hit));
                Assert.Less(rc.bag.cashG, cash);
            }
            Assert.AreEqual(ItemTag.None, rc.memory.sealedTags);
        }

        [Test]
        public void ShopHud_EveryQuickButtonAtOnce_StillFits()
        {
            // 악마의 둘째 거래 뒤: 금괴·납 채우기, 납 심기, 수리, 금 압축, 빼돌리기, 봉인 뜯기가 한 줄에 선다
            RunController rc = Shop(4);
            S2.NextWithStock(rc);
            S2.ToMaintenance(rc);
            rc.bag.items.Clear();
            Used(rc, BossMemory.BitIndex(ItemTag.IceHeat), 14);
            rc.memory.sealedTags = ItemTag.IceHeat;     // 속 파내기가 봉인되면 납 심기는 나오지 않는다
            S2.Give(rc, S2.Lead).durability = 1;
            S2.GiveBar(rc);
            rc.bag.cashG = 1800;
            rc.Tick(1f);
            HudView v;
            Hud hud;
            HudLint.Look(rc, HudLint.Sizes[1], null, 12f, out hud, out v);
            var acts = new HashSet<HudAct>();
            foreach (HudHit x in hud.g.hits) acts.Add(x.act);
            foreach (HudAct act in new[] { HudAct.Restock, HudAct.FillAll, HudAct.RepairAll, HudAct.Compress, HudAct.Stash, HudAct.Unseal })
                Assert.IsTrue(acts.Contains(act), act.ToString());
            var bad = new List<string>();
            foreach (int[] size in HudLint.Sizes) bad.AddRange(HudLint.Look(rc, size));
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void ForfeitButton_TellsTheRealPrice()
        {
            foreach (int act in new[] { 0, 4 })
            {
                RunController rc = S2.FullCampaign();
                rc.DebugJumpToAct(act);
                S2.ToPlacement(rc);
                HudView v;
                Hud hud;
                HudLint.Look(rc, HudLint.Sizes[1], null, 12f, out hud, out v);
                bool told = false;
                foreach (HudDraw d in hud.g.draws) told |= d.text == "거래 포기  의심 +" + (act == 4 ? 8 : 5);
                Assert.IsTrue(told, "막 " + (act + 1));
                rc.Forfeit();
                rc.ConfirmResult();
                Assert.AreEqual(act == 4 ? 8 : 5, rc.Suspicion);
            }
        }
    }
}
