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
        public bool intelAfter;                 // 2단계: 장물아비와 겹쳐서 첩보도 뜨는 자리 (R6, R12, R18)
    }

    /// <summary>Lv.2 물리 카운터 (2단계 명세 2.4). 종류마다 쓰는 필드만 채운다.</summary>
    [Serializable]
    public struct CounterDef
    {
        public CounterKind kind;                // 고리대금업자: HeatLamp
        public ItemTag triggerTag;              // IceHeat. 봉인은 태그가 없다
        public float meltRateMul;               // 백열등 3.0, 성화 1.5
        public float magnetForceMul;            // 나무판 0.4
        public float boardMassKg;               // 나무판 0.40
        public float probeMassKg;               // 청진기 0.10
        public int probeFromStep;               // 100
        public int probeToStep;                 // 200
        public int probeDetectAdd;              // 탐지 1개당 의심 +20
        public int coverBurnStep;               // 성화 150
        public int sealCount;                   // 봉인: 액트 시작 때 2종
        public int sealMax;                     // 봉인: 액트 안에서 3회 쓴 태그까지 더해 최대 3종

        public static CounterDef HeatLamp()
        {
            return new CounterDef { kind = CounterKind.HeatLamp, triggerTag = ItemTag.IceHeat, meltRateMul = 3f };
        }

        public static CounterDef Stethoscope()
        {
            return new CounterDef
            {
                kind = CounterKind.Stethoscope, triggerTag = ItemTag.Hollow,
                probeMassKg = 0.10f, probeFromStep = 100, probeToStep = 200, probeDetectAdd = 20
            };
        }

        public static CounterDef WoodPlank()
        {
            return new CounterDef { kind = CounterKind.WoodPlank, triggerTag = ItemTag.Magnetic, magnetForceMul = 0.4f, boardMassKg = 0.40f };
        }

        public static CounterDef HolyFire()
        {
            return new CounterDef { kind = CounterKind.HolyFire, triggerTag = ItemTag.Conceal, coverBurnStep = 150, meltRateMul = 1.5f };
        }

        public static CounterDef Seal()
        {
            return new CounterDef { kind = CounterKind.SealTopTwoTags, triggerTag = ItemTag.None, sealCount = 2, sealMax = 3 };
        }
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
        public int lv1SuspicionAdd = 5;         // 명세 15에서 낮췄다. 악마만 더 높다 (docs/03-balance.md)
        public int lv2UsesInAct = 3;
        public CounterDef counter;

        // 의심 (%p)
        public int breakAdd = 40;
        public int traceKnockAdd = 25;
        public int traceKnockAt = 2;
        public int traceUncoverAt = 4;
        public int traceVoidAt = 5;
        public int failAdd = 20;                // 얕보임에 따라 늘고 준다 (RunRules.slipFailPercent)
        public int exposedAddPerItem = 20;
        public int forfeitAdd = 5;              // 명세 10에서 낮췄다
        public int throwAdd;                    // 도굴꾼의 투척 1회에 붙는 의심. 0이면 런 규칙의 기본값 (맹인 감정사 20)

        // 2단계: 환경과 보스 고유 의심 조건 (명세 2.1). 0이나 false면 쓰지 않는다
        public EnvKind env;
        public bool noExposure;                 // 맹인 감정사: 노출 판정이 없다
        public int forgeryTapAdd;               // 맹인 감정사: 1.2초에 두드린 위조품마다 +5
        public int collapseAdd;                 // 맹인 감정사: 붕괴는 실패의 의심(failAdd) 대신 +30
        public float swingLimitDeg;             // 밀수선장: 3초 중 한 번이라도 6°를 넘으면
        public int swingAdd;                    // 성사여도 +10
        public int exposedForgeryAdd;            // 광신도: 노출된 위조품은 개당 +40
        public int exposedContrabandAdd = 40;   // 노출된 밀수품은 개당 +40 (2단계 명세 1.2)
        public bool voidOnExposedContraband;    // 광신도: 밀수품이 노출되면 그 자리에서 파기
        public int suspicionMulPercent = 100;   // 악마: 모든 의심 증가량 1.5배 (올림)
        public int rewindAdd;                   // 악마: 되감기를 쓰면 +10
        public bool fullRepay;                  // 마지막 액트: 정산에서 빚 전액을 갚아야 한다

        // 거래
        public RoundDef[] rounds;               // 액트마다 4개
    }

    /// <summary>런타임 전용 보스 기억.</summary>
    [Serializable]
    public sealed class BossMemory
    {
        public int[] usesInAct = new int[5];    // 태그 비트 순서대로 액트 내 사용 횟수
        public ItemTag lastRoundTags;           // Lv.1의 2연속 판정용
        public bool counterActive;              // Lv.2 카운터가 켜졌는가
        public ItemTag inspectTags;             // 검사 강화: 카운터 대상이 아닌데 액트 안에서 3회 쓴 태그
        public ItemTag sealedTags;              // 악마가 봉인한 태그
        public ItemTag freedTags;               // 돈을 주고 뜯은 봉인. 판이 끝날 때까지 다시 봉인되지 않는다

        // 런 전체 기록 (악마의 봉인이 읽는다). 액트가 바뀌어도 지우지 않는다
        public int[] dealsInRun = new int[5];   // 태그를 저울에 올린 거래 수
        public int[] lastDealInRun = new int[5];// 마지막으로 쓴 거래 번호 (1부터). 동률이면 최근 쪽

        public void ResetAct()
        {
            for (int i = 0; i < usesInAct.Length; i++) usesInAct[i] = 0;
            lastRoundTags = ItemTag.None;
            counterActive = false;
            inspectTags = ItemTag.None;
        }

        public void ResetRun()
        {
            ResetAct();
            sealedTags = freedTags = ItemTag.None;
            for (int i = 0; i < dealsInRun.Length; i++) { dealsInRun[i] = 0; lastDealInRun[i] = 0; }
        }

        public static int CountTags(ItemTag tags)
        {
            int v = (int)tags, n = 0;
            while (v != 0) { n += v & 1; v >>= 1; }
            return n;
        }

        /// <summary>
        /// 악마의 시작 봉인: 지금까지 저울에 올린 거래 수가 가장 많은 태그부터 count종.
        /// 동률이면 최근에 쓴 쪽. 한 번도 안 쓴 태그는 봉인하지 않는다.
        /// </summary>
        public ItemTag TopTags(int count)
        {
            ItemTag picked = ItemTag.None;
            for (int k = 0; k < count; k++)
            {
                int best = -1;
                for (int bit = 0; bit < dealsInRun.Length; bit++)
                {
                    if (dealsInRun[bit] <= 0 || (picked & (ItemTag)(1 << bit)) != ItemTag.None) continue;
                    if (best < 0 || dealsInRun[bit] > dealsInRun[best]
                        || (dealsInRun[bit] == dealsInRun[best] && lastDealInRun[bit] > lastDealInRun[best]))
                        best = bit;
                }
                if (best < 0) break;
                picked |= (ItemTag)(1 << best);
            }
            return picked & ~freedTags;
        }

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
        public float dealIntroNextSec;          // 막의 첫 거래가 아닌 소개. 0이면 dealIntroSec과 같다
        public float dealIntroSkipAfterSec = 0.5f;
        public float inspectionSec = 0.8f;
        public float collapseShowSec = 1.5f;
        public float rewindWindowSec = 2.0f;
        public float resultAutoSec = 3.0f;
        public float maintenanceSec = 60f;
        public float shakyHandLimitSec = 5f;    // [떨리는 손]
        public float rustyAxisInertiaMul = 1.5f; // [녹슨 축]

        // 2단계: 액트 사이
        public bool halveSuspicionBetweenActs = true;   // 액트가 바뀌면 의심 절반 (내림)
        public int overdueRunOverAt = 3;        // 의무 상환을 3번 못 내면 런 종료. 1번째 [녹슨 축], 2번째 [떨리는 손]

        // 2단계: 정비 사건 (명세 3.4)
        public int fenceSlotCount = 6;          // 장물아비 진열 칸
        public int fenceDiscountSlots = 3;      // 그중 반값인 칸
        public int[] fenceContrabandPercent = { 0, 30, 40, 50, 60 };   // 액트별 밀수품 칸 확률
        public int intelPricePerActG = 60;      // 첩보: 60G × 액트 번호
        public bool cashCompression = true;     // 각 액트의 두 번째 거래 뒤 현금 압축
        public int searchNoticePercent = 40;    // 첩보 상인이 온 정비에서 수색 예고가 걸릴 확률 (1회차)
        public int stashFromAct = 2;            // 이 막의 정비부터 현금을 빼돌릴 수 있다
        public int stashUnitG = 500, stashPoints = 10;  // 한 번에 한 자루, 자루마다 점수
        public int unsealPriceG = 200;          // 악마의 봉인 하나를 뜯는 값

        // 얕보임과 외상 (RunController.Mercy)
        public int slipFreeDeals = 1;           // 판의 첫 거래 몇 개는 들켜도 세지 않는가. R1은 거래값이 가장 적어서, 세면 일부러 지는 것이 투자가 된다
        public int slipsBefore = 1;             // 이만큼 들킨 다음부터 얕본다. 첫 번부터 깎아 주면 잘하는 사람이 거래 하나를 일부러 지는 편이 낫다
        // 얕보임 0, 1, 2, …에서 의심이 오르는 비율(%). 한 번 더 들킬 때마다 들킨 의심도 아는 수의 의심도 반쯤이 된다 (docs/03-balance.md)
        public int[] slipFailPercent = { 120, 60, 28, 13, 6, 3 };       // 들켰을 때. 얕보지 않는 손님이 들키면 더 의심한다
        public int[] slipTrickPercent = { 100, 56, 34, 20, 12, 7 };     // 아는 수: 같은 수를 이어 쓴 것, 흔적을 두드린 것
        public int richPercent = 200;           // 가진 돈이 이자 붙은 빚의 몇 %를 넘으면 얕보지 않는가
        public int tabPercent = 80;             // 외상의 한도: 다음 거래값의 몇 %. 0이면 외상이 없다
        public float searchTidySec = 15f;       // 수색 전 정리 시간
        public float searchResultSec = 4f;      // 수색 결과를 보여 주는 시간
        public int searchContrabandScore = 2;   // 밀수품 1개당 점수
        public int searchCashSlots = 4;         // 현금이 이 칸 수 이상이면 +1
        public int searchPassRelief = 20;       // 0점: 의심 −20
        public int searchFailAdd = 25;          // 1점 이상: 압수와 의심 +25

        // 2단계: 다회차 (명세 2.6, 3.1, 3.3, 4.2)
        public int searchNoticePercentLater = 25;   // 2회차부터의 수색 예고 확률 (감찰관이 없는 자리)
        public int[] inspectorActs = { 2, 4 };      // 2회차부터 이 액트들의 정산 직후에 감찰관이 온다
        public int c4FenceRoundIndex = 1;           // 3회차 액트 5: 이 거래(0부터, R18) 뒤 장물아비에 C4가 확정으로 나온다
        public int endingLeadShots = 2;             // 기폭에 필요한 초중량 납탄 수
        public float endingBlastSec = 1f;           // 진엔딩: C4 기폭
        public float endingRetreatSec = 2f;         // 악마의 손이 물러난다
        public float endingCardSec = 4f;            // 엔딩 카드
        public bool demo;
        [NonSerialized] public bool openInspection; // Normal campaign in the offline and contest players.

        /// <summary>
        /// 게임이 쓰는 빠른 박자: 막의 첫 거래만 보스가 천천히 등장하고, 나머지 소개와 판정 뒤의 기다림은 줄인다.
        /// 거래 하나에 가만히 기다리는 시간이 7.5초에서 4.2초로 준다. 되감기를 고민하는 2초와 검사 0.8초, 3초는 그대로다.
        /// </summary>
        public RunRules Quicken()
        {
            dealIntroSec = 2.0f;
            dealIntroNextSec = 1.3f;
            collapseShowSec = 1.0f;
            resultAutoSec = 1.9f;
            return this;
        }

        // 2단계: 직군 (명세 3.2)
        public int watchSteps = 150;                // 시계공: 카운트다운 1.5초
        public int watchStampStartStep = 100;       // 도장 구간 스텝 100~149
        public float watchToleranceDeg = 1.2f;      // 허용 ±1.2°
        public float watchTimerUnitSec = 0.1f;      // 시각 설정 단위
        public int throwSuspicionAdd = 10;          // 도굴꾼: 투척 1회의 의심
        public float throwSpeedMps = 1.5f;          // 착지 속도
        public float throwTimeUnitSec = 0.5f;       // 던지는 시각의 단위
        public float throwTimeMaxSec = 2.5f;
        public float burnSec = 2f;                  // 방화범: 다 타는 시간
        public float burnCoverSec = 1.5f;           // 옆의 천·융단이 타는 시각
    }
}
