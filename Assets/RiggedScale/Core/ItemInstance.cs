using System;

namespace RiggedScale.Core
{
    /// <summary>런 중에 변하는 소품 상태 (명세 4.3).</summary>
    [Serializable]
    public sealed class ItemInstance
    {
        public const float HollowMassFactor = 0.6f;    // 속을 파면 무게 × 0.6 (2단계 명세 1.3)

        public int uid;
        public ItemDef data;
        public int durability;
        public int trace;
        public ItemInstance core;               // 합성: 틀 안의 속 아이템. 없으면 null
        public ItemInstance core2;              // 대형 금괴 틀의 둘째 속칸

        // 2단계
        public bool hollowed;                   // 드릴로 속을 팠다: 무게 × 0.6, 속칸 1, [속 파내기]
        public bool polished;                   // 광택제는 소품당 1회
        public float timer = float.NaN;         // 화약 T, 전자석 T_on. NaN이면 소품의 기본값
        public float timer2 = float.NaN;        // 전자석 T_off

        public ItemInstance(int uid, ItemDef data)
        {
            this.uid = uid;
            this.data = data;
            durability = data.maxDurability;
        }

        // 내구도, 흔적, 태그는 틀과 속을 합쳐서 본다
        public bool IsFilled { get { return core != null; } }
        public int CoreCount { get { return (core != null ? 1 : 0) + (core2 != null ? 1 : 0); } }

        /// <summary>속칸 수. 속을 판 소품은 1칸.</summary>
        public int Slots { get { return hollowed ? 1 : data.CoreSlots; } }

        public ItemInstance CoreAt(int index) { return index == 0 ? core : (index == 1 ? core2 : null); }

        public int Durability
        {
            get
            {
                int d = durability;
                if (core != null && core.durability < d) d = core.durability;
                if (core2 != null && core2.durability < d) d = core2.durability;
                return d;
            }
        }

        public int TraceTotal { get { return trace + (core != null ? core.trace : 0) + (core2 != null ? core2.trace : 0); } }

        /// <summary>겉 소품의 태그, [속 파내기], 속 아이템의 태그를 모두 합친다. 빈 틀은 태그가 없다.</summary>
        public ItemTag Tags
        {
            get
            {
                ItemTag t = data.tags;
                if (hollowed) t |= ItemTag.Hollow;
                if (core != null) t |= data.tagsWhenFilled | ItemTag.Hollow | core.data.tags;
                if (core2 != null) t |= core2.data.tags;
                return t;
            }
        }

        public bool IsBroken { get { return Durability <= 0; } }

        // One broken assembly counts once even when several parts wear out together.
        static bool LastUse(ItemInstance part) => part != null && !part.data.noWear && part.durability == 1;
        internal bool BreaksOnUse => LastUse(this) || LastUse(core) || LastUse(core2);

        // 1단계 호출부: 속 아이템이 하나일 때 곡선과 폭주의 주인
        public ItemInstance Active { get { return core ?? this; } }

        /// <summary>이 부품 하나가 폭주 상태인가 (내구도 1).</summary>
        public bool PartRampage { get { return data.hasRampage && durability == 1; } }

        /// <summary>겉이든 속이든 하나라도 폭주 상태인가.</summary>
        public bool IsRampage
        {
            get { return PartRampage || (core != null && core.PartRampage) || (core2 != null && core2.PartRampage); }
        }

        public bool IsContraband
        {
            get { return data.contraband || (core != null && core.data.contraband) || (core2 != null && core2.data.contraband); }
        }

        public string DisplayName
        {
            get
            {
                if (core == null) return hollowed ? "속 판 " + data.displayName : data.displayName;
                string inside = core.data.displayName + (core2 != null ? "·" + core2.data.displayName : "");
                if (data.countsAsBar || data.barCount > 0) return inside + " 심 " + (data.barCount > 1 ? "대형 금괴" : "금괴");
                return inside + " 심 " + data.displayName;
            }
        }

        /// <summary>이 부품만의 기본 무게. 속을 팠으면 0.6배.</summary>
        public float OwnMassKg { get { return data.massKg * (hollowed ? HollowMassFactor : 1f); } }

        /// <summary>가방에서의 무게. 천도 0.05 kg으로 센다.</summary>
        public float BagMassKg
        {
            get { return OwnMassKg + (core != null ? core.OwnMassKg : 0f) + (core2 != null ? core2.OwnMassKg : 0f); }
        }

        /// <summary>저울 위 t초 시점의 무게. 백열등이면 meltRateMul = 3. 인접 효과는 ScaleModel이 따로 넣는다.</summary>
        public float MassAt(float t, float meltRateMul)
        {
            return OwnMassAt(t, meltRateMul) + CoreMassAt(t, meltRateMul);
        }

        /// <summary>속 아이템만의 t초 시점 무게. 속이 없으면 0.</summary>
        public float CoreMassAt(float t, float meltRateMul)
        {
            return (core != null ? core.OwnMassAt(t, meltRateMul) : 0f) + (core2 != null ? core2.OwnMassAt(t, meltRateMul) : 0f);
        }

        /// <summary>이 부품 하나의 t초 시점 무게. lossMul은 손실 속도 배율이다.</summary>
        public float OwnMassAt(float t, float lossMul)
        {
            if (!data.massCountsOnScale) return 0f;
            float m = OwnMassKg;
            if (data.curve != PhysicsCurve.MassOverTime) return m;
            Curve c = PartRampage && data.rampageMassMultiplier != null ? data.rampageMassMultiplier : data.massMultiplier;
            float lost = (1f - c.Evaluate(t)) * lossMul;
            float keep = 1f - lost;
            if (keep < 0f) keep = 0f;
            if (keep > 1f) keep = 1f;
            return m * keep;
        }

        /// <summary>자석이 아래로 당기는 힘. flipped는 DealIntro에서 굴린 역극성.</summary>
        public float ExtraForceN(float thetaDeg, bool flipped)
        {
            ItemDef d = Active.data;
            if (d.curve != PhysicsCurve.ExtraForce) return 0f;
            float gain = 1f + d.forceGainPerDeg * thetaDeg;
            if (gain < d.forceGainMin) gain = d.forceGainMin;
            if (gain > d.forceGainMax) gain = d.forceGainMax;
            return (flipped ? -1f : 1f) * d.extraForceN * gain;
        }

        /// <summary>설정한 시각. 설정하지 않았으면 소품의 기본값.</summary>
        public float Timer { get { return float.IsNaN(timer) ? data.timerDefault : timer; } }
        public float Timer2 { get { return float.IsNaN(timer2) ? data.timer2Default : timer2; } }

        // 합성 (2단계 명세 1.3): 속칸이 빈 겉 소품과, 접시 점유 1×1인 속 아이템
        public bool CanInsertCore(ItemInstance c)
        {
            if (c == null || c == this || Slots <= 0 || CoreCount >= Slots) return false;
            if (!c.data.canBeCore || c.core != null || c.hollowed) return false;
            return true;
        }

        public bool TryInsertCore(ItemInstance c)
        {
            if (!CanInsertCore(c)) return false;
            if (core == null) core = c; else core2 = c;
            return true;
        }

        // 수리: 원가의 40% (올림), 내구도 최대 복구, 흔적 +1. 밀수품은 수리할 수 없다
        public int BaseCostG
        {
            get { return data.priceG + (core != null ? core.data.priceG : 0) + (core2 != null ? core2.data.priceG : 0); }
        }

        public int RepairCostG { get { return Money.CeilMul(BaseCostG, data.repairCostRate); } }

        public bool CanRepair
        {
            get
            {
                if (IsContraband) return false;
                return durability < data.maxDurability
                    || (core != null && core.durability < core.data.maxDurability)
                    || (core2 != null && core2.durability < core2.data.maxDurability);
            }
        }

        public void Repair()
        {
            durability = data.maxDurability;
            if (core != null) core.durability = core.data.maxDurability;
            if (core2 != null) core2.durability = core2.data.maxDurability;
            trace++;
        }

        // 커밋에서만 호출
        public void CommitUse()
        {
            if (!data.noWear) durability--;
            if (core != null && !core.data.noWear) core.durability--;
            if (core2 != null && !core2.data.noWear) core2.durability--;
        }

        /// <summary>돈으로 풀 때의 값 (압축 금괴 1,000G, 속을 팠으면 600G).</summary>
        public int CashValueG
        {
            get { return hollowed ? (int)Math.Round(data.cashValueG * HollowMassFactor) : data.cashValueG; }
        }
    }

    /// <summary>배치 정보는 인스턴스와 분리한다. uid가 음수면 현금 자루 (-1이 첫 자루).</summary>
    [Serializable]
    public struct PlacedItem
    {
        public const int HangLayer = -1;        // 밑걸이 추: 접시 밑 고리. 칸을 차지하지 않는다

        public int uid;
        public bool onBossPan;
        public Cell3 cell;                      // x: 열 0~2 (A~C), y: 행 0~2, z: 층 0~1 (밑걸이 추는 -1). 천은 2×2의 왼쪽 아래 칸
        public bool rotated;                    // 금괴 가로 배치
        public sbyte walkDir;                   // 쥐: +1 바깥, -1 안쪽
    }
}
