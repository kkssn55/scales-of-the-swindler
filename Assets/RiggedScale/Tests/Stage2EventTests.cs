using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>정비 사건 3종의 본래 규칙 (2단계 명세 3.4)과 1회차의 약식 가방 수색 (명세 2.6).</summary>
    public class Stage2EventTests
    {
        static RunController Campaign(uint seed = 1, int searchPercent = 0)
        {
            RunRules rules = S2.Rules();
            rules.searchNoticePercent = searchPercent;
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), rules, seed, null);
            rc.StartRun();
            return rc;
        }

        /// <summary>R2 뒤의 정비(장물아비, 현금 압축)까지 간다.</summary>
        static RunController AfterR2(uint seed = 1)
        {
            RunController rc = Campaign(seed);
            S2.ToMaintenance(rc);
            Assert.IsTrue(S2.NextWithStock(rc));
            S2.ToMaintenance(rc);
            return rc;
        }

        /// <summary>액트 1 정산 뒤의 장물아비 정비까지 간다 (액트 2의 진열).</summary>
        static RunController AfterAct1(uint seed = 1, int searchPercent = 0)
        {
            RunController rc = Campaign(seed, searchPercent);
            S2.ForfeitToSettlement(rc, 2000);
            Assert.IsTrue(rc.ContinueAfterSettlement());
            return rc;
        }

        // ───── 장물아비 ─────

        [Test]
        public void Fence_ShowsSixSlots_ThreeAtHalfPrice_NoContrabandInActOne()
        {
            for (uint seed = 1; seed <= 30; seed++)
            {
                RunController rc = AfterR2(seed);
                Assert.IsTrue(rc.FenceOpen);
                Assert.AreEqual(6, rc.fenceSlots.Count, "액트 1에는 밀수품 칸이 없다 (시드 " + seed + ")");
                var ids = new HashSet<string>();
                int discounted = 0;
                foreach (FenceSlot s in rc.fenceSlots)
                {
                    Assert.IsTrue(ids.Add(s.def.id), "같은 소품이 두 칸에 나왔다");
                    Assert.IsFalse(s.def.contraband);
                    Assert.IsFalse(s.contraband);
                    if (s.discounted)
                    {
                        discounted++;
                        Assert.AreEqual((s.def.priceG + 1) / 2, s.priceG, s.def.id + ": 반값 올림");
                    }
                    else Assert.AreEqual(s.def.priceG, s.priceG);
                }
                Assert.AreEqual(3, discounted);
            }
        }

        [Test]
        public void Fence_StockDependsOnSeedAndDealOnly()
        {
            RunController a = AfterR2(7), b = AfterR2(7), c = AfterR2(8);
            a.bag.cashG = 5;                    // 가방이 달라도 진열은 같다
            string sa = "", sb = "", sc = "";
            foreach (FenceSlot s in a.fenceSlots) sa += s.def.id + (s.discounted ? "*" : "") + " ";
            foreach (FenceSlot s in b.fenceSlots) sb += s.def.id + (s.discounted ? "*" : "") + " ";
            foreach (FenceSlot s in c.fenceSlots) sc += s.def.id + (s.discounted ? "*" : "") + " ";
            Assert.AreEqual(sa, sb);
            Assert.AreNotEqual(sa, sc);
        }

        [Test]
        public void Fence_BuyingASlotEmptiesIt_ShopStaysAtFullPrice()
        {
            RunController rc = AfterR2();
            rc.bag.items.Clear();
            rc.bag.cashG = 900;
            int index = rc.fenceSlots.FindIndex(s => s.discounted);
            FenceSlot slot = rc.fenceSlots[index];
            string reason;
            Assert.IsTrue(rc.TryBuyFence(index, out reason), reason);
            Assert.AreEqual(900 - slot.priceG, rc.bag.cashG);
            Assert.IsTrue(slot.sold);
            Assert.AreEqual(1, rc.bag.items.Count);
            Assert.IsFalse(rc.TryBuyFence(index, out reason), "한 칸은 한 번만 판다");
            Assert.AreEqual(slot.def.priceG, rc.PriceOf(slot.def), "기본 상점은 정가");
            Assert.IsTrue(rc.TryBuy(slot.def.id, out reason), reason);
            Assert.AreEqual(900 - slot.priceG - slot.def.priceG, rc.bag.cashG);
        }

        [TestCase(2, 30)]
        [TestCase(3, 40)]
        [TestCase(4, 50)]
        [TestCase(5, 60)]
        public void Fence_ContrabandSlot_AppearsWithTheActsChance(int act, int percent)
        {
            // 정산 뒤 장물아비는 다음 액트의 진열이다. 시드 200개로 빈도를 본다
            int withSlot = 0;
            const int runs = 200;
            for (uint seed = 1; seed <= runs; seed++)
            {
                RunController rc = Campaign(seed);
                rc.DebugJumpToAct(act - 2);
                S2.ForfeitToSettlement(rc, 5000);
                Assert.IsTrue(rc.ContinueAfterSettlement());
                Assert.AreEqual(act, rc.StockActNumber);
                Assert.That(rc.fenceSlots.Count, Is.InRange(6, 7));
                if (rc.fenceSlots.Count < 7) continue;
                withSlot++;
                FenceSlot s = rc.fenceSlots[6];
                Assert.IsTrue(s.contraband);
                Assert.IsTrue(s.def.contraband);
                Assert.LessOrEqual(s.def.firstAct, act, s.def.id + ": 아직 나올 액트가 아니다");
                Assert.AreNotEqual(Stage2Items.C4, s.def.id, "C4는 3회차에서만 풀린다");
                Assert.AreEqual(s.def.priceG, s.priceG, "밀수품은 할인하지 않는다");
            }
            Assert.That(withSlot * 100 / runs, Is.InRange(percent - 12, percent + 12), "액트 " + act);
        }

        [Test]
        public void Fence_ContrabandSlot_CanBeBought()
        {
            for (uint seed = 1; seed <= 60; seed++)
            {
                RunController rc = AfterAct1(seed);
                if (rc.fenceSlots.Count < 7) continue;
                rc.bag.items.Clear();
                rc.bag.cashG = 600;
                string reason;
                Assert.IsTrue(rc.TryBuyFence(6, out reason), reason);
                Assert.IsTrue(rc.bag.items[0].IsContraband);
                Assert.AreEqual(600 - rc.fenceSlots[6].priceG, rc.bag.cashG);
                return;
            }
            Assert.Fail("시드 60개 안에 밀수품 칸이 한 번도 나오지 않았다");
        }

        // ───── 첩보 ─────

        [Test]
        public void Intel_CostsSixtyPerAct_AndShowsNothingUntilBought()
        {
            RunController rc = Campaign();
            S2.ToMaintenance(rc);
            Assert.IsFalse(rc.IntelOffered, "R1 뒤에는 첩보 상인이 없다");
            string reason;
            Assert.IsFalse(rc.TryBuyIntel(out reason));
            S2.NextWithStock(rc);
            S2.ToMaintenance(rc);
            Assert.IsFalse(rc.IntelOffered, "R2 뒤에도 없다");
            S2.NextWithStock(rc);
            S2.ToMaintenance(rc);
            Assert.IsTrue(rc.IntelOffered, "R3 뒤");
            Assert.AreEqual(60, rc.IntelPriceG);
            Assert.IsNull(rc.Intel);
            int cash = rc.bag.cashG;
            Assert.IsTrue(rc.TryBuyIntel(out reason), reason);
            Assert.AreEqual(cash - 60, rc.bag.cashG);
            Assert.IsNotNull(rc.Intel);
            Assert.AreEqual(5, rc.Intel.nextRound.requiredBars);
            Assert.AreEqual(-1, rc.Intel.searchLine, "예고가 없으면 줄도 없다");
            Assert.IsFalse(rc.TryBuyIntel(out reason), "한 번만 산다");
        }

        [Test]
        public void Intel_NotBought_TramTimeStaysVague()
        {
            RunController rc = S2.Solo(Stage2Content.Appraiser(), 11);
            S2.ForfeitDeal(rc);
            S2.NextWithStock(rc);
            S2.ForfeitDeal(rc);
            Assert.IsTrue(rc.IntelOffered);
            S2.NextWithStock(rc);
            Assert.IsFalse(rc.EnvIntelKnown, "사지 않았으면 이르다·늦다만 안다");
        }

        [Test]
        public void Intel_PriceGrowsWithTheAct()
        {
            RunController rc = Campaign();
            rc.DebugJumpToAct(2);                       // 액트 3: R9~R12. R9 뒤가 3의 배수
            S2.ToMaintenance(rc);
            Assert.IsTrue(rc.IntelOffered);
            Assert.AreEqual(180, rc.IntelPriceG);
        }

        // ───── 현금 압축 ─────

        [Test]
        public void Compression_OnlyAfterTheSecondDealOfAnAct()
        {
            RunController rc = Campaign();
            S2.ToMaintenance(rc);
            Assert.IsFalse(rc.CompressOffered, "R1 뒤");
            S2.NextWithStock(rc);
            S2.ToMaintenance(rc);
            Assert.IsTrue(rc.CompressOffered, "R2 뒤");
            S2.NextWithStock(rc);
            S2.ToMaintenance(rc);
            Assert.IsFalse(rc.CompressOffered, "R3 뒤");
            S2.NextWithStock(rc);
            S2.ForfeitToSettlement(rc, 2000);
            rc.ContinueAfterSettlement();
            Assert.IsFalse(rc.CompressOffered, "정산 뒤");
            S2.NextWithStock(rc);
            S2.ToMaintenance(rc);
            Assert.IsFalse(rc.CompressOffered, "R5 뒤");
            S2.NextWithStock(rc);
            S2.ToMaintenance(rc);
            Assert.IsTrue(rc.CompressOffered, "R6 뒤: 장물아비, 첩보, 압축이 겹친다");
            Assert.IsTrue(rc.FenceOpen);
            Assert.IsTrue(rc.IntelOffered);
        }

        [Test]
        public void Compression_TurnsThousandIntoOneSlotOfThreeKilos()
        {
            RunController rc = AfterR2();
            rc.bag.items.Clear();
            rc.bag.cashG = 2300;
            Assert.AreEqual(5, rc.bag.SlotsUsed(rc.rules));
            string reason;
            Assert.IsTrue(rc.TryCompress(out reason), reason);
            Assert.AreEqual(1300, rc.bag.cashG);
            Assert.AreEqual(4, rc.bag.SlotsUsed(rc.rules), "현금 2칸이 금괴 1칸으로");
            Assert.AreEqual(2.6f + 3f, rc.bag.WeightKg(rc.rules), 1e-4f, "2 kg이 3 kg으로");
            Assert.AreEqual(2300, rc.FundsG, "낼 수 있는 돈은 그대로");
            Assert.IsTrue(rc.TryCompress(out reason), "한 정비에 여러 번");
            Assert.IsFalse(rc.TryCompress(out reason), "300G로는 못 누른다");
            Assert.AreEqual(0, rc.bag.BarCount, "금괴 수량에는 들어가지 않는다");
        }

        [Test]
        public void Compression_RefusedWhenTheBagWouldGoOverFifteenKilos()
        {
            RunController rc = AfterR2();
            rc.bag.items.Clear();
            rc.bag.cashG = 1000;
            for (int i = 0; i < 4; i++) S2.Give(rc, Stage2Items.LeadShot);     // 12 kg
            S2.Give(rc, Stage2Items.UnderWeight);                               // + 0.5 kg + 현금 2 kg = 14.5 kg. 누르면 15.5 kg
            string reason;
            Assert.IsFalse(rc.CanCompress(out reason));
            StringAssert.Contains("kg", reason);
        }

        [Test]
        public void CompressedGold_IsUnpackedInThousands_WhenPaying()
        {
            RunController rc = AfterR2();
            rc.bag.items.Clear();
            rc.bag.cashG = 1050;
            string reason;
            Assert.IsTrue(rc.TryCompress(out reason), reason);
            Assert.AreEqual(50, rc.bag.cashG);
            Assert.IsTrue(rc.TryBuy(S2.Lead, out reason), reason);      // 60G: 금괴를 풀어 거스름 990G
            Assert.AreEqual(990, rc.bag.cashG);
            Assert.AreEqual(1, rc.bag.items.Count);
            Assert.AreEqual(S2.Lead, rc.bag.items[0].data.id);
        }

        [Test]
        public void CompressedGold_PaysTheSettlement()
        {
            RunController rc = Campaign();
            S2.ForfeitDeal(rc); S2.NextWithStock(rc);
            S2.ForfeitDeal(rc);
            rc.bag.items.Clear();
            rc.bag.cashG = 1000;
            string reason;
            Assert.IsTrue(rc.TryCompress(out reason), reason);
            S2.NextWithStock(rc);
            S2.ForfeitDeal(rc); S2.NextWithStock(rc);
            S2.ToPlacement(rc);
            rc.Forfeit();
            rc.ConfirmResult();
            SettlementResult s = rc.Settlement;
            Assert.IsTrue(s.paid, "현금 0G여도 금괴를 풀어 338G를 낸다");
            Assert.AreEqual(662, s.cashAfterG);
            Assert.AreEqual(0, rc.bag.CompressedValueG);
            Assert.AreEqual(5, rc.bag.items.Count, "정산에 쓰지 않은 주문용 틀은 남는다");
        }

        [Test]
        public void CompressedGold_OnTheScale_IsAnHonestThreeKiloWeight()
        {
            BossDef boss = S2.FewBars(PrototypeContent.Moneylender(), 1);
            boss.rounds[0].weights = new[] { new BossWeight(2f, 1, 0), new BossWeight(1f, 1, 1), new BossWeight(0.4f, 1, 2) };
            RunController rc = S2.Full(boss);
            S2.ToPlacement(rc);
            ItemInstance gold = S2.Give(rc, Bag.CompressedGoldDef.id);
            S2.Place(rc, gold, "B1");
            S2.Place(rc, S2.GiveBar(rc), "B2");
            Assert.AreEqual(1, rc.VisibleBars, "압축 금괴는 금괴 수량이 아니다");
            DealResult r = S2.RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(0, r.exposedCount, "노출 판정이 없다");
            Assert.AreEqual(3, gold.durability, "닳지 않는다");
            Assert.IsNotNull(rc.bag.Find(gold.uid), "보스가 가져가지 않는다");
        }

        [Test]
        public void CompressedGold_Hollowed_GivesBackFourHundred()
        {
            RunController rc = AfterR2();
            rc.bag.items.Clear();
            rc.bag.cashG = 1000;
            string reason;
            Assert.IsTrue(rc.TryCompress(out reason), reason);
            S2.Give(rc, Stage2Items.Drill);
            ItemInstance gold = rc.bag.items[0];
            Assert.IsTrue(rc.TryHollow(gold.uid, out reason), reason);
            Assert.AreEqual(400, rc.bag.cashG, "파낸 금 400G");
            Assert.AreEqual(1.8f, gold.OwnMassKg, 1e-4f);
            Assert.AreEqual(600, gold.CashValueG);
            Assert.AreEqual(1000, rc.FundsG);
            // 속을 채우면 돈으로 풀 수 없다
            ItemInstance lead = S2.Give(rc, S2.Lead);
            Assert.IsTrue(rc.TryCombine(gold.uid, lead.uid, out reason), reason);
            Assert.AreEqual(400, rc.FundsG);
        }

        // ───── 수색 예고와 가방 수색 ─────

        [TestCase(0, 0, 0)]
        [TestCase(100, 100, 100)]
        [TestCase(40, 28, 52)]
        public void SearchNotice_RollsAtTheIntelMerchant(int percent, int min, int max)
        {
            int noticed = 0;
            const int runs = 200;
            for (uint seed = 1; seed <= runs; seed++)
            {
                RunController rc = Campaign(seed, percent);
                S2.ToMaintenance(rc);
                Assert.IsFalse(rc.SearchNoticed, "첩보 상인이 없는 정비에는 예고도 없다");
                S2.NextWithStock(rc);
                S2.ToMaintenance(rc);
                Assert.IsFalse(rc.SearchNoticed);
                S2.NextWithStock(rc);
                S2.ToMaintenance(rc);
                if (rc.SearchNoticed) noticed++;
            }
            Assert.That(noticed * 100 / runs, Is.InRange(min, max));
        }

        /// <summary>R3 뒤에 예고를 받고 첩보를 사서 줄을 안 채로, 정산 뒤 정비의 정리 15초까지 간다.</summary>
        static RunController ToTidy(out int line, uint seed = 1, bool buyIntel = true)
        {
            RunController rc = Campaign(seed, 100);
            S2.ToMaintenance(rc); S2.NextWithStock(rc);
            S2.ToMaintenance(rc); S2.NextWithStock(rc);
            S2.ToMaintenance(rc);
            Assert.IsTrue(rc.SearchNoticed);
            Assert.AreEqual(RunController.NoLine, rc.SearchNoticeLine, "첩보를 사기 전에는 줄을 모른다");
            line = RunController.NoLine;
            if (buyIntel)
            {
                string reason;
                Assert.IsTrue(rc.TryBuyIntel(out reason), reason);
                line = rc.Intel.searchLine;
                Assert.That(line, Is.InRange(0, 5));
                Assert.AreEqual(line, rc.SearchNoticeLine);
            }
            Assert.AreEqual(MaintenancePhase.Open, rc.MaintPhase, "예고만 걸린 정비는 평소대로다");
            S2.NextWithStock(rc);
            rc.DebugSetSuspicion(35);           // 마지막 포기까지 40. 수색의 −20이 0에 걸려 잘리지 않게
            S2.ForfeitToSettlement(rc, 700);
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.AreEqual(MaintenancePhase.Tidy, rc.MaintPhase);
            Assert.AreEqual(20, rc.Suspicion, "40%의 절반");
            return rc;
        }

        /// <summary>가방을 비우고 아홉 칸을 납으로 채운다. 흔적이 없어 어느 줄을 열어도 0점이다.</summary>
        static ItemInstance[] FillWithLead(RunController rc)
        {
            rc.bag.items.Clear();
            rc.bag.cashG = 0;
            var items = new ItemInstance[9];
            for (int i = 0; i < 9; i++) items[i] = S2.Give(rc, S2.Lead);
            return items;
        }

        static int SlotInLine(int line)
        {
            for (int slot = 0; slot < 9; slot++) if (RunController.SlotInLine(line, slot)) return slot;
            return -1;
        }

        static int SlotOutsideLine(int line)
        {
            for (int slot = 0; slot < 9; slot++) if (!RunController.SlotInLine(line, slot)) return slot;
            return -1;
        }

        [Test]
        public void Lines_AreThreeRowsAndThreeColumns()
        {
            for (int line = 0; line < 6; line++)
            {
                int n = 0;
                for (int slot = 0; slot < 9; slot++) if (RunController.SlotInLine(line, slot)) n++;
                Assert.AreEqual(3, n, "줄 " + line);
            }
            Assert.IsTrue(RunController.SlotInLine(0, 2));      // 첫 행: 0, 1, 2
            Assert.IsTrue(RunController.SlotInLine(2, 6));      // 셋째 행: 6, 7, 8
            Assert.IsTrue(RunController.SlotInLine(3, 6));      // 첫 열: 0, 3, 6
            Assert.IsTrue(RunController.SlotInLine(5, 5));      // 셋째 열: 2, 5, 8
            Assert.IsFalse(RunController.SlotInLine(5, 9));
        }

        [Test]
        public void Tidy_OnlyMovingAndDiscarding_ThenSearch_ThenSixtySeconds()
        {
            int line;
            RunController rc = ToTidy(out line);
            Assert.AreEqual(line, rc.TidyLine, "첩보를 샀으면 정리하는 동안 줄이 보인다");
            Assert.IsFalse(rc.ShopOpen);
            ItemInstance[] lead = FillWithLead(rc);
            rc.bag.cashG = 100;
            string reason;
            Assert.IsFalse(rc.CanBuy(S2.Ice, out reason));
            StringAssert.Contains("수색", reason);
            Assert.IsFalse(rc.CanRepair(lead[0].uid, out reason));
            Assert.IsFalse(rc.CanBuyFence(0, out reason));
            Assert.IsFalse(rc.CanBuyIntel(out reason));
            Assert.IsTrue(rc.TryMoveInBag(lead[0].uid, 8));
            Assert.AreEqual(8, rc.BagSlotOf(lead[0].uid));
            Assert.IsTrue(rc.TryDiscard(lead[1].uid));
            Assert.AreEqual(8, rc.bag.items.Count);

            Assert.AreEqual(15f, rc.MaintenanceTimeLeft, 0.01f);
            rc.Tick(14.9f);
            Assert.AreEqual(MaintenancePhase.Tidy, rc.MaintPhase);
            rc.Tick(0.2f);
            Assert.AreEqual(MaintenancePhase.SearchResult, rc.MaintPhase);
            Assert.IsNotNull(rc.LastSearch);
            Assert.IsTrue(rc.LastSearch.passed);
            Assert.IsFalse(rc.TryMoveInBag(lead[0].uid, 0), "결과를 보는 동안에는 가방을 못 만진다");
            rc.Tick(4.1f);
            Assert.AreEqual(MaintenancePhase.Open, rc.MaintPhase);
            Assert.AreEqual(60f, rc.MaintenanceTimeLeft, 0.2f, "60초는 수색이 끝난 뒤에 시작한다");
            Assert.IsTrue(rc.ShopOpen);
            Assert.IsTrue(rc.TryMoveInBag(lead[2].uid, 0), "자리 바꾸기는 정비 중에도 된다");
            Assert.IsTrue(rc.TryDiscard(lead[2].uid), "정비에서도 버려서 살 자리를 낸다");
            Assert.IsTrue(rc.CanBuy(S2.Ice, out reason), reason);
            Assert.IsFalse(rc.SearchNoticed, "수색은 한 번으로 끝난다");
        }

        [Test]
        public void Search_CleanLine_LowersSuspicionByTwenty()
        {
            int line;
            RunController rc = ToTidy(out line);
            FillWithLead(rc);
            Assert.AreEqual(0, rc.SearchScoreOfLine(line));
            Assert.IsTrue(rc.ConfirmSearch());
            SearchReport rep = rc.LastSearch;
            Assert.AreEqual(line, rep.line);
            Assert.IsTrue(rep.lineWasKnown);
            Assert.AreEqual(0, rep.score);
            Assert.IsTrue(rep.passed);
            Assert.AreEqual(-20, rep.suspicionChange);
            Assert.AreEqual(0, rc.Suspicion);
            Assert.AreEqual(9, rc.bag.items.Count);
        }

        [Test]
        public void Search_TraceInTheLine_IsSeized_AndAddsTwentyFive()
        {
            int line;
            RunController rc = ToTidy(out line);
            ItemInstance[] lead = FillWithLead(rc);
            ItemInstance dirty = lead[SlotInLine(line)];
            dirty.trace = 1;
            Assert.AreEqual(1, rc.SearchScoreOfLine(line));
            Assert.IsTrue(rc.ConfirmSearch());
            SearchReport rep = rc.LastSearch;
            Assert.IsFalse(rep.passed);
            Assert.AreEqual(1, rep.score);
            Assert.AreEqual(25, rep.suspicionChange);
            Assert.AreEqual(45, rc.Suspicion);
            Assert.AreEqual(1, rep.seizedNames.Count);
            Assert.IsNull(rc.bag.Find(dirty.uid), "점수가 나온 소품은 압수된다");
            Assert.AreEqual(8, rc.bag.items.Count, "나머지는 그대로");
        }

        [Test]
        public void Search_MovingTheDirtyItemOutOfTheLine_Passes()
        {
            int line;
            RunController rc = ToTidy(out line);
            ItemInstance[] lead = FillWithLead(rc);
            ItemInstance dirty = lead[SlotInLine(line)];
            dirty.trace = 2;
            Assert.IsTrue(rc.TryMoveInBag(dirty.uid, SlotOutsideLine(line)));
            Assert.IsFalse(rc.ItemInLine(dirty.uid, line));
            Assert.AreEqual(0, rc.SearchScoreOfLine(line));
            rc.ConfirmSearch();
            Assert.IsTrue(rc.LastSearch.passed);
            Assert.IsNotNull(rc.bag.Find(dirty.uid));
        }

        [Test]
        public void Search_ContrabandScoresTwo_EvenHiddenInABar_AndNoArrestInTheFirstRun()
        {
            int line;
            RunController rc = ToTidy(out line);
            ItemInstance[] lead = FillWithLead(rc);
            int slot = SlotInLine(line);
            ItemInstance bar = S2.GiveBar(rc, Stage2Items.Gunpowder);
            rc.bag.Remove(lead[slot].uid);
            Assert.IsTrue(rc.TryMoveInBag(bar.uid, slot));
            Assert.AreEqual(2, rc.SearchScoreOf(bar), "틀 속에 숨겨도 점수는 그대로다");
            rc.ConfirmSearch();
            SearchReport rep = rc.LastSearch;
            Assert.AreEqual(2, rep.score);
            Assert.AreEqual(25, rep.suspicionChange, "1회차는 2점 이상이어도 압수와 +25로 끝난다");
            Assert.AreNotEqual(DealState.RunOver, rc.State);
            Assert.IsNull(rc.bag.Find(bar.uid));
        }

        [Test]
        public void Search_FourSlotsOfCash_ScoreOne_AndFiveHundredIsSeized()
        {
            int line;
            RunController rc = ToTidy(out line);
            rc.bag.items.Clear();
            rc.bag.cashG = 4500;                        // 9칸 전부 현금: 어느 줄을 열어도 현금 칸이 있다
            Assert.AreEqual(1, rc.SearchScoreOfLine(line));
            rc.ConfirmSearch();
            Assert.AreEqual(1, rc.LastSearch.score);
            Assert.AreEqual(500, rc.LastSearch.seizedCashG);
            Assert.AreEqual(4000, rc.bag.cashG);
            Assert.AreEqual(45, rc.Suspicion);

            int line2;
            RunController few = ToTidy(out line2);
            few.bag.items.Clear();
            few.bag.cashG = 1500;                       // 3칸뿐이면 점수가 없다
            few.ConfirmSearch();
            Assert.IsTrue(few.LastSearch.passed);
            Assert.AreEqual(1500, few.bag.cashG);
        }

        [Test]
        public void Search_CompressedGold_DoesNotCountAsCash()
        {
            int line;
            RunController rc = ToTidy(out line);
            rc.bag.items.Clear();
            rc.bag.cashG = 0;
            for (int i = 0; i < 9; i++) S2.Give(rc, Bag.CompressedGoldDef.id);
            rc.ConfirmSearch();
            Assert.IsTrue(rc.LastSearch.passed, "현금 압축은 수색 대비 수단이다");
        }

        [Test]
        public void Search_TwoSlotItem_CountsIfEitherSlotIsInTheLine()
        {
            int line;
            RunController rc = ToTidy(out line);
            rc.bag.items.Clear();
            rc.bag.cashG = 0;
            ItemInstance basePlate = S2.Give(rc, Stage2Items.FalseBase);        // 칸 0과 1
            basePlate.trace = 1;
            for (int i = 0; i < 7; i++) S2.Give(rc, S2.Lead);
            bool touches = RunController.SlotInLine(line, 0) || RunController.SlotInLine(line, 1);
            Assert.AreEqual(touches, rc.ItemInLine(basePlate.uid, line));
            Assert.AreEqual(touches ? 1 : 0, rc.SearchScoreOfLine(line));
        }

        [Test]
        public void Search_UnknownLine_StillRuns_AndCannotAdvanceWithAnEmptyOrder()
        {
            int line;
            RunController rc = ToTidy(out line, 1, buyIntel: false);
            Assert.AreEqual(RunController.NoLine, rc.TidyLine, "첩보를 안 샀으면 어느 줄인지 모른다");
            FillWithLead(rc);
            Assert.IsFalse(rc.NextDeal(), "수색은 하되 금괴 없이 넘어가지는 않는다");
            Assert.IsNotNull(rc.LastSearch);
            Assert.IsFalse(rc.LastSearch.lineWasKnown);
            Assert.AreEqual(MaintenancePhase.SearchResult, rc.MaintPhase);
            Assert.IsTrue(rc.ConfirmSearch());
            Assert.IsTrue(S2.NextWithStock(rc));
            Assert.AreEqual(DealState.DealIntro, rc.State);
            Assert.AreEqual(1, rc.ActIndex);
        }

        [Test]
        public void Search_AtHundredPercent_EndsTheRun()
        {
            int line;
            RunController rc = ToTidy(out line);
            ItemInstance[] lead = FillWithLead(rc);
            lead[SlotInLine(line)].trace = 1;
            // 의심 20%에서 +25로는 안 끝난다. 80%까지 올려 두고 받는다
            rc.DebugSetSuspicion(80);
            rc.ConfirmSearch();
            Assert.IsTrue(rc.LastSearch.busted);
            Assert.AreEqual(100, rc.Suspicion);
            Assert.AreEqual(DealState.RunOver, rc.State);
            StringAssert.Contains("수색", rc.RunOverReason);
        }

        [Test]
        public void Tidy_CanBeFinishedEarly()
        {
            int line;
            RunController rc = ToTidy(out line);
            FillWithLead(rc);
            Assert.IsTrue(rc.ConfirmSearch());
            Assert.AreEqual(MaintenancePhase.SearchResult, rc.MaintPhase);
            Assert.IsTrue(rc.ConfirmSearch());
            Assert.AreEqual(MaintenancePhase.Open, rc.MaintPhase);
            Assert.IsFalse(rc.ConfirmSearch());
        }
        // ───── 압축 금괴의 가장자리 (묶음 3 QA 권고) ─────

        [Test]
        public void CompressedGold_IsNeverRepaired_NorCorroded()
        {
            RunController rc = S2.FullCampaign();
            S2.ToMaintenance(rc);
            rc.bag.items.Clear();
            ItemInstance gold = rc.bag.Add(Bag.CompressedGoldDef);
            gold.durability = gold.data.maxDurability - 1;         // 있을 수 없는 상태를 억지로 만든다
            rc.bag.cashG = 0;
            string reason;
            Assert.IsFalse(rc.CanRepair(gold.uid, out reason), "제 값을 풀어 제 수리비를 내지 않는다");
            Assert.IsNotNull(rc.bag.Find(gold.uid));
        }

        [Test]
        public void PayingWithCompressedGold_NeedsRoomForTheChange()
        {
            RunController rc = S2.FullCampaign();
            S2.ToMaintenance(rc);
            rc.bag.items.Clear();
            rc.bag.Add(Bag.CompressedGoldDef);
            var lead = new ItemInstance[8];
            for (int i = 0; i < 8; i++) lead[i] = S2.Give(rc, S2.Lead);
            lead[0].durability = 1;
            rc.bag.cashG = 0;
            string reason;
            // 9칸이 찼다: 금괴를 풀면 거스름 976G(2칸)가 들어갈 자리가 없다
            Assert.IsFalse(rc.CanRepair(lead[0].uid, out reason));
            StringAssert.Contains("거스름", reason);
            Assert.AreEqual(1000, rc.bag.CompressedValueG, "금괴는 그대로다");
            // 한 칸을 비우면 된다: 8소품 − 금괴 1 + 현금 2칸 = 9칸
            rc.bag.Remove(lead[7].uid);
            Assert.IsTrue(rc.TryRepair(lead[0].uid, out reason), reason);
            Assert.IsFalse(rc.bag.Overflowing(rc.rules));
        }

        [Test]
        public void HollowingCompressedGold_NeedsRoomForTheRefund()
        {
            RunController rc = S2.FullCampaign();
            S2.ToMaintenance(rc);
            rc.bag.items.Clear();
            ItemInstance gold = rc.bag.Add(Bag.CompressedGoldDef);
            S2.Give(rc, Stage2Items.Drill);
            var lead = new ItemInstance[7];
            for (int i = 0; i < 7; i++) lead[i] = S2.Give(rc, S2.Lead);
            rc.bag.cashG = 0;
            string reason;
            Assert.IsFalse(rc.CanHollow(gold.uid, out reason), "9칸이 찼다: 400G를 넣을 칸이 없다");
            StringAssert.Contains("400", reason);
            rc.bag.Remove(lead[6].uid);
            Assert.IsTrue(rc.TryHollow(gold.uid, out reason), reason);
            Assert.AreEqual(400, rc.bag.cashG);
            Assert.IsFalse(rc.bag.Overflowing(rc.rules));
        }
    }
}
