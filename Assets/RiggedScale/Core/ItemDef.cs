using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 소품 정적 정의. 명세 4.2 ItemDataSO와 같은 필드를 엔진 참조 없이 담는다.
    /// Unity에서는 ItemDataSO.ToDef()가 이 객체를 만든다.
    /// </summary>
    [Serializable]
    public sealed class ItemDef
    {
        // 식별
        public string id;                          // fake_gold, ice, magnet, rat, lead, cloth
        public string displayName;

        // 부피
        public int bagSlots = 1;
        public Cell2 panSize = new Cell2(1, 1);    // 금괴 (1,2): 열 1칸, 행 2칸
        public bool allowLayer2;                   // 금괴만 true
        public bool supportsLayer2;                // 위에 금괴를 받칠 수 있는가. 금괴만 true
        public bool countsAsBar;                   // 요구 수량에 포함
        public bool exposedIfUncovered;            // 납, 얼음, 자석, 쥐 true
        public Cell2 coverSize;                    // 천 (2,2), 나머지 (0,0)

        // 무게
        public float massKg;
        public float declaredMassKg;               // 금괴 1.0
        public bool massCountsOnScale = true;      // 천 false

        // 내구도와 가격
        public ItemCategory category;
        public int maxDurability = 3;
        public int priceG;
        public float repairCostRate = 0.4f;

        // 태그
        public ItemTag tags;
        public ItemTag tagsWhenFilled;             // 금괴 틀: Hollow

        // 물리 곡선 (0~3초)
        public PhysicsCurve curve;
        public Curve massMultiplier = Curve.Constant(1f);     // 얼음: (0, 1) → (3, 0.82)
        public float extraForceN;                  // 자석 3.9
        public float forceGainPerDeg = -1f / 30f;  // F = F0 × (1 + gain × θ°)
        public float forceGainMin = 0.5f;
        public float forceGainMax = 1.5f;
        public float walkIntervalSec;              // 쥐 1.0
        public float walkLerpSec = 0.25f;

        // 폭주 (내구도 1)
        public bool hasRampage;
        public Curve rampageMassMultiplier;        // 얼음: (0, 1) → (2, 0)
        public float rampageFlipChance;            // 자석 0.3
        public float rampageWalkIntervalSec;       // 쥐 0.5

        // 합성
        public bool isShell;                       // 금괴 틀
        public bool canBeCore;                     // 납, 얼음, 자석

        // ───── 2단계 (명세 1.1~1.3). 1단계 소품은 전부 기본값이다 ─────
        public ItemKind kind;
        public bool contraband;                    // 밀수품: 장물아비에서만, 수리 불가, 노출 +40
        public int firstAct = 1;                   // 밀수품이 처음 나오는 액트
        public bool sold = true;                   // 상점에 나오는가. C4는 3회차 액트 5에서만 풀린다
        public int cashValueG;                     // 압축 금괴 1000: 돈으로 풀 때의 값
        public bool noWear;                        // 저울에 올려도 내구도가 줄지 않는다 (압축 금괴)
        public bool placeable = true;              // 드릴, 광택제는 접시에 올릴 수 없다
        public int barCount;                       // 요구 수량으로 세는 개수. 0이면 countsAsBar를 따른다 (대형 틀 2)
        public int coreSlots;                      // 속칸 수. 0이면 isShell을 따른다 (대형 틀 2)
        public bool tall;                          // 2층 높이까지 차지하고 위에 적층할 수 없다 (대형 틀)
        public bool canHollow;                     // 드릴로 속을 팔 수 있다
        public bool absorbable;                    // 녹은 무게가 스펀지에 흡수된다 (얼음. 드라이아이스는 아니다)
        public bool meltsFromHeat;                 // 손실 속도 배율과 인접 효과, 화약의 대상 (얼음류)
        public float hangY = -0.25f;               // 밑걸이 추의 무게중심 높이 (m)
        public float rampageHangY = -0.08f;        // 고리가 풀렸을 때

        // 시각 설정 (0.5초 단위). 화약 T, 전자석 T_on과 T_off
        public bool hasTimer;
        public bool hasTimer2;
        public float timerDefault;
        public float timer2Default;
        public float timerMin = 0.5f;
        public float timerMax = 2.5f;
        public float rampageTimerShift;            // 화약 ±0.5 (반반), 전자석 +0.5

        public float impulseNms;                   // 화약 0.25 (팔 길이 0.30 기준), 두꺼비 착지 0.05
        public float acidRatePerSec;               // 염산: 틀 속 0.15, 폭주는 2배
        public float acidAuraRatePerSec;           // 염산: 틀 밖에서 인접 소품 0.05
        public float rampageForceN;                // 쇠 받침 폭주 1.9
        public float absorbFactor = 1f;            // 스펀지 1, 폭주 0.5
        public float rampageAbsorbFactor = 0.5f;
        public int smokeRadius;                    // 연막 향 1: 자신과 주변 8칸
        public float rampageRevealSec;             // 유령 추, 연막 향 폭주: 1.5초에 드러난다
        public float rampageChance;                // 유령 추 0.3
        public int rampageTraceAdd;                // 달팽이, 초중량 납탄: 이 거래의 흔적 합 +1
        public float jumpAtSec;                    // 두꺼비 1.5
        public int jumpCells;                      // 두꺼비 2

        public bool IsCover { get { return coverSize.x > 0 && coverSize.y > 0; } }
        public int Bars { get { return barCount > 0 ? barCount : (countsAsBar ? 1 : 0); } }
        public int CoreSlots { get { return coreSlots > 0 ? coreSlots : (isShell ? 1 : 0); } }
        public bool IsMagnet { get { return curve == PhysicsCurve.ExtraForce; } }

        /// <summary>가로·세로로 돌려 놓을 수 있는가 (금괴, 대형 틀, 뱀).</summary>
        public bool CanRotate { get { return !IsCover && panSize.x != panSize.y; } }

        /// <summary>놓을 때 방향을 고르는 생물인가 (쥐, 게, 달팽이, 두꺼비, 뱀).</summary>
        public bool HasDirection
        {
            get
            {
                return curve == PhysicsCurve.GridWalk || kind == ItemKind.Snail || kind == ItemKind.Toad || kind == ItemKind.Snake;
            }
        }
    }
}
