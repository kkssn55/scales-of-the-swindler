using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>소품 정적 정의 (명세 4.2). 런타임 값은 쓰지 않는다. 게임 로직은 ToDef()가 만든 ItemDef를 읽는다.</summary>
    [CreateAssetMenu(menuName = "RiggedScale/Item")]
    public sealed class ItemDataSO : ScriptableObject
    {
        [Header("식별")]
        public string id;                          // fake_gold, ice, magnet, rat, lead, cloth
        public string displayName;
        public Sprite bagIcon;
        public GameObject panPrefab;

        [Header("부피")]
        public int bagSlots = 1;
        public Vector2Int panSize = Vector2Int.one;    // 금괴 (1,2)
        public bool allowLayer2;                       // 금괴만 true
        public bool supportsLayer2;                    // 위에 금괴를 받칠 수 있는가. 금괴만 true
        public bool countsAsBar;                       // 요구 수량에 포함
        public bool exposedIfUncovered;                // 납, 얼음, 자석, 쥐 true
        public Vector2Int coverSize;                   // 천 (2,2), 나머지 (0,0)

        [Header("무게")]
        public float massKg;
        public float declaredMassKg;                   // 금괴 1.0
        public bool massCountsOnScale = true;          // 천 false

        [Header("내구도와 가격")]
        public ItemCategory category;
        public int maxDurability = 3;
        public int priceG;
        [Range(0f, 1f)] public float repairCostRate = 0.4f;

        [Header("태그")]
        public ItemTag tags;
        public ItemTag tagsWhenFilled;                 // 금괴 틀: Hollow

        [Header("물리 곡선 (0~3초)")]
        public PhysicsCurve curve;
        public AnimationCurve massMultiplier = AnimationCurve.Constant(0f, 3f, 1f);   // 얼음: (0, 1) → (3, 0.82)
        public float extraForceN;                      // 자석 3.9
        public float forceGainPerDeg = -1f / 30f;      // F = F0 × (1 + gain × θ°)
        public Vector2 forceGainClamp = new Vector2(0.5f, 1.5f);
        public float walkIntervalSec;                  // 쥐 1.0
        public float walkLerpSec = 0.25f;

        [Header("폭주 (내구도 1)")]
        public bool hasRampage;
        public AnimationCurve rampageMassMultiplier;   // 얼음: (0, 1) → (2, 0)
        [Range(0f, 1f)] public float rampageFlipChance;    // 자석 0.3
        public float rampageWalkIntervalSec;           // 쥐 0.5

        [Header("합성")]
        public bool isShell;                           // 금괴 틀
        public bool canBeCore;                         // 납, 얼음, 자석

        [Header("2단계 (명세 1.1). 뜻은 ItemDef의 같은 이름 필드에 적혀 있다")]
        public ItemKind kind;
        public bool contraband;
        public int firstAct = 1;
        public bool sold = true;
        public bool placeable = true;
        public int barCount;
        public int coreSlots;
        public bool tall;
        public bool canHollow;
        public bool absorbable;
        public bool meltsFromHeat;
        public float hangY = -0.25f;
        public float rampageHangY = -0.08f;
        public bool hasTimer;
        public bool hasTimer2;
        public float timerDefault;
        public float timer2Default;
        public float timerMin = 0.5f;
        public float timerMax = 2.5f;
        public float rampageTimerShift;
        public float impulseNms;
        public float acidRatePerSec;
        public float acidAuraRatePerSec;
        public float rampageForceN;
        public float absorbFactor = 1f;
        public float rampageAbsorbFactor = 0.5f;
        public int smokeRadius;
        public float rampageRevealSec;
        public float rampageChance;
        public int rampageTraceAdd;
        public float jumpAtSec;
        public int jumpCells;
        public int cashValueG;                     // 압축 금괴: 현금으로 풀 때의 값
        public bool noWear;                        // 닳지 않는다

        public ItemDef ToDef()
        {
            return new ItemDef
            {
                id = id, displayName = displayName,
                bagSlots = bagSlots,
                panSize = new Cell2(panSize.x, panSize.y),
                allowLayer2 = allowLayer2, supportsLayer2 = supportsLayer2,
                countsAsBar = countsAsBar, exposedIfUncovered = exposedIfUncovered,
                coverSize = new Cell2(coverSize.x, coverSize.y),
                massKg = massKg, declaredMassKg = declaredMassKg, massCountsOnScale = massCountsOnScale,
                category = category, maxDurability = maxDurability, priceG = priceG, repairCostRate = repairCostRate,
                tags = tags, tagsWhenFilled = tagsWhenFilled,
                curve = curve,
                massMultiplier = Sample(massMultiplier, 1f),
                extraForceN = extraForceN, forceGainPerDeg = forceGainPerDeg,
                forceGainMin = forceGainClamp.x, forceGainMax = forceGainClamp.y,
                walkIntervalSec = walkIntervalSec, walkLerpSec = walkLerpSec,
                hasRampage = hasRampage,
                rampageMassMultiplier = rampageMassMultiplier != null && rampageMassMultiplier.length > 0
                    ? Sample(rampageMassMultiplier, 1f) : null,
                rampageFlipChance = rampageFlipChance, rampageWalkIntervalSec = rampageWalkIntervalSec,
                isShell = isShell, canBeCore = canBeCore,
                kind = kind, contraband = contraband, firstAct = firstAct, sold = sold, placeable = placeable,
                barCount = barCount, coreSlots = coreSlots, tall = tall, canHollow = canHollow, absorbable = absorbable,
                meltsFromHeat = meltsFromHeat, hangY = hangY, rampageHangY = rampageHangY, hasTimer = hasTimer, hasTimer2 = hasTimer2,
                timerDefault = timerDefault, timer2Default = timer2Default, timerMin = timerMin, timerMax = timerMax, rampageTimerShift = rampageTimerShift,
                impulseNms = impulseNms, acidRatePerSec = acidRatePerSec, acidAuraRatePerSec = acidAuraRatePerSec, rampageForceN = rampageForceN, absorbFactor = absorbFactor,
                rampageAbsorbFactor = rampageAbsorbFactor, smokeRadius = smokeRadius, rampageRevealSec = rampageRevealSec, rampageChance = rampageChance, rampageTraceAdd = rampageTraceAdd,
                jumpAtSec = jumpAtSec, jumpCells = jumpCells, cashValueG = cashValueG, noWear = noWear
            };
        }

        /// <summary>코드에 적힌 기본값(PrototypeContent)을 에셋으로 옮길 때 쓴다.</summary>
        public void FromDef(ItemDef d)
        {
            id = d.id; displayName = d.displayName;
            bagSlots = d.bagSlots;
            panSize = new Vector2Int(d.panSize.x, d.panSize.y);
            allowLayer2 = d.allowLayer2; supportsLayer2 = d.supportsLayer2;
            countsAsBar = d.countsAsBar; exposedIfUncovered = d.exposedIfUncovered;
            coverSize = new Vector2Int(d.coverSize.x, d.coverSize.y);
            massKg = d.massKg; declaredMassKg = d.declaredMassKg; massCountsOnScale = d.massCountsOnScale;
            category = d.category; maxDurability = d.maxDurability; priceG = d.priceG; repairCostRate = d.repairCostRate;
            tags = d.tags; tagsWhenFilled = d.tagsWhenFilled;
            curve = d.curve;
            massMultiplier = ToAnimationCurve(d.massMultiplier);
            extraForceN = d.extraForceN; forceGainPerDeg = d.forceGainPerDeg;
            forceGainClamp = new Vector2(d.forceGainMin, d.forceGainMax);
            walkIntervalSec = d.walkIntervalSec; walkLerpSec = d.walkLerpSec;
            hasRampage = d.hasRampage;
            rampageMassMultiplier = d.rampageMassMultiplier != null ? ToAnimationCurve(d.rampageMassMultiplier) : new AnimationCurve();
            rampageFlipChance = d.rampageFlipChance; rampageWalkIntervalSec = d.rampageWalkIntervalSec;
            isShell = d.isShell; canBeCore = d.canBeCore;
            kind = d.kind; contraband = d.contraband; firstAct = d.firstAct; sold = d.sold; placeable = d.placeable;
            barCount = d.barCount; coreSlots = d.coreSlots; tall = d.tall; canHollow = d.canHollow; absorbable = d.absorbable;
            meltsFromHeat = d.meltsFromHeat; hangY = d.hangY; rampageHangY = d.rampageHangY; hasTimer = d.hasTimer; hasTimer2 = d.hasTimer2;
            timerDefault = d.timerDefault; timer2Default = d.timer2Default; timerMin = d.timerMin; timerMax = d.timerMax; rampageTimerShift = d.rampageTimerShift;
            impulseNms = d.impulseNms; acidRatePerSec = d.acidRatePerSec; acidAuraRatePerSec = d.acidAuraRatePerSec; rampageForceN = d.rampageForceN; absorbFactor = d.absorbFactor;
            rampageAbsorbFactor = d.rampageAbsorbFactor; smokeRadius = d.smokeRadius; rampageRevealSec = d.rampageRevealSec; rampageChance = d.rampageChance; rampageTraceAdd = d.rampageTraceAdd;
            jumpAtSec = d.jumpAtSec; jumpCells = d.jumpCells; cashValueG = d.cashValueG; noWear = d.noWear;
        }

        // AnimationCurve를 0.05초 간격으로 표본화해 구간 선형 곡선으로 바꾼다
        static Curve Sample(AnimationCurve source, float fallback)
        {
            if (source == null || source.length == 0) return Curve.Constant(fallback);
            const int n = 61;
            var times = new float[n];
            var values = new float[n];
            for (int i = 0; i < n; i++)
            {
                times[i] = i * 0.05f;
                values[i] = source.Evaluate(times[i]);
            }
            return new Curve(times, values);
        }

        static AnimationCurve ToAnimationCurve(Curve c)
        {
            int n = c.times.Length;
            if (n == 1) return AnimationCurve.Constant(0f, 3f, c.values[0]);
            var keys = new Keyframe[n];
            for (int i = 0; i < n; i++)
            {
                float inSlope = i > 0 ? (c.values[i] - c.values[i - 1]) / (c.times[i] - c.times[i - 1]) : 0f;
                float outSlope = i < n - 1 ? (c.values[i + 1] - c.values[i]) / (c.times[i + 1] - c.times[i]) : 0f;
                if (i == 0) inSlope = outSlope;
                if (i == n - 1) outSlope = inSlope;
                keys[i] = new Keyframe(c.times[i], c.values[i], inSlope, outSlope);
            }
            return new AnimationCurve(keys);
        }
    }
}
