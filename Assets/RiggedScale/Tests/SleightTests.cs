using NUnit.Framework;
using RiggedScale.Tests;

namespace RiggedScale.Core.Tests
{
    public sealed class SleightTests
    {
        static RunController Ready(bool hide = true, bool level = true, JobKind job = JobKind.None)
        {
            var rc = S2.FullCampaign(20261220u);
            rc.SetJob(job);
            S2.ToPlacement(rc);
            bool Put(int uid, int x, int y, bool turn = false)
            {
                return rc.TryPlace(uid, x, y, turn, 1, out _);
            }
            Assert.IsTrue(Put(1, 2, 0) && Put(2, level ? 1 : 0, 2, true) && Put(3, 0, 0) && Put(4, 1, 0));
            if (hide) Assert.IsTrue(Put(5, 0, 0));
            Assert.IsFalse(rc.TrySleight());
            Assert.IsTrue(rc.RingBell(out string why), why);
            Assert.IsFalse(rc.TrySleight());
            rc.Tick(rc.rules.inspectionSec + .01f);
            Assert.AreEqual(CountdownPhase.Running, rc.Phase);
            return rc;
        }

        static void At(RunController rc, int step)
        {
            while (rc.State == DealState.Countdown && rc.StepIndex < step) rc.Tick(.01f);
            Assert.AreEqual(step, rc.StepIndex);
        }

        static DealResult Finish(RunController rc)
        {
            S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            var r = rc.Result;
            Assert.IsFalse(rc.TrySleight());
            Assert.AreEqual(300, rc.bag.cashG, "미확정 금액은 가방에 없다");
            Assert.IsTrue(rc.ConfirmResult());
            Assert.IsFalse(rc.ConfirmResult());
            Assert.IsFalse(rc.TrySleight());
            return r;
        }

        [Test]
        public void ProfilePreservesLegacyEndingsAndOnlyMintsOnTheFirstCommittedDouble()
        {
            var meta = MetaProgress.FromText("1,1,1,4,1,6,350,15");
            Assert.Zero(meta.bossCoins);
            Assert.AreEqual(3, meta.HighestCycle);
            Assert.AreEqual(15, meta.seenFates);
            for (int run = 0; run < 2; run++)
            {
                var rc = Ready();
                rc.BossCoins = meta.bossCoins;
                At(rc, 80);
                rc.TrySleight();
                At(rc, 220);
                rc.TrySleight();
                S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge);
                Assert.AreEqual(run == 0, rc.Result.newBossCoin);
                Assert.IsFalse(meta.Note(rc));
                Assert.AreEqual(run, meta.bossCoins);
                Assert.IsTrue(rc.ConfirmResult());
                Assert.AreEqual(run == 0, meta.Note(rc));
                Assert.IsFalse(meta.Note(rc));
                meta = MetaProgress.FromText(meta.ToText());
                Assert.AreEqual(1, meta.bossCoins);
                Assert.AreEqual(15, meta.seenFates);
                Assert.AreEqual(3, meta.HighestCycle);
                Assert.AreEqual(350, meta.bestPoints);
            }
            Assert.Zero(MetaProgress.FromText("0,0,0,0,0,0,0,0,-1").bossCoins);
            Assert.Zero(MetaProgress.FromText("0,0,0,0,0,0,0,0,bad").bossCoins);
            Assert.AreEqual(31, MetaProgress.FromText("0,0,0,0,0,0,0,0,63").bossCoins);
            Assert.Zero(BossCoin.Mask("unlisted"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(31)]
        public void PocketBookIsModalAndItsFiveCardsNeverEditTheRunOrTheProfile(int collected)
        {
            var rc = Ready();
            At(rc, 90);
            var sizes = new System.Collections.Generic.List<int[]>(HudLint.Sizes) { new[] { 844, 390 }, new[] { 390, 244 } };
            foreach (var size in sizes)
            {
                var bad = HudLint.Look(rc, size, (v, hud) => {
                    v.touch = size[0] < 960;
                    v.paused = true;
                    v.meta.bossCoins = collected;
                }, 12f, out var ui, out var view);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                void Click(HudAct act, int index = 0)
                {
                    var area = ui.g.hits.Find(h => h.act == act && h.a == index && h.on);
                    Assert.IsTrue(area.on, act.ToString());
                    float x = area.x + area.w * .5f, y = area.y + area.h * .5f;
                    Assert.IsTrue(ui.Press(x, y).Same(area));
                    Assert.IsTrue(HudCommands.Run(view, ui.Release(x, y)));
                    ui.Build(view, .04f);
                }
                Click(HudAct.CoinBook);
                Assert.IsTrue(view.coinBook);
                Assert.IsFalse(ui.g.hits.Exists(h => h.act == HudAct.Resume || h.act == HudAct.Sleight || h.act == HudAct.NewRun));
                for (int i = 0; i < 5; i++)
                {
                    Click(HudAct.PickCoin, i);
                    Assert.AreEqual(i, view.coinFocus);
                    var lint = HudLint.Check(ui.g, view.w, view.h);
                    Assert.IsEmpty(lint, string.Join("\n", lint));
                    Assert.AreEqual(collected, view.meta.bossCoins);
                }
                Click(HudAct.CloseCoins);
                Assert.IsTrue(view.paused && !view.coinBook);
                Assert.AreEqual(90, rc.StepIndex);
                Assert.AreEqual(300, rc.bag.cashG);
                view.paused = false;
                view.atDoor = true;
                ui.Build(view, .04f);
                Assert.AreEqual(collected == BossCoin.FullMask, ui.g.draws.Exists(d => d.text == "황금손"));
            }
        }

        [TestCase(59, Sleight.Missed)]
        [TestCase(60, Sleight.One)]
        [TestCase(143, Sleight.One)]
        [TestCase(144, Sleight.Missed)]
        public void FirstWindowIsHalfOpenAndUsesTheDisplayedStep(int step, Sleight hand)
        {
            var rc = Ready();
            At(rc, step);
            Assert.IsTrue(rc.TrySleight());
            Assert.AreEqual(hand, rc.Hand);
            Assert.IsFalse(rc.TrySleight());
        }

        [TestCase(0, 0, 0)]
        [TestCase(30, 0, 0)]
        [TestCase(96, 0, 10)]
        [TestCase(96, 191, 0)]
        [TestCase(96, 192, 30)]
        [TestCase(96, 245, 30)]
        [TestCase(96, 246, 0)]
        public void OnlyCommittedProfitChangesAndLootNeverMultipliesTheBonus(int first, int second, int bonus)
        {
            var rc = Ready();
            Assert.IsTrue(rc.QuietHand);
            if (first > 0)
            {
                At(rc, first);
                Assert.IsTrue(rc.TrySleight());
                Assert.IsFalse(rc.TrySleight(), "겹쳐 들어온 터치");
                if (second > 0)
                {
                    At(rc, second);
                    Assert.IsTrue(rc.TrySleight());
                    Assert.IsFalse(rc.TrySleight());
                    Assert.AreEqual(bonus > 0 ? Sleight.Double : Sleight.Dropped, rc.Hand);
                }
            }
            At(rc, 290);
            Assert.IsFalse(rc.TrySleight(), "끝난 기회는 다시 열리지 않는다");
            var r = Finish(rc);
            Assert.AreEqual(DealOutcome.Success, r.outcome);
            Assert.AreEqual(DealGrade.Perfect, r.grade);
            Assert.AreEqual(0, rc.Suspicion);
            Assert.AreEqual(bonus, r.sleightG);
            Assert.AreEqual(220 + bonus, r.payoutG);
            Assert.AreEqual(bonus == 30 ? 1 : 0, rc.BossCoins);
            Assert.AreEqual(r.payoutG, r.payoutDueG);
            Assert.AreEqual(r.payoutG, rc.Summary.totalPayoutG);
            Assert.AreEqual(r.payoutG, rc.LastReplay.payoutG);
            Assert.AreEqual(bonus, rc.LastReplay.sleightG);
            var replay = new Hud();
            replay.BuildReplay(new HudView { rc = rc }, rc.LastReplay, 11.2f, false, .05f);
            Assert.AreEqual(bonus > 0, replay.g.draws.Exists(d => d.text == "거래값에 슬쩍 " + bonus + "G 포함"));
            Assert.AreEqual(520 + bonus, rc.LastReplay.cashAfterG);
            Assert.AreEqual(520 + bonus, rc.bag.cashG);
            Assert.AreEqual(3, rc.MissingNextBars);
            Assert.IsFalse(rc.NextDeal());
            Assert.IsTrue(rc.TryPickLoot(0, out _));
            Assert.AreEqual(553 + bonus, rc.bag.cashG);
            Assert.IsFalse(rc.NextDeal());
            for (int i = 0; i < 3; i++) Assert.IsTrue(rc.TryBuy(S2.FakeGold, out _));
            Assert.IsTrue(rc.NextDeal());
            Assert.AreEqual(433 + bonus, rc.bag.cashG);
            Assert.AreEqual(Sleight.Waiting, rc.Hand);
            var saved = RunController.ResumeDeal(rc.SaveDeal(), Stage2Items.All(), Stage2Content.Campaign(), S2.Rules(), null, 1, false);
            Assert.IsNotNull(saved);
            Assert.AreEqual(433 + bonus, saved.bag.cashG);
            Assert.AreEqual(220 + bonus, saved.Summary.totalPayoutG);
            Assert.AreEqual(0, saved.PocketG);
        }

        [Test]
        public void HidingBothLeadsWidensTheSecondTargetButDoesNotEraseNormalSuspicion()
        {
            var covered = Ready();
            var open = Ready(false);
            Assert.IsFalse(open.QuietHand);
            Assert.Less(covered.HandStart(true), open.HandStart(true));
            Assert.Greater(covered.HandEnd(true), open.HandEnd(true));
            foreach (var rc in new[] { covered, open })
            {
                At(rc, 90);
                Assert.IsTrue(rc.TrySleight());
                At(rc, 199);
                Assert.IsTrue(rc.TrySleight());
            }
            Assert.AreEqual(250, Finish(covered).payoutG);
            Assert.AreEqual(220, Finish(open).payoutG);
            Assert.AreEqual(40, open.Suspicion);
        }

        [Test]
        public void ADoubleCannotRescueUnlevelGold()
        {
            var rc = Ready(level: false);
            At(rc, 90);
            rc.TrySleight();
            At(rc, 220);
            rc.TrySleight();
            Assert.AreEqual(30, rc.PocketG);
            var r = Finish(rc);
            Assert.AreEqual(DealOutcome.Unlevel, r.outcome);
            Assert.Zero(r.sleightG);
            Assert.Zero(rc.BossCoins);
            Assert.Zero(r.payoutG);
            Assert.Zero(rc.Summary.totalPayoutG);
            Assert.AreEqual(300, rc.bag.cashG);
        }

        [Test]
        public void RewindingAlsoReturnsTheCoins()
        {
            var rc = Ready();
            At(rc, 90);
            Assert.IsTrue(rc.TrySleight());
            Assert.AreEqual(10, rc.PocketG);
            rc.RequestRewind();
            Assert.IsFalse(rc.TrySleight());
            S2.ToPlacement(rc);
            Assert.Zero(rc.PocketG);
            Assert.Zero(rc.BossCoins);
            Assert.AreEqual(300, rc.bag.cashG);
            Assert.IsTrue(rc.RingBell(out _));
            Assert.AreEqual(220, Finish(rc).payoutG);
        }

        [TestCase(JobKind.None)]
        [TestCase(JobKind.Watchmaker)]
        public void ASlowFrameCannotSkipTheGoldOnEitherClock(JobKind job)
        {
            var rc = Ready(job: job);
            var hits = 0;
            while (rc.State == DealState.Countdown)
            {
                if (rc.InGold && rc.TrySleight()) hits++;
                rc.Tick(.75f);
            }
            Assert.AreEqual(2, hits);
            Assert.AreEqual(30, rc.Result.sleightG);
            Assert.AreEqual(job == JobKind.None ? 300 : 150, rc.Result.stepsRun);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HudFollowsTheSameHitWindowsOnPressAndReusesNeitherTap(bool phone)
        {
            var rc = Ready();
            var size = phone ? new[] { 844, 390 } : new[] { 1280, 720 };
            foreach (var step in new[] { 80, 210 })
            {
                At(rc, step);
                var bad = HudLint.Look(rc, size, (v, hud) => v.touch = phone, 1f, out var ui, out var view);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                var button = ui.g.hits.Find(h => h.act == HudAct.Sleight);
                Assert.IsTrue(button.on && button.press);
                Assert.GreaterOrEqual(button.h * HudLayout.Scale(size[0], size[1]), 44f);
                float x = button.x + button.w / 2, y = button.y + button.h / 2;
                int before = rc.PocketG;
                var press = ui.Press(x, y);
                Assert.IsTrue(press.Same(button));
                view.paused = true;
                HudCommands.Run(view, press);
                Assert.AreEqual(before, rc.PocketG);
                view.paused = false;
                Assert.IsTrue(HudCommands.Run(view, press));
                Assert.AreEqual(step == 80 ? 10 : 30, rc.PocketG);
                var release = ui.Release(x, y);
                Assert.IsTrue(release.act == HudAct.None || release.press);
            }
            S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge && rc.Result.committed);
            rc.Tick(1.3f);
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            foreach (var s in HudLint.Sizes)
            {
                var bad = HudLint.Look(rc, s, (v, hud) => v.touch = phone);
                Assert.IsEmpty(bad, string.Join("\n", bad));
            }
        }
    }
}
