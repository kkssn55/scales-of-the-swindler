using System;
using System.Collections.Generic;
using NUnit.Framework;
using RiggedScale.Core;
using RiggedScale.Core.Tests;

namespace RiggedScale.Tests
{
    /// <summary>일시정지, 직군, 시한 장치, 리플레이 자막, 디버그 판: 모든 창 크기에서 겹치거나 잘리지 않고, 단추가 제 일을 한다.</summary>
    public class HudMenuTests
    {
        static RunController New(JobKind job = JobKind.None, int act = 0)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), 20261220u, null);
            rc.SetJob(job);
            rc.StartRun();
            if (act > 0) rc.DebugJumpToAct(act);
            return rc;
        }

        static RunController Placing(JobKind job = JobKind.None, int act = 0)
        {
            RunController rc = New(job, act);
            Until(rc, () => rc.State == DealState.Placement);
            rc.Tick(0.5f);
            return rc;
        }

        static void Until(RunController rc, Func<bool> done) { for (int i = 0; i < 30000 && !done(); i++) rc.Tick(0.01f); Assert.IsTrue(done(), "거기까지 가지 못했다: " + rc.State); }

        static ItemInstance Put(RunController rc, string id, int col, int row, bool rotated = false)
        {
            string why = "가방에 없다";
            foreach (ItemInstance it in rc.bag.items)
                if (it.data.id == id && !rc.layout.IsPlaced(it.uid) && rc.TryPlace(it.uid, col, row, rotated, 1, out why)) return it;
            Assert.Fail(id + ": " + why);
            return null;
        }

        static void PutFirst(RunController rc)
        {
            Put(rc, PrototypeContent.Cloth, 0, 0);
            Put(rc, PrototypeContent.FakeGold, 2, 0);
            Put(rc, PrototypeContent.FakeGold, 1, 2, true);
            Put(rc, PrototypeContent.Lead, 0, 0);
            Put(rc, PrototypeContent.Lead, 1, 0);
        }

        static void Ring(RunController rc) { string why; Assert.IsTrue(rc.RingBell(out why), why); }

        static void Clean(RunController rc, Action<HudView, Hud> ready = null)
        {
            var all = new List<string>();
            foreach (int[] size in HudLint.Sizes) all.AddRange(HudLint.Look(rc, size, ready));
            Assert.IsEmpty(all, string.Join("\n", all));
        }

        static Hud Show(RunController rc, out HudView v, Action<HudView, Hud> ready = null)
        {
            Hud hud;
            HudLint.Look(rc, HudLint.Sizes[0], ready, 12f, out hud, out v);
            return hud;
        }

        static bool Find(Hud hud, HudAct act, out HudHit hit, int a = int.MinValue, int b = int.MinValue)
        {
            foreach (HudHit h in hud.g.hits)
                if (h.act == act && (a == int.MinValue || h.a == a) && (b == int.MinValue || h.b == b)) { hit = h; return true; }
            hit = default(HudHit);
            return false;
        }

        /// <summary>그 단추의 가운데를 눌렀다 떼고, 규칙으로 할 일이면 한다. 눌린 것을 돌려준다.</summary>
        static HudHit Click(Hud hud, HudView v, HudAct act, int a = int.MinValue, int b = int.MinValue)
        {
            HudHit hit;
            Assert.IsTrue(Find(hud, act, out hit, a, b), "단추가 없다: " + act + " " + a + " " + b);
            HudHit got = Tap(hud, v, hit.x + hit.w * 0.5f, hit.y + hit.h * 0.5f);
            Assert.IsTrue(got.Same(hit), "다른 것이 눌렸다: " + got.act + " (" + act + ")");
            HudCommands.Run(v, got);
            hud.Build(v, 0.02f);
            return got;
        }

        static HudHit Tap(Hud hud, HudView v, float x, float y)
        {
            v.mouseX = x;
            v.mouseY = y;
            hud.Build(v, 0.02f);
            hud.Press(x, y);
            v.mouseDown = true;
            v.clock += 0.02f;
            hud.Build(v, 0.02f);
            HudHit got = hud.Release(x, y);
            v.mouseDown = false;
            v.clock += 0.02f;
            hud.Build(v, 0.02f);
            return got;
        }

        static bool Says(Hud hud, string text)
        {
            foreach (HudDraw d in hud.g.draws) if (d.kind == HudKind.Text && d.text.Contains(text)) return true;
            return false;
        }

        // ───── 일시정지 ─────

        static readonly Action<HudView, Hud> pause = (v, hud) => v.paused = true;

        [Test]
        public void Menu_FitsOverEveryState()
        {
            RunController rc = New();
            rc.Tick(0.5f);
            Clean(rc, pause);
            Until(rc, () => rc.State == DealState.Placement);
            rc.Tick(1f);
            Clean(rc, pause);
            PutFirst(rc);
            Ring(rc);
            rc.Tick(0.3f);
            Clean(rc, pause);
            Until(rc, () => rc.Phase != CountdownPhase.Inspection && rc.StepIndex > 60);
            Clean(rc, pause);
            Until(rc, () => rc.State == DealState.CollapseJudge);
            rc.Tick(1f);
            Clean(rc, pause);
            Until(rc, () => rc.State == DealState.Maintenance);
            Clean(rc, pause);
        }

        /// <summary>포기만 거듭한 런: 정비, 정산, 런의 끝에서도 메뉴가 맞고, 끝난 판은 한 번에 새 판이 된다.</summary>
        [Test]
        public void Menu_FitsToTheEndOfTheRun()
        {
            RunController rc = New();
            var seen = new HashSet<DealState>();
            for (int i = 0; i < 4000 && rc.State != DealState.RunOver; i++)
            {
                if (seen.Add(rc.State)) Clean(rc, pause);
                rc.Tick(0.1f);
                if (rc.State == DealState.Placement) rc.Forfeit();
                else if (rc.State == DealState.Maintenance) S2.NextWithStock(rc);
                else if (rc.State == DealState.ActSettlement)
                {
                    if (seen.Add(rc.State)) Clean(rc, pause);
                    if (!rc.CanContinueAfterSettlement) { rc.bag.cashG = rc.DueG; if (!rc.CanContinueAfterSettlement) break; }
                    rc.ContinueAfterSettlement();
                }
            }
            Assert.IsTrue(seen.Contains(DealState.ActSettlement), "정산까지 갔다");
            Assert.IsTrue(seen.Contains(DealState.Maintenance));
            if (rc.State != DealState.RunOver) return;
            Clean(rc, pause);
            HudView v;
            Hud hud = Show(rc, out v, pause);
            Assert.AreEqual(HudAct.NewRun, Click(hud, v, HudAct.NewRun).act);
        }

        [Test]
        public void Menu_FitsForEveryBossAndJob([Range(0, 4)] int act, [Values] JobKind job) { Clean(Placing(job, act), pause); }

        [Test]
        public void Menu_FitsWithLongNumbersAndMute()
        {
            RunController rc = Placing(JobKind.GraveRobber, 1);
            rc.bag.cashG = 123456;
            Clean(rc, (v, hud) => { v.paused = true; v.muted = true; v.volume = 0f; });
            Clean(rc, (v, hud) => { v.paused = true; v.volume = 1f; });
        }

        [Test]
        public void Menu_AccessibilityButtonsDoNotBlockEachOther([Values] bool enabled)
        {
            var rc = Placing(JobKind.GraveRobber, 3);
            Action<HudView, Hud> setup = (view, _) =>
            {
                view.paused = true;
                view.reduceMotion = view.captions = enabled;
                view.picture = 1;
            };
            Clean(rc, setup);
            var hud = Show(rc, out HudView v, setup);
            Assert.IsTrue(Says(hud, enabled ? "흔들림 끔" : "흔들림 켬"));
            Assert.IsTrue(Says(hud, enabled ? "소리 자막" : "자막 자동"));
            foreach (var act in new[] { HudAct.Picture, HudAct.Motion, HudAct.Captions, HudAct.Resume })
                Assert.AreEqual(act, Click(hud, v, act).act);
        }

        [Test]
        public void TrickBook_ShowsWhatWasFound([Values(0, 0x1555, 0x3FFF)] int found)
        {
            RunController rc = Placing();
            Action<HudView, Hud> open = (v, hud) => { v.paused = true; v.meta.combos = found; };
            Clean(rc, open);
            HudView view;
            Hud shown = Show(rc, out view, open);
            int secret = 0;
            foreach (HudDraw d in shown.g.draws) if (d.kind == HudKind.Text && d.text == "???") secret++;
            Assert.AreEqual(Combos.Count - Combos.CountOf((Combo)found), secret);
            for (int i = 0; i < Combos.Count; i++)
            {
                Assert.AreEqual((found >> i & 1) != 0, Says(shown, Combos.Name(Combos.At(i))), Combos.Name(Combos.At(i)));
                Assert.IsTrue(Says(shown, Combos.Hint(Combos.At(i))));
            }
        }

        [Test]
        public void Menu_BlocksWhatIsUnder()
        {
            RunController rc = Placing();
            HudView v;
            Hud open = Show(rc, out v), menu = Show(rc, out v, pause);
            int seen = 0;
            foreach (HudHit h in open.g.hits)
            {
                if (h.act == HudAct.Block) continue;
                seen++;
                HudHit top = menu.g.At(h.x + h.w * 0.5f, h.y + h.h * 0.5f);
                Assert.IsTrue(top.act == HudAct.Block || top.act == HudAct.Resume || top.act == HudAct.Volume || top.act == HudAct.Mute, h.act + " 위에 " + top.act);
            }
            Assert.Greater(seen, 5);
        }

        [Test]
        public void NewRun_NeedsTwoClicks()
        {
            RunController rc = Placing();
            HudView v;
            Hud hud = Show(rc, out v, pause);
            HudHit hit, first = default(HudHit);
            Assert.IsFalse(Find(hud, HudAct.NewRun, out hit), "처음에는 새 판 단추가 켜져 있지 않다");
            foreach (HudHit h in hud.g.hits) if (h.id == "newrun") first = h;
            float x = first.x + first.w * 0.5f, y = first.y + first.h * 0.5f;
            Assert.AreNotEqual(HudAct.NewRun, Tap(hud, v, x, y).act, "한 번 누른 것으로 판을 버리지 않는다");
            Assert.IsTrue(Says(hud, "정말 버리고"));
            Assert.AreEqual(HudAct.NewRun, Tap(hud, v, x, y).act);

            // 3초가 지나면 풀린다
            Tap(hud, v, x, y);
            for (int i = 0; i < 40; i++) { v.clock += 0.1f; hud.Build(v, 0.1f); }
            Assert.IsFalse(Find(hud, HudAct.NewRun, out hit));
            // 메뉴를 닫았다 열어도 풀린다
            Tap(hud, v, x, y);
            Assert.IsTrue(Find(hud, HudAct.NewRun, out hit));
            v.paused = false;
            v.clock += 0.5f;
            hud.Build(v, 0.02f);
            v.paused = true;
            v.clock += 0.02f;
            hud.Build(v, 0.02f);
            Assert.IsFalse(Find(hud, HudAct.NewRun, out hit));
        }

        [Test]
        public void Menu_ButtonsAskForTheRightThing()
        {
            RunController rc = Placing();
            HudView v;
            Hud hud = Show(rc, out v, pause);
            Assert.AreEqual(HudAct.Resume, Click(hud, v, HudAct.Resume).act);
            Assert.AreEqual(HudAct.Mute, Click(hud, v, HudAct.Mute).act);
            HudHit volume;
            Assert.IsTrue(Find(hud, HudAct.Volume, out volume));
            Assert.IsTrue(volume.press && volume.on);
            Assert.Greater(volume.w, 300f);
        }

        [Test]
        public void Unfocused_ShowsOneLine()
        {
            RunController rc = Placing();
            Action<HudView, Hud> away = (v, hud) => { v.paused = true; v.unfocused = true; };
            Clean(rc, away);
            HudView view;
            Hud shown = Show(rc, out view, away);
            HudHit hit;
            Assert.IsFalse(Find(shown, HudAct.Resume, out hit));
            Assert.IsTrue(Says(shown, "창을 누르면"));
            Assert.AreEqual(HudAct.Block, shown.g.At(view.w * 0.5f, view.h - 60f).act);
        }

        // ───── 직군 ─────

        [Test]
        public void Jobs_FitForEveryBoss([Range(0, 4)] int act, [Values] JobKind job) { Clean(Placing(job, act)); }

        [Test]
        public void Watchmaker_DrawsTheCurve()
        {
            RunController rc = Placing(JobKind.Watchmaker);
            HudView v;
            Assert.IsTrue(Says(Show(rc, out v), "벗어난다"), "빈 접시로는 버티지 못한다");
            PutFirst(rc);
            Clean(rc);
            var curve = new float[ScaleGeometry.Steps];
            int n = rc.PreviewTrajectory(curve);
            float worst = 0f;
            for (int i = rc.StampStartStep; i < n; i++) worst = Math.Max(worst, Math.Abs(curve[i]));
            Assert.AreEqual(worst <= rc.ToleranceDeg, Says(Show(rc, out v), "버틴다"));
        }

        /// <summary>오른쪽의 판이 내 접시의 칸을 덮으면 거기에는 놓을 수 없다. 시각을 정하는 소품이 셋 있어도 비어 있어야 한다.</summary>
        [Test]
        public void SidePanels_LeaveMyPanFree([Values] JobKind job, [Range(0, 5)] int window, [Range(0, 4)] int act)
        {
            RunController rc = Placing(job, act);
            int timers = 0;
            foreach (ItemDef def in Stage2Items.All())
                if (def.hasTimer && timers < 3) { rc.bag.Add(rc.FindDef(def.id) ?? def); timers++; }
            Assert.Greater(timers, 1);
            int[] size = HudLint.Sizes[window];
            Hud hud;
            HudView v;
            List<string> bad = HudLint.Look(rc, size, null, 12f, out hud, out v);
            Assert.IsEmpty(bad, string.Join("\n", bad));
            HudHit hit;
            Assert.IsTrue(Find(hud, HudAct.Timer, out hit), "시각을 바꾸는 단추가 나온다");
            Xform pan = StagePose.Pan(1, rc.CurrentThetaDeg);
            for (int col = 0; col < 3; col++)
                for (int row = 0; row < 3; row++)
                {
                    float x = ScaleGeometry.PanCenterX + (col - 1) * ScaleGeometry.CellSize, z = (row - 1) * ScaleGeometry.CellSize;
                    Vec2f at = v.project(pan.Point(V3.Of(x, StagePose.PanLocalY(-ScaleGeometry.PanDrop), z)));
                    foreach (HudHit h in hud.g.hits)
                        Assert.IsFalse(at.x > h.x && at.x < h.x + h.w && at.y > h.y && at.y < h.y + h.h,
                            size[0] + "x" + size[1] + ": " + ScaleGeometry.CellName(col, row) + " 칸(" + at.x.ToString("0") + "," + at.y.ToString("0") + ")을 " + h.act + "이 덮는다");
                }
        }

        [Test]
        public void GraveRobber_PlansAndCancels([Range(0, 4)] int act)
        {
            RunController rc = Placing(JobKind.GraveRobber, act);
            rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
            HudView v;
            Hud hud = Show(rc, out v);
            HudHit hit;
            Assert.IsTrue(Find(hud, HudAct.PlanThrow, out hit));
            Assert.IsFalse(hit.on);
            Assert.IsNotEmpty(hit.why);
            Click(hud, v, HudAct.ThrowItem);
            Assert.AreNotEqual(0, v.throwUid);
            int uid = v.throwUid, col = -1, row = -1;
            for (int i = 0; i < 9; i++) if (!rc.BossCellTaken(i / 3, i % 3)) { col = i / 3; row = i % 3; }
            Click(hud, v, HudAct.ThrowCell, col, row);
            Click(hud, v, HudAct.ThrowTime, 1);
            Click(hud, v, HudAct.ThrowTime, 1);
            Click(hud, v, HudAct.ThrowTime, -1);
            Click(hud, v, HudAct.PlanThrow);
            Assert.IsTrue(rc.ThrowPlanned, v.note);
            Assert.AreEqual(uid, rc.ThrowUid);
            Assert.AreEqual(col, rc.ThrowCol);
            Assert.AreEqual(row, rc.ThrowRow);
            Assert.AreEqual(rc.rules.throwTimeUnitSec, rc.ThrowT, 1e-4f);
            Clean(rc);
            Click(hud, v, HudAct.CancelThrow);
            Assert.IsFalse(rc.ThrowPlanned);
        }

        [Test]
        public void GraveRobber_BossCellsWithAWeightAreClosed([Range(0, 4)] int act)
        {
            RunController rc = Placing(JobKind.GraveRobber, act);
            rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
            HudView v;
            Hud hud = Show(rc, out v);
            Assert.IsFalse(rc.BossCellTaken(v.throwCol, v.throwRow), "처음 고른 칸은 비어 있다");
            for (int i = 0; i < 9; i++)
            {
                HudHit hit;
                Assert.IsTrue(Find(hud, HudAct.ThrowCell, out hit, i / 3, i % 3));
                Assert.AreEqual(!rc.BossCellTaken(i / 3, i % 3), hit.on);
            }
        }

        [Test]
        public void GraveRobber_WithNothingToThrow_SaysSo()
        {
            RunController rc = Placing(JobKind.GraveRobber);
            for (int i = rc.bag.items.Count - 1; i >= 0; i--) if (!rc.bag.items[i].data.countsAsBar) rc.bag.items.RemoveAt(i);
            Clean(rc);
            HudView v;
            Hud hud = Show(rc, out v);
            HudHit hit;
            Assert.IsFalse(Find(hud, HudAct.PlanThrow, out hit));
            Assert.IsTrue(Says(hud, "가방에 없다"));
        }

        [Test]
        public void Arsonist_PlansAndCancels()
        {
            RunController rc = Placing(JobKind.Arsonist);
            HudView v;
            Assert.IsTrue(Says(Show(rc, out v), "저울에 올린다"));
            Put(rc, PrototypeContent.FakeGold, 2, 0);
            Assert.IsTrue(Says(Show(rc, out v), "금괴와 돈은"), "금괴는 후보가 아니다");
            Clean(rc);
            int uid = Put(rc, PrototypeContent.Lead, 0, 0).uid;
            Clean(rc);
            Hud hud = Show(rc, out v);
            Click(hud, v, HudAct.PlanBurn, uid);
            Assert.AreEqual(uid, rc.BurnUid);
            Clean(rc);
            Click(hud, v, HudAct.CancelBurn);
            Assert.IsFalse(rc.BurnPlanned);
        }

        // ───── 시한 장치 ─────

        static void AddTimers(RunController rc, int powder)
        {
            for (int i = 0; i < powder; i++) rc.bag.Add(rc.FindDef(Stage2Items.Gunpowder));
            rc.bag.Add(rc.FindDef(Stage2Items.Electromagnet));
        }

        [Test]
        public void Timers_FitForEveryJob([Values] JobKind job, [Values(1, 3, 9)] int powder)
        {
            RunController rc = Placing(job, 1);
            AddTimers(rc, powder);
            if (job == JobKind.GraveRobber) for (int i = 0; i < 8; i++) rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
            // 창 크기와 상관없이 가방이 넘치는 줄은 이 시험의 일이 아니다: 직군 자리만 본다
            foreach (int[] size in HudLint.Sizes)
                foreach (string bad in HudLint.Look(rc, size))
                    Assert.IsFalse(bad.Contains("Timer") || bad.Contains("초") || bad.Contains("Throw") || bad.Contains("화약"), bad);
        }

        [Test]
        public void Timers_NothingToShow_DrawsNothing()
        {
            HudView v;
            Hud hud = Show(Placing(), out v);
            HudHit hit;
            Assert.IsFalse(Find(hud, HudAct.Timer, out hit));
            Assert.IsFalse(Says(hud, "시각 맞추기"));
        }

        [Test]
        public void Timers_ChangeTheTime_AndStopAtTheEnds([Values(JobKind.None, JobKind.Watchmaker)] JobKind job)
        {
            RunController rc = Placing(job);
            AddTimers(rc, 1);
            ItemInstance powder = null, magnet = null;
            foreach (ItemInstance it in rc.bag.items) { if (it.data.id == Stage2Items.Gunpowder) powder = it; if (it.data.id == Stage2Items.Electromagnet) magnet = it; }
            HudView v;
            Hud hud = Show(rc, out v);
            float was = powder.Timer;
            Click(hud, v, HudAct.Timer, powder.uid, HudCommands.EarlierOn);
            Assert.AreEqual(was - rc.TimerUnitSec, powder.Timer, 1e-4f);
            Click(hud, v, HudAct.Timer, powder.uid, HudCommands.LaterOn);
            Assert.AreEqual(was, powder.Timer, 1e-4f);
            // 켜져 있는 단추는 거절당하지 않고, 끝에서는 꺼진다
            foreach (ItemInstance it in new[] { powder, magnet })
                for (int code = 0; code < (it.data.hasTimer2 ? 4 : 2); code++)
                {
                    HudHit hit;
                    int guard = 0;
                    while (true)
                    {
                        Assert.IsTrue(Find(hud, HudAct.Timer, out hit, it.uid, code));
                        if (!hit.on) break;
                        v.note = "";
                        float t = it.Timer, t2 = it.Timer2;
                        Click(hud, v, HudAct.Timer, it.uid, code);
                        Assert.IsEmpty(v.note);
                        Assert.AreNotEqual(t + t2 * 10f, it.Timer + it.Timer2 * 10f);
                        Assert.Less(++guard, 60);
                    }
                    Assert.IsNotEmpty(hit.why);
                    string why;
                    float a = it.Timer, b = it.Timer2, unit = rc.TimerUnitSec;
                    if (code == 0) a -= unit; else if (code == 1) a += unit; else if (code == 2) b -= unit; else b += unit;
                    Assert.IsFalse(rc.TrySetTimer(it.uid, 0, a, b, out why), "꺼진 단추인데 규칙은 된다고 한다: " + code);
                }
        }

        [Test]
        public void Timers_InsideAShell()
        {
            RunController rc = Placing();
            ItemInstance shell = null, powder = new ItemInstance(90001, rc.FindDef(Stage2Items.Gunpowder));
            foreach (ItemInstance it in rc.bag.items) if (it.data.countsAsBar && it.CoreCount == 0) { shell = it; break; }
            shell.core = powder;
            Clean(rc);
            HudView v;
            Hud hud = Show(rc, out v);
            float was = powder.Timer;
            Click(hud, v, HudAct.Timer, shell.uid, 4 + HudCommands.EarlierOn);
            Assert.AreEqual(was - rc.TimerUnitSec, powder.Timer, 1e-4f, v.note);
        }

        // ───── 리플레이 ─────

        static ReplayClip Play(string kind, JobKind job = JobKind.None)
        {
            RunController rc = Placing(job);
            if (kind == "collapse") { Put(rc, PrototypeContent.FakeGold, 2, 0); Put(rc, PrototypeContent.FakeGold, 1, 2, true); }
            else PutFirst(rc);
            Ring(rc);
            Until(rc, () => rc.State == DealState.CollapseJudge && rc.Result.committed);
            ReplayClip clip = rc.LastReplay;
            Assert.IsTrue(clip.ready);
            if (kind == "near")
            {
                // 끝에서 0.3도를 넘긴 거래로 고쳐 쓴다
                clip.outcome = DealOutcome.Unlevel;
                clip.grade = DealGrade.None;
                clip.cashAfterG = clip.cashBeforeG;
                clip.payoutG = 0;
                clip.suspicionAfter = clip.suspicionBefore + 15;
                clip.clothStripped = true;
                for (int s = clip.steps - 20; s < clip.steps; s++) clip.thetaDeg[s] = clip.toleranceDeg + 0.3f;
                clip.finalDeg = clip.toleranceDeg + 0.3f;
            }
            return clip;
        }

        static List<string> LookReplay(ReplayClip clip, int[] size, float t, bool exporting, out Hud hud)
        {
            float k = HudLayout.Scale(size[0], size[1]);
            var v = new HudView { rc = null, w = size[0] / k, h = size[1] / k, clock = t };
            hud = new Hud();
            hud.BuildReplay(v, clip, t, exporting, 1f / 30f);
            List<string> bad = HudLint.Check(hud.g, v.w, v.h);
            // 튀어나와 다가오는 큰 글은 검사가 보지 않으므로 폭만 따로 본다
            foreach (HudDraw d in hud.g.draws)
                if (d.kind == HudKind.Text && d.zoom > 0.5f && d.zoom < 1.1f)
                {
                    float x0 = d.px + (d.x - d.px) * d.zoom, x1 = d.px + (d.x + d.w - d.px) * d.zoom;
                    if (x0 < 0f || x1 > v.w) bad.Add("화면 밖: " + d.text);
                }
            for (int i = 0; i < bad.Count; i++) bad[i] = t + "초 " + bad[i];
            return bad;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FirstDealControlsMatchInputAndFileAccess(bool touch)
        {
            RunController rc = Placing();
            Action<HudView, Hud> devices = (v, h) => { v.touch = touch; v.fileExport = false; v.canReplay = true; };
            foreach (int[] size in HudLint.Sizes)
            {
                var bad = HudLint.Look(rc, size, (v, h) => { devices(v, h); v.paused = true; },
                    1f, out Hud menu, out _);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                Assert.AreEqual(touch, Says(menu, "물건을 누르고 칸 선택"));
                Assert.AreEqual(!touch, Says(menu, "우클릭"));
                Assert.AreEqual(!touch, Says(menu, "Esc"));
            }
            PutFirst(rc);
            Ring(rc);
            Until(rc, () => rc.State == DealState.CollapseJudge);
            rc.Tick(2f);
            rc.ConfirmResult();
            Until(rc, () => rc.State == DealState.Maintenance);
            Assert.IsTrue(rc.TryPickLoot(0, out string why), why);
            rc.Tick(1f);
            Clean(rc, devices);
            Hud shop = Show(rc, out HudView view, devices);
            Assert.IsTrue(Find(shop, HudAct.Replay, out HudHit replay) && replay.on);
            Assert.IsFalse(Find(shop, HudAct.Export, out _));
            Assert.IsFalse(Says(shop, "Space"), "필수 금괴가 없으면 단축키도 잠긴다");
            HudCommands.Restock(view, PrototypeContent.FakeGold);
            shop.Build(view, .02f);
            Assert.AreEqual(!touch, Says(shop, "Space"));
            view.fileExport = true;
            shop.Build(view, .02f);
            Assert.IsTrue(Find(shop, HudAct.Export, out HudHit export) && export.on);
        }

        [Test]
        public void Replay_FitsAllTheWay([Values("success", "near", "collapse")] string kind)
        {
            ReplayClip clip = Play(kind);
            var all = new List<string>();
            foreach (int[] size in HudLint.Sizes)
                for (float t = 0f; t <= ReplayCut.TotalSec; t += 0.25f)
                {
                    Hud hud;
                    all.AddRange(LookReplay(clip, size, t, false, out hud));
                    Assert.IsTrue(Says(hud, "Esc") && Says(hud, "닫기"));
                    Assert.IsTrue(Find(hud, HudAct.CloseReplay, out HudHit close) && close.on);
                    Assert.AreEqual(HudAct.CloseReplay, hud.g.At(close.x + close.w / 2, close.y + close.h / 2).act);
                    all.AddRange(LookReplay(clip, size, t, true, out hud));
                    Assert.IsFalse(Find(hud, HudAct.CloseReplay, out _));
                    Assert.IsFalse(Says(hud, "닫기"));
                }
            Assert.IsEmpty(all, string.Join("\n", all));
        }

        [Test]
        public void Replay_TellsTheRightStory()
        {
            Hud hud;
            int[] size = HudLint.Sizes[0];
            ReplayClip won = Play("success");
            LookReplay(won, size, 0.9f, true, out hud);
            Assert.IsTrue(Says(hud, "거짓말"));
            LookReplay(won, size, 2.5f, true, out hud);
            Assert.IsTrue(Says(hud, "내가"));
            LookReplay(won, size, 7.5f, true, out hud);
            Assert.IsTrue(Says(hud, RewardText.Grade(won.grade)));
            LookReplay(won, size, 11.5f, true, out hud);
            Assert.IsTrue(Says(hud, Hud.Money(won.cashAfterG)));
            Assert.IsTrue(Says(hud, "+" + Hud.Money(won.cashAfterG - won.cashBeforeG)));
            LookReplay(won, size, 14f, true, out hud);
            Assert.IsTrue(Says(hud, "사기꾼의 저울"));

            ReplayClip near = Play("near");
            LookReplay(near, size, 7.5f, true, out hud);
            Assert.IsTrue(Says(hud, "아깝다"));
            Assert.IsTrue(Says(hud, "0.30°"));

            ReplayClip fell = Play("collapse");
            Assert.AreEqual(DealOutcome.Collapse, fell.outcome);
            LookReplay(fell, size, 6.2f, true, out hud);
            Assert.IsFalse(Says(hud, "쾅"), "도장이 찍히지 않은 거래다");
            LookReplay(fell, size, 7.5f, true, out hud);
            Assert.IsTrue(Says(hud, "무너졌다"));
            LookReplay(fell, size, 11f, true, out hud);
            Assert.IsFalse(Says(hud, "줄어든다"));
        }

        [Test]
        public void Replay_IsTheSameFrameWhenDrawnTwice()
        {
            ReplayClip clip = Play("success");
            var one = new Hud();
            var v = new HudView { w = 1600f, h = 900f };
            for (float t = 0f; t < 15f; t += 0.5f) one.BuildReplay(v, clip, t, true, 0.033f);
            one.BuildReplay(v, clip, 10f, true, 0.033f);
            Hud two;
            LookReplay(clip, new[] { 1600, 900 }, 10f, true, out two);
            Assert.AreEqual(two.g.draws.Count, one.g.draws.Count);
            for (int i = 0; i < one.g.draws.Count; i++)
            {
                Assert.AreEqual(two.g.draws[i].text, one.g.draws[i].text);
                Assert.AreEqual(two.g.draws[i].x, one.g.draws[i].x, 1e-3f);
                Assert.AreEqual(two.g.draws[i].zoom, one.g.draws[i].zoom, 1e-4f);
            }
        }

        // ───── 디버그 ─────

        [Test]
        public void Debug_FitsAndCarriesItsCodes([Range(0, 4)] int act)
        {
            RunController rc = Placing(JobKind.None, act);
            Action<HudView, Hud> open = (v, hud) => { v.debug = true; v.debugText = "해석 적분기 차이 0.012°\n60 fps"; };
            Clean(rc, open);
            HudView view;
            Hud shown = Show(rc, out view, open);
            for (int code = 0; code < 6; code++)
            {
                HudHit hit;
                Assert.IsTrue(Find(shown, HudAct.Debug, out hit, code));
                Assert.IsTrue(hit.on || hit.why.Length > 0);
            }
        }
    }
}
