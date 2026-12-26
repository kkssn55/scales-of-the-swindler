using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>다음 거래의 준비물은 상점, 단축키, 시간 만료가 같은 조건으로 확인한다.</summary>
    public sealed class OrderGateTests
    {
        static RunController Shop()
        {
            var rc = S2.FullCampaign();
            S2.ToMaintenance(rc);
            rc.Tick(1f);
            Assert.AreEqual(3, rc.NextRound.requiredBars);
            Assert.AreEqual(2, rc.BarsReady);
            return rc;
        }

        [Test]
        public void NoKeyOrStaleButtonCanCommitAPartialOrder()
        {
            var rc = Shop();
            var v = new HudView { rc = rc, selected = rc.bag.items[0].uid, drag = new DragSession(rc) };
            var hud = new Hud();
            hud.Build(v, .1f);
            Assert.IsTrue(hud.g.hits.Exists(b => b.act == HudAct.NextDeal && !b.on));
            Assert.IsFalse(rc.NextDeal());
            Assert.AreEqual(HudAct.None, HudCommands.Primary(v));
            Assert.AreEqual(HudAct.None, HudCommands.Primary(v, true));
            StringAssert.Contains("1개 부족", v.note);
            Assert.IsTrue(HudCommands.Run(v, new HudHit { act = HudAct.NextDeal, on = true }));
            Assert.AreEqual(rc.bag.items[0].uid, v.selected);
            Assert.AreEqual(1, rc.DealNumber);
            Assert.AreEqual("", rc.SaveDeal());
            int cash = rc.bag.cashG;
            HudCommands.Restock(v, S2.FakeGold);
            Assert.AreEqual(cash - 40, rc.bag.cashG);
            Assert.AreEqual(HudAct.NextDeal, HudCommands.Primary(v));
            Assert.IsTrue(rc.TryDiscard(rc.bag.items[0].uid));
            Assert.IsFalse(rc.NextDeal(), "출발 직전 버린 금괴는 셀 수 없다");
            Assert.AreEqual(DealState.Maintenance, rc.State);
        }

        [Test]
        public void TimeoutTakesCoinsOnceAndWaitsForExplicitDepartureAfterRestock()
        {
            var rc = Shop();
            rc.lootOffer.Add(new LootOption { kind = LootKind.Coins, amount = 33 });
            int cash = rc.bag.cashG;
            rc.Tick(rc.rules.maintenanceSec + .1f);
            Assert.IsTrue(rc.WaitingForStock);
            Assert.IsFalse(rc.LootOpen);
            Assert.AreEqual(0f, rc.MaintenanceTimeLeft);
            rc.Tick(120f);
            Assert.AreEqual(1, rc.DealNumber);
            Assert.AreEqual(cash + 33, rc.bag.cashG);
            Assert.IsTrue(rc.TryBuy(S2.FakeGold, out string why), why);
            rc.Tick(120f);
            Assert.IsTrue(rc.WaitingForStock);
            Assert.AreEqual(0, rc.MissingNextBars);
            Assert.IsTrue(rc.NextDeal());
            Assert.AreEqual(2, rc.DealNumber);
            Assert.IsFalse(rc.WaitingForStock);
            Assert.IsNotEmpty(rc.SaveDeal());
            S2.ToMaintenance(rc);
            Assert.IsFalse(rc.WaitingForStock);
            Assert.AreEqual(rc.rules.maintenanceSec, rc.MaintenanceTimeLeft);
        }

        [Test]
        public void NoCashAndExhaustedCreditOfferAConfirmedRetryInsteadOfAFreeOrder()
        {
            var rc = Shop();
            rc.rules.tabPercent = 0;
            rc.bag.cashG = 0;
            Assert.IsTrue(HudCommands.NeedsRetry(rc));
            var v = new HudView { rc = rc, drag = new DragSession(rc) };
            var hud = new Hud();
            hud.Build(v, .3f);
            Assert.IsFalse(hud.g.hits.Exists(h => h.act == HudAct.RetryDeal));
            var retry = hud.g.hits.Find(h => h.act == HudAct.Block && h.id == "retry-order");
            Assert.IsTrue(retry.on);
            float x = retry.x + retry.w * .5f, y = retry.y + retry.h * .5f;
            hud.Press(x, y);
            hud.Release(x, y);
            hud.Build(v, .01f);
            Assert.IsTrue(hud.g.hits.Exists(h => h.act == HudAct.RetryDeal && h.on));
            Assert.AreEqual(1, rc.DealNumber);
            Assert.AreEqual(1, rc.MissingNextBars);
            rc.rules.tabPercent = 80;
            Assert.IsFalse(HudCommands.NeedsRetry(rc));
            HudCommands.Restock(v, S2.FakeGold);
            Assert.AreEqual(40, rc.TabG);
            Assert.IsTrue(rc.NextDeal());
        }

        [Test]
        public void BlockedDepartureNeverDiscardsCashOrAdvancesTheAct()
        {
            var rc = Shop();
            rc.bag.cashG = 4200;
            Assert.IsTrue(rc.bag.Overflowing(rc.rules));
            Assert.IsFalse(rc.NextDeal());
            rc.Tick(90);
            Assert.AreEqual(4200, rc.bag.cashG);
            Assert.AreEqual(0, rc.CashDiscardedG);
            Assert.AreEqual(0, rc.ActIndex);
            Assert.AreEqual(0, rc.RoundIndex);
        }

        [Test]
        public void ActFiveWaitsUntilTheLastSealedFrameIsUsable()
        {
            var rc = S2.FullCampaign();
            rc.DebugJumpToAct(3);
            S2.ForfeitToSettlement(rc, 2000);
            rc.bag.items.Clear();
            rc.memory.dealsInRun[3] = 3; // 속을 채운 금괴가 가장 자주 쓰인 수법
            Assert.IsTrue(rc.ContinueAfterSettlement());
            Assert.AreEqual(16, rc.DealNumber);
            Assert.AreEqual(ItemTag.Hollow, rc.NextSealedTags);
            int required = rc.NextRound.requiredBars;
            for (int i = 1; i < required; i++) S2.GiveBar(rc);
            var sealedBar = S2.GiveBar(rc, S2.Lead);
            Assert.IsTrue(rc.IsSealedNext(sealedBar));
            Assert.AreEqual(1, rc.MissingNextBars);
            Assert.IsFalse(rc.NextDeal());
            rc.Tick(rc.rules.maintenanceSec + 1f);
            Assert.IsTrue(rc.WaitingForStock);
            Assert.AreEqual(3, rc.ActIndex);
            Assert.AreEqual(16, rc.DealNumber);
            Assert.IsTrue(rc.TryUnseal(out string why), why);
            Assert.AreEqual(0, rc.MissingNextBars);
            Assert.IsTrue(rc.NextDeal());
            Assert.AreEqual(4, rc.ActIndex);
            Assert.AreEqual(17, rc.DealNumber);
            Assert.IsFalse(rc.BarShortageWarning);
            Assert.IsFalse(rc.IsSealed(sealedBar.uid));
        }

        [Test]
        public void ADoubleFrameCountsTwiceButCompressedCurrencyNeverCounts()
        {
            var rc = Shop();
            rc.bag.items.Clear();
            rc.bag.Add(Bag.CompressedGoldDef);
            S2.Give(rc, Stage2Items.BigGold);
            Assert.AreEqual(1, rc.MissingNextBars);
            Assert.IsFalse(rc.NextDeal());
            S2.GiveBar(rc);
            Assert.AreEqual(0, rc.MissingNextBars);
            Assert.IsTrue(rc.NextDeal(), "천이나 납을 강제하지 않는다");
            Assert.IsFalse(rc.BarShortageWarning);
        }
    }
}
