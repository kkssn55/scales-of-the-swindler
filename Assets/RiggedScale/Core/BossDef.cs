using System;

namespace RiggedScale.Core
{
    [Serializable]
    public struct BossWeight
    {
        public float massKg;
        public Cell2 cell;                      // x: 열 0~2 (A~C), y: 행 0~2

        public BossWeight(float massKg, int col, int row)
        {
            this.massKg = massKg;
            cell = new Cell2(col, row);
        }
    }

    [Serializable]
    public struct RoundDef
    {
        public int requiredBars;
        public int payoutPerBarG;               // 110
        public BossWeight[] weights;
        public float placementTimeLimitSec;     // 0이면 무제한
        public MaintenanceEvent eventAfter;
    }

    [Serializable]
    public struct CounterDef
    {
        public CounterKind kind;                // 고리대금업자: HeatLamp
        public ItemTag triggerTag;              // IceHeat
        public float meltRateMul;               // 3.0
    }

    /// <summary>보스 정적 정의. 명세 4.4 BossDataSO와 같은 필드.</summary>
    [Serializable]
    public sealed class BossDef
    {
        // 식별
        public string id;                       // moneylender
        public string displayName;

        // 판정
        public float toleranceDeg = 3f;
        public float collapseDeg = 10f;
        public JudgeMode judgeMode = JudgeMode.StampWindow;
        public int stampWindowStartStep = 250;  // 2.5초

        // 학습
        public int lv1ConsecutiveRounds = 2;
        public int lv1SuspicionAdd = 15;
        public int lv2UsesInAct = 3;
        public CounterDef counter;

        // 의심 (%p)
        public int breakAdd = 40;
        public int traceKnockAdd = 25;
        public int traceKnockAt = 2;
        public int traceUncoverAt = 4;
        public int traceVoidAt = 5;
        public int failAdd = 20;
        public int exposedAddPerItem = 20;
        public int forfeitAdd = 10;

        // 거래
        public RoundDef[] rounds;               // 액트1: 4개
    }

    /// <summary>런타임 전용 보스 기억.</summary>
    [Serializable]
    public sealed class BossMemory
    {
        public int[] usesInAct = new int[5];    // 태그 비트 순서대로 액트 내 사용 횟수
        public ItemTag lastRoundTags;           // Lv.1의 2연속 판정용
        public bool counterActive;              // Lv.2 카운터가 켜졌는가

        public static int BitIndex(ItemTag single)
        {
            int v = (int)single;
            int i = 0;
            while (v > 1) { v >>= 1; i++; }
            return i;
        }
    }

    /// <summary>런 규칙 (명세 4.4 끝의 RunRulesSO). 2단계에서 저주와 액트 구조가 정해지면 필드를 더한다.</summary>
    [Serializable]
    public sealed class RunRules
    {
        public int startDebtG = 1000;
        public int compoundPercent = 35;        // 액트당 복리
        public int mandatoryPercent = 25;       // 의무 상환
        public int cashPerSlotG = 500;          // 현금 500G당 1칸, 1 kg
        public int bagSlots = 9;
        public float bagMaxKg = 15f;
        public int rewindsPerRound = 1;
        public int fenceDiscountPercent = 50;

        public int startCashG = 300;
        public string[] startItemIds = { "fake_gold", "fake_gold", "lead", "lead", "cloth", "ice" };

        // 상태별 시간 (초)
        public float dealIntroSec = 2.5f;
        public float dealIntroSkipAfterSec = 0.5f;
        public float inspectionSec = 0.8f;
        public float collapseShowSec = 1.5f;
        public float rewindWindowSec = 2.0f;
        public float resultAutoSec = 3.0f;
        public float maintenanceSec = 60f;
        public float shakyHandLimitSec = 5f;    // [떨리는 손] 디버그 토글
        public float rustyAxisInertiaMul = 1.5f; // [녹슨 축] 디버그 토글
    }
}
