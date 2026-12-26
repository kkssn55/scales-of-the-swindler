using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>
    /// 가방과 접시 사이의 드래그 한 번 (명세 3.4, 2.2). 드래그하는 동안에는 배치를 건드리지 않고,
    /// 놓는 순간에만 옮긴다. 그래서 놓을 수 없는 곳에 놓거나 드래그가 취소되면 소품은 원래 자리에 그대로 있다.
    /// </summary>
    public sealed class DragSession
    {
        readonly RunController rc;

        public bool Active { get; private set; }
        public int Uid { get; private set; }
        public bool FromPan { get; private set; }
        public bool Rotated { get; private set; }
        public int WalkDir { get; private set; }

        bool carried;
        /// <summary>단추를 뗀 채로 들고 있는가: 가방의 소품을 눌러서 집었거나, 끄는 도중에 창을 떠났다. 다음에 누르는 자리에 놓는다. 드래그가 끝나면 저절로 풀린다.</summary>
        public bool Carried { get { return Active && carried; } }

        /// <summary>단추를 떼도 손에 붙어 있게 한다.</summary>
        public void Carry() { carried = Active; }

        public static bool IsTap(bool touch, float distancePx, int screenHeight, float elapsedSeconds, int elapsedFrames)
        {
            float limit = touch ? Math.Max(8f, screenHeight * 0.018f) : 8f;
            // 인접 프레임에서 눌렀다 떼면 사이에 누른 채로 관측된 프레임이 없다.
            // 한 프레임의 렌더링 지연을 길게 누른 시간으로 오인하지 않는다.
            return distancePx < limit && (touch || elapsedSeconds < 0.35f || elapsedFrames == 1);
        }

        public DragSession(RunController rc) { this.rc = rc; }

        public ItemDef Def { get { return Active ? rc.layout.DefOf(Uid) : null; } }

        /// <summary>가방의 소품이나 접시 위 소품을 집는다. 배치 단계에서만 된다.</summary>
        public bool Begin(int uid)
        {
            Active = false;
            carried = false;
            if (rc.State != DealState.Placement) return false;
            ItemDef def = rc.layout.DefOf(uid);
            if (def == null) return false;
            if (Bag.IsCashUid(uid) && rc.bag.CashSackG(Bag.CashSackIndex(uid), rc.rules) <= 0) return false;
            Uid = uid;
            Rotated = false;
            WalkDir = 1;
            int index = rc.layout.IndexOf(uid);
            FromPan = index >= 0;
            if (FromPan)
            {
                Rotated = rc.layout.placed[index].rotated;
                WalkDir = rc.layout.placed[index].walkDir < 0 ? -1 : 1;
            }
            Active = true;
            return true;
        }

        /// <summary>금괴를 가로·세로로 돌린다.</summary>
        public void Rotate()
        {
            ItemDef def = Def;
            if (def != null && def.CanRotate) Rotated = !Rotated;
        }

        /// <summary>쥐가 걸어갈 방향을 뒤집는다.</summary>
        public void FlipWalkDir() { WalkDir = -WalkDir; }

        /// <summary>점유 칸 수 (열, 행). 스냅에 쓴다.</summary>
        public void Footprint(out int cols, out int rows)
        {
            cols = rows = 1;
            ItemDef def = Def;
            if (def == null) return;
            if (def.IsCover) { cols = def.coverSize.x; rows = def.coverSize.y; }
            else PanLayout.Footprint(def, Rotated, out cols, out rows);
        }

        /// <summary>배치 단계가 끝났으면 (종, 시간 만료) 드래그를 취소한다. 취소됐으면 true.</summary>
        public bool CancelIfNotPlacing()
        {
            if (!Active || rc.State == DealState.Placement) return false;
            Active = false;
            return true;
        }

        public bool CanDropAt(int col, int row, out Cell3 cell, out string reason)
        {
            cell = new Cell3(col, row, 0);
            if (!Active) { reason = "드래그 중이 아니다"; return false; }
            return rc.CanMove(Uid, col, row, Rotated, out cell, out reason);
        }

        /// <summary>접시 칸에 놓는다. 놓을 수 없으면 원래 자리로 돌아간다 (아무것도 바뀌지 않는다).</summary>
        public bool DropAt(int col, int row, out string reason)
        {
            if (!Active) { reason = "드래그 중이 아니다"; return false; }
            Active = false;
            return rc.TryMove(Uid, col, row, Rotated, WalkDir, out reason);
        }

        /// <summary>가방 위에 놓는다. 접시에서 집은 소품이면 가방으로 돌아간다.</summary>
        public void DropOnBag()
        {
            if (!Active) return;
            Active = false;
            if (FromPan) rc.RemoveFromPan(Uid);
        }

        /// <summary>격자 밖, 보스 접시 등 아무 데도 아닌 곳에 놓거나 취소한다. 원래 자리 그대로.</summary>
        public void Cancel() { Active = false; }
    }

    public struct HandPose
    {
        public Vec3f pos;
        public bool holdingStamp;       // 도장을 들고 있다
        public bool taking;             // 성사: 금괴를 쥐고 가져간다
        public bool tapping;            // 소품을 두드리는 중
        public bool snatching;          // 천을 잡아채 물러나는 중 (2단계 명세 4.1)
        public bool snapping;           // 의심 75% 이상: 손가락을 탁탁 튕긴다
        public CounterKind presenting;  // 거래 소개에서 꺼내 보이는 카운터
    }

    /// <summary>
    /// 상태가 바뀌어도 끊기지 않는 연출의 시각. 판정 화면을 언제 넘기든 손과 등과 배는 판정이 난 때부터 센 시각으로 하던 일을 마친다.
    /// 되감기에서는 무엇을 보다가 되감았는지를 기록에서 알아낸다.
    /// </summary>
    public static class DealClock
    {
        /// <summary>판정이 난 뒤로 흐른 시간 (초). 이번 거래의 판정이 아직 없으면 −1.</summary>
        public static float Verdict(RunController rc)
        {
            if (rc.Result == null) return -1f;
            switch (rc.State)
            {
                case DealState.CollapseJudge: return rc.StateTime;
                case DealState.Maintenance:
                case DealState.ActSettlement: return rc.SinceVerdict;
                case DealState.RunOver:
                case DealState.TrueEnding: return rc.SinceVerdict + rc.StateTime;      // SinceVerdict는 여기서 멈춰 있다
                default: return -1f;
            }
        }

        public static bool Rewinding(RunController rc) { return rc.State == DealState.Countdown && rc.Phase == CountdownPhase.RewindPlayback; }

        /// <summary>
        /// 지금의 되감기가 판정 화면에서 시작했는가 (그때의 시각은 rc.SinceVerdict에 멈춰 있다). 3초 도중에 되감았으면 false.
        /// 끝까지 돌았거나, 넘어간 각도이거나, 밀수품이 들킨 기록이면 판정이 난 것이다.
        /// </summary>
        public static bool RewindsVerdict(RunController rc)
        {
            int n = rc.recorder.Count;
            if (!Rewinding(rc) || n == 0) return false;
            return n >= rc.CountdownSteps || Math.Abs(rc.recorder.ThetaAt(n - 1)) >= rc.boss.collapseDeg
                || rc.boss.voidOnExposedContraband && rc.CountdownModel.CountExposedContraband(rc.ClothStripped) > 0;
        }

        /// <summary>되감기에서 손과 몸이 제자리로 돌아가는 데 쓰는 시간. 재생이 한순간이면 배치로 넘어가서 마저 돌아간다 (StageGlue).</summary>
        public static float RewindReturnSec(RunController rc)
        {
            float p = rc.RewindPlaybackSec;
            return p < 0.12f ? 0.30f : Math.Min(0.35f, p);
        }
    }

    /// <summary>
    /// 보스 양손과 정품 추의 연출 (명세 2.1). 런 상태와 시각만 보고 위치를 계산하는 순수 함수라서
    /// 되감기나 일시정지에서도 따로 맞출 것이 없다. 좌표는 피벗이 원점인 저울 좌표 (x: 플레이어 쪽 +, y: 위, z: 보스 쪽 +).
    /// </summary>
    public static class BossChoreography
    {
        public const float WeightPlaceFraction = 0.8f;      // 소개 연출의 앞 80% 동안 추를 놓는다
        public const int StampDescendSteps = 20;            // 도장 구간이 시작되기 0.2초 전부터 종이 바로 위까지 내려온다
        public const int StampSlamSteps = 14;               // 3초의 마지막 0.14초: 살짝 들었다가 내리찍는다
        public const float TableTopY = -0.305f;
        public const float StampDownY = -0.285f;            // 종이에 닿은 높이
        public const float StampHoverY = -0.245f;           // 도장 구간 내내 여기서 떨고 있다
        public const float StampUpY = -0.12f;
        public const float StampHoldSec = 0.08f;            // 찍은 채로 멈춰 있는 시간 (히트스톱)
        public const float StampLiftSec = 0.24f;            // 도장을 떼는 때
        public const float TakeStartSec = 0.4f;             // 성사: 0.4초에 금괴를 잡고 1.0초까지 가져간다
        public const float TakeEndSec = 1.0f;
        const float TakeReachSec = 0.08f;                   // 도장이 눌려 있는 동안 왼손이 접시로 떠난다
        public const float LiftSec = .54f;
        const float WithdrawSec = 0.30f;                    // 접시에서, 또는 도장을 들고 제자리로 물러나는 시간
        /// <summary>추 하나의 시간 중 앞의 이만큼은 빈손이 추 자리로 돌아오는 데 쓴다. 추가 닿는 때(WeightLandSec)는 그대로다.</summary>
        public const float IntroReachFraction = 0.4f;

        public static readonly Vec3f LeftRest = new Vec3f(-0.45f, -0.29f, 0.30f);
        public static readonly Vec3f RightRest = new Vec3f(-0.15f, -0.29f, 0.30f);
        public static readonly Vec3f WeightTray = new Vec3f(-0.30f, -0.28f, 0.34f);     // 추를 꺼내 오는 자리
        public static readonly Vec3f StampSpot = new Vec3f(-0.115f, StampUpY, -0.212f);  // 저울 앞, 플레이어가 보는 자리
        public static readonly Vec3f PlayerPanHover = new Vec3f(ScaleGeometry.PanCenterX, -0.02f, 0f);
        public static readonly Vec3f PlayerPanGrab = new Vec3f(ScaleGeometry.PanCenterX, -0.045f, 0f);    // 금괴를 움켜쥐는 자리
        public static readonly Vec3f TakeTarget = new Vec3f(-0.30f, -0.22f, 0.36f);

        static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
        static float Smooth(float v) { v = Clamp01(v); return v * v * (3f - 2f * v); }

        static Vec3f Lerp(Vec3f a, Vec3f b, float k)
        {
            return new Vec3f(a.x + (b.x - a.x) * k, a.y + (b.y - a.y) * k, a.z + (b.z - a.z) * k);
        }

        /// <summary>정품 추의 크기 (한 변, m). 무거울수록 크다.</summary>
        public static float WeightSize(float massKg) { return 0.035f + 0.01f * massKg; }

        /// <summary>정품 추 index가 접시에 놓인 정도 (0~1). 소개가 끝났거나 건너뛰면 1.</summary>
        public static float WeightProgress(RunController rc, int index)
        {
            if (rc.State != DealState.DealIntro) return 1f;
            int n = rc.Round.weights.Length;
            if (n == 0) return 1f;
            float per = rc.DealIntroSec * WeightPlaceFraction / n;
            if (per <= 0f) return 1f;
            float reach = per * IntroReachFraction;
            return Clamp01((rc.StateTime - index * per - reach) / (per - reach));
        }

        /// <summary>정품 추 index가 접시에 닿는 때 (소개가 시작된 뒤 초).</summary>
        public static float WeightLandSec(RunController rc, int index)
        {
            return rc.DealIntroSec * WeightPlaceFraction * (index + 1) / Math.Max(1, rc.Round.weights.Length);
        }

        /// <summary>정품 추가 접시에 놓였을 때의 위치.</summary>
        public static Vec3f WeightCell(BossWeight w)
        {
            float s = WeightSize(w.massKg);
            return new Vec3f(-ScaleGeometry.ArmOfColumn(w.cell.x), -ScaleGeometry.PanDrop + s * 0.5f,
                (w.cell.y - 1) * ScaleGeometry.CellSize);
        }

        /// <summary>정품 추 index의 지금 위치. 놓이는 동안에는 추 자리에서 접시 칸까지 호를 그린다.</summary>
        public static Vec3f WeightPosition(RunController rc, int index)
        {
            Vec3f cell = WeightCell(rc.Round.weights[index]);
            float p = WeightProgress(rc, index);
            if (p >= 1f) return cell;
            float k = Smooth(p);
            Vec3f pos = Lerp(WeightTray, cell, k);
            pos.y += 0.08f * (float)Math.Sin(Math.PI * k);
            return pos;
        }

        /// <summary>
        /// 거래 소개의 오른손이 빈손으로 가는 길: from번째 추를 놓은 자리에서 to번째 추가 놓인 자리로. −1은 쉬는 자리다.
        /// 추를 들고 가는 동안에는 false.
        /// </summary>
        public static bool IntroReach(RunController rc, out int from, out int to, out float k)
        {
            from = to = -1;
            k = 1f;
            int n = rc.Round.weights.Length;
            if (rc.State != DealState.DealIntro || n == 0) return true;
            float end = rc.DealIntroSec * WeightPlaceFraction, per = end / n, t = rc.StateTime;
            if (per <= 0f) return true;
            if (t >= end)
            {
                from = n - 1;
                k = Smooth((t - end) / Math.Max(0.05f, Math.Min(WithdrawSec, rc.DealIntroSec - end)));
                return true;
            }
            to = Math.Min(n - 1, (int)(t / per));
            from = to - 1;
            k = Smooth((t - to * per) / (per * IntroReachFraction));
            return k < 1f;
        }

        /// <summary>성사 때 보스의 왼손이 금괴를 가져가는 정도 (0~1).</summary>
        public static float TakeProgress(RunController rc)
        {
            float t = DealClock.Verdict(rc);
            return t < 0f || rc.Result.outcome != DealOutcome.Success ? 0f : Smooth((t - TakeStartSec) / (TakeEndSec - TakeStartSec));
        }

        /// <summary>가져가는 금괴와 그것을 쥔 손이 그리는 호의 높이 (m).</summary>
        public static float TakeArc(float progress) { return 0.10f * 4f * progress * (1f - progress); }

        public const float StampFetchSec = 0.35f;           // 3초가 시작되면 도장을 들고 종이 위로 온다
        const float StampLiftM = 0.075f, StampWindM = 0.050f;

        /// <summary>
        /// 3초의 스텝에서 도장의 높이. 도장 구간이 시작될 때 종이 바로 위에 닿을 듯 내려와 있고,
        /// 끝으로 갈수록 떨다가 마지막 0.14초에 살짝 들어 내리찍는다. 스텝이 steps가 되는 순간 종이에 닿는다.
        /// </summary>
        public static float StampY(int step, int stampStart, int steps)
        {
            float down = Smooth((step - (stampStart - StampDescendSteps)) / (float)StampDescendSteps);
            float y = StampUpY + (StampHoverY - StampUpY) * down;
            if (step <= stampStart) return y;
            int left = steps - step;
            if (left >= StampSlamSteps)
            {
                float nerve = (step - stampStart) / (float)Math.Max(1, steps - stampStart);
                return y + 0.0022f * nerve * (float)Math.Sin(step * 1.7);
            }
            // 앞 절반 넘게는 들어 올리고, 나머지에 떨어진다
            float k = 1f - left / (float)StampSlamSteps;
            if (k < 0.62f) return y + StampWindM * Smooth(k / 0.62f);
            float fall = (k - 0.62f) / 0.38f;
            return y + StampWindM + (StampDownY - y - StampWindM) * fall * fall;
        }

        // ───── 구간마다의 손. 다음 구간은 앞 구간이 끝난 자리에서 이어받는다 ─────

        static Vec3f Arc(Vec3f a, Vec3f b, float k, float high)
        {
            Vec3f p = Lerp(a, b, k);
            p.y += high * (float)Math.Sin(Math.PI * k);
            return p;
        }

        /// <summary>이번 검사에서 보스가 두드리는가. 종이 울리는 순간 정해진다 (RunController.Knocked는 검사가 끝날 때에야 켜진다).</summary>
        public static bool Knocks(RunController rc) { return rc.TraceSumAtBell >= rc.boss.traceKnockAt && !Uncovers(rc); }
        /// <summary>이번 검사에서 왼손이 천을 잡는가. 종이 울리는 순간 정해진다.</summary>
        public static bool Uncovers(RunController rc) { return rc.TraceSumAtBell >= rc.boss.traceUncoverAt; }

        /// <summary>두드리는 손이 내려간 깊이 (m). 두드리는 검사가 아니면 0.</summary>
        public static float KnockDrop(RunController rc) { return Knocks(rc) ? 0.04f * BossFx.KnockDip(rc.StateTime) : 0f; }

        /// <summary>검사: 왼손이 플레이어 접시 위로 와서 살핀다. 흔적 합 2~3이면 두드리고, 4면 천을 잡는다.</summary>
        static Vec3f InspectLeft(RunController rc, float t)
        {
            Vec3f p = Lerp(LeftRest, PlayerPanHover, Smooth(t / 0.3f));
            if (Uncovers(rc)) p.y -= 0.05f * Smooth((t - 0.5f) / 0.3f);
            else if (Knocks(rc)) p.y -= 0.04f * BossFx.KnockDip(t);
            return p;
        }

        /// <summary>3초의 run초: 살피던 왼손이 물러난다. 천을 벗겼으면 그 천을 잡아채 더 빨리 물러난다.</summary>
        static Vec3f RunLeft(RunController rc, float run)
        {
            bool cloth = rc.ClothStripped && rc.LiftStep == 0;
            Vec3f rest = Arc(InspectLeft(rc, rc.rules.inspectionSec), LeftRest, Smooth(run / (cloth ? BossFx.SnatchSec : WithdrawSec)), cloth ? 0.10f : 0.05f);
            if (!rc.HasRaid || cloth) return rest;
            float hit = rc.StrikeStep * ScaleGeometry.Dt;
            float start = Math.Max(.15f, hit - .74f);
            float turn = rc.Defended ? rc.GuardStep * ScaleGeometry.Dt : hit;
            if (turn <= start || run <= start) return rest;
            Vec3f aim = PlayerPanGrab;
            int i = rc.layout.IndexOf(rc.TargetUid);
            if (i >= 0)
            {
                PlacedItem p = rc.layout.placed[i];
                int size = rc.Threat == Raid.Lift ? 2 : 1;
                Vec3f cell = ScaleGeometry.PanLocalCenter(p.cell, size, size);
                aim.x += cell.x;
                aim.z += cell.z;
            }
            float reach = Smooth((Math.Min(run, turn) - start) / (hit - start));
            // Pinch, lift above the rim, then sweep behind the post. A
            // straight return buries the cloth in the centre of the beam.
            if (rc.LiftStep > 0 && run >= turn)
            {
                float age = run - turn;
                Vec3f pinched = V3.Add(aim, V3.Of(.048f, .121f, .145f));
                if (age < .22f) return Arc(aim, pinched, Smooth(age / .22f), .026f);
                return Arc(pinched, LeftRest, Smooth((age - .22f) / (LiftSec - .22f)), .048f);
            }
            float back = Smooth((run - turn) / .32f);
            return Arc(rest, aim, reach * (1f - back), .09f);
        }

        /// <summary>오른손이 도장을 들고 와 도장 구간에 맞춰 종이 바로 위까지 내려오고, 3초가 끝나는 스텝에 내리찍는다.</summary>
        static Vec3f RunRight(RunController rc, float run, int step)
        {
            var at = new Vec3f(StampSpot.x, StampY(step, rc.StampStartStep, rc.CountdownSteps), StampSpot.z);
            return Lerp(RightRest, at, Smooth(run / StampFetchSec));
        }

        /// <summary>판정 뒤 t초의 왼손. 성사면 접시로 가서 금괴를 쥐고(0.4초) 제 앞으로 가져가고(1.0초), 실패면 테이블을 내리친다.</summary>
        static Vec3f VerdictLeft(RunController rc, float t, DealOutcome outcome, int steps)
        {
            if (outcome == DealOutcome.Success)
            {
                if (t < TakeStartSec) return Arc(LeftRest, PlayerPanGrab, Smooth((t - TakeReachSec) / (TakeStartSec - TakeReachSec)), 0.05f);
                float k = Smooth((t - TakeStartSec) / (TakeEndSec - TakeStartSec));
                Vec3f taking = Lerp(PlayerPanGrab, TakeTarget, k);
                taking.y += TakeArc(k);
                return Lerp(taking, LeftRest, Smooth((t - TakeEndSec) / WithdrawSec));
            }
            if (outcome == DealOutcome.Forfeit) return LeftRest;
            Vec3f from = steps > 0 ? RunLeft(rc, steps * ScaleGeometry.Dt) : outcome == DealOutcome.Voided ? InspectLeft(rc, rc.rules.inspectionSec) : LeftRest;
            return Arc(from, LeftRest, Smooth(t / 0.35f), 0.10f);
        }

        /// <summary>판정 뒤 t초의 오른손. 찍은 채로 히트스톱만큼 눌러 있다가 떼고, 도장을 쥔 채 물러난다. 찍기 전에 무너졌으면 있던 높이에서 그대로 거둔다.</summary>
        static Vec3f VerdictRight(RunController rc, float t, int steps, out bool holding)
        {
            holding = false;
            if (steps <= 0) return RightRest;
            if (steps < rc.CountdownSteps)
            {
                holding = t < WithdrawSec;
                return Lerp(RunRight(rc, steps * ScaleGeometry.Dt, steps), RightRest, Smooth(t / WithdrawSec));
            }
            var at = new Vec3f(StampSpot.x, StampDownY + StampLiftM * Smooth((t - StampHoldSec) / (StampLiftSec - StampHoldSec)), StampSpot.z);
            holding = t < StampLiftSec + WithdrawSec;
            return Lerp(at, RightRest, Smooth((t - StampLiftSec) / WithdrawSec));
        }

        /// <summary>되감기: 있던 자리에서 출발해 왼손은 물러나고, 오른손은 도장을 종이에서 떼어 거꾸로 거둔다. 재생이 끝날 때 둘 다 제자리에 있다.</summary>
        static void RewindHands(RunController rc, ref HandPose left, ref HandPose right)
        {
            int steps = rc.recorder.Count;
            if (steps == 0) return;
            float t = rc.StateTime, all = rc.RewindPlaybackSec, back = Smooth(t / DealClock.RewindReturnSec(rc));
            bool verdict = DealClock.RewindsVerdict(rc), held;
            Vec3f l = verdict ? VerdictLeft(rc, rc.SinceVerdict, DealOutcome.Unlevel, steps) : RunLeft(rc, steps * ScaleGeometry.Dt);
            Vec3f r = verdict ? VerdictRight(rc, rc.SinceVerdict, steps, out held) : RunRight(rc, steps * ScaleGeometry.Dt, steps);
            left.pos = Lerp(l, LeftRest, back);
            if (steps < 100)
            {
                right.pos = Lerp(r, RightRest, back);
                right.holdingStamp = back < 1f;
                return;
            }
            // 넉넉한 재생: 도장이 종이 위로 되돌아가 올라갔다가 물러난다. 내리찍는 순간은 거꾸로 돌리면 튀므로 뺀다
            int step = Math.Min(rc.PlaybackStep, rc.CountdownSteps - StampSlamSteps);
            var spot = new Vec3f(StampSpot.x, StampY(step, rc.StampStartStep, rc.CountdownSteps), StampSpot.z);
            float away = Smooth((t - 0.58f * all) / (0.40f * all));
            right.pos = Lerp(Lerp(r, spot, Smooth(t / (0.34f * all))), RightRest, away);
            right.holdingStamp = away < 1f;
        }

        public static void Hands(RunController rc, out HandPose left, out HandPose right)
        {
            left = new HandPose { pos = LeftRest };
            right = new HandPose { pos = RightRest };
            float t = rc.StateTime, verdict = DealClock.Verdict(rc);
            if (verdict >= 0f)
            {
                DealResult r = rc.Result;
                int steps = r.countdownRan ? r.stepsRun : 0;
                left.pos = VerdictLeft(rc, verdict, r.outcome, steps);
                left.taking = r.outcome == DealOutcome.Success && verdict >= TakeStartSec && verdict < TakeEndSec;
                right.pos = VerdictRight(rc, verdict, steps, out right.holdingStamp);
                return;
            }

            switch (rc.State)
            {
                case DealState.DealIntro:
                {
                    // 오른손이 추를 하나씩 들고 가고, 그 사이에는 빈손으로 다음 추를 가지러 온다
                    int from, to;
                    float k;
                    if (IntroReach(rc, out from, out to, out k))
                        right.pos = Lerp(from < 0 ? RightRest : OnWeight(WeightCell(rc.Round.weights[from])), to < 0 ? RightRest : OnWeight(WeightTray), k);
                    else right.pos = OnWeight(WeightPosition(rc, to));
                    // 켜져 있는 Lv.2 카운터가 있으면 왼손이 그것을 꺼내 보인다 (백열등, 청진기, 나무판, 성화, 봉인)
                    CounterKind showing = BossFx.Presenting(rc);
                    if (showing != CounterKind.None)
                    {
                        left.presenting = showing;
                        left.pos = Lerp(LeftRest, BossFx.PresentSpot(showing), BossFx.PresentReach(t));
                    }
                    break;
                }

                case DealState.Placement:
                    // 의심 75% 이상: 기다리는 오른손이 손가락을 탁탁 튕긴다
                    if (BossFx.Snapping(rc))
                    {
                        right.snapping = true;
                        right.pos.y += 0.02f * BossFx.SnapPulse(t);
                    }
                    break;

                case DealState.Countdown:
                    if (rc.Phase == CountdownPhase.Inspection)
                    {
                        left.pos = InspectLeft(rc, t);
                        left.tapping = Knocks(rc) && t >= BossFx.KnockStartSec;
                    }
                    else if (rc.Phase == CountdownPhase.Running)
                    {
                        float run = rc.HasRaid ? rc.StepIndex * ScaleGeometry.Dt : Math.Max(0f, t - rc.rules.inspectionSec);
                        left.pos = RunLeft(rc, run);
                        left.snatching = rc.ClothStripped && run - rc.LiftStep * ScaleGeometry.Dt <
                            (rc.LiftStep > 0 ? LiftSec : BossFx.SnatchSec);
                        right.holdingStamp = true;
                        right.pos = RunRight(rc, run, rc.StepIndex);
                    }
                    else RewindHands(rc, ref left, ref right);
                    break;
            }
        }

        static Vec3f OnWeight(Vec3f w) { return new Vec3f(w.x, w.y + 0.03f, w.z + 0.02f); }
    }

    /// <summary>
    /// 붕괴 연출 (명세 2.1, 3.1). 판정이 끝난 뒤 소품을 파편 강체로 바꿔 떨어뜨린다. 결과에는 영향을 주지 않는다.
    /// 여기에는 무엇이 떨어지는지와 어떻게 튀는지만 있고, 강체 풀은 Unity 쪽 DebrisPool이 가진다.
    /// </summary>
    public static class CollapsePlan
    {
        public const float RecycleBelowY = -1f;             // 이보다 아래로 떨어진 파편은 풀로 회수한다
        public const float BeamTiltSec = 0.5f;

        /// <summary>
        /// 파편으로 바뀔 소품의 uid를 모은다. 3초가 진행된 거래에서만 붕괴한다.
        /// 성사면 보스가 가져갈 금괴(천 밖의 금괴)는 접시에 남는다. 커밋 전에 불러야 한다.
        /// </summary>
        public static int Collect(RunController rc, List<int> uids)
        {
            uids.Clear();
            DealResult r = rc.Result;
            if (rc.State != DealState.CollapseJudge || r == null || !r.countdownRan || r.committed) return 0;
            PanLayout layout = rc.layout;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                if (r.outcome == DealOutcome.Success && rc.IsBarVisibleNow(layout.placed[i].uid)) continue;
                uids.Add(layout.placed[i].uid);
            }
            return uids.Count;
        }

        /// <summary>파편이 튀어 나가는 속도 (m/s). 시드로 정해지므로 같은 판은 같게 튄다. x는 플레이어 접시 바깥쪽.</summary>
        public static Vec3f LaunchVelocity(uint seed, int index)
        {
            var rng = new XorShift32(unchecked(seed * 2654435761u + (uint)(index + 1) * 40503u));
            float out_ = 0.35f + 0.40f * rng.NextFloat();
            float up = 0.50f + 0.40f * rng.NextFloat();
            float side = -0.25f + 0.50f * rng.NextFloat();
            return new Vec3f(out_, up, side);
        }

        public static bool ShouldRecycle(float y) { return y < RecycleBelowY; }

        /// <summary>
        /// 붕괴하는 동안 보이는 빔 각도. 마지막 각도에서 힌지 리밋(±15°)까지 0.5초에 넘어간다.
        /// 거의 수평이었으면 소품이 쏟아진 플레이어 접시가 올라간다 (+).
        /// </summary>
        public static float BeamAngle(float finalDeg, float secondsIntoJudge)
        {
            float target = finalDeg < -0.5f ? -ScaleGeometry.HingeLimitDeg : ScaleGeometry.HingeLimitDeg;
            float k = secondsIntoJudge / BeamTiltSec;
            if (k < 0f) k = 0f;
            if (k > 1f) k = 1f;
            k = k * k * (3f - 2f * k);
            return finalDeg + (target - finalDeg) * k;
        }

        public const float RewindSec = 0.14f;

        /// <summary>되감는 동안의 빔 각도. 판정 화면에서 되감으면 넘어가던 자리에서 0.14초에 기록으로 돌아온다.</summary>
        public static float RewindAngle(RunController rc)
        {
            float now = rc.CurrentThetaDeg;
            if (!DealClock.RewindsVerdict(rc) || rc.StateTime >= RewindSec) return now;
            return V3.Mix(BeamAngle(rc.recorder.ThetaAt(rc.recorder.Count - 1), ImpactFx.FxTime(rc.SinceVerdict)), now, V3.Step(0f, RewindSec, rc.StateTime));
        }
    }

    /// <summary>
    /// 일시정지 (명세 2.2). 멈춘 동안에는 Tick을 부르지 않으므로 스텝과 모든 타이머가 멈춘다.
    /// 3초 도중에 포커스를 잃으면 멈추고, 돌아오면 이어서 진행한다.
    /// </summary>
    public sealed class PauseState
    {
        public bool ByUser { get; private set; }
        public bool ByFocus { get; private set; }
        public bool IsPaused { get { return ByUser || ByFocus; } }

        public void SetUser(bool paused) { ByUser = paused; }
        public void ToggleUser() { ByUser = !ByUser; }

        public void OnFocusChanged(bool hasFocus, DealState state)
        {
            if (hasFocus) ByFocus = false;
            else if (state == DealState.Countdown) ByFocus = true;
        }

        public void Clear() { ByUser = false; ByFocus = false; }
    }

    /// <summary>
    /// 화면의 배치 규칙. 글과 단추는 높이 900을 기준으로 놓고 창의 크기에 맞춰 통째로 늘이고 줄인다.
    /// 옆 패널이 없으므로 저울이 화면을 넓게 쓴다. 세로로 긴 창에서는 두 접시가 다 들어올 때까지 시야각을 넓힌다.
    /// </summary>
    public static class HudLayout
    {
        public const float Margin = 16f;            // 무대와 화면 가장자리 사이에 남기는 틈 (화면 단위)
        public const float DesignHeight = 900f;     // 화면의 글과 단추는 이 높이를 기준으로 놓는다
        public const float MinWidth = 1180f;        // 가로가 이보다 좁으면 가로에 맞춰 줄인다 (글과 단추가 겹치지 않게)
        // Narrow WebGL embeds can have only 320x180 physical pixels before
        // rotation. Keep all controls in frame even there.
        public const float MinScale = 0.20f;
        public const float BaseFovDeg = 40f;
        public const float MaxFovDeg = 75f;

        // 카메라 자리와 바라보는 곳. 저울의 발이 화면 아래쪽 가방 판의 바로 위에 온다
        public static readonly Vec3f CameraPos = new Vec3f(0f, 0.415f, -1.29f);
        public static readonly Vec3f CameraTarget = new Vec3f(0f, -0.134f, 0f);

        const float Deg2Rad = (float)(Math.PI / 180.0);

        /// <summary>화면 단위 하나가 몇 픽셀인가.</summary>
        public static float Scale(float screenWidth, float screenHeight)
        {
            float s = Math.Min(screenHeight / DesignHeight, screenWidth / MinWidth);
            return s < MinScale ? MinScale : s;
        }

        /// <summary>
        /// 카메라 공간에서 무대(두 접시)의 가장 바깥 점이 x ÷ 깊이로 얼마인가.
        /// 접시의 테 ±0.45 m, 카메라에 가까운 쪽 z = −0.06 m, 사슬에 매달린 접시의 높이 (StageGeometry).
        /// </summary>
        public static float StageRatio()
        {
            float fx = CameraTarget.x - CameraPos.x, fy = CameraTarget.y - CameraPos.y, fz = CameraTarget.z - CameraPos.z;
            float len = (float)Math.Sqrt(fx * fx + fy * fy + fz * fz);
            fx /= len; fy /= len; fz /= len;
            float px = ScaleGeometry.PanCenterX + StageGeometry.PanRimR, py = -ScaleGeometry.PanDrop - StageGeometry.PanSink, pz = -0.06f;
            float depth = (px - CameraPos.x) * fx + (py - CameraPos.y) * fy + (pz - CameraPos.z) * fz;
            return (px - CameraPos.x) / depth;
        }

        /// <summary>무대의 가장 바깥 점이 화면 가운데에서 몇 픽셀 떨어져 있는가.</summary>
        public static float StageEdgePx(float screenHeight, float fovDeg)
        {
            return StageRatio() / (float)Math.Tan(fovDeg * 0.5f * Deg2Rad) * screenHeight * 0.5f;
        }

        /// <summary>두 접시가 화면에 다 들어가는 가장 좁은 세로 시야각 (도). 기본 40°보다 좁히지는 않는다.</summary>
        public static float FovDeg(float screenWidth, float screenHeight)
        {
            float free = screenWidth * 0.5f - Margin * Scale(screenWidth, screenHeight);
            if (free <= 1f) return MaxFovDeg;
            float needTan = StageRatio() * screenHeight * 0.5f / free;
            float baseTan = (float)Math.Tan(BaseFovDeg * 0.5f * Deg2Rad);
            float fov = 2f * (float)Math.Atan(needTan > baseTan ? needTan : baseTan) / Deg2Rad;
            return fov > MaxFovDeg ? MaxFovDeg : fov;
        }

        /// <summary>이 창 크기에서 두 접시가 틈까지 남기고 다 보이는가. 세로로 아주 긴 창에서는 false다.</summary>
        public static bool Fits(float screenWidth, float screenHeight)
        {
            return StageEdgePx(screenHeight, FovDeg(screenWidth, screenHeight)) <= screenWidth * 0.5f - Margin * Scale(screenWidth, screenHeight) + 0.5f;
        }
    }

    /// <summary>환경 기믹과 카운터가 화면에 어떻게 보이는지 (2단계 명세 2.4, 2.5). 판정에는 영향이 없다.</summary>
    public static class EnvView
    {
        public const float TramShakeDeg = 0.5f;
        public const float TramShakeHz = 11f;

        /// <summary>뷰가 지금 보여 주는 스텝. 3초가 돌지 않았으면 -1.</summary>
        public static int ShownStep(RunController rc)
        {
            if (rc.State == DealState.Countdown)
            {
                if (rc.Phase == CountdownPhase.RewindPlayback) return rc.PlaybackStep;
                if (rc.Phase == CountdownPhase.Running) return rc.recorder.Count - 1;
                return -1;
            }
            if (rc.State == DealState.CollapseJudge && rc.Result != null && rc.Result.countdownRan) return rc.recorder.Count - 1;
            return -1;
        }

        /// <summary>파도의 시각 (초). 판정이 난 뒤에도 배는 흔들리던 대로 흔들린다.</summary>
        static float WaveSec(RunController rc)
        {
            int step = ShownStep(rc);
            float t = DealClock.Verdict(rc);
            if (t >= 0f) return rc.Result.countdownRan ? (rc.recorder.Count - 1) * ScaleGeometry.Dt + t : 0f;
            return step > 0 ? step * ScaleGeometry.Dt : 0f;
        }

        static float WaveDeg(RunController rc, float t) { return ScaleModel.FloorTiltRad(t, rc.Mods.envPhase) * (float)(180.0 / Math.PI); }

        /// <summary>
        /// 밀수선의 바닥 기울기 φ (도). 배치 중에는 시간이 멈춰 있어 DealIntro에서 정한 위상 그대로다.
        /// 카메라는 −φ만큼 롤하고 선실 등불도 −φ만큼 기울어서, 화면에서는 등불이 곧게 서고 방이 기운다.
        /// 판정 뒤에는 파도를 이어 타다가, 정비가 길어지면 잔잔해진다.
        /// </summary>
        public static float FloorTiltDeg(RunController rc)
        {
            if (rc.Mods.env != EnvKind.Ship) return 0f;
            float now = WaveDeg(rc, WaveSec(rc)), t = DealClock.Verdict(rc);
            if (t >= 0f) return rc.Result.countdownRan ? now * V3.Mix(1f, 0.35f, V3.Step(2f, 5f, t)) : now;
            // 판정 화면에서 되감으면 흔들리던 자리에서 기록으로 돌아온다
            if (rc.StateTime < 0.25f && DealClock.RewindsVerdict(rc))
                return V3.Mix(WaveDeg(rc, (rc.recorder.Count - 1) * ScaleGeometry.Dt + rc.SinceVerdict), now, V3.Step(0f, 0.25f, rc.StateTime));
            return now;
        }

        /// <summary>파도가 지금 어느 쪽으로 가고 있는가: 다음 순간 φ가 커지면 +1, 작아지면 −1.</summary>
        public static int FloorTiltDirection(RunController rc)
        {
            if (rc.Mods.env != EnvKind.Ship) return 0;
            return Math.Cos(2.0 * Math.PI * WaveSec(rc) / ScaleModel.ShipPeriodSec + rc.Mods.envPhase) >= 0.0 ? 1 : -1;
        }

        /// <summary>지하실: 전차가 지나가는 1초 동안의 카메라 떨림 (도). 그 밖에는 0. 판정이 나면 0.3초에 멎는다.</summary>
        public static float TramShakeNowDeg(RunController rc)
        {
            if (rc.Mods.env != EnvKind.Basement) return 0f;
            int step = ShownStep(rc);
            if (step < 0) return 0f;
            float u = step * ScaleGeometry.Dt - rc.Mods.envT0;
            if (u < 0f || u >= 1f) return 0f;
            float settle = 1f - V3.Step(0f, 0.3f, DealClock.Verdict(rc));
            return settle * TramShakeDeg * (float)Math.Sin(2.0 * Math.PI * TramShakeHz * u) * (float)Math.Sin(Math.PI * u);
        }

        /// <summary>청진기가 지금 접시를 누르고 있는가.</summary>
        public static bool ProbePressing(RunController rc)
        {
            int step = ShownStep(rc);
            return step >= 0 && rc.Mods.ProbeActive(step);
        }

        /// <summary>성화에 천이 타서 지금 보이지 않는가.</summary>
        public static bool CoverBurnedNow(RunController rc)
        {
            int step = ShownStep(rc);
            return rc.Mods.coverBurnStep >= 0 && step >= rc.Mods.coverBurnStep;
        }

        /// <summary>그 덮개(천, 융단)가 지금 타서 없는가: 성화, 또는 옆에서 폭주한 달군 쇳덩이.</summary>
        public static bool CoverGoneNow(RunController rc, int coverUid)
        {
            int step = ShownStep(rc);
            return step >= 0 && step * ScaleGeometry.Dt >= rc.CountdownModel.CoverBurnTimeOf(coverUid) - 1e-4f;
        }

        /// <summary>
        /// 그 연막 향이 지금 연기를 내고 있는가. 성화 앞에서는 처음부터 피어오르지 않고,
        /// 폭주한 향은 1.5초에 걷힌다. 3초가 돌기 전에는 놓인 대로 보여 준다.
        /// </summary>
        public static bool SmokeShownNow(RunController rc, int smokeUid)
        {
            if (rc.Mods.smokeDisabled) return false;
            int step = ShownStep(rc);
            if (step < 0) return true;
            return step * ScaleGeometry.Dt < rc.CountdownModel.SmokeEndTimeOf(smokeUid) - 1e-4f;
        }
    }

    /// <summary>임시 화면에서 소품을 구분하는 색 (0~1). 정식 모델이 들어오면 필요 없다.</summary>
    public static class ItemLook
    {
        public static Vec3f Rgb(ItemDef def)
        {
            switch (def.id)
            {
                case PrototypeContent.FakeGold: return new Vec3f(0.95f, 0.78f, 0.20f);
                case PrototypeContent.Ice: return new Vec3f(0.60f, 0.85f, 1.00f);
                case PrototypeContent.Magnet: return new Vec3f(0.80f, 0.12f, 0.12f);
                case PrototypeContent.Rat: return new Vec3f(0.45f, 0.38f, 0.33f);
                case PrototypeContent.Lead: return new Vec3f(0.32f, 0.33f, 0.38f);
                case PrototypeContent.Cloth: return new Vec3f(0.35f, 0.08f, 0.12f);
                case Stage2Items.DryIce: return new Vec3f(0.88f, 0.94f, 0.97f);
                case Stage2Items.HotIron: return new Vec3f(0.95f, 0.40f, 0.10f);
                case Stage2Items.Coolant: return new Vec3f(0.20f, 0.60f, 0.85f);
                case Stage2Items.Gunpowder: return new Vec3f(0.14f, 0.13f, 0.12f);
                case Stage2Items.IronPlate: return new Vec3f(0.50f, 0.52f, 0.55f);
                case Stage2Items.Electromagnet: return new Vec3f(0.85f, 0.45f, 0.15f);
                case Stage2Items.RepelMagnet: return new Vec3f(0.20f, 0.30f, 0.85f);
                case Stage2Items.MilitaryMagnet: return new Vec3f(0.30f, 0.40f, 0.20f);
                case Stage2Items.Crab: return new Vec3f(0.90f, 0.35f, 0.30f);
                case Stage2Items.Snail: return new Vec3f(0.75f, 0.65f, 0.45f);
                case Stage2Items.Toad: return new Vec3f(0.35f, 0.55f, 0.25f);
                case Stage2Items.Snake: return new Vec3f(0.55f, 0.70f, 0.20f);
                case Stage2Items.BigGold: return new Vec3f(1.00f, 0.84f, 0.30f);
                case Stage2Items.HollowWeight: return new Vec3f(0.75f, 0.60f, 0.25f);    // 보스의 정품 추와 같은 색
                case Stage2Items.Acid: return new Vec3f(0.70f, 0.90f, 0.20f);
                case Stage2Items.Drill: return new Vec3f(0.60f, 0.62f, 0.70f);         // 도구는 접시에 오르지 않지만 색은 둔다
                case Stage2Items.Polish: return new Vec3f(0.95f, 0.95f, 0.80f);
                case Stage2Items.Rug: return new Vec3f(0.45f, 0.12f, 0.30f);
                case Stage2Items.Smoke: return new Vec3f(0.60f, 0.50f, 0.65f);
                case Stage2Items.Ghost: return new Vec3f(0.80f, 0.90f, 0.95f);
                case Stage2Items.Sponge: return new Vec3f(0.95f, 0.85f, 0.35f);
                case Stage2Items.UnderWeight: return new Vec3f(0.40f, 0.30f, 0.20f);
                case Stage2Items.C4: return new Vec3f(0.80f, 0.75f, 0.60f);
                case Stage2Items.LeadShot: return new Vec3f(0.18f, 0.19f, 0.24f);
                default: return new Vec3f(0.50f, 0.50f, 0.50f);
            }
        }
    }
    /// <summary>도굴꾼이 던지는 소품이 보이는 자리 (2단계 명세 3.2). 판정과 무관하다.</summary>
    public static class ThrowView
    {
        public const float ArcSec = 0.25f;          // 착지 전 이만큼 동안 날아간다
        public const float ArcHeight = 0.12f;

        /// <summary>던진 소품을 지금 그려야 하는가: 예약한 배치 단계, 3초, 3초가 진행된 판정 화면.</summary>
        public static bool Visible(RunController rc)
        {
            if (!rc.ThrowPlanned) return false;
            if (rc.State == DealState.Placement || rc.State == DealState.Countdown) return true;
            return rc.State == DealState.CollapseJudge && rc.Result != null && rc.Result.countdownRan && !rc.Result.committed;
        }

        /// <summary>3초가 시작된 뒤 몇 초인가. 시작하기 전에는 음수, 배치 중에는 아주 먼 앞이다. 3초 도중에 무너졌으면 그 순간에 멈춘다.</summary>
        public static float Clock(RunController rc)
        {
            if (rc.State == DealState.CollapseJudge) return rc.Result == null ? 0f : rc.Result.stepsRun * ScaleGeometry.Dt;
            if (rc.State != DealState.Countdown) return float.MinValue;
            return rc.Phase == CountdownPhase.Inspection ? rc.StateTime - rc.rules.inspectionSec : rc.StepIndex * ScaleGeometry.Dt;
        }

        /// <summary>착지했는가. 그 뒤에는 보스 접시 칸에 있다.</summary>
        public static bool Landed(RunController rc) { return Clock(rc) >= rc.ThrowT; }

        /// <summary>던지기 전에 들고 있는 자리: 플레이어 접시 위쪽. 접시 바깥(오른쪽)에 두면 오른쪽 패널에 가려진다.</summary>
        public static readonly Vec3f Hand = new Vec3f(ScaleGeometry.PanCenterX - 0.02f, 0.14f, -0.12f);

        /// <summary>
        /// 다시 보기에서 날아오는 자리: 내 접시 쪽 화면 끝의 바깥. 다시 보기에는 예약해 둔 소품이 떠 있지 않다.
        /// 보는 사람의 손(화면 아래)에서 던지면 등불이 닿지 않는 앞쪽을 지나 어두운 얼룩으로만 보였고, 자막과 보스의 손에 가렸다.
        /// </summary>
        public static readonly Vec3f FromOffstage = new Vec3f(0.80f, -0.12f, -0.26f);
        public const float ReplayArcSec = 0.5f, ReplayArcHeight = 0.24f;      // 더 먼 데서 오므로 조금 더 오래, 등불 가까이로 난다

        public const float LeanDeg = 65f;

        /// <summary>
        /// 날아가는 동안 윗면이 보는 사람을 향하게 앞으로 숙이는 각도 (X축, 도). 한가운데서 가장 크고 닿을 때 0이다.
        /// 원반처럼 제 윗면의 둘레로 돌므로(turnDeg) 접시에 눕는 말굽자석도 날아가는 내내 말굽으로 보인다. 옆으로 굴리면 옆날만 보여 무엇인지 알 수 없었다.
        /// </summary>
        public static float Lean(float turnDeg) { return -LeanDeg * (float)Math.Sin(Math.PI * Math.Min(1f, Math.Abs(turnDeg) / 360f)); }

        /// <summary>지금 그릴 자리와 도는 각도 (소품의 위쪽 축 둘레).</summary>
        public static Vec3f Position(RunController rc, ItemDef def, out float turnDeg)
        {
            return Fly(Hand, ArcSec, ArcHeight, def, rc.ThrowCol, rc.ThrowRow, rc.ThrowT, Clock(rc), out turnDeg);
        }

        /// <summary>
        /// 접시 좌표에서의 위치. throwT초에 보스 접시의 칸에 닿도록 그 arcSec초 전에 from을 떠나, 한 바퀴 돌며 호를 그린다.
        /// 0초에 던진 것은 3초가 시작되기 전(sec이 음수일 때)에 날아서 시작과 함께 닿는다.
        /// </summary>
        public static Vec3f Fly(Vec3f from, float arcSec, float arcHeight, ItemDef def, int col, int row, float throwT, float sec, out float turnDeg)
        {
            Vec3f cell, size;
            float yaw;
            StagePose.Item(def, new Cell3(col, row, 0), false, out cell, out size, out yaw);
            cell.x = -ScaleGeometry.ArmOfColumn(col);
            turnDeg = 0f;
            float k = 1f - (throwT - sec) / arcSec;
            if (k >= 1f) return cell;
            if (!(k > 0f)) return from;
            turnDeg = -360f * (1f - k);
            return new Vec3f(from.x + (cell.x - from.x) * k, from.y + (cell.y - from.y) * k + arcHeight * (float)Math.Sin(Math.PI * k), from.z + (cell.z - from.z) * k);
        }
    }

    /// <summary>진엔딩 연출의 계획 (2단계 명세 3.3). 판정과 무관한 보이는 것만 정한다.</summary>
    public static class EndingPlan
    {
        public const float DropSec = 0.35f;         // 접시가 리밋까지 떨어지는 시간
        public const float LimitDeg = 15f;
        public const float FlashSec = 0.2f;         // 기폭 때 화면이 하얗게 날아가는 시간
        public const int BeamPieces = 3;            // 미리 잘라 둔 빔 조각
        public const float BlastForce = 40f;
        public const float BlastRadius = 1.5f;
        public const float MaxSpeed = 6f;
        public const float FixedStep = 0.02f;       // Unity의 기본 물리 스텝
        public const float RetreatSec = 1f;         // 손이 테이블 밖으로 물러나는 시간
        public const float RetreatDistance = 0.6f;

        /// <summary>0초부터: 납탄 무게로 플레이어 접시가 −15°까지 떨어진다.</summary>
        public static float BeamAngle(float t)
        {
            float k = t <= 0f ? 0f : (t >= DropSec ? 1f : t / DropSec);
            return -LimitDeg * k * k;
        }

        /// <summary>기폭 순간 1, 0.2초에 걸쳐 0으로.</summary>
        public static float FlashAlpha(float t, float blastSec)
        {
            if (t < blastSec) return 0f;
            float k = 1f - (t - blastSec) / FlashSec;
            return k < 0f ? 0f : k;
        }

        /// <summary>손이 물러난 정도 (0~1).</summary>
        public static float HandRetreat(float t, float retreatSec)
        {
            float k = (t - retreatSec) / RetreatSec;
            return k < 0f ? 0f : (k > 1f ? 1f : k);
        }

        /// <summary>
        /// 폭발이 조각에 주는 속도. Unity의 AddExplosionForce처럼 거리에 따라 줄고(1 − 거리/반경),
        /// 힘 40이 물리 한 스텝(0.02초) 동안 걸린 만큼의 속도다. 위로 조금 띄우고 6 m/s를 넘지 않게 한다.
        /// </summary>
        public static Vec3f BlastVelocity(Vec3f pos, Vec3f center, float massKg)
        {
            float dx = pos.x - center.x, dy = pos.y - center.y + 0.05f, dz = pos.z - center.z;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (dist < 1e-4f) { dy = 1f; dist = 1f; dx = dz = 0f; }
            float falloff = 1f - dist / BlastRadius;
            if (falloff <= 0f) return new Vec3f(0f, 0f, 0f);
            float speed = BlastForce * falloff * FixedStep / (massKg < 0.1f ? 0.1f : massKg);
            if (speed > MaxSpeed) speed = MaxSpeed;
            return new Vec3f(dx / dist * speed, dy / dist * speed + 1.5f, dz / dist * speed);
        }
    }
}
