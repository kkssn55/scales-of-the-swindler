namespace RiggedScale.Core
{
    /// <summary>1단계 프로토타입 콘텐츠: 소품 6종 (명세 1.3), 고리대금업자 액트1 네 거래 (명세 1.5).</summary>
    public static class PrototypeContent
    {
        public const string MoneylenderId = "moneylender";
        public const string FakeGold = "fake_gold";
        public const string Ice = "ice";
        public const string Magnet = "magnet";
        public const string Rat = "rat";
        public const string Lead = "lead";
        public const string Cloth = "cloth";

        public static ItemDef[] Items()
        {
            return new[]
            {
                new ItemDef
                {
                    id = FakeGold, displayName = "가짜 금괴 틀",
                    panSize = new Cell2(1, 2), allowLayer2 = true, supportsLayer2 = true, countsAsBar = true,
                    massKg = 0.40f, declaredMassKg = 1.00f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 40,
                    tags = ItemTag.None, tagsWhenFilled = ItemTag.Hollow,
                    curve = PhysicsCurve.Constant, isShell = true
                },
                new ItemDef
                {
                    id = Ice, displayName = "얼음",
                    exposedIfUncovered = true, massKg = 0.60f,
                    category = ItemCategory.Chemical, maxDurability = 2, priceG = 25,
                    tags = ItemTag.IceHeat,
                    curve = PhysicsCurve.MassOverTime,
                    massMultiplier = Curve.Linear(0f, 1f, 3f, 0.82f),           // m(t) = 0.60 × (1 − 0.06t)
                    hasRampage = true,
                    rampageMassMultiplier = Curve.Linear(0f, 1f, 2f, 0f),       // 2초에 전부 녹는다
                    canBeCore = true,
                    meltsFromHeat = true, absorbable = true                     // 2단계: 달군 쇳덩이, 스펀지의 대상
                },
                new ItemDef
                {
                    id = Magnet, displayName = "자석",
                    exposedIfUncovered = true, massKg = 0.20f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 80,
                    tags = ItemTag.Magnetic,
                    curve = PhysicsCurve.ExtraForce, extraForceN = 3.9f,
                    hasRampage = true, rampageFlipChance = 0.3f,
                    canBeCore = true
                },
                new ItemDef
                {
                    id = Rat, displayName = "쥐",
                    exposedIfUncovered = true, massKg = 0.30f,
                    category = ItemCategory.Living, maxDurability = 2, priceG = 45,
                    tags = ItemTag.Living,
                    curve = PhysicsCurve.GridWalk, walkIntervalSec = 1.0f, walkLerpSec = 0.25f,
                    hasRampage = true, rampageWalkIntervalSec = 0.5f
                },
                new ItemDef
                {
                    id = Lead, displayName = "납",
                    exposedIfUncovered = true, massKg = 0.60f,
                    category = ItemCategory.General, maxDurability = 3, priceG = 60,
                    tags = ItemTag.None,
                    curve = PhysicsCurve.Constant, canBeCore = true,
                    canHollow = true                                            // 2단계: 드릴로 속을 팔 수 있다
                },
                new ItemDef
                {
                    id = Cloth, displayName = "천",
                    coverSize = new Cell2(2, 2), massKg = 0.05f, massCountsOnScale = false,
                    category = ItemCategory.General, maxDurability = 3, priceG = 50,
                    tags = ItemTag.Conceal,
                    curve = PhysicsCurve.Cover
                }
            };
        }

        public static BossDef Moneylender()
        {
            const int A = 0, B = 1, C = 2;
            return new BossDef
            {
                id = MoneylenderId, displayName = "고리대금업자",
                counter = CounterDef.HeatLamp(),
                rounds = new[]
                {
                    new RoundDef
                    {
                        requiredBars = 2, payoutPerBarG = 110, eventAfter = MaintenanceEvent.BasicShop,
                        weights = new[] { new BossWeight(1f, B, 0), new BossWeight(1f, B, 1) }
                    },
                    new RoundDef
                    {
                        requiredBars = 3, payoutPerBarG = 110, eventAfter = MaintenanceEvent.FenceHalfPrice,
                        weights = new[] { new BossWeight(1f, B, 0), new BossWeight(1f, B, 1), new BossWeight(1f, B, 2) }
                    },
                    new RoundDef
                    {
                        requiredBars = 4, payoutPerBarG = 110, eventAfter = MaintenanceEvent.Intel,
                        weights = new[] { new BossWeight(2f, C, 1), new BossWeight(1f, B, 1), new BossWeight(1f, A, 1) }
                    },
                    new RoundDef
                    {
                        requiredBars = 5, payoutPerBarG = 110, eventAfter = MaintenanceEvent.ActSettlement,
                        weights = new[] { new BossWeight(2f, C, 1), new BossWeight(2f, B, 1), new BossWeight(1f, A, 1) }
                    }
                }
            };
        }

        public static RunRules Rules() { return new RunRules(); }
    }
}
