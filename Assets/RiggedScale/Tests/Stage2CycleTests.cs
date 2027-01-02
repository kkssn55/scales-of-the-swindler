using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>2단계 묶음 4: 회차, 감찰관, 진엔딩, 데모 경계 (2단계 명세 2.6, 3.1, 3.3, 4.2).</summary>
    public class Stage2CycleTests
    {
        static RunController Run(int cycle, uint seed = 1, RunRules rules = null)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), rules ?? S2.Rules(), seed, null);
            rc.SetCycle(cycle);
            rc.StartRun();
            return rc;
        }

        /// <summary>지정한 액트(0부터)의 정산 화면까지 간다. 가방은 비우고 현금만 둔다.</summary>
        static void ToSettlement(RunController rc, int act)
        {
            rc.bag.items.Clear();
            rc.DebugJumpToAct(act);
            rc.DebugSetSuspicion(40);           // 넘어간 뒤에도 수색의 −20이 0에 걸리지 않을 만큼
            S2.ForfeitToSettlement(rc, 900);
            rc.bag.items.Clear();    // 감찰관이 열어 볼 아홉 칸은 각 테스트에서 새로 채운다.
            rc.DebugSetSuspicion(40);
        }

        // ───── 회차 ─────

        [Test]
        public void Cycle_DefaultsToOne_AndClamps()
        {
            RunController rc = S2.FullCampaign();
            Assert.AreEqual(1, rc.Cycle);
            Assert.IsFalse(rc.InspectorOn);
            rc.SetCycle(7);
            Assert.AreEqual(3, rc.Cycle);
            rc.SetCycle(0);
            Assert.AreEqual(1, rc.Cycle);
        }

        [Test]
        public void Cycle1_HasNoInspector()
        {
            RunController rc = Run(1);
            ToSettlement(rc, 1);
            Assert.IsFalse(rc.InspectorDueThisAct);
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.AreEqual(MaintenancePhase.Open, rc.MaintPhase);
            Assert.AreEqual(0, rc.InspectorVisits);
        }

        [TestCase(1, true)]
        [TestCase(3, true)]
        [TestCase(0, false)]
        [TestCase(2, false)]
        public void Cycle2_InspectorComesAfterActs2And4(int act, bool comes)
        {
            RunController rc = Run(2);
            ToSettlement(rc, act);
            Assert.AreEqual(comes, rc.InspectorDueThisAct);
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.AreEqual(comes, rc.InspectorSearch);
            Assert.AreEqual(comes ? MaintenancePhase.Tidy : MaintenancePhase.Open, rc.MaintPhase);
        }

        [Test]
        public void Inspector_CleanBag_Passes_AndOpensTheFence()
        {
            RunController rc = Run(2);
            ToSettlement(rc, 1);
            int before = rc.Settlement.suspicionAfter;
            Assert.AreEqual(30, before, "(40 + 포기 5 × 4)의 절반");
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.AreEqual(1, RunController.CountLines(rc.TidyKnownMask), "첩보 없이는 한 줄만 안다");
            string reason;
            Assert.IsFalse(rc.CanBuy(S2.Lead, out reason), "정리 중에는 상점을 못 쓴다");
            Assert.IsTrue(rc.ConfirmSearch());
            SearchReport rep = rc.LastSearch;
            Assert.IsTrue(rep.inspector);
            Assert.AreEqual(2, RunController.CountLines(rep.mask), "두 줄을 연다");
            Assert.IsTrue(rep.passed);
            Assert.AreEqual(before - 20, rc.Suspicion);
            Assert.AreEqual(1, rc.InspectorPasses);
            Assert.IsTrue(rc.ConfirmSearch());
            Assert.AreEqual(MaintenancePhase.Open, rc.MaintPhase);
            Assert.GreaterOrEqual(rc.fenceSlots.Count, 6, "정산 뒤의 장물아비 (밀수품 칸이 붙으면 7칸)");
            Assert.IsTrue(S2.NextWithStock(rc));
            Assert.AreEqual(2, rc.ActIndex);
        }

        [Test]
        public void Inspector_OnePoint_SeizesTheItem()
        {
            RunController rc = Run(2);
            ToSettlement(rc, 1);
            for (int i = 0; i < 9; i++) S2.Give(rc, S2.Lead);       // 아홉 칸을 다 채우면 어느 두 줄을 열어도 걸린다
            rc.bag.items[4].trace = 1;                              // 가운데 칸: 가로줄 2, 세로줄 2에만 걸린다
            rc.bag.cashG = 0;
            Assert.IsTrue(rc.ContinueAfterSettlement());
            int before = rc.Suspicion;
            Assert.IsTrue(rc.ConfirmSearch());
            SearchReport rep = rc.LastSearch;
            bool hit = (rep.mask & ((1 << 1) | (1 << 4))) != 0;
            Assert.AreEqual(hit ? 1 : 0, rep.score);
            if (hit)
            {
                Assert.AreEqual(8, rc.bag.items.Count, "압수");
                Assert.AreEqual(before + 25, rc.Suspicion);
                Assert.AreEqual(0, rc.InspectorPasses);
            }
            else
            {
                Assert.IsTrue(rep.passed);
            }
            Assert.IsFalse(rc.Arrested);
        }

        [Test]
        public void Inspector_TwoPoints_Arrests_AndTheRunIsNotAClear()
        {
            RunController rc = Run(2);
            ToSettlement(rc, 1);
            for (int i = 0; i < 9; i++) S2.Give(rc, S2.Lead).trace = 1;     // 어느 두 줄이든 5칸 이상이 열린다
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.GreaterOrEqual(rc.SearchScoreOfMask(63), 9);
            Assert.IsTrue(rc.ConfirmSearch());
            Assert.IsTrue(rc.LastSearch.arrested);
            Assert.AreEqual(DealState.RunOver, rc.State);
            Assert.IsTrue(rc.Arrested);
            Assert.IsFalse(rc.RunCleared);
            StringAssert.Contains("체포", rc.RunOverReason);
        }

        [Test]
        public void Inspector_ContrabandInsideAFrame_StillScoresTwo()
        {
            RunController rc = Run(2);
            ToSettlement(rc, 3);
            for (int i = 0; i < 9; i++)
            {
                ItemInstance bar = S2.GiveBar(rc, i == 4 ? Stage2Items.LeadShot : null);
                Assert.AreEqual(i == 4 ? 2 : 0, rc.SearchScoreOf(bar));
            }
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.AreEqual(2, rc.SearchScoreOfMask(63));
        }

        [Test]
        public void Inspector_TimerRunsOut_SearchesByItself()
        {
            RunController rc = Run(2);
            ToSettlement(rc, 1);
            Assert.IsTrue(rc.ContinueAfterSettlement());
            rc.Tick(14.9f);
            Assert.AreEqual(MaintenancePhase.Tidy, rc.MaintPhase);
            rc.Tick(0.2f);
            Assert.AreEqual(MaintenancePhase.SearchResult, rc.MaintPhase);
        }

        [Test]
        public void Inspector_Notice_AtTheLastIntelStop_AndIntelRevealsBothLines()
        {
            // 액트 2: R6 뒤 정비(장물아비에 첩보가 겹친다)가 정산 전 마지막 첩보 정비다
            RunController rc = Run(2);
            rc.bag.items.Clear();
            rc.DebugJumpToAct(1);
            S2.ForfeitDeal(rc);                         // R5 → 정비
            Assert.AreEqual(0, rc.InspectorKnownMask, "R5 뒤에는 예고가 없다");
            Assert.IsTrue(S2.NextWithStock(rc));
            S2.ForfeitDeal(rc);                         // R6 → 정비
            Assert.IsTrue(rc.IntelOffered);
            Assert.AreEqual(1, RunController.CountLines(rc.InspectorKnownMask), "예고는 한 줄");
            rc.bag.cashG = 500;
            string reason;
            Assert.IsTrue(rc.TryBuyIntel(out reason), reason);
            Assert.AreEqual(2, RunController.CountLines(rc.InspectorKnownMask), "첩보를 사면 두 줄");
            Assert.AreEqual(rc.InspectorKnownMask, rc.Intel.inspectorMask);

            // 그 두 줄이 정산 뒤 정리 화면에 그대로 나온다
            int known = rc.InspectorKnownMask;
            Assert.IsTrue(S2.NextWithStock(rc));
            S2.ForfeitToSettlement(rc, 900);
            rc.DebugSetSuspicion(40);
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.AreEqual(known, rc.TidyKnownMask);
            Assert.IsTrue(rc.ConfirmSearch());
            Assert.AreEqual(known, rc.LastSearch.mask);
        }

        [Test]
        public void Inspector_Lines_DependOnSeedAndActOnly()
        {
            int[] masks = new int[2];
            for (int k = 0; k < 2; k++)
            {
                RunController rc = Run(2, 77);
                ToSettlement(rc, 1);
                if (k == 1) for (int i = 0; i < 5; i++) S2.Give(rc, S2.Lead);
                Assert.IsTrue(rc.ContinueAfterSettlement());
                Assert.IsTrue(rc.ConfirmSearch());
                masks[k] = rc.LastSearch.mask;
            }
            Assert.AreEqual(masks[0], masks[1]);
        }

        [Test]
        public void Cycle2_SimpleSearchNotice_Uses25Percent_AndNotWhereTheInspectorComes()
        {
            RunRules rules = S2.Rules();
            rules.searchNoticePercent = 0;
            rules.searchNoticePercentLater = 100;
            RunController rc = Run(2, 5, rules);
            rc.bag.items.Clear();
            rc.DebugJumpToAct(3);
            S2.ForfeitDeal(rc);                         // R13
            Assert.IsTrue(S2.NextWithStock(rc));
            S2.ForfeitDeal(rc);                         // R14: 첩보 상인이 없다
            Assert.IsFalse(rc.SearchNoticed);
            Assert.IsTrue(S2.NextWithStock(rc));
            S2.ForfeitDeal(rc);                         // R15: 첩보 상인. 다음 정비는 감찰관 자리다
            Assert.IsTrue(rc.IntelOffered);
            Assert.IsFalse(rc.SearchNoticed, "감찰관이 오는 자리에는 약식 수색 예고가 없다");
            Assert.AreNotEqual(0, rc.InspectorKnownMask);

            // 감찰관이 없는 자리(액트 3의 R9)에서는 100%로 걸린다
            RunController other = Run(2, 5, rules);
            other.bag.items.Clear();
            other.DebugJumpToAct(2);
            S2.ForfeitDeal(other);                      // R9: 첩보
            Assert.IsTrue(other.IntelOffered);
            Assert.IsTrue(other.SearchNoticed);

            // 1회차는 searchNoticePercent(여기서는 0)를 쓴다
            RunController first = Run(1, 5, rules);
            first.bag.items.Clear();
            first.DebugJumpToAct(2);
            S2.ForfeitDeal(first);
            Assert.IsFalse(first.SearchNoticed);
        }

        // ───── 회차 기록 ─────

        [Test]
        public void MetaProgress_TextRoundTrip()
        {
            var m = new MetaProgress { cycle1Cleared = true, cycle2Cleared = true, trueEndingSeen = true, clears = 4 };
            MetaProgress back = MetaProgress.FromText(m.ToText());
            Assert.IsTrue(back.cycle1Cleared && back.cycle2Cleared && back.trueEndingSeen);
            Assert.AreEqual(4, back.clears);
            Assert.AreEqual(3, back.HighestCycle);
            Assert.AreEqual(1, MetaProgress.FromText(null).HighestCycle);
            Assert.AreEqual(1, MetaProgress.FromText("garbage").HighestCycle);
            Assert.AreEqual(1, MetaProgress.FromText("0,1").HighestCycle, "1회차 없이 2회차 클리어는 없다");
        }

        [Test]
        public void MetaProgress_Record_UnlocksCyclesInOrder()
        {
            var meta = new MetaProgress();

            // 1회차: R20 전액 상환
            RunController rc = Run(1);
            ToSettlement(rc, 4);
            rc.bag.cashG = 0;
            Assert.IsFalse(meta.Record(rc), "정산 화면이지만 못 갚았다");
            rc = Run(1);
            rc.bag.items.Clear();
            rc.DebugJumpToAct(4);
            S2.ForfeitToSettlement(rc, 4000);
            Assert.IsTrue(rc.Settlement.cleared, "빚 " + rc.Settlement.debtWithInterestG + "G");
            Assert.IsTrue(rc.RunCleared);
            Assert.IsTrue(meta.Record(rc));
            Assert.AreEqual(2, meta.HighestCycle);
            Assert.IsTrue(meta.JobsUnlocked);

            // 2회차를 깼어도 감찰관을 두 번 통과하지 않았으면 3회차는 안 열린다
            rc = Run(2);
            rc.bag.items.Clear();
            rc.DebugJumpToAct(4);
            S2.ForfeitToSettlement(rc, 4000);
            Assert.IsTrue(meta.Record(rc));
            Assert.AreEqual(2, meta.HighestCycle);

            // 감찰관 두 번 통과 + 전액 상환
            rc = Run(2);
            foreach (int act in new[] { 1, 3 })
            {
                ToSettlement(rc, act);
                Assert.IsTrue(rc.ContinueAfterSettlement());
                Assert.IsTrue(rc.ConfirmSearch());
                Assert.IsTrue(rc.LastSearch.passed);
            }
            Assert.AreEqual(2, rc.InspectorPasses);
            rc.bag.items.Clear();
            rc.DebugJumpToAct(4);
            S2.ForfeitToSettlement(rc, 4000);
            Assert.IsTrue(meta.Record(rc));
            Assert.AreEqual(3, meta.HighestCycle);
            Assert.AreEqual(3, meta.clears);
        }

        // ───── 진엔딩 ─────

        static RunController AtR20(int cycle)
        {
            RunController rc = Run(cycle);
            rc.bag.items.Clear();
            rc.DebugJumpToAct(4);
            for (int i = 0; i < 3; i++) { S2.ForfeitDeal(rc); Assert.IsTrue(S2.NextWithStock(rc)); }
            S2.ToPlacement(rc);
            rc.DebugSetSuspicion(40);
            Assert.IsTrue(rc.IsLastRoundOfAct);
            return rc;
        }

        [Test]
        public void C4_IsOnTheFence_AfterR18_InCycle3Only()
        {
            foreach (int cycle in new[] { 2, 3 })
            {
                RunController rc = Run(cycle);
                rc.bag.items.Clear();
                rc.DebugJumpToAct(4);
                S2.ForfeitDeal(rc);                     // R17
                bool c4 = false;
                foreach (FenceSlot slot in rc.fenceSlots) if (slot.def.id == Stage2Items.C4) c4 = true;
                Assert.IsFalse(c4, "R17 뒤에는 장물아비가 없다");
                Assert.IsTrue(S2.NextWithStock(rc));
                S2.ForfeitDeal(rc);                     // R18: 장물아비
                c4 = false;
                foreach (FenceSlot slot in rc.fenceSlots)
                    if (slot.def.id == Stage2Items.C4) { c4 = true; Assert.AreEqual(400, slot.priceG); Assert.IsTrue(slot.contraband); }
                Assert.AreEqual(cycle >= 3, c4, cycle + "회차");
            }
        }

        [Test]
        public void LastFenceCanCompleteTheEndingKitWithoutFreeItemsOrNewRolls()
        {
            for (uint seed = 1; seed <= 80; seed++)
            {
                RunController rc = Run(3, seed);
                rc.bag.items.Clear();
                rc.bag.cashG = 1320;
                rc.DebugJumpToAct(4);
                S2.ForfeitDeal(rc);
                for (int i = 0; i < 6; i++) Assert.IsTrue(rc.TryBuy(S2.FakeGold, out _));
                Assert.IsTrue(rc.NextDeal());
                S2.ForfeitDeal(rc);
                int cut = 0, parts = 0;
                for (int i = 0; i < rc.fenceSlots.Count; i++)
                {
                    var slot = rc.fenceSlots[i];
                    if (slot.discounted) cut++;
                    if (slot.def.id != Stage2Items.C4 && slot.def.id != Stage2Items.LeadShot) continue;
                    parts++;
                    Assert.IsTrue(slot.contraband);
                    Assert.IsFalse(slot.discounted);
                    Assert.AreEqual(slot.def.priceG, slot.priceG);
                    Assert.IsTrue(rc.TryBuyFence(i, out string why), why);
                    Assert.IsFalse(rc.TryBuyFence(i, out _));
                    Assert.IsTrue(rc.TryCombine(rc.bag.items[parts - 1].uid, rc.bag.items[6].uid, out why), why);
                }
                Assert.AreEqual(3, parts, seed.ToString());
                Assert.AreEqual(3, cut);
                Assert.AreEqual(80, rc.bag.cashG);
                Assert.AreEqual(6, rc.bag.items.Count);
                Assert.IsFalse(rc.NextDeal());
                Assert.IsTrue(rc.TryBuy(S2.FakeGold, out _));
                Assert.IsTrue(rc.NextDeal());
                S2.ForfeitDeal(rc);
                Assert.IsFalse(rc.NextDeal());
                Assert.IsTrue(rc.TryBuy(S2.FakeGold, out _));
                Assert.AreEqual(0, rc.bag.cashG);
                Assert.AreEqual(0, rc.TabG);
                Assert.IsTrue(rc.NextDeal());
                S2.ToPlacement(rc);
                for (int i = 0; i < 3; i++) Assert.IsTrue(rc.TryPlace(rc.bag.items[i].uid, i, 0, false, 1, out _));
                Assert.IsTrue(rc.Detonate(out _));
                S2.TickUntil(rc, () => rc.EndingReached);
                Assert.AreEqual(Fate.Free, rc.FinalFate);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LastSearchRecountsGoldAndCanSeizeAHiddenEndingPart(bool tidy)
        {
            // 기본 시드의 R19 수색은 오른쪽 열이다. 연습용으로 수색을 끈 S2.Rules 대신 실제 규칙을 쓴다.
            RunController rc = Run(3, 20261220u, PrototypeContent.Rules().Quicken());
            rc.bag.items.Clear();
            rc.bag.cashG = 1320 + (tidy ? 300 : 0); // 금괴 8개 + 장물 3개, 정리할 때만 첩보를 산다
            rc.DebugJumpToAct(4);
            S2.ForfeitDeal(rc);
            for (int i = 0; i < 6; i++) Assert.IsTrue(rc.TryBuy(S2.FakeGold, out _));
            Assert.IsTrue(rc.NextDeal());
            S2.ForfeitDeal(rc);
            Assert.IsTrue(rc.SearchNoticed);
            if (tidy) Assert.IsTrue(rc.TryBuyIntel(out _));
            int[] filled = new int[3];
            int parts = 0;
            for (int i = 0; i < rc.fenceSlots.Count; i++)
            {
                string id = rc.fenceSlots[i].def.id;
                if (id != Stage2Items.C4 && id != Stage2Items.LeadShot) continue;
                Assert.IsTrue(rc.TryBuyFence(i, out _));
                int uid = rc.bag.items[parts].uid;
                filled[parts++] = uid;
                Assert.IsTrue(rc.TryCombine(uid, rc.bag.items[6].uid, out _));
            }
            Assert.AreEqual(3, parts);
            Assert.IsTrue(rc.TryBuy(S2.FakeGold, out _));
            Assert.IsTrue(rc.NextDeal());
            S2.ForfeitDeal(rc);
            Assert.AreEqual(MaintenancePhase.Tidy, rc.MaintPhase);
            Assert.AreEqual(1, rc.MissingNextBars);
            if (tidy)
            {
                Assert.AreEqual(5, rc.TidyLine);
                Assert.AreEqual(2, rc.SearchScoreOfLine(rc.TidyLine));
                Assert.IsTrue(rc.TryMoveInBag(rc.bag.items[3].uid, 2));
                Assert.AreEqual(0, rc.SearchScoreOfLine(rc.TidyLine));
            }
            Assert.IsFalse(rc.NextDeal()); // 수색을 마친 뒤의 수량을 다시 판단한다
            Assert.AreEqual(5, rc.LastSearch.line);
            Assert.AreEqual(tidy, rc.LastSearch.passed);
            Assert.AreEqual(tidy ? 1 : 2, rc.MissingNextBars);
            Assert.IsTrue(rc.ConfirmSearch());
            Assert.IsTrue(rc.TryBuy(S2.FakeGold, out _));
            if (!tidy)
            {
                Assert.IsNull(rc.bag.Find(filled[2]));
                Assert.IsFalse(rc.NextDeal());
                Assert.IsTrue(rc.TryBuy(S2.FakeGold, out _));
            }
            Assert.AreEqual(tidy ? 0 : 40, rc.TabG);
            Assert.IsTrue(rc.NextDeal());
            S2.ToPlacement(rc);
            for (int i = 0; i < (tidy ? 3 : 2); i++)
                Assert.IsTrue(rc.TryPlace(filled[i], i, 0, false, 1, out _));
            Assert.AreEqual(tidy, rc.Detonate(out _), "빈 금괴를 사도 압수된 장물은 돌아오지 않는다");
        }

        [Test]
        public void Detonate_NeedsCycle3_C4_AndTwoLeadShots()
        {
            string reason;
            RunController second = AtR20(2);
            Assert.IsFalse(second.CanDetonate(out reason));
            StringAssert.Contains("3회차", reason);

            RunController rc = AtR20(3);
            Assert.IsFalse(rc.CanDetonate(out reason));
            StringAssert.Contains("C4", reason);
            S2.Place(rc, S2.Give(rc, Stage2Items.C4), "A3");
            Assert.IsFalse(rc.CanDetonate(out reason));
            StringAssert.Contains("납탄", reason);
            S2.Place(rc, S2.GiveBar(rc, Stage2Items.LeadShot), "A1");           // 틀 속의 납탄도 센다
            Assert.IsFalse(rc.CanDetonate(out reason));
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "B3");
            Assert.AreEqual(2, rc.CountOnPan(Stage2Items.LeadShot));
            Assert.IsTrue(rc.CanDetonate(out reason), reason);

            rc.DebugSetSuspicion(100);
            Assert.IsFalse(rc.CanDetonate(out reason));
        }

        [Test]
        public void EndingScore_CountsTheStash()
        {
            RunController rc = AtR20(3);
            S2.Place(rc, S2.Give(rc, Stage2Items.C4), "A3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "B3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "C3");
            rc.bag.cashG = 700;
            typeof(RunController).GetProperty("StashG").SetValue(rc, 1000);
            string reason;
            Assert.IsTrue(rc.Detonate(out reason), reason);
            Assert.AreEqual(1700, rc.EndingScoreG, "빼돌린 돈도 내 돈이다");
        }

        /// <summary>기폭하면 악마의 장부는 사라지지만, 장물아비의 외상은 남의 돈이다.</summary>
        [TestCase(700, 300, 400)]
        [TestCase(100, 300, 0)]
        public void EndingScore_LeavesOutTheTab(int cash, int tab, int score)
        {
            RunController rc = AtR20(3);
            S2.Place(rc, S2.Give(rc, Stage2Items.C4), "A3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "B3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "C3");
            rc.bag.cashG = cash;
            typeof(RunController).GetProperty("TabG").SetValue(rc, tab);
            string reason;
            Assert.IsTrue(rc.Detonate(out reason), reason);
            Assert.AreEqual(score, rc.EndingScoreG);
        }

        [Test]
        public void Detonate_RunsTheEnding_WithoutJudgementOrRepayment()
        {
            RunController rc = AtR20(3);
            S2.Place(rc, S2.Give(rc, Stage2Items.C4), "A3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "B3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "C3");
            rc.bag.cashG = 700;
            rc.bag.Add(Bag.CompressedGoldDef);
            Assert.Greater(rc.DebtG, 0);
            string reason;
            Assert.IsTrue(rc.Detonate(out reason), reason);
            Assert.AreEqual(DealState.TrueEnding, rc.State);
            Assert.AreEqual(EndingPhase.Drop, rc.Ending);
            Assert.AreEqual(0, rc.DebtG, "빚 장부는 사라진다");
            Assert.AreEqual(1700, rc.EndingScoreG, "현금과 압축 금괴");
            Assert.IsNull(rc.Result, "판정은 하지 않는다");

            rc.Tick(0.99f);
            Assert.AreEqual(EndingPhase.Drop, rc.Ending);
            rc.Tick(0.02f);
            Assert.AreEqual(EndingPhase.Blast, rc.Ending);
            rc.Tick(1.0f);
            Assert.AreEqual(EndingPhase.Retreat, rc.Ending);
            Assert.IsFalse(rc.EndingReached);
            rc.Tick(2.0f);
            Assert.AreEqual(EndingPhase.Card, rc.Ending);
            Assert.IsTrue(rc.EndingReached);
            rc.Tick(10f);
            Assert.AreEqual(DealState.TrueEnding, rc.State, "엔딩 카드에 머문다");

            var meta = new MetaProgress();
            Assert.IsTrue(meta.Record(rc));
            Assert.IsTrue(meta.trueEndingSeen);
        }

        [Test]
        public void EndingPlan_DropFlashRetreatAndBlast()
        {
            Assert.AreEqual(0f, EndingPlan.BeamAngle(0f), 1e-5f);
            Assert.AreEqual(-15f, EndingPlan.BeamAngle(EndingPlan.DropSec), 1e-4f);
            Assert.AreEqual(-15f, EndingPlan.BeamAngle(3f), 1e-4f, "리밋에서 멈춘다");
            Assert.Less(EndingPlan.BeamAngle(0.1f), 0f, "플레이어 접시 쪽으로 떨어진다");

            Assert.AreEqual(0f, EndingPlan.FlashAlpha(0.99f, 1f), 1e-5f);
            Assert.AreEqual(1f, EndingPlan.FlashAlpha(1f, 1f), 1e-5f);
            Assert.AreEqual(0.5f, EndingPlan.FlashAlpha(1.1f, 1f), 1e-4f);
            Assert.AreEqual(0f, EndingPlan.FlashAlpha(1.2f, 1f), 1e-4f, "0.2초 동안");

            Assert.AreEqual(0f, EndingPlan.HandRetreat(1.9f, 2f), 1e-5f);
            Assert.AreEqual(1f, EndingPlan.HandRetreat(3.5f, 2f), 1e-5f);

            // 폭심에서 바깥으로, 가까울수록 빠르고, 반경 밖은 움직이지 않는다
            var center = new Vec3f(0f, 0f, 0f);
            Vec3f near = EndingPlan.BlastVelocity(new Vec3f(0.1f, 0f, 0f), center, 1f);
            Vec3f far = EndingPlan.BlastVelocity(new Vec3f(1.0f, 0f, 0f), center, 1f);
            Vec3f outside = EndingPlan.BlastVelocity(new Vec3f(2.0f, 0f, 0f), center, 1f);
            Assert.Greater(near.x, far.x);
            Assert.Greater(far.x, 0f);
            Assert.Greater(near.y, 0f, "위로 뜬다");
            Assert.AreEqual(0f, outside.x + outside.y + outside.z, 1e-6f);
            Vec3f light = EndingPlan.BlastVelocity(new Vec3f(0.1f, 0f, 0f), center, 0.1f);
            Assert.LessOrEqual(light.x, EndingPlan.MaxSpeed + 1e-4f, "속도 상한");
        }

        // ───── 데모 경계 ─────

        [Test]
        public void Demo_HasTwelveItems_OneBoss_AndNoDrill()
        {
            ItemDef[] items = DemoContent.Items();
            Assert.AreEqual(12, items.Length);
            foreach (ItemDef d in items)
            {
                Assert.IsFalse(d.contraband, d.id);
                Assert.AreNotEqual(Stage2Items.Drill, d.id);
            }
            // 다섯 태그와 무태그가 2종씩이다 (금괴 틀과 대형 틀은 속을 채우면 [속 파내기])
            foreach (ItemTag tag in new[] { ItemTag.IceHeat, ItemTag.Magnetic, ItemTag.Forgery, ItemTag.Hollow, ItemTag.Conceal })
            {
                int n = 0;
                foreach (ItemDef d in items) if (((d.tags | d.tagsWhenFilled) & tag) != ItemTag.None) n++;
                Assert.AreEqual(2, n, tag.ToString());
            }
            BossDef[] acts = DemoContent.Campaign();
            Assert.AreEqual(1, acts.Length);
            Assert.AreEqual(4, acts[0].rounds.Length);
            Assert.AreEqual(EnvKind.None, acts[0].env);
        }

        [Test]
        public void Demo_EndsAtTheActSettlement_WithoutCompressionOrSearch()
        {
            var rc = new RunController(DemoContent.Items(), DemoContent.Campaign(), DemoContent.Rules(), 3, null);
            rc.StartRun();
            S2.ForfeitDeal(rc);                         // R1
            Assert.IsTrue(S2.NextWithStock(rc));
            S2.ForfeitDeal(rc);                         // R2: 장물아비. 압축은 없다
            Assert.AreEqual(6, rc.fenceSlots.Count);
            Assert.IsFalse(rc.CompressOffered);
            foreach (FenceSlot slot in rc.fenceSlots) Assert.IsFalse(slot.contraband);
            Assert.IsTrue(S2.NextWithStock(rc));
            S2.ForfeitDeal(rc);                         // R3: 첩보. 수색 예고는 없다
            Assert.IsTrue(rc.IntelOffered);
            Assert.IsFalse(rc.SearchNoticed);
            Assert.IsTrue(S2.NextWithStock(rc));
            S2.ForfeitToSettlement(rc, 900);
            Assert.IsTrue(rc.Settlement.final);
            Assert.IsTrue(rc.Settlement.demoEnd);
            Assert.IsFalse(rc.CanContinueAfterSettlement);
            Assert.IsFalse(rc.RunCleared, "데모는 회차를 열지 않는다");
            Assert.IsFalse(new MetaProgress().Record(rc));
        }
    }
}
