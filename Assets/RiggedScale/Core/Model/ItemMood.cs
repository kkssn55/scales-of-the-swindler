using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 소품 하나의 지금 모습: 바탕색, 밝기, 달아오른 빛, 덮인 색, 줄어든 크기. 메시와 재질은 그대로 두고 이 값만 바꾼다.
    /// 런 상태와 시각만 보고 정하며 판정에는 영향이 없다.
    /// </summary>
    public struct ItemMood
    {
        public Vec3f color;
        public float dim;           // 1이 보통. 집어 든 소품의 원래 자리는 어둡다
        public float glow;          // 모델이 스스로 내는 빛의 배율
        public Vec3f heat;          // 더하는 빛 (달군 쇠)
        public Vec4f wash;          // 덮는 색과 정도 (성에, 그을음, 봉인)
        public Vec3f scale;         // 상자 크기에 곱하는 값 (녹는 얼음)

        /// <summary>massRatio는 처음 무게에 대한 지금 무게 (녹는 것만 본다). held면 드래그 중인 소품의 원래 자리다.</summary>
        public static ItemMood Of(RunController rc, int uid, ItemDef def, float massRatio, bool held, float clock)
        {
            var m = new ItemMood { color = ItemLook.Rgb(def), dim = held ? 0.40f : 1f, glow = 1f, heat = V3.Zero, scale = V3.One };
            ItemInstance it = rc.bag.Find(uid);
            bool wild = it != null && it.IsRampage;
            float pulse = 0.5f + 0.5f * V3.Sin(clock * 5.3f + uid * 1.7f);

            if (def.meltsFromHeat && massRatio < 0.999f)
            {
                // 녹는 것: 밑이 퍼지며 낮아진다
                float k = V3.Clamp01(massRatio);
                m.scale = V3.Of(V3.Mix(0.80f, 1f, k), V3.Mix(0.30f, 1f, k), V3.Mix(0.80f, 1f, k));
            }
            switch (def.kind)
            {
                case ItemKind.HotIron:
                    m.heat = V3.Mul(V3.Of(1.00f, 0.16f, 0.02f), (wild ? 0.60f : 0.22f) + (wild ? 0.35f : 0.06f) * pulse);
                    break;
                case ItemKind.Electromagnet:
                case ItemKind.MilitaryMagnet:
                    m.glow = 0.7f + 0.6f * pulse;
                    break;
                case ItemKind.Gunpowder:
                    if (def.id == Stage2Items.C4) m.glow = (clock * 1.6f) % 1f < 0.16f ? 3f : 0.25f;
                    break;
            }
            if (rc.IsSealed(uid)) m.wash = new Vec4f(0.20f, 0.015f, 0.02f, 0.62f);
            return m;
        }
    }
}
