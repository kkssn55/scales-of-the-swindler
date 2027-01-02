using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RiggedScale.Core;
using RiggedScale.Tests;

namespace RiggedScale.Core.Tests
{
    public class VoiceDirectorTests
    {
        [Test]
        public void AllRecordingsHaveStableNamesAndReadableCaptions()
        {
            var keys = new HashSet<string>();
            var cast = new HashSet<string>();
            int chars = 0, barks = 0, inspection = 0;
            for (int i = 0; i < Dialogue.Count; i++)
            {
                var line = Dialogue.At(i);
                Assert.True(keys.Add(line.Id));
                Assert.AreSame(line, Dialogue.Find(line.Id));
                Assert.AreEqual("Voice/ko/" + line.Speaker + "/" + line.Id, line.Resource);
                chars += line.Text.Length;
                cast.Add(line.Name);
                if (line.Category == "inspect") inspection++;
                if (line.Category == "bark") barks++;
                Assert.AreEqual(line.Category == "bark", line.Allowed(DealState.Countdown, CountdownPhase.Running));
                Assert.AreEqual(line.Category == "inspect", line.Allowed(DealState.Countdown, CountdownPhase.Inspection));
                Assert.False(line.Allowed(DealState.Countdown, CountdownPhase.RewindPlayback));
                foreach (char c in line.Name + line.Text)
                    Assert.True(HudFonts.Has(HudFont.Sans, c), line.Id + " " + c);
            }
            Assert.False(Dialogue.HasAssignedCast(null));
            Assert.False(Dialogue.HasAssignedCast(Dialogue.UnassignedCastHash));
            Assert.True(Dialogue.HasAssignedCast(new string('a', 64)));
            Assert.AreEqual(212, keys.Count);
            Assert.AreEqual(4536, chars);
            Assert.AreEqual(9, cast.Count);
            Assert.AreEqual(40, barks);
            Assert.AreEqual(20, inspection);
            Assert.Null(Dialogue.Find("../anything"));
        }

        [TestCase("devil_bark_safe", 1000)]
        [TestCase("lender_inspect_cloth", 780)]
        [TestCase("narrator_tutorial_welcome", 20000)]
        public void TrimBySamplesNotRoundedSeconds(string id, int ms)
        {
            var line = Dialogue.Find(id);
            Assert.True(line.Fits(48 * ms, 48000));
            Assert.False(line.Fits(48 * ms + 1, 48000));
            Assert.False(line.Fits(int.MaxValue, 44100));
            Assert.False(line.Fits(100, 0));
        }

        [TestCase(0, "lender")]
        [TestCase(1, "appraiser")]
        [TestCase(2, "captain")]
        [TestCase(3, "zealot")]
        [TestCase(4, "devil")]
        public void IntroDoesNotRestartOnRedrawOrPause(int index, string who)
        {
            var rc = S2.FullCampaign();
            rc.DebugJumpToAct(index);
            var v = new HudView { rc = rc, atDoor = true };
            var d = new VoiceDirector();
            d.Tick(v, 0);
            Assert.Null(d.Current);
            v.atDoor = false;
            string before = rc.SaveDeal();
            d.Tick(v, .01f);
            Assert.AreEqual(who + "_intro_first", d.Current.Id);
            int serial = d.Serial;
            v.paused = true;
            d.Tick(v, 30f);
            v.paused = false;
            d.Tick(v, .05f);
            Assert.AreEqual(serial, d.Serial);
            Assert.AreEqual(before, rc.SaveDeal());
            S2.ToPlacement(rc);
            d.Tick(v, .1f);
            Assert.AreEqual(serial, d.Serial);
            Assert.AreEqual(DealState.Placement, rc.State);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RealBellCancelsIntroAndPreservesTheDuel(bool defend)
        {
            var rc = S2.FullCampaign();
            rc.StartRush(new RushRun());
            var v = new HudView { rc = rc };
            var d = new VoiceDirector();
            d.Tick(v, .1f);
            int first = d.Serial;
            S2.ToPlacement(rc);
            while (rc.layout.placed.Count < rc.bag.items.Count) Assert.True(rc.AssistRush());
            Assert.True(rc.RingBell(out _));
            d.Tick(v, 0);
            Assert.AreEqual("lender_inspect_cloth", d.Current.Id);
            d.Extend(first, 99f);
            Assert.LessOrEqual(d.Remaining, .781f);
            if (defend) Assert.True(rc.TryDistract());
            bool bark = false;
            for (int i = 0; i < 500 && rc.State == DealState.Countdown; i++)
            {
                rc.Tick(.02f);
                d.Tick(v, .02f);
                if (rc.State != DealState.Countdown || d.Current == null) continue;
                Assert.True(d.Current.Allowed(rc.State, rc.Phase));
                Assert.LessOrEqual(d.Current.LimitMs, 1000);
                if (rc.Phase == CountdownPhase.Running) bark = true;
            }
            Assert.True(bark);
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            if (defend)
            {
                Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
                Assert.AreEqual("lender_judge_success", d.Current.Id);
            }
            else
            {
                Assert.True(rc.InFall);
                Assert.Null(d.Current);
                rc.Tick(4f);
                d.Tick(v, .1f);
                Assert.AreEqual("narrator_ending_rushlose", d.Current.Id);
            }
        }

        [Test]
        public void ConsecutiveCountersChangeTheLendersWordsButRemainCounters()
        {
            var run = BossAIStateTests.Fresh(20261220u);
            run.DuelsEnabled = true;
            var director = new VoiceDirector();
            var view = new HudView { rc = run };
            for (int deal = 1; deal <= 4; deal++)
            {
                S2.ToPlacement(run);
                run.bag.items.Clear();
                S2.PlaceEmptyBars(run);
                Assert.True(run.RingBell(out _));
                S2.TickUntil(run, () => run.CounterNow);
                Assert.True(run.TryDistract());
                S2.TickUntil(run, () => run.Result != null && run.Result.committed);
                director.Tick(view, .01f);
                Assert.AreEqual(DealOutcome.Success, run.Result.outcome);
                Assert.AreEqual(Parry.Counter, run.Guard);
                Assert.AreEqual((deal + 1) * 110, run.Result.payoutG);
                string id = deal % 2 == 0 ? "lender_judge_success" : "lender_judge_counter";
                Assert.AreEqual(id, director.Current?.Id);
                Assert.IsNull(Reaction.Confirmed(run, director.Current));
                if (deal < 4) BossAIStateTests.Next(run);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AFirstVerdictWaitsForCommitIncludingAnEarlyConfirm(bool confirm)
        {
            var rc = BossAIStateTests.Fresh();
            var v = new HudView { rc = rc };
            var director = new VoiceDirector();
            S2.ToPlacement(rc);
            rc.bag.items.Clear();
            S2.PlaceEmptyBars(rc);
            Assert.True(rc.RingBell(out _));
            S2.TickUntil(rc,()=>rc.State==DealState.CollapseJudge);
            Assert.False(rc.Result.committed);
            director.Tick(v,0);
            Assert.IsNull(director.Current);
            if (confirm) Assert.True(rc.ConfirmResult());
            else S2.TickUntil(rc,()=>rc.Result.committed);
            director.Tick(v,.01f);
            Assert.AreEqual("lender_judge_success",director.Current?.Id);
            var serial = director.Serial;
            director.Tick(v,.05f);
            Assert.AreEqual(serial,director.Serial);
        }

#if RIGGEDSCALE_COMON
        [TestCase(0)]
        [TestCase(99)]
        public void DoNotPraiseADealBeforeTheWatchSurchargeIsKnown(int risk)
        {
            var rc = BossAIStateTests.Fresh();
            rc.DebugJumpToAct(4);
            for (int i=0; i<3; i++)
            {
                BossAIStateTests.Resolve(rc,i==2 ? S2.Ice : null);
                if (i==2)
                {
                    Assert.True(rc.TryOfferBossAction(19,new BossAction(BossActionKind.WatchTag),out var grant));
                    Assert.AreEqual(ItemTag.IceHeat,grant.WatchedTag);
                }
                BossAIStateTests.Next(rc);
            }
            rc.DuelsEnabled = true;
            rc.DebugSetSuspicion(risk);
            S2.ToPlacement(rc);
            rc.bag.items.Clear();
            S2.PlaceEmptyBars(rc,S2.Ice);
            Assert.True(rc.RingBell(out _));
            S2.TickUntil(rc,()=>rc.State==DealState.CollapseJudge);
            Assert.AreEqual(DealOutcome.Success,rc.Result.outcome);
            var director = new VoiceDirector();
            var view = new HudView { rc = rc };
            director.Tick(view,.01f);
            Assert.IsNull(director.Current);
            S2.TickUntil(rc,()=>rc.Result.committed);
            director.Tick(view,.01f);
            Assert.GreaterOrEqual(rc.Result.suspicionAdded,10);
            if (risk==0)
            {
                Assert.AreEqual("devil_judge_suspicion",director.Current?.Id);
                Assert.AreSame(director.Current,director.VerdictFor(rc));
                return;
            }
            Assert.AreEqual(Fate.Caught,rc.FinalFate);
            Assert.True(rc.InFall);
            Assert.IsNull(director.Current);
            S2.TickUntil(rc,()=>!rc.InFall);
            director.Tick(view,.01f);
            Assert.AreEqual("narrator_ending_caught",director.Current?.Id);
        }
#endif

        [Test]
        public void TheVerdictCanFinishOverLootButNeverOverAnotherDeal()
        {
            var rc = S2.FullCampaign();
            var v = new HudView { rc = rc };
            var d = new VoiceDirector();
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            rc.boss.collapseDeg = rc.boss.toleranceDeg = 1000f;
            Assert.AreEqual(DealOutcome.Success, S2.RingAndResolve(rc).outcome);
            d.Tick(v, 0f);
            int nr = d.Serial;
            d.Extend(nr, 4.4f);
            Assert.True(rc.ConfirmResult());
            Assert.True(rc.ShopOpen);
            d.Tick(v, .1f);
            Assert.AreEqual(nr, d.Serial);
            Assert.AreEqual("judge", d.Current.Category);
            Assert.True(S2.NextWithStock(rc));
            d.Tick(v, .05f);
            Assert.AreEqual("lender_intro_second", d.Current.Id);
            Assert.AreNotEqual(nr, d.Serial);
        }

        [TestCase(2, "inspector_search_arrest")]
        [TestCase(3, "narrator_ending_arrested")]
        public void ArrestDoesNotWaitForANonexistentSearchResult(int cycle, string id)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), S2.Rules(), 1, null);
            rc.SetCycle(cycle);
            rc.StartRun();
            rc.bag.items.Clear();
            rc.DebugJumpToAct(1);
            S2.ForfeitToSettlement(rc, 900);
            rc.bag.items.Clear();
            var d = new VoiceDirector();
            var v = new HudView { rc = rc };
            d.Tick(v, .1f);
            Assert.AreEqual("narrator_ending_act2", d.Current.Id);
            for (int i = 0; i < 9; i++) S2.Give(rc, S2.Lead).trace = 1;
            Assert.True(rc.ContinueAfterSettlement());
            d.Tick(v, .1f);
            Assert.AreEqual("inspector_search_tidy", d.Current.Id);
            Assert.True(rc.ConfirmSearch());
            Assert.AreEqual(DealState.RunOver, rc.State);
            d.Tick(v, .1f);
            if (rc.InFall)
            {
                Assert.Null(d.Current);
                rc.Tick(RunController.FallDuration + .1f);
                d.Tick(v, .1f);
            }
            Assert.AreEqual(id, d.Current.Id);
            v.route = true;
            d.Tick(v, .1f);
            Assert.Null(d.Current);
        }

        [Test]
        public void LetTheLastVoiceFinishBeforeAutoRevealWithoutBlockingTheMap()
        {
            Assert.False(VoiceDirector.AutoRouteDue(5.49f, false));
            Assert.True(VoiceDirector.AutoRouteDue(5.5f, false), "Silent runs keep the original reveal.");
            Assert.False(VoiceDirector.AutoRouteDue(5.5f, true), "A 7.68s repayment cannot be cut at 5.5s.");
            Assert.False(VoiceDirector.AutoRouteDue(7.67f, true));
            Assert.True(VoiceDirector.AutoRouteDue(7.68f, false));
            Assert.False(VoiceDirector.AutoRouteDue(25.5f, true));
            Assert.True(VoiceDirector.AutoRouteDue(26f, true), "An audio driver reporting forever cannot stall the map.");
        }

        [Test]
        public void OfflineIsDefaultAndOldSavesStillLoad()
        {
            var p = VoiceSettings.Read(0);
            Assert.False(p.Online);
            Assert.AreEqual(1f, p.Gain);
            var old = new BrowserSave { revision = 28, sound = "", deal = "", meta = "" };
            Assert.True(BrowserSave.TryReadNewer(old.ToText(), 0, out var c));
            Assert.AreEqual(0, c.voice);
            p.ToggleOnline();
            p.ToggleMute();
            p.SetLevel(2);
            old.voice = p.Packed;
            Assert.True(BrowserSave.TryReadNewer(old.ToText(), 27, out c));
            var recovered = VoiceSettings.Read(c.voice);
            Assert.True(recovered.Online);
            Assert.True(recovered.Muted);
            Assert.AreEqual(0f, recovered.Gain);
            recovered.ToggleMute();
            Assert.AreEqual(.5f, recovered.Gain);
            old.voice = 8;
            Assert.False(BrowserSave.TryReadNewer(old.ToText(), 27, out _));
            Assert.False(VoiceSettings.Read(8).Online);
        }

        [TestCase(1920, 1080, false)]
        [TestCase(864, 540, false)]
        [TestCase(1280, 720, true)]
        [TestCase(1024, 768, true)]
        [TestCase(844, 390, true)]
        [TestCase(568, 320, true)]
        [TestCase(900, 900, true)]
        [TestCase(1180, 900, true)]
        [TestCase(1200, 900, false)]
        [TestCase(1230, 900, true)]
        [TestCase(1330, 900, true)]
        [TestCase(1420, 900, false)]
        public void ZoomedTutorialLeavesTheFirstRowAndRearGoldReachable(int width, int height, bool touch)
        {
            var rc = S2.FullCampaign();
            S2.ToPlacement(rc);
            rc.Tick(.6f);
            HudLint.Look(rc, new[] { width, height }, (v, _) => { v.touch = touch; v.panZoom = true; },
                1f, out var hud, out var view);
            var edit = CameraPlan.EditPan(width, height);
            float fov = CameraPlan.EditFov(width, height);
            float scale = HudLayout.Scale(width, height);
            Vec3f floor = StagePlan.PanFloor(1, 0f);
            // The 3D drop targets have no HUD hit boxes. Keep room for a hand
            // in front of the nearest row and above the face of the far bar.
            float near = edit.Screen(V3.Add(floor, V3.Of(0f, 0f, -ScaleGeometry.CellSize)),
                fov, width, height).y / scale;
            float far = edit.Screen(V3.Add(floor, V3.Of(0f, ItemModels.ItemHeight, ScaleGeometry.CellSize)),
                fov, width, height).y / scale;
            for (int hand = 0; hand < 2; hand++)
            {
                if (hand == 1) { Assert.True(view.drag.Begin(1)); view.drag.Carry(); }
                foreach (string cue in new[] { "vertical", "turn", "lead1", "lead2", "cloth", "wrong",
                    "rear", "move", "uncovered", "hidden", "ready", "shaky", "wait", "rewind", "caught",
                    "welcome", "second", "assist", "reset", "rush", "next", "focus", "marks" })
                {
                    view.spoken = Dialogue.Find("narrator_tutorial_" + cue);
                    hud.Build(view, 0f);
                    int label = hud.g.draws.FindLastIndex(d => d.kind == HudKind.Text && d.text == view.spoken.Name);
                    Assert.Greater(label, 0);
                    HudDraw box = hud.g.draws[label - 1];
                    Assert.AreEqual(HudKind.Box, box.kind);
                    string info = $"{cue} held={hand} panel {box.x},{box.y} to {box.x+box.w},{box.y+box.h}, targets {far} to {near}";
                    Assert.True(box.y + box.h <= far - 24f || box.y >= near + 38f, info);
                    foreach (var hit in hud.g.hits.Where(t => t.act == HudAct.PlaceCell ||
                        t.act == HudAct.PutBack || t.act == HudAct.TurnItem || t.act == HudAct.PanView))
                        Assert.True(box.x + box.w <= hit.x || box.x >= hit.x + hit.w ||
                            box.y + box.h <= hit.y || box.y >= hit.y + hit.h, info + " " + hit.act);
                }
            }
        }

        [TestCase("lender_intro_first", "금 두 덩이에 이 킬로. 자네 손이 떨리는데, 내가 종을 쳐 줄까?", "금 두 덩이에 2kg. 자네 손이 떨리는데, 내가 종을 쳐 줄까?")]
        [TestCase("inspector_search_clear", "두 줄 다 깨끗합니다. 의심을 이십 내립니다.", "두 줄 다 깨끗합니다. 의심을 20 내립니다.")]
        [TestCase("narrator_tutorial_welcome", "금괴 둘에 팔백 그램. 주문은 이 킬로예요. 모자란 만큼 납을 얹어요.", "금괴 둘에 800g. 주문은 2kg. 모자란 만큼 납을 얹어요.")]
        [TestCase("narrator_tutorial_rear", "가방에서 집으면 접시가 커져요. 맨 뒷줄은 삼 번이에요.", "가방에서 집으면 접시가 커져요. 맨 뒷줄은 3번이에요.")]
        [TestCase("narrator_tutorial_wait", "한 번 슬쩍하면 십 골드. 두 번이면 합쳐서 삼십 골드예요. 두 번째를 놓치면 둘 다 잃어요.", "한 번 슬쩍하면 10G. 두 번이면 합쳐서 30G. 두 번째를 놓치면 둘 다 잃어요.")]
        public void NumbersMatchTheDialWithoutChangingTheScript(string id, string script, string caption)
        {
            var line = Dialogue.Find(id);
            Assert.AreEqual(script, line.Text);
            Assert.AreEqual(caption, line.Caption);
        }

        [TestCase("vertical", "씨 일", "C1")]
        [TestCase("turn", "비 삼", "B3")]
        [TestCase("lead1", "에이 일", "A1")]
        [TestCase("lead2", "비 일", "B1")]
        [TestCase("cloth", "에이 일", "A1")]
        [TestCase("wrong", "씨 일", "C1")]
        public void CaptionNamesTheExactCellWithoutChangingTheScript(string cue, string reading, string tile)
        {
            var rc = S2.FullCampaign();
            S2.ToPlacement(rc);
            rc.Tick(.6f);
            var line = Dialogue.Find("narrator_tutorial_" + cue);
            Assert.That(line.Text, Does.Contain(reading));
            HudLint.Look(rc, new[] {1920, 1080}, (v, _) => { v.panZoom = true; v.spoken = line; },
                1f, out var hud, out var view);
            int label = hud.g.draws.FindLastIndex(d => d.kind == HudKind.Text && d.text == line.Name);
            Assert.Greater(label, 0);
            string actual = string.Concat(hud.g.draws.Skip(label+1).Where(d => d.kind == HudKind.Text).Select(d => d.text));
            Assert.AreEqual(line.Text.Replace(reading, tile).Replace(" ", ""), actual.Replace(" ", ""));
        }


        [TestCase(568, 320)]
        [TestCase(800, 600)]
        [TestCase(844, 390)]
        [TestCase(1280, 720)]
        public void VoiceControlsAndFullCaptionStayInBounds(int width, int height)
        {
            var rc = S2.FullCampaign();
            S2.ToPlacement(rc);
            rc.Tick(.6f); // Inspect the resting shelf, not its off-screen animation origin.
            var bad = HudLint.Look(rc, new[] { width, height },
                (v, h) => { v.touch = true; v.paused = true; v.voicePanel = true; },
                1f, out var hud, out var view);
            Assert.IsEmpty(bad, string.Join("\n", bad));
            Assert.AreEqual(5, hud.g.hits.Count(x => x.act == HudAct.VoiceLevel && x.on));
            Assert.False(hud.g.hits.Single(x => x.act == HudAct.VoiceOnline).on);
            view.paused = view.voicePanel = false;
            view.panZoom = true;
            hud.Build(view, 0f);
            int hits = hud.g.hits.Count;
            for (int i = 0; i < Dialogue.Count; i++)
            {
                var line = Dialogue.At(i);
                view.spoken = line;
                hud.Build(view, 0f);
                Assert.AreEqual(hits, hud.g.hits.Count);
                int speaker = hud.g.draws.FindLastIndex(d => d.kind == HudKind.Text && d.text == line.Name);
                Assert.GreaterOrEqual(speaker, 0);
                var rows = hud.g.draws.Skip(speaker + 1).Where(x => x.kind == HudKind.Text).ToArray();
                if (line.Category != "tutorial" && line.Id != "lender_intro_first" && line.Id != "inspector_search_clear")
                    Assert.AreEqual(line.Text, line.Caption, line.Id);
                Assert.AreEqual(line.Caption.Replace(" ", ""), string.Concat(rows.Select(x => x.text)).Replace(" ", ""), line.Id);
                foreach (var r in rows)
                    Assert.True(r.x >= 0 && r.x + r.w <= view.w && r.y >= r.h * .65f && r.y <= view.h, line.Id);
            }
        }
    }
}
