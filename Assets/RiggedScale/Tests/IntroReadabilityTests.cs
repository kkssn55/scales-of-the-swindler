using System;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using RiggedScale.Tests;
using static RiggedScale.Core.Tests.BossAIStateTests;

namespace RiggedScale.Core.Tests
{
    public class IntroReadabilityTests
    {
        static RunController Intro(int act, int round, BossActionKind offer = BossActionKind.RaiseStake)
        {
            var rc = Fresh();
            rc.rules.Quicken();
            rc.DebugJumpToAct(act - 1);
            for (int n = 1; n < round; n++)
            {
                rc.DebugSetSuspicion(0);
                S2.ForfeitDeal(rc);
                if (n == round - 1) Assert.True(rc.TryOfferBossAction(rc.DealNumber, new BossAction(offer, 2), out _));
                Next(rc);
            }
            return rc;
        }

        static string Kg(float x) => x.ToString("0.0#", CultureInfo.InvariantCulture) + "kg";

        [TestCase(704, 396, false)]
        [TestCase(800, 600, true)]
        [TestCase(844, 390, true)]
        [TestCase(1280, 720, false)]
        public void EveryLandingHasOneIncrementAndAnAccurateTotal(int w, int h, bool calm)
        {
            // At 1.3 s, the 9 weights of deal 20 land only 116 ms apart.
            var rc = Intro(5, 4);
            float sum = 0f;
            for (int i = 0; i < rc.Round.weights.Length; i++)
            {
                rc.Tick(BossChoreography.WeightLandSec(rc, i) + .025f - rc.StateTime);
                sum += rc.Round.weights[i].massKg;
                HudLint.Look(rc, new[] { w, h }, (v, _) => { v.reduceMotion = calm; v.touch = true; },
                    1f, out var hud, out _);
                var labels = hud.g.draws.Where(d => d.text != null && d.text.EndsWith("kg", StringComparison.Ordinal)).ToArray();
                var plus = labels.Where(d => d.text.StartsWith("+", StringComparison.Ordinal)).ToArray();
                Assert.AreEqual(1, plus.Length, "impact " + i);
                Assert.AreEqual("+" + Kg(rc.Round.weights[i].massKg), plus[0].text);
                Assert.True(labels.Any(d => d.text == "총 " + Kg(sum)), "no total for impact " + i);
                if (calm) Assert.AreEqual(1f, plus[0].zoom);
            }
            S2.ToPlacement(rc);
            rc.Tick(.35f); // Let the placement meter slide in.
            HudLint.Look(rc, new[] { w, h }, null, 1f, out var board, out _);
            Assert.True(board.g.draws.Any(d => d.text == "보스 " + Kg(sum)));
            Assert.False(board.g.draws.Any(d => d.text?.StartsWith("+", StringComparison.Ordinal) == true && d.text.EndsWith("kg", StringComparison.Ordinal)));
        }

        [TestCase(320, 180)]
        [TestCase(568, 320)]
        [TestCase(704, 396)]
        [TestCase(800, 600)]
        [TestCase(844, 390)]
        [TestCase(1920, 1080)]
        public void EvenAtPeakZoomAllTwentyDealsHaveRoomForBothValues(int w, int h)
        {
            for (int act = 1; act <= 5; act++)
            for (int round = 1; round <= 4; round++)
            {
                var rc = Intro(act, round);
                for (int i = 0; i < rc.Round.weights.Length; i++)
                {
                    rc.Tick(BossChoreography.WeightLandSec(rc, i) + .001f - rc.StateTime);
                    HudLint.Look(rc, new[] { w, h }, null, 1f, out var hud, out var view);
                    var total = hud.g.draws.Single(d => d.text?.StartsWith("총 ", StringComparison.Ordinal) == true);
                    var delta = hud.g.draws.Single(d => d.text?.StartsWith("+", StringComparison.Ordinal) == true &&
                        d.text.EndsWith("kg", StringComparison.Ordinal));
                    // HudLint checks stationary words. The latest weight is still growing here.
                    float x0 = delta.px + (delta.x - delta.px) * delta.zoom;
                    Assert.Greater(total.x, 0f);
                    Assert.Greater(x0, total.x + total.w + 4f);
                    Assert.Less(x0 + delta.w * delta.zoom, view.w * .5f);
                    Assert.Less(total.y + total.h * .15f, view.h * .69f);
                }
            }
        }

        [TestCase(800, 600, false)]
        [TestCase(1024, 768, true)]
        [TestCase(568, 320, false)]
        [TestCase(704, 396, true)]
        [TestCase(844, 390, true)]
        [TestCase(1920, 1080, false)]
        public void VerdictCaptionsClearBothPlatesWithoutLosingText(int w, int h, bool touch)
        {
            var rc = Intro(5, 4);
            Resolve(rc);
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            HudLint.Look(rc, new[] { w, h }, (v, _) => v.touch = touch, 1f, out var hud, out var view);
            int hits = hud.g.hits.Count;
            var lines = Enumerable.Range(0, Dialogue.Count).Select(Dialogue.At).Where(l => l.Category == "judge");
            foreach (var line in lines)
            {
                view.spoken = line;
                foreach (string text in new[] { line.Text.Split('.')[0] + ".", line.Text, new string('금', 60) })
                {
                    view.spokenText = text;
                    hud.Build(view, 0f);
                    Assert.AreEqual(hits, hud.g.hits.Count);
                    var list = hud.g.draws;
                    int speaker = list.FindLastIndex(d => d.kind == HudKind.Text && d.text == line.Name);
                    Assert.Greater(speaker, 0);
                    var panel = list[speaker - 1];
                    Assert.AreEqual(HudKind.Box, panel.kind);
                    var plates = list.Take(speaker - 1).Where(b => b.kind == HudKind.Box && b.h == 92 && (b.w == 372 || b.w == 330)).ToArray();
                    Assert.AreEqual(2, plates.Length);
                    foreach (var b in plates)
                        Assert.True(panel.x >= b.x + b.w + 8 || b.x >= panel.x + panel.w + 8 || panel.y >= b.y + b.h + 8,
                            $"{line.Id} {panel.x},{panel.y} + {panel.w} crosses plate {b.x},{b.y} + {b.w}");
                    var rows = list.Skip(speaker + 1).Where(x => x.kind == HudKind.Text).ToArray();
                    Assert.AreEqual(text.Replace(" ", ""), string.Concat(rows.Select(x => x.text)).Replace(" ", ""), line.Id);
                    Assert.True(panel.x >= 0 && panel.x + panel.w <= view.w && panel.y >= 0 && panel.y + panel.h <= view.h);
                }
            }
        }

        [TestCase(800, 600, BossActionKind.RaiseStake)]
        [TestCase(1024, 768, BossActionKind.ExtendCountdown)]
        [TestCase(704, 396, BossActionKind.RaiseStake)]
        [TestCase(1280, 720, BossActionKind.ExtendCountdown)]
        public void OfferNeverCoversTheTwoTopPlates(int w, int h, BossActionKind action)
        {
            var rc = Intro(5, 4, action);
            rc.Tick(.78f);
            HudLint.Look(rc, new[] { w, h }, (v, _) => v.touch = true, 1f, out var hud, out _);
            var list = hud.g.draws;
            var mark = list.Single(d => d.text == "보스의 조건");
            var offer = list.Last(b => b.kind == HudKind.Box && b.w > 372 && b.x < mark.x && b.y < mark.y && b.y + b.h > mark.y);
            var plates = list.Where(b => b.kind == HudKind.Box && b.h == 92 && (b.w == 372 || b.w == 330)).ToArray();
            Assert.AreEqual(2, plates.Length);
            foreach (var b in plates)
                Assert.True(offer.x >= b.x + b.w || b.x >= offer.x + offer.w || offer.y >= b.y + b.h,
                    $"offer {offer.x},{offer.y} + {offer.w} covers plate {b.x},{b.y} + {b.w}");
        }
    }
}
