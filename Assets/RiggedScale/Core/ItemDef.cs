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

        public bool IsCover { get { return coverSize.x > 0 && coverSize.y > 0; } }
    }
}
