using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    public enum DealState { DealIntro, Placement, Countdown, CollapseJudge, Maintenance, ActSettlement, RunOver }
    public enum CountdownPhase { Inspection, Running, RewindPlayback }
    public enum DealOutcome { None, Forfeit, Voided, Collapse, BarShortage, Unlevel, Success }

    /// <summary>한 거래의 판정과 커밋 결과 (명세 2.3, 2.4).</summary>
    public sealed class DealResult
    {
        public DealOutcome outcome;
        public bool countdownRan;           // 3초가 진행됐는가 (성사, 수평 실패, 붕괴)
        public bool bellRung;               // 보스가 저울을 봤는가 (위 셋 + 즉시 파기)
        public int stepsRun;
        public float windowMinDeg;
        public float windowMaxDeg;
        public float finalDeg;
        public bool usedFallbackSolver;

        public bool committed;
        public int payoutG;
        public int barsTaken;
        public int brokenCount;
        public readonly List<string> brokenNames = new List<string>();
        public bool knocked;
        public bool clothStripped;
        public int exposedCount;
        public bool lv1;
        public ItemTag tags;
        public bool counterNewlyActive;
        public int suspicionAdded;
        public int suspicionAfter;
        public bool busted;

        public void Reset()
        {
            outcome = DealOutcome.None;
            countdownRan = bellRung = usedFallbackSolver = committed = false;
            knocked = clothStripped = lv1 = counterNewlyActive = busted = false;
            stepsRun = payoutG = barsTaken = brokenCount = exposedCount = suspicionAdded = suspicionAfter = 0;
            windowMinDeg = windowMaxDeg = finalDeg = 0f;
            tags = ItemTag.None;
            brokenNames.Clear();
        }
    }

    public sealed class SettlementResult
    {
        public int debtBeforeG;
        public int debtWithInterestG;
        public int mandatoryG;
        public bool paid;
        public int remainingDebtG;
        public int cashAfterG;
        public int overdueCount;
        public string curse;                // 못 내면 "[녹슨 축]"
    }

    public sealed class IntelInfo
    {
        public RoundDef nextRound;
        public bool heatLamp;
    }

    /// <summary>
    /// 런 한 판의 상태 머신 (명세 2장). DealIntro → Placement → Countdown → Collapse&amp;Judge → Maintenance.
    /// 지급, 의심, 내구도는 Commit 한 곳에서만 확정하므로 그 전의 되감기는 부작용이 없다.
    /// 엔진에 의존하지 않는다. 뷰는 매 프레임 Tick(실제 경과 시간)을 호출하고 상태를 읽어 그린다.
    /// 일시정지는 Tick을 호출하지 않는 것으로 처리한다.
    /// </summary>
    public sealed class RunController
    {
        public readonly RunRules rules;
        public readonly BossDef boss;
        public readonly ItemDef[] catalog;
        public readonly Bag bag = new Bag();
        public readonly PanLayout layout;
        public readonly BossMemory memory = new BossMemory();
        public readonly RewindBuffer recorder = new RewindBuffer();

        readonly ScaleModel model = new ScaleModel();
        readonly ScaleModel previewModel = new ScaleModel();
        readonly AnalyticScaleSolver analytic = new AnalyticScaleSolver();
        IScaleSolver primarySolver;
        IScaleSolver activeSolver;
        readonly uint runSeed;
        XorShift32 rng;

        // 디버그 토글 (명세 1.1: 연체 저주는 토글로만)
        public bool debugRustyAxis;
        public bool debugShakyHand;

        public DealState State { get; private set; }
        public CountdownPhase Phase { get; private set; }
        public int RoundIndex { get; private set; }
        public int Suspicion { get; private set; }
        public int DebtG { get; private set; }
        public int RewindLeft { get; private set; }
        public bool HeatLampOn { get; private set; }
        public bool BarShortageWarning { get; private set; }
        public bool ClothStripped { get; private set; }
        public bool Knocked { get; private set; }
        public int StepIndex { get; private set; }
        public PreviewResult PreviewNow { get; private set; }
        public DealResult Result { get; private set; }
        public SettlementResult Settlement { get; private set; }
        public IntelInfo Intel { get; private set; }
        public MaintenanceEvent CurrentEvent { get; private set; }
        public int CashDiscardedG { get; private set; }
        public RampageRoll[] Rolls { get; private set; }
        public string RunOverReason { get; private set; }

        public event Action<DealState> StateChanged;
        public event Action<string> Log;

        float stateTimer;           // 상태에 들어온 뒤 흐른 시간
        float accumulator;
        float playbackDuration;
        float commitAt;
        bool rewindWindowOpen;
        bool rewindRequested;
        bool usedFallback;
        int traceSumAtBell;
        readonly RoundSnapshot snapshot = new RoundSnapshot();   // 재사용한다. 되감기 왕복 중 할당 없음
        bool hasSnapshot;
        readonly DealResult resultStore = new DealResult();     // 재사용한다

        public RunController(ItemDef[] catalog, BossDef boss, RunRules rules, uint seed, IScaleSolver solver)
        {
            this.catalog = catalog;
            this.boss = boss;
            this.rules = rules;
            runSeed = seed;
            layout = new PanLayout(bag, rules);
            primarySolver = solver ?? analytic;
        }

        public RoundDef Round { get { return boss.rounds[RoundIndex]; } }
        public float StateTime { get { return stateTimer; } }
        public float MeltRateMul { get { return HeatLampOn ? boss.counter.meltRateMul : 1f; } }
        public ScaleModel CountdownModel { get { return model; } }

        public void SetSolver(IScaleSolver solver) { primarySolver = solver ?? analytic; }

        public ItemDef FindDef(string id)
        {
            for (int i = 0; i < catalog.Length; i++) if (catalog[i].id == id) return catalog[i];
            return null;
        }

        // ───────────── 런 시작 ─────────────

        public void StartRun()
        {
            bag.items.Clear();
            bag.cashG = rules.startCashG;
            for (int i = 0; i < rules.startItemIds.Length; i++)
            {
                ItemDef d = FindDef(rules.startItemIds[i]);
                if (d != null) bag.Add(d);
            }
            for (int i = 0; i < memory.usesInAct.Length; i++) memory.usesInAct[i] = 0;
            memory.lastRoundTags = ItemTag.None;
            memory.counterActive = false;
            Suspicion = 0;
            DebtG = rules.startDebtG;
            RoundIndex = 0;
            Settlement = null;
            RunOverReason = null;
            EnterDealIntro();
        }

        // ───────────── DealIntro ─────────────

        void EnterDealIntro()
        {
            layout.Clear();
            Result = null;
            hasSnapshot = false;
            ClothStripped = false;
            Knocked = false;
            StepIndex = 0;
            recorder.Clear();
            RewindLeft = rules.rewindsPerRound;

            // 라운드 시드로 폭주 결과를 미리 굴린다. 되감아도 다시 굴리지 않는다.
            rng = new XorShift32(unchecked(runSeed ^ ((uint)(RoundIndex + 1) * 0x9E3779B9u)));
            var rolls = new RampageRoll[bag.items.Count];
            for (int i = 0; i < rolls.Length; i++)
            {
                ItemInstance it = bag.items[i];
                rolls[i].uid = it.uid;
                rolls[i].flipped = rng.NextFloat() < it.Active.data.rampageFlipChance;
            }
            Rolls = rolls;

            HeatLampOn = memory.counterActive && boss.counter.kind == CounterKind.HeatLamp;
            BarShortageWarning = bag.BarCount < Round.requiredBars;
            RecomputePreview();
            SetState(DealState.DealIntro);
        }

        /// <summary>0.5초 전 입력은 무시한다.</summary>
        public bool SkipIntro()
        {
            if (State != DealState.DealIntro || stateTimer < rules.dealIntroSkipAfterSec) return false;
            EnterPlacement();
            return true;
        }

        // ───────────── Placement ─────────────

        void EnterPlacement()
        {
            RecomputePreview();
            SetState(DealState.Placement);
        }

        public float PlacementLimitSec
        {
            get { return debugShakyHand ? rules.shakyHandLimitSec : Round.placementTimeLimitSec; }
        }

        public bool TryPlace(int uid, int col, int row, bool rotated, int walkDir, out string reason)
        {
            if (State != DealState.Placement) { reason = "배치 단계가 아니다"; return false; }
            if (!layout.TryPlace(uid, col, row, rotated, walkDir, out reason)) return false;
            RecomputePreview();
            return true;
        }

        public bool RemoveFromPan(int uid)
        {
            if (State != DealState.Placement) return false;
            if (layout.Remove(uid) == 0) return false;
            RecomputePreview();
            return true;
        }

        /// <summary>
        /// 저울 위 소품을 다른 칸으로 옮긴다 (드래그). 옮길 수 없으면 아무것도 바뀌지 않는다.
        /// 가방에 있던 소품이면 그냥 놓는다. 1층 금괴를 옮기면 그 위의 2층 금괴는 가방으로 돌아간다.
        /// </summary>
        public bool TryMove(int uid, int col, int row, bool rotated, int walkDir, out string reason)
        {
            if (State != DealState.Placement) { reason = "배치 단계가 아니다"; return false; }
            if (!layout.IsPlaced(uid)) return TryPlace(uid, col, row, rotated, walkDir, out reason);
            PlacedItem[] before = layout.Snapshot();
            layout.Remove(uid);
            if (layout.TryPlace(uid, col, row, rotated, walkDir, out reason))
            {
                RecomputePreview();
                return true;
            }
            layout.Restore(before);
            return false;
        }

        /// <summary>TryMove가 성공할지 미리 본다 (고스트 색). 배치는 바뀌지 않는다.</summary>
        public bool CanMove(int uid, int col, int row, bool rotated, out Cell3 cell, out string reason)
        {
            cell = new Cell3(col, row, 0);
            if (State != DealState.Placement) { reason = "배치 단계가 아니다"; return false; }
            if (!layout.IsPlaced(uid)) return layout.CanPlace(uid, col, row, rotated, out cell, out reason);
            PlacedItem[] before = layout.Snapshot();
            layout.Remove(uid);
            bool ok = layout.CanPlace(uid, col, row, rotated, out cell, out reason);
            layout.Restore(before);
            return ok;
        }

        public int VisibleBars { get { return layout.VisibleBarCount(ClothStripped); } }

        /// <summary>종을 칠 때 센 저울 위 흔적 합. 보스 검사 연출이 읽는다.</summary>
        public int TraceSumAtBell { get { return traceSumAtBell; } }

        /// <summary>종 클릭 검증: 천 밖에 보이는 금괴 수가 요구 수량 이상이어야 한다.</summary>
        public bool CanRingBell(out string reason)
        {
            if (State != DealState.Placement) { reason = "배치 단계가 아니다"; return false; }
            int visible = layout.VisibleBarCount(false);
            if (visible < Round.requiredBars)
            {
                reason = "보이는 금괴가 모자란다 (" + visible + "/" + Round.requiredBars + ")";
                return false;
            }
            reason = null;
            return true;
        }

        public bool RingBell(out string reason)
        {
            if (!CanRingBell(out reason)) return false;
            BeginCountdown();
            return true;
        }

        public bool Forfeit()
        {
            if (State != DealState.Placement) return false;
            EnterJudge(DealOutcome.Forfeit);
            return true;
        }

        void RecomputePreview()
        {
            PreviewNow = Preview.Compute(Round, layout, bag, rules, MeltRateMul, boss.toleranceDeg, previewModel);
        }

        // ───────────── Countdown ─────────────

        void BeginCountdown()
        {
            int n = layout.placed.Count;
            if (snapshot.placed == null || snapshot.placed.Length != n) snapshot.placed = new PlacedItem[n];
            layout.placed.CopyTo(snapshot.placed);
            snapshot.rngState = rng.state;
            snapshot.rolls = Rolls;
            snapshot.rewindLeft = RewindLeft;
            hasSnapshot = true;
            traceSumAtBell = layout.TraceSum();
            model.Build(Round, layout.placed, bag, rules, Rolls, MeltRateMul);
            recorder.Clear();
            StepIndex = 0;
            accumulator = 0f;
            usedFallback = false;
            rewindRequested = false;
            ClothStripped = false;
            Knocked = false;
            Phase = CountdownPhase.Inspection;
            SetState(DealState.Countdown);
        }

        /// <summary>되감기 입력. 다음 Tick에서 스텝이나 커밋보다 먼저 처리한다.</summary>
        public void RequestRewind() { rewindRequested = true; }

        public bool CanRewind
        {
            get
            {
                if (RewindLeft <= 0 || !hasSnapshot) return false;
                if (State == DealState.Countdown) return Phase != CountdownPhase.RewindPlayback;
                if (State == DealState.CollapseJudge)
                    return Result != null && !Result.committed && rewindWindowOpen && stateTimer <= rules.rewindWindowSec;
                return false;
            }
        }

        public void Tick(float dt)
        {
            if (dt < 0f) dt = 0f;
            switch (State)
            {
                case DealState.DealIntro:
                    stateTimer += dt;
                    if (stateTimer >= rules.dealIntroSec) EnterPlacement();
                    break;

                case DealState.Placement:
                    stateTimer += dt;
                    float limit = PlacementLimitSec;
                    if (limit > 0f && stateTimer >= limit)
                    {
                        // 제한 시간 만료: 수량이 맞으면 강제로 3초, 모자라면 3초 없이 수량 미달 실패
                        if (layout.VisibleBarCount(false) >= Round.requiredBars) BeginCountdown();
                        else EnterJudge(DealOutcome.BarShortage);
                    }
                    break;

                case DealState.Countdown:
                    TickCountdown(dt);
                    break;

                case DealState.CollapseJudge:
                    TickJudge(dt);
                    break;

                case DealState.Maintenance:
                    stateTimer += dt;
                    if (stateTimer >= rules.maintenanceSec) EndMaintenance();
                    break;
            }
            rewindRequested = false;
        }

        void TickCountdown(float dt)
        {
            if (rewindRequested && CanRewind)
            {
                StartRewindPlayback();
                return;
            }

            stateTimer += dt;
            switch (Phase)
            {
                case CountdownPhase.Inspection:
                    if (stateTimer < rules.inspectionSec) return;
                    // 보스 검사: 저울 위 흔적 합
                    if (traceSumAtBell >= boss.traceVoidAt)
                    {
                        EnterJudge(DealOutcome.Voided);
                        return;
                    }
                    if (traceSumAtBell >= boss.traceUncoverAt) ClothStripped = true;
                    else if (traceSumAtBell >= boss.traceKnockAt) Knocked = true;
                    activeSolver = primarySolver;
                    activeSolver.Begin(model, debugRustyAxis ? rules.rustyAxisInertiaMul : 1f);
                    accumulator = 0f;
                    Phase = CountdownPhase.Running;
                    break;

                case CountdownPhase.Running:
                    // 벽시계가 아니라 스텝 수로 진행한다. 한 프레임에 최대 5스텝.
                    accumulator += dt;
                    int budget = 5;
                    while (accumulator >= ScaleGeometry.Dt - 1e-6f && StepIndex < ScaleGeometry.Steps && budget-- > 0)
                    {
                        accumulator -= ScaleGeometry.Dt;
                        float th = StepOnce();
                        if (Math.Abs(th) >= boss.collapseDeg)
                        {
                            EnterJudge(DealOutcome.Collapse);
                            return;
                        }
                    }
                    if (StepIndex >= ScaleGeometry.Steps) EnterJudge(JudgeAfterCountdown());
                    break;

                case CountdownPhase.RewindPlayback:
                    if (stateTimer >= playbackDuration) FinishRewind();
                    break;
            }
        }

        float StepOnce()
        {
            float th = activeSolver.Step(StepIndex);
            if (float.IsNaN(th) || float.IsInfinity(th))
            {
                // 스냅샷 상태에서 해석 적분기로 같은 3초를 다시 계산한다
                Emit("각도가 NaN이 되어 해석 적분기로 다시 계산한다 (스텝 " + StepIndex + ")");
                usedFallback = true;
                activeSolver = analytic;
                analytic.Begin(model, debugRustyAxis ? rules.rustyAxisInertiaMul : 1f);
                th = 0f;
                for (int s = 0; s <= StepIndex; s++)
                {
                    th = analytic.Step(s);
                    recorder.Capture(s, th, model);
                }
            }
            else
            {
                recorder.Capture(StepIndex, th, model);
            }
            StepIndex++;
            return th;
        }

        DealOutcome JudgeAfterCountdown()
        {
            if (layout.VisibleBarCount(ClothStripped) < Round.requiredBars) return DealOutcome.BarShortage;
            int start = boss.judgeMode == JudgeMode.StampWindow ? boss.stampWindowStartStep : 0;
            float limit = boss.toleranceDeg + 0.01f;        // 정확히 3.0°는 성사에 포함
            for (int s = start; s < ScaleGeometry.Steps; s++)
                if (Math.Abs(recorder.ThetaAt(s)) > limit) return DealOutcome.Unlevel;
            return DealOutcome.Success;
        }

        void StartRewindPlayback()
        {
            // 기록을 5배속으로 거꾸로 재생한다 (최대 0.6초). 재생은 뷰에만 적용된다.
            playbackDuration = Math.Min(0.6f, recorder.Count * ScaleGeometry.Dt / 5f);
            Phase = CountdownPhase.RewindPlayback;
            Result = null;
            SetState(DealState.Countdown);
        }

        /// <summary>되감기 재생 중 뷰가 보여 줄 스텝 번호.</summary>
        public int PlaybackStep
        {
            get
            {
                if (recorder.Count == 0) return 0;
                int back = (int)(stateTimer * 5f / ScaleGeometry.Dt);
                int s = recorder.Count - 1 - back;
                return s < 0 ? 0 : s;
            }
        }

        void FinishRewind()
        {
            layout.Restore(snapshot.placed);
            rng.state = snapshot.rngState;
            Rolls = snapshot.rolls;
            RewindLeft = 0;
            ClothStripped = false;
            Knocked = false;
            StepIndex = 0;
            recorder.Clear();
            model.Reset();
            EnterPlacement();
        }

        /// <summary>뷰가 그릴 현재 빔 각도 (도).</summary>
        public float CurrentThetaDeg
        {
            get
            {
                if (State == DealState.Countdown)
                {
                    if (Phase == CountdownPhase.RewindPlayback) return recorder.ThetaAt(PlaybackStep);
                    if (Phase == CountdownPhase.Running && recorder.Count > 0) return recorder.ThetaAt(recorder.Count - 1);
                    return 0f;
                }
                if (State == DealState.CollapseJudge && Result != null && Result.countdownRan && recorder.Count > 0)
                    return recorder.ThetaAt(recorder.Count - 1);
                return 0f;
            }
        }

        // ───────────── Collapse&Judge ─────────────

        void EnterJudge(DealOutcome outcome)
        {
            DealResult r = resultStore;
            r.Reset();
            r.outcome = outcome;
            r.countdownRan = outcome == DealOutcome.Success || outcome == DealOutcome.Unlevel || outcome == DealOutcome.Collapse
                || (outcome == DealOutcome.BarShortage && recorder.Count > 0);
            r.bellRung = r.countdownRan || outcome == DealOutcome.Voided;
            r.stepsRun = recorder.Count;
            r.usedFallbackSolver = usedFallback;
            r.knocked = Knocked;
            r.clothStripped = ClothStripped;
            if (recorder.Count > 0)
            {
                r.finalDeg = recorder.ThetaAt(recorder.Count - 1);
                int start = Math.Min(boss.stampWindowStartStep, recorder.Count - 1);
                float min = float.MaxValue, max = float.MinValue;
                for (int s = start; s < recorder.Count; s++)
                {
                    float th = recorder.ThetaAt(s);
                    if (th < min) min = th;
                    if (th > max) max = th;
                }
                r.windowMinDeg = min;
                r.windowMaxDeg = max;
            }
            r.exposedCount = r.countdownRan ? model.CountExposed(ClothStripped) : 0;
            Result = r;

            bool failed = outcome == DealOutcome.Unlevel || outcome == DealOutcome.Collapse || outcome == DealOutcome.Voided;
            rewindWindowOpen = failed && RewindLeft > 0 && hasSnapshot;
            if (outcome == DealOutcome.Forfeit) commitAt = 0f;
            else commitAt = rewindWindowOpen ? rules.rewindWindowSec : rules.collapseShowSec;
            SetState(DealState.CollapseJudge);
        }

        void TickJudge(float dt)
        {
            // 되감기와 자동 커밋이 같은 프레임이면 되감기가 우선이다. 커밋 뒤에는 받지 않는다.
            if (rewindRequested && CanRewind)
            {
                StartRewindPlayback();
                return;
            }
            stateTimer += dt;
            if (!Result.committed && stateTimer >= commitAt) Commit();
            if (Result.committed && stateTimer >= commitAt + rules.resultAutoSec) AdvanceAfterResult();
        }

        /// <summary>결과 패널 확인. 아직 커밋 전이면 커밋하고 넘어간다.</summary>
        public bool ConfirmResult()
        {
            if (State != DealState.CollapseJudge) return false;
            if (!Result.committed) Commit();
            AdvanceAfterResult();
            return true;
        }

        void Commit()
        {
            DealResult r = Result;
            RoundDef round = Round;
            PlacedItem[] onScale = layout.Snapshot();

            // 1. 성사면 지급하고, 천 밖의 금괴를 속 아이템째 가방에서 제거한다
            var handed = new List<int>();
            if (r.outcome == DealOutcome.Success)
            {
                r.payoutG = round.requiredBars * round.payoutPerBarG;
                bag.cashG += r.payoutG;
                for (int i = 0; i < onScale.Length; i++)
                    if (layout.IsVisibleBar(i, ClothStripped)) handed.Add(onScale[i].uid);
                r.barsTaken = handed.Count;
            }

            // 저울을 본 거래라면 이번 거래의 태그를 기록한다 (빈 금괴 틀은 태그 없음)
            r.tags = r.bellRung ? layout.TagsOnScale() : ItemTag.None;

            for (int i = 0; i < handed.Count; i++) bag.Remove(handed[i]);

            // 2. 3초가 진행된 거래라면 저울에 올렸던 소품의 내구도를 1씩 깎는다
            // 3. 내구도 0인 소품을 제거한다
            int added = 0;
            if (r.countdownRan)
            {
                for (int i = 0; i < onScale.Length; i++)
                {
                    ItemInstance it = bag.Find(onScale[i].uid);
                    if (it == null) continue;           // 보스가 가져간 금괴, 현금 자루
                    it.CommitUse();
                    if (!it.IsBroken) continue;
                    r.brokenCount++;
                    r.brokenNames.Add(it.DisplayName);
                    bag.Remove(it.uid);
                }
                added += r.brokenCount * boss.breakAdd;
            }

            // 4. 나머지 의심
            if (r.knocked && r.bellRung) added += boss.traceKnockAdd;
            added += r.exposedCount * boss.exposedAddPerItem;
            switch (r.outcome)
            {
                case DealOutcome.Forfeit: added += boss.forfeitAdd; break;
                case DealOutcome.Voided:
                case DealOutcome.Collapse:
                case DealOutcome.BarShortage:
                case DealOutcome.Unlevel: added += boss.failAdd; break;
            }
            if (r.tags != ItemTag.None && (r.tags & memory.lastRoundTags) != ItemTag.None)
            {
                r.lv1 = true;
                added += boss.lv1SuspicionAdd;
            }

            // 5. 보스 기억: 액트 누적 3회가 된 태그는 다음 거래부터 카운터
            for (int bit = 0; bit < memory.usesInAct.Length; bit++)
            {
                ItemTag tag = (ItemTag)(1 << bit);
                if ((r.tags & tag) == ItemTag.None) continue;
                memory.usesInAct[bit]++;
                if (tag == boss.counter.triggerTag && boss.counter.kind != CounterKind.None
                    && memory.usesInAct[bit] >= boss.lv2UsesInAct && !memory.counterActive)
                {
                    memory.counterActive = true;
                    r.counterNewlyActive = true;
                }
            }
            memory.lastRoundTags = r.tags;

            // 6. 의심 100% 검사. 지급은 유지한다.
            r.suspicionAdded = added;
            Suspicion = Math.Min(100, Suspicion + added);
            r.suspicionAfter = Suspicion;
            r.busted = Suspicion >= 100;
            r.committed = true;
            layout.Clear();
            RecomputePreview();
            Emit("거래 " + (RoundIndex + 1) + " 커밋: " + r.outcome + ", 지급 " + r.payoutG + "G, 의심 +" + added + " → " + Suspicion + "%");
        }

        void AdvanceAfterResult()
        {
            if (Result.busted)
            {
                RunOverReason = "의심 100%: 적발";
                SetState(DealState.RunOver);
                return;
            }
            if (Round.eventAfter == MaintenanceEvent.ActSettlement || RoundIndex + 1 >= boss.rounds.Length)
            {
                DoSettlement();
                return;
            }
            EnterMaintenance();
        }

        // ───────────── Maintenance ─────────────

        void EnterMaintenance()
        {
            CurrentEvent = Round.eventAfter;
            CashDiscardedG = 0;
            Intel = null;
            if (CurrentEvent == MaintenanceEvent.Intel && RoundIndex + 1 < boss.rounds.Length)
            {
                // 첩보: 다음 거래의 추 배치와 백열등 여부
                Intel = new IntelInfo
                {
                    nextRound = boss.rounds[RoundIndex + 1],
                    heatLamp = memory.counterActive && boss.counter.kind == CounterKind.HeatLamp
                };
            }
            SetState(DealState.Maintenance);
        }

        public float MaintenanceTimeLeft
        {
            get { return State == DealState.Maintenance ? Math.Max(0f, rules.maintenanceSec - stateTimer) : 0f; }
        }

        /// <summary>상점 가격. 장물아비 사건이면 50% 할인 (올림).</summary>
        public int PriceOf(ItemDef def)
        {
            if (State == DealState.Maintenance && CurrentEvent == MaintenanceEvent.FenceHalfPrice)
                return Money.CeilPercent(def.priceG, 100 - rules.fenceDiscountPercent);
            return def.priceG;
        }

        public bool CanBuy(string itemId, out string reason)
        {
            ItemDef def = FindDef(itemId);
            if (State != DealState.Maintenance || def == null) { reason = "정비 단계가 아니다"; return false; }
            int price = PriceOf(def);
            if (bag.cashG < price) { reason = "현금 부족"; return false; }
            int cashAfter = bag.cashG - price;
            if (bag.ItemSlots + def.bagSlots + Bag.CashSlots(cashAfter, rules) > rules.bagSlots) { reason = "빈칸 없음"; return false; }
            float weightAfter = bag.ItemWeightKg + def.massKg + cashAfter / (float)rules.cashPerSlotG;
            if (weightAfter > rules.bagMaxKg + 1e-4f) { reason = rules.bagMaxKg + " kg 초과"; return false; }
            reason = null;
            return true;
        }

        public bool TryBuy(string itemId, out string reason)
        {
            if (!CanBuy(itemId, out reason)) return false;
            ItemDef def = FindDef(itemId);
            bag.cashG -= PriceOf(def);          // 결제 직후 현금 자루 칸 수는 cashG에서 다시 계산된다
            bag.Add(def);
            return true;
        }

        public bool CanRepair(int uid, out string reason)
        {
            ItemInstance it = bag.Find(uid);
            if (State != DealState.Maintenance || it == null) { reason = "정비 단계가 아니다"; return false; }
            if (!it.CanRepair) { reason = "내구도가 최대"; return false; }
            if (bag.cashG < it.RepairCostG) { reason = "현금 부족"; return false; }
            reason = null;
            return true;
        }

        public bool TryRepair(int uid, out string reason)
        {
            if (!CanRepair(uid, out reason)) return false;
            ItemInstance it = bag.Find(uid);
            bag.cashG -= it.RepairCostG;
            it.Repair();
            return true;
        }

        /// <summary>속 채우기 합성. 정비에서만 하고 분해할 수 없다. 가방 2칸이 1칸으로 준다.</summary>
        public bool TryCombine(int shellUid, int coreUid, out string reason)
        {
            ItemInstance shell = bag.Find(shellUid);
            ItemInstance core = bag.Find(coreUid);
            if (State != DealState.Maintenance || shell == null || core == null) { reason = "정비 단계가 아니다"; return false; }
            if (shell.data.isShell && shell.core != null) { reason = "이미 속이 찬 틀"; return false; }
            if (!shell.TryInsertCore(core)) { reason = "합성할 수 없는 조합"; return false; }
            bag.Remove(coreUid);
            reason = null;
            return true;
        }

        public bool NextDeal()
        {
            if (State != DealState.Maintenance) return false;
            EndMaintenance();
            return true;
        }

        void EndMaintenance()
        {
            // 60초 안에 정리하지 못하면 넘친 만큼 현금을 폐기한다
            if (bag.Overflowing(rules))
            {
                CashDiscardedG = bag.DiscardOverflowCash(rules);
                Emit("가방이 넘쳐 현금 " + CashDiscardedG + "G를 버렸다");
            }
            RoundIndex++;
            EnterDealIntro();
        }

        // ───────────── 액트 정산 ─────────────

        void DoSettlement()
        {
            var s = new SettlementResult();
            s.debtBeforeG = DebtG;
            s.debtWithInterestG = DebtG + Money.CeilPercent(DebtG, rules.compoundPercent);
            s.mandatoryG = Money.CeilPercent(s.debtWithInterestG, rules.mandatoryPercent);
            s.paid = bag.cashG >= s.mandatoryG;
            if (s.paid)
            {
                bag.cashG -= s.mandatoryG;
                s.remainingDebtG = s.debtWithInterestG - s.mandatoryG;
            }
            else
            {
                s.remainingDebtG = s.debtWithInterestG;
                s.overdueCount = 1;
                s.curse = "[녹슨 축]";
            }
            s.cashAfterG = bag.cashG;
            DebtG = s.remainingDebtG;
            Settlement = s;
            SetState(DealState.ActSettlement);
        }

        void SetState(DealState next)
        {
            State = next;
            stateTimer = 0f;
            var handler = StateChanged;
            if (handler != null) handler(next);
        }

        void Emit(string message)
        {
            var handler = Log;
            if (handler != null) handler(message);
        }
    }
}
