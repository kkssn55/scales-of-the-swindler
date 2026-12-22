using System;

namespace RiggedScale.Core
{
    // 금과 추: 금괴 틀, 압축 금괴, 납, 추, 쇠
    public static partial class ItemModels
    {
        static readonly Paint BarGold = Paint.Of(0.96f, 0.71f, 0.27f, 1f, 0.26f);

        /// <summary>
        /// 금괴 하나: 아래가 넓은 사다리꼴 몸통, 윗면의 우묵한 자리와 돋을새김한 도장. 크기는 바깥 치수.
        /// 틀이라서 옆구리에 이음매가 돌고 앞쪽에 나사가 박혀 있다: 가짜라는 것을 플레이어만 알아본다.
        /// </summary>
        static MeshData Bar(float w, float h, float d, bool shell)
        {
            var m = new MeshData();
            // 사다리꼴 단면을 겹겹이 쌓는다: 아래 모서리, 옆면, 어깨, 윗면 테두리, 우묵한 바닥
            float[] y = { 0f, 0.0010f, 0.0030f, h * 0.38f, h * 0.40f, h * 0.42f, h * 0.44f, h - 0.0050f, h - 0.0022f, h - 0.0004f, h, h, h - 0.0008f, h - 0.0026f, h - 0.0030f };
            float[] inset = { 0.0028f, 0.0008f, 0f, 0.0022f, 0.0023f, 0.0023f, 0.0025f, 0.0052f, 0.0060f, 0.0074f, 0.0088f, 0.0108f, 0.0118f, 0.0128f, 0.0150f };
            if (shell) { inset[4] += 0.0012f; inset[5] += 0.0012f; }       // 이음매의 홈
            int rows = y.Length, per = 4 * 5;
            Paint groove = BarGold.Shade(0.35f).Cavity(0.2f).Rough(0.7f), dip = BarGold.Rough(0.38f).Cavity(0.72f);
            for (int j = 0; j < rows; j++)
            {
                float hx = w * 0.5f - inset[j], hz = d * 0.5f - inset[j], r = Math.Max(0.0012f, 0.0052f - inset[j] * 0.25f);
                Paint c = shell && (j == 4 || j == 5) ? groove : (j >= rows - 2 ? dip : BarGold);
                for (int i = 0; i < per; i++)
                {
                    // 모서리마다 다섯 점으로 둥글린 사각형
                    int side = i / 5;
                    float a = (side * 90f + (i % 5) * 22.5f) * V3.Deg;
                    float cx = side == 0 || side == 3 ? hx - r : -hx + r, cz = side < 2 ? hz - r : -hz + r;
                    m.Add(V3.Of(cx + V3.Cos(a) * r, y[j] - h * 0.5f, cz + V3.Sin(a) * r), c);
                }
            }
            for (int j = 0; j < rows - 1; j++)
                for (int i = 0; i < per; i++)
                {
                    int a = j * per + i, b = j * per + (i + 1) % per;
                    m.Quad(a, a + per, b + per, b);
                }
            int top = (rows - 1) * per, mid = m.Add(V3.Of(0f, y[rows - 1] - h * 0.5f, 0f), dip), low = m.Add(V3.Of(0f, -h * 0.5f, 0f), BarGold);
            for (int i = 0; i < per; i++)
            {
                m.Tri(mid, top + (i + 1) % per, top + i);
                m.Tri(low, i, (i + 1) % per);
            }
            m.Smooth(38f);

            // 윗면의 도장: 둥근 테 안의 왕관, 그 앞뒤로 글자 자리의 돋을새김 줄
            float deck = h * 0.5f - 0.0030f;
            float ring = Math.Min(w, d) * 0.150f;
            m.Append(Shapes.Torus(ring, 0.00085f, 28, 6, BarGold), Xform.Move(0f, deck + 0.0004f, 0f));
            m.Append(Crown(ring * 0.66f, 0.0016f, BarGold), Xform.Move(0f, deck + 0.0006f, -ring * 0.05f) * Xform.RotX(90f));
            float reach = d * 0.5f - 0.0185f;
            for (int s = -1; s <= 1; s += 2)
            {
                m.Append(Shapes.Box(w * 0.34f, 0.0014f, 0.0030f, 0.0005f, BarGold), Xform.Move(0f, deck + 0.0005f, s * reach));
                m.Append(Shapes.Box(w * 0.24f, 0.0014f, 0.0016f, 0.0004f, BarGold), Xform.Move(0f, deck + 0.0005f, s * (reach - 0.0046f)));
            }
            if (shell)
            {
                // 앞면의 나사 둘
                for (int s = -1; s <= 1; s += 2)
                {
                    Xform at = Xform.Move(s * w * 0.27f, -h * 0.5f + h * 0.21f, -d * 0.5f + 0.0008f) * Xform.RotX(-90f - 3f);
                    m.Append(Shapes.Lathe(Shapes.Profile(0f, -0.001f, 0.0030f, -0.001f, 0.0030f, 0.0007f, 0.0024f, 0.0012f, 0f, 0.0012f), 16, Paint.Of(0.60f, 0.45f, 0.22f, 1f, 0.35f)), at);
                    m.Append(Shapes.Box(0.0046f, 0.0004f, 0.0008f, 0f, groove), at * Xform.Move(0f, 0.0013f, 0f) * Xform.RotY(35f * s));
                }
            }
            return m;
        }

        /// <summary>납작한 왕관 (xy 평면, 앞면이 −z). half는 폭의 절반.</summary>
        static MeshData Crown(float half, float depth, Paint c)
        {
            var o = new[]
            {
                new Vec2f(-half, -half * 0.62f), new Vec2f(-half, half * 0.42f), new Vec2f(-half * 0.52f, -half * 0.06f), new Vec2f(0f, half * 0.80f),
                new Vec2f(half * 0.52f, -half * 0.06f), new Vec2f(half, half * 0.42f), new Vec2f(half, -half * 0.62f),
            };
            return Shapes.Plate(o, depth, depth * 0.25f, c);
        }

        static MeshData FakeGold() { return Bar(0.052f, ItemHeight, 0.112f, true); }
        static MeshData BigGold() { return Bar(0.052f, ItemHeight + ScaleGeometry.LayerHeight, 0.112f, true); }
        static MeshData PressedGold() { return Bar(0.052f, ItemHeight, 0.112f, false); }

        static MeshData Lead() { return Shapes.Box(0.050f, 0.030f, 0.050f, 0.005f, Paint.LeadGrey); }
        static MeshData LeadShot() { return Shapes.Ball(0.018f, 0.018f, 0.018f, 24, Paint.LeadGrey); }
        static MeshData HollowWeight() { return Shapes.Box(0.034f, 0.034f, 0.034f, 0.004f, Paint.OldBrass); }
        static MeshData GhostWeight() { return Shapes.Box(0.034f, 0.034f, 0.034f, 0.004f, Paint.Clear(0.8f, 0.9f, 1f, 0.2f)); }
        static MeshData UnderWeight() { return Shapes.Box(0.030f, 0.056f, 0.030f, 0.004f, Paint.OldBrass); }
        static MeshData RealWeight() { return Shapes.Box(0.034f, 0.034f, 0.034f, 0.004f, Paint.Brass); }
        static MeshData IronPlate() { return Shapes.Box(0.050f, 0.010f, 0.050f, 0.002f, Paint.Iron); }
        static MeshData HotIron() { return Shapes.Box(0.040f, 0.028f, 0.040f, 0.003f, Paint.Of(1f, 0.35f, 0.08f, 0.3f, 0.6f).Glow(2f)); }
    }
}
