using System;

namespace RiggedScale.Core
{
    /// <summary>쏟아지는 것들: 금화, 루비, 금괴.</summary>
    public static class TreasureParts
    {
        public const float CoinRadius = 0.0150f, CoinThick = 0.0028f;

        /// <summary>금화. 앞뒷면의 돋을새김은 셰이더가 uv로 그리고, 여기서는 테와 톱니만 만든다. y축이 면에 수직이다.</summary>
        public static MeshData Coin()
        {
            Paint gold = Paint.Of(1.00f, 0.77f, 0.33f, 1f, 0.24f);
            const float r = CoinRadius, h = CoinThick * 0.5f;
            var m = new MeshData();
            // 옆면: 톱니
            var side = Shapes.Lathe(Shapes.Profile(r - 0.0006f, -h, r, -h + 0.0005f, r, h - 0.0005f, r - 0.0006f, h), 96, gold, 25f,
                (a, y) => Math.Abs(y) < h - 0.0002f ? 1f - 0.012f * V3.Step(0.2f, 0.8f, 0.5f + 0.5f * V3.Cos(a * 48f)) : 1f);
            for (int i = 0; i < side.uv.Count; i++) side.uv[i] = new Vec2f(-1f, -1f);        // 옆면에는 새김이 없다
            m.Append(side);
            for (int face = -1; face <= 1; face += 2)
            {
                int c = m.Add(V3.Of(0f, face * (h - 0.0004f), 0f), V3.Of(0f, face, 0f), new Vec2f(0.5f, 0.5f), gold);
                const int n = 48;
                for (int k = 0; k < 2; k++)
                    for (int i = 0; i <= n; i++)
                    {
                        float a = V3.Tau * (i % n) / n, q = k == 0 ? r - 0.0022f : r - 0.0006f;
                        m.Add(V3.Of(V3.Cos(a) * q, face * (k == 0 ? h - 0.0004f : h), V3.Sin(a) * q), V3.Of(0f, face, 0f),
                            new Vec2f(0.5f + 0.5f * V3.Cos(a) * q / r * face, 0.5f + 0.5f * V3.Sin(a) * q / r), gold);
                    }
                for (int i = 0; i < n; i++)
                {
                    int a = c + 1 + i, b = c + 1 + n + 1 + i;
                    if (face > 0) { m.Tri(c, a + 1, a); m.Quad(a, a + 1, b + 1, b); }
                    else { m.Tri(c, a, a + 1); m.Quad(a, b, b + 1, a + 1); }
                }
            }
            return m;
        }

        /// <summary>루비: 윗면, 별면, 왕관면, 테, 아랫면으로 깎은 돌. 테의 반지름이 radius, 가운데가 원점.</summary>
        public static MeshData Gem(float radius, int sides, Paint c)
        {
            var m = new MeshData();
            float table = radius * 0.56f, crown = radius * 0.36f, girdle = radius * 0.05f, deep = radius * 0.80f;
            Func<float, float, float, Vec3f> at = (r, y, a) => V3.Of(V3.Cos(a) * r, y, V3.Sin(a) * r);
            float step = V3.Tau / sides;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step, a1 = (i + 1) * step, am = (i + 0.5f) * step, ap = (i - 0.5f) * step;
                Vec3f t0 = at(table, crown, a0), t1 = at(table, crown, a1), top = V3.Of(0f, crown, 0f);
                Vec3f k = at(radius * 0.82f, crown * 0.52f, am), kp = at(radius * 0.82f, crown * 0.52f, ap);
                Vec3f g0 = at(radius, girdle, a0), g1 = at(radius, girdle, a1), gm = at(radius, girdle, am);
                Vec3f b0 = at(radius, -girdle, a0), b1 = at(radius, -girdle, a1), bm = at(radius, -girdle, am);
                Vec3f low = at(radius * 0.42f, -deep * 0.62f, am), lowp = at(radius * 0.42f, -deep * 0.62f, ap), tip = V3.Of(0f, -deep, 0f);
                Facet(m, c, top, t1, t0);
                Facet(m, c, t0, t1, k);
                Facet(m, c, t0, k, g0);
                Facet(m, c, t0, g0, kp);
                Facet(m, c, k, gm, g0);
                Facet(m, c, k, g1, gm);
                Facet(m, c, g0, gm, bm); Facet(m, c, g0, bm, b0);
                Facet(m, c, gm, g1, b1); Facet(m, c, gm, b1, bm);
                Facet(m, c, b0, bm, low); Facet(m, c, bm, b1, low);
                Facet(m, c, b0, low, lowp);
                Facet(m, c, low, tip, lowp);
            }
            return m;
        }

        static void Facet(MeshData m, Paint c, Vec3f a, Vec3f b, Vec3f d)
        {
            Vec3f n = V3.Norm(V3.Cross(V3.Sub(b, a), V3.Sub(d, a)));
            Vec3f mid = V3.Mul(V3.Add(a, V3.Add(b, d)), 1f / 3f);
            bool flip = V3.Dot(n, mid) < 0f;
            if (flip) n = V3.Mul(n, -1f);
            int i = m.Add(a, n, new Vec2f(0f, 0f), c);
            m.Add(flip ? d : b, n, new Vec2f(1f, 0f), c);
            m.Add(flip ? b : d, n, new Vec2f(0f, 1f), c);
            m.Tri(i, i + 1, i + 2);
        }
    }
}
