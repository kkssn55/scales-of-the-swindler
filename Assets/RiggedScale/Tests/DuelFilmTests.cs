using NUnit.Framework;
using RiggedScale.Core;
using System.Linq;

namespace RiggedScale.Tests
{
    public class DuelFilmTests
    {
        [TestCase(1280, 720)]
        [TestCase(1600, 900)]
        public void ContinuousTakeCanBeRecordedByClickingTheReleaseHud(int width, int height)
        {
            RunController rc = null;
            var v = new HudView { meta = new MetaProgress(), w = 1600, h = 900, landed = 1f, atDoor = true };
            var hud = new Hud();
            void Start(RushRun next)
            {
                rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules().Quicken(), 20261220, null);
                rc.DuelsEnabled = true;
                v.rc = rc;
                v.drag = new DragSession(rc);
                v.atDoor = next == null;
                v.ResetPanView();
                if (next != null) rc.StartRush(next);
                else rc.StartRun();
            }
            Start(null);
            var reel = new DuelFilm();
            float dt = 1f / OpeningFilm.Fps;
            int frame = 0;
            bool turnedBack = false, exposed = false;
            for (; !reel.Complete && frame < DuelFilm.MaxFrames; frame++)
            {
                v.clock += dt;
                if (!v.atDoor) rc.Tick(dt);
                turnedBack |= rc.RecallStep > 0;
                exposed |= rc.LiftStep > 0;
                hud.Build(v, dt);
                HudAct act = reel.Next(rc, frame);
                Assert.IsNull(reel.Error, "frame " + frame);
                if (act == HudAct.None) continue;
                var hit = hud.g.hits.FirstOrDefault(h => h.act == act && h.on);
                Assert.True(hit.on, act + " at " + frame + " " + rc.State);
                float x = (float)System.Math.Round((hit.x + hit.w * .5f) * width / v.w) * v.w / width;
                float y = (float)System.Math.Round((hit.y + hit.h * .5f) * height / v.h) * v.h / height;
                Assert.True(hud.g.At(x, y).Same(hit), act + " tap " + frame);
                Assert.True(hud.Press(x, y).Same(hit));
                var released = hud.Release(x, y);
                Assert.True(hit.press || released.Same(hit));
                if (act == HudAct.Rush) Start(new RushRun());
                else if (act == HudAct.Bank || act == HudAct.Again || act == HudAct.Raise)
                    Start(rc.Rush.Next(act == HudAct.Raise));
                else Assert.True(HudCommands.Run(v, hit));
                reel.Tapped(frame, act);
            }
            Assert.True(reel.Complete, rc.State + " " + frame);
            Assert.True(turnedBack && exposed, "Both the surprise check and cloth inspection must be visible.");
            Assert.True(rc.Rush.Cleared);
            Assert.That(frame, Is.InRange(OpeningFilm.Fps * 30, OpeningFilm.Fps * 60));
            Assert.AreEqual(5, rc.Rush.Counters);
            Assert.AreEqual(7, reel.Hands);
            Assert.AreEqual(2, reel.Falls);
            Assert.AreEqual(1, reel.Lifts);
            TestContext.WriteLine("24fps " + frame + " frames, " + rc.Rush.Bank + " G");
        }
    }
}
