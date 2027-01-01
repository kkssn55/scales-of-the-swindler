using System;
using System.Linq;
using NUnit.Framework;
using RiggedScale.Tests;

namespace RiggedScale.Core.Tests
{
    public class StampFeedbackTests
    {
        sealed class TestBeam : IScaleSolver
        {
            readonly Func<int, float> at;
            public TestBeam(Func<int, float> at) { this.at = at; }
            public float ThetaDeg { get; private set; }
            public void Begin(ScaleModel model, float rustyInertiaMul) { ThetaDeg = 0; }
            public float Step(int step) => ThetaDeg = at(step);
        }

        static RunController Begin(Func<int, float> at, bool entire = false, bool duel = false)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(),
                20261220u, new TestBeam(at));
            rc.DuelsEnabled = duel;
            rc.StartRun();
            rc.Tick(3f);
            if (entire) rc.boss.judgeMode = JudgeMode.WholeCountdown;
            void Put(string id, int x, int y, bool turn = false)
            {
                var item = rc.bag.items.First(k => k.data.id == id && !rc.layout.IsPlaced(k.uid));
                Assert.IsTrue(rc.TryPlace(item.uid, x, y, turn, 1, out string error), error);
            }
            Put(PrototypeContent.Cloth, 0, 0);
            Put(PrototypeContent.FakeGold, 2, 0);
            Put(PrototypeContent.FakeGold, 1, 2, true);
            Put(PrototypeContent.Lead, 0, 0);
            Put(PrototypeContent.Lead, 1, 0);
            Assert.IsTrue(rc.RingBell(out string why), why);
            return rc;
        }

        static void To(RunController rc, int samples)
        {
            for (int n = 0; n < 700 && rc.recorder.Count < samples && rc.State == DealState.Countdown; n++)
                rc.Tick(.01f);
            Assert.AreEqual(samples, rc.recorder.Count);
        }

        static string Text(RunController rc)
        {
            HudLint.Look(rc, HudLint.Sizes[0], null, 12f, out Hud hud, out _);
            return string.Join(" / ", hud.g.draws.Where(d => d.kind == HudKind.Text).Select(d => d.text));
        }

        [Test]
        public void OneBadStepBetweenClicksIsStillAMissAfterTheBeamReturns()
        {
            var rc = Begin(s => s == 263 ? -3.2f : .1f);
            To(rc, 265);
            var display = Text(rc);
            To(rc, 300);
            Assert.AreEqual(DealOutcome.Unlevel, rc.Result.outcome);
            Assert.AreEqual(.1f, rc.Result.finalDeg);
            StringAssert.DoesNotContain("버텨!", display);
            StringAssert.Contains("이탈", display);
        }

        [TestCase(150, 100)]
        [TestCase(270, 220)]
        [TestCase(300, 250)]
        [TestCase(330, 280)]
        [TestCase(300, 275)]
        public void NeverLightAFutureClickOrPeekAtAnUnseenSample(int steps, int start)
        {
            var clip = new ReplayClip { steps = steps, countdownSteps = steps, stampStartStep = start };
            int total = 0;
            for (int s = 0; s < steps; s++)
            {
                var past = clip.StampAt(s);
                Assert.IsFalse(past.HeardTick(s, steps, start));
                Assert.AreEqual(total, past.LitTicks(steps, start));
                if (StampTicks.IsTickStep(s, steps, start)) total++;
            }
            Assert.AreEqual(total, StampTicks.Count(steps, start));
            Assert.AreEqual(total, clip.StampAt(steps).LitTicks(steps, start));
            if (steps - start == 50) Assert.AreEqual(4, total);
            clip.thetaDeg[start - 1] = 5f;
            clip.thetaDeg[start + 13] = 3.011f;
            Assert.IsFalse(clip.StampAt(start + 13).Missed);
            var reading = clip.StampAt(steps);
            Assert.AreEqual(start + 13, reading.FirstMiss);
            Assert.AreEqual(1, reading.LitTicks(steps, start));
            Assert.IsTrue(reading.HeardTick(start + 10, steps, start));
            Assert.IsFalse(reading.HeardTick(start + 20, steps, start));
            clip.steps = start + 12;
            Assert.IsFalse(clip.StampAt(steps + 200).Missed);
            clip.judgeWholeCountdown = true;
            Assert.AreEqual(start - 1, clip.StampAt(steps).FirstMiss);
            Assert.AreEqual(0, clip.StampAt(steps).LitTicks(steps, start));
        }

        [Test]
        public void WholeCountdownStillRemembersAnEarlyTilt()
        {
            var rc = Begin(s => s == 9 ? 4f : 0f, true);
            To(rc, 277);
            StringAssert.Contains("첫 이탈 0.10초", Text(rc));
            To(rc, 300);
            Assert.AreEqual(DealOutcome.Unlevel, rc.Result.outcome);
            Assert.AreEqual(4f, rc.Result.windowMaxDeg);
            Assert.AreEqual(0, rc.CurrentStamp.LitTicks(300,250));
        }

        [Test]
        public void MissOnTickCannotRingAndRetryForgetsIt()
        {
            var rc = Begin(s => s == 270 ? -3.2f : .1f);
            To(rc, 300);
            Assert.IsFalse(rc.CurrentStamp.HeardTick(270, 300, 250));
            Assert.IsFalse(rc.CurrentStamp.HeardTick(280, 300, 250));
            Assert.AreEqual(1, rc.CurrentStamp.LitTicks(300, 250));
            rc.Tick(.7f);
            StringAssert.Contains("첫 이탈 2.71초", Text(rc));
            StringAssert.Contains("내 쪽 3.20°", Text(rc));
            Assert.IsTrue(rc.CanRewind);
            rc.RequestRewind();
            rc.Tick(.02f);
            Assert.AreEqual(CountdownPhase.RewindPlayback, rc.Phase);
            rc.Tick(rc.RewindPlaybackSec + .05f);
            Assert.AreEqual(DealState.Placement,rc.State);
            Assert.AreEqual(0,rc.CurrentStamp.Samples);
            Assert.IsFalse(rc.CurrentStamp.Missed);
            Assert.AreEqual(0,rc.CurrentStamp.LitTicks(300,250));
            rc.SetSolver(new TestBeam(s => -3.01f));
            Assert.IsTrue(rc.RingBell(out var error), error);
            To(rc, 295);
            Assert.AreEqual(4,rc.CurrentStamp.LitTicks(300,250));
            StringAssert.DoesNotContain("이탈",Text(rc));
            To(rc, 300);
            Assert.AreEqual(DealOutcome.Success,rc.Result.outcome);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GuardAndGoldPromptsCannotInviteAWagerAfterItsWindow(bool touch)
        {
            var rc = Begin(s => s < 263 ? 0f : 3.2f, duel:true);
            To(rc, 5);
            Assert.IsTrue(rc.TryDistract());
            To(rc, 65);
            Assert.IsTrue(rc.InGold);
            Assert.IsTrue(rc.TrySleight());
            To(rc, rc.HandEnd(true)-1);
            Assert.IsTrue(rc.HasGoldAhead);
            Assert.IsTrue(rc.InGold);
            To(rc, rc.HandEnd(true));
            Assert.That(rc.CanSleight && !rc.InGold && !rc.HasGoldAhead);
            var text = Text(rc);
            StringAssert.Contains("멈춰!",text);
            StringAssert.DoesNotContain("이제 금빛 칸",text);
            StringAssert.DoesNotContain("한 번 더",text);
            To(rc, 265);
            StringAssert.Contains("수평 이탈",Text(rc));
            StringAssert.Contains("보너스 0G",Text(rc));
            StringAssert.DoesNotContain("성사하면",Text(rc));
            Assert.AreEqual(10,rc.PocketG);
            for (int i = 0; i < 2; i++)
            {
                foreach (var size in HudLint.Sizes.Concat(new[] { new[] {844,390}, new[] {667,375} }))
                {
                    var errors = HudLint.Look(rc,size,(v,h) => { v.touch=touch; v.reduceMotion=touch; v.captions=true; },8f);
                    Assert.IsEmpty(errors, string.Join("\n", errors));
                }
                if (i == 0) { To(rc,300); rc.Tick(.85f); }
            }
        }

        [Test]
        public void SkippingTheOptionalGoldLeavesOnlyTheActualHoldInstruction()
        {
            var rc = Begin(s => 0f, duel:true);
            To(rc, 5);
            Assert.IsTrue(rc.TryDistract());
            To(rc, rc.HandEnd(false));
            StringAssert.Contains("기회 끝!",Text(rc));
            To(rc, 260);
            string text = Text(rc);
            StringAssert.DoesNotContain("금빛 칸",text);
            StringAssert.Contains("마지막 0.5초",text);
        }

        [Test]
        public void AnApproachOutsideTheBandIsAWarningUntilTheFirstJudgedStep()
        {
            var rc = Begin(s => s == 249 ? 3.4f : 0f);
            To(rc,250);
            StringAssert.Contains("주의!",Text(rc));
            StringAssert.DoesNotContain("버텨!",Text(rc));
            StringAssert.DoesNotContain("이탈",Text(rc));
            To(rc,251);
            StringAssert.Contains("버텨!",Text(rc));
            To(rc,300);
            Assert.AreEqual(DealOutcome.Success,rc.Result.outcome);
        }

        [Test]
        public void SuccessfulBoundaryDoesNotShowFailure()
        {
            var rc = Begin(s => s < 250 ? 7f : 3.009f);
            To(rc, 275);
            var display = Text(rc);
            To(rc, 300);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            StringAssert.Contains("버텨!", display);
        }
    }
}
