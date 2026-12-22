using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    // 모델은 파일이 아니라 식으로 만든다. 여기는 엔진을 모르는 메시와 그 도구이고, Unity 쪽은 MeshBank가 이것을 Mesh로 옮긴다.
    // 좌표는 저울 좌표 그대로다 (x: 플레이어 쪽 +, y: 위, z: 보스 쪽 +, 왼손 좌표계). 삼각형은 앞에서 볼 때 시계 방향이다.

    public struct Vec2f
    {
        public float x, y;
        public Vec2f(float x, float y) { this.x = x; this.y = y; }
        public static Vec2f operator +(Vec2f a, Vec2f b) { return new Vec2f(a.x + b.x, a.y + b.y); }
        public static Vec2f operator -(Vec2f a, Vec2f b) { return new Vec2f(a.x - b.x, a.y - b.y); }
        public static Vec2f operator *(Vec2f a, float k) { return new Vec2f(a.x * k, a.y * k); }
        public float Length { get { return (float)Math.Sqrt(x * x + y * y); } }
    }

    /// <summary>벡터 계산 몇 가지. Vec3f는 값만 담는 구조체라 계산은 여기 모아 둔다.</summary>
    public static class V3
    {
        public static readonly Vec3f Zero = new Vec3f(0f, 0f, 0f), One = new Vec3f(1f, 1f, 1f), Up = new Vec3f(0f, 1f, 0f);

        public static Vec3f Of(float x, float y, float z) { return new Vec3f(x, y, z); }
        public static Vec3f Add(Vec3f a, Vec3f b) { return new Vec3f(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vec3f Sub(Vec3f a, Vec3f b) { return new Vec3f(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vec3f Mul(Vec3f a, float k) { return new Vec3f(a.x * k, a.y * k, a.z * k); }
        public static Vec3f Mad(Vec3f a, Vec3f d, float k) { return new Vec3f(a.x + d.x * k, a.y + d.y * k, a.z + d.z * k); }
        public static float Dot(Vec3f a, Vec3f b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        public static Vec3f Cross(Vec3f a, Vec3f b) { return new Vec3f(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
        public static float Len(Vec3f a) { return (float)Math.Sqrt(Dot(a, a)); }
        public static float Dist(Vec3f a, Vec3f b) { return Len(Sub(a, b)); }
        public static Vec3f Norm(Vec3f a)
        {
            float l = Len(a);
            return l < 1e-12f ? new Vec3f(0f, 1f, 0f) : new Vec3f(a.x / l, a.y / l, a.z / l);
        }
        public static Vec3f Lerp(Vec3f a, Vec3f b, float k) { return new Vec3f(a.x + (b.x - a.x) * k, a.y + (b.y - a.y) * k, a.z + (b.z - a.z) * k); }

        public static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
        public static float Clamp(float v, float lo, float hi) { return v < lo ? lo : (v > hi ? hi : v); }
        public static float Mix(float a, float b, float k) { return a + (b - a) * k; }
        /// <summary>a에서 0, b에서 1인 매끄러운 계단 (a가 b보다 커도 된다).</summary>
        public static float Step(float a, float b, float v)
        {
            float k = Clamp01((v - a) / (b - a));
            return k * k * (3f - 2f * k);
        }
        public static float Sin(float a) { return (float)Math.Sin(a); }
        public static float Cos(float a) { return (float)Math.Cos(a); }
        public const float Tau = 6.2831853f, Pi = 3.14159265f, Deg = Pi / 180f;
    }

    /// <summary>
    /// 정점 하나의 재질. 모든 모델이 재질 하나를 같이 쓰고, 금속과 천과 살갗의 차이는 정점이 들고 있다.
    /// tint가 1이면 물건마다 주는 색(_Color)을 곱하고, 0이면 제 색 그대로다.
    /// 금속성이 음수면 얼음이나 유리처럼 비치고(−1이면 온전히), 거칠기가 0.9를 넘으면 털이나 천처럼 가장자리가 보얗다.
    /// </summary>
    public struct Paint
    {
        public float r, g, b;           // 색 (sRGB 0~1)
        public float tint;
        public float metal, rough;      // 금속성(음수는 투명), 거칠기(0.9 넘으면 솜털)
        public float glow;              // 스스로 내는 빛 (색에 곱한다)
        public float cavity;            // 1 트인 곳, 0 깊은 틈: 틈은 어둡고 때가 낀다

        public static Paint Of(float r, float g, float b, float metal, float rough)
        {
            return new Paint { r = r, g = g, b = b, metal = metal, rough = rough, cavity = 1f };
        }

        /// <summary>얼음, 유리, 액체: 색은 두꺼운 곳에서 비치는 색이다.</summary>
        public static Paint Clear(float r, float g, float b, float rough) { return Of(r, g, b, -1f, rough); }

        /// <summary>천, 털, 가죽: 스치는 빛에 가장자리가 보얗게 뜬다.</summary>
        public static Paint Fuzzy(float r, float g, float b) { return Of(r, g, b, 0f, 1f); }

        public Paint Tinted(float k) { Paint p = this; p.tint = k; return p; }
        public Paint Glow(float k) { Paint p = this; p.glow = k; return p; }
        public Paint Cavity(float k) { Paint p = this; p.cavity = V3.Clamp01(k); return p; }
        public Paint Rough(float k) { Paint p = this; p.rough = V3.Clamp01(k); return p; }
        public Paint Metal(float k) { Paint p = this; p.metal = V3.Clamp01(k); return p; }
        public Paint Shade(float k) { Paint p = this; p.r *= k; p.g *= k; p.b *= k; return p; }

        public static Paint Lerp(Paint a, Paint b, float k)
        {
            k = V3.Clamp01(k);
            return new Paint
            {
                r = V3.Mix(a.r, b.r, k), g = V3.Mix(a.g, b.g, k), b = V3.Mix(a.b, b.b, k), tint = V3.Mix(a.tint, b.tint, k),
                metal = V3.Mix(a.metal, b.metal, k), rough = V3.Mix(a.rough, b.rough, k), glow = V3.Mix(a.glow, b.glow, k), cavity = V3.Mix(a.cavity, b.cavity, k),
            };
        }

        // 자주 쓰는 재질
        public static Paint Brass { get { return Of(0.86f, 0.66f, 0.33f, 1f, 0.32f); } }
        public static Paint OldBrass { get { return Of(0.66f, 0.49f, 0.25f, 1f, 0.42f); } }
        public static Paint Gold { get { return Of(1.00f, 0.78f, 0.34f, 1f, 0.22f); } }
        public static Paint Iron { get { return Of(0.38f, 0.38f, 0.40f, 1f, 0.50f); } }
        public static Paint Steel { get { return Of(0.70f, 0.71f, 0.74f, 1f, 0.28f); } }
        public static Paint LeadGrey { get { return Of(0.36f, 0.37f, 0.42f, 0.85f, 0.58f); } }
        public static Paint Wood { get { return Of(0.30f, 0.17f, 0.09f, 0f, 0.55f); } }
        public static Paint Black { get { return Of(0.03f, 0.03f, 0.035f, 0f, 0.45f); } }
        public static Paint White { get { return Of(1f, 1f, 1f, 0f, 0.6f); } }
    }

    /// <summary>회전, 크기, 이동을 합친 변환. 왼쪽에 곱한 것이 나중에 걸린다.</summary>
    public struct Xform
    {
        public Vec3f x, y, z, t;        // 세 축의 상과 원점

        public static Xform Identity { get { return new Xform { x = V3.Of(1f, 0f, 0f), y = V3.Of(0f, 1f, 0f), z = V3.Of(0f, 0f, 1f) }; } }
        public static Xform Move(float x, float y, float z) { Xform m = Identity; m.t = V3.Of(x, y, z); return m; }
        public static Xform Move(Vec3f p) { return Move(p.x, p.y, p.z); }
        public static Xform Scale(float x, float y, float z) { return new Xform { x = V3.Of(x, 0f, 0f), y = V3.Of(0f, y, 0f), z = V3.Of(0f, 0f, z) }; }
        public static Xform Scale(float s) { return Scale(s, s, s); }

        // Unity의 Euler와 같은 방향 (왼손 좌표계)
        public static Xform RotX(float deg)
        {
            float c = V3.Cos(deg * V3.Deg), s = V3.Sin(deg * V3.Deg);
            return new Xform { x = V3.Of(1f, 0f, 0f), y = V3.Of(0f, c, s), z = V3.Of(0f, -s, c) };
        }
        public static Xform RotY(float deg)
        {
            float c = V3.Cos(deg * V3.Deg), s = V3.Sin(deg * V3.Deg);
            return new Xform { x = V3.Of(c, 0f, -s), y = V3.Of(0f, 1f, 0f), z = V3.Of(s, 0f, c) };
        }
        public static Xform RotZ(float deg)
        {
            float c = V3.Cos(deg * V3.Deg), s = V3.Sin(deg * V3.Deg);
            return new Xform { x = V3.Of(c, s, 0f), y = V3.Of(-s, c, 0f), z = V3.Of(0f, 0f, 1f) };
        }

        /// <summary>y축이 dir을 향하게 돌린다 (막대, 병, 꽃잎을 세울 때).</summary>
        public static Xform YTo(Vec3f dir)
        {
            Vec3f y = V3.Norm(dir);
            Vec3f side = Math.Abs(y.y) > 0.99f ? V3.Of(1f, 0f, 0f) : V3.Of(0f, 1f, 0f);
            Vec3f x = V3.Norm(V3.Cross(y, side));
            return new Xform { x = x, y = y, z = V3.Cross(x, y) };
        }

        public static Xform operator *(Xform a, Xform b)
        {
            return new Xform { x = a.Dir(b.x), y = a.Dir(b.y), z = a.Dir(b.z), t = a.Point(b.t) };
        }

        public Vec3f Dir(Vec3f v)
        {
            return new Vec3f(x.x * v.x + y.x * v.y + z.x * v.z, x.y * v.x + y.y * v.y + z.y * v.z, x.z * v.x + y.z * v.y + z.z * v.z);
        }
        public Vec3f Point(Vec3f v) { return V3.Add(Dir(v), t); }
        public float Det { get { return V3.Dot(x, V3.Cross(y, z)); } }

        /// <summary>법선은 역전치로 옮긴다 (한쪽으로 늘려도 면에 수직이게).</summary>
        public Vec3f Normal(Vec3f n)
        {
            Vec3f cx = V3.Cross(y, z), cy = V3.Cross(z, x), cz = V3.Cross(x, y);
            float s = Det < 0f ? -1f : 1f;
            return V3.Norm(new Vec3f(s * (cx.x * n.x + cy.x * n.y + cz.x * n.z), s * (cx.y * n.x + cy.y * n.y + cz.y * n.z), s * (cx.z * n.x + cy.z * n.y + cz.z * n.z)));
        }
    }

    /// <summary>정점과 삼각형. 만드는 동안에만 쓰고, 다 만들면 Unity의 Mesh로 한 번 옮긴다.</summary>
    public sealed class MeshData
    {
        public readonly List<Vec3f> pos = new List<Vec3f>();
        public readonly List<Vec3f> nrm = new List<Vec3f>();
        public readonly List<Vec2f> uv = new List<Vec2f>();
        public readonly List<Paint> paint = new List<Paint>();
        public readonly List<int> tri = new List<int>();

        public int VertexCount { get { return pos.Count; } }
        public int TriangleCount { get { return tri.Count / 3; } }

        public int Add(Vec3f p, Vec3f n, Vec2f t, Paint c)
        {
            pos.Add(p);
            nrm.Add(n);
            uv.Add(t);
            paint.Add(c);
            return pos.Count - 1;
        }

        public int Add(Vec3f p, Paint c) { return Add(p, V3.Up, new Vec2f(0f, 0f), c); }

        public void Tri(int a, int b, int c) { tri.Add(a); tri.Add(b); tri.Add(c); }

        /// <summary>사각형 a-b-c-d (앞에서 볼 때 시계 방향).</summary>
        public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        /// <summary>다른 메시를 옮겨 붙인다. 뒤집는 변환(크기에 음수)이면 삼각형 방향도 뒤집는다.</summary>
        public MeshData Append(MeshData m, Xform x)
        {
            int start = pos.Count;
            for (int i = 0; i < m.pos.Count; i++) Add(x.Point(m.pos[i]), x.Normal(m.nrm[i]), m.uv[i], m.paint[i]);
            bool flip = x.Det < 0f;
            for (int i = 0; i < m.tri.Count; i += 3)
                Tri(start + m.tri[i], start + m.tri[flip ? i + 2 : i + 1], start + m.tri[flip ? i + 1 : i + 2]);
            return this;
        }

        public MeshData Append(MeshData m) { return Append(m, Xform.Identity); }

        /// <summary>정점의 재질을 자리와 법선에 따라 다시 칠한다.</summary>
        public MeshData Repaint(Func<Vec3f, Vec3f, Paint, Paint> f)
        {
            for (int i = 0; i < pos.Count; i++) paint[i] = f(pos[i], nrm[i], paint[i]);
            return this;
        }

        /// <summary>정점을 옮긴다. 법선은 따로 다시 세워야 한다 (Smooth).</summary>
        public MeshData Warp(Func<Vec3f, Vec3f> f)
        {
            for (int i = 0; i < pos.Count; i++) pos[i] = f(pos[i]);
            return this;
        }

        public void Bounds(out Vec3f min, out Vec3f max)
        {
            min = new Vec3f(float.MaxValue, float.MaxValue, float.MaxValue);
            max = new Vec3f(-float.MaxValue, -float.MaxValue, -float.MaxValue);
            for (int i = 0; i < pos.Count; i++)
            {
                Vec3f p = pos[i];
                if (p.x < min.x) min.x = p.x;
                if (p.y < min.y) min.y = p.y;
                if (p.z < min.z) min.z = p.z;
                if (p.x > max.x) max.x = p.x;
                if (p.y > max.y) max.y = p.y;
                if (p.z > max.z) max.z = p.z;
            }
        }

        /// <summary>
        /// 실제 크기로 만든 모델을, 크기 size를 곱해 그리는 물건에 맞게 줄인다. 물건의 localScale이 size이면 원래 크기로 보인다.
        /// 소품은 전부 이렇게 한 변이 1인 상자에 맞춰 두므로, 크기를 다루는 코드는 상자일 때와 같다.
        /// </summary>
        public MeshData ToUnit(Vec3f size)
        {
            Xform x = Xform.Scale(1f / size.x, 1f / size.y, 1f / size.z);
            for (int i = 0; i < pos.Count; i++)
            {
                pos[i] = x.Point(pos[i]);
                nrm[i] = x.Normal(nrm[i]);
            }
            return this;
        }

        /// <summary>
        /// 법선을 다시 세운다. 한 자리에 모인 면들 가운데 서로의 각이 creaseDeg보다 작은 것끼리만 섞어서,
        /// 둥근 곳은 매끄럽고 모서리는 날이 선다. 면 넓이로 무게를 준다.
        /// </summary>
        public MeshData Smooth(float creaseDeg)
        {
            int triangles = tri.Count / 3;
            var face = new Vec3f[triangles];
            var unit = new Vec3f[triangles];
            var at = new Dictionary<long, List<int>>(pos.Count);
            var keys = new long[pos.Count];
            for (int i = 0; i < pos.Count; i++) keys[i] = Key(pos[i]);
            for (int f = 0; f < triangles; f++)
            {
                Vec3f a = pos[tri[f * 3]], b = pos[tri[f * 3 + 1]], c = pos[tri[f * 3 + 2]];
                face[f] = V3.Cross(V3.Sub(b, a), V3.Sub(c, a));
                unit[f] = V3.Norm(face[f]);
                for (int k = 0; k < 3; k++)
                {
                    long key = keys[tri[f * 3 + k]];
                    List<int> list;
                    if (!at.TryGetValue(key, out list)) at[key] = list = new List<int>(6);
                    list.Add(f);
                }
            }

            float cos = V3.Cos(creaseDeg * V3.Deg);
            var oldPos = pos.ToArray();
            var oldUv = uv.ToArray();
            var oldPaint = paint.ToArray();
            var oldTri = tri.ToArray();
            pos.Clear();
            nrm.Clear();
            uv.Clear();
            paint.Clear();
            var made = new Dictionary<VertexKey, int>(oldPos.Length);
            for (int f = 0; f < triangles; f++)
            {
                for (int k = 0; k < 3; k++)
                {
                    int v = oldTri[f * 3 + k];
                    Vec3f sum = V3.Zero;
                    List<int> list = at[keys[v]];
                    for (int i = 0; i < list.Count; i++)
                        if (V3.Dot(unit[list[i]], unit[f]) >= cos) sum = V3.Add(sum, face[list[i]]);
                    Vec3f n = V3.Len(sum) < 1e-20f ? unit[f] : V3.Norm(sum);
                    var key = new VertexKey(v, n);
                    int index;
                    if (!made.TryGetValue(key, out index)) made[key] = index = Add(oldPos[v], n, oldUv[v], oldPaint[v]);
                    tri[f * 3 + k] = index;
                }
            }
            return this;
        }

        static long Key(Vec3f p)
        {
            // 0.01 mm 격자로 같은 자리를 찾는다
            long x = (long)Math.Round(p.x * 100000.0) & 0x1FFFFF, y = (long)Math.Round(p.y * 100000.0) & 0x1FFFFF, z = (long)Math.Round(p.z * 100000.0) & 0x1FFFFF;
            return x | (y << 21) | (z << 42);
        }

        struct VertexKey : IEquatable<VertexKey>
        {
            readonly int v, n;
            public VertexKey(int v, Vec3f n)
            {
                this.v = v;
                this.n = ((int)Math.Round(n.x * 500f) + 512) | (((int)Math.Round(n.y * 500f) + 512) << 10) | (((int)Math.Round(n.z * 500f) + 512) << 20);
            }
            public bool Equals(VertexKey o) { return v == o.v && n == o.n; }
            public override bool Equals(object o) { return o is VertexKey && Equals((VertexKey)o); }
            public override int GetHashCode() { return unchecked(v * 397 ^ n); }
        }
    }
}
