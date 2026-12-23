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
            Assert.IsTrue(rc.NextDeal());
        }

        /// <summary>빚의 두 배에는 못 미치는 돈을 든 손님. 부서지는 값은 빼고 본다.</summary>
        static RunController Plain()
        {
            RunController rc = S2.FullCampaign();
            for (int i = 0; i < 4; i++) rc.acts[i].breakAdd = 0;
            rc.bag.items.Clear();
            rc.bag.cashG = 1000;
            Assert.IsFalse(rc.LooksRich);
            return rc;
        }

        // ───────────── 얕보임 ─────────────

        [Test]
        public void FirstSlipIsDear_LaterOnesAreCheaper_ButNeverFree()
        {
            RunController rc = Plain();
            var paid = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(i, rc.Slips);
                rc.DebugSetSuspicion(0);
                paid.Add(Slip(rc).suspicionAdded);
            }
            CollectionAssert.AreEqual(new[] { 30, 20, 8, 2 }, paid);
        }

        [Test]
        public void Winning_BringsTheGuardBack()
        {
            RunController rc = Plain();
            rc.rules.slipWindow = 3;
            Slip(rc);
            Slip(rc);
            Assert.AreEqual(2, rc.Slips);
            Win(rc);
            Next(rc);
            Assert.AreEqual(2, rc.Slips, "한 번 이겼다고 바로 경계하지는 않는다");
            Win(rc);
            Next(rc);
            Assert.AreEqual(1, rc.Slips);
            Win(rc);
            Next(rc);
            Assert.AreEqual(0, rc.Slips);
            Assert.AreEqual(30, rc.FailAddNow(false));
        }

        /// <summary>
        /// 돈이 많은 손님은 얕보지 않는다. 이것이 없으면 신중한 사람이 R14~R16을 일부러 지고 악마를 만나는 편이 나았다
        /// (봇으로 재니 완주가 80%에서 89%로 올랐다. docs/03-balance.md).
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
            Assert.AreEqual(3, rc.Contempt);
            Assert.AreEqual(2, rc.FailAddNow(false));
            rc.bag.cashG = owed * 2;
            Assert.AreEqual(0, rc.Contempt);
            Assert.AreEqual(30, rc.FailAddNow(false));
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
            S2.ToPlacement(rc);
            rc.Tick(0.1f);
            string why;
            if (rc.RingBell(out why))
            {
                S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge && rc.Result.committed);
                Assert.AreEqual(DealOutcome.BarShortage, rc.Result.outcome);
                Assert.IsFalse(rc.Result.slipped);
            }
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
            Assert.AreEqual("외상도 한도까지 찼다", why);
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
            rc.NextDeal();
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
                rc.NextDeal();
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
            Assert.IsTrue(Told(rc, "저울에서 들키면 의심 +30"));
            Assert.IsFalse(Told(rc, "얕보임"));
            S2.PlaceEmptyBars(rc);
            DealResult r = S2.RingAndResolve(rc);
            Assert.IsTrue(r.slipped);
            rc.Tick(1f);
            Assert.IsTrue(Told(rc, "얕보였다: 다음에 들키면 의심이 덜 오른다"));
            Fits(rc, "들킨 뒤");
            Next(rc);
            S2.ToPlacement(rc);
            rc.Tick(1f);
            Assert.IsTrue(Told(rc, "얕보였다. 또 들키면 의심 +20"));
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
            rc.NextDeal();
            S2.ToPlacement(rc);
            rc.Tick(1f);
            Assert.IsTrue(Told(rc, "외상 30G"));
            Fits(rc, "외상이 있는 거래");

            foreach (int cash in new[] { 2000, 0 })
            {
                rc = Broke(1, 0);
                Assert.IsTrue(rc.TryBuy(S2.Lead, out why), why);
                rc.NextDeal();
                S2.ForfeitToSettlement(rc, cash);
                rc.Tick(3f);
                Assert.IsTrue(Told(rc, cash > 0 ? "밀린 외상" : "빚에 얹힌 외상"));
                Fits(rc, "외상이 있는 정산");
            }
        }
    }
}
