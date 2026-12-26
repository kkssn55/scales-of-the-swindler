using System;
using System.Linq;
using NUnit.Framework;
using RiggedScale.Core;

namespace RiggedScale.Tests
{
    public class DealerPortraitTests
    {
        [TestCase("moneylender")]
        [TestCase("appraiser")]
        [TestCase("captain")]
        [TestCase("zealot")]
        [TestCase("devil")]
        public void EveryPortraitHasAnIndependentNeckAndCompleteGeometry(string dealer)
        {
            MeshData head = BossModels.Head(dealer), coat = BossModels.Coat(dealer);
            foreach (var part in new[] { head, coat })
            {
                Assert.That(part.VertexCount, Is.InRange(1000, 65534), dealer);
                Assert.AreEqual(part.VertexCount, part.nrm.Count);
                Assert.AreEqual(part.VertexCount, part.paint.Count);
                Assert.AreEqual(0, part.tri.Count % 3);
                Assert.True(part.tri.All(n => n >= 0 && n < part.VertexCount));
                Assert.True(part.pos.All(v => Math.Abs(v.x) < .46f && Math.Abs(v.y) < .89f && Math.Abs(v.z) < .46f));
                Assert.True(part.nrm.All(n => Math.Abs(V3.Len(n) - 1) < .015f));
                Assert.True(part.paint.All(c => c.rough >= 0 && c.rough <= 1 && c.glow >= 0 && c.glow < 20));
            }
            head.Bounds(out var low, out var high);
            Assert.Greater(low.y, .20f);
            Assert.Greater(high.y, .56f);
            Assert.Less(low.z, -.09f);
            Assert.Less((head.tri.Count + coat.tri.Count) / 3, 54000, dealer);
            TestContext.WriteLine(dealer + " " + (head.tri.Count + coat.tri.Count) / 3 + " triangles");
        }

        [TestCase("moneylender")]
        [TestCase("appraiser")]
        [TestCase("captain")]
        [TestCase("zealot")]
        [TestCase("devil")]
        public void PortraitFramingKeepsEveryHatHornAndMaskInsideThePicture(string id)
        {
            var head = BossModels.Head(id);
            float top = 1f, closest = 1f, edge = 1f;
            // 40 degrees is the tightest vertical FOV. Narrower views widen
            // it. 16:9 and phone landscape use this same upper edge.
            foreach (bool still in new[] { false, true })
            foreach (float elapsed in new[] { 0f, .18f, .35f, .48f, .91f, 1.15f })
            {
                var body = StagePose.Boss(.55f * V3.Step(0, .35f, elapsed), 0);
                var neck = body * DealerGaze.Entrance(id, elapsed, still);
                var frame = DealerGaze.Portrait(id, body.Point(DealerGaze.Face), elapsed / 1.15f, still);
                var forward = V3.Norm(V3.Sub(frame.target, frame.pos));
                var up = V3.Cross(forward, V3.Norm(V3.Cross(V3.Up, forward)));
                var right = V3.Cross(up, forward);
                float y0 = (float)Math.Tan(.5f * HudLayout.BaseFovDeg * V3.Deg);
                foreach (Vec3f p in head.pos)
                {
                    Vec3f d = V3.Sub(neck.Point(p), frame.pos);
                    float z = V3.Dot(d, forward);
                    closest = Math.Min(closest, z);
                    top = Math.Min(top, .5f - .5f * V3.Dot(d, up) / (z * y0));
                    edge = Math.Min(edge, .5f - .5f * Math.Abs(V3.Dot(d, right)) / (z * y0 * 1.33f));
                }
            }
            TestContext.WriteLine(id + " top " + top + " side " + edge + " depth " + closest);
            Assert.Greater(top, .012f, "The top of the head must clear the screen edge.");
            Assert.Greater(edge, .02f);
            Assert.Greater(closest, DealerGaze.Near + .02f);
        }

        [Test]
        public void TheGazeShowsWhatTheHandWillDoAndMatchesTheSavedCounter()
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules().Quicken(), 47, null);
            rc.StartRush(new RushRun());
            rc.Tick(rc.DealIntroSec);
            while (!rc.CanRingBell(out _)) Assert.True(rc.AssistRush());
            Assert.True(rc.RingBell(out _));
            for (int i = 0; i < 310 && !rc.CounterNow; i++) rc.Tick(.01f);
            Assert.True(rc.CounterNow);
            var neck = V3.Of(0, .434f, -.008f);
            Xform watch = DealerGaze.Live(rc, false, false, 1f);
            int n = rc.StepIndex;
            Assert.True(rc.TryDistract());
            for (int i = 0; i < 25; ++i) rc.Tick(.01f);
            int seen = rc.StepIndex;
            Xform turn = DealerGaze.Live(rc, false, false, 1f);
            Assert.Less(V3.Dist(neck, watch.Point(neck)), .00001f);
            Assert.Less(V3.Dist(neck, turn.Point(neck)), .00001f);
            Assert.Less(watch.z.x, -.23f);
            Assert.Greater(turn.z.x, .23f);
            Assert.AreEqual(5, rc.layout.placed.Count);
            for (int i = 0; i < 400 && rc.State == DealState.Countdown; ++i) rc.Tick(.01f);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            var clip = rc.LastReplay;
            Assert.AreEqual(n, clip.guardStep);
            Assert.AreEqual(Parry.Counter, clip.guard);
            var replay = DealerGaze.Replay(clip, ReplayCut.TimeOfStep(clip, seen) + .0001f);
            Assert.Less(V3.Dist(turn.z, replay.z), .0001f);
        }
    }
}
