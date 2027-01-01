using System.Linq;
using NUnit.Framework;
using RiggedScale.Tests;

namespace RiggedScale.Core.Tests
{
    public class BellInspectionTests
    {
        static RunController Covered(bool cloth = true, bool duels = true)
        {
            var run = S2.FullCampaign(20261220u);
            run.DuelsEnabled = duels;
            S2.ToPlacement(run);
            run.Tick(.6f);
            void Put(int item, int col, int row = 0, bool turned = false) =>
                Assert.True(run.TryPlace(item, col, row, turned, 1, out var why), why);
            Put(1,2);
            Put(2,1,2,true);
            Put(3,0);
            Put(4,1);
            if (cloth) Put(5,0);
            return run;
        }

        static string Desk(RunController run, bool bell = true)
        {
            string text = null;
            foreach (var size in HudLint.Sizes.Concat(new[] { new[] {844,390}, new[] {667,375} }))
            {
                var bad = HudLint.Look(run, size, (v,h) =>
                {
                    v.panZoom = true;
                    v.touch = size[0] < 960;
                    v.lockLevel = LockOn.Locked;
                }, 1f, out var hud, out _);
                Assert.IsEmpty(bad, string.Join("\n",bad));
                Assert.AreEqual(bell, hud.g.hits.Any(x => x.act == HudAct.Bell && x.on));
                text = string.Join("\n", hud.g.draws.Select(x => x.text));
            }
            return text;
        }

        static string Tutor(RunController run)
        {
            var v = new HudView {rc = run, lockLevel = LockOn.Locked};
            var voice = new VoiceDirector();
            for (int i = 0; i < 18; i++) voice.Tick(v, .1f);
            return voice.Current?.Id;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void APreventableLiftHasOneWarningAndARealResponse(bool defend)
        {
            var run = Covered();
            StringAssert.Contains("천을 들춘다!",Desk(run));
            Assert.AreEqual("narrator_tutorial_ready",Tutor(run));
            Assert.AreEqual(Raid.None,run.Threat);
            Assert.Zero(run.TargetUid);
            Assert.True(run.RingBell(out _));
            Assert.AreEqual(Raid.Lift,run.Threat);
            Assert.AreEqual(5,run.TargetUid);
            Assert.False(run.ReadTrick);
            if (defend) Assert.True(run.TryDistract());
            S2.TickUntil(run, () => run.State == DealState.CollapseJudge);
            Assert.AreEqual(300,run.StepIndex);
            Assert.AreEqual(!defend,run.ClothStripped);
            Assert.AreEqual(defend ? 0 : 2, run.Result.exposedCount);
        }

        [Test]
        public void SeeingClothAgainPredictsTheSameRememberedMoveAsTheBoss()
        {
            var run = Covered();
            run.memory.dealsInRun[4] = 2;
            StringAssert.Contains("천을 또 노린다!",Desk(run));
            Assert.False(run.ReadTrick, "a preview cannot resolve the inspection");
            Assert.True(run.RingBell(out _));
            Assert.True(run.ReadTrick);
            Assert.AreEqual(Raid.Lift,run.Threat);
        }

        [TestCase(true,false,false)]
        [TestCase(false,true,false)]
        [TestCase(true,true,true)]
        public void NoPhantomHandsForDisabledDuelsBarePansOrTheBlindInspector(bool cloth, bool duels, bool blind)
        {
            var run = Covered(cloth,duels);
            run.boss.noExposure = blind;
            StringAssert.DoesNotContain("천을 들춘다!",Desk(run));
            Assert.AreNotEqual("narrator_tutorial_ready",Tutor(run));
            Assert.True(run.RingBell(out _));
            Assert.AreEqual(!duels ? Raid.None : blind ? Raid.Listen : Raid.Tap, run.Threat);
        }

        [Test]
        public void FewerVisibleBarsKeepTheirOwnGateEvenWithTooManyMarks()
        {
            var run = Covered();
            Assert.True(run.RemoveFromPan(2));
            run.bag.Find(3).trace = run.boss.traceVoidAt;
            string desk = Desk(run,false);
            StringAssert.DoesNotContain("즉시 파기",desk);
            StringAssert.DoesNotContain("3초를 버티면",desk);
            Assert.False(run.RingBell(out var why));
            StringAssert.Contains("금괴",why);
            Assert.AreEqual(DealState.Placement,run.State);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReinforcedInspectionStripsTheClothEvenWhenDistracted(bool duels)
        {
            var run = Covered(duels:duels);
            run.memory.inspectTags = ItemTag.Conceal;
            run.bag.Find(3).trace = run.boss.traceUncoverAt - 1;
            Assert.AreEqual(1,run.InspectBonusNow);
            string desk = Desk(run);
            StringAssert.Contains("천 강제 공개",desk);
            StringAssert.DoesNotContain("천을 들춘다!",desk);
            StringAssert.DoesNotContain("3초를 버티면",desk);
            Assert.AreEqual("narrator_tutorial_marks",Tutor(run));
            Assert.True(run.RingBell(out _));
            Assert.AreEqual(run.boss.traceUncoverAt,run.TraceSumAtBell);
            Assert.AreEqual(duels,run.TryDistract());
            S2.TickUntil(run, () => run.Phase == CountdownPhase.Running);
            Assert.True(run.ClothStripped);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ATrailThatVoidsBeforeAnyScaleStepOverridesTheGreenBell(bool cloth)
        {
            var run = Covered(cloth);
            run.bag.Find(3).trace = run.boss.traceVoidAt;
            string desk = Desk(run);
            StringAssert.Contains("흔적 " + run.boss.traceVoidAt + " · 즉시 파기",desk);
            StringAssert.DoesNotContain("3초를 버티면",desk);
            Assert.AreNotEqual("narrator_tutorial_ready",Tutor(run));
            Assert.True(run.RingBell(out _));
            Assert.False(run.CanDistract);
            S2.TickUntil(run, () => run.State == DealState.CollapseJudge);
            Assert.Zero(run.StepIndex);
            Assert.AreEqual(DealOutcome.Voided,run.Result.outcome);
        }
    }
}
