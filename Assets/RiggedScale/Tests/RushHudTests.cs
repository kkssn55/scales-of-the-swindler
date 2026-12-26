using System;
using System.Linq;
using NUnit.Framework;
using RiggedScale.Core;

namespace RiggedScale.Tests
{
    public class RushHudTests
    {
        static RunController NewTable(RushRun table)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules().Quicken(), 20261220, null);
            rc.StartRush(table);
            Assert.AreEqual("", rc.SaveDeal());
            rc.Tick(rc.DealIntroSec);
            rc.Tick(.55f);
            return rc;
        }

        [TestCase(1280, 720, false)]
        [TestCase(1024, 768, false)]
        [TestCase(844, 390, true)]
        [TestCase(667, 375, true)]
        public void ReadableAndClickableAcrossTheWholeArcade(int w, int h, bool touch)
        {
            var t = new RushRun();
            foreach (bool miss in new[] { true, false, false, false, false, true, false })
            {
                var rc = NewTable(t);
                void Check(string part, HudAct button = HudAct.None, bool pause = false)
                {
                    var bad = HudLint.Look(rc, new[] { w, h }, (v, ui) => {
                        v.touch = touch;
                        v.captions = true;
                        v.paused = pause;
                        v.muted = true;
                        v.panZoom = part == "close";
                    }, 12f, out Hud hud, out HudView view);
                    string where = t.Stage + " / " + part + " / " + w;
                    Assert.IsEmpty(bad, where + " " + string.Join("\n", bad));
                    if (button == HudAct.None) return;
                    var hit = hud.g.hits.FirstOrDefault(b => b.act == button && b.on);
                    Assert.True(hit.on, where + " " + button);
                    var got = hud.g.At(hit.x + hit.w * .5f, hit.y + hit.h * .5f);
                    Assert.AreEqual(button, got.act, where);
                }
                Check("help", HudAct.Assist);
                Check("menu", HudAct.Resume, true);
                int moves = 0;
                while (!rc.CanRingBell(out _) && moves++ < 7) Assert.True(rc.AssistRush());
                rc.Tick(.6f);
                Check("close", HudAct.Bell);
                Assert.True(rc.RingBell(out _));
                rc.Tick(.28f);
                Check("inspection", HudAct.Distract);
                for (int step = 0; step < 400 && rc.State == DealState.Countdown; step++)
                {
                    if (rc.CounterNow && !miss)
                    {
                        Check("counter", HudAct.Distract);
                        Assert.True(rc.TryDistract());
                    }
                    if (rc.StepIndex == 74 || rc.StepIndex == 194) Check("gold");
                    rc.Tick(.01f);
                }
                if (miss)
                {
                    Assert.True(rc.InFall);
                    rc.Tick(.83f);
                    Check("threat", HudAct.SkipFall);
                    rc.Tick(1.2f);
                    Check("cut", HudAct.SkipFall);
                    rc.Tick(2f);
                }
                else rc.Tick(1.2f);
                Check("receipt", miss ? HudAct.Again : t.Cleared ? HudAct.Door : HudAct.Raise);
                t = t.Next(true);
            }
            Assert.IsNull(t);
        }

        [Test]
        public void ManualMoveCanBeResetWithoutInventingPieces()
        {
            var rc = NewTable(new RushRun());
            var first = rc.layout.placed[0];
            var ids = rc.bag.items.Select(i => i.uid).ToArray();
            Assert.True(rc.TryMove(first.uid, 0, 0, false, 1, out _));
            Assert.AreEqual("추천 배치로 복구", rc.Rush.Hint(rc.layout));
            Assert.True(rc.AssistRush());
            Assert.False(rc.CanRingBell(out _));
            Assert.AreEqual(first.cell.x, rc.layout.placed[0].cell.x);
            Assert.AreEqual(first.uid, rc.layout.placed[0].uid);
            CollectionAssert.AreEqual(ids, rc.bag.items.Select(i => i.uid));
        }

        [Test]
        public void RepeatClothIsFasterAndReplaysRemoveItAtTheActualStep()
        {
            RunController Table(bool repeat)
            {
                var rc = NewTable(new RushRun());
                if (repeat) rc.memory.lastRoundTags = ItemTag.Conceal;
                for (int i = 0; i < 3; i++) Assert.True(rc.AssistRush());
                Assert.True(rc.RingBell(out _));
                return rc;
            }
            var first = Table(false);
            var later = Table(true);
            Assert.False(first.ReadTrick);
            Assert.True(later.ReadTrick);
            Assert.Less(later.StrikeStep, first.StrikeStep);
            for (int i = 0; i < 500 && later.State == DealState.Countdown; i++) later.Tick(.01f);
            Assert.AreEqual(later.StrikeStep, later.LiftStep);
            Assert.AreEqual(10, later.RaidPenalty);
            Assert.AreEqual(later.LiftStep, later.LastReplay.liftStep);
        }
    }

    public class CollectionTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void EffectsAreBoundedWithSilentEnds(bool abyss)
        {
            var wave = FxSynth.CollectionSound(abyss);
            Assert.AreEqual(0, wave[0]);
            Assert.AreEqual(0, wave[wave.Length - 1]);
            Assert.Greater(wave.Length, FxSynth.SampleRate);
            Assert.IsTrue(wave.All(a => Math.Abs(a) <= .95f));
            Assert.Greater(wave.Max(), .6f);
        }

        [Test]
        public void CollectionMeshesHaveValidVertices()
        {
            foreach (var m in new[] { Downfall.Pistol(), Downfall.Flash(), Downfall.Chain(), Downfall.Furnace(), Downfall.Lake(), Downfall.Ash() })
            {
                Assert.That(m.VertexCount, Is.InRange(60, 65000));
                Assert.True(m.tri.All(k => k >= 0 && k < m.VertexCount));
                Assert.True(m.pos.All(p => Math.Abs(p.x) + Math.Abs(p.y) + Math.Abs(p.z) < 10));
            }
        }
    }
}
