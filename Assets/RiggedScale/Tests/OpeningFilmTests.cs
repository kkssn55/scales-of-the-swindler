using NUnit.Framework;
using RiggedScale.Core;

namespace RiggedScale.Core.Tests
{
    public class OpeningFilmTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void FirstTradeCanBeRecordedThroughAutomaticSettlement(bool releaseTiming)
        {
            var rules = PrototypeContent.Rules();
            if (releaseTiming) rules.Quicken();
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), rules, 20261220u, null);
            rc.DuelsEnabled = true;
            rc.StartRun();
            var v = new HudView { rc = rc, meta = new MetaProgress(), drag = new DragSession(rc),
                atDoor = true, canReplay = true, landed = 1f, w = 1600f, h = 900f };
            var hud = new Hud();
            var film = new OpeningFilm();
            int bells = 0, rewinds = 0, taps = 0, warm = 2;
            bool Touch(HudAct act, int a, int b)
            {
                foreach (var hit in hud.g.hits)
                {
                    if (!hit.on || act != hit.act || (act == HudAct.Restock && hit.id != PrototypeContent.FakeGold)
                        || ((act == HudAct.Grab || act == HudAct.Loot) && hit.a != a)
                        || (act == HudAct.PlaceCell && (hit.a != a || hit.b != b))) continue;
                    float x = hit.x + hit.w / 2, y = hit.y + hit.h / 2;
                    if (!hud.g.At(x, y).Same(hit)) continue;
                    Assert.IsTrue(hud.Press(x, y).Same(hit));
                    var release = hud.Release(x, y);
                    Assert.IsTrue(hit.press || release.Same(hit));
                    if (act == HudAct.Enter) { v.atDoor = false; return true; }
                    if (act == HudAct.Grab)
                    {
                        Assert.IsTrue(v.drag.Begin(hit.a));
                        v.FocusHeldItem();
                        Assert.IsTrue(v.panZoom);
                        v.drag.Carry();
                        return true;
                    }
                    if (act == HudAct.Restock)
                    {
                        Assert.AreEqual(3, rc.MissingNextBars);
                        Assert.AreEqual(583, rc.bag.cashG);
                        Assert.IsFalse(hud.g.hits.Exists(h => h.act == HudAct.NextDeal && h.on));
                    }
                    if (act == HudAct.Bell) bells++;
                    if (act == HudAct.Sleight) { taps++; Assert.IsTrue(rc.InGold && hit.press); }
                    if (act == HudAct.Rewind) rewinds++;
                    Assert.AreNotEqual(HudAct.Confirm, act);
                    return HudCommands.Run(v, hit);
                }
                return false;
            }

            int frame = 0;
            while (++frame <= OpeningFilm.MaxFrames)
            {
                float dt = v.atDoor ? 0f : warm-- > 0 ? 0.02f : 1f / OpeningFilm.Fps;
                v.clock += dt;
                if (dt > 0f) rc.Tick(dt);
                hud.Build(v, dt);
                film.Advance(frame, rc, Touch);
                Assert.IsNull(film.Error, "Frame " + frame);
                if (film.Complete) break;
            }
            Assert.IsTrue(film.Complete, "Stage " + film.Stage);
            Assert.AreEqual(2, bells);
            Assert.AreEqual(1, rewinds);
            Assert.AreEqual(MaintenancePhase.Open, rc.MaintPhase);
            Assert.AreEqual(2, taps);
            Assert.AreEqual(Parry.Safe, rc.Guard);
            Assert.AreEqual(30, rc.Result.sleightG);
            Assert.AreEqual(463, rc.bag.cashG);
            Assert.AreEqual(0, rc.MissingNextBars);
            Assert.IsTrue(hud.g.hits.Exists(h => h.act == HudAct.NextDeal && h.on));
            Assert.AreEqual(0, rc.Suspicion);
            Assert.That(frame, Is.InRange(30 * OpeningFilm.Fps, 40 * OpeningFilm.Fps));
        }
    }
}
