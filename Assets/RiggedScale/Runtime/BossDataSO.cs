using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>보스 정적 정의 (명세 4.4). 런 중에 변하는 값은 BossMemory에만 둔다.</summary>
    [CreateAssetMenu(menuName = "RiggedScale/Boss")]
    public sealed class BossDataSO : ScriptableObject
    {
        [Header("식별과 연출")]
        public string id;                       // moneylender
        public string displayName;
        public Sprite silhouette;
        public GameObject handsPrefab;

        [Header("판정")]
        public float toleranceDeg = 3f;
        public float collapseDeg = 10f;
        public JudgeMode judgeMode = JudgeMode.StampWindow;
        public int stampWindowStartStep = 250;  // 2.5초

        [Header("학습")]
        public int lv1ConsecutiveRounds = 2;
        public int lv1SuspicionAdd = 5;
        public int lv2UsesInAct = 3;
        public CounterDef counter;

        [Header("의심 (%p)")]
        public int breakAdd = 40;
        public int traceKnockAdd = 25;
        public int traceKnockAt = 2;
        public int traceUncoverAt = 4;
        public int traceVoidAt = 5;
        public int failAdd = 20;
        public int exposedAddPerItem = 20;
        public int forfeitAdd = 5;
        public int throwAdd;                    // 도굴꾼의 투척 1회에 붙는 의심. 0이면 런 규칙의 기본값

        [Header("2단계: 환경과 고유 의심 조건 (0이면 쓰지 않는다)")]
        public EnvKind env;
        public bool noExposure;                 // 맹인 감정사
        public int forgeryTapAdd;               // 맹인 감정사 5
        public int collapseAdd;                 // 맹인 감정사 30
        public float swingLimitDeg;             // 밀수선장 6
        public int swingAdd;                    // 밀수선장 10
        public int exposedForgeryAdd;            // 광신도 40
        public int exposedContrabandAdd = 40;   // 노출된 밀수품 개당
        public bool voidOnExposedContraband;    // 광신도
        public int suspicionMulPercent = 100;   // 악마 150
        public int rewindAdd;                   // 악마 10
        public bool fullRepay;                  // 마지막 액트

        [Header("거래")]
        public RoundDef[] rounds;               // 액트마다 4개

        public BossDef ToDef()
        {
            return new BossDef
            {
                id = id, displayName = displayName,
                toleranceDeg = toleranceDeg, collapseDeg = collapseDeg,
                judgeMode = judgeMode, stampWindowStartStep = stampWindowStartStep,
                lv1ConsecutiveRounds = lv1ConsecutiveRounds, lv1SuspicionAdd = lv1SuspicionAdd,
                lv2UsesInAct = lv2UsesInAct, counter = counter,
                breakAdd = breakAdd, traceKnockAdd = traceKnockAdd, traceKnockAt = traceKnockAt,
                traceUncoverAt = traceUncoverAt, traceVoidAt = traceVoidAt,
                failAdd = failAdd, exposedAddPerItem = exposedAddPerItem, forfeitAdd = forfeitAdd, throwAdd = throwAdd,
                env = env, noExposure = noExposure, forgeryTapAdd = forgeryTapAdd, collapseAdd = collapseAdd,
                swingLimitDeg = swingLimitDeg, swingAdd = swingAdd, exposedForgeryAdd = exposedForgeryAdd,
                suspicionMulPercent = suspicionMulPercent, rewindAdd = rewindAdd, fullRepay = fullRepay,
                exposedContrabandAdd = exposedContrabandAdd, voidOnExposedContraband = voidOnExposedContraband,
                rounds = rounds
            };
        }

        public void FromDef(BossDef d)
        {
            id = d.id; displayName = d.displayName;
            toleranceDeg = d.toleranceDeg; collapseDeg = d.collapseDeg;
            judgeMode = d.judgeMode; stampWindowStartStep = d.stampWindowStartStep;
            lv1ConsecutiveRounds = d.lv1ConsecutiveRounds; lv1SuspicionAdd = d.lv1SuspicionAdd;
            lv2UsesInAct = d.lv2UsesInAct; counter = d.counter;
            breakAdd = d.breakAdd; traceKnockAdd = d.traceKnockAdd; traceKnockAt = d.traceKnockAt;
            traceUncoverAt = d.traceUncoverAt; traceVoidAt = d.traceVoidAt;
            failAdd = d.failAdd; exposedAddPerItem = d.exposedAddPerItem; forfeitAdd = d.forfeitAdd; throwAdd = d.throwAdd;
            env = d.env; noExposure = d.noExposure; forgeryTapAdd = d.forgeryTapAdd; collapseAdd = d.collapseAdd;
            swingLimitDeg = d.swingLimitDeg; swingAdd = d.swingAdd; exposedForgeryAdd = d.exposedForgeryAdd;
            suspicionMulPercent = d.suspicionMulPercent; rewindAdd = d.rewindAdd; fullRepay = d.fullRepay;
            exposedContrabandAdd = d.exposedContrabandAdd; voidOnExposedContraband = d.voidOnExposedContraband;
            rounds = d.rounds;
        }
    }
}
