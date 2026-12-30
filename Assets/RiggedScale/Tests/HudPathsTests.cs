using NUnit.Framework;
using RiggedScale.Core;
using RiggedScale.Core.Tests;

namespace RiggedScale.Tests
{
    public sealed class HudPathsTests
    {
        static RunController Game(int cycle)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), S2.Rules(), 20261220u, null);
            rc.SetCycle(cycle);
            rc.StartRun();
            return rc;
        }

#if RIGGEDSCALE_COMON
        static RunController LastOffer(BossActionKind kind,int cash,int suspicion)
        {
            var game = BossAIStateTests.Fresh();
            game.DebugJumpToAct(4);
            for (int i=0;i<2;i++)
            {
                BossAIStateTests.Resolve(game);
                BossAIStateTests.Next(game);
            }
            BossAIStateTests.Resolve(game,S2.Ice);
            Assert.True(game.TryOfferBossAction(19,new BossAction(kind,2),out var grant));
            Assert.AreEqual(kind,grant.Action.Kind);
            BossAIStateTests.Next(game);
            game.bag.cashG = cash;
            game.DebugSetSuspicion(suspicion);
            return game;
        }

        static RunController LastContract(BossActionKind kind,int cash,int suspicion,bool repeatWatch = true)
        {
            var game = LastOffer(kind,cash,suspicion);
            var r=BossAIStateTests.Resolve(game,kind == BossActionKind.WatchTag && repeatWatch ? S2.Ice : null);
            Assert.AreEqual(DealOutcome.Success,r.outcome);
            if (game.State == DealState.CollapseJudge) Assert.True(game.ConfirmResult());
            return game;
        }

        [TestCase(BossActionKind.ShortenCountdown,270,"2.7초",false)]
        [TestCase(BossActionKind.ExtendCountdown,330,"3.3초",false)]
        [TestCase(BossActionKind.ShortenCountdown,270,"2.7초",true)]
        [TestCase(BossActionKind.ExtendCountdown,330,"3.3초",true)]
        public void ClockDealShowsTheActualStampOnBothReceipts(BossActionKind kind,int steps,string duration,bool missed)
        {
            var rc = LastOffer(kind,0,0);
            // Larger swing in the middle. Only the very last step decides the miss.
            rc.SetSolver(new ScriptedSolver { script = s => s == 140 ? 4f :
                s == steps - 1 ? (missed ? -3.09f : -2.99f) : 0f });
            var r = BossAIStateTests.Resolve(rc);
            Assert.AreEqual(steps,r.stepsRun);
            Assert.AreEqual(missed ? DealOutcome.Unlevel : DealOutcome.Success,r.outcome);
            var peak = "도장 구간 최대 " + (missed ? "3.09°" : "2.99°");
            var time = "3.0초 → " + duration;
            rc.Tick(1f);
            foreach (var size in HudLint.Sizes)
            {
                var bad = HudLint.Look(rc,size,null,5f,out var hud,out _);
                Assert.IsEmpty(bad,string.Join("\n",bad));
                var copy = new System.Text.StringBuilder();
                foreach (var d in hud.g.draws) if (d.kind == HudKind.Text) copy.AppendLine(d.text);
                string text = copy.ToString();
                StringAssert.Contains(time,text);
                StringAssert.Contains(peak,text);
                Assert.AreEqual(!missed && steps == 330,text.Contains("보상 -5%"));
            }
            if (!missed) return;
            Assert.True(rc.ConfirmResult());
            Assert.AreEqual(Fate.Defaulted,rc.FinalFate);
            string map = RouteCopy(rc,rc.FinalFate);
            StringAssert.Contains(time,map);
            StringAssert.Contains(peak,map);
            StringAssert.Contains("수평 실패",map);
            StringAssert.DoesNotContain(time,RouteCopy(rc,Fate.Paid));
            Verify(rc);
        }

        [Test]
        public void ClockDealForfeitedBeforeTheBellHasNoStampOrCompletedTimer()
        {
            var rc = LastOffer(BossActionKind.ShortenCountdown,0,0);
            S2.ForfeitDeal(rc);
            Assert.AreEqual(0,rc.Result.stepsRun);
            string map = RouteCopy(rc,rc.FinalFate);
            StringAssert.DoesNotContain("2.7초",map);
            StringAssert.DoesNotContain("도장 구간 최대",map);
        }

        [TestCase(0)]
        [TestCase(2500)]
        public void FinalMapOnlyAttributesARealShortfallToTheExtraStake(int wallet)
        {
            var rc = LastContract(BossActionKind.RaiseStake,wallet,0);
            Assert.AreEqual(Fate.Paid,rc.FinalFate);
            string text = RouteCopy(rc,Fate.Paid);
            StringAssert.Contains("담판으로 +264G",text);
            int gap = rc.Settlement.mandatoryG - 1320 - wallet;
            if (wallet==0)
            {
                Assert.Greater(gap,0);
                StringAssert.Contains("상환에 " + gap + "G 부족",text);
            }
            else StringAssert.DoesNotContain("인상분을 빼면",text);
            StringAssert.DoesNotContain("담판으로",RouteCopy(rc,Fate.Caught));
            Verify(rc);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PaidWatchRecordsWhetherIChangedMethodsAndWhatActuallySettled(bool repeat)
        {
            var rc = LastContract(BossActionKind.WatchTag,1000,18,repeat);
            Assert.AreEqual(Fate.Paid,rc.FinalFate);
            Assert.IsTrue(rc.Result.committed);
            Assert.AreEqual(repeat,(rc.Terms.WatchedTag & rc.Result.tags)!=ItemTag.None);
            int risk = rc.Result.suspicionAfter, funds = rc.FundsG;
            string text = RouteCopy(rc,Fate.Paid);
            StringAssert.Contains(repeat ? "온도 조작 감시 +10%p" : "온도 조작 감시 회피",text);
            StringAssert.Contains("의심 " + risk + "%로 완납",text);
            StringAssert.DoesNotContain(repeat ? "감시 회피" : "감시 +10%p",text);
            StringAssert.DoesNotContain("감시를 빼면",text);
            StringAssert.DoesNotContain("온도 조작 감시",RouteCopy(rc,Fate.Caught,true));
            StringAssert.DoesNotContain("온도 조작 감시",RouteCopy(rc,Fate.Defaulted));
            Verify(rc);
            Assert.AreEqual(risk,rc.Result.suspicionAfter);
            Assert.AreEqual(funds,rc.FundsG);
        }

        [Test]
        public void FinalWatchExplainsThePreClampDifferenceAndDoesNotGuaranteeAWin()
        {
            var baseline = LastContract(BossActionKind.WatchTag,1000,0);
            int charge = baseline.Result.suspicionAdded;
            Assert.That(charge,Is.InRange(11,99));
            var rc = LastContract(BossActionKind.WatchTag,1000,103-charge);
            Assert.AreEqual(Fate.Caught,rc.FinalFate);
            Assert.AreEqual(100,rc.Suspicion);
            Assert.AreEqual(93,rc.RiskWithoutWatch);
            string text = RouteCopy(rc,Fate.Caught);
            StringAssert.Contains("온도 조작 감시 +10%p",text);
            StringAssert.Contains("감시를 빼면 의심 93%",text);
            StringAssert.Contains("얼음/열 감시",text);
            StringAssert.Contains("붉은 밑줄",text);
            StringAssert.DoesNotContain("천을 들출",text);
            StringAssert.DoesNotContain("붉은 밑줄",RouteCopy(rc,Fate.Paid));
            StringAssert.DoesNotContain("감시를 빼면",RouteCopy(rc,Fate.Paid));
            Verify(rc);
            var caughtAnyway = LastContract(BossActionKind.WatchTag,1000,99);
            Assert.AreEqual(100,caughtAnyway.RiskWithoutWatch);
            StringAssert.Contains("감시가 없어도 의심 100%",RouteCopy(caughtAnyway,Fate.Caught));
            StringAssert.Contains("감시만 피해서는 부족",RouteCopy(caughtAnyway,Fate.Caught));
            StringAssert.DoesNotContain("붉은 밑줄",RouteCopy(caughtAnyway,Fate.Caught));
        }
#endif

        [Test]
        public void MapDoesNotOpenOnAnUnsettledTrade()
        {
            var v = new HudView { rc = Game(1) };
            HudCommands.Run(v, new HudHit { act = HudAct.Route });
            Assert.IsFalse(v.route);
            Assert.IsFalse(v.routeSeen);
        }

        [Test]
        public void SixWindowSizesAndPhoneShowOnlyTheRightEnding([Values(false, true)] bool paid)
        {
            var rc = Game(1);
            rc.DebugJumpToAct(4);
            S2.ForfeitToSettlement(rc, paid ? 9999 : 0);
            Assert.AreEqual(paid ? Fate.Paid : Fate.Defaulted, rc.FinalFate);
            Verify(rc);
        }

        [Test]
        public void EarlyCaptureHasNoInventedDeals()
        {
            var rc = Game(1);
            S2.ToPlacement(rc);
            rc.DebugSetSuspicion(99);
            S2.ForfeitDeal(rc);
            Assert.AreEqual(Fate.Caught, rc.FinalFate);
            Verify(rc);
            Assert.AreEqual(DealOutcome.None, rc.PastDeal(2));
        }

        static string RouteCopy(RunController rc, Fate focus, bool remembered = false)
        {
            rc.Tick(RunController.FallDuration + .1f);
            HudLint.Look(rc, new[] { 640, 360 }, null, 12f, out var hud, out var v);
            if (remembered) v.meta.NoteFate(focus);
            Assert.True(HudCommands.Run(v, new HudHit { act = HudAct.Route }));
            Assert.True(HudCommands.Run(v, new HudHit { act = HudAct.InspectFate, a = (int)focus }));
            hud.Build(v, .016f);
            Assert.IsEmpty(HudLint.Check(hud.g, v.w, v.h));
            var text = new System.Text.StringBuilder();
            foreach (var d in hud.g.draws) if (d.kind == HudKind.Text) text.AppendLine(d.text);
            return text.ToString();
        }

        [TestCase(0, Fall.Muzzle, "총성")]
        [TestCase(4, Fall.Abyss, "사슬")]
        public void CaughtCopyMatchesTheFilmAndDoesNotClaimAnArrest(int act, Fall film, string clue)
        {
            var rc = Game(1);
            rc.DuelsEnabled = true;
            if (act > 0) rc.DebugJumpToAct(act);
            S2.ToPlacement(rc);
            rc.DebugSetSuspicion(99);
            S2.ForfeitDeal(rc);
            Assert.AreEqual(Fate.Caught, rc.FinalFate);
            Assert.AreEqual(film, rc.LossKind);
            var text = RouteCopy(rc, Fate.Caught);
            StringAssert.Contains(clue, text);
            StringAssert.DoesNotContain("수갑", text);
            StringAssert.DoesNotContain("종이 울리기도 전에", text);
            StringAssert.Contains("천", text);
            StringAssert.DoesNotContain("천으로 가리세요", text);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AFinalBreakExplainsDetectionEvenWhenTheBeamWasLevel(bool missed)
        {
            var rc = BossAIStateTests.Fresh();
            rc.DebugJumpToAct(4);
            S2.ToPlacement(rc);
            rc.bag.items.Clear();
            S2.PlaceEmptyBars(rc);
            var hook = S2.Give(rc,Stage2Items.UnderWeight);
            hook.durability = 1;
            S2.Place(rc,hook,"C2");
            if (missed) rc.SetSolver(new ScriptedSolver { script = i => 4f });
            rc.DebugSetSuspicion(73);
            var result = S2.RingAndResolve(rc);
            Assert.True(result.busted);
            Assert.True(rc.ConfirmResult());
            Assert.AreEqual(Fate.Caught,rc.FinalFate);
            rc.Tick(RunController.FallDuration + 1f);
            foreach (var size in HudLint.Sizes)
            {
                var bad = HudLint.Look(rc,size,null,8f,out var hud,out _);
                Assert.IsEmpty(bad,string.Join("\n",bad));
                var copy = new System.Text.StringBuilder();
                foreach (var d in hud.g.draws) if (d.kind == HudKind.Text) copy.AppendLine(d.text);
                StringAssert.Contains((missed ? "수평 실패" : "저울 통과") + "   ·   밑걸이 추 파손   ·   의심 100%",copy.ToString());
            }
            StringAssert.Contains("정비 때 수리",RouteCopy(rc,Fate.Caught));
            StringAssert.DoesNotContain("정비 때 수리",RouteCopy(rc,Fate.Paid));
        }

        [Test]
        public void CaughtCopyReservesHandcuffsForAnActualArrest()
        {
            var rc = Game(2);
            rc.bag.items.Clear();
            rc.DebugJumpToAct(1);
            S2.ForfeitToSettlement(rc, 900);
            rc.bag.items.Clear();
            for (int i = 0; i < 9; i++) S2.Give(rc, S2.Lead).trace = 1;
            Assert.True(rc.ContinueAfterSettlement());
            Assert.True(rc.ConfirmSearch());
            Assert.True(rc.Arrested);
            var text = RouteCopy(rc, Fate.Caught);
            StringAssert.Contains("감찰관", text);
            StringAssert.Contains("수갑", text);
            StringAssert.DoesNotContain("총성", text);
            StringAssert.DoesNotContain("종이 울리기도 전에", text);
        }

        [Test]
        public void AnOrdinarySearchRaisesSuspicionWithoutAnInspectorArrest()
        {
            var rc = Game(1);
            rc.rules.searchNoticePercent = 100;
            S2.ForfeitToSettlement(rc, 700);
            Assert.True(rc.ContinueAfterSettlement());
            Assert.AreEqual(MaintenancePhase.Tidy, rc.MaintPhase);
            rc.bag.items.Clear();
            for (int i = 0; i < 9; i++) S2.Give(rc, S2.Lead).trace = 1;
            rc.DebugSetSuspicion(90);
            Assert.True(rc.ConfirmSearch());
            Assert.AreEqual(Fate.Caught, rc.FinalFate);
            Assert.True(rc.LastSearch.busted);
            Assert.False(rc.Arrested);
            var text = RouteCopy(rc, Fate.Caught);
            StringAssert.Contains("가방", text);
            StringAssert.Contains("수색", text);
            StringAssert.DoesNotContain("수갑", text);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InspectingAnotherEndingNeverInventsHowThePlayerWasCaught(bool remembered)
        {
            var rc = Game(1);
            rc.DebugJumpToAct(4);
            S2.ForfeitToSettlement(rc, 9999);
            Assert.AreEqual(Fate.Paid, rc.FinalFate);
            var text = RouteCopy(rc, Fate.Caught, remembered);
            StringAssert.DoesNotContain("총성", text);
            StringAssert.DoesNotContain("수갑", text);
            StringAssert.DoesNotContain("사슬", text);
            StringAssert.Contains(remembered ? "들통난 수법" : "숨은 결말", text);
        }

        [Test]
        public void DefaultedCopyShowsTheAbyssAndTheReasonForLosingTheShop()
        {
            var rc = Game(1);
            rc.DuelsEnabled = true;
            rc.DebugJumpToAct(4);
            S2.ForfeitToSettlement(rc, 0);
            Assert.AreEqual(Fate.Defaulted, rc.FinalFate);
            Assert.AreEqual(Fall.Abyss, rc.LossKind);
            var text = RouteCopy(rc, Fate.Defaulted);
            StringAssert.Contains("사슬", text);
            StringAssert.Contains("상환", text);
        }

        [Test]
        public void NoSecretMapUntilTheLastCard()
        {
            var rc = Game(3);
            rc.bag.items.Clear();
            rc.DebugJumpToAct(4);
            for (int i = 0; i < 3; i++) { S2.ForfeitDeal(rc); Assert.IsTrue(S2.NextWithStock(rc)); }
            S2.ToPlacement(rc);
            S2.Place(rc, S2.Give(rc, Stage2Items.C4), "A3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "B3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "C3");
            Assert.IsTrue(rc.Detonate(out string why), why);
            Assert.AreEqual(Fate.None, rc.FinalFate);
            for (int i = 0; i < 300 && !rc.EndingReached; i++) rc.Tick(.1f);
            Assert.AreEqual(Fate.Free, rc.FinalFate);
            Verify(rc);
        }

        static void Verify(RunController rc)
        {
            var sizes = new System.Collections.Generic.List<int[]>(HudLint.Sizes) { new[] { 844, 390 }, new[] { 390, 244 } };
            foreach (var size in sizes)
            {
                HudLint.Look(rc, size, null, 12f, out var hud, out var v);
                Assert.IsTrue(HudCommands.Run(v, new HudHit { act = HudAct.Route }));
                Assert.IsTrue(v.route && v.routeSeen);
                Assert.AreEqual(rc.FinalFate, v.focusFate);
                Assert.AreEqual(HudAct.CloseRoute, HudCommands.Primary(v));
                int seen = v.meta.seenFates;
                for (int i = 1; i <= 4; i++)
                {
                    hud.Build(v, .016f);
                    var hit = hud.g.hits.Find(h => h.act == HudAct.InspectFate && h.a == i);
                    Assert.IsTrue(hit.on);
                    Assert.IsTrue(HudCommands.Run(v, hit));
                    Assert.AreEqual((Fate)i, v.focusFate);
                    Assert.AreEqual(seen, v.meta.seenFates);
                    hud.Build(v, .016f);
                    Assert.IsFalse(hud.g.hits.Exists(h => h.act == HudAct.SameSeed));
                    Assert.IsTrue(hud.g.hits.Exists(h => h.act == HudAct.NewRun));
                    var lint = HudLint.Check(hud.g, v.w, v.h);
                    Assert.IsEmpty(lint, string.Join(" / ", lint));
                }
                var coins = hud.g.hits.Find(h => h.act == HudAct.CoinBook && h.on);
                Assert.IsTrue(coins.on);
                HudCommands.Run(v, coins);
                hud.Build(v, .016f);
                Assert.IsTrue(v.coinBook && v.route);
                Assert.IsFalse(hud.g.hits.Exists(h => h.act == HudAct.NewRun || h.act == HudAct.InspectFate));
                Assert.AreEqual(HudAct.CloseCoins, HudCommands.Primary(v));
                HudCommands.Run(v, new HudHit { act = HudAct.CloseCoins });
                Assert.IsFalse(v.coinBook);
                Assert.IsTrue(v.route);
                Assert.AreEqual(Fate.Free, v.focusFate);
                Assert.AreEqual(seen, v.meta.seenFates);
                HudCommands.Run(v, new HudHit { act = HudAct.CloseRoute });
                Assert.IsFalse(v.route);
                Assert.IsTrue(v.routeSeen);
            }
        }
    }
}
