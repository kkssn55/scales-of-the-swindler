using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>거래 하나를 어떻게 끝낼 것인가.</summary>
    public enum Take { Win, Unlevel, Collapse, Voided, Forfeit, Knock, Uncover, Rewind, RewindMidway, CollapseLate, Busted }

    /// <summary>각도를 대본대로 돌려주는 풀이. 다섯 보스를 모두 같은 식으로 성사, 실패, 붕괴까지 끌고 간다.</summary>
    public sealed class ScriptedSolver : IScaleSolver
    {
        public Func<int, float> script = step => 0f;
        public float ThetaDeg { get; private set; }
        public void Begin(ScaleModel model, float rustyInertiaMul) { ThetaDeg = 0f; }
        public float Step(int step) { return ThetaDeg = script(step); }
    }

    /// <summary>화면 한 프레임에 그려지는 것. PrototypeGame.SyncView와 같은 순서로 계산한다.</summary>
    public struct StageFrame
    {
        public DealState state;
        public CountdownPhase phase;
        public int deal, step, stepsLeft;
        public float stateTime, clock, theta, lamp, sway, lean, contractOut;
        public CameraPose want, camera;
        public StagePose.HandView left, right;
        public Xform body, contract;
        public bool hasProbe, stamped;
        public Vec3f probe;
        public Vec3f[] weights;             // 무대 좌표에서 보스 추의 가운데
        public NoirRig rig;

        /// <summary>등이 꺼져 있어 테이블이 보이지 않는 순간. 거래가 바뀌는 틈이다.</summary>
        public bool Dark { get { return lamp < 0.15f; } }
        public bool Is(DealState s, CountdownPhase p) { return state == s && phase == p; }
        public string Where { get { return state + (state == DealState.Countdown ? "/" + phase + " 스텝 " + step : "") + " " + stateTime.ToString("0.000") + "초"; } }
    }

    /// <summary>진짜 런을 1/60초씩 돌리며 프레임을 모두 적어 둔 필름.</summary>
    public sealed class StageReel
    {
        public const float Dt = 1f / 60f;
        public static readonly string[] BossIds = { "moneylender", "appraiser", "captain", "zealot", "devil" };

        public readonly List<StageFrame> frames = new List<StageFrame>();
        public readonly RunController rc;
        readonly ScriptedSolver solver = new ScriptedSolver();
        readonly Cascade gold = new Cascade();
        CameraPose camera;
        bool placed;
        float clock, rest;
        /// <summary>있으면 PrototypeGame처럼 플레이어가 끊은 순간을 잇는다. 없으면 StagePose의 식 그대로 찍는다.</summary>
        public StageGlue glue;

        public StageReel(int act, bool counter = false, uint seed = 20261220u)
        {
            rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), seed, solver);
            rc.StartRun();
            if (act > 0) rc.DebugJumpToAct(act);
            if (counter) rc.DebugForceCounter();
            Shoot(0f);
        }

        /// <summary>한 막의 첫 거래와, 성사했으면 정비를 지나 다음 거래의 배치까지.</summary>
        public static StageReel Film(int act, Take take, bool counter = false)
        {
            var reel = new StageReel(act, counter);
            reel.Play(take);
            return reel;
        }

        public void Run(Func<bool> until, float maxSec = 30f)
        {
            for (int i = 0; i < maxSec / Dt; i++)
            {
                if (until()) return;
                Tick();
            }
            Assert.Fail("상태가 넘어가지 않는다: " + rc.State);
        }

        public void Tick()
        {
            rc.Tick(Dt);
            Shoot(Dt);
        }

        /// <summary>요구한 수만큼 금괴를 올린다. trace는 첫 금괴의 흔적 (두드림 2, 천 벗김 4, 파기 5).</summary>
        public void PlaceBars(int trace = 0)
        {
            string why;
            for (int n = 0; n < rc.Round.requiredBars; n++)
            {
                ItemInstance bar = rc.bag.Add(rc.FindDef(PrototypeContent.FakeGold));
                if (n == 0) bar.trace = trace;
                bool on = false;
                for (int k = 0; k < 9 && !on; k++) on = rc.TryPlace(bar.uid, k % 3, k / 3, false, 1, out why);
                Assert.IsTrue(on, "금괴를 놓을 자리가 없다");
            }
        }

        public void Play(Take take)
        {
            string why;
            Run(() => rc.State == DealState.Placement);
            if (take == Take.Busted) rc.DebugSetSuspicion(95);      // 손가락을 튕기다가, 실패하면 적발된다
            for (int i = 0; i < 40; i++) Tick();
            if (take == Take.Forfeit) Assert.IsTrue(rc.Forfeit());
            else
            {
                PlaceBars(take == Take.Voided ? rc.boss.traceVoidAt : take == Take.Uncover ? rc.boss.traceUncoverAt : take == Take.Knock ? rc.boss.traceKnockAt : 0);
                float fall = rc.boss.collapseDeg, tol = rc.ToleranceDeg;
                if (take == Take.Unlevel || take == Take.Rewind || take == Take.Busted) solver.script = s => Math.Min(fall - 1f, tol + 1f) * V3.Step(0f, 120f, s);
                else if (take == Take.Collapse) solver.script = s => -(fall + 0.2f) * V3.Step(0f, 180f, s);
                else if (take == Take.CollapseLate) solver.script = s => (fall + 0.2f) * V3.Step(rc.StampStartStep - 60, rc.StampStartStep + 20, s);
                else solver.script = s => 0.6f * tol * V3.Sin(s * 0.03f) * (float)Math.Exp(-s * 0.006f);
                Assert.IsTrue(rc.RingBell(out why), why);
            }
            Shoot(0f);
            if (take == Take.RewindMidway)
            {
                Run(() => rc.Phase == CountdownPhase.Running && rc.StepIndex >= rc.StampStartStep - 6);
                rc.RequestRewind();
                Run(() => rc.State == DealState.Placement);
                for (int i = 0; i < 30; i++) Tick();
                return;
            }
            Run(() => rc.State == DealState.CollapseJudge);
            Assert.AreEqual(Expected(take), rc.Result.outcome, rc.boss.id + " " + take);
            if (take == Take.Rewind)
            {
                for (int i = 0; i < 40; i++) Tick();
                Assert.IsTrue(rc.CanRewind);
                rc.RequestRewind();
                Run(() => rc.State == DealState.Placement);
                for (int i = 0; i < 30; i++) Tick();
                return;
            }
            Run(() => rc.State != DealState.CollapseJudge);
            for (int i = 0; i < 40; i++) Tick();
            if (rc.State != DealState.Maintenance) return;
            Assert.IsTrue(S2.NextWithStock(rc));
            Shoot(0f);
            for (int i = 0; i < 110; i++) Tick();
        }

        static DealOutcome Expected(Take take)
        {
            switch (take)
            {
                case Take.Unlevel: case Take.Rewind: case Take.Busted: return DealOutcome.Unlevel;
                case Take.Collapse: case Take.CollapseLate: return DealOutcome.Collapse;
                case Take.Voided: return DealOutcome.Voided;
                case Take.Forfeit: return DealOutcome.Forfeit;
                default: return DealOutcome.Success;
            }
        }

        void Shoot(float dt)
        {
            clock += dt;
            DealResult r = rc.Result;
            bool ran = r != null && r.countdownRan, won = ran && r.outcome == DealOutcome.Success;
            bool pours = won && (rc.State == DealState.CollapseJudge || rc.State == DealState.Maintenance || rc.State == DealState.ActSettlement);
            float theta = DealClock.Rewinding(rc) ? CollapsePlan.RewindAngle(rc) : rc.CurrentThetaDeg;
            if (pours || ran && rc.State == DealState.CollapseJudge) theta = CollapsePlan.BeamAngle(r.finalDeg, ImpactFx.FxTime(rc.SinceVerdict));
            if (pours)
            {
                gold.Plan(7u + (uint)rc.DealNumber, r.payoutDueG, Rewards.Gems(r.grade));
                theta = gold.BeamDeg(theta, rc.SinceVerdict);
            }
            bool resting = !pours && (rc.State == DealState.Maintenance || rc.State == DealState.ActSettlement || rc.State == DealState.RunOver || rc.State == DealState.DealIntro);
            rest = resting ? rest * (float)Math.Exp(-5f * dt) : theta;
            if (resting) theta = rest;

            var f = new StageFrame
            {
                state = rc.State, phase = rc.Phase, deal = rc.DealNumber, step = rc.StepIndex, stepsLeft = rc.CountdownSteps - rc.StepIndex,
                stateTime = rc.StateTime, clock = clock, theta = theta, lamp = LightPlan.Lamp(rc, clock), sway = LightPlan.SwayDeg(rc), lean = StagePose.Lean(rc),
                contractOut = StagePose.ContractOut(rc), want = CameraPlan.At(rc), hasProbe = rc.Mods.probeMassKg > 0f, stamped = ImpactFx.Stamped(rc),
            };
            camera = placed ? CameraPose.Mix(camera, f.want, CameraPlan.Follow(rc.State, dt)) : f.want;
            placed = true;
            f.camera = camera;
            if (glue != null)
            {
                glue.Begin(rc, dt);
                f.lean = glue.Lean(f.lean);
                f.contractOut = glue.Contract(f.contractOut);
            }
            f.body = StagePose.Boss(f.lean, V3.Sin(clock * 1.3f));
            StagePose.Hands(rc, f.body, 0f, out f.left, out f.right);
            if (glue != null) glue.Hands(f.body, ref f.left, ref f.right);
            f.contract = StagePose.Contract(f.contractOut);
            float held;
            f.probe = StagePose.Probe(rc, theta, out held);
            if (glue != null) f.probe = glue.Probe(f.probe);
            f.weights = new Vec3f[rc.Round.weights.Length];
            for (int i = 0; i < f.weights.Length; i++)
            {
                Vec3f at = BossChoreography.WeightPosition(rc, i);
                at.y = StagePose.PanLocalY(at.y);
                f.weights[i] = StagePose.Pan(-1, theta).Point(at);
            }
            f.rig = new NoirRig();
            LightPlan.Apply(rc, f.rig, clock);
            f.rig.Lens = CameraPlan.Lens(rc, camera);
            frames.Add(f);
        }
    }

    /// <summary>찍어 둔 필름 모두. 다섯 보스를 열한 가지 끝으로 몰고 가고, 청진기는 맹인 감정사로 한 번 더 찍는다.</summary>
    public static class StageFilms
    {
        static List<StageReel> all;
        static readonly List<string> names = new List<string>();

        public static List<StageReel> All
        {
            get
            {
                if (all != null) return all;
                all = new List<StageReel>();
                for (int act = 0; act < StageReel.BossIds.Length; act++)
                    foreach (Take take in Enum.GetValues(typeof(Take)))
                    {
                        all.Add(StageReel.Film(act, take));
                        names.Add(StageReel.BossIds[act] + " " + take);
                        if (act == 0 || act != 1 && take != Take.Win) continue;
                        all.Add(StageReel.Film(act, take, true));
                        names.Add(StageReel.BossIds[act] + "(카운터) " + take);
                    }
                return all;
            }
        }

        public static string Name(int i) { return names[i]; }

        /// <summary>
        /// 앞뒤 프레임의 걸음보다 eps 넘게 큰 걸음을 모은다. 빠르게 움직이는 것은 앞뒤 걸음도 크므로 걸리지 않고, 순간 이동만 걸린다.
        /// 등이 꺼진 순간은 보이지 않으므로 뺀다. pick이 false인 자리는 세지 않는다.
        /// </summary>
        public static List<string> Jumps(Func<StageFrame, Vec3f> of, float eps, Func<StageFrame, StageFrame, bool> pick) { return Jumps(All, names, of, eps, pick); }

        public static List<string> Jumps(List<StageReel> reels, List<string> titles, Func<StageFrame, Vec3f> of, float eps, Func<StageFrame, StageFrame, bool> pick)
        {
            var worst = new Dictionary<string, KeyValuePair<float, string>>();
            for (int r = 0; r < reels.Count; r++)
            {
                List<StageFrame> f = reels[r].frames;
                for (int i = 1; i < f.Count; i++)
                {
                    float d = Size(of, f, i);
                    if (d < eps || d <= Math.Max(Size(of, f, i - 1), Size(of, f, i + 1)) + eps) continue;
                    if (f[i].Dark || f[i - 1].Dark || !pick(f[i - 1], f[i])) continue;
                    string key = Room(f[i - 1]) + " → " + Room(f[i]);
                    KeyValuePair<float, string> old;
                    if (worst.TryGetValue(key, out old) && old.Key >= d) continue;
                    worst[key] = new KeyValuePair<float, string>(d, key + ": " + d.ToString("0.000") + " (" + titles[r] + ", " + f[i - 1].Where + " → " + f[i].Where + ")");
                }
            }
            var list = new List<string>();
            foreach (KeyValuePair<float, string> w in worst.Values) list.Add(w.Value);
            return list;
        }

        static float Size(Func<StageFrame, Vec3f> of, List<StageFrame> f, int i) { return i < 1 || i >= f.Count ? 0f : V3.Dist(of(f[i]), of(f[i - 1])); }
        static string Room(StageFrame f) { return f.state + (f.state == DealState.Countdown ? "/" + f.phase : ""); }

        public static void NoJumps(string what, Func<StageFrame, Vec3f> of, float eps, Func<StageFrame, StageFrame, bool> pick)
        {
            List<string> jumps = Jumps(of, eps, pick);
            Assert.AreEqual(0, jumps.Count, what + "이(가) 순간 이동한다:\n" + string.Join("\n", jumps.ToArray()));
        }
    }

    /// <summary>무대의 자리: 접시, 소품, 도장, 받침과 부딪히지 않는 손.</summary>
    public class StagePoseTests
    {
        const float Finger = 0.016f;        // 손가락 하나의 두께
        const float StandR = 0.07f;
        const float Nap = 0.002f;           // 벨벳의 털: 이만큼 눌리는 것은 보이지 않는다

        // ───── 접시 ─────

        [Test]
        public void Pans_HangUnderTheBeamEnds_AndStayLevelWhileTheDealIsOn()
        {
            for (float deg = -15f; deg <= 15f; deg += 0.25f)
            {
                float tilt = StageGeometry.PanTiltDeg(deg);
                Assert.LessOrEqual(Math.Abs(tilt), ScaleGeometry.HingeLimitDeg, deg + "°: 끝까지 넘어가도 접시가 뒤집히지 않는다");
                if (Math.Abs(deg) <= 3f) Assert.Less(Math.Abs(tilt), 0.5f, "허용 띠 안에서는 수평으로 보인다");
                for (int side = -1; side <= 1; side += 2)
                {
                    Vec3f hook = Xform.RotZ(deg).Point(V3.Of(side * StageGeometry.HookX, StageGeometry.HookY, 0f));
                    Vec3f floor = StagePose.Pan(side, deg).Point(V3.Of(side * ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop, 0f));
                    Assert.AreEqual(StageGeometry.HangLength, V3.Dist(hook, floor), 1e-4f, "사슬은 늘어나지 않는다");
                    Assert.Less(floor.y, hook.y - 0.2f, "고리 아래에 있다");
                    Assert.Less(Math.Abs(floor.x - hook.x), StageGeometry.PanRimR * 0.5f, deg + "°: 고리 밑에서 벗어났다");
                }
            }
        }

        [Test]
        public void Pans_NeverTouchTheTableOrTheStand()
        {
            for (float deg = -15f; deg <= 15f; deg += 0.25f)
                for (int side = -1; side <= 1; side += 2)
                    for (int rim = -1; rim <= 1; rim += 2)
                    {
                        Vec3f edge = StagePose.Pan(side, deg).Point(V3.Of(side * ScaleGeometry.PanCenterX + rim * StageGeometry.PanRimR, -ScaleGeometry.PanDrop, 0f));
                        Assert.Greater(edge.y, StageGeometry.TableY + 0.02f, deg + "°: 접시가 테이블에 닿는다");
                        Assert.Greater(side * edge.x, StandR, deg + "°: 접시가 기둥에 닿는다");
                    }
        }

        // ───── 소품 ─────

        [Test]
        public void EveryItem_InEveryCell_StaysInsideTheRim()
        {
            RunController rc = new StageReel(0).rc;
            rc.Tick(3f);
            int seen = 0;
            foreach (ItemDef def in Stage2Items.All())
            {
                if (!def.placeable) continue;
                ItemInstance it = rc.bag.Add(def);
                for (int k = 0; k < 18; k++)
                {
                    string why;
                    if (k >= 9 && !def.CanRotate || !rc.TryPlace(it.uid, k % 3, k / 3 % 3, k >= 9, 1, out why)) continue;
                    PlacedItem p = rc.layout.placed[0];
                    rc.RemoveFromPan(it.uid);
                    Vec3f pos, size;
                    float yaw;
                    StagePose.Item(def, p.cell, p.rotated, out pos, out size, out yaw);
                    Xform at = Xform.Move(pos) * Xform.RotY(yaw);
                    for (int c = 0; c < 4; c++)
                    {
                        Vec3f corner = at.Point(V3.Of((c % 2 - 0.5f) * size.x, 0f, (c / 2 - 0.5f) * size.z));
                        float r = (float)Math.Sqrt((corner.x - ScaleGeometry.PanCenterX) * (corner.x - ScaleGeometry.PanCenterX) + corner.z * corner.z);
                        Assert.LessOrEqual(r, StageGeometry.PanRimR, def.id + " " + ScaleGeometry.CellName(p.cell.x, p.cell.y) + ": 접시의 테를 넘는다");
                    }
                    float floor = -ScaleGeometry.PanDrop;
                    if (p.cell.z == PlacedItem.HangLayer) Assert.Less(pos.y + size.y * 0.5f, floor, def.id + ": 매단 추는 접시 밑에 있다");
                    else if (!def.IsCover) Assert.GreaterOrEqual(pos.y - size.y * 0.5f, floor - 1e-4f, def.id + ": 접시를 뚫는다");
                    seen++;
                }
            }
            Assert.Greater(seen, 200, "거의 모든 칸을 보았다");
        }

        [Test]
        public void HungWeight_StaysAboveTheTable_AtAnyAngle()
        {
            RunController rc = new StageReel(0).rc;
            ItemDef def = rc.FindDef(Stage2Items.UnderWeight);
            for (int col = 0; col < 3; col++)
                for (float deg = -15f; deg <= 15f; deg += 0.5f)
                {
                    Vec3f pos, size;
                    float yaw;
                    StagePose.Item(def, new Cell3(col, 1, PlacedItem.HangLayer), false, out pos, out size, out yaw);
                    Xform pan = StagePose.Pan(1, deg);
                    for (int c = -1; c <= 1; c += 2)
                        Assert.Greater(pan.Point(V3.Of(pos.x + c * size.x * 0.5f, pos.y - size.y * 0.5f, 0f)).y, StageGeometry.TableY, "열 " + col + ", " + deg + "°: 추가 테이블을 뚫는다");
                }
        }

        [Test]
        public void BossWeights_StandOnTheirPan_InEveryDeal()
        {
            foreach (BossDef boss in Stage2Content.Campaign())
                foreach (RoundDef round in boss.rounds)
                    foreach (BossWeight w in round.weights)
                    {
                        Vec3f at = BossChoreography.WeightCell(w);
                        float half = BossChoreography.WeightSize(w.massKg) * 0.5f, x = Math.Abs(at.x + ScaleGeometry.PanCenterX) + half, z = Math.Abs(at.z) + half;
                        Assert.LessOrEqual(Math.Sqrt(x * x + z * z), StageGeometry.PanRimR, boss.id + ": 추가 접시의 테를 넘는다");
                        Assert.AreEqual(-ScaleGeometry.PanDrop, StagePose.PanLocalY(at.y) - half, 1e-4f, boss.id + ": 추가 접시에서 떠 있다");
                    }
        }

        // ───── 손 ─────

        [Test]
        public void Hands_NeverGoBelowTheTable()
        {
            for (int r = 0; r < StageFilms.All.Count; r++)
                foreach (StageFrame f in StageFilms.All[r].frames)
                {
                    float low = Math.Min(f.left.at.y, f.right.at.y);
                    Assert.GreaterOrEqual(low, StageGeometry.TableY - Nap, StageFilms.Name(r) + ", " + f.Where);
                }
        }

        /// <summary>손끝에서 손목까지와 팔의 가운데 줄이 기둥에서 얼마나 떨어져 있는가. 기둥 높이를 벗어난 점은 뺀다.</summary>
        static float StandGap(StagePose.HandView h, bool arm)
        {
            float tip = h.shape == HandShape.Rest ? -0.115f : h.shape == HandShape.Snap ? -0.07f : -0.04f, gap = 1f;
            for (int i = 0; i <= 40; i++)
            {
                float k = i / 40f;
                Vec3f p = arm ? h.arm.Point(V3.Of(0f, 0f, k)) : h.hand.Point(V3.Of(0f, StagePose.WristUp, V3.Mix(tip, StagePose.WristBack, k)));
                if (p.y < 0f) gap = Math.Min(gap, (float)Math.Sqrt(p.x * p.x + p.z * p.z));
            }
            return gap;
        }

        static void ClearOfTheStand(bool right, bool arm)
        {
            var worst = new SortedDictionary<string, KeyValuePair<float, string>>();
            for (int r = 0; r < StageFilms.All.Count; r++)
                foreach (StageFrame f in StageFilms.All[r].frames)
                {
                    float gap = StandGap(right ? f.right : f.left, arm);
                    if (f.Dark || gap >= StandR - Finger) continue;
                    string key = f.state + "/" + (f.state == DealState.Countdown ? f.phase.ToString() : "");
                    KeyValuePair<float, string> old;
                    if (worst.TryGetValue(key, out old) && old.Key <= gap) continue;
                    worst[key] = new KeyValuePair<float, string>(gap, StageFilms.Name(r) + ", " + f.Where + ": 기둥 가운데에서 " + gap.ToString("0.000") + " m");
                }
            var text = new List<string>();
            foreach (KeyValuePair<float, string> w in worst.Values) text.Add(w.Value);
            Assert.AreEqual(0, text.Count, "기둥을 지난다:\n" + string.Join("\n", text.ToArray()));
        }

        [Test] public void LeftHand_GoesAroundTheStand() { ClearOfTheStand(false, false); }
        [Test] public void LeftArm_GoesAroundTheStand() { ClearOfTheStand(false, true); }

        [Test]
        public void RightHand_GoesAroundTheStand() { ClearOfTheStand(true, false); }

        [Test]
        public void RightArm_GoesAroundTheStand() { ClearOfTheStand(true, true); }

        // ───── 도장과 계약서 ─────

        [Test]
        public void Stamp_HoversThroughTheWindow_AndLandsOnlyAtTheEnd()
        {
            float paper = StageGeometry.TableY + StagePose.PaperThick;
            int hovered = 0, landed = 0;
            for (int r = 0; r < StageFilms.All.Count; r++)
            {
                StageReel reel = StageFilms.All[r];
                foreach (StageFrame f in reel.frames)
                {
                    if (!f.right.stamp) continue;
                    float gap = f.right.at.y - paper;
                    string where = StageFilms.Name(r) + ", " + f.Where;
                    bool over = Math.Abs(f.right.at.x - BossChoreography.StampSpot.x) < 0.001f && Math.Abs(f.right.at.z - BossChoreography.StampSpot.z) < 0.001f;
                    Assert.GreaterOrEqual(gap, over ? -0.0005f : -StagePose.PaperThick - Nap, where + ": 도장이 종이나 테이블을 뚫는다");
                    if (f.Is(DealState.Countdown, CountdownPhase.Running))
                    {
                        if (over && f.stepsLeft > BossChoreography.StampSlamSteps) Assert.Greater(gap, 0.02f, where + ": 마지막 0.14초 전에 종이에 닿는다");
                        bool window = f.step >= reel.rc.StampStartStep && f.stepsLeft >= BossChoreography.StampSlamSteps;
                        if (window) { Assert.Less(gap, 0.06f, where + ": 종이 바로 위에 떠 있어야 한다"); hovered++; }
                    }
                    if (f.state == DealState.CollapseJudge && f.stamped && f.stateTime < BossChoreography.StampHoldSec)
                    {
                        Assert.Less(gap, 0.002f, where + ": 찍힌 순간에는 종이에 닿아 있다");
                        landed++;
                    }
                }
            }
            Assert.Greater(hovered, 500);
            Assert.Greater(landed, 50);
        }

        [Test]
        public void Contract_LiesUnderTheStamp_BeforeItComesDown()
        {
            Vec3f lo, hi;
            PropModels.Build("contract").Bounds(out lo, out hi);
            for (int r = 0; r < StageFilms.All.Count; r++)
                foreach (StageFrame f in StageFilms.All[r].frames)
                {
                    if (!f.right.stamp || f.right.at.y > StageGeometry.TableY + 0.06f || V3.Dist(V3.Of(f.right.at.x, 0f, f.right.at.z), V3.Of(BossChoreography.StampSpot.x, 0f, BossChoreography.StampSpot.z)) > 0.01f) continue;
                    Vec3f d = V3.Sub(f.right.at, f.contract.t);
                    float x = V3.Dot(d, f.contract.x), z = V3.Dot(d, f.contract.z);
                    Assert.IsTrue(x > lo.x && x < hi.x && z > lo.z && z < hi.z, StageFilms.Name(r) + ", " + f.Where + ": 도장이 계약서 밖에 찍힌다");
                }
        }
    }

    /// <summary>
    /// 이어짐: 화면에 있는 것은 두 프레임(1/60초) 사이에 순간 이동하지 않는다. StageGlue 없이 StagePose의 식만으로 이어져야 한다.
    /// </summary>
    public class StageContinuityTests
    {
        const float HandEps = 0.03f, ThingEps = 0.02f;

        static bool Rewinds(StageFrame a, StageFrame b) { return a.Is(DealState.Countdown, CountdownPhase.RewindPlayback) || b.Is(DealState.Countdown, CountdownPhase.RewindPlayback); }
        static bool InspectionEnds(StageFrame a, StageFrame b) { return a.Is(DealState.Countdown, CountdownPhase.Inspection) && !b.Is(DealState.Countdown, CountdownPhase.Inspection); }
        static bool LeavesJudge(StageFrame a, StageFrame b) { return a.state == DealState.CollapseJudge && b.state != DealState.CollapseJudge && !Rewinds(a, b); }
        static bool EntersJudge(StageFrame a, StageFrame b) { return a.state != DealState.CollapseJudge && b.state == DealState.CollapseJudge; }
        static bool Anywhere(StageFrame a, StageFrame b) { return true; }
        static Vec3f Left(StageFrame f) { return f.left.at; }
        static Vec3f Right(StageFrame f) { return f.right.at; }
        static Vec3f Contract(StageFrame f) { return f.contract.t; }
        static Vec3f Body(StageFrame f) { return f.body.Point(V3.Of(0f, 0.45f, 0f)); }
        static Vec3f Probe(StageFrame f) { return f.hasProbe ? f.probe : V3.Zero; }

        // ───── 튀지 않는 곳 ─────

        [Test] public void LeftHand_MovesWithoutJumps() { StageFilms.NoJumps("왼손", Left, HandEps, Anywhere); }
        [Test] public void RightHand_MovesWithoutJumps() { StageFilms.NoJumps("오른손", Right, HandEps, Anywhere); }
        [Test] public void BossBody_MovesWithoutJumps() { StageFilms.NoJumps("보스의 몸", Body, ThingEps, Anywhere); }
        [Test] public void Contract_SlidesWithoutJumps() { StageFilms.NoJumps("계약서", Contract, ThingEps, Anywhere); }

        [Test]
        public void Weights_FlyWithoutJumps()
        {
            StageFilms.NoJumps("보스의 추", f => f.weights[0], ThingEps, (a, b) => a.deal == b.deal);
            StageFilms.NoJumps("보스의 마지막 추", f => f.weights[f.weights.Length - 1], ThingEps, (a, b) => a.deal == b.deal);
        }

        [Test]
        public void Beam_TurnsWithoutJumps() { StageFilms.NoJumps("빔(도)", f => V3.Of(f.theta, 0f, 0f), 1f, Anywhere); }

        [Test]
        public void Camera_FollowsWithoutJumps()
        {
            StageFilms.NoJumps("카메라", f => f.camera.pos, ThingEps, Anywhere);
            StageFilms.NoJumps("카메라의 시선", f => f.camera.target, ThingEps, Anywhere);
        }

        // ───── 한때 튀던 이음매 ─────

        [Test]
        public void IntroHand_CarriesOneWeightAfterAnother() { StageFilms.NoJumps("추를 옮기는 오른손", Right, HandEps, (a, b) => b.state == DealState.DealIntro); }

        [Test]
        public void LeftHand_LeavesThePan_WhenTheInspectionEnds() { StageFilms.NoJumps("살피던 왼손", Left, HandEps, InspectionEnds); }

        [Test]
        public void ProbeHand_ReachesAndReturns() { StageFilms.NoJumps("청진기를 쥔 왼손", Left, HandEps, (a, b) => a.hasProbe); }

        [Test]
        public void Probe_ReachesAndReturns() { StageFilms.NoJumps("청진기", Probe, ThingEps, Anywhere); }

        [Test]
        public void RightHand_OnRewind() { StageFilms.NoJumps("되감을 때의 오른손", Right, HandEps, Rewinds); }

        [Test]
        public void RightHand_WhenTheVerdictStartsOrCloses() { StageFilms.NoJumps("판정 화면 앞뒤의 오른손", Right, HandEps, (a, b) => LeavesJudge(a, b) || EntersJudge(a, b)); }

        [Test]
        public void BossBody_LeansSmoothlyAcrossStates() { StageFilms.NoJumps("보스의 몸", Body, ThingEps, (a, b) => a.state != b.state || a.phase != b.phase); }

        [Test]
        public void Contract_IsPutAwaySmoothly() { StageFilms.NoJumps("계약서", Contract, ThingEps, (a, b) => InspectionEnds(a, b) || LeavesJudge(a, b)); }

        [Test]
        public void Beam_OnRewind() { StageFilms.NoJumps("되감을 때의 빔(도)", f => V3.Of(f.theta, 0f, 0f), 1f, Rewinds); }

        // ───── 플레이어가 끊은 순간 ─────

        /// <summary>한 프레임에 이보다 멀리 가면 순간 이동이다. 가장 빠른 손(추를 옮기는 손)도 이보다 느리다.</summary>
        const float Teleport = 0.17f;

        /// <summary>상태가 바뀌는 프레임. 그 앞에서 손이 한창 움직이다 멈추는 것은 끊은 것이지 튄 것이 아니다.</summary>
        static bool Cuts(StageFrame a, StageFrame b) { return a.state != b.state || a.phase != b.phase; }

        static void Watch(string what, bool glued, Action<StageReel> play)
        {
            var reels = new List<StageReel>();
            var titles = new List<string>();
            for (int act = 0; act < StageReel.BossIds.Length; act++)
                foreach (bool counter in new[] { false, true })
                {
                    var reel = new StageReel(act, counter);
                    if (glued) reel.glue = new StageGlue();
                    play(reel);
                    reels.Add(reel);
                    titles.Add(reel.rc.boss.id + (counter ? "(카운터)" : ""));
                }
            var bad = new List<string>();
            bad.AddRange(StageFilms.Jumps(reels, titles, Left, HandEps, Cuts));
            bad.AddRange(StageFilms.Jumps(reels, titles, Right, HandEps, Cuts));
            bad.AddRange(StageFilms.Jumps(reels, titles, Body, ThingEps, Anywhere));
            bad.AddRange(StageFilms.Jumps(reels, titles, Contract, ThingEps, Anywhere));
            bad.AddRange(StageFilms.Jumps(reels, titles, Probe, HandEps, Anywhere));
            for (int r = 0; r < reels.Count; r++)
                for (int i = 1; i < reels[r].frames.Count; i++)
                {
                    StageFrame a = reels[r].frames[i - 1], b = reels[r].frames[i];
                    if (a.Dark || b.Dark) continue;
                    float far = Math.Max(V3.Dist(Left(a), Left(b)), V3.Dist(Right(a), Right(b)));
                    if (far > Teleport) bad.Add(titles[r] + ", " + b.Where + ": 손이 한 프레임에 " + far.ToString("0.000") + " m");
                }
            Assert.AreEqual(0, bad.Count, what + ":\n" + string.Join("\n", bad.ToArray()));
        }

        static void Wait(StageReel reel, float sec) { for (float t = 0f; t < sec; t += StageReel.Dt) reel.Tick(); }

        [TestCase(0.52f)]
        [TestCase(0.6f)]
        [TestCase(1.1f)]
        public void SkippedIntro_LetsTheHandsGoHome(float at)
        {
            Watch("소개를 " + at + "초에 건너뛰었다", true, reel =>
            {
                Wait(reel, at);
                Assert.IsTrue(reel.rc.SkipIntro());
                Wait(reel, 0.5f);
                Assert.AreEqual(BossChoreography.RightRest.x, Right(reel.frames[reel.frames.Count - 1]).x, 1e-4f);
            });
        }

        [TestCase(0.2f)]
        [TestCase(0.6f)]
        [TestCase(0.95f)]
        [TestCase(1.4f)]
        public void RewindingEarly_LetsTheHandsGoHome(float at)
        {
            Watch("종을 울리고 " + at + "초에 되감았다", true, reel =>
            {
                string why;
                reel.Run(() => reel.rc.State == DealState.Placement);
                reel.PlaceBars(at < 0.5f ? 0 : reel.rc.boss.traceUncoverAt);
                Assert.IsTrue(reel.rc.RingBell(out why), why);
                Wait(reel, at);
                reel.rc.RequestRewind();
                Wait(reel, 0.8f);
                Assert.AreEqual(DealState.Placement, reel.rc.State);
                Assert.AreEqual(BossChoreography.LeftRest.x, Left(reel.frames[reel.frames.Count - 1]).x, 1e-4f);
            });
        }

        [TestCase(0.1f)]
        [TestCase(0.9f)]
        public void RewindingAVoidedDeal_LetsTheHandsGoHome(float at)
        {
            Watch("파기되고 " + at + "초에 되감았다", true, reel =>
            {
                string why;
                reel.Run(() => reel.rc.State == DealState.Placement);
                reel.PlaceBars(reel.rc.boss.traceVoidAt);
                Assert.IsTrue(reel.rc.RingBell(out why), why);
                reel.Run(() => reel.rc.State == DealState.CollapseJudge);
                Wait(reel, at);
                reel.rc.RequestRewind();
                Wait(reel, 0.6f);
                Assert.AreEqual(DealState.Placement, reel.rc.State);
            });
        }

        /// <summary>결과를 일찍 넘겨도 손은 하던 일을 마친다. 이음매가 필요 없다: 판정이 난 때부터 센 시각으로 움직인다.</summary>
        [TestCase(0.05f)]
        [TestCase(0.35f)]
        [TestCase(0.75f)]
        public void ConfirmingEarly_LetsTheHandsFinish(float at)
        {
            Watch("결과를 " + at + "초에 넘겼다", false, reel =>
            {
                string why;
                reel.Run(() => reel.rc.State == DealState.Placement);
                reel.PlaceBars();
                Assert.IsTrue(reel.rc.RingBell(out why), why);
                reel.Run(() => reel.rc.State == DealState.CollapseJudge);
                Wait(reel, at);
                Assert.IsTrue(reel.rc.ConfirmResult());
                Assert.AreEqual(DealState.Maintenance, reel.rc.State);
                Wait(reel, 1.6f);
                Assert.AreEqual(BossChoreography.LeftRest.x, Left(reel.frames[reel.frames.Count - 1]).x, 1e-4f);
            });
        }
    }
}
