using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>2단계 소품이 거래 규칙에 물리는 자리: 상점, 속 파내기, 광택제, 시각 설정, 밀수품 (2단계 명세 1.2, 1.3).</summary>
    public class Stage2ItemFlowTests
    {
        static RunController Act1() { return S2.Full(PrototypeContent.Moneylender()); }

        static RunController InMaintenance(uint seed = 1)
        {
            RunController rc = S2.Full(PrototypeContent.Moneylender(), seed);
            S2.ToMaintenance(rc);
            return rc;
        }

        // ───── 상점 ─────

        [Test]
        public void Shop_SellsContrabandOnlyAtTheFence_FromItsFirstAct_WithoutDiscount()
        {
            RunController rc = S2.FullCampaign();
            rc.bag.items.Clear();
            S2.ToMaintenance(rc);                                   // R1 뒤: 기본 상점
            rc.bag.cashG = 900;
            string reason;
            Assert.IsFalse(rc.FenceOpen);
            Assert.IsFalse(rc.CanBuy(Stage2Items.Gunpowder, out reason));
            Assert.AreEqual(40, rc.PriceOf(rc.FindDef(Stage2Items.DryIce)));
            Assert.IsTrue(rc.CanBuy(Stage2Items.DryIce, out reason), reason);

            Assert.IsTrue(rc.NextDeal());
            S2.ToMaintenance(rc);                                   // R2 뒤: 장물아비, 아직 액트 1
            Assert.IsTrue(rc.FenceOpen);
            Assert.AreEqual(20, rc.PriceOf(rc.FindDef(Stage2Items.DryIce)), "일반 소품은 반값");
            Assert.IsFalse(rc.IsOnSale(rc.FindDef(Stage2Items.Gunpowder)), "화약은 액트 2부터");

            Assert.IsTrue(rc.NextDeal());
            S2.ForfeitToSettlement(rc, 2000);
            Assert.IsTrue(rc.ContinueAfterSettlement());            // 정산 뒤 장물아비: 다음 액트의 진열
            Assert.IsTrue(rc.FenceOpen);
            Assert.IsTrue(rc.IsOnSale(rc.FindDef(Stage2Items.Gunpowder)));
            Assert.IsTrue(rc.IsOnSale(rc.FindDef(Stage2Items.Ghost)));
            Assert.IsFalse(rc.IsOnSale(rc.FindDef(Stage2Items.MilitaryMagnet)), "액트 3부터");
            Assert.IsFalse(rc.IsOnSale(rc.FindDef(Stage2Items.LeadShot)), "액트 4부터");
            Assert.IsFalse(rc.IsOnSale(rc.FindDef(Stage2Items.C4)), "3회차에서만 풀린다");
            Assert.AreEqual(120, rc.PriceOf(rc.FindDef(Stage2Items.Gunpowder)), "밀수품은 할인하지 않는다");
            int cash = rc.bag.cashG;
            Assert.IsTrue(rc.TryBuy(Stage2Items.Gunpowder, out reason), reason);
            Assert.AreEqual(cash - 120, rc.bag.cashG);
        }

        [Test]
        public void Contraband_CannotBeRepaired()
        {
            RunController rc = InMaintenance();
            rc.bag.cashG = 500;
            ItemInstance powder = S2.Give(rc, Stage2Items.Gunpowder);
            powder.durability = 1;
            string reason;
            Assert.IsFalse(rc.CanRepair(powder.uid, out reason));
            StringAssert.Contains("밀수품", reason);

            // 밀수품을 속에 넣은 금괴도 마찬가지다
            ItemInstance bar = S2.GiveBar(rc, Stage2Items.Acid);
            bar.core.durability = 1;
            Assert.IsFalse(rc.CanRepair(bar.uid, out reason));
        }

        // ───── 속 파내기 ─────

        [Test]
        public void Hollow_NeedsADrill_AndTurnsLeadIntoAShell()
        {
            RunController rc = InMaintenance();
            ItemInstance lead = S2.Give(rc, S2.Lead);
            string reason;
            Assert.IsFalse(rc.CanHollow(lead.uid, out reason));
            StringAssert.Contains("드릴", reason);

            ItemInstance drill = S2.Give(rc, Stage2Items.Drill);
            Assert.IsTrue(rc.TryHollow(lead.uid, out reason), reason);
            Assert.IsTrue(lead.hollowed);
            Assert.AreEqual(0.36f, lead.OwnMassKg, 1e-4f, "무게 × 0.6");
            Assert.AreEqual(1, lead.Slots);
            Assert.AreEqual(1, lead.trace);
            Assert.AreEqual(ItemTag.Hollow, lead.Tags);
            Assert.AreEqual(2, drill.durability);
            Assert.IsFalse(rc.CanHollow(lead.uid, out reason), "한 번만 판다");

            // 판 자리에 속을 채운다
            ItemInstance ice = S2.Give(rc, S2.Ice);
            Assert.IsTrue(rc.TryCombine(lead.uid, ice.uid, out reason), reason);
            Assert.AreEqual(0.96f, lead.BagMassKg, 1e-4f);
            Assert.AreEqual(ItemTag.Hollow | ItemTag.IceHeat, lead.Tags);
            Assert.IsNull(rc.bag.Find(ice.uid), "속 아이템은 가방 칸에서 빠진다");
        }

        [Test]
        public void Hollow_OnlySolidItems()
        {
            RunController rc = InMaintenance();
            S2.Give(rc, Stage2Items.Drill);
            S2.Give(rc, Stage2Items.Drill);
            string reason;
            foreach (string id in new[] { S2.Lead, Stage2Items.LeadShot, Stage2Items.HotIron, Stage2Items.IronPlate })
                Assert.IsTrue(rc.TryHollow(S2.Give(rc, id).uid, out reason), id + ": " + reason);
            foreach (string id in new[] { S2.Ice, S2.Magnet, S2.Rat, S2.FakeGold, Stage2Items.Sponge, Stage2Items.Ghost })
                Assert.IsFalse(rc.CanHollow(S2.Give(rc, id).uid, out reason), id);
        }

        [Test]
        public void Hollow_WornDrillLeavesTwoTraces_ThenBreaks()
        {
            RunController rc = InMaintenance();
            ItemInstance drill = S2.Give(rc, Stage2Items.Drill);
            drill.durability = 1;
            ItemInstance shot = S2.Give(rc, Stage2Items.LeadShot);
            string reason;
            Assert.IsTrue(rc.TryHollow(shot.uid, out reason), reason);
            Assert.AreEqual(2, shot.trace, "폭주한 드릴은 흔적 +2");
            Assert.AreEqual(1.80f, shot.OwnMassKg, 1e-4f);
            Assert.IsNull(rc.bag.Find(drill.uid), "내구도 0이 된 드릴은 부서진다");
            Assert.IsFalse(rc.CanHollow(S2.Give(rc, S2.Lead).uid, out reason));
        }

        [Test]
        public void Hollowed_ItemCannotBecomeACore()
        {
            RunController rc = InMaintenance();
            S2.Give(rc, Stage2Items.Drill);
            ItemInstance lead = S2.Give(rc, S2.Lead);
            ItemInstance bar = S2.Give(rc, S2.FakeGold);
            string reason;
            Assert.IsTrue(rc.TryHollow(lead.uid, out reason), reason);
            Assert.IsFalse(rc.TryCombine(bar.uid, lead.uid, out reason), "속을 판 소품은 틀이다");
        }

        [Test]
        public void Combine_BigGoldTakesTwoCores()
        {
            RunController rc = InMaintenance();
            ItemInstance big = S2.Give(rc, Stage2Items.BigGold);
            string reason;
            Assert.IsTrue(rc.TryCombine(big.uid, S2.Give(rc, S2.Lead).uid, out reason), reason);
            Assert.IsTrue(rc.TryCombine(big.uid, S2.Give(rc, S2.Ice).uid, out reason), reason);
            Assert.IsFalse(rc.TryCombine(big.uid, S2.Give(rc, S2.Lead).uid, out reason));
            Assert.AreEqual(ItemTag.Hollow | ItemTag.IceHeat, big.Tags);
            Assert.AreEqual(1.90f, big.BagMassKg, 1e-4f);
            Assert.AreEqual("납·얼음 심 대형 금괴", big.DisplayName);
        }

        // ───── 광택제 ─────

        [Test]
        public void Polish_RemovesOneTrace_OncePerItem()
        {
            RunController rc = InMaintenance();
            ItemInstance lead = S2.Give(rc, S2.Lead);
            ItemInstance polish = S2.Give(rc, Stage2Items.Polish);
            string reason;
            bool worked;
            Assert.IsFalse(rc.CanPolish(lead.uid, out reason), "지울 흔적이 없다");
            lead.trace = 2;
            Assert.IsTrue(rc.TryPolish(lead.uid, out worked, out reason), reason);
            Assert.IsTrue(worked);
            Assert.AreEqual(1, lead.trace);
            Assert.AreEqual(1, polish.durability);
            Assert.IsFalse(rc.CanPolish(lead.uid, out reason), "소품당 1회");
        }

        [Test]
        public void Polish_Worn_FailsAboutHalfTheTime_AndStillSpendsTheUse()
        {
            int failed = 0;
            for (uint seed = 1; seed <= 40; seed++)
            {
                RunController rc = InMaintenance(seed);
                ItemInstance lead = S2.Give(rc, S2.Lead);
                lead.trace = 1;
                ItemInstance polish = S2.Give(rc, Stage2Items.Polish);
                polish.durability = 1;
                string reason;
                bool worked;
                Assert.IsTrue(rc.TryPolish(lead.uid, out worked, out reason), reason);
                Assert.AreEqual(worked ? 0 : 1, lead.trace);
                Assert.IsTrue(lead.polished, "헛일이어도 그 소품에는 다시 못 쓴다");
                Assert.IsNull(rc.bag.Find(polish.uid), "다 쓴 광택제는 사라진다");
                if (!worked) failed++;
            }
            Assert.That(failed, Is.InRange(10, 30), "50% 확률");
        }

        // ───── 시각 설정 ─────

        [Test]
        public void Timer_GunpowderSnapsToHalfSeconds_WithinRange()
        {
            RunController rc = Act1();
            S2.ToPlacement(rc);
            ItemInstance powder = S2.Give(rc, Stage2Items.Gunpowder);
            string reason;
            Assert.AreEqual(2.0f, powder.Timer, 1e-5f, "기본값");
            Assert.IsTrue(rc.TrySetTimer(powder.uid, 0, 1.3f, 0f, out reason), reason);
            Assert.AreEqual(1.5f, powder.Timer, 1e-5f);
            Assert.IsFalse(rc.TrySetTimer(powder.uid, 0, 3.0f, 0f, out reason));
            Assert.IsFalse(rc.TrySetTimer(powder.uid, 0, 0f, 0f, out reason));
            Assert.IsFalse(rc.TrySetTimer(S2.Give(rc, S2.Lead).uid, 0, 1f, 0f, out reason), "시각이 없는 소품");
        }

        [Test]
        public void Timer_ElectromagnetNeedsOffAfterOn_AndWorksInsideABar()
        {
            RunController rc = Act1();
            S2.ToPlacement(rc);
            ItemInstance bar = S2.GiveBar(rc, Stage2Items.Electromagnet);
            string reason;
            Assert.IsTrue(rc.TrySetTimer(bar.uid, 1, 1.0f, 2.0f, out reason), reason);
            Assert.AreEqual(1.0f, bar.core.Timer, 1e-5f);
            Assert.AreEqual(2.0f, bar.core.Timer2, 1e-5f);
            Assert.IsFalse(rc.TrySetTimer(bar.uid, 1, 2.0f, 2.0f, out reason));
            Assert.IsFalse(rc.TrySetTimer(bar.uid, 1, 1.0f, 3.5f, out reason));
            Assert.IsFalse(rc.TrySetTimer(bar.uid, 0, 1.0f, 2.0f, out reason), "틀 자체에는 시각이 없다");
        }

        [Test]
        public void Timer_CannotChangeAfterTheBell()
        {
            RunController rc = S2.Full(S2.FewBars(PrototypeContent.Moneylender(), 1));
            S2.ToPlacement(rc);
            ItemInstance powder = S2.Give(rc, Stage2Items.Gunpowder);
            S2.Place(rc, S2.GiveBar(rc), "C1");
            S2.Place(rc, powder, "A1");
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            Assert.IsFalse(rc.TrySetTimer(powder.uid, 0, 1.0f, 0f, out reason));
        }

        [Test]
        public void Timer_ChangesThePreviewDuringPlacement()
        {
            RunController rc = Act1();
            S2.ToPlacement(rc);
            ItemInstance em = S2.Give(rc, Stage2Items.Electromagnet);
            S2.Place(rc, em, "B1");
            float always = rc.PreviewNow.theta15;
            string reason;
            Assert.IsTrue(rc.TrySetTimer(em.uid, 0, 2.0f, 3.0f, out reason), reason);
            Assert.AreNotEqual(always, rc.PreviewNow.theta15, "1.5초에는 꺼져 있다");
        }

        // ───── 밀수품과 노출 ─────

        [Test]
        public void ExposedContraband_AddsForty_HiddenInABarAddsNothing()
        {
            BossDef boss = S2.FewBars(PrototypeContent.Moneylender(), 1);
            boss.failAdd = 0;
            boss.collapseAdd = 0;
            RunController rc = S2.Full(boss);
            S2.ToPlacement(rc);
            S2.Place(rc, S2.GiveBar(rc), "C1");
            S2.Place(rc, S2.Give(rc, Stage2Items.Gunpowder), "A1");
            S2.Place(rc, S2.Give(rc, S2.Lead), "A2");
            DealResult r = S2.RingAndResolve(rc);
            Assert.AreEqual(2, r.exposedCount);
            Assert.AreEqual(1, r.exposedContraband);
            Assert.AreEqual(40 + 20, r.suspicionAdded);

            RunController hidden = S2.Full(S2.FewBars(PrototypeContent.Moneylender(), 1));
            S2.ToPlacement(hidden);
            S2.Place(hidden, S2.GiveBar(hidden, Stage2Items.Gunpowder), "C1");
            DealResult h = S2.RingAndResolve(hidden);
            Assert.AreEqual(0, h.exposedCount);
            Assert.AreEqual(0, h.exposedContraband);
        }

        [Test]
        public void Zealot_VoidsTheDealTheMomentContrabandShows()
        {
            BossDef zealot = S2.FewBars(Stage2Content.Zealot(), 2);
            RunController rc = S2.Full(zealot);
            S2.ToPlacement(rc);
            S2.Place(rc, S2.GiveBar(rc), "C1");
            S2.Place(rc, S2.GiveBar(rc), "B1");
            S2.Place(rc, S2.Give(rc, Stage2Items.Acid), "A1");
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            DealResult r = rc.Result;
            Assert.AreEqual(DealOutcome.Voided, r.outcome);
            Assert.IsTrue(r.contrabandVoid);
            Assert.Less(r.stepsRun, 5, "3초를 끝까지 보지 않는다");
            S2.TickUntil(rc, () => rc.Result.committed);
            Assert.AreEqual(zealot.failAdd + zealot.exposedContrabandAdd, rc.Result.suspicionAdded);
        }

        [Test]
        public void Zealot_GhostShowsOnlyOnceHolyFireIsLit()
        {
            RunController rc = S2.Full(S2.FewBars(Stage2Content.Zealot(), 2));
            S2.ToPlacement(rc);
            S2.Place(rc, S2.GiveBar(rc), "C1");
            S2.Place(rc, S2.GiveBar(rc), "B1");
            S2.Place(rc, S2.Give(rc, Stage2Items.Ghost), "A1");
            string reason;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.IsFalse(rc.Result.contrabandVoid, "성화가 없으면 유령 추는 안 보인다");
            Assert.Greater(rc.Result.stepsRun, 5);

            rc.DebugForceCounter();                                 // 성화를 켜고 같은 거래를 소개부터 다시
            S2.ToPlacement(rc);
            Assert.IsTrue(rc.Mods.ghostRevealed);
            S2.Place(rc, S2.GiveBar(rc), "C1");
            S2.Place(rc, S2.GiveBar(rc), "B1");
            S2.Place(rc, S2.Give(rc, Stage2Items.Ghost), "A1");
            Assert.IsTrue(rc.RingBell(out reason), reason);
            S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.IsTrue(rc.Result.contrabandVoid);
        }

        // ───── 은폐와 수량 ─────

        [Test]
        public void Smoke_BarsInsideDoNotCountForTheBell_AndHolyFireSwitchesItOff()
        {
            RunController rc = S2.Full(S2.FewBars(PrototypeContent.Moneylender(), 2));
            S2.ToPlacement(rc);
            S2.Place(rc, S2.Give(rc, Stage2Items.Smoke), "A1");
            S2.Place(rc, S2.GiveBar(rc), "B1");                     // 연기 속
            S2.Place(rc, S2.GiveBar(rc), "C1");
            string reason;
            Assert.AreEqual(1, rc.VisibleBars);
            Assert.IsFalse(rc.CanRingBell(out reason));

            RunController fire = S2.Full(S2.FewBars(Stage2Content.Zealot(), 2));
            fire.DebugForceCounter();
            S2.ToPlacement(fire);
            Assert.IsTrue(fire.layout.SmokeDisabled);
            S2.Place(fire, S2.Give(fire, Stage2Items.Smoke), "A1");
            S2.Place(fire, S2.GiveBar(fire), "B1");
            S2.Place(fire, S2.GiveBar(fire), "C1");
            Assert.AreEqual(2, fire.VisibleBars, "성화 앞에서는 연막이 가리지 못한다");
        }

        [Test]
        public void WornSmoke_ClearsMidDeal_SoHiddenBarsAreHandedOver()
        {
            // 연기가 1.5초에 걷히면 그 안의 금괴도 보스가 세고 가져간다
            BossDef boss = S2.FewBars(PrototypeContent.Moneylender(), 1);
            boss.rounds[0].weights = new[] { new BossWeight(0.4f, 2, 0), new BossWeight(0.4f, 1, 0), new BossWeight(0.1f, 0, 0) };
            RunController rc = S2.Full(boss);
            S2.ToPlacement(rc);
            ItemInstance smoke = S2.Give(rc, Stage2Items.Smoke);
            smoke.durability = 1;
            S2.Place(rc, smoke, "A1");                              // 0.10 kg, A열
            S2.Place(rc, S2.GiveBar(rc), "B1");                     // 연기 속 0.40 kg
            S2.Place(rc, S2.GiveBar(rc), "C1");                     // 0.40 kg
            DealResult r = S2.RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome, "창 " + r.windowMinDeg + "~" + r.windowMaxDeg);
            Assert.AreEqual(2, r.barsTaken, "걷힌 연기 속 금괴까지 가져간다");
            Assert.AreEqual(1, r.exposedCount, "연막 향이 보였다");
        }

        [Test]
        public void BigGold_CountsTwoForTheDeal_AndIsHandedOverAsTwo()
        {
            BossDef boss = S2.FewBars(PrototypeContent.Moneylender(), 2);
            boss.rounds[0].weights = new[] { new BossWeight(1.9f, 1, 0) };
            RunController rc = S2.Full(boss);
            S2.ToPlacement(rc);
            ItemInstance big = S2.Give(rc, Stage2Items.BigGold);
            Assert.IsTrue(big.TryInsertCore(S2.Give(rc, S2.Lead)));
            Assert.IsTrue(big.TryInsertCore(S2.Give(rc, S2.Lead)));
            rc.bag.Remove(big.core.uid);
            rc.bag.Remove(big.core2.uid);
            S2.Place(rc, big, "B1");
            Assert.AreEqual(2, rc.VisibleBars);
            int cash = rc.bag.cashG;
            DealResult r = S2.RingAndResolve(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(2, r.barsTaken);
            Assert.AreEqual(cash + 220, rc.bag.cashG);
            Assert.IsNull(rc.bag.Find(big.uid));
        }

        // ───── 폭주 ─────

        [Test]
        public void WornSnail_PushesTheTraceSumOverTheKnockLine()
        {
            RunController rc = S2.Full(S2.FewBars(PrototypeContent.Moneylender(), 1));
            S2.ToPlacement(rc);
            ItemInstance lead = S2.Give(rc, S2.Lead);
            lead.trace = 1;
            ItemInstance snail = S2.Give(rc, Stage2Items.Snail);
            snail.durability = 1;
            S2.Place(rc, S2.GiveBar(rc), "C1");
            S2.Place(rc, lead, "A1");
            Assert.AreEqual(1, rc.TraceSumNow);
            S2.Place(rc, snail, "A2");
            Assert.AreEqual(2, rc.TraceSumNow, "점액이 흔적 +1");
        }

        [Test]
        public void WornAcid_CorrodesBagNeighbours_ButNeverBelowOne()
        {
            RunController rc = S2.Full(S2.FewBars(PrototypeContent.Moneylender(), 1));
            S2.ToPlacement(rc);
            rc.bag.items.Clear();
            ItemInstance left = S2.Give(rc, S2.Lead);               // 3
            ItemInstance acid = S2.Give(rc, Stage2Items.Acid);
            acid.durability = 1;
            ItemInstance right = S2.Give(rc, S2.Ice);
            right.durability = 1;                                   // 이미 1: 더 내려가지 않는다
            ItemInstance far = S2.Give(rc, S2.Lead);
            S2.Place(rc, S2.GiveBar(rc), "C1");
            DealResult r = S2.RingAndResolve(rc);
            Assert.AreEqual(1, r.acidCorroded);
            Assert.AreEqual(2, left.durability);
            Assert.AreEqual(1, right.durability);
            Assert.AreEqual(3, far.durability);
        }

        [Test]
        public void Rolls_EveryPartGetsADie_AndTheFlipMatchesTheStageOneDraw()
        {
            for (uint seed = 1; seed <= 20; seed++)
            {
                RunController rc = S2.Full(PrototypeContent.Moneylender(), seed);
                Assert.AreEqual(rc.bag.items.Count, rc.Rolls.Length);
                foreach (RampageRoll roll in rc.Rolls)
                {
                    Assert.IsTrue(roll.rolled);
                    Assert.That(roll.u0, Is.InRange(0f, 1f));
                    Assert.That(roll.u1, Is.InRange(0f, 1f));
                    Assert.That(roll.u2, Is.InRange(0f, 1f));
                    ItemInstance it = rc.bag.Find(roll.uid);
                    // 곡선의 주인(속이 있으면 첫 속)의 주사위가 1단계의 역극성 판정과 같은 값이다
                    float u = it.core == null ? roll.u0 : roll.u1;
                    Assert.AreEqual(roll.flipped, u < it.Active.data.rampageFlipChance);
                }
            }
        }
    }
}
