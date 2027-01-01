using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    // 리플레이 기록 (2단계 명세 4.1). 3초가 진행된 거래의 판정에서 되감기 버퍼를 복사해 두고, 커밋에서 돈과 의심을 채운다.
    // 기록만 하고 판정과 규칙에는 손대지 않는다.
    public sealed partial class RunController
    {
        readonly ReplayClip replay = new ReplayClip();
        readonly Dictionary<int, float> replayPlacedAt = new Dictionary<int, float>(64);
        float replayPlaceBase;          // 이 거래에서 앞선 배치 단계(되감기 전)에 쓴 시간
        int replayCashBefore, replaySuspicionBefore;

        /// <summary>
        /// 가장 최근에 3초가 진행된 거래의 리플레이. <see cref="ReplayClip.ready"/>가 false면 아직 재생할 수 없다
        /// (그런 거래가 없었거나, 판정 중이라 커밋 전이거나, 되감아서 그 시도를 버렸다).
        /// </summary>
        public ReplayClip LastReplay { get { return replay; } }

        void ResetReplayLog()
        {
            replayPlacedAt.Clear();
            replayPlaceBase = 0f;
        }

        /// <summary>소품을 저울에 놓거나 옮긴 시각을 적는다.</summary>
        void NotePlaced(int uid)
        {
            replayPlacedAt[uid] = replayPlaceBase + stateTimer;
        }

        /// <summary>배치 단계를 떠날 때: 여기까지 쓴 시간을 더해 둔다. 되감은 뒤의 배치는 그 뒤로 이어진다.</summary>
        void CloseReplayPlacement()
        {
            replayPlaceBase += stateTimer;
        }

        /// <summary>판정에 들어온 순간: 종을 친 순간의 배치와 3초의 기록을 복사한다. 아직 커밋 전이라 재생할 수는 없다.</summary>
        void CaptureReplay(DealResult r)
        {
            ReplayClip c = replay;
            c.ready = false;
            c.dealNumber = DealNumber;
            c.bossName = boss.displayName;
            c.bossId = boss.id;
            c.launchSeed = unchecked(runSeed + (uint)RoundIndex * 7919u);
            c.weights = Round.weights;
            c.placementSec = replayPlaceBase;
            c.steps = recorder.Count;
            c.countdownSteps = CountdownSteps;
            c.stampStartStep = StampStartStep;
            c.judgeWholeCountdown = boss.judgeMode == JudgeMode.WholeCountdown;
            c.toleranceDeg = ToleranceDeg;
            c.collapseDeg = boss.collapseDeg;
            c.swingLimitDeg = boss.swingAdd > 0 ? boss.swingLimitDeg : 0f;
            c.outcome = r.outcome;
            c.grade = r.grade;
            c.stamped = r.stepsRun >= CountdownSteps;
            c.finalDeg = r.finalDeg;
            c.clothStripped = ClothStripped;
            c.liftStep = LiftStep;
            c.guardStep = GuardStep;
            c.strikeStep = StrikeStep;
            c.recallStep = RecallStep;
            c.guard = Guard;

            c.items.Clear();
            PlacedItem[] placed = snapshot.placed;
            for (int i = 0; placed != null && i < placed.Length; i++)
            {
                ItemDef def = layout.DefOf(placed[i].uid);
                if (def == null) continue;
                float at;
                if (!replayPlacedAt.TryGetValue(placed[i].uid, out at)) at = 0f;
                var item = new ReplayItem
                {
                    uid = placed[i].uid, def = def, cell = placed[i].cell, rotated = placed[i].rotated, placedAt = at,
                    collapses = !(r.outcome == DealOutcome.Success && model.IsBarVisible(placed[i].uid, ClothStripped)),
                    goneAtSec = float.MaxValue
                };
                if (def.IsCover) item.goneAtSec = ClothStripped ? LiftStep * ScaleGeometry.Dt : model.CoverBurnTimeOf(placed[i].uid);
                c.items.Add(item);
            }

            // 도굴꾼이 던진 소품: 저울에 놓은 적이 없다. 날아오는 모습과 떨어진 자리는 ReplayCut.Thrown이 정한다
            if (throwUid != 0 && layout.DefOf(throwUid) != null)
                c.items.Add(new ReplayItem
                {
                    uid = throwUid, def = layout.DefOf(throwUid), cell = new Cell3(throwCol, throwRow, 0),
                    placedAt = float.MaxValue, thrown = true, throwT = throwT, goneAtSec = float.MaxValue
                });
            int n = Math.Min(model.PointCount, recorder.ItemCount);
            c.pointCount = n;
            for (int p = 0; p < n; p++)
            {
                c.pointUid[p] = model.UidOf(p);
                c.pointDrawn[p] = model.IsThrownPoint(p) && !model.IsCorePoint(p) || !(model.IsBossPoint(p) || model.IsBoardPoint(p) || model.IsCorePoint(p));
            }
            for (int s = 0; s < c.steps; s++)
            {
                c.thetaDeg[s] = recorder.ThetaAt(s);
                int offset = s * RewindBuffer.MaxItems;
                for (int p = 0; p < n; p++) c.frames[offset + p] = recorder.FrameAt(s, p);
            }
        }

        /// <summary>커밋의 맨 앞: 지급과 의심이 바뀌기 전의 값을 적어 둔다.</summary>
        void BeginReplayCommit()
        {
            replayCashBefore = bag.cashG;
            replaySuspicionBefore = Suspicion;
        }

        /// <summary>커밋의 맨 끝: 3초가 진행된 거래였으면 돈과 의심을 채우고 재생할 수 있게 한다.</summary>
        void FinishReplay(DealResult r)
        {
            if (!r.countdownRan) return;
            ReplayClip c = replay;
            c.payoutG = r.payoutG;
            c.sleightG = r.sleightG;
            c.cashBeforeG = replayCashBefore;
            c.cashAfterG = bag.cashG;
            c.debtG = DebtG;
            c.suspicionBefore = replaySuspicionBefore;
            c.suspicionAfter = Suspicion;
            c.barsTaken = r.barsTaken;
            c.ready = true;
        }
    }
}
