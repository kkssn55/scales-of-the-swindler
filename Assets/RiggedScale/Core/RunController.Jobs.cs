using System;

namespace RiggedScale.Core
{
    /// <summary>규칙 파괴 직군 (2단계 명세 3.2). 런을 시작할 때 하나를 고르고 런 중에는 바꿀 수 없다.</summary>
    public enum JobKind { None, Watchmaker, GraveRobber, Arsonist }

    /// <summary>
    /// 직군 3종.
    /// 시계공: 카운트다운 1.5초(150스텝), 도장 구간 스텝 100~149, 허용 ±1.2°, 시각 설정 0.1초 단위.
    /// 도굴꾼: 거래당 1회, 1×1 소품 하나를 보스 접시 빈칸에 T초에 던진다. 소품은 돌아오지 않고 의심 +10 (맹인 감정사 +20).
    /// 방화범: 거래당 1회, 저울 위 자기 소품 하나를 태운다 (2.0초에 0 kg). 3초를 끝까지 갔으면 커밋에서 의심을 0으로 되돌린 뒤 이번 증가분만 더한다.
    /// </summary>
    public sealed partial class RunController
    {
        public JobKind Job { get; private set; }

        /// <summary>직군을 정한다. StartRun 전에 부른다.</summary>
        public void SetJob(JobKind job) { Job = job; }

        /// <summary>카운트다운의 길이 (스텝). 시계공은 150. 일반 거래는 300이며 보스 조건은 270 또는 330이다.</summary>
        public int CountdownSteps { get { return Job == JobKind.Watchmaker ? rules.watchSteps : Terms.Steps; } }

        /// <summary>도장 구간이 시작하는 스텝. 시계공은 100.</summary>
        public int StampStartStep { get { return Job == JobKind.Watchmaker ? rules.watchStampStartStep : Math.Max(0, boss.stampWindowStartStep + CountdownSteps - ScaleGeometry.Steps); } }

        /// <summary>도장 구간의 허용 각도. 시계공은 ±1.2°.</summary>
        public float ToleranceDeg { get { return Rush != null ? 4.5f : Job == JobKind.Watchmaker ? rules.watchToleranceDeg : boss.toleranceDeg; } }

        /// <summary>시각 설정의 단위 (초). 시계공은 0.1, 그 밖에는 0.5.</summary>
        public float TimerUnitSec { get { return Job == JobKind.Watchmaker ? rules.watchTimerUnitSec : 0.5f; } }

        float SnapTimer(float t)
        {
            float unit = TimerUnitSec;
            return (float)Math.Round(t / unit) * unit;
        }

        /// <summary>
        /// 시계공의 프리뷰: 지금 배치로 1.5초를 돌린 각도 곡선을 buffer에 채우고 스텝 수를 돌려준다.
        /// 폭주는 넣지 않는다 (프리뷰와 같다). 시계공이 아니거나 배치 단계가 아니면 0.
        /// </summary>
        public int PreviewTrajectory(float[] buffer)
        {
            if (Job != JobKind.Watchmaker || State != DealState.Placement || buffer == null) return 0;
            int n = Math.Min(buffer.Length, CountdownSteps);
            trajectoryModel.Build(Round, layout.placed, bag, rules, null, Mods);
            trajectorySolver.Begin(trajectoryModel, RustyAxis ? rules.rustyAxisInertiaMul : 1f);
            for (int s = 0; s < n; s++) buffer[s] = trajectorySolver.Step(s);
            return n;
        }

        readonly ScaleModel trajectoryModel = new ScaleModel();
        readonly AnalyticScaleSolver trajectorySolver = new AnalyticScaleSolver();

        // ───── 도굴꾼 ─────

        int throwUid, throwCol, throwRow;
        float throwT;

        public bool ThrowPlanned { get { return throwUid != 0; } }
        public int ThrowUid { get { return throwUid; } }
        public int ThrowCol { get { return throwCol; } }
        public int ThrowRow { get { return throwRow; } }
        public float ThrowT { get { return throwT; } }

        /// <summary>이번 거래에서 던질 때 붙는 의심 (보스 배율을 곱하기 전).</summary>
        public int ThrowSuspicionAdd { get { return boss.throwAdd > 0 ? boss.throwAdd : rules.throwSuspicionAdd; } }

        /// <summary>보스 접시의 그 칸에 정품 추가 있는가.</summary>
        public bool BossCellTaken(int col, int row)
        {
            BossWeight[] w = Round.weights;
            if (w == null) return false;
            for (int i = 0; i < w.Length; i++) if (w[i].cell.x == col && w[i].cell.y == row) return true;
            return false;
        }

        public bool CanPlanThrow(int uid, int col, int row, float t, out string reason)
        {
            if (Job != JobKind.GraveRobber) { reason = "도굴꾼만 던질 수 있다"; return false; }
            if (State != DealState.Placement) { reason = "배치 단계에서만 예약한다"; return false; }
            if (Bag.IsCashUid(uid)) { reason = "현금 자루는 던질 수 없다"; return false; }
            ItemInstance it = bag.Find(uid);
            if (it == null) { reason = "가방에 없는 소품"; return false; }
            ItemDef d = it.data;
            if (!d.placeable || d.IsCover || d.kind == ItemKind.UnderWeight || d.panSize.x != 1 || d.panSize.y != 1)
            { reason = "접시 한 칸짜리 소품만 던질 수 있다"; return false; }
            if (layout.IsPlaced(uid)) { reason = "접시에 올린 소품은 먼저 내린다"; return false; }
            if (IsSealed(uid)) { reason = SealedReason; return false; }
            if (col < 0 || col >= ScaleGeometry.Columns || row < 0 || row >= ScaleGeometry.Rows) { reason = "격자 밖"; return false; }
            if (BossCellTaken(col, row)) { reason = "보스의 추가 있는 칸"; return false; }
            float snapped = (float)Math.Round(t / rules.throwTimeUnitSec) * rules.throwTimeUnitSec;
            if (Math.Abs(snapped - t) > 1e-3f || t < -1e-4f || t > rules.throwTimeMaxSec + 1e-4f)
            { reason = "시각은 0~" + rules.throwTimeMaxSec + "초, " + rules.throwTimeUnitSec + "초 단위"; return false; }
            reason = null;
            return true;
        }

        /// <summary>던지기를 예약한다. 거래당 하나이고, 종을 치기 전에는 바꾸거나 취소할 수 있다.</summary>
        public bool TryPlanThrow(int uid, int col, int row, float t, out string reason)
        {
            if (!CanPlanThrow(uid, col, row, t, out reason)) return false;
            throwUid = uid;
            throwCol = col;
            throwRow = row;
            throwT = t;
            ApplyJobPlan();
            return true;
        }

        public bool CancelThrow()
        {
            if (State != DealState.Placement || throwUid == 0) return false;
            throwUid = 0;
            ApplyJobPlan();
            return true;
        }

        // ───── 방화범 ─────

        int burnUid;

        public bool BurnPlanned { get { return burnUid != 0; } }
        public int BurnUid { get { return burnUid; } }

        public bool CanPlanBurn(int uid, out string reason)
        {
            if (Job != JobKind.Arsonist) { reason = "방화범만 태울 수 있다"; return false; }
            if (State != DealState.Placement) { reason = "배치 단계에서만 지정한다"; return false; }
            if (Bag.IsCashUid(uid)) { reason = "현금 자루는 태울 수 없다"; return false; }
            ItemInstance it = bag.Find(uid);
            if (it == null || !layout.IsPlaced(uid)) { reason = "저울에 올린 자기 소품만 태운다"; return false; }
            if (it.data.countsAsBar) { reason = "금괴는 태울 수 없다"; return false; }
            if (it.data.id == Stage2Items.C4 || (it.core != null && it.core.data.id == Stage2Items.C4)
                || (it.core2 != null && it.core2.data.id == Stage2Items.C4)) { reason = "C4는 태울 수 없다"; return false; }
            reason = null;
            return true;
        }

        /// <summary>태울 소품을 지정한다. 거래당 하나이고, 종을 치기 전에는 바꾸거나 취소할 수 있다.</summary>
        public bool TryPlanBurn(int uid, out string reason)
        {
            if (!CanPlanBurn(uid, out reason)) return false;
            burnUid = uid;
            ApplyJobPlan();
            return true;
        }

        public bool CancelBurn()
        {
            if (State != DealState.Placement || burnUid == 0) return false;
            burnUid = 0;
            ApplyJobPlan();
            return true;
        }

        void ResetJobPlan()
        {
            throwUid = 0;
            burnUid = 0;
        }

        /// <summary>예약을 거래의 보정값에 적고 프리뷰를 다시 계산한다.</summary>
        void ApplyJobPlan()
        {
            Mods = PlanFor(layout);
            burnUid = Mods.burnUid;
            throwUid = Mods.throwUid;
            if (State == DealState.Placement) RecomputePreview();
        }

        // 시험 배치에서도 불이 꺼지거나 투척이 취소될 때의 무게를 쓴다. 예약 변경은 실제로 놓을 때만 한다.
        RoundMods PlanFor(PanLayout pan)
        {
            RoundMods m = Mods;
            m.burnUid = burnUid != 0 && pan.IsPlaced(burnUid) ? burnUid : 0;
            m.burnSec = rules.burnSec;
            m.burnCoverSec = rules.burnCoverSec;
            m.throwUid = throwUid != 0 && bag.Find(throwUid) != null && !pan.IsPlaced(throwUid) ? throwUid : 0;
            m.throwCol = throwCol;
            m.throwRow = throwRow;
            m.throwT = throwT;
            m.throwSpeed = rules.throwSpeedMps;
            return m;
        }
    }
}
