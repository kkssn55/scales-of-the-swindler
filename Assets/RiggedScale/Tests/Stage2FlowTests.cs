using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>액트 이어 가기, 정산, 보스별 의심 규칙, Lv.2 카운터 (2단계 명세 2.1~2.4).</summary>
    public class Stage2FlowTests
    {
        const string FakeGold = S2.FakeGold, Ice = S2.Ice, Magnet = S2.Magnet, Rat = S2.Rat, Lead = S2.Lead, Cloth = S2.Cloth;

        // ───────────── 액트와 정산 ─────────────

        [Test]
        public void Campaign_AfterSettlement_FenceThenNextBoss()
        {
            RunController rc = S2.Campaign();
            Assert.AreEqual(20, rc.TotalDeals);
            Assert.AreEqual("고리대금업자", rc.boss.displayName);
            S2.ForfeitToSettlement(rc, 1000);
            Assert.AreEqual(20, rc.Suspicion, "포기 5 × 4");
            SettlementResult s = rc.Settlement;
            Assert.AreEqual(1, s.actNumber);
            Assert.IsFalse(s.final);
            Assert.IsTrue(s.paid);
            Assert.AreEqual(338, s.mandatoryG);
            Assert.AreEqual(20, s.suspicionBefore);
            Assert.AreEqual(10, s.suspicionAfter);
            Assert.IsTrue(rc.CanContinueAfterSettlement);

            // 액트 마지막 거래 뒤의 장물아비는 정산 다음에 온다
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.AreEqual(DealState.Maintenance, rc.State);
            Assert.AreEqual(MaintenanceEvent.FenceHalfPrice, rc.CurrentEvent);
            Assert.IsTrue(rc.FenceOpen);
            Assert.AreEqual(10, rc.Suspicion, "의심은 절반만 이월");
            Assert.AreEqual(6, rc.fenceSlots.Count, "장물아비 진열 6칸");
            Assert.AreEqual("고리대금업자", rc.boss.displayName, "정비가 끝나야 다음 보스다");

            Assert.IsTrue(S2.NextWithStock(rc));
            Assert.AreEqual(DealState.DealIntro, rc.State);
            Assert.AreEqual(1, rc.ActIndex);
            Assert.AreEqual(0, rc.RoundIndex);
            Assert.AreEqual(5, rc.DealNumber);
            Assert.AreEqual("맹인 감정사", rc.boss.displayName);
            Assert.AreEqual(3, rc.Round.requiredBars);
            Assert.AreEqual(EnvKind.Basement, rc.Mods.env);
            Assert.AreEqual(1012, rc.DebtG);
        }

        [Test]
        public void Suspicion_HalvesRoundingDown()
        {
            RunController rc = S2.Campaign();
            S2.ForfeitDeal(rc); S2.NextWithStock(rc);
            S2.ForfeitDeal(rc); S2.NextWithStock(rc);
            S2.ForfeitDeal(rc); S2.NextWithStock(rc);
            // 네 번째는 빈 금괴를 올려 실패한다: 포기 15 + 실패 24 (명세 20의 1.2배) + 빈 틀은 태그가 없다 = 39, 여기에 노출 없음
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            rc.bag.cashG = 1000;
            S2.RingAndResolve(rc);
            rc.ConfirmResult();
            Assert.AreEqual(39, rc.Suspicion);
            S2.NextAct(rc);
            Assert.AreEqual(19, rc.Suspicion, "39의 절반은 내려서 19");

            S2.ForfeitDeal(rc);
            Assert.AreEqual(24, rc.Suspicion);
            S2.NextWithStock(rc);
            S2.ForfeitToSettlement(rc, 1000);
            Assert.AreEqual(39, rc.Suspicion);
            S2.NextAct(rc);
            Assert.AreEqual(19, rc.Suspicion);
        }

        [Test]
        public void Debt_PayingOnlyTheMinimum_MatchesSpecMoneyFlow()
        {
            RunController rc = S2.Campaign();
            int[] debtAtSettlement = { 1350, 1367, 1384, 1402, 1419 };
            int[] due = { 338, 342, 346, 351, 1419 };
            int total = 0;
            for (int act = 0; act < 5; act++)
            {
                // 의심이 100%에 닿지 않게 액트마다 한 거래만 포기하고 나머지는 지급 없이 넘긴다
                S2.ForfeitToSettlement(rc, 2000);
                SettlementResult s = rc.Settlement;
                Assert.AreEqual(act + 1, s.actNumber);
                Assert.AreEqual(debtAtSettlement[act], s.debtWithInterestG, "액트 " + (act + 1) + " 정산 때 빚");
                Assert.AreEqual(due[act], s.mandatoryG, "액트 " + (act + 1) + " 상환액");
                Assert.IsTrue(s.paid);
                Assert.AreEqual(act == 4, s.final);
                Assert.AreEqual(act == 4, s.fullRepay);
                total += s.mandatoryG;
                if (act < 4) S2.NextAct(rc);
            }
            Assert.AreEqual(2796, total, "런 전체 상환 합계");
            Assert.IsTrue(rc.Settlement.cleared);
            Assert.AreEqual(0, rc.DebtG);
            Assert.IsFalse(rc.CanContinueAfterSettlement, "마지막 정산 뒤에는 다음 액트가 없다");
            Assert.IsFalse(rc.ContinueAfterSettlement());
        }

        [Test]
        public void FinalSettlement_NotFullyRepaid_EndsTheRun()
        {
            var rc = new RunController(PrototypeContent.Items(), new[] { Stage2Content.Devil() }, PrototypeContent.Rules(), 1, null);
            rc.StartRun();
            S2.ForfeitToSettlement(rc, 1349);
            SettlementResult s = rc.Settlement;
            Assert.AreEqual(1350, s.mandatoryG, "악마는 빚 전액을 받는다");
            Assert.IsFalse(s.paid);
            Assert.IsTrue(s.runOver);
            Assert.IsFalse(s.cleared);
            Assert.AreEqual(1349, rc.bag.cashG, "못 내면 현금은 그대로");
            Assert.IsNotNull(rc.RunOverReason);
        }

        [Test]
        public void Overdue_FirstRustyAxis_SecondShakyHand_ThirdEndsRun()
        {
            RunController rc = S2.Campaign();
            S2.ForfeitToSettlement(rc, 0);
            Assert.AreEqual("[녹슨 축]", rc.Settlement.curse);
            Assert.IsTrue(rc.CurseRustyAxis);
            Assert.IsFalse(rc.CurseShakyHand);
            Assert.AreEqual(1350, rc.DebtG, "못 내면 이자만 붙는다");
            S2.NextAct(rc);
            S2.ToPlacement(rc);
            Assert.AreEqual(0f, rc.PlacementLimitSec);

            S2.ForfeitToSettlement(rc, 0);
            Assert.AreEqual(2, rc.Settlement.overdueCount);
            Assert.AreEqual("[떨리는 손]", rc.Settlement.curse);
            Assert.IsTrue(rc.CurseRustyAxis, "저주는 런이 끝날 때까지 남는다");
            Assert.IsTrue(rc.CurseShakyHand);
            S2.NextAct(rc);
            S2.ToPlacement(rc);
            Assert.AreEqual(5f, rc.PlacementLimitSec, "[떨리는 손]: 배치 5초");

            S2.ForfeitToSettlement(rc, 0);
            Assert.AreEqual(3, rc.Settlement.overdueCount);
            Assert.IsTrue(rc.Settlement.runOver);
            Assert.IsFalse(rc.CanContinueAfterSettlement);
        }

        [Test]
        public void BossMemory_ResetsWhenTheBossChanges()
        {
            BossDef[] acts = Stage2Content.Campaign();
            S2.Lenient(acts[0]);
            var rc = new RunController(PrototypeContent.Items(), acts, PrototypeContent.Rules(), 1, null);
            rc.StartRun();
            // 액트 1에서 얼음을 세 번 써서 백열등을 켠다
            for (int deal = 0; deal < 3; deal++)
            {
                S2.ToPlacement(rc);
                S2.PlaceEmptyBars(rc, Ice);
                S2.RingAndResolve(rc);
                rc.ConfirmResult();
                S2.NextWithStock(rc);
            }
            Assert.IsTrue(rc.HeatLampOn);
            Assert.AreEqual(CounterKind.HeatLamp, rc.ActiveCounter);
            S2.ForfeitToSettlement(rc, 1000);
            S2.NextAct(rc);
            Assert.IsFalse(rc.HeatLampOn, "백열등은 고리대금업자의 것이다");
            Assert.AreEqual(CounterKind.None, rc.ActiveCounter);
            Assert.AreEqual(1f, rc.MeltRateMul);
            Assert.AreEqual(0, rc.memory.usesInAct[BossMemory.BitIndex(ItemTag.IceHeat)]);
            Assert.AreEqual(ItemTag.None, rc.memory.lastRoundTags, "새 보스는 앞 거래를 보지 못했다");
            Assert.AreEqual(3, rc.memory.dealsInRun[BossMemory.BitIndex(ItemTag.IceHeat)], "런 전체 기록은 남는다");
        }

        // ───────────── 환경 ─────────────

        [Test]
        public void Environment_RollsAreSpreadAndStableAcrossRewind()
        {
            var t0s = new System.Collections.Generic.HashSet<float>();
            var phases = new System.Collections.Generic.HashSet<int>();
            for (uint seed = 1; seed <= 60; seed++)
            {
                RunController a = S2.Solo(Stage2Content.Appraiser(), seed);
                t0s.Add(a.Mods.envT0);
                Assert.AreEqual(a.Mods.envT0 < 1.25f, a.TramIsEarly);
                RunController c = S2.Solo(Stage2Content.Captain(), seed);
                phases.Add((int)Math.Round(c.Mods.envPhase * 180.0 / Math.PI));
            }
            CollectionAssert.AreEquivalent(new[] { 0.5f, 1f, 1.5f, 2f }, t0s, "전차 시각은 네 가지 중 하나");
            CollectionAssert.AreEquivalent(new[] { 0, 45, 90, 135, 180, 225, 270, 315 }, phases, "파도 위상은 45° 단위 8개");

            // 되감아도 같은 전차 시각이다
            RunController rc = S2.Solo(Stage2Content.Appraiser(), 3);
            float t0 = rc.Mods.envT0;
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            rc.RequestRewind();
            S2.TickUntil(rc, () => rc.State == DealState.Placement, 3f);
            Assert.AreEqual(t0, rc.Mods.envT0);
        }

        [Test]
        public void Intel_TellsTheExactTramTimeOfTheNextDeal()
        {
            // 맹인 감정사의 두 번째 거래(R6) 뒤에는 장물아비와 첩보가 겹친다
            RunController rc = S2.Solo(Stage2Content.Appraiser(), 11);
            Assert.IsFalse(rc.EnvIntelKnown);
            S2.ForfeitDeal(rc);
            Assert.IsNull(rc.Intel, "첫 거래 뒤에는 첩보가 없다");
            S2.NextWithStock(rc);
            S2.ForfeitDeal(rc);
            Assert.AreEqual(MaintenanceEvent.FenceHalfPrice, rc.CurrentEvent);
            Assert.IsNull(rc.Intel, "첩보는 사야 보인다");
            Assert.AreEqual(60, rc.IntelPriceG);
            string reason;
            Assert.IsTrue(rc.TryBuyIntel(out reason), reason);
            Assert.AreEqual(240, rc.bag.cashG);
            IntelInfo intel = rc.Intel;
            Assert.IsNotNull(intel);
            Assert.AreEqual(EnvKind.Basement, intel.env);
            Assert.AreEqual(5, intel.nextRound.requiredBars);
            Assert.AreEqual(CounterKind.None, intel.counter);
            S2.NextWithStock(rc);
            Assert.AreEqual(intel.envT0, rc.Mods.envT0, "첩보가 알려 준 시각 그대로");
            Assert.IsTrue(rc.EnvIntelKnown);
            S2.ForfeitDeal(rc);
            S2.NextWithStock(rc);
            Assert.IsFalse(rc.EnvIntelKnown, "첩보는 다음 거래 하나만 알려 준다");
        }

        [Test]
        public void Intel_AfterSettlement_DescribesTheNextBoss()
        {
            // R12 뒤: 정산, 그다음 장물아비에 첩보가 겹친다. 다음 거래는 광신도의 R13이다
            var rc = new RunController(PrototypeContent.Items(), new[] { Stage2Content.Captain(), Stage2Content.Zealot() },
                S2.Rules(), 1, null);
            rc.StartRun();
            S2.ForfeitToSettlement(rc, 1000);
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.IsTrue(rc.IntelOffered);
            Assert.AreEqual(120, rc.IntelPriceG, "다음 액트(2번째)의 값: 60G × 2");
            string reason;
            Assert.IsTrue(rc.TryBuyIntel(out reason), reason);
            Assert.IsNotNull(rc.Intel);
            Assert.AreEqual("광신도", rc.Intel.nextBossName);
            Assert.AreEqual(4, rc.Intel.nextRound.requiredBars);
            Assert.AreEqual(EnvKind.None, rc.Intel.env);
        }

        [Test]
        public void R5_LeadBarsAndCash_SucceedWhateverTheTramTime()
        {
            // 1단계 소품만으로 액트 2의 첫 거래를 성사시킨다: 납 심 금괴 3개(0.900)와 A열의 현금 100G(0.048) = 0.948 대 0.951
            var seenT0 = new System.Collections.Generic.HashSet<float>();
            for (uint seed = 1; seed <= 12; seed++)
            {
                RunController rc = S2.Solo(Stage2Content.Appraiser(), seed);
                seenT0.Add(rc.Mods.envT0);
                S2.ToPlacement(rc);
                rc.bag.cashG = 100;
                S2.Place(rc, S2.GiveBar(rc, Lead), "C1");
                S2.Place(rc, S2.GiveBar(rc, Lead), "B1");
                S2.Place(rc, S2.GiveBar(rc, Lead), "A1");
                string reason;
                Assert.IsTrue(rc.TryPlace(Bag.CashUid(0), 0, 2, false, 1, out reason), reason);
                Assert.That(rc.PreviewNow.theta30, Is.EqualTo(0f).Within(0.5f), "프리뷰는 전차를 넣지 않은 정적 평형각이다");
                DealResult r = S2.RingAndResolve(rc);
                Assert.AreEqual(DealOutcome.Success, r.outcome, "시드 " + seed + ", 전차 " + rc.Mods.envT0 + "초");
                Assert.AreEqual(363, r.payoutG);
                Assert.LessOrEqual(r.maxAbsDeg, 2.2f);
                Assert.AreEqual(0, r.suspicionAdded);
            }
            Assert.Greater(seenT0.Count, 1, "시드마다 전차 시각이 다르다");
        }

        // ───────────── 맹인 감정사 ─────────────

        /// <summary>전차 시각이 원하는 값인 시드를 찾는다.</summary>
        static RunController AppraiserWithTram(float t0, bool counterOn, Action<BossDef> tweak = null)
        {
            for (uint seed = 1; seed < 200; seed++)
            {
                BossDef boss = Stage2Content.Appraiser();
                if (tweak != null) tweak(boss);
                RunController rc = S2.Solo(boss, seed);
                if (counterOn)
                {
                    rc.memory.counterActive = true;         // 다음 거래부터 청진기
                    S2.ForfeitDeal(rc);
                    S2.NextWithStock(rc);
                }
                if (Math.Abs(rc.Mods.envT0 - t0) < 1e-4f) return rc;
            }
            Assert.Fail("전차 시각 " + t0 + "인 시드를 못 찾았다");
            return null;
        }

        /// <summary>납 심 금괴 3개(C열 세로, A·B 가로 2층)와 C3의 쥐. 토크 1.008 → 0.990 → 0.972 kg·m.</summary>
        static void PlaceBarsAndRat(RunController rc)
        {
            S2.Place(rc, S2.GiveBar(rc, Lead), "C1");
            S2.Place(rc, S2.GiveBar(rc, Lead), "A1", rotated: true);
            S2.Place(rc, S2.GiveBar(rc, Lead), "A2", rotated: true);
            S2.Place(rc, S2.Give(rc, Rat), "C3", dir: -1);          // 1초에 B3, 2초에 A3으로
        }

        static void MatchWeightsToRatLayout(BossDef boss)
        {
            // 2 kg과 0.1 kg을 B열, 1 kg을 C열: 0.990 kg·m
            boss.rounds[0].weights = new[] { new BossWeight(2f, 1, 1), new BossWeight(0.1f, 1, 0), new BossWeight(1f, 2, 1) };
        }

        [Test]
        public void Appraiser_CannotSeeExposedItems_ButHearsLivingMoves()
        {
            // 전차가 2.0초에 오면 쥐의 2초 이동은 소리에 묻히고 1초 이동만 들린다
            RunController rc = AppraiserWithTram(2.0f, false, MatchWeightsToRatLayout);
            S2.ToPlacement(rc);
            PlaceBarsAndRat(rc);
            DealResult r = S2.RingAndResolve(rc);
            Assert.AreEqual(300, r.stepsRun);
            Assert.AreEqual(2, rc.CountdownModel.LivingMoves);
            Assert.AreEqual(0, r.exposedCount, "천 없는 쥐도 노출이 아니다: 노출 판정이 없다");
            Assert.AreEqual(1, r.livingMoves, "전차가 지나가는 동안의 이동은 못 듣는다");
            Assert.AreNotEqual(DealOutcome.Collapse, r.outcome);
            int fail = r.outcome == DealOutcome.Success ? 0 : 24;
            Assert.AreEqual(fail + 5, r.suspicionAdded, "들린 이동 1번에 +5");

            // 전차가 없다면 두 번 다 들린다
            rc = AppraiserWithTram(0f, false, boss => { MatchWeightsToRatLayout(boss); boss.env = EnvKind.None; });
            S2.ToPlacement(rc);
            PlaceBarsAndRat(rc);
            r = S2.RingAndResolve(rc);
            Assert.AreEqual(2, r.livingMoves);
            Assert.AreEqual(DealOutcome.Success, r.outcome, "도장 구간 " + r.windowMinDeg + " ~ " + r.windowMaxDeg);
            Assert.AreEqual(10, r.suspicionAdded);
        }

        [Test]
        public void Appraiser_CollapseCostsHalfAgainAsMuchAsAnyFailure()
        {
            RunController rc = S2.Solo(Stage2Content.Appraiser());
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);          // 1.2 kg 대 3.15 kg: 붕괴
            DealResult r = S2.RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Collapse, r.outcome);
            Assert.AreEqual(30, rc.boss.collapseAdd);
            Assert.AreEqual(36, r.suspicionAdded, "붕괴는 실패의 의심 20 대신 30. 얕보지 않는 손님이라 1.2배");
        }

        [Test]
        public void Stethoscope_TurnsOnAfterThreeHollowDeals_AndFindsMeltingCores()
        {
            RunController rc = S2.Solo(S2.Lenient(Stage2Content.Appraiser()), 5);
            for (int deal = 0; deal < 3; deal++)
            {
                S2.ToPlacement(rc);
                Assert.AreEqual(0f, rc.Mods.probeMassKg, "거래 " + (deal + 1));
                S2.PlaceEmptyBars(rc, Lead);        // 납 심 금괴 하나: [속 파내기]
                DealResult r = S2.RingAndResolve(rc);
                Assert.AreEqual(deal == 2, r.counterNewlyActive);
                rc.ConfirmResult();
                S2.NextWithStock(rc);
            }
            Assert.AreEqual(CounterKind.Stethoscope, rc.ActiveCounter);
            Assert.AreEqual(0.10f, rc.Mods.probeMassKg);
            Assert.AreEqual(100, rc.Mods.probeFromStep);
            Assert.AreEqual(200, rc.Mods.probeToStep);
        }

        [Test]
        public void Stethoscope_DetectsIceCore_UnlessTheTramCoversTheWholeSecond()
        {
            // 전차가 2.0초에 오면 청진기의 1.0~2.0초와 겹치지 않는다: 얼음 심 금괴 2개를 듣는다
            RunController rc = AppraiserWithTram(2.0f, true);
            S2.ToPlacement(rc);
            PlaceBalancedR6(rc);
            DealResult r = S2.RingAndResolve(rc);
            Assert.Greater(r.stepsRun, 200);
            Assert.AreEqual(2, r.probeDetected, "납 심은 소리가 없다");
            Assert.GreaterOrEqual(r.suspicionAdded, 40, "탐지 1개당 +20");

            // 전차가 1.0초에 오면 그 1초 내내 못 듣는다
            rc = AppraiserWithTram(1.0f, true);
            S2.ToPlacement(rc);
            PlaceBalancedR6(rc);
            r = S2.RingAndResolve(rc);
            Assert.Greater(r.stepsRun, 200);
            Assert.AreEqual(0, r.probeDetected);

            // 전차가 1.5초에 오면 앞의 0.5초는 듣는다
            rc = AppraiserWithTram(1.5f, true);
            S2.ToPlacement(rc);
            PlaceBalancedR6(rc);
            r = S2.RingAndResolve(rc);
            Assert.AreEqual(2, r.probeDetected);
        }

        /// <summary>R6(4.20 kg, 1.221 kg·m)에 거의 맞춘 배치: B열에 얼음 심 2개, C열과 A열에 납 심 1개씩 (1.200 kg·m).</summary>
        static void PlaceBalancedR6(RunController rc)
        {
            Assert.AreEqual(4, rc.Round.requiredBars);
            S2.Place(rc, S2.GiveBar(rc, Ice), "B1");
            S2.Place(rc, S2.GiveBar(rc, Ice), "B1");
            S2.Place(rc, S2.GiveBar(rc, Lead), "C1");
            S2.Place(rc, S2.GiveBar(rc, Lead), "A1");
        }

        // ───────────── 밀수선장 ─────────────

        [Test]
        public void Captain_BigSwingCostsTen_EvenWhenTheDealFails()
        {
            RunController rc = S2.Solo(Stage2Content.Captain());
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            DealResult r = S2.RingAndResolve(rc);
            Assert.Greater(r.maxAbsDeg, 6f);
            Assert.IsTrue(r.swung);
            Assert.AreEqual(24 + 10, r.suspicionAdded, "실패 24 + 흔들림 10");
        }

        [Test]
        public void Captain_SuccessWithBigSwing_StillCostsTen()
        {
            // 처음 0.5초만 무거웠다가 가벼워지는 시험용 소품: 크게 흔들린 뒤 도장 전에 가라앉는다
            ItemDef[] items = PrototypeContent.Items();
            var swingy = new ItemDef
            {
                id = "swingy", displayName = "시험용 흔들이", massKg = 0.26f,
                curve = PhysicsCurve.MassOverTime,
                massMultiplier = new Curve(new[] { 0f, 0.5f, 0.51f, 3f }, new[] { 1f, 1f, 0f, 0f })
            };
            var all = new ItemDef[items.Length + 2];
            Array.Copy(items, all, items.Length);
            all[items.Length] = swingy;
            all[items.Length + 1] = S2.TestWeight(2.4f);
            BossDef captain = Stage2Content.Captain();
            captain.env = EnvKind.None;                 // 파도 없이 흔들림 규칙만 본다
            captain.rounds[0].requiredBars = 0;
            captain.rounds[0].weights = new[] { new BossWeight(2f, 1, 1), new BossWeight(0.2f, 1, 0), new BossWeight(0.2f, 1, 2) };
            var rc = new RunController(all, captain, PrototypeContent.Rules(), 1, null);
            rc.StartRun();
            S2.ToPlacement(rc);
            S2.Place(rc, S2.Give(rc, "test_weight_2.4"), "B2");
            S2.Place(rc, S2.Give(rc, "swingy"), "B1");
            DealResult r = S2.RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome, "도장 구간 " + r.windowMinDeg + " ~ " + r.windowMaxDeg + ", 최대 " + r.maxAbsDeg);
            Assert.Greater(r.maxAbsDeg, 6f);
            Assert.IsTrue(r.swung);
            Assert.AreEqual(10, r.suspicionAdded, "성사여도 +10");
        }

        [Test]
        public void WoodPlank_TurnsOnAfterThreeMagnetDeals()
        {
            RunController rc = S2.Solo(S2.Lenient(Stage2Content.Captain()));
            for (int deal = 0; deal < 3; deal++)
            {
                S2.ToPlacement(rc);
                Assert.AreEqual(1f, rc.Mods.magnetForceMul);
                S2.PlaceEmptyBars(rc, Magnet);
                S2.RingAndResolve(rc);
                rc.ConfirmResult();
                S2.NextWithStock(rc);
            }
            Assert.AreEqual(CounterKind.WoodPlank, rc.ActiveCounter);
            Assert.AreEqual(0.4f, rc.Mods.magnetForceMul);
            Assert.AreEqual(0.40f, rc.Mods.boardMassKg);
            S2.ToPlacement(rc);
            ItemInstance magnet = S2.Give(rc, Magnet);
            float before = rc.PreviewNow.kGrav;
            S2.Place(rc, magnet, "C2");
            Assert.That(rc.PreviewNow.kMag, Is.EqualTo(0.4f * 0.36f * 3.9f / 30f * (float)(180.0 / Math.PI)).Within(1e-3f), "프리뷰도 0.4배로 계산한다");
            Assert.Greater(before, ScaleGeometry.G * 0.10f, "판 때문에 빈 저울보다 복원력이 크다");
        }

        // ───────────── 광신도 ─────────────

        [Test]
        public void Zealot_ExposedLivingCostsForty_OthersTwenty()
        {
            RunController rc = S2.Solo(Stage2Content.Zealot());
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);                                  // C1, B1, A1, C1(2층)
            S2.Place(rc, S2.Give(rc, Lead), "A3");
            S2.Place(rc, S2.Give(rc, Rat), "C3", dir: 1);           // 바깥쪽이 막혀 제자리. 천이 없어 처음부터 노출
            DealResult r = S2.RingAndResolve(rc);
            Assert.AreNotEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(2, r.exposedCount);
            Assert.AreEqual(24 + 20 + 40, r.suspicionAdded, "실패 24 + 납 노출 20 + 생물 노출 40");
        }

        [Test]
        public void HolyFire_TurnsOnAfterThreeClothDeals()
        {
            RunController rc = S2.Solo(S2.FewBars(S2.Lenient(Stage2Content.Zealot()), 2));
            for (int deal = 0; deal < 3; deal++)
            {
                S2.ToPlacement(rc);
                Assert.AreEqual(-1, rc.Mods.coverBurnStep, "거래 " + (deal + 1));
                S2.PlaceWithCloth(rc);
                DealResult r = S2.RingAndResolve(rc);
                Assert.AreEqual(deal == 2, r.counterNewlyActive);
                rc.ConfirmResult();
                S2.NextWithStock(rc);
            }
            Assert.AreEqual(CounterKind.HolyFire, rc.ActiveCounter);
            Assert.AreEqual(150, rc.Mods.coverBurnStep);
            Assert.IsTrue(rc.Mods.smokeDisabled);
            Assert.IsTrue(rc.Mods.ghostRevealed);
            Assert.AreEqual(1.5f, rc.MeltRateMul, "얼음류 손실 1.5배");
        }

        [Test]
        public void HolyFire_BurnsTheCloth_HiddenItemsAreExposedAndBarsCount()
        {
            BossDef zealot = Stage2Content.Zealot();
            zealot.rounds[1].requiredBars = 2;
            // 금괴 3개(납 심 2, 빈 틀 1)와 납 2개에 맞춘 추: 2 kg과 1 kg을 C열, 0.2 kg을 A열 = 1.128 kg·m
            zealot.rounds[1].weights = new[] { new BossWeight(2f, 2, 1), new BossWeight(1f, 2, 0), new BossWeight(0.2f, 0, 1) };
            RunController rc = S2.Solo(zealot);
            rc.memory.counterActive = true;
            S2.ForfeitDeal(rc);
            S2.NextWithStock(rc);
            Assert.AreEqual(150, rc.Mods.coverBurnStep);
            S2.ToPlacement(rc);

            S2.Place(rc, S2.Give(rc, Cloth), "A1");                 // A1, A2, B1, B2를 덮는다
            S2.Place(rc, S2.GiveBar(rc, Lead), "C1");
            S2.Place(rc, S2.GiveBar(rc, Lead), "C1");               // 2층. 보이는 금괴 2개: 0.720
            S2.Place(rc, S2.GiveBar(rc), "A2", rotated: true);      // 천 아래의 빈 금괴: 0.108
            S2.Place(rc, S2.Give(rc, Lead), "A1");                  // 천 아래의 납: 0.144
            S2.Place(rc, S2.Give(rc, Lead), "B1");                  // 0.180. 합 1.152
            Assert.AreEqual(2, rc.VisibleBars);
            int barsBefore = rc.bag.BarCount;

            DealResult r = S2.RingAndResolve(rc);
            Assert.AreEqual(300, r.stepsRun);
            Assert.IsTrue(r.coverBurned, "천은 1.5초에 탄다");
            Assert.AreEqual(2, r.exposedCount, "숨겼던 납 2개가 드러난다");
            Assert.AreEqual(DealOutcome.Success, r.outcome, "도장 구간 " + r.windowMinDeg + " ~ " + r.windowMaxDeg);
            Assert.AreEqual(40, r.suspicionAdded, "노출 20 × 2. 앞 거래를 포기해서 Lv.1은 없다");
            Assert.AreEqual(3, r.barsTaken, "천이 탔으니 그 아래 금괴도 보스가 가져간다");
            Assert.AreEqual(barsBefore - 3, rc.bag.BarCount);
        }

        // ───────────── 악마 ─────────────

        static RunController DevilAfter(BossDef first, Action<RunController, int> playDeal, Action<BossDef> tweakDevil = null)
        {
            S2.Lenient(first);
            BossDef devil = Stage2Content.Devil();
            if (tweakDevil != null) tweakDevil(devil);
            var rc = new RunController(PrototypeContent.Items(), new[] { first, devil }, PrototypeContent.Rules(), 1, null);
            rc.StartRun();
            for (int deal = 0; deal < 4; deal++)
            {
                S2.ToPlacement(rc);
                playDeal(rc, deal);
                if (deal == 3) rc.bag.cashG = 2000;
                rc.ConfirmResult();
                if (deal < 3) S2.NextWithStock(rc);
            }
            S2.NextAct(rc);
            Assert.AreEqual("악마", rc.boss.displayName);
            return rc;
        }

        [Test]
        public void Devil_SealsTheTwoMostUsedTags_TieGoesToTheMostRecent()
        {
            // 액트 1: [속 파내기] 4번, [얼음/열] 2번, [자성] 2번 (자성이 더 최근), [은폐/천] 1번
            RunController rc = DevilAfter(PrototypeContent.Moneylender(), (run, deal) =>
            {
                string core = deal < 2 ? Ice : Magnet;
                if (deal == 0) S2.PlaceWithCloth(run, core);
                else S2.PlaceEmptyBars(run, core);
                S2.RingAndResolve(run);
            });
            Assert.AreEqual(ItemTag.Hollow | ItemTag.Magnetic, rc.memory.sealedTags);
            Assert.AreEqual(ItemTag.Hollow | ItemTag.Magnetic, rc.Mods.sealedTags);
            Assert.AreEqual(CounterKind.SealTopTwoTags, rc.ActiveCounter);

            S2.ToPlacement(rc);
            string reason;
            ItemInstance magnet = S2.Give(rc, Magnet);
            Assert.IsFalse(rc.TryPlace(magnet.uid, 0, 0, false, 1, out reason));
            StringAssert.Contains("봉인", reason);
            Assert.IsTrue(rc.IsSealed(magnet.uid));
            Cell3 cell;
            Assert.IsFalse(rc.CanMove(magnet.uid, 0, 0, false, out cell, out reason));
            ItemInstance leadBar = S2.GiveBar(rc, Lead);
            Assert.IsFalse(rc.TryPlace(leadBar.uid, 2, 0, false, 1, out reason), "속을 채운 금괴는 [속 파내기]다");
            ItemInstance emptyBar = S2.GiveBar(rc);
            Assert.IsTrue(rc.TryPlace(emptyBar.uid, 2, 0, false, 1, out reason), "빈 틀은 태그가 없다: " + reason);
            ItemInstance ice = S2.Give(rc, Ice);
            Assert.IsTrue(rc.TryPlace(ice.uid, 0, 0, false, 1, out reason), "얼음은 봉인되지 않았다: " + reason);
            ItemInstance lead = S2.Give(rc, Lead);
            Assert.IsTrue(rc.TryPlace(lead.uid, 0, 1, false, 1, out reason), "무태그는 봉인되지 않는다: " + reason);
        }

        [Test]
        public void Devil_NothingUsedBefore_SealsNothing()
        {
            RunController rc = DevilAfter(PrototypeContent.Moneylender(), (run, deal) => run.Forfeit());
            Assert.AreEqual(ItemTag.None, rc.memory.sealedTags);
        }

        [Test]
        public void Devil_MultipliesSuspicion_AndChargesForRewind()
        {
            RunController rc = S2.Solo(Stage2Content.Devil());
            rc.rules.slipsBefore = 0;       // 첫 번부터 얕보게 해서, 줄어든 의심에도 1.5배가 붙는지 본다
            S2.ToPlacement(rc);
            rc.Forfeit();
            rc.ConfirmResult();
            Assert.AreEqual(8, rc.Suspicion, "포기 5 × 1.5를 올림");
            S2.NextWithStock(rc);

            // 첫 실패 36 (30의 1.2배) + 되감기 10 = 46, 악마의 1.5배로 69
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            rc.RequestRewind();
            S2.TickUntil(rc, () => rc.State == DealState.Placement, 3f);
            DealResult r = S2.RingAndResolve(rc);
            Assert.IsTrue(r.rewindPenalty);
            Assert.AreEqual(69, r.suspicionAdded);
            rc.ConfirmResult();
            S2.NextWithStock(rc);

            // 빈 틀은 태그가 없어 Lv.1이 없다. 천 없는 납 1개가 노출된다
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            S2.Place(rc, S2.Give(rc, Lead), "C3");
            r = S2.RingAndResolve(rc);
            Assert.IsFalse(r.rewindPenalty);
            Assert.AreEqual(57, r.suspicionAdded, "(얕보인 실패 18 + 노출 20) × 1.5");
        }

        [Test]
        public void Devil_RoundsUp()
        {
            BossDef devil = Stage2Content.Devil();
            devil.forfeitAdd = 5;
            RunController rc = S2.Solo(devil);
            S2.ForfeitDeal(rc);
            Assert.AreEqual(8, rc.Suspicion, "5 × 1.5 = 7.5는 올려서 8");
        }

        [Test]
        public void Devil_TagUsedThreeTimesInTheAct_IsSealedToo_UpToThree()
        {
            RunController rc = DevilAfter(PrototypeContent.Moneylender(), (run, deal) =>
            {
                S2.PlaceEmptyBars(run, Magnet);                 // [속 파내기]와 [자성]
                S2.RingAndResolve(run);
            }, devil => S2.FewBars(S2.Lenient(devil), 2));
            Assert.AreEqual(ItemTag.Hollow | ItemTag.Magnetic, rc.memory.sealedTags);
            for (int deal = 0; deal < 3; deal++)
            {
                S2.ToPlacement(rc);
                S2.PlaceWithCloth(rc, null, Ice);               // 천과 그 아래의 얼음
                DealResult r = S2.RingAndResolve(rc);
                if (deal < 2) Assert.AreEqual(ItemTag.None, r.newSealedTags);
                else
                {
                    // 같은 거래에서 둘 다 3회가 됐지만 봉인은 최대 3종이다. 넘친 태그는 검사 강화로 간다
                    Assert.AreEqual(ItemTag.IceHeat, r.newSealedTags);
                    Assert.AreEqual(ItemTag.Conceal, r.newInspectTags);
                }
                rc.ConfirmResult();
                S2.NextWithStock(rc);
            }
            Assert.AreEqual(ItemTag.Hollow | ItemTag.Magnetic | ItemTag.IceHeat, rc.Mods.sealedTags);
            S2.ToPlacement(rc);
            string reason;
            Assert.IsFalse(rc.TryPlace(S2.Give(rc, Ice).uid, 0, 0, false, 1, out reason));
            Assert.IsTrue(rc.TryPlace(S2.Give(rc, Cloth).uid, 0, 0, false, 1, out reason), reason);
            Assert.AreEqual(1, rc.InspectBonusNow, "천은 검사 강화 대상이다");
            Assert.AreEqual(3, BossMemory.CountTags(rc.memory.sealedTags));
        }

        // ───────────── 검사 강화 ─────────────

        [Test]
        public void InspectBonus_NonCounterTagUsedThreeTimes_AddsOneTrace()
        {
            // 고리대금업자의 카운터 태그는 [얼음/열]이다. [은폐/천]을 세 번 쓰면 네 번째부터 흔적 합 +1
            RunController rc = S2.Solo(S2.FewBars(S2.Lenient(PrototypeContent.Moneylender()), 2));
            for (int deal = 0; deal < 3; deal++)
            {
                S2.ToPlacement(rc);
                S2.PlaceWithCloth(rc);
                Assert.AreEqual(0, rc.InspectBonusNow);
                DealResult r = S2.RingAndResolve(rc);
                Assert.AreEqual(deal == 2 ? ItemTag.Conceal : ItemTag.None, r.newInspectTags);
                Assert.IsFalse(r.counterNewlyActive);
                rc.ConfirmResult();
                S2.NextWithStock(rc);
            }
            Assert.AreEqual(ItemTag.Conceal, rc.memory.inspectTags);
            Assert.IsFalse(rc.HeatLampOn);

            S2.ToPlacement(rc);
            S2.Place(rc, S2.GiveBar(rc), "C1");
            S2.Place(rc, S2.GiveBar(rc), "C1");
            Assert.AreEqual(0, rc.InspectBonusNow, "그 태그의 소품이 저울에 없으면 그대로");
            ItemInstance cloth = S2.Give(rc, Cloth);
            cloth.trace = 1;
            S2.Place(rc, cloth, "A1");
            Assert.AreEqual(1, rc.InspectBonusNow);
            Assert.AreEqual(2, rc.TraceSumNow, "흔적 1 + 검사 강화 1");
            DealResult res = S2.RingAndResolve(rc);
            Assert.AreEqual(2, rc.TraceSumAtBell);
            Assert.AreEqual(1, res.inspectBonus);
            Assert.IsTrue(res.knocked, "흔적 합 2: 두드림");
        }
    }
}
