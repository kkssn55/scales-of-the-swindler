using System;
using System.Collections.Generic;
using NUnit.Framework;
using RiggedScale.Core;
using RiggedScale.Core.Tests;

namespace RiggedScale.Tests
{
    /// <summary>
    /// 몰린 사람에게 틈을 주는 규칙 (RunController.Mercy): 얕보임과 외상.
    /// 판에서 보이는 것에만 반응하고, 일부러 지거나 빈손이 되는 것이 이득이 되지 않는다.
    /// </summary>
    public class MercyTests
    {
        /// <summary>금괴만 올려 저울에서 들킨다. 끝난 거래의 결과를 돌려주고 다음 거래로 간다.</summary>
        static DealResult Slip(RunController rc, string core = null)
        {
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc, core);
            DealResult r = S2.RingAndResolve(rc);
            Assert.IsTrue(r.outcome == DealOutcome.Unlevel || r.outcome == DealOutcome.Collapse, r.outcome.ToString());
            Next(rc);
            return r;
        }

        /// <summary>한 번은 넘어간다: 허용 띠와 무너지는 각도를 끝까지 넓혀 둔다. 결과 화면에 서 있다.</summary>
        static DealResult Win(RunController rc)
        {
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            float band = rc.boss.toleranceDeg, fall = rc.boss.collapseDeg;
            rc.boss.toleranceDeg = rc.boss.collapseDeg = 1000f;
            DealResult r = S2.RingAndResolve(rc);
            rc.boss.toleranceDeg = band;
            rc.boss.collapseDeg = fall;
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            return r;
        }

        /// <summary>결과를 넘기고 가방을 비운 채 다음 거래의 소개까지 간다.</summary>
        static void Next(RunController rc)
        {
            Assert.IsTrue(rc.ConfirmResult());
            if (rc.State == DealState.ActSettlement) Assert.IsTrue(rc.ContinueAfterSettlement());
            rc.bag.items.Clear();
            Assert.IsTrue(S2.NextWithStock(rc));
        }

        /// <summary>빚의 두 배에는 못 미치는 돈을 들고 2막에 선 손님. 부서지거나 무너지거나 흔들리는 값은 빼고 본다.</summary>
        static RunController Plain(int act = 1)
        {
            RunController rc = S2.FullCampaign();
            rc.DebugJumpToAct(act);
            for (int i = 0; i < 4; i++) rc.acts[i].breakAdd = rc.acts[i].collapseAdd = rc.acts[i].swingAdd = 0;
            rc.bag.items.Clear();
            rc.bag.cashG = 1000;
            Assert.IsFalse(rc.LooksRich);
            return rc;
        }

        // ───────────── 얕보임 ─────────────

        /// <summary>첫 번은 덤이 없다. 첫 번부터 깎아 주던 안에서는 잘하는 봇(빗나갈 확률 30%)이 거래 하나를 일부러 지면 완주가 17%p 올랐다.</summary>
        [Test]
        public void FirstSlipBuysNothing_LaterOnesHalve_ButNeverFree()
        {
            RunController rc = Plain();
            var paid = new List<int>();
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual(i, rc.Slips);
                Assert.AreEqual(Math.Max(0, i - 1), rc.Contempt);
                rc.DebugSetSuspicion(0);
                DealResult r = Slip(rc);
                paid.Add(r.suspicionAdded);
                Assert.AreEqual(i > 0, r.slipped, "덜 오른다는 약속은 정말 덜 오를 때만 한다: " + (i + 1) + "번째");
            }
            CollectionAssert.AreEqual(new[] { 24, 24, 12, 6, 3 }, paid);
        }

        /// <summary>
        /// 들킨 횟수는 판이 끝날 때까지 남는다. 최근 열 거래만 세던 안에서는 R9 하나를 일부러 지면 보통의 완주가 8%p 올랐다.
        /// 2막의 첫 거래에서 들킨 뒤 열세 거래를 이겨도 그대로인지 본다.
        /// </summary>
        [Test]
        public void Slips_LastTheWholeRun()
        {
            RunController rc = Plain();
            Slip(rc);
            Assert.AreEqual(1, rc.Slips);
            int won = 0;
            for (; rc.ActIndex < 4; won++)
            {
                rc.DebugSetSuspicion(0);
                Win(rc);
                Next(rc);
                Assert.AreEqual(1, rc.Slips, "이겨도, 막이 바뀌어도 남는다: " + (won + 1) + "번 이긴 뒤");
            }
            Assert.AreEqual(11, won);
        }

        /// <summary>
        /// 판의 첫 거래에서 들킨 것은 세지 않는다. R1은 거래값이 가장 적고, 의심은 막마다 반으로 준다.
        /// 세던 안에서는 보통이 R1 하나를 일부러 지면 완주가 9%p 올랐다.
        /// </summary>
        [Test]
        public void VeryFirstDeal_IsNotCounted()
        {
            RunController rc = Plain(0);
            Slip(rc);
            Assert.AreEqual(0, rc.Slips, "R1");
            rc.DebugSetSuspicion(0);
            Slip(rc);
            Assert.AreEqual(1, rc.Slips, "R2부터 센다");
        }

        /// <summary>
        /// 돈이 많은 손님은 얕보지 않는다. 이것이 없으면 신중한 사람이 R14~R16을 일부러 지고 악마를 만나는 편이 나았다
        /// (봇으로 재니 완주가 82.5%에서 97.5%로 올랐다. docs/03-balance.md).
        /// </summary>
        [Test]
        public void RichCustomer_IsNeverLookedDownOn()
        {
            RunController rc = Plain();
            for (int i = 0; i < 3; i++) { rc.DebugSetSuspicion(0); Slip(rc); }
            S2.ForfeitDeal(rc);
            int owed = rc.DebtG + Money.CeilPercent(rc.DebtG, rc.rules.compoundPercent);
            Assert.AreEqual(3, rc.Slips);
            rc.bag.cashG = owed * 2 - 1;
            Assert.AreEqual(2, rc.Contempt);
            Assert.AreEqual(6, rc.FailAddNow(false));
            rc.bag.cashG = owed * 2;
            Assert.AreEqual(0, rc.Contempt);
            Assert.AreEqual(24, rc.FailAddNow(false));
            Assert.AreEqual(rc.boss.lv1SuspicionAdd, rc.RepeatAddNow(rc.boss));
            Assert.AreEqual(rc.boss.traceKnockAdd, rc.KnockAddNow);
        }

        /// <summary>화면에 적힌 의심이 그 거래의 의심이다: 거래값을 받아 부자가 되어도 그 거래에서는 그대로다.</summary>
        [Test]
        public void Contempt_IsSetWhenTheDealStarts()
        {
            RunController rc = Plain();
            rc.rules.slipTrickPercent = new[] { 100, 40 };
            Slip(rc, S2.Lead);
            Assert.AreEqual(0, rc.Contempt, "한 번으로는 얕보지 않는다");
            Slip(rc, S2.Lead);
            rc.memory.lastRoundTags = ItemTag.Hollow;
            Assert.AreEqual(1, rc.Contempt);
            int told = rc.RepeatAddNow(rc.boss);
            Assert.AreEqual(2, told);
            rc.bag.cashG = 9000;
            Assert.IsTrue(rc.LooksRich);
            S2.ToPlacement(rc);
            Assert.AreEqual(told, rc.RepeatAddNow(rc.boss));
            S2.PlaceEmptyBars(rc, S2.Lead);
            rc.boss.toleranceDeg = rc.boss.collapseDeg = 1000f;
            DealResult r = S2.RingAndResolve(rc);
            Assert.IsTrue(r.lv1);
            Assert.AreEqual(told, r.suspicionAdded);
            rc.ConfirmResult();
            Assert.AreEqual(0, rc.Contempt, "다음 거래부터는 경계한다");
        }

        [Test]
        public void WalkingAway_OrRingingWithTooFewBars_IsNotASlip()
        {
            RunController rc = Plain();
            S2.ToPlacement(rc);
            Assert.IsTrue(rc.Forfeit());
            Next(rc);
            Assert.AreEqual(0, rc.Slips, "포기");
            rc.debugShakyHand = true;           // 5초 안에 못 놓으면 빈 접시로 종이 울린다
            S2.ToPlacement(rc);
            rc.Tick(5.1f);
            S2.TickUntil(rc, () => rc.Result.committed);
            Assert.AreEqual(DealOutcome.BarShortage, rc.Result.outcome);
            Assert.AreEqual(24, rc.Result.suspicionAdded);
            Assert.IsFalse(rc.Result.slipped);
            Assert.AreEqual(0, rc.Slips, "빈 접시로 종만 쳐서 얕보일 수는 없다");
        }

        [Test]
        public void RepeatedTrick_CostsLess_WhenLookedDownOn()
        {
            RunController rc = S2.FullCampaign();
            rc.DebugJumpToAct(4);
            BossDef devil = rc.boss;
            Assert.AreEqual(30, devil.lv1SuspicionAdd);
            Assert.AreEqual(30, rc.RepeatAddNow(devil), "안 들킨 손님");
            rc.rules.slipTrickPercent = new[] { 40 };
            Assert.AreEqual(12, rc.RepeatAddNow(devil));
            rc.memory.lastRoundTags = ItemTag.Hollow;
            rc.memory.freedTags = (ItemTag)(-1);
            rc.memory.sealedTags = ItemTag.None;
            devil.failAdd = 0;
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc, S2.Lead);
            DealResult r = S2.RingAndResolve(rc);
            Assert.IsTrue(r.lv1);
            Assert.AreEqual(18 + 60 * r.brokenCount, r.suspicionAdded, "12의 1.5배");
        }

        /// <summary>두드려도, 흔적이 많아 거래가 깨져도 들킨 것이다. 두드린 의심도 화면에 적힌 만큼만 오른다.</summary>
        [Test]
        public void KnockAndVoid_FollowTheSameRule()
        {
            RunController rc = Plain();
            rc.rules.slipTrickPercent = new[] { 40 };
            rc.rules.slipFailPercent = new[] { 0 };
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            rc.bag.Find(rc.layout.placed[0].uid).trace = 2;
            Assert.AreEqual(25, rc.boss.traceKnockAdd);
            Assert.AreEqual(10, rc.KnockAddNow);
            string why;
            Assert.IsTrue(rc.RingBell(out why), why);
            bool told = false;
            for (int i = 0; i < 100 && rc.State == DealState.Countdown; i++) { rc.Tick(0.05f); told = told || Told(rc, "두드린다!  의심 +10"); }
            Assert.IsTrue(told);
            S2.TickUntil(rc, () => rc.Result != null && rc.Result.committed);
            Assert.IsTrue(rc.Result.knocked);
            Assert.AreEqual(10, rc.Result.suspicionAdded);
            Next(rc);

            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            rc.bag.Find(rc.layout.placed[0].uid).trace = 5;
            Assert.IsTrue(rc.RingBell(out why), why);
            S2.TickUntil(rc, () => rc.Result != null && rc.Result.committed);
            Assert.AreEqual(DealOutcome.Voided, rc.Result.outcome);
            Assert.AreEqual(2, rc.Slips);
        }

        /// <summary>빼돌린 돈도 가진 돈이고, 외상은 가진 돈이 아니다.</summary>
        [Test]
        public void Wealth_CountsTheStash_AndNotTheTab()
        {
            RunController rc = Broke(2, 5000);
            string why;
            Assert.IsTrue(rc.TryStash(out why), why);
            int line = 2 * (rc.DebtG + Money.CeilPercent(rc.DebtG, rc.rules.compoundPercent));
            Assert.Greater(rc.StashG, 0);
            rc.bag.cashG = line - rc.StashG;
            Assert.IsTrue(rc.LooksRich);
            rc.bag.cashG--;
            Assert.IsFalse(rc.LooksRich);

            rc = Broke(2, 0);
            Assert.IsTrue(rc.TryBuy(S2.Lead, out why), why);
            rc.bag.cashG = line + rc.TabG - 1;
            Assert.IsFalse(rc.LooksRich);
            rc.bag.cashG++;
            Assert.IsTrue(rc.LooksRich);
        }

        [Test]
        public void NewRun_StartsWatchedAndWithoutATab()
        {
            RunController rc = Plain();
            Slip(rc);
            S2.ToPlacement(rc);
            rc.Forfeit();
            rc.ConfirmResult();
            rc.bag.cashG = 0;
            string why;
            Assert.IsTrue(rc.TryBuy(S2.Lead, out why), why);
            Assert.AreEqual(1, rc.Slips);
            Assert.AreEqual(60, rc.TabG);
            rc.StartRun();
            Assert.AreEqual(0, rc.Slips);
            Assert.AreEqual(0, rc.TabG);
        }

        // ───────────── 외상 ─────────────

        static RunController Broke(int act, int cash)
        {
            RunController rc = S2.FullCampaign();
            rc.DebugJumpToAct(act);
            S2.ToMaintenance(rc);
            rc.bag.items.Clear();
            rc.bag.cashG = cash;
            return rc;
        }

        static int Worth(RunController rc) { return rc.FundsG + rc.StashG - rc.TabG; }

        [Test]
        public void Tab_CoversOnlyWhatIsMissing_AndHasALimit()
        {
            RunController rc = Broke(4, 100);
            int limit = rc.TabLimitG;
            Assert.AreEqual(rc.NextRound.requiredBars * rc.NextRound.payoutPerBarG * rc.rules.tabPercent / 100, limit);
            Assert.Less(limit, rc.NextRound.requiredBars * rc.NextRound.payoutPerBarG, "성사하면 갚고도 남는다");
            string why;
            int worth = Worth(rc);
            Assert.IsTrue(rc.TryBuy(S2.Lead, out why), why);
            Assert.AreEqual(40, rc.bag.cashG);
            Assert.AreEqual(0, rc.TabG, "돈이 있으면 외상은 없다");
            Assert.IsTrue(rc.TryBuy(S2.Lead, out why), why);
            Assert.AreEqual(0, rc.bag.cashG, "가진 돈부터 다 낸다");
            Assert.AreEqual(20, rc.TabG);
            Assert.AreEqual(worth - 120, Worth(rc), "외상은 공짜 돈이 아니다");
            while (rc.TryBuy(S2.Lead, out why)) rc.TryDiscard(rc.bag.items[0].uid);
            Assert.AreEqual("외상은 " + rc.TabLeftG + "G까지 남았다", why);
            Assert.LessOrEqual(rc.TabG, limit);
            Assert.Greater(rc.TabG + 60, limit);
        }

        [Test]
        public void Tab_OpensGoldFirst()
        {
            RunController rc = Broke(4, 0);
            S2.Give(rc, Bag.CompressedGoldDef.id);
            string why;
            Assert.IsTrue(rc.TryBuy(S2.Lead, out why), why);
            Assert.AreEqual(0, rc.TabG);
            Assert.AreEqual(940, rc.bag.cashG);
        }

        [Test]
        public void Tab_IsForGoods_NotForIntelOrTheStash()
        {
            RunController rc = Broke(4, 0);
            string why;
            Assert.IsFalse(rc.CanStash(out why));
            Assert.IsTrue(rc.TryBuy(S2.Lead, out why), why);
            int tab = rc.TabG;
            typeof(RunController).GetProperty("IntelOffered").SetValue(rc, true);
            Assert.IsFalse(rc.TryBuyIntel(out why), "첩보는 현금으로만 판다");
            Assert.AreEqual(tab, rc.TabG);
            rc.bag.cashG = 1000;
            Assert.IsFalse(rc.TryStash(out why), "빚을 지고 빼돌릴 수는 없다");
            Assert.AreEqual("외상부터 갚아야 한다", why);
            Assert.AreEqual(1000, rc.bag.cashG);
        }

        [Test]
        public void Tab_IsTakenFromTheNextPayout()
        {
            RunController rc = Broke(0, 0);
            string why;
            Assert.IsTrue(rc.TryBuy(S2.Lead, out why), why);
            Assert.AreEqual(60, rc.TabG);
            rc.bag.items.Clear();
            S2.NextWithStock(rc);
            int pay = rc.Round.requiredBars * rc.Round.payoutPerBarG;
            DealResult r = Win(rc);
            Assert.AreEqual(pay, r.payoutG);
            Assert.AreEqual(60, r.tabPaidG);
            Assert.AreEqual(0, rc.TabG);
            Assert.AreEqual(pay - 60, rc.bag.cashG);
        }

        [Test]
        public void Tab_LeftOver_IsAddedToTheSettlement()
        {
            foreach (bool canPay in new[] { true, false })
            {
                RunController rc = Broke(1, 0);
                string why;
                Assert.IsTrue(rc.TryBuy(S2.Lead, out why), why);
                int debt = rc.DebtG, due = rc.DueG;
                S2.NextWithStock(rc);
                S2.ForfeitToSettlement(rc, canPay ? 2000 : 0);
                SettlementResult s = rc.Settlement;
                Assert.AreEqual(60, s.tabG);
                Assert.AreEqual(due, s.mandatoryG, "낼 돈에 외상이 들어 있다");
                Assert.AreEqual(canPay, s.paid);
                Assert.AreEqual(0, rc.TabG);
                int grown = debt + Money.CeilPercent(debt, rc.rules.compoundPercent);
                Assert.AreEqual(canPay ? grown - (due - 60) : grown + 60, rc.DebtG, "못 갚은 외상은 빚이 된다");
                Assert.AreEqual(canPay ? 2000 - due : 0, rc.bag.cashG);
            }
        }

        [Test]
        public void Tab_CoversRepairsAndTheFence()
        {
            RunController rc = Broke(2, 0);
            string why;
            ItemInstance worn = rc.bag.Add(rc.FindDef(S2.Lead));
            worn.durability = 1;
            Assert.IsTrue(rc.TryRepair(worn.uid, out why), why);
            Assert.AreEqual(worn.data.maxDurability, worn.durability);
            int tab = rc.TabG;
            Assert.Greater(tab, 0);

            rc = S2.FullCampaign();
            rc.DebugJumpToAct(0);
            S2.ForfeitToSettlement(rc, 2000);
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.Greater(rc.fenceSlots.Count, 0);
            rc.bag.items.Clear();
            rc.bag.cashG = 0;
            int slot = rc.fenceSlots.FindIndex(f => f.priceG <= rc.TabLeftG);
            Assert.GreaterOrEqual(slot, 0);
            Assert.IsTrue(rc.TryBuyFence(slot, out why), why);
            Assert.AreEqual(rc.fenceSlots[slot].priceG, rc.TabG);
        }

        /// <summary>거절하는 말이 가게 머리의 한도와 어긋나지 않는다.</summary>
        [Test]
        public void Tab_RefusalSaysHowMuchIsLeft()
        {
            RunController rc = Broke(0, 0);
            string why;
            while (rc.TryBuy(PrototypeContent.Magnet, out why)) { }
            Assert.Greater(rc.TabLeftG, 0);
            Assert.AreEqual("외상은 " + rc.TabLeftG + "G까지 남았다", why);
            rc.rules.tabPercent = 0;
            Assert.IsFalse(rc.TryBuy(PrototypeContent.Magnet, out why));
            Assert.AreEqual("외상도 한도까지 찼다", why);
        }

        [Test]
        public void Tab_ReachesTheSeal()
        {
            RunController rc = Broke(4, 50);
            rc.memory.dealsInRun[BossMemory.BitIndex(ItemTag.Hollow)] = 14;
            rc.memory.sealedTags = ItemTag.Hollow;
            string why;
            Assert.IsTrue(rc.TryUnseal(out why), why);
            Assert.AreEqual(150, rc.TabG);
            Assert.AreEqual(0, rc.bag.cashG);
            Assert.AreEqual(ItemTag.None, rc.memory.sealedTags);
        }

        // ───────────── 화면 ─────────────

        static bool Told(RunController rc, string part)
        {
            HudView v;
            Hud hud;
            HudLint.Look(rc, HudLint.Sizes[1], null, 12f, out hud, out v);
            foreach (HudDraw d in hud.g.draws) if (d.text != null && d.text.Contains(part)) return true;
            return false;
        }

        static void Fits(RunController rc, string where)
        {
            var bad = new List<string>();
            foreach (int[] size in HudLint.Sizes) bad.AddRange(HudLint.Look(rc, size));
            Assert.IsEmpty(bad, where + "\n" + string.Join("\n", bad));
        }

        [Test]
        public void Hud_TellsWhatASlipCostsNow()
        {
            RunController rc = Plain();
            S2.ToPlacement(rc);
            rc.Tick(1f);
            Assert.IsTrue(Told(rc, "저울에서 들키면 의심 +24"));
            Assert.IsFalse(Told(rc, "얕보임"));
            S2.PlaceEmptyBars(rc);
            DealResult r = S2.RingAndResolve(rc);
            Assert.IsFalse(r.slipped);
            rc.Tick(1f);
            Assert.IsFalse(Told(rc, "얕보였다"), "첫 번은 덤이 없으니 약속하지 않는다");
            Next(rc);
            S2.ToPlacement(rc);
            rc.Tick(1f);
            Assert.IsTrue(Told(rc, "저울에서 들키면 의심 +24"));
            S2.PlaceEmptyBars(rc);
            r = S2.RingAndResolve(rc);
            Assert.IsTrue(r.slipped);
            rc.Tick(1f);
            Assert.IsTrue(Told(rc, "얕보였다: 다음에 들키면 의심이 덜 오른다"));
            Fits(rc, "들킨 뒤");
            Next(rc);
            S2.ToPlacement(rc);
            rc.Tick(1f);
            Assert.IsTrue(Told(rc, "얕보였다. 또 들키면 의심 +12"));
            Assert.IsTrue(Told(rc, "얕보임 1"));
            Fits(rc, "얕보인 거래");
        }

        [Test]
        public void Hud_ShowsTheTab_InShopDealAndLedger()
        {
            RunController rc = Broke(4, 30);
            rc.Tick(1f);
            Assert.IsTrue(Told(rc, "돈이 모자라면 외상. " + Hud.Money(rc.TabLeftG) + "까지"));
            string why;
            Assert.IsTrue(rc.TryBuy(S2.Lead, out why), why);
            rc.Tick(1f);
            Assert.IsTrue(Told(rc, "외상 30G"));
            Fits(rc, "외상이 있는 가게");
            S2.NextWithStock(rc);
            S2.ToPlacement(rc);
            rc.Tick(1f);
            Assert.IsTrue(Told(rc, "외상 30G"));
            Fits(rc, "외상이 있는 거래");

            foreach (int cash in new[] { 2000, 0 })
            {
                rc = Broke(1, 0);
                Assert.IsTrue(rc.TryBuy(S2.Lead, out why), why);
                S2.NextWithStock(rc);
                S2.ForfeitToSettlement(rc, cash);
                rc.Tick(3f);
                Assert.IsTrue(Told(rc, cash > 0 ? "밀린 외상" : "빚에 얹힌 외상"));
                SettlementResult s = rc.Settlement;
                Assert.IsTrue(Told(rc, (s.paid ? "-" : "") + Hud.Money(s.mandatoryG - 60)), "의무 상환 줄에는 외상을 섞지 않는다");
                Fits(rc, "외상이 있는 정산");
            }
        }

        /// <summary>다음 보스의 문장은 판마다 다시 적는다. 앞 판에서 적은 의심이 남아 있던 것을 스크린샷 65에서 찾았다.</summary>
        [Test]
        public void Hud_NextBossNotes_AreWrittenAnewForEveryRun()
        {
            RunController clean = S2.Campaign(), slipped = S2.Campaign();
            slipped.rules.slipFreeDeals = slipped.rules.slipsBefore = 0;
            Slip(slipped);
            foreach (RunController rc in new[] { clean, slipped })
            {
                S2.ForfeitToSettlement(rc, 900);
                rc.Tick(6f);
            }
            HudView v;
            Hud hud;
            HudLint.Look(clean, HudLint.Sizes[1], null, 12f, out hud, out v);
            Assert.IsTrue(hud.g.draws.Exists(d => d.text != null && d.text.Contains("저울이 무너지면 의심 +36")));
            v.rc = slipped;
            v.drag = new DragSession(slipped);
            for (int k = 0; k < 30; k++) hud.Build(v, 0.05f);
            Assert.IsTrue(hud.g.draws.Exists(d => d.text != null && d.text.Contains("저울이 무너지면 의심 +18")), "한 번 들킨 손님에게는 덜 오른다");
        }

        [Test]
        public void Hud_ResultTellsTheTabTaken()
        {
            RunController rc = Broke(0, 0);
            string why;
            Assert.IsTrue(rc.TryBuy(S2.Lead, out why), why);
            rc.bag.items.Clear();
            S2.NextWithStock(rc);
            Win(rc);
            Assert.IsTrue(Told(rc, "거래값에서 외상 60G를 떼였다"));
            Fits(rc, "외상을 떼인 결과");
        }

        /// <summary>막의 마지막 거래나 판이 끝난 거래에서는 "다음에는 덜 오른다"고 약속하지 않는다: 다음 보스가 악마면 오히려 더 오른다.</summary>
        [Test]
        public void Hud_PromisesNothing_WhenTheNextBossIsAnother()
        {
            foreach (bool last in new[] { true, false })
            {
                RunController rc = Plain();
                rc.rules.slipsBefore = 0;
                if (last)
                    for (int i = 0; i < 3; i++) { S2.ForfeitDeal(rc); Assert.IsTrue(S2.NextWithStock(rc)); }
                else rc.DebugSetSuspicion(90);
                S2.ToPlacement(rc);
                S2.PlaceEmptyBars(rc);
                DealResult r = S2.RingAndResolve(rc);
                Assert.IsTrue(r.slipped);
                Assert.AreEqual(!last, r.busted);
                rc.Tick(1f);
                Assert.IsFalse(Told(rc, "얕보였다"));
            }
        }

        /// <summary>한꺼번에 사거나 고치는 단추도 외상이 달린다고 미리 말한다.</summary>
        [Test]
        public void Hud_QuickButtonsTellTheTab()
        {
            RunController rc = Broke(4, 100);
            for (int i = 0; i < 8; i++) { ItemInstance it = rc.bag.Add(rc.FindDef(S2.Lead)); it.durability = 1; }
            int cost;
            Assert.AreEqual(8, HudCommands.RepairCost(rc, out cost));
            Assert.Greater(cost, 100);
            Assert.AreEqual("모자란 돈은 외상으로, " + Hud.Money(rc.TabLeftG) + "까지", Hover(rc, HudAct.RepairAll, null));
            rc.bag.items.Clear();
            int bars = HudCommands.Missing(rc, S2.FakeGold), price = rc.PriceOf(rc.FindDef(S2.FakeGold));
            Assert.Greater(bars * price, 0);
            rc.bag.cashG = price;
            Assert.AreEqual("모자란 돈은 외상으로, " + Hud.Money(rc.TabLeftG) + "까지", Hover(rc, HudAct.Restock, S2.FakeGold));
            rc.bag.cashG = bars * price;
            Assert.IsNull(Hover(rc, HudAct.Restock, S2.FakeGold), "돈이 되면 외상을 말하지 않는다");
        }

        /// <summary>단추 위에 마우스를 올렸을 때 나오는 외상의 한마디.</summary>
        static string Hover(RunController rc, HudAct act, string id)
        {
            string said = null;
            HudView v;
            Hud hud;
            rc.Tick(1f);
            HudLint.Look(rc, HudLint.Sizes[1], (view, h) =>
            {
                foreach (HudHit hit in h.g.hits) if (hit.act == act && (id == null || hit.id == id)) { view.mouseX = hit.x + hit.w * 0.5f; view.mouseY = hit.y + hit.h * 0.5f; }
            }, 12f, out hud, out v);
            foreach (HudDraw d in hud.g.draws) if (d.text != null && d.text.Contains("외상으로")) said = d.text;
            return said;
        }

        [Test]
        public void FinalSettlement_NamesTheTab()
        {
            RunController rc = Broke(4, 0);
            string why;
            Assert.IsTrue(rc.TryBuy(S2.Lead, out why), why);
            int owed = rc.DueG;
            S2.NextWithStock(rc);
            S2.ForfeitToSettlement(rc, owed - 1);
            Assert.IsFalse(rc.Settlement.paid);
            Assert.AreEqual("빚과 외상 " + Hud.Num(owed) + "G를 다 갚지 못했다", rc.RunOverReason);
        }
    }
}
