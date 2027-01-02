using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>상태 머신, 판정, 커밋, 정비, 정산 (명세 2장, 1.7).</summary>
    public class RunFlowTests
    {
        const string FakeGold = PrototypeContent.FakeGold, Ice = PrototypeContent.Ice, Magnet = PrototypeContent.Magnet,
            CoinRoll = PrototypeContent.CoinRoll, Lead = PrototypeContent.Lead, Cloth = PrototypeContent.Cloth;

        static RunController NewRun(uint seed = 1, IScaleSolver solver = null)
        {
            var rc = new RunController(PrototypeContent.Items(), PrototypeContent.Moneylender(), PrototypeContent.Rules(), seed, solver);
            rc.StartRun();
            return rc;
        }

        static void TickUntil(RunController rc, Func<bool> done, float maxSec = 200f)
        {
            float t = 0f;
            while (!done())
            {
                rc.Tick(0.05f);
                t += 0.05f;
                Assert.Less(t, maxSec, "상태가 넘어가지 않는다: " + rc.State);
            }
        }

        static void ToPlacement(RunController rc)
        {
            TickUntil(rc, () => rc.State == DealState.Placement);
        }

        static ItemInstance First(RunController rc, string id, int skip = 0, bool filled = false)
        {
            foreach (ItemInstance it in rc.bag.items)
            {
                if (it.data.id != id || it.IsFilled != filled || rc.layout.IsPlaced(it.uid)) continue;
                if (skip-- == 0) return it;
            }
            Assert.Fail("가방에 없다: " + id);
            return null;
        }

        static ItemInstance FilledBar(RunController rc, string coreId)
        {
            foreach (ItemInstance it in rc.bag.items)
                if (it.IsFilled && it.core.data.id == coreId && !rc.layout.IsPlaced(it.uid)) return it;
            Assert.Fail("가방에 없다: " + coreId + " 심 금괴");
            return null;
        }

        static void Place(RunController rc, ItemInstance it, string cell, bool rotated = false, int dir = 1)
        {
            int col, row;
            Bench.Cell(cell, out col, out row);
            string reason;
            Assert.IsTrue(rc.TryPlace(it.uid, col, row, rotated, dir, out reason), cell + ": " + reason);
        }

        static void PlaceR1Reference(RunController rc)
        {
            Place(rc, First(rc, Cloth), "A1");
            Place(rc, First(rc, FakeGold), "C1");
            Place(rc, First(rc, FakeGold), "B3", rotated: true);
            Place(rc, First(rc, Lead), "A1");
            Place(rc, First(rc, Lead), "B1");
        }

        static DealResult RingAndResolve(RunController rc)
        {
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge && rc.Result.committed);
            return rc.Result;
        }

        static void Buy(RunController rc, string id, int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                string reason;
                Assert.IsTrue(rc.TryBuy(id, out reason), id + ": " + reason);
            }
        }

        static void BuyBar(RunController rc, string coreId)
        {
            Buy(rc, FakeGold);
            Buy(rc, coreId);
            Combine(rc, First(rc, FakeGold), First(rc, coreId));
        }

        static void Combine(RunController rc, ItemInstance shell, ItemInstance core)
        {
            string reason;
            Assert.IsTrue(rc.TryCombine(shell.uid, core.uid, out reason), reason);
        }

        // ───────────── 상태 흐름 ─────────────

        [Test]
        public void DealIntro_SkipIgnoredBeforeHalfSecond()
        {
            RunController rc = NewRun();
            Assert.AreEqual(DealState.DealIntro, rc.State);
            rc.Tick(0.3f);
            Assert.IsFalse(rc.SkipIntro(), "0.5초 전 입력은 무시");
            rc.Tick(0.3f);
            Assert.IsTrue(rc.SkipIntro());
            Assert.AreEqual(DealState.Placement, rc.State);

            RunController auto = NewRun();
            auto.Tick(2.6f);
            Assert.AreEqual(DealState.Placement, auto.State, "연출 2.5초 뒤 자동으로 넘어간다");
        }

        [Test]
        public void R1_Reference_ThroughStateMachine()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            PlaceR1Reference(rc);
            Assert.That(rc.PreviewNow.theta30, Is.EqualTo(0f).Within(0.05f));

            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            Assert.AreEqual(DealState.Countdown, rc.State);
            Assert.AreEqual(CountdownPhase.Inspection, rc.Phase);
            Assert.AreEqual(300, rc.bag.cashG, "커밋 전에는 어떤 수치도 바뀌지 않는다");

            TickUntil(rc, () => rc.State == DealState.CollapseJudge && rc.Result.committed);
            DealResult r = rc.Result;
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(300, r.stepsRun);
            Assert.AreEqual(220, r.payoutG);
            Assert.AreEqual(2, r.barsTaken);
            Assert.AreEqual(520, rc.bag.cashG);
            Assert.AreEqual(0, rc.Suspicion);
            Assert.AreEqual(0, rc.bag.BarCount, "올린 금괴는 보스가 가져간다");
            Assert.AreEqual(2, First(rc, Lead).durability, "저울에 올렸던 소품의 내구도 −1");
            Assert.AreEqual(2, First(rc, Cloth).durability);
            Assert.AreEqual(2, First(rc, Ice).durability, "올리지 않은 얼음은 그대로");
            Assert.AreEqual(ItemTag.Conceal, r.tags);

            Assert.IsTrue(rc.ConfirmResult());
            Assert.AreEqual(DealState.Maintenance, rc.State);
            Assert.AreEqual(MaintenanceEvent.BasicShop, rc.CurrentEvent);
        }

        [Test]
        public void Bell_DisabledUntilEnoughVisibleBars()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            string reason;
            Assert.IsFalse(rc.CanRingBell(out reason));
            Place(rc, First(rc, FakeGold), "A1");
            Place(rc, First(rc, FakeGold), "C1");
            Assert.IsTrue(rc.CanRingBell(out reason));
            Place(rc, First(rc, Cloth), "A1");
            Assert.IsFalse(rc.CanRingBell(out reason), "천 아래 금괴는 세지 않는다");
            StringAssert.Contains("1/2", reason);
        }

        [Test]
        public void Forfeit_AddsFive_NoWear()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            PlaceR1Reference(rc);
            Assert.IsTrue(rc.Forfeit());
            TickUntil(rc, () => rc.Result != null && rc.Result.committed);
            Assert.AreEqual(DealOutcome.Forfeit, rc.Result.outcome);
            Assert.AreEqual(5, rc.Suspicion);
            Assert.AreEqual(0, rc.Result.payoutG);
            Assert.AreEqual(3, First(rc, Lead).durability, "내구도 소모 없음");
            Assert.AreEqual(2, rc.bag.BarCount, "금괴는 가방으로 돌아온다");
            Assert.AreEqual(ItemTag.None, rc.memory.lastRoundTags);
        }

        [Test]
        public void Unlevel_AddsTwentyFour_AndExposedItemsAddTwentyEach()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            // 천 없이 납을 그대로 올리고, 한쪽으로 치우치게 둔다
            Place(rc, First(rc, FakeGold), "C1");
            Place(rc, First(rc, FakeGold), "B3", rotated: true);
            Place(rc, First(rc, Lead), "B1");
            Place(rc, First(rc, Lead), "B2");
            DealResult r = RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Unlevel, r.outcome);
            Assert.AreEqual(2, r.exposedCount);
            Assert.AreEqual(24 + 40, r.suspicionAdded);
            Assert.AreEqual(64, rc.Suspicion);
            Assert.AreEqual(300, rc.bag.cashG);
            Assert.AreEqual(2, rc.bag.BarCount, "실패면 금괴는 가방으로 돌아온다");
            Assert.AreEqual(2, First(rc, FakeGold).durability, "실패도 내구도를 깎는다");
        }

        [Test]
        public void Collapse_StopsEarly_AndFails()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            Place(rc, First(rc, FakeGold), "A1");
            Place(rc, First(rc, FakeGold), "A3", rotated: true);
            DealResult r = RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Collapse, r.outcome);
            Assert.Less(r.stepsRun, 300);
            Assert.GreaterOrEqual(Math.Abs(r.finalDeg), 10f);
            Assert.AreEqual(24, rc.Suspicion);
        }

        [Test]
        public void Countdown_MaxFiveStepsPerFrame_AndPauseKeepsState()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            PlaceR1Reference(rc);
            string reason;
            rc.RingBell(out reason);
            rc.Tick(0.8f);                      // 보스 검사 0.8초
            Assert.AreEqual(CountdownPhase.Running, rc.Phase);
            rc.Tick(1.0f);                      // 프레임 드랍: 1초가 한 번에 와도 5스텝만
            Assert.AreEqual(5, rc.StepIndex);
            rc.Tick(0f);                        // 남은 시간은 다음 프레임으로 넘긴다
            Assert.AreEqual(10, rc.StepIndex);
            // 일시정지: Tick을 부르지 않으면 아무것도 진행되지 않는다
            Assert.AreEqual(DealState.Countdown, rc.State);
        }

        [Test]
        public void Countdown_At60Fps_TakesThreeSecondsOfSteps()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            PlaceR1Reference(rc);
            string reason;
            rc.RingBell(out reason);
            float elapsed = 0f;
            while (rc.State == DealState.Countdown)
            {
                rc.Tick(1f / 60f);
                elapsed += 1f / 60f;
                Assert.Less(elapsed, 10f);
            }
            // 보스 검사 0.8초 + 300스텝 3.0초
            Assert.That(elapsed, Is.EqualTo(3.8f).Within(0.06f));
            Assert.AreEqual(300, rc.Result.stepsRun);
        }

        // ───────────── 되감기 ─────────────

        [Test]
        public void Rewind_DuringCountdown_ReturnsToPlacement_Once()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            PlaceR1Reference(rc);
            PlacedItem[] before = rc.layout.Snapshot();
            string reason;
            rc.RingBell(out reason);
            TickUntil(rc, () => rc.StepIndex >= 150);
            Assert.IsTrue(rc.CanRewind);
            rc.RequestRewind();
            rc.Tick(0.016f);
            Assert.AreEqual(CountdownPhase.RewindPlayback, rc.Phase);
            TickUntil(rc, () => rc.State == DealState.Placement, 2f);
            Assert.AreEqual(0, rc.RewindLeft);
            Assert.AreEqual(before.Length, rc.layout.placed.Count, "배치가 그대로 복원된다");
            Assert.AreEqual(300, rc.bag.cashG);
            Assert.AreEqual(0, rc.Suspicion);
            Assert.AreEqual(2, First(rc, Ice).durability, "얼음 내구도 2 그대로");
            Assert.IsNull(rc.Result);

            // 두 번째 되감기는 받지 않는다
            rc.RingBell(out reason);
            TickUntil(rc, () => rc.StepIndex >= 50);
            Assert.IsFalse(rc.CanRewind);
            rc.RequestRewind();
            rc.Tick(0.016f);
            Assert.AreEqual(CountdownPhase.Running, rc.Phase);
        }

        [Test]
        public void Rewind_AfterFailure_WithinTwoSeconds_ButNotAfterSuccessOrCommit()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            Place(rc, First(rc, FakeGold), "A1");
            Place(rc, First(rc, FakeGold), "A3", rotated: true);
            string reason;
            rc.RingBell(out reason);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.IsFalse(rc.Result.committed, "되감기 창 2초 동안은 커밋하지 않는다");
            rc.Tick(1.9f);
            Assert.IsFalse(rc.Result.committed);
            Assert.IsTrue(rc.CanRewind);
            rc.RequestRewind();
            rc.Tick(0.2f);                      // 되감기와 자동 커밋이 같은 프레임이면 되감기가 우선
            TickUntil(rc, () => rc.State == DealState.Placement, 2f);
            Assert.AreEqual(0, rc.Suspicion, "커밋 전 되감기는 부작용이 없다");
            Assert.AreEqual(2, rc.layout.placed.Count);
            foreach (ItemInstance it in rc.bag.items) Assert.AreEqual(it.data.maxDurability, it.durability);

            // 다시 실패하면 이번에는 되감기가 없어 붕괴 연출 뒤 바로 커밋
            rc.RingBell(out reason);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.IsFalse(rc.CanRewind);
            TickUntil(rc, () => rc.Result.committed, 3f);
            Assert.AreEqual(24, rc.Suspicion);
            rc.RequestRewind();
            rc.Tick(0.016f);
            Assert.AreEqual(DealState.CollapseJudge, rc.State, "커밋 뒤에는 되감기를 받지 않는다");

            RunController ok = NewRun();
            ToPlacement(ok);
            PlaceR1Reference(ok);
            ok.RingBell(out reason);
            TickUntil(ok, () => ok.State == DealState.CollapseJudge);
            Assert.IsFalse(ok.CanRewind, "성사 뒤에는 쓸 수 없다");
        }

        [Test]
        public void RampageRolls_AreRolledAtDealIntro_AndSurviveRewind()
        {
            RunController a = NewRun(77), b = NewRun(77), c = NewRun(78);
            Assert.AreEqual(a.Rolls.Length, b.Rolls.Length);
            for (int i = 0; i < a.Rolls.Length; i++) Assert.AreEqual(a.Rolls[i].flipped, b.Rolls[i].flipped);
            Assert.AreEqual(a.bag.items.Count, a.Rolls.Length);
            Assert.AreEqual(a.Rolls.Length, c.Rolls.Length);

            ToPlacement(a);
            PlaceR1Reference(a);
            RampageRoll[] rolls = a.Rolls;
            string reason;
            a.RingBell(out reason);
            TickUntil(a, () => a.StepIndex >= 20);
            a.RequestRewind();
            TickUntil(a, () => a.State == DealState.Placement, 2f);
            Assert.AreSame(rolls, a.Rolls, "폭주 결과는 다시 굴리지 않는다");
        }

        // ───────────── 흔적, 파손, 학습 ─────────────

        [Test]
        public void Trace_TwoOrThree_Knocks()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            First(rc, Lead).trace = 1;
            First(rc, Cloth).trace = 1;
            PlaceR1Reference(rc);
            DealResult r = RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.IsTrue(r.knocked);
            Assert.AreEqual(25, rc.Suspicion);
        }

        [Test]
        public void Trace_Four_StripsCloth_AndExposesHiddenItems()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            First(rc, Lead).trace = 2;
            First(rc, Cloth).trace = 2;
            PlaceR1Reference(rc);
            DealResult r = RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome, "3초는 진행한다");
            Assert.IsTrue(r.clothStripped);
            Assert.IsFalse(r.knocked);
            Assert.AreEqual(2, r.exposedCount, "가려졌던 납 두 개가 노출");
            Assert.AreEqual(40, rc.Suspicion);
        }

        [Test]
        public void Trace_FiveOrMore_VoidsDealWithoutCountdown()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            First(rc, Lead).trace = 3;
            First(rc, Cloth).trace = 2;
            PlaceR1Reference(rc);
            string reason;
            rc.RingBell(out reason);
            TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.AreEqual(DealOutcome.Voided, rc.Result.outcome);
            Assert.AreEqual(0, rc.Result.stepsRun, "3초를 진행하지 않는다");
            TickUntil(rc, () => rc.Result.committed);
            Assert.AreEqual(24, rc.Suspicion);
            Assert.AreEqual(0, rc.Result.payoutG);
            Assert.AreEqual(3, First(rc, Lead).durability, "내구도 소모 없음");
            Assert.AreEqual(ItemTag.Conceal, rc.Result.tags, "보스는 저울을 봤다");
        }

        [Test]
        public void BrokenItem_IsRemoved_AndAddsForty_EvenOnSuccess()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            First(rc, Lead).durability = 1;
            PlaceR1Reference(rc);
            DealResult r = RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(220, r.payoutG, "지급한 뒤 파손 의심을 더한다");
            Assert.AreEqual(1, r.brokenCount);
            Assert.AreEqual(40, rc.Suspicion);
            int leads = 0;
            foreach (ItemInstance it in rc.bag.items) if (it.data.id == Lead) leads++;
            Assert.AreEqual(1, leads);
        }

        [Test]
        public void Suspicion_OneHundred_EndsRun_ButKeepsPayout()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            First(rc, Lead, 0).durability = 1;
            First(rc, Lead, 1).durability = 1;
            First(rc, Cloth).durability = 1;
            PlaceR1Reference(rc);
            DealResult r = RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(3, r.brokenCount);
            Assert.AreEqual(100, rc.Suspicion, "120이 아니라 100에서 멈춘다");
            Assert.IsTrue(r.busted);
            Assert.AreEqual(520, rc.bag.cashG, "지급은 유지한다");
            rc.ConfirmResult();
            Assert.AreEqual(DealState.RunOver, rc.State);
        }

        [Test]
        public void Lv1_SameTagTwoDealsInARow_AddsFive()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            PlaceR1Reference(rc);
            RingAndResolve(rc);
            rc.ConfirmResult();
            Buy(rc, FakeGold, 3);
            S2.NextWithStock(rc);
            ToPlacement(rc);
            // R2: 천을 다시 쓴다. 결과와 상관없이 [은폐/천] 2거래 연속
            Place(rc, First(rc, Cloth), "A1");
            Place(rc, First(rc, FakeGold), "C1");
            Place(rc, First(rc, FakeGold), "C1");
            Place(rc, First(rc, FakeGold), "B3", rotated: true);
            Place(rc, First(rc, Lead), "B1");
            Place(rc, First(rc, Lead), "B2");
            Place(rc, First(rc, Ice), "A1");
            DealResult r = RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome, "명세 R2 기준 해");
            Assert.IsTrue(r.lv1);
            Assert.AreEqual(5, rc.Suspicion);
            Assert.AreEqual(730, rc.bag.cashG);
            rc.ConfirmResult();
            Assert.AreEqual(MaintenanceEvent.FenceHalfPrice, rc.CurrentEvent);
            // 2단계 명세 3.4: 장물아비는 진열 6칸 중 3칸만 반값(올림)이고, 기본 상점은 정가다
            Assert.AreEqual(25, rc.PriceOf(rc.FindDef(Ice)));
            Assert.AreEqual(6, rc.fenceSlots.Count);
            int discounted = 0;
            foreach (FenceSlot slot in rc.fenceSlots)
            {
                if (!slot.discounted) { Assert.AreEqual(slot.def.priceG, slot.priceG); continue; }
                discounted++;
                Assert.AreEqual((slot.def.priceG + 1) / 2, slot.priceG, slot.def.id + ": 반값 올림");
            }
            Assert.AreEqual(3, discounted);
        }

        [Test]
        public void Lv2_IceInThreeDeals_TurnsOnHeatLampFromNextDeal()
        {
            RunController rc = NewRun();
            for (int deal = 0; deal < 3; deal++)
            {
                ToPlacement(rc);
                Assert.IsFalse(rc.HeatLampOn, "거래 " + (deal + 1));
                // 새 금괴를 요구 수량만큼 주고 하나는 얼음 심으로 한다. 한쪽에 몰아 일부러 실패한다.
                int need = rc.Round.requiredBars;
                string[] cells = { "C1", "B1", "A1", "C1", "B1" };
                for (int i = 0; i < need; i++)
                {
                    ItemInstance bar = rc.bag.Add(rc.FindDef(FakeGold));
                    if (i == 0)
                    {
                        ItemInstance core = rc.bag.Add(rc.FindDef(Ice));
                        Assert.IsTrue(bar.TryInsertCore(core));
                        rc.bag.Remove(core.uid);
                    }
                    Place(rc, bar, cells[i]);
                }
                string reason;
                Assert.IsTrue(rc.RingBell(out reason), reason);
                rc.RequestRewind();                 // 되감기는 학습에 영향이 없다
                TickUntil(rc, () => rc.State == DealState.Placement, 3f);
                Assert.IsTrue(rc.RingBell(out reason), reason);
                TickUntil(rc, () => rc.State == DealState.CollapseJudge);
                Assert.AreNotEqual(DealOutcome.Success, rc.Result.outcome);
                rc.ConfirmResult();
                Assert.AreEqual(deal + 1, rc.memory.usesInAct[BossMemory.BitIndex(ItemTag.IceHeat)]);
                Assert.AreEqual(DealState.Maintenance, rc.State, "의심 " + rc.Suspicion);
                if (deal == 2)
                {
                    Assert.AreEqual(MaintenanceEvent.Intel, rc.CurrentEvent);
                    Assert.IsTrue(rc.Result.counterNewlyActive);
                    Assert.IsNull(rc.Intel, "첩보는 사야 보인다");
                    Assert.IsFalse(rc.TryBuyIntel(out reason), "가진 돈으로는 60G를 못 낸다");
                    rc.bag.cashG += 60;
                    Assert.IsTrue(rc.TryBuyIntel(out reason), reason);
                    Assert.IsTrue(rc.Intel.heatLamp, "첩보: R4에 백열등");
                    Assert.AreEqual(5, rc.Intel.nextRound.requiredBars);
                }
                S2.NextWithStock(rc);
            }
            Assert.AreEqual(82, rc.Suspicion, "실패 24 × 3, 이어 쓴 수 5 × 2: 한 번 들킨 것으로는 얕보지 않는다");
            Assert.IsTrue(rc.HeatLampOn, "3회째 사용한 거래의 다음 거래부터");
            Assert.That(rc.MeltRateMul, Is.EqualTo(3f));
            Assert.That(rc.PreviewNow.theta0, Is.Not.NaN);
        }

        // ───────────── 정비 ─────────────

        [Test]
        public void Shop_RefusesWhenNoSlotNoCashOrTooHeavy()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            PlaceR1Reference(rc);
            RingAndResolve(rc);
            rc.ConfirmResult();
            // 가방: 납 2, 천 1, 얼음 1 + 현금 520G (2칸) = 6칸
            Assert.AreEqual(6, rc.bag.SlotsUsed(rc.rules));
            Buy(rc, Ice);                                   // 495G: 현금이 1칸으로 줄어 6칸 그대로
            Assert.AreEqual(6, rc.bag.SlotsUsed(rc.rules), "결제 직후 현금 자루 칸 수를 다시 계산한다");
            Buy(rc, Ice, 3);
            Assert.AreEqual(9, rc.bag.SlotsUsed(rc.rules));
            string reason;
            Assert.IsFalse(rc.TryBuy(Ice, out reason));
            Assert.AreEqual("빈칸 없음", reason);

            rc.rules.tabPercent = 0;        // 외상 없이 본다. 외상은 MercyTests가 본다
            rc.bag.cashG = 10;
            Assert.IsFalse(rc.CanBuy(Ice, out reason));
            Assert.AreEqual("현금 부족", reason);

            ItemInstance worn = First(rc, Lead);
            Assert.IsFalse(rc.TryRepair(First(rc, Ice, 1).uid, out reason), "내구도가 최대인 소품은 수리할 수 없다");
            rc.bag.cashG = 30;
            Assert.IsTrue(rc.TryRepair(worn.uid, out reason), reason);
            Assert.AreEqual(6, rc.bag.cashG);
            Assert.AreEqual(3, worn.durability);
            Assert.AreEqual(1, worn.trace);
        }

        [Test]
        public void Maintenance_TimerEndsAfterSixtySeconds_AndOverflowCashIsDiscarded()
        {
            RunController rc = NewRun();
            ToPlacement(rc);
            PlaceR1Reference(rc);
            RingAndResolve(rc);
            rc.ConfirmResult();
            Assert.That(rc.MaintenanceTimeLeft, Is.EqualTo(60f).Within(0.01f));
            // 다음 주문 3개를 준비하고 나머지 한 칸을 소품으로 채워 4칸에 현금 6칸이 넘치게 한다.
            rc.bag.items.Clear();
            for (int i = 0; i < 3; i++) S2.GiveBar(rc);
            S2.Give(rc, Lead);
            rc.bag.cashG = 3000;
            Assert.IsTrue(rc.bag.Overflowing(rc.rules));
            rc.Tick(59f);
            Assert.AreEqual(DealState.Maintenance, rc.State);
            rc.Tick(1.1f);
            Assert.AreEqual(DealState.DealIntro, rc.State);
            Assert.AreEqual(1, rc.RoundIndex);
            Assert.AreEqual(2500, rc.bag.cashG);
            Assert.AreEqual(500, rc.CashDiscardedG);
            Assert.IsFalse(rc.BarShortageWarning);
        }

        [Test]
        public void ShakyHand_FiveSecondLimit_ForcesCountdownOrBarShortage()
        {
            RunController rc = NewRun();
            rc.debugShakyHand = true;
            ToPlacement(rc);
            rc.Tick(5.1f);
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            Assert.AreEqual(DealOutcome.BarShortage, rc.Result.outcome, "3초 없이 수량 미달 실패");
            TickUntil(rc, () => rc.Result.committed);
            Assert.AreEqual(24, rc.Suspicion);
            Assert.AreEqual(3, First(rc, Lead).durability);

            RunController forced = NewRun();
            forced.debugShakyHand = true;
            ToPlacement(forced);
            PlaceR1Reference(forced);
            forced.Tick(5.1f);
            Assert.AreEqual(DealState.Countdown, forced.State, "수량이 맞으면 강제로 3초에 들어간다");
        }

        sealed class NanSolver : IScaleSolver
        {
            public float ThetaDeg { get { return float.NaN; } }
            public void Begin(ScaleModel model, float rustyInertiaMul) { }
            public float Step(int step) { return step < 40 ? 0f : float.NaN; }
        }

        [Test]
        public void NanFromSolver_FallsBackToAnalyticIntegrator()
        {
            RunController rc = NewRun(1, new NanSolver());
            string message = null;
            rc.Log += m => { if (message == null) message = m; };
            ToPlacement(rc);
            PlaceR1Reference(rc);
            DealResult r = RingAndResolve(rc);
            Assert.IsTrue(r.usedFallbackSolver);
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(300, r.stepsRun);
            StringAssert.Contains("NaN", message);
        }

        // ───────────── 네 거래 한 판 ─────────────

        [Test]
        public void FullAct_FourDeals_ThenSettlement()
        {
            RunController rc = NewRun(2026);

            // R1: 명세 기준 해 (시작 지급품만으로)
            ToPlacement(rc);
            PlaceR1Reference(rc);
            Assert.AreEqual(DealOutcome.Success, RingAndResolve(rc).outcome);
            rc.ConfirmResult();
            Assert.AreEqual(520, rc.bag.cashG);

            // 정비 1 (기본 상점): 금괴 틀 3
            Buy(rc, FakeGold, 3);
            Assert.AreEqual(400, rc.bag.cashG);
            rc.NextDeal();

            // R2: 명세 기준 해
            ToPlacement(rc);
            Place(rc, First(rc, Cloth), "A1");
            Place(rc, First(rc, FakeGold), "C1");
            Place(rc, First(rc, FakeGold), "C1");
            Place(rc, First(rc, FakeGold), "B3", rotated: true);
            Place(rc, First(rc, Lead), "B1");
            Place(rc, First(rc, Lead), "B2");
            Place(rc, First(rc, Ice), "A1");
            Assert.AreEqual(DealOutcome.Success, RingAndResolve(rc).outcome);
            rc.ConfirmResult();
            Assert.AreEqual(730, rc.bag.cashG);
            Assert.AreEqual(5, rc.Suspicion, "천 2거래 연속");

            // 정비 2 (장물아비): 닳은 납 2개를 속으로 쓰고, 납 심 금괴 4개를 만든다.
            // 2단계부터 반값은 진열 3칸뿐이라, 이 판은 기본 상점의 정가로만 산다
            Assert.AreEqual(MaintenanceEvent.FenceHalfPrice, rc.CurrentEvent);
            Buy(rc, FakeGold);
            Combine(rc, First(rc, FakeGold), First(rc, Lead));
            Buy(rc, FakeGold);
            Combine(rc, First(rc, FakeGold), First(rc, Lead));
            BuyBar(rc, Lead);
            BuyBar(rc, Lead);
            Assert.AreEqual(730 - 4 * 40 - 2 * 60, rc.bag.cashG);
            Assert.LessOrEqual(rc.bag.SlotsUsed(rc.rules), 9);
            rc.NextDeal();

            // R3: 납 심 금괴 C열 2층 + A–B 가로 2층 = 0.72 + 0.54 = 1.260 kg·m
            ToPlacement(rc);
            Place(rc, FilledBar(rc, Lead), "C1");
            Place(rc, FilledBar(rc, Lead), "C1");
            Place(rc, FilledBar(rc, Lead), "A3", rotated: true);
            Place(rc, FilledBar(rc, Lead), "A3", rotated: true);
            Assert.That(rc.PreviewNow.playerTorque0, Is.EqualTo(1.260f).Within(1e-4f));
            DealResult r3 = RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r3.outcome);
            Assert.AreEqual(ItemTag.Hollow, r3.tags);
            Assert.IsFalse(r3.lv1);
            rc.ConfirmResult();
            Assert.AreEqual(890, rc.bag.cashG);

            // 정비 3 (첩보): 닳은 얼음을 수리해 속으로 쓰고, 납 심 금괴 4개를 더 만든다
            Assert.AreEqual(MaintenanceEvent.Intel, rc.CurrentEvent);
            Assert.IsTrue(rc.IntelOffered);
            Assert.AreEqual(60, rc.IntelPriceG, "첩보는 60G × 액트 번호. 이 판에서는 사지 않는다");
            string reason;
            ItemInstance oldIce = First(rc, Ice);
            Assert.AreEqual(1, oldIce.durability);
            Assert.IsTrue(rc.TryRepair(oldIce.uid, out reason), reason);
            Buy(rc, FakeGold);
            Combine(rc, First(rc, FakeGold), oldIce);
            for (int i = 0; i < 4; i++)
            {
                BuyBar(rc, Lead);
                Assert.LessOrEqual(rc.bag.SlotsUsed(rc.rules), 9);
            }
            Assert.AreEqual(890 - 10 - 40 - 400, rc.bag.cashG);
            rc.NextDeal();

            // R4: 얼음 심 금괴 A열, 납 심 금괴 B열 2층과 C열 2층. 1.560 → 1.534 kg·m
            ToPlacement(rc);
            Assert.IsFalse(rc.HeatLampOn);
            Place(rc, FilledBar(rc, Ice), "A1");
            Place(rc, FilledBar(rc, Lead), "B1");
            Place(rc, FilledBar(rc, Lead), "B1");
            Place(rc, FilledBar(rc, Lead), "C1");
            Place(rc, FilledBar(rc, Lead), "C1");
            DealResult r4 = RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r4.outcome);
            Assert.IsFalse(r4.knocked, "흔적 합 1");
            Assert.IsTrue(r4.lv1, "[속 파내기] 2거래 연속");
            Assert.AreEqual(10, rc.Suspicion);
            Assert.AreEqual(990, rc.bag.cashG);
            rc.ConfirmResult();

            // 액트 정산: 1,000G × 1.35 = 1,350G, 의무 상환 338G, 잔여 빚 1,012G
            Assert.AreEqual(DealState.ActSettlement, rc.State);
            SettlementResult s = rc.Settlement;
            Assert.AreEqual(1350, s.debtWithInterestG);
            Assert.AreEqual(338, s.mandatoryG);
            Assert.IsTrue(s.paid);
            Assert.AreEqual(1012, s.remainingDebtG);
            Assert.AreEqual(652, s.cashAfterG);
            Assert.IsNull(s.curse);
        }

        [Test]
        public void Settlement_Unpaid_ShowsRustyAxisCurse()
        {
            RunController rc = NewRun();
            rc.bag.items.Clear();     // 다음 주문만 갖추고 현금 300G는 정산까지 보존한다.
            for (int deal = 0; deal < 4; deal++)
            {
                ToPlacement(rc);
                rc.Forfeit();
                rc.ConfirmResult();
                if (deal < 3) S2.NextWithStock(rc);
            }
            Assert.AreEqual(DealState.ActSettlement, rc.State);
            Assert.AreEqual(20, rc.Suspicion);
            Assert.IsFalse(rc.Settlement.paid, "현금 300G로는 338G를 못 낸다");
            Assert.AreEqual(1350, rc.Settlement.remainingDebtG);
            Assert.AreEqual(1, rc.Settlement.overdueCount);
            Assert.AreEqual("[녹슨 축]", rc.Settlement.curse);
            Assert.AreEqual(300, rc.bag.cashG);
        }
    }
}
