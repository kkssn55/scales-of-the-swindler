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
        public int lv1SuspicionAdd = 15;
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
        public int forfeitAdd = 10;

        [Header("거래")]
        public RoundDef[] rounds;               // 액트1: 4개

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
                failAdd = failAdd, exposedAddPerItem = exposedAddPerItem, forfeitAdd = forfeitAdd,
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
            failAdd = d.failAdd; exposedAddPerItem = d.exposedAddPerItem; forfeitAdd = d.forfeitAdd;
            rounds = d.rounds;
        }
    }
}
