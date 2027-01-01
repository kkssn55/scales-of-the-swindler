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

        static void InspectionHud(RunController run, string expected, bool bonus = false)
        {
            var voice = new VoiceDirector();
            voice.Tick(new HudView { rc = run },0f);
            Assert.AreEqual("inspect",voice.Current?.Category);
            foreach (var size in HudLint.Sizes.Concat(new[] { new[] {844,390}, new[] {667,375} }))
            {
                bool touch = size[0] < 960;
                var bad = HudLint.Look(run,size,(v,h) =>
                {
                    v.touch = touch;
                    v.spoken = voice.Current;
                },1f,out var hud,out _);
                Assert.IsEmpty(bad,string.Join("\n",bad));
                var lines = hud.g.draws.Where(d => d.kind == HudKind.Text).Select(d => d.text).ToArray();
                string text = string.Concat(lines);
                Assert.AreEqual(1,lines.Count(x => x == voice.Current.Text), text);
                StringAssert.DoesNotContain("“",text);
                StringAssert.Contains(expected,text);
                Assert.AreEqual(bonus,text.Contains("+10G"),text);
                Assert.AreEqual(run.CanDistract,hud.g.hits.Any(x => x.act == HudAct.Distract && x.on));
                if (touch) Assert.False(lines.Any(x => x == "F" || x == "E"),text);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OnlyOneInspectionSubtitleAndTheNextUsableAction(bool cloth)
        {
            var run = Covered(cloth);
            Assert.True(run.RingBell(out _));
            InspectionHud(run,"역공");
            Assert.True(run.TryDistract());
            InspectionHud(run,"금빛 칸에서",true);
            S2.TickUntil(run,()=>run.Phase == CountdownPhase.Running);
            Assert.AreEqual(Raid.None,run.InspectionAtBell.Threat);
        }

        [TestCase(false,false)]
        [TestCase(true,false)]
        [TestCase(false,true)]
        [TestCase(true,true)]
        public void HighTraceOnlyWarnsAboutClothThatIsReallyThere(bool cloth, bool voids)
        {
            var run = Covered(cloth);
            run.bag.Find(3).trace = voids ? run.boss.traceVoidAt : run.boss.traceUncoverAt;
            var before = run.InspectionAtBell;
            Assert.True(run.RingBell(out _));
            Assert.AreEqual(before.Trace,run.InspectionAtBell.Trace);
            Assert.AreEqual(voids,run.InspectionAtBell.Voids);
            Assert.AreEqual(!voids && cloth,run.InspectionAtBell.ForcedLift);
            InspectionHud(run,voids ? "거래 파기" : cloth ? "천이 벗겨진다" : "역공");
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
            InspectionHud(run,"천이 벗겨진다");
            Assert.AreEqual(duels,run.TryDistract());
            InspectionHud(run,"천이 벗겨진다");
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
