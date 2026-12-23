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

        public DragSession(RunController rc) { this.rc = rc; }

        public ItemDef Def { get { return Active ? rc.layout.DefOf(Uid) : null; } }

        /// <summary>가방의 소품이나 접시 위 소품을 집는다. 배치 단계에서만 된다.</summary>
        public bool Begin(int uid)
        {
            Active = false;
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
        public bool tapping;            // 소품을 두드리는 중
        public bool snatching;          // 천을 잡아채 물러나는 중 (2단계 명세 4.1)
        public bool snapping;           // 의심 75% 이상: 손가락을 탁탁 튕긴다
        public CounterKind presenting;  // 거래 소개에서 꺼내 보이는 카운터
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

        public static readonly Vec3f LeftRest = new Vec3f(-0.45f, -0.29f, 0.30f);
        public static readonly Vec3f RightRest = new Vec3f(-0.15f, -0.29f, 0.30f);
        public static readonly Vec3f WeightTray = new Vec3f(-0.30f, -0.28f, 0.34f);     // 추를 꺼내 오는 자리
        public static readonly Vec3f StampSpot = new Vec3f(-0.115f, StampUpY, -0.225f);  // 저울 앞, 플레이어가 보는 자리
        public static readonly Vec3f PlayerPanHover = new Vec3f(ScaleGeometry.PanCenterX, -0.02f, 0f);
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
            return Clamp01((rc.StateTime - index * per) / per);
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

        /// <summary>성사 때 보스가 금괴를 가져가는 정도 (0~1).</summary>
        public static float TakeProgress(RunController rc)
        {
            if (rc.State != DealState.CollapseJudge || rc.Result == null || rc.Result.outcome != DealOutcome.Success) return 0f;
            return Smooth((rc.StateTime - TakeStartSec) / (TakeEndSec - TakeStartSec));
        }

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

        public static void Hands(RunController rc, out HandPose left, out HandPose right)
        {
            left = new HandPose { pos = LeftRest };
            right = new HandPose { pos = RightRest };
            float t = rc.StateTime;

            switch (rc.State)
            {
                case DealState.DealIntro:
                {
                    // 오른손이 지금 놓는 추를 들고 간다
                    int n = rc.Round.weights.Length;
                    for (int i = 0; i < n; i++)
                    {
                        float p = WeightProgress(rc, i);
                        if (p <= 0f || p >= 1f) continue;
                        Vec3f w = WeightPosition(rc, i);
                        right.pos = new Vec3f(w.x, w.y + 0.03f, w.z + 0.02f);
                        break;
                    }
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
                        // 왼손이 플레이어 접시 위로 와서 살핀다. 흔적 합 2~3이면 두드리고, 4면 천을 잡는다.
                        left.pos = Lerp(LeftRest, PlayerPanHover, Smooth(t / 0.3f));
                        int trace = rc.TraceSumAtBell;
                        if (trace >= rc.boss.traceUncoverAt)
                        {
                            left.pos.y -= 0.05f * Smooth((t - 0.5f) / 0.3f);
                        }
                        else if (trace >= rc.boss.traceKnockAt && t >= BossFx.KnockStartSec)
                        {
                            // 접시를 세 번 두드린다
                            left.tapping = true;
                            left.pos.y -= 0.04f * BossFx.KnockDip(t);
                        }
                    }
                    else if (rc.Phase == CountdownPhase.Running)
                    {
                        // 천을 벗겼으면 왼손이 그 천을 잡아채 0.25초에 물러난다
                        float run = t - rc.rules.inspectionSec;
                        if (rc.ClothStripped && run >= 0f && run < BossFx.SnatchSec)
                        {
                            float k = Smooth(run / BossFx.SnatchSec);
                            Vec3f from = new Vec3f(PlayerPanHover.x, PlayerPanHover.y - 0.05f, PlayerPanHover.z);
                            left.snatching = true;
                            left.pos = Lerp(from, LeftRest, k);
                            left.pos.y += 0.10f * (float)Math.Sin(Math.PI * k);
                        }
                        // 오른손이 도장을 들고 있다가 도장 구간에 맞춰 종이 바로 위까지 내려오고, 3초가 끝나는 스텝에 내리찍는다
                        right.holdingStamp = true;
                        right.pos = new Vec3f(StampSpot.x, StampY(rc.StepIndex, rc.StampStartStep, rc.CountdownSteps), StampSpot.z);
                        if (run >= 0f && run < StampFetchSec) right.pos = Lerp(RightRest, right.pos, Smooth(run / StampFetchSec));
                    }
                    else
                    {
                        right.holdingStamp = true;
                        right.pos = StampSpot;
                    }
                    break;

                case DealState.CollapseJudge:
                    if (rc.Result == null) break;
                    bool success = rc.Result.outcome == DealOutcome.Success;
                    Vec3f lifted = new Vec3f(StampSpot.x, StampDownY + StampLiftM, StampSpot.z);
                    if (ImpactFx.Stamped(rc) && t < StampLiftSec)
                    {
                        // 찍은 채로 히트스톱만큼 눌러 있다가 뗀다
                        right.holdingStamp = true;
                        right.pos = lifted;
                        right.pos.y = StampDownY + StampLiftM * Smooth((t - StampHoldSec) / (StampLiftSec - StampHoldSec));
                    }
                    else if (success)
                    {
                        // 접시로 가서 금괴를 잡고 (0.4초) 보스 쪽으로 가져간다 (1.0초)
                        if (t < TakeStartSec) right.pos = Lerp(lifted, PlayerPanHover, Smooth((t - StampLiftSec) / (TakeStartSec - StampLiftSec)));
                        else right.pos = Lerp(PlayerPanHover, TakeTarget, TakeProgress(rc));
                    }
                    else if (ImpactFx.Stamped(rc))
                    {
                        // 도장을 쥔 채 물러난다
                        float k = Smooth((t - StampLiftSec) / 0.30f);
                        right.holdingStamp = k < 1f;
                        right.pos = Lerp(lifted, RightRest, k);
                    }
                    else if (rc.Result.countdownRan && t < StampLiftSec)
                    {
                        // 도장을 찍기 전에 무너졌다: 들고 있던 손을 거둔다
                        right.holdingStamp = true;
                        right.pos = Lerp(StampSpot, RightRest, Smooth(t / StampLiftSec));
                    }
                    if (!success && rc.Result.outcome != DealOutcome.Forfeit)
                    {
                        // 실패: 왼손으로 테이블을 내리친다
                        left.pos.y += 0.10f * (float)Math.Sin(Math.PI * Clamp01(t / 0.35f));
                    }
                    break;
            }
        }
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
    /// 임시 화면의 배치 규칙. 양옆 패널이 천칭을 가리지 않게 패널 배율과 카메라 시야각을 함께 정한다.
    /// 패널은 화면 높이에 비례해 줄이되 글자를 읽을 수 있게 0.6배에서 멈추고,
    /// 그래도 패널 사이가 좁으면 카메라 시야각을 넓혀 천칭을 그 사이에 넣는다.
    /// </summary>
    public static class HudLayout
    {
        public const float LeftWidth = 310f;        // 화면 단위 (배율을 곱하면 픽셀)
        public const float RightWidth = 320f;
        public const float Margin = 10f;
        public const float Pad = 12f;               // 패널과 접시 사이에 남기는 틈
        public const float DesignHeight = 900f;
        public const float MinScale = 0.6f;
        public const float BaseFovDeg = 40f;
        public const float MaxFovDeg = 75f;

        // 카메라 자리와 바라보는 곳 (PrototypeGame이 그대로 쓴다)
        public static readonly Vec3f CameraPos = new Vec3f(0f, 0.42f, -1.22f);
        public static readonly Vec3f CameraTarget = new Vec3f(0f, -0.10f, 0f);

        const float Deg2Rad = (float)(Math.PI / 180.0);

        public static float Scale(float screenHeight)
        {
            float s = screenHeight / DesignHeight;
            return s < MinScale ? MinScale : s;
        }

        /// <summary>넓은 쪽 패널이 화면 가장자리에서 차지하는 폭 (픽셀).</summary>
        public static float PanelPx(float screenHeight)
        {
            return (Margin + (LeftWidth > RightWidth ? LeftWidth : RightWidth)) * Scale(screenHeight);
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

        /// <summary>패널 사이에 무대가 들어가는 가장 좁은 세로 시야각 (도). 기본 40°보다 좁히지는 않는다.</summary>
        public static float FovDeg(float screenWidth, float screenHeight)
        {
            float free = screenWidth * 0.5f - PanelPx(screenHeight) - Pad * Scale(screenHeight);
            if (free <= 1f) return MaxFovDeg;
            float needTan = StageRatio() * screenHeight * 0.5f / free;
            float baseTan = (float)Math.Tan(BaseFovDeg * 0.5f * Deg2Rad);
            float fov = 2f * (float)Math.Atan(needTan > baseTan ? needTan : baseTan) / Deg2Rad;
            return fov > MaxFovDeg ? MaxFovDeg : fov;
        }

        /// <summary>
        /// 이 창 크기에서 패널이 접시를 가리지 않고 틈(Pad)까지 남는가. 가로가 아주 좁은 창에서는 false다.
        /// 시야각을 정하는 식(FovDeg)과 같은 기준이다.
        /// </summary>
        public static bool Fits(float screenWidth, float screenHeight)
        {
            float fov = FovDeg(screenWidth, screenHeight);
            return StageEdgePx(screenHeight, fov) <= screenWidth * 0.5f - PanelPx(screenHeight) - Pad * Scale(screenHeight) + 0.5f;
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

        /// <summary>
        /// 밀수선의 바닥 기울기 φ (도). 배치 중에는 시간이 멈춰 있어 DealIntro에서 정한 위상 그대로다.
        /// 카메라는 −φ만큼 롤하고 선실 등불도 −φ만큼 기울어서, 화면에서는 등불이 곧게 서고 방이 기운다.
        /// </summary>
        public static float FloorTiltDeg(RunController rc)
        {
            if (rc.Mods.env != EnvKind.Ship) return 0f;
            int step = ShownStep(rc);
            float t = step > 0 ? step * ScaleGeometry.Dt : 0f;
            return ScaleModel.FloorTiltRad(t, rc.Mods.envPhase) * (float)(180.0 / Math.PI);
        }

        /// <summary>파도가 지금 어느 쪽으로 가고 있는가: 다음 순간 φ가 커지면 +1, 작아지면 −1.</summary>
        public static int FloorTiltDirection(RunController rc)
        {
            if (rc.Mods.env != EnvKind.Ship) return 0;
            int step = ShownStep(rc);
            float t = step > 0 ? step * ScaleGeometry.Dt : 0f;
            return Math.Cos(2.0 * Math.PI * t / ScaleModel.ShipPeriodSec + rc.Mods.envPhase) >= 0.0 ? 1 : -1;
        }

        /// <summary>지하실: 전차가 지나가는 1초 동안의 카메라 떨림 (도). 그 밖에는 0.</summary>
        public static float TramShakeNowDeg(RunController rc)
        {
            if (rc.Mods.env != EnvKind.Basement) return 0f;
            int step = ShownStep(rc);
            if (step < 0) return 0f;
            float u = step * ScaleGeometry.Dt - rc.Mods.envT0;
            if (u < 0f || u >= 1f) return 0f;
            return TramShakeDeg * (float)Math.Sin(2.0 * Math.PI * TramShakeHz * u) * (float)Math.Sin(Math.PI * u);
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

        /// <summary>착지했는가. 그 뒤에는 보스 접시 칸에 있다.</summary>
        public static bool Landed(RunController rc)
        {
            if (rc.State == DealState.CollapseJudge) return rc.Result != null && rc.Result.stepsRun * ScaleGeometry.Dt >= rc.ThrowT;
            return rc.State == DealState.Countdown && rc.Phase != CountdownPhase.Inspection && rc.StepIndex * ScaleGeometry.Dt >= rc.ThrowT;
        }

        /// <summary>빔 좌표에서의 위치. 착지 전에는 플레이어 접시 위에서 보스 접시 칸으로 호를 그린다.</summary>
        public static Vec3f Position(RunController rc)
        {
            var cell = new Vec3f(-ScaleGeometry.ArmOfColumn(rc.ThrowCol), -ScaleGeometry.PanDrop + 0.02f, (rc.ThrowRow - 1) * ScaleGeometry.CellSize);
            if (Landed(rc)) return cell;
            // 던지기 전에는 플레이어 접시 위쪽에 들고 있다. 접시 바깥(오른쪽)에 두면 오른쪽 패널에 가려진다.
            var hand = new Vec3f(ScaleGeometry.PanCenterX - 0.02f, 0.14f, -0.12f);
            float t = rc.State == DealState.Countdown && rc.Phase != CountdownPhase.Inspection ? rc.StepIndex * ScaleGeometry.Dt : 0f;
            float k = 1f - (rc.ThrowT - t) / ArcSec;
            if (k <= 0f) return hand;
            if (k > 1f) k = 1f;
            return new Vec3f(hand.x + (cell.x - hand.x) * k, hand.y + (cell.y - hand.y) * k + ArcHeight * (float)Math.Sin(Math.PI * k), hand.z + (cell.z - hand.z) * k);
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
