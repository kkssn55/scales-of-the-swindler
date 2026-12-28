using System.Collections.Generic;
using NUnit.Framework;
using RiggedScale.Core;
using RiggedScale.Core.Tests;

namespace RiggedScale.Tests
{
    /// <summary>수색, 정산, 판의 끝, 진엔딩 화면이 모든 창 크기에서 겹치거나 잘리지 않고, 단추가 적힌 대로 한다.</summary>
    public class HudEndTests
    {
        // ───── 준비 ─────

        static RunController Run(int cycle = 1, uint seed = 20261220u)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), S2.Rules(), seed, null);
            rc.SetCycle(cycle);
            rc.StartRun();
            return rc;
        }

        static RunController Settled(int act, int cash, int cycle = 1)
        {
            RunController rc = Run(cycle);
            if (act > 0) rc.DebugJumpToAct(act);
            S2.ForfeitToSettlement(rc, cash);
            return rc;
        }

        /// <summary>약식 수색의 정리 화면까지.</summary>
        static RunController Searched(int line, bool known)
        {
            RunController rc = Run();
            S2.ToPlacement(rc);
            rc.DebugNoticeSearch(line, known);
            S2.ForfeitDeal(rc);
            rc.DebugSetSuspicion(34);
            Assert.AreEqual(MaintenancePhase.Tidy, rc.MaintPhase);
            return rc;
        }

        /// <summary>감찰관의 정리 화면까지. knownLines는 아는 줄의 수: 1은 예고만, 2는 첩보까지 산 것.</summary>
        static RunController Inspected(int knownLines)
        {
            RunController rc = Run(2);
            rc.DebugJumpToAct(1);
            if (knownLines == 0)
            {
                // 예고를 받기 전에 온다: 예고 자리를 지난 막에서 바로 정산으로
                for (int i = 0; i < rc.boss.rounds.Length; i++) rc.boss.rounds[i].intelAfter = false;
            }
            while (rc.State != DealState.ActSettlement)
            {
                bool last = rc.IsLastRoundOfAct;
                S2.ToPlacement(rc);
                Assert.IsTrue(rc.Forfeit());
                if (last) rc.bag.cashG = 900;
                rc.ConfirmResult();
                if (last) break;
                string why;
                if (knownLines == 2 && rc.InspectorKnownMask != 0 && rc.IntelOffered && !rc.IntelBought) { rc.bag.cashG = 900; Assert.IsTrue(rc.TryBuyIntel(out why), why); }
                Assert.IsTrue(S2.NextWithStock(rc));
            }
            rc.DebugSetSuspicion(30);
            Assert.IsTrue(rc.InspectorDueThisAct);
            return rc;
        }

        static void Clean(RunController rc, System.Action<HudView, Hud> ready = null)
        {
            var all = new List<string>();
            foreach (int[] size in HudLint.Sizes) all.AddRange(HudLint.Look(rc, size, ready));
            Assert.IsEmpty(all, string.Join("\n", all));
        }

        /// <summary>처음부터 끝까지, 움직이는 동안에도 겹치지 않는다.</summary>
        static void CleanFor(RunController rc, float sec, System.Action<HudView, Hud> ready = null)
        {
            DealState state = rc.State;
            Clean(rc, ready);
            for (float t = 0f; t < sec && rc.State == state; t += 0.25f) { rc.Tick(0.25f); Clean(rc, ready); }
        }

        static HudView View(RunController rc, out Hud hud, System.Action<HudView, Hud> ready = null)
        {
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[0], ready, 12f, out hud, out v);
            for (int i = 0; i < 40; i++) hud.Build(v, 0.05f);           // 화면이 다 나온 뒤
            return v;
        }

        static bool Find(Hud hud, HudAct act, out HudHit hit, int a = -1)
        {
            foreach (HudHit one in hud.g.hits) if (one.act == act && (a < 0 || one.a == a)) { hit = one; return true; }
            hit = default(HudHit);
            return false;
        }

        /// <summary>그 단추의 한가운데를 눌렀다 뗀다. 다른 것이 가리고 있으면 실패한다.</summary>
        static HudHit Click(HudView v, Hud hud, HudHit want)
        {
            float x = want.x + want.w * 0.5f, y = want.y + want.h * 0.5f;
            hud.Press(x, y);
            HudHit got = hud.Release(x, y);
            Assert.AreEqual(want.act, got.act);
            Assert.AreEqual(want.a, got.a);
            return got;
        }

        static bool Shows(Hud hud, string text)
        {
            foreach (HudDraw d in hud.g.draws) if (d.kind == HudKind.Text && d.text != null && d.text.Contains(text)) return true;
            return false;
        }

        // ───── 수색 ─────

        [Test]
        public void Tidy_FitsEveryWindow([Values(0, 2, 3, 5)] int line, [Values(false, true)] bool known)
        {
            RunController rc = Searched(line, known);
            S2.Give(rc, Stage2Items.Drill);
            Clean(rc);
            int uid = rc.bag.items[0].uid;
            Clean(rc, (v, hud) => v.selected = uid);
            rc.Tick(11.3f);
            Clean(rc);
            Hud h;
            View(rc, out h);
            Assert.AreEqual(!known, Shows(h, "모른다"));
        }

        [Test]
        public void Tidy_FitsWithCashSacksAndAnOverfullBag()
        {
            RunController rc = Searched(1, true);
            rc.bag.cashG = 2100;
            Clean(rc);
            rc.bag.Add(rc.FindDef(Stage2Items.BigGold));
            Clean(rc);
            Clean(rc, (v, hud) => v.selected = rc.bag.items[1].uid);
        }

        [Test]
        public void Tidy_ShowsThePointsAndTheOutcome()
        {
            RunController rc = Searched(0, true);
            Hud hud;
            View(rc, out hud);
            Assert.IsTrue(Shows(hud, "통과"));
            Assert.IsFalse(Shows(hud, "+1점"));
            rc.bag.items[0].trace = 1;
            View(rc, out hud);
            Assert.IsTrue(Shows(hud, "+1점"), "흔적은 1점");
            Assert.IsTrue(Shows(hud, "의심 34% → 59%"));
            rc.DebugSetSuspicion(80);
            View(rc, out hud);
            Assert.IsTrue(Shows(hud, "의심 100%"), "걸리면 끝난다고 미리 알린다");
        }

        [Test]
        public void Tidy_ButtonsMoveDiscardAndOpen()
        {
            RunController rc = Searched(0, true);
            int first = rc.bag.items[0].uid, third = rc.bag.items[2].uid, n = rc.bag.items.Count;
            Hud hud;
            HudHit hit;
            HudView v = View(rc, out hud);
            Assert.IsFalse(Find(hud, HudAct.Discard, out hit), "고르기 전에는 버릴 것이 없다");
            Assert.IsTrue(Find(hud, HudAct.Select, out hit, first));
            Assert.IsTrue(HudCommands.Run(v, Click(v, hud, hit)));
            Assert.AreEqual(first, v.selected);

            // 셋째 자리를 누르면 그리로 간다
            hud.Build(v, 0.02f);
            hit = hud.g.hits.Find(x => x.act == HudAct.MoveSlot && x.b == 2);
            Assert.AreEqual(HudAct.MoveSlot, hit.act);
            HudCommands.Run(v, Click(v, hud, hit));
            Assert.AreEqual(first, rc.bag.items[2].uid);
            Assert.AreEqual(third, rc.bag.items[1].uid);

            // 빈칸을 누르면 맨 뒤로 간다
            hud.Build(v, 0.02f);
            hit = hud.g.hits.Find(x => x.act == HudAct.MoveSlot && x.b == rc.rules.bagSlots - 1);
            Assert.AreEqual(HudAct.MoveSlot, hit.act);
            HudCommands.Run(v, Click(v, hud, hit));
            Assert.AreEqual(first, rc.bag.items[n - 1].uid);

            hud.Build(v, 0.02f);
            Assert.IsTrue(Find(hud, HudAct.Discard, out hit));
            HudCommands.Run(v, Click(v, hud, hit));
            Assert.AreEqual(n - 1, rc.bag.items.Count);
            Assert.AreEqual(0, v.selected);

            hud.Build(v, 0.02f);
            Assert.IsTrue(Find(hud, HudAct.Search, out hit));
            HudCommands.Run(v, Click(v, hud, hit));
            Assert.AreEqual(MaintenancePhase.SearchResult, rc.MaintPhase);
            Assert.IsTrue(rc.LastSearch.passed);
            rc.Tick(1.5f);
            hud.Build(v, 0.02f);
            Assert.IsTrue(Shows(hud, "깨끗하다!"));
            Assert.IsTrue(Find(hud, HudAct.Search, out hit));
            HudCommands.Run(v, Click(v, hud, hit));
            Assert.AreEqual(MaintenancePhase.Open, rc.MaintPhase);
        }

        [Test]
        public void SearchResult_FitsEveryWindow([Values(false, true)] bool dirty, [Values(1, 4)] int line)
        {
            RunController rc = Searched(line, line == 1);
            if (dirty)
            {
                foreach (ItemInstance it in rc.bag.items) it.trace = 1;
                rc.bag.cashG = 2000;
            }
            Assert.IsTrue(rc.ConfirmSearch());
            Assert.AreEqual(!dirty, rc.LastSearch.passed);
            CleanFor(rc, 2f);
            Hud hud;
            View(rc, out hud);
            Assert.AreEqual(dirty, Shows(hud, "걸렸다!"));
        }

        [Test]
        public void SearchResult_StampsTheSeatThePlayerSaw()
        {
            RunController rc = Searched(0, true);
            rc.bag.items[1].trace = 1;
            Hud hud;
            HudView v = View(rc, out hud);
            rc.ConfirmSearch();
            rc.Tick(1.5f);
            hud.Build(v, 0.02f);
            int stamps = 0;
            foreach (HudDraw d in hud.g.draws) if (d.kind == HudKind.Text && d.text == "압수" && d.font == HudFont.Black) stamps++;
            Assert.AreEqual(1, stamps);
        }

        [Test]
        public void Inspector_FitsEveryWindow([Range(0, 2)] int knownLines)
        {
            RunController rc = Inspected(knownLines);
            CleanFor(rc, 2.5f);                 // 정산 화면의 경고
            Hud hud;
            HudView v = View(rc, out hud);
            Assert.IsTrue(Shows(hud, "감찰관이 온다"));
            HudHit hit;
            Assert.IsTrue(Find(hud, HudAct.Continue, out hit));
            HudCommands.Run(v, Click(v, hud, hit));
            Assert.IsTrue(rc.InspectorSearch);
            Assert.AreEqual(knownLines == 0 ? 1 : knownLines, RunController.CountLines(rc.TidyKnownMask), "예고가 없었어도 한 줄은 안다");
            Clean(rc);
            S2.Give(rc, Stage2Items.C4);
            Clean(rc);
            View(rc, out hud);
            Assert.AreEqual(knownLines < 2, Shows(hud, "모른다"));
        }

        [Test]
        public void Inspector_PassSeizeArrest([Values(0, 1, 2)] int points)
        {
            RunController rc = Inspected(1);
            rc.ContinueAfterSettlement();
            rc.bag.cashG = 0;
            rc.bag.items.Clear();
            for (int i = 0; i < 9; i++) S2.Give(rc, S2.Lead);
            if (points > 0) for (int s = 0; s < 9; s++)
            {
                // 아는 줄의 칸 하나만 더럽힌다
                if (!RunController.SlotInMask(rc.TidyKnownMask, s)) continue;
                rc.bag.items[s].trace = points;
                break;
            }
            Clean(rc);
            rc.ConfirmSearch();
            if (points == 2)
            {
                Assert.IsTrue(rc.Arrested);
                Assert.AreEqual(DealState.RunOver, rc.State);
            }
            else Assert.AreEqual(points == 0, rc.LastSearch.passed);
            CleanFor(rc, 2f);
            Hud hud;
            View(rc, out hud);
            Assert.IsTrue(Shows(hud, points == 0 ? "깨끗하다!" : points == 1 ? "걸렸다!" : "체포됐다!"));
        }

        // ───── 정산 ─────

        [Test]
        public void Settlement_FitsEveryWindow([Range(0, 3)] int act, [Values(false, true)] bool paid)
        {
            RunController rc = Settled(act, paid ? 3000 : 0);
            Assert.AreEqual(paid, rc.Settlement.paid);
            CleanFor(rc, 2.5f);
            Hud hud;
            View(rc, out hud);
            Assert.IsTrue(Shows(hud, paid ? "상환" : "연체"));
            Assert.IsTrue(Shows(hud, rc.acts[act + 1].displayName));
        }

        [Test]
        public void Settlement_SecondCurse_AndTheThirdEndsTheRun()
        {
            RunController rc = Settled(0, 0);
            Hud hud;
            View(rc, out hud);
            rc.ContinueAfterSettlement();
            S2.NextWithStock(rc);
            S2.ForfeitToSettlement(rc, 0);
            Assert.AreEqual("[떨리는 손]", rc.Settlement.curse);
            CleanFor(rc, 2.5f);
            View(rc, out hud);
            Assert.IsTrue(Shows(hud, "5초뿐이다"));
            Assert.IsTrue(Shows(hud, "한 번 더 못 내면"));
            rc.ContinueAfterSettlement();
            S2.NextWithStock(rc);
            S2.ForfeitToSettlement(rc, 0);
            Assert.IsTrue(rc.Settlement.runOver);
            CleanFor(rc, 2.5f);
            View(rc, out hud);
            Assert.IsTrue(Shows(hud, "판이 끝났다"));
            HudHit hit;
            Assert.IsTrue(Find(hud, HudAct.NewRun, out hit));
            Assert.IsFalse(Find(hud, HudAct.Continue, out hit));
        }

        [Test]
        public void Settlement_FullRepay([Values(false, true)] bool paid, [Range(1, 3)] int cycle)
        {
            RunController rc = Settled(4, paid ? 9000 : 100, cycle);
            Assert.AreEqual(paid, rc.Settlement.cleared);
            CleanFor(rc, 2.5f);
            Hud hud;
            View(rc, out hud);
            Assert.AreEqual(paid, Shows(hud, "빚을 다 갚았다!"));
            Assert.AreEqual(paid, Shows(hud, "저울의 주인"));
            Assert.AreEqual(!paid, Shows(hud, "모자랐다"));
        }

        [Test]
        public void Settlement_Demo([Values(false, true)] bool paid)
        {
            var rc = new RunController(DemoContent.Items(), DemoContent.Campaign(), DemoContent.Rules(), 3, null);
            rc.StartRun();
            S2.ForfeitToSettlement(rc, paid ? 900 : 0);
            Assert.IsTrue(rc.Settlement.demoEnd);
            CleanFor(rc, 2.5f, (v, hud) => v.demo = true);
            Hud h;
            View(rc, out h, (v, hud) => v.demo = true);
            Assert.IsTrue(Shows(h, "데모는 여기까지다"));
            Assert.IsTrue(Shows(h, "풀버전"));
            HudHit hit;
            Assert.IsFalse(Find(h, HudAct.Cycle, out hit), "데모에는 회차가 없다");
            Assert.IsTrue(Find(h, HudAct.NewRun, out hit));
        }

        [Test]
        public void Settlement_ContinueGoesToTheFence()
        {
            RunController rc = Settled(0, 900);
            rc.Tick(1f);
            Hud hud;
            HudHit hit;
            HudView v = View(rc, out hud);
            Assert.AreEqual(HudAct.Continue, HudCommands.Primary(v), "Space도 같은 일을 한다");
            Assert.IsTrue(Find(hud, HudAct.Continue, out hit));
            HudCommands.Run(v, Click(v, hud, hit));
            Assert.AreEqual(DealState.Maintenance, rc.State);
        }

        // ───── 판의 끝 ─────

        static RunController CaughtSummary(bool rich)
        {
            RunController rc = Run();
            S2.ToPlacement(rc);
            if (rich)
            {
                RunSummary s = rc.Summary;
                s.grades[1] = 4; s.grades[2] = 5; s.grades[3] = 6; s.grades[4] = 3;
                s.wins = 18; s.deals = 19; s.points = 412; s.bestStreak = 12; s.bestPayoutG = 2640; s.totalPayoutG = 23750; s.combosFound = 3; s.swindledKg = 48.6f;
            }
            rc.DebugSetSuspicion(95);
            Assert.IsTrue(rc.Forfeit());
            rc.ConfirmResult();
            Assert.AreEqual(DealState.RunOver, rc.State);
            return rc;
        }

        [Test]
        public void RunOver_BySuspicion_FitsEveryWindow([Values(false, true)] bool rich)
        {
            var rc = CaughtSummary(rich);
            CleanFor(rc, 2f);
            CleanFor(rc, 0.3f, (v, hud) => { v.openAll = true; v.nextCycle = 3; v.nextJob = JobKind.Arsonist; });
            Hud h;
            View(rc, out h);
            Assert.IsTrue(Shows(h, "들통났다!"));
            Assert.IsTrue(Shows(h, "의심 100%"));
            Assert.AreEqual(rich, Shows(h, "신기록"));
        }

        [TestCase("narrator_ending_caught")]
        [TestCase("narrator_ending_searched")]
        [TestCase("narrator_ending_arrested")]
        [TestCase("inspector_search_arrest")]
        [TestCase("inspector_search_caught")]
        public void RunOverCaptionLeavesRankSummaryAndButtonsVisible(string id)
        {
            var rc = CaughtSummary(true);
            var line = Dialogue.Find(id);
            Assert.NotNull(line);
            foreach (var size in HudLint.Sizes)
            foreach (bool demo in new[] { false, true })
            {
                HudLint.Look(rc, size, (v, h) => { v.touch = true; v.demo = demo; }, 12f, out var hud, out var view);
                Assert.True(Shows(hud, rc.Summary.Rank(false)));
                var before = hud.g.draws.ToArray();
                var controls = hud.g.hits.ToArray();
                view.spoken = line;
                hud.Build(view, 0f);
                var panel = hud.g.draws[before.Length];
                Assert.AreEqual(HudKind.Box, panel.kind);
                // Lint deliberately ignores covered text. Check the panel against the
                // unoccluded card too, including the hint and the animated rank.
                for (int i = 0; i < before.Length; i++)
                {
                    var d = before[i];
                    if (d.kind != HudKind.Text) continue;
                    Assert.AreEqual(d, hud.g.draws[i], d.text);
                    if (d.x >= panel.x + panel.w || d.x + d.w <= panel.x) continue;
                    Assert.True(d.y + d.h * .16f < panel.y || d.y - d.h * .8f > panel.y + panel.h,
                        size[0] + " " + id + " covers " + d.text);
                }
                CollectionAssert.AreEqual(controls, hud.g.hits);
                foreach (var hit in controls)
                    Assert.True(hit.y >= panel.y + panel.h || hit.y + hit.h <= panel.y, hit.act.ToString());
                Assert.True(Shows(hud, line.Text));
                Assert.IsEmpty(HudLint.Check(hud.g, view.w, view.h));
            }
        }

        [Test]
        public void NewRunChoice_PicksCycleAndJob_AndLockedOnesSayHow()
        {
            RunController rc = Run();
            S2.ToPlacement(rc);
            rc.DebugSetSuspicion(95);
            rc.Forfeit();
            rc.ConfirmResult();
            rc.Tick(1f);
            Hud hud;
            HudHit hit;
            HudView v = View(rc, out hud);
            for (int c = 2; c <= 3; c++)
            {
                Assert.IsTrue(Find(hud, HudAct.Cycle, out hit, c));
                Assert.IsFalse(hit.on);
                StringAssert.Contains("열린다", hit.why);
            }
            Assert.IsTrue(Find(hud, HudAct.Job, out hit, (int)JobKind.Arsonist));
            Assert.IsFalse(hit.on);
            StringAssert.Contains("열린다", hit.why);

            v.meta.cycle1Cleared = true;
            hud.Build(v, 0.02f);
            Find(hud, HudAct.Cycle, out hit, 2);
            HudCommands.Run(v, Click(v, hud, hit));
            Assert.AreEqual(2, v.nextCycle);
            Find(hud, HudAct.Cycle, out hit, 3);
            Assert.IsFalse(hit.on);
            Find(hud, HudAct.Job, out hit, (int)JobKind.GraveRobber);
            HudCommands.Run(v, Click(v, hud, hit));
            Assert.AreEqual(JobKind.GraveRobber, v.nextJob);
            Assert.IsTrue(Find(hud, HudAct.NewRun, out hit) && hit.on);
            Assert.IsTrue(Find(hud, HudAct.SameSeed, out hit) && hit.on);
            Assert.IsTrue(Find(hud, HudAct.Replay, out hit) && hit.on);
        }

        // ───── 진엔딩 ─────

        [Test]
        public void TrueEnding_EveryPhase()
        {
            RunController rc = Run(3);
            rc.bag.items.Clear();
            rc.DebugJumpToAct(4);
            for (int i = 0; i < 3; i++) { S2.ForfeitDeal(rc); Assert.IsTrue(S2.NextWithStock(rc)); }
            S2.ToPlacement(rc);
            rc.DebugSetSuspicion(40);
            S2.Place(rc, S2.Give(rc, Stage2Items.C4), "A3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "B3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "C3");
            rc.bag.cashG = 1700;
            string why;
            Assert.IsTrue(rc.Detonate(out why), why);
            HudHit hit;
            Hud hud;
            EndingPhase seen = EndingPhase.None;
            for (int i = 0; i < 80; i++)
            {
                Clean(rc);
                if (rc.Ending != seen)
                {
                    seen = rc.Ending;
                    View(rc, out hud);
                    Assert.AreEqual(seen == EndingPhase.Card, Find(hud, HudAct.NewRun, out hit), seen + ": 끝나기 전에는 단추가 없다");
                }
                rc.Tick(0.1f);
            }
            Assert.AreEqual(EndingPhase.Card, seen);
            View(rc, out hud);
            Assert.IsTrue(Shows(hud, "빚 장부는 재가 됐다."));
            Assert.IsTrue(Shows(hud, "1,700G"));
        }

        [Test]
        public void TrueEnding_FlashIsWhiteAndCoversTheScreen()
        {
            RunController rc = Run(3);
            Assert.AreEqual(1f, EndingPlan.FlashAlpha(rc.rules.endingBlastSec, rc.rules.endingBlastSec), 0.001f);
            rc.DebugJumpToAct(4);
            for (int i = 0; i < 3; i++) { S2.ForfeitDeal(rc); S2.NextWithStock(rc); }
            S2.ToPlacement(rc);
            rc.bag.items.Clear();
            rc.DebugSetSuspicion(0);
            S2.Place(rc, S2.Give(rc, Stage2Items.C4), "A3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "B3");
            S2.Place(rc, S2.Give(rc, Stage2Items.LeadShot), "C3");
            string why;
            Assert.IsTrue(rc.Detonate(out why), why);
            rc.Tick(rc.rules.endingBlastSec + 0.02f);
            Hud hud;
            HudView v = View(rc, out hud);
            HudDraw last = hud.g.draws[hud.g.draws.Count - 1];
            Assert.AreEqual(HudKind.Box, last.kind);
            Assert.AreEqual(v.w, last.w, 0.5f);
            Assert.Greater(last.top.a, 0.8f);
            Assert.Greater(last.top.b, 0.99f);
        }
    }
}
