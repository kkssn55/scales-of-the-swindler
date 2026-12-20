using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>
    /// 2단계 소품 24종 (2단계 명세 1.1). 1단계 6종과 합치면 30종이다.
    /// 태그별 4종씩 20종과 무태그 4종. 밀수품은 화약, 군용 자석, 염산, 유령 추, C4, 초중량 납탄.
    /// </summary>
    public static class Stage2Items
    {
        public const string DryIce = "dry_ice";
        public const string HotIron = "hot_iron";
        public const string Coolant = "coolant";
        public const string Gunpowder = "gunpowder";
        public const string IronPlate = "iron_plate";
        public const string Electromagnet = "electromagnet";
        public const string RepelMagnet = "repel_magnet";
        public const string MilitaryMagnet = "military_magnet";
        public const string Crab = "crab";
        public const string Snail = "snail";
        public const string Toad = "toad";
        public const string Snake = "snake";
        public const string BigGold = "big_gold";
        public const string HollowWeight = "hollow_weight";
        public const string Drill = "drill";
        public const string Acid = "acid";
        public const string Rug = "rug";
        public const string Smoke = "smoke";
        public const string Polish = "polish";
        public const string Ghost = "ghost";
        public const string Sponge = "sponge";
        public const string UnderWeight = "under_weight";
        public const string C4 = "c4";
        public const string LeadShot = "lead_shot";

        /// <summary>1단계 6종 + 2단계 24종.</summary>
        public static ItemDef[] All()
        {
            var list = new List<ItemDef>(PrototypeContent.Items());
            list.AddRange(New());
            return list.ToArray();
        }

        public static ItemDef[] New()
        {
            return new[]
            {
                // ───── [얼음/열] ─────
                new ItemDef
                {
                    id = DryIce, displayName = "드라이아이스",
                    exposedIfUncovered = true, massKg = 0.50f,
                    category = ItemCategory.Chemical, maxDurability = 2, priceG = 40,
                    tags = ItemTag.IceHeat,
                    curve = PhysicsCurve.MassOverTime,
                    massMultiplier = Curve.Linear(0f, 1f, 3f, 0.64f),           // m(t) = 0.50 × (1 − 0.12t)
                    hasRampage = true,
                    rampageMassMultiplier = Curve.Linear(0f, 1f, 1f, 0f),       // 1초에 전부 승화
                    canBeCore = true, meltsFromHeat = true                      // 물이 남지 않아 스펀지가 못 받는다
                },
                new ItemDef
                {
                    id = HotIron, displayName = "달군 쇳덩이", kind = ItemKind.HotIron,
                    exposedIfUncovered = true, massKg = 0.80f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 70,
                    tags = ItemTag.IceHeat,
                    hasRampage = true, rampageRevealSec = 1.5f,                 // 인접한 천·융단이 1.5초에 탄다
                    canBeCore = true, canHollow = true
                },
                new ItemDef
                {
                    id = Coolant, displayName = "냉각 스프레이", kind = ItemKind.Coolant,
                    exposedIfUncovered = true, massKg = 0.15f,
                    category = ItemCategory.Chemical, maxDurability = 2, priceG = 55,
                    tags = ItemTag.IceHeat,
                    hasRampage = true,                                          // 인접한 생물이 얼어붙는다
                    canBeCore = true
                },
                new ItemDef
                {
                    id = Gunpowder, displayName = "화약", kind = ItemKind.Gunpowder,
                    exposedIfUncovered = true, massKg = 0.30f,
                    category = ItemCategory.Chemical, maxDurability = 2, priceG = 120,
                    tags = ItemTag.IceHeat, contraband = true, firstAct = 2,
                    hasTimer = true, timerDefault = 2.0f, timerMin = 0.5f, timerMax = 2.5f,
                    impulseNms = 0.25f,
                    hasRampage = true, rampageTimerShift = 0.5f,                // 0.5초 빨라지거나 늦어진다 (반반)
                    canBeCore = true
                },

                // ───── [자성] ─────
                new ItemDef
                {
                    id = IronPlate, displayName = "쇠 받침", kind = ItemKind.IronPlate,
                    exposedIfUncovered = true, massKg = 0.30f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 50,
                    tags = ItemTag.Magnetic,
                    hasRampage = true, rampageForceN = 1.9f,                    // 스스로 자화되어 당긴다
                    canBeCore = true, canHollow = true
                },
                new ItemDef
                {
                    id = Electromagnet, displayName = "전자석", kind = ItemKind.Electromagnet,
                    exposedIfUncovered = true, massKg = 0.35f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 140,
                    tags = ItemTag.Magnetic,
                    curve = PhysicsCurve.ExtraForce, extraForceN = 5.9f,
                    hasTimer = true, hasTimer2 = true, timerDefault = 0f, timer2Default = 3.0f, timerMin = 0f, timerMax = 2.5f,
                    hasRampage = true, rampageTimerShift = 0.5f,                // 켜지는 시각이 0.5초 늦다
                    canBeCore = true
                },
                new ItemDef
                {
                    id = RepelMagnet, displayName = "반발 자석",
                    exposedIfUncovered = true, massKg = 0.20f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 90,
                    tags = ItemTag.Magnetic,
                    curve = PhysicsCurve.ExtraForce, extraForceN = -2.9f,       // 위로 민다. 접시가 내려갈수록 세게
                    hasRampage = true, rampageFlipChance = 0.3f,                // 30% 확률로 아래로 2.9 N
                    canBeCore = true
                },
                new ItemDef
                {
                    id = MilitaryMagnet, displayName = "군용 자석", kind = ItemKind.MilitaryMagnet,
                    exposedIfUncovered = true, massKg = 0.25f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 260,
                    tags = ItemTag.Magnetic, contraband = true, firstAct = 3,
                    curve = PhysicsCurve.ExtraForce, extraForceN = 7.8f,
                    hasRampage = true, rampageFlipChance = 0.3f,                // 인접 자석류도 함께 뒤집힌다
                    canBeCore = true
                },

                // ───── [생물] ─────
                new ItemDef
                {
                    id = Crab, displayName = "게", kind = ItemKind.Crab,
                    exposedIfUncovered = true, massKg = 0.45f,
                    category = ItemCategory.Living, maxDurability = 2, priceG = 60,
                    tags = ItemTag.Living,
                    curve = PhysicsCurve.GridWalk, walkIntervalSec = 0.75f, walkLerpSec = 0.25f,
                    hasRampage = true, rampageWalkIntervalSec = 0.4f
                },
                new ItemDef
                {
                    id = Snail, displayName = "달팽이", kind = ItemKind.Snail,
                    exposedIfUncovered = true, massKg = 0.15f,
                    category = ItemCategory.Living, maxDurability = 2, priceG = 30,
                    tags = ItemTag.Living,
                    hasRampage = true, rampageTraceAdd = 1                      // 점액: 이 거래의 흔적 합 +1
                },
                new ItemDef
                {
                    id = Toad, displayName = "두꺼비", kind = ItemKind.Toad,
                    exposedIfUncovered = true, massKg = 0.35f,
                    category = ItemCategory.Living, maxDurability = 2, priceG = 75,
                    tags = ItemTag.Living,
                    jumpAtSec = 1.5f, jumpCells = 2, impulseNms = 0.05f, walkLerpSec = 0.25f,
                    hasRampage = true, rampageTimerShift = 0.5f                 // 1.0초 또는 2.0초에 뛴다
                },
                new ItemDef
                {
                    id = Snake, displayName = "뱀", kind = ItemKind.Snake,
                    bagSlots = 2, panSize = new Cell2(1, 2),
                    exposedIfUncovered = true, massKg = 0.50f,
                    category = ItemCategory.Living, maxDurability = 2, priceG = 85,
                    tags = ItemTag.Living,
                    walkLerpSec = 0.25f,
                    hasRampage = true, rampageRevealSec = 1.5f                  // 1.5초에 머리 방향으로 1칸
                },

                // ───── [속 파내기] ─────
                new ItemDef
                {
                    id = BigGold, displayName = "대형 금괴 틀",
                    bagSlots = 2, panSize = new Cell2(1, 2), tall = true,
                    countsAsBar = true, barCount = 2,
                    massKg = 0.70f, declaredMassKg = 2.00f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 95,
                    tags = ItemTag.None, tagsWhenFilled = ItemTag.Hollow,
                    isShell = true, coreSlots = 2
                },
                new ItemDef
                {
                    id = HollowWeight, displayName = "속 빈 추",
                    massKg = 0.20f, declaredMassKg = 1.00f,                    // 겉보기는 1 kg 정품 추. 천 없이도 노출이 아니다
                    category = ItemCategory.General, maxDurability = 3, priceG = 55,
                    tags = ItemTag.Hollow,
                    isShell = true
                },
                new ItemDef
                {
                    id = Drill, displayName = "수동 드릴", kind = ItemKind.Drill,
                    placeable = false, massKg = 0.40f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 100,
                    tags = ItemTag.Hollow,
                    hasRampage = true                                           // 파낸 소품의 흔적 +2
                },
                new ItemDef
                {
                    id = Acid, displayName = "염산", kind = ItemKind.Acid,
                    exposedIfUncovered = true, massKg = 0.30f,
                    category = ItemCategory.Chemical, maxDurability = 2, priceG = 150,
                    tags = ItemTag.Hollow, contraband = true, firstAct = 3,
                    acidRatePerSec = 0.15f, acidAuraRatePerSec = 0.05f,
                    hasRampage = true,                                          // 감소 속도 2배, 가방에서 옆 칸 내구도 −1
                    canBeCore = true
                },

                // ───── [은폐/천] ─────
                new ItemDef
                {
                    id = Rug, displayName = "융단",
                    bagSlots = 2, coverSize = new Cell2(3, 2), massKg = 0.30f, massCountsOnScale = false,
                    category = ItemCategory.General, maxDurability = 3, priceG = 110,
                    tags = ItemTag.Conceal,
                    curve = PhysicsCurve.Cover
                },
                new ItemDef
                {
                    id = Smoke, displayName = "연막 향", kind = ItemKind.Smoke,
                    exposedIfUncovered = true, massKg = 0.10f,                  // 제 연기에 가려진다. 연기가 걷히면 보인다
                    category = ItemCategory.Chemical, maxDurability = 2, priceG = 65,
                    tags = ItemTag.Conceal,
                    smokeRadius = 1,
                    hasRampage = true, rampageRevealSec = 1.5f                  // 1.5초에 연기가 걷힌다
                },
                new ItemDef
                {
                    id = Polish, displayName = "광택제", kind = ItemKind.Polish,
                    placeable = false, massKg = 0.20f,
                    category = ItemCategory.Chemical, maxDurability = 2, priceG = 80,
                    tags = ItemTag.Conceal,
                    hasRampage = true, rampageChance = 0.5f                     // 50% 확률로 흔적이 줄지 않는다
                },
                new ItemDef
                {
                    id = Ghost, displayName = "유령 추", kind = ItemKind.Ghost,
                    massKg = 0.50f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 180,
                    tags = ItemTag.Conceal, contraband = true, firstAct = 2,
                    hasRampage = true, rampageChance = 0.3f, rampageRevealSec = 1.5f,
                    canBeCore = true
                },

                // ───── 무태그 ─────
                new ItemDef
                {
                    id = Sponge, displayName = "스펀지", kind = ItemKind.Sponge,
                    exposedIfUncovered = true, massKg = 0.10f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 45,
                    tags = ItemTag.None,
                    absorbFactor = 1f, hasRampage = true, rampageAbsorbFactor = 0.5f,
                    canBeCore = true
                },
                new ItemDef
                {
                    id = UnderWeight, displayName = "밑걸이 추", kind = ItemKind.UnderWeight,
                    massKg = 0.50f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 70,
                    tags = ItemTag.None,
                    hangY = -0.25f, hasRampage = true, rampageHangY = -0.08f    // 고리가 풀리면 높이 효과가 사라진다
                },
                new ItemDef
                {
                    id = C4, displayName = "C4",
                    exposedIfUncovered = true, massKg = 0.50f,
                    category = ItemCategory.Chemical, maxDurability = 2, priceG = 400,
                    tags = ItemTag.None, contraband = true, firstAct = 5,
                    sold = false,                                               // 3회차 액트 5의 장물아비에서만 풀린다
                    canBeCore = true
                },
                new ItemDef
                {
                    id = LeadShot, displayName = "초중량 납탄",
                    exposedIfUncovered = true, massKg = 3.00f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 300,
                    tags = ItemTag.None, contraband = true, firstAct = 4,
                    hasRampage = true, rampageTraceAdd = 1,                     // 접시가 눌려 이 거래의 흔적 합 +1
                    canBeCore = true, canHollow = true
                }
            };
        }
    }
}
