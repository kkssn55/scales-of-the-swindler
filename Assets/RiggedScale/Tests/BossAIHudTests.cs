using System.Linq;
using NUnit.Framework;
using RiggedScale.Tests;
using static RiggedScale.Core.Tests.BossAIStateTests;

namespace RiggedScale.Core.Tests
{
    public class BossAIHudTests
    {
        [TestCase(0, 568, 320)]
        [TestCase(5, 568, 320)]
        [TestCase(5, 800, 600)]
        [TestCase(93, 1920, 1080)]
        public void CleanVerdictSeparatesNewSuspicionFromExistingRisk(int risk, int w, int h)
        {
            var rc = Fresh();
            rc.DebugSetSuspicion(risk);
            var r = Resolve(rc);
            Assert.AreEqual(0, r.suspicionAdded);
            Assert.AreEqual(risk, r.suspicionAfter);
            Assert.AreNotEqual(DealFeat.None, r.feats & DealFeat.Clean);
            rc.Tick(1.8f);
            HudLint.Look(rc, new[] { w, h }, (v, hud) => v.landed = 1f, 1f, out var screen, out _);
            var labels = screen.g.draws.Where(d => d.kind == HudKind.Text).Select(d => d.text).ToArray();
            CollectionAssert.Contains(labels, risk == 0 ? "아무도 의심하지 않는다" : "의심 " + risk + "% 유지");
            CollectionAssert.Contains(labels, "의심 +0");
            if (risk > 0) CollectionAssert.DoesNotContain(labels, "아무도 의심하지 않는다");
        }

        [TestCase(568, 320)]
        [TestCase(1920, 1080)]
        public void RepeatVerdictExplainsPreviousDealWithoutContradictingActCount(int w, int h)
        {
            var rc = Fresh();
            for (int i = 1; i <= 3; i++)
            {
                var result = Resolve(rc, S2.Ice);
                Assert.AreEqual(i, Read(rc).Uses(ItemTag.IceHeat));
                Assert.AreEqual(i > 1, result.lv1);
                rc.Tick(1.8f);
                HudLint.Look(rc, new[] { w, h }, (v, hud) => v.landed = 1f, 1f, out var screen, out _);
                var labels = screen.g.draws.Where(d => d.kind == HudKind.Text).Select(d => d.text).ToArray();
                Assert.AreEqual(i > 1, labels.Contains("직전 거래와 수법이 겹쳤다"));
                CollectionAssert.DoesNotContain(labels, "같은 수를 두 번 이어 썼다");
                if (i < 3) Next(rc);
            }
        }

        [TestCase(.016f)]
        [TestCase(.333f)]
        public void VerdictBalanceTracksTheCoinsWithoutASecondDelay(float dt)
        {
            var rc = Fresh();
            for (int i = 1; i <= 3; i++)
            {
                S2.ForfeitDeal(rc);
                if (i == 3) Assert.True(rc.TryOfferBossAction(3, new BossAction(BossActionKind.RaiseStake, 2), out _));
                Next(rc);
            }
            S2.ToPlacement(rc);
            rc.Tick(.6f);
            HudLint.Look(rc, new[] {800,600}, null, 1f, out var hud, out var v);
            int before = rc.bag.cashG;
            var result = Resolve(rc);
            Assert.AreEqual(660, result.payoutG);
            foreach (float landed in new[] {0f,.25f,.75f,1f})
            {
                v.landed = landed;
                hud.Build(v, dt);
                int expected = RewardShow.CashShown(rc.bag.cashG, result, landed, rc.TabG);
                var cash = hud.g.draws.Single(d => d.kind == HudKind.Text && d.h == 38f && d.text.EndsWith("G"));
                Assert.AreEqual(Hud.Money(expected), cash.text, "landed " + landed);
                if (landed == 0f) Assert.AreEqual(before, expected);
                if (landed == 1f) Assert.AreEqual(rc.bag.cashG, expected);
            }
        }

        [Test]
        public void CommittedSuspicionLabelAgreesOnTheFirstVisibleVerdictFrame()
        {
            var rc = Fresh();
            S2.ToPlacement(rc);
            rc.Tick(.6f);
            HudLint.Look(rc, new[] {800,600}, null, 1f, out var hud, out var v);
            int before = rc.Suspicion;
            Assert.True(rc.Forfeit());
            S2.TickUntil(rc, () => rc.Result.committed);
            Assert.AreNotEqual(before, rc.Result.suspicionAfter);
            // Forfeit commits immediately. Its plate only fades in after 0.6 s.
            rc.Tick(.75f);
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            hud.Build(v, .016f);
            Assert.True(hud.g.draws.Any(d => d.text == "의심"));
            Assert.True(hud.g.draws.Any(d => d.text == rc.Result.suspicionAfter + "%"));
        }

        [TestCase(568, 320)]
        [TestCase(800, 600)]
        [TestCase(844, 390)]
        [TestCase(1280, 720)]
        public void DealIntroAndReceiptAgreeWithTheNewStake(int w, int h)
        {
            var rc = Fresh();
            for (int i = 1; i <= 3; i++)
            {
                S2.ForfeitDeal(rc);
                if (i == 3) Assert.True(rc.TryOfferBossAction(3, new BossAction(BossActionKind.RaiseStake, 2), out _));
                Next(rc);
            }
            rc.Tick(.9f);
            var bad = HudLint.Look(rc, new[] { w, h }, (v, hud) =>
            {
                v.touch = w < 1000;
                v.spoken = Dialogue.Find("lender_intro_last");
            }, 1f, out var intro, out _);
            Assert.IsEmpty(bad, string.Join("\n", bad));
            Assert.True(intro.g.draws.Any(d => d.text == "보스의 조건"));
            Assert.True(intro.g.draws.Any(d => d.text != null && d.text.Contains("550G → 660G")));
            S2.ToPlacement(rc);
            rc.Tick(.8f);
            HudLint.Look(rc, new[] { w, h }, null, 1f, out var board, out _);
            Assert.True(board.g.draws.Any(d => d.text == "660G"));
            var r = Resolve(rc);
            Assert.AreEqual(660, r.payoutG);
            HudLint.Look(rc, new[] { w, h }, (v, hud) => v.landed = 1, 1f, out var result, out _);
            Assert.True(result.g.draws.Any(d => d.text == "+660G"));
            Assert.True(result.g.draws.Any(d => d.text != null && d.text.Contains("판돈 +20%")));
        }

        [TestCase(BossActionKind.RaiseStake, 120)]
        [TestCase(BossActionKind.LowerStake, 80)]
        [TestCase(BossActionKind.ExtendCountdown, 95)]
        public void ChangedRewardIsVisibleAcrossTheActBoundary(BossActionKind action, int percent)
        {
            var rc = Fresh();
            S2.ForfeitToSettlement(rc, 3000);
            var first = rc.acts[1].rounds[0];
            int expected = Money.CeilPercent(first.requiredBars * first.payoutPerBarG, percent);
            Assert.True(rc.TryOfferBossAction(4, new BossAction(action, 2), out _));
            Assert.AreEqual(expected, rc.NextPromisedGold);
            rc.Tick(2.5f);
            foreach (var size in HudLint.Sizes)
            {
                var bad = HudLint.Look(rc, size, null, 1f, out var receipt, out _);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                Assert.True(receipt.g.draws.Any(d => d.text != null && d.text.Contains("보스 조건 적용 " + Hud.Money(expected))));
            }
            Assert.True(rc.ContinueAfterSettlement());
            Assert.AreEqual(expected, rc.NextPromisedGold);
            Next(rc);
            Assert.AreEqual(expected, rc.PromisedGold);
            Assert.AreEqual(expected, Resolve(rc).payoutG);
        }

        [TestCase(1, 13, "1.3")]
        [TestCase(4, 18, "1.8")]
        public void PressureHelpKnockAndForfeitUseTheSameMultiplierAsTheJudge(int act, int cost, string multiplier)
        {
            var rc = Fresh();
            rc.DebugJumpToAct(act);
            S2.ForfeitDeal(rc);
            Assert.True(rc.TryOfferBossAction(rc.DealNumber, new BossAction(BossActionKind.SuspicionPressure), out _));
            Next(rc);
            rc.boss.forfeitAdd = 10;
            var notes = new System.Collections.Generic.List<string>();
            ItemText.BossNotes(rc, notes);
            Assert.Contains("의심이 " + multiplier + "배로 오른다", notes);
            notes.Clear();
            Hud.AboutBoss(rc.boss, rc.rules, notes, rc);
            Assert.Contains("의심이 " + multiplier + "배로 오른다", notes);
            notes.Clear();
            Hud.AboutBoss(new BossDef(), rc.rules, notes, rc);
            Assert.False(notes.Any(n => n.Contains("배로 오른다")));
            rc.Tick(.8f);
            S2.ToPlacement(rc);
            rc.Tick(1f);
            var bad = HudLint.Look(rc, new[] { 1280, 720 }, null, 1f, out var board, out _);
            Assert.IsEmpty(bad, string.Join("\n", bad));
            Assert.AreEqual(1, board.g.draws.Count(d => d.text != null && d.text.Contains("의심 증가량") && d.text.Contains("×" + multiplier)));
            Assert.False(board.g.draws.Any(d => d.text != null && d.text.Contains("배로 오른다")));
            Assert.AreEqual(Money.CeilPercent(rc.KnockAddNow, cost * 10), ItemText.Added(rc, rc.KnockAddNow));
            Assert.AreEqual(cost, ItemText.ForfeitCost(rc));
            S2.ForfeitDeal(rc);
            Assert.AreEqual(cost, rc.Result.suspicionAdded);
            Next(rc);
            Assert.AreEqual(rc.boss.suspicionMulPercent, rc.SuspicionPercent);
        }

        [TestCase(BossActionKind.ExtendCountdown, "3.3초")]
        [TestCase(BossActionKind.ShortenCountdown, "2.7초")]
        [TestCase(BossActionKind.SuspicionPressure, "×1.3")]
        [TestCase(BossActionKind.LowerStake, "-10%")]
        public void PersistentWatchAndAnotherOfferFitTogether(BossActionKind kind, string expected)
        {
            var rc = Fresh();
            rc.DebugJumpToAct(1);
            Resolve(rc, S2.Ice);
            Assert.True(rc.TryOfferBossAction(5, new BossAction(BossActionKind.WatchTag), out _));
            Next(rc);
            S2.ForfeitDeal(rc);
            Assert.True(rc.TryOfferBossAction(6, new BossAction(kind), out _));
            Next(rc);
            rc.Tick(.8f);
            foreach (var size in HudLint.Sizes)
            {
                var bad = HudLint.Look(rc, size, (v, hud) =>
                {
                    v.touch = true;
                    v.spoken = Dialogue.Find("appraiser_intro_third");
                }, 1f, out var intro, out _);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                Assert.True(intro.g.draws.Any(d => d.text != null && d.text.Contains("의심 +10")));
                Assert.True(intro.g.draws.Any(d => d.text != null && d.text.Contains(expected)));
            }
        }
    }
}
