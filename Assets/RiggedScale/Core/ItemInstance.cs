using System;

namespace RiggedScale.Core
{
    /// <summary>런 중에 변하는 소품 상태 (명세 4.3).</summary>
    [Serializable]
    public sealed class ItemInstance
    {
        public int uid;
        public ItemDef data;
        public int durability;
        public int trace;
        public ItemInstance core;               // 합성: 틀 안의 속 아이템. 없으면 null

        public ItemInstance(int uid, ItemDef data)
        {
            this.uid = uid;
            this.data = data;
            durability = data.maxDurability;
        }

        // 내구도, 흔적, 태그는 틀과 속을 합쳐서 본다
        public bool IsFilled { get { return core != null; } }
        public int Durability { get { return IsFilled ? Math.Min(durability, core.durability) : durability; } }
        public int TraceTotal { get { return trace + (core != null ? core.trace : 0); } }
        public ItemTag Tags { get { return IsFilled ? data.tags | data.tagsWhenFilled | core.data.tags : data.tags; } }
        public bool IsBroken { get { return Durability <= 0; } }

        // 곡선과 폭주는 속 아이템이 있으면 속 아이템 기준
        public ItemInstance Active { get { return core ?? this; } }
        public bool IsRampage { get { return Active.data.hasRampage && Active.durability == 1; } }

        public string DisplayName
        {
            get { return IsFilled ? core.data.displayName + " 심 금괴" : data.displayName; }
        }

        /// <summary>가방에서의 무게. 천도 0.05 kg으로 센다.</summary>
        public float BagMassKg { get { return data.massKg + (core != null ? core.data.massKg : 0f); } }

        /// <summary>저울 위 t초 시점의 무게. 백열등이면 meltRateMul = 3.</summary>
        public float MassAt(float t, float meltRateMul)
        {
            return OwnMassAt(t, meltRateMul) + (core != null ? core.OwnMassAt(t, meltRateMul) : 0f);
        }

        /// <summary>속 아이템만의 t초 시점 무게. 속이 없으면 0.</summary>
        public float CoreMassAt(float t, float meltRateMul)
        {
            return core != null ? core.OwnMassAt(t, meltRateMul) : 0f;
        }

        float OwnMassAt(float t, float meltRateMul)
        {
            if (!data.massCountsOnScale) return 0f;
            if (data.curve != PhysicsCurve.MassOverTime) return data.massKg;
            bool rampage = data.hasRampage && durability == 1;
            Curve c = rampage && data.rampageMassMultiplier != null ? data.rampageMassMultiplier : data.massMultiplier;
            float lost = (1f - c.Evaluate(t)) * meltRateMul;
            float keep = 1f - lost;
            if (keep < 0f) keep = 0f;
            if (keep > 1f) keep = 1f;
            return data.massKg * keep;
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

        // 합성
        public bool TryInsertCore(ItemInstance c)
        {
            if (!data.isShell || core != null || c == null || !c.data.canBeCore || c.core != null) return false;
            core = c;
            return true;
        }

        // 수리: 원가의 40% (올림), 내구도 최대 복구, 흔적 +1
        public int BaseCostG { get { return data.priceG + (core != null ? core.data.priceG : 0); } }
        public int RepairCostG { get { return Money.CeilMul(BaseCostG, data.repairCostRate); } }
        public bool CanRepair
        {
            get { return durability < data.maxDurability || (core != null && core.durability < core.data.maxDurability); }
        }

        public void Repair()
        {
            durability = data.maxDurability;
            if (core != null) core.durability = core.data.maxDurability;
            trace++;
        }

        // 커밋에서만 호출
        public void CommitUse()
        {
            durability--;
            if (core != null) core.durability--;
        }
    }

    /// <summary>배치 정보는 인스턴스와 분리한다. uid가 음수면 현금 자루 (-1이 첫 자루).</summary>
    [Serializable]
    public struct PlacedItem
    {
        public int uid;
        public bool onBossPan;
        public Cell3 cell;                      // x: 열 0~2 (A~C), y: 행 0~2, z: 층 0~1. 천은 2×2의 왼쪽 아래 칸
        public bool rotated;                    // 금괴 가로 배치
        public sbyte walkDir;                   // 쥐: +1 바깥, -1 안쪽
    }
}
