using System;

namespace RiggedScale.Core
{
    /// <summary>수법: 소품끼리 맞물려 생기는 속임수. 성사한 거래에서 처음 쓴 수법은 수법 장부에 남는다.</summary>
    [Flags]
    public enum Combo
    {
        None = 0, LeadCore = 1, MeltingCore = 2, HeatOnIce = 4, ColdOnIce = 8, SpongeOnIce = 16, PlateOnMagnet = 32, PressedBase = 64,
        AcidCore = 128, GhostWeight = 256, Powder = 512, ForgedMetal = 1024, ClothFull = 2048, DoubleDeck = 4096, HangingWeight = 8192,
    }

    /// <summary>플레이어의 접시에서 쓰인 수법을 찾는다. 배치와 가방만 읽으므로 판정하는 순간에 불러도 부작용이 없다.</summary>
    public static class Combos
    {
        public const int Count = 14;

        public static Combo At(int index) { return (Combo)(1 << index); }

        public static int CountOf(Combo set)
        {
            int n = 0;
            for (int b = (int)set; b != 0; b &= b - 1) n++;
            return n;
        }

        public static string Name(Combo one)
        {
            switch (one)
            {
                case Combo.LeadCore: return "납 심은 금괴";
                case Combo.MeltingCore: return "녹는 속";
                case Combo.HeatOnIce: return "달궈 녹이기";
                case Combo.ColdOnIce: return "얼려 붙들기";
                case Combo.SpongeOnIce: return "물 빼돌리기";
                case Combo.PlateOnMagnet: return "자석 재갈";
                case Combo.PressedBase: return "밑판 위조";
                case Combo.AcidCore: return "속 녹이기";
                case Combo.GhostWeight: return "유령 추";
                case Combo.Powder: return "화약 한 방";
                case Combo.ForgedMetal: return "도금 벗기기";
                case Combo.ClothFull: return "천 밑 만석";
                case Combo.DoubleDeck: return "두 층 쌓기";
                case Combo.HangingWeight: return "밑에서 당기기";
                default: return "";
            }
        }

        /// <summary>아직 못 찾은 수법의 귀띔.</summary>
        public static string Hint(Combo one)
        {
            switch (one)
            {
                case Combo.LeadCore: return "금괴 틀 속에 무거운 것을";
                case Combo.MeltingCore: return "금괴 틀 속에 녹는 것을";
                case Combo.HeatOnIce: return "얼음 옆에 뜨거운 것을";
                case Combo.ColdOnIce: return "얼음 옆에 차가운 것을";
                case Combo.SpongeOnIce: return "녹은 물을 빨아들이는 것";
                case Combo.PlateOnMagnet: return "자석 옆에 쇠를";
                case Combo.PressedBase: return "위조품 옆에 이중 바닥판을";
                case Combo.AcidCore: return "속에서 삭이는 것";
                case Combo.GhostWeight: return "보이지 않는 무게";
                case Combo.Powder: return "정한 시각에 터지는 것";
                case Combo.ForgedMetal: return "위조품을 저울에 올려라";
                case Combo.ClothFull: return "천 밑의 칸을 빈틈없이";
                case Combo.DoubleDeck: return "금괴 위에 금괴를";
                case Combo.HangingWeight: return "접시 밑에 매단 것";
                default: return "";
            }
        }

        public static Combo Find(PanLayout layout, Bag bag)
        {
            Combo found = Combo.None;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                PlacedItem p = layout.placed[i];
                ItemInstance it = bag.Find(p.uid);
                if (it == null || p.onBossPan) continue;
                ItemDef d = it.data;
                if (d.IsCover)
                {
                    if (CoversFull(layout, p, d)) found |= Combo.ClothFull;
                    continue;
                }
                for (int c = 0; c < it.CoreCount; c++)
                {
                    ItemDef core = it.CoreAt(c).data;
                    if (d.countsAsBar && core.id == PrototypeContent.Lead) found |= Combo.LeadCore;
                    if (d.countsAsBar && core.meltsFromHeat) found |= Combo.MeltingCore;
                    if (core.kind == ItemKind.Acid) found |= Combo.AcidCore;
                }
                if (d.countsAsBar && p.cell.z == 1) found |= Combo.DoubleDeck;
                if (d.kind == ItemKind.Ghost) found |= Combo.GhostWeight;
                if (d.kind == ItemKind.Gunpowder) found |= Combo.Powder;
                if (d.kind == ItemKind.UnderWeight) found |= Combo.HangingWeight;
                if ((d.tags & ItemTag.Forgery) != 0 && d.kind != ItemKind.FalseBase) found |= Combo.ForgedMetal;
                if (p.cell.z == 0) found |= Beside(layout, bag, p, d);
            }
            return found;
        }

        /// <summary>바로 옆 칸(위아래·양옆)의 소품과 맞물리는 수법.</summary>
        static Combo Beside(PanLayout layout, Bag bag, PlacedItem p, ItemDef d)
        {
            Combo found = Combo.None;
            for (int k = 0; k < layout.placed.Count; k++)
            {
                PlacedItem q = layout.placed[k];
                if (q.uid == p.uid || q.cell.z != 0 || q.onBossPan) continue;
                ItemInstance other = bag.Find(q.uid);
                if (other == null || other.data.IsCover || !Touch(p, d, q, other.data)) continue;
                if (other.data.meltsFromHeat)
                {
                    if (d.kind == ItemKind.HotIron) found |= Combo.HeatOnIce;
                    if (d.kind == ItemKind.Coolant) found |= Combo.ColdOnIce;
                    if (d.kind == ItemKind.Sponge && other.data.absorbable) found |= Combo.SpongeOnIce;
                }
                if (d.kind == ItemKind.IronPlate && other.data.curve == PhysicsCurve.ExtraForce) found |= Combo.PlateOnMagnet;
                if (d.kind == ItemKind.FalseBase && other.data.kind != ItemKind.FalseBase && (other.data.tags & ItemTag.Forgery) != 0) found |= Combo.PressedBase;
            }
            return found;
        }

        /// <summary>두 소품이 차지한 칸이 한 변을 맞대고 있는가.</summary>
        static bool Touch(PlacedItem a, ItemDef da, PlacedItem b, ItemDef db)
        {
            int ac, ar, bc, br;
            PanLayout.Footprint(da, a.rotated, out ac, out ar);
            PanLayout.Footprint(db, b.rotated, out bc, out br);
            int dx = Gap(a.cell.x, ac, b.cell.x, bc), dy = Gap(a.cell.y, ar, b.cell.y, br);
            return dx + dy == 1;
        }

        /// <summary>한 축에서 두 구간이 떨어진 칸 수. 겹치면 0, 바로 옆이면 1.</summary>
        static int Gap(int a, int an, int b, int bn)
        {
            if (b >= a + an) return b - (a + an) + 1;
            if (a >= b + bn) return a - (b + bn) + 1;
            return 0;
        }

        static bool CoversFull(PanLayout layout, PlacedItem cover, ItemDef def)
        {
            for (int x = cover.cell.x; x < cover.cell.x + def.coverSize.x; x++)
                for (int y = cover.cell.y; y < cover.cell.y + def.coverSize.y; y++)
                {
                    bool taken = false;
                    for (int i = 0; i < layout.placed.Count && !taken; i++)
                    {
                        PlacedItem p = layout.placed[i];
                        ItemDef d = layout.DefOf(p.uid);
                        if (d == null || d.IsCover || p.cell.z != 0 || p.onBossPan) continue;
                        int cols, rows;
                        PanLayout.Footprint(d, p.rotated, out cols, out rows);
                        taken = x >= p.cell.x && x < p.cell.x + cols && y >= p.cell.y && y < p.cell.y + rows;
                    }
                    if (!taken) return false;
                }
            return true;
        }
    }
}
