using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>3×3 가방: 소품과 현금. 현금은 500G당 1칸, 1 kg을 차지한다 (명세 1.7).</summary>
    public sealed class Bag
    {
        public readonly List<ItemInstance> items = new List<ItemInstance>();
        public int cashG;
        int nextUid = 1;
        // A restored bag must not reuse IDs of dismantled or sold props.
        internal int NextUid { get { return nextUid; } set { nextUid = value; } }

        /// <summary>접시에 올린 현금 자루용 가상 정의. 태그와 내구도가 없고 보여도 된다.</summary>
        public static readonly ItemDef CashSackDef = new ItemDef
        {
            id = "cash", displayName = "현금 자루", maxDurability = 0, curve = PhysicsCurve.Constant
        };

        /// <summary>
        /// 압축 금괴 (2단계 명세 3.4): 현금 1,000G를 1칸 3 kg으로 바꾼 것. 저울에 정직한 추로 올릴 수 있고
        /// 노출이 아니며 금괴 수량에는 들어가지 않는다. 닳지 않고, 상점에서 팔지 않는다.
        /// </summary>
        public static readonly ItemDef CompressedGoldDef = new ItemDef
        {
            id = "compressed_gold", displayName = "압축 금괴", kind = ItemKind.Compressed,
            massKg = 3.00f, category = ItemCategory.General, maxDurability = 3, priceG = 1000, cashValueG = 1000,
            curve = PhysicsCurve.Constant, sold = false, noWear = true, canHollow = true
        };

        /// <summary>돈으로 풀 수 있는 압축 금괴인가. 속을 채운 것은 풀 수 없다.</summary>
        public static bool IsUnpackable(ItemInstance it)
        {
            return it.data.kind == ItemKind.Compressed && it.CoreCount == 0;
        }

        /// <summary>풀 수 있는 압축 금괴의 값 합계.</summary>
        public int CompressedValueG
        {
            get
            {
                int g = 0;
                for (int i = 0; i < items.Count; i++) if (IsUnpackable(items[i])) g += items[i].CashValueG;
                return g;
            }
        }

        /// <summary>압축 금괴 하나를 풀어 현금으로 바꾼다. 풀 것이 없으면 false.</summary>
        public bool UnpackOneGold()
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (!IsUnpackable(items[i])) continue;
                cashG += items[i].CashValueG;
                items.RemoveAt(i);
                return true;
            }
            return false;
        }

        public ItemInstance Add(ItemDef def)
        {
            var inst = new ItemInstance(nextUid++, def);
            items.Add(inst);
            return inst;
        }

        public ItemInstance Find(int uid)
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i].uid == uid) return items[i];
            return null;
        }

        public bool Remove(int uid)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].uid != uid) continue;
                items.RemoveAt(i);
                return true;
            }
            return false;
        }

        public int ItemSlots
        {
            get
            {
                int n = 0;
                for (int i = 0; i < items.Count; i++) n += items[i].data.bagSlots;
                return n;
            }
        }

        public float ItemWeightKg
        {
            get
            {
                float w = 0f;
                for (int i = 0; i < items.Count; i++) w += items[i].BagMassKg;
                return w;
            }
        }

        public int BarCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < items.Count; i++) n += items[i].data.Bars;     // 대형 틀은 2개
                return n;
            }
        }

        public static int CashSlots(int cashG, RunRules rules)
        {
            return cashG <= 0 ? 0 : (cashG + rules.cashPerSlotG - 1) / rules.cashPerSlotG;
        }

        public int SlotsUsed(RunRules rules) { return ItemSlots + CashSlots(cashG, rules); }

        public float WeightKg(RunRules rules) { return ItemWeightKg + cashG / (float)rules.cashPerSlotG; }

        public bool Overflowing(RunRules rules)
        {
            return SlotsUsed(rules) > rules.bagSlots || WeightKg(rules) > rules.bagMaxKg + 1e-4f;
        }

        // 현금 자루: uid -1이 첫 자루, -2가 둘째 자루
        public static bool IsCashUid(int uid) { return uid < 0; }
        public static int CashUid(int sackIndex) { return -1 - sackIndex; }
        public static int CashSackIndex(int uid) { return -1 - uid; }

        public int CashSackG(int sackIndex, RunRules rules)
        {
            int left = cashG - sackIndex * rules.cashPerSlotG;
            if (left <= 0) return 0;
            return left < rules.cashPerSlotG ? left : rules.cashPerSlotG;
        }

        public float CashSackKg(int sackIndex, RunRules rules)
        {
            return CashSackG(sackIndex, rules) / (float)rules.cashPerSlotG;
        }

        /// <summary>넘친 칸과 무게만큼 현금을 버린다 (명세 2.2). 버린 금액을 돌려준다.</summary>
        public int DiscardOverflowCash(RunRules rules)
        {
            int before = cashG;
            int bySlots = (rules.bagSlots - ItemSlots) * rules.cashPerSlotG;
            int byWeight = (int)System.Math.Floor((rules.bagMaxKg - ItemWeightKg) * rules.cashPerSlotG + 1e-3f);
            int cap = bySlots < byWeight ? bySlots : byWeight;
            if (cap < 0) cap = 0;
            if (cashG > cap) cashG = cap;
            return before - cashG;
        }
    }
}
