using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>기본 도형. 전부 실제 크기(m)로 만들고, 법선까지 채워서 돌려준다.</summary>
    public static class Shapes
    {
        /// <summary>
        /// 모서리를 둥글린 상자. 가운데가 원점이다. seg는 둥근 모서리를 나누는 수.
        /// </summary>
        public static MeshData Box(float sx, float sy, float sz, float radius, Paint c, int seg = 2)
        {
            var m = new MeshData();
            float hx = sx * 0.5f, hy = sy * 0.5f, hz = sz * 0.5f;
            radius = Math.Min(radius, Math.Min(hx, Math.Min(hy, hz)));
            int n = radius <= 0f ? 1 : seg * 2 + 1;       // 한 면을 가로로 나눈 수: 모서리 seg칸, 평평한 가운데 1칸, 모서리 seg칸
            for (int face = 0; face < 6; face++)
            {
                int start = m.VertexCount;
                for (int j = 0; j <= n; j++)
                    for (int i = 0; i <= n; i++)
                    {
                        float u = Side(i, n, seg), v = Side(j, n, seg);         // −1~1, 가운데 칸은 안쪽 상자의 끝에서 끝까지
                        Vec3f d = FaceDir(face, u, v);
                        // 안쪽 상자의 점과 거기서 바깥으로 나가는 방향
                        var inner = new Vec3f(Math.Sign(d.x) * (hx - radius), Math.Sign(d.y) * (hy - radius), Math.Sign(d.z) * (hz - radius));
                        Vec3f outward = radius <= 0f ? FaceDir(face, 0f, 0f) : V3.Norm(CornerDir(face, i, j, n, seg));
                        if (radius <= 0f) inner = new Vec3f(d.x * hx, d.y * hy, d.z * hz);
                        m.Add(V3.Mad(inner, outward, radius <= 0f ? 0f : radius), outward, new Vec2f((u + 1f) * 0.5f, (v + 1f) * 0.5f), c);
                    }
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        int a = start + j * (n + 1) + i;
                        m.Quad(a, a + n + 1, a + n + 2, a + 1);
                    }
            }
            return m;
        }

        // 면마다의 축: (u, v)가 오른쪽과 위일 때 앞에서 보아 시계 방향이 되게 고른다
        static Vec3f FaceDir(int face, float u, float v)
        {
            switch (face)
            {
                case 0: return new Vec3f(1f, v, u);
                case 1: return new Vec3f(-1f, v, -u);
                case 2: return new Vec3f(u, 1f, v);
                case 3: return new Vec3f(u, -1f, -v);
                case 4: return new Vec3f(-u, v, 1f);
                default: return new Vec3f(u, v, -1f);
            }
        }

        static float Side(int i, int n, int seg)
        {
            if (n == 1) return i == 0 ? -1f : 1f;
            return i <= seg ? -1f : 1f;                                     // 부호만 쓴다: 모서리의 휘어진 정도는 CornerDir이 정한다
        }

        static Vec3f CornerDir(int face, int i, int j, int n, int seg)
        {
            float u = Lean(i, n, seg), v = Lean(j, n, seg);
            return FaceDir(face, u, v);
        }

        // 가운데로 갈수록 면에 수직(0), 가장자리에서 45°(±1)
        static float Lean(int i, int n, int seg)
        {
            float k = i <= seg ? (seg - i) / (float)seg : (i - seg - 1) / (float)seg;
            float t = (float)Math.Tan(k * Math.PI * 0.25);
            return i <= seg ? -t : t;
        }

        /// <summary>
        /// 물레: 단면 (반지름, 높이)을 y축으로 돌린다. 단면은 아래에서 위로, 바깥쪽을 오른쪽에 두고 적는다.
        /// wobble(각도, 높이)을 주면 반지름에 곱해서 골이나 꽃잎 무늬를 낸다.
        /// </summary>
        public static MeshData Lathe(Vec2f[] profile, int sides, Paint c, float creaseDeg = 35f,
            Func<float, float, float> wobble = null, Func<float, float, Paint> paint = null)
        {
            var m = new MeshData();
            int rows = profile.Length;
            float total = 0f;
            var along = new float[rows];
            for (int j = 1; j < rows; j++)
            {
                total += (profile[j] - profile[j - 1]).Length;
                along[j] = total;
            }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i <= sides; i++)
                {
                    float a = V3.Tau * i / sides;
                    if (i == sides) a = 0f;
                    float r = profile[j].x * (wobble != null ? wobble(a, profile[j].y) : 1f);
                    m.Add(new Vec3f(V3.Cos(a) * r, profile[j].y, V3.Sin(a) * r), V3.Up,
                        new Vec2f(i / (float)sides, total > 0f ? along[j] / total : 0f), paint != null ? paint(a, profile[j].y) : c);
                }
            int w = sides + 1;
            for (int j = 0; j < rows - 1; j++)
                for (int i = 0; i < sides; i++)
                {
                    int a = j * w + i;
                    if (profile[j + 1].x > 1e-6f) m.Tri(a, a + w, a + w + 1);
                    if (profile[j].x > 1e-6f) m.Tri(a, a + w + 1, a + 1);
                }
            return m.Smooth(creaseDeg);
        }

        public static Vec2f[] Profile(params float[] ry)
        {
            var p = new Vec2f[ry.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vec2f(ry[i * 2], ry[i * 2 + 1]);
            return p;
        }

        /// <summary>적은 점을 지나는 매끄러운 단면 (Catmull-Rom). sharp에 넣은 번호의 점은 꺾인 채로 둔다.</summary>
        public static Vec2f[] SmoothProfile(Vec2f[] points, int per, params int[] sharp)
        {
            var outp = new List<Vec2f>();
            for (int i = 0; i < points.Length - 1; i++)
            {
                bool s0 = Array.IndexOf(sharp, i) >= 0, s1 = Array.IndexOf(sharp, i + 1) >= 0;
                Vec2f p1 = points[i], p2 = points[i + 1];
                Vec2f p0 = i == 0 || s0 ? p1 : points[i - 1], p3 = i + 2 >= points.Length || s1 ? p2 : points[i + 2];
                for (int k = 0; k < per; k++) outp.Add(Catmull(p0, p1, p2, p3, k / (float)per));
            }
            outp.Add(points[points.Length - 1]);
            for (int i = 0; i < outp.Count; i++) if (outp[i].x < 0f) outp[i] = new Vec2f(0f, outp[i].y);
            return outp.ToArray();
        }

        static Vec2f Catmull(Vec2f a, Vec2f b, Vec2f c, Vec2f d, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return (b * 2f + (c - a) * t + (a * 2f - b * 5f + c * 4f - d) * t2 + (b * 3f - a - c * 3f + d) * t3) * 0.5f;
        }

        public static Vec3f Catmull(Vec3f a, Vec3f b, Vec3f c, Vec3f d, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return new Vec3f(
                0.5f * (2f * b.x + (c.x - a.x) * t + (2f * a.x - 5f * b.x + 4f * c.x - d.x) * t2 + (3f * b.x - a.x - 3f * c.x + d.x) * t3),
                0.5f * (2f * b.y + (c.y - a.y) * t + (2f * a.y - 5f * b.y + 4f * c.y - d.y) * t2 + (3f * b.y - a.y - 3f * c.y + d.y) * t3),
                0.5f * (2f * b.z + (c.z - a.z) * t + (2f * a.z - 5f * b.z + 4f * c.z - d.z) * t2 + (3f * b.z - a.z - 3f * c.z + d.z) * t3));
        }

        /// <summary>적은 점을 지나는 매끄러운 길.</summary>
        public static Vec3f[] Spline(Vec3f[] points, int per, bool closed = false)
        {
            var outp = new List<Vec3f>();
            int n = points.Length, spans = closed ? n : n - 1;
            for (int i = 0; i < spans; i++)
            {
                Vec3f p1 = points[i], p2 = points[(i + 1) % n];
                Vec3f p0 = closed ? points[(i + n - 1) % n] : (i == 0 ? p1 : points[i - 1]);
                Vec3f p3 = closed ? points[(i + 2) % n] : (i + 2 >= n ? p2 : points[i + 2]);
                for (int k = 0; k < per; k++) outp.Add(Catmull(p0, p1, p2, p3, k / (float)per));
            }
            if (!closed) outp.Add(points[n - 1]);
            return outp.ToArray();
        }

        /// <summary>
        /// 길을 따라가는 관. radius(0~1)는 길의 비율에 따른 굵기, flat은 옆으로 납작한 정도(1이면 원).
        /// up은 납작한 관이 어느 쪽을 보고 서는지 정한다.
        /// </summary>
        public static MeshData Tube(Vec3f[] path, Func<float, float> radius, int sides, bool closed, Paint c,
            float flat = 1f, Vec3f? up = null, bool caps = true, float creaseDeg = 50f, Func<float, float, Paint> paint = null)
        {
            var m = new MeshData();
            int n = path.Length;
            Vec3f side = up ?? V3.Of(0f, 0f, 1f);
            var ring = new int[n];
            float len = 0f;
            var along = new float[n];
            for (int i = 1; i < n; i++) { len += V3.Dist(path[i], path[i - 1]); along[i] = len; }
            Vec3f prev = side;
            for (int i = 0; i < n; i++)
            {
                Vec3f before = path[i > 0 ? i - 1 : (closed ? n - 1 : 0)], after = path[i < n - 1 ? i + 1 : (closed ? 0 : n - 1)];
                Vec3f t = V3.Norm(V3.Sub(after, before));
                // 앞 고리의 옆 방향을 이어받아 관이 꼬이지 않게 한다
                Vec3f b = V3.Mad(prev, t, -V3.Dot(prev, t));
                if (V3.Len(b) < 1e-4f) b = V3.Cross(t, Math.Abs(t.y) > 0.9f ? V3.Of(1f, 0f, 0f) : V3.Up);
                b = V3.Norm(b);
                prev = b;
                Vec3f a = V3.Norm(V3.Cross(b, t));
                float k = len > 0f ? along[i] / len : 0f, r = radius(k);
                ring[i] = m.VertexCount;
                for (int s = 0; s <= sides; s++)
                {
                    float w = V3.Tau * (s % sides) / sides;
                    Vec3f d = V3.Add(V3.Mul(a, V3.Cos(w) * r), V3.Mul(b, V3.Sin(w) * r * flat));
                    m.Add(V3.Add(path[i], d), V3.Up, new Vec2f(s / (float)sides, along[i] / Math.Max(1e-5f, len)), paint != null ? paint(k, w) : c);
                }
            }
            int spans = closed ? n : n - 1;
            for (int i = 0; i < spans; i++)
            {
                int p = ring[i], q = ring[(i + 1) % n];
                for (int s = 0; s < sides; s++) m.Quad(p + s, p + s + 1, q + s + 1, q + s);
            }
            if (!closed && caps)
            {
                Cap(m, path[0], ring[0], sides, true);
                Cap(m, path[n - 1], ring[n - 1], sides, false);
            }
            return m.Smooth(creaseDeg);
        }

        static void Cap(MeshData m, Vec3f center, int ring, int sides, bool start)
        {
            int c = m.Add(center, m.paint[ring]);
            for (int s = 0; s < sides; s++)
            {
                if (start) m.Tri(c, ring + s + 1, ring + s);
                else m.Tri(c, ring + s, ring + s + 1);
            }
        }

        public static MeshData Tube(Vec3f[] path, float radius, int sides, bool closed, Paint c) { return Tube(path, k => radius, sides, closed, c); }

        /// <summary>곧은 막대 (양 끝 모서리를 조금 깎는다).</summary>
        public static MeshData Rod(Vec3f from, Vec3f to, float radius, int sides, Paint c)
        {
            float h = V3.Dist(from, to), b = Math.Min(radius * 0.3f, h * 0.25f);
            MeshData m = Lathe(Profile(0f, 0f, radius - b, 0f, radius, b, radius, h - b, radius - b, h, 0f, h), sides, c, 30f);
            return new MeshData().Append(m, Xform.Move(from) * Xform.YTo(V3.Sub(to, from)));
        }

        /// <summary>xz 평면에 누운 고리.</summary>
        public static MeshData Torus(float radius, float wire, int around, int sides, Paint c)
        {
            var path = new Vec3f[around];
            for (int i = 0; i < around; i++) path[i] = new Vec3f(V3.Cos(V3.Tau * i / around) * radius, 0f, V3.Sin(V3.Tau * i / around) * radius);
            return Tube(path, k => wire, sides, true, c, 1f, V3.Up);
        }

        /// <summary>사슬 고리 하나: xy 평면에서 y로 길쭉한 경기장 모양.</summary>
        public static MeshData Link(float length, float width, float wire, int around, int sides, Paint c)
        {
            float r = (width - wire * 2f) * 0.5f, straight = Math.Max(0f, length * 0.5f - wire - r);
            var path = new Vec3f[around];
            for (int i = 0; i < around; i++)
            {
                float a = V3.Tau * (i + 0.5f) / around;
                path[i] = new Vec3f(V3.Cos(a) * r, V3.Sin(a) * r + (V3.Sin(a) > 0f ? straight : -straight), 0f);
            }
            return Tube(path, k => wire, sides, true, c, 1f, V3.Of(0f, 0f, 1f));
        }

        /// <summary>두 점 사이를 고리로 잇는 사슬. 고리는 하나 걸러 90°씩 돌아 있다.</summary>
        public static MeshData Chain(Vec3f from, Vec3f to, float linkLength, float linkWidth, float wire, int around, int sides, Paint c)
        {
            var m = new MeshData();
            float pitch = linkLength - wire * 2.2f, len = V3.Dist(from, to);
            int n = Math.Max(1, (int)Math.Round(len / pitch));
            float step = len / n;
            MeshData link = Link(linkLength * step / pitch, linkWidth, wire, around, sides, c);
            Xform turn = Xform.YTo(V3.Sub(to, from));
            for (int i = 0; i < n; i++)
                m.Append(link, Xform.Move(V3.Lerp(from, to, (i + 0.5f) / n)) * turn * Xform.RotY(i % 2 == 0 ? 12f : 98f));
            return m;
        }

        public static MeshData Ball(float rx, float ry, float rz, int sides, Paint c)
        {
            int rows = Math.Max(4, sides / 2);
            var p = new Vec2f[rows + 1];
            for (int i = 0; i <= rows; i++)
            {
                float a = V3.Pi * i / rows;
                p[i] = new Vec2f(i == 0 || i == rows ? 0f : V3.Sin(a), -V3.Cos(a));
            }
            MeshData m = Lathe(p, sides, c, 180f);
            return new MeshData().Append(m, Xform.Scale(rx, ry, rz));
        }

        /// <summary>
        /// 외곽선을 z 방향으로 뽑아낸 판. 외곽선은 앞(−z)에서 볼 때 시계 방향으로 적는다. bevel만큼 앞뒤 모서리를 깎는다.
        /// </summary>
        public static MeshData Plate(Vec2f[] outline, float depth, float bevel, Paint c, float creaseDeg = 30f)
        {
            var m = new MeshData();
            int n = outline.Length;
            Vec2f[] inner = bevel > 0f ? Inset(outline, bevel) : outline;
            float h = depth * 0.5f;
            int front = m.VertexCount;
            for (int i = 0; i < n; i++) m.Add(new Vec3f(inner[i].x, inner[i].y, -h), c);
            int back = m.VertexCount;
            for (int i = 0; i < n; i++) m.Add(new Vec3f(inner[i].x, inner[i].y, h), c);
            List<int> ears = Triangulate(inner);
            for (int i = 0; i < ears.Count; i += 3)
            {
                m.Tri(front + ears[i], front + ears[i + 1], front + ears[i + 2]);
                m.Tri(back + ears[i], back + ears[i + 2], back + ears[i + 1]);
            }
            int f1 = m.VertexCount;
            for (int i = 0; i < n; i++) m.Add(new Vec3f(outline[i].x, outline[i].y, -h + bevel), c);
            int b1 = m.VertexCount;
            for (int i = 0; i < n; i++) m.Add(new Vec3f(outline[i].x, outline[i].y, h - bevel), c);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                if (bevel > 0f)
                {
                    m.Quad(front + i, f1 + i, f1 + j, front + j);
                    m.Quad(b1 + i, back + i, back + j, b1 + j);
                }
                m.Quad(f1 + i, b1 + i, b1 + j, f1 + j);
            }
            return m.Smooth(creaseDeg);
        }

        static Vec2f[] Inset(Vec2f[] p, float d)
        {
            int n = p.Length;
            var o = new Vec2f[n];
            for (int i = 0; i < n; i++)
            {
                Vec2f a = p[(i + n - 1) % n], b = p[i], c = p[(i + 1) % n];
                Vec2f e1 = b - a, e2 = c - b;
                float l1 = Math.Max(1e-9f, e1.Length), l2 = Math.Max(1e-9f, e2.Length);
                // 시계 방향 외곽선의 안쪽은 진행 방향의 오른쪽이다
                var n1 = new Vec2f(e1.y / l1, -e1.x / l1);
                var n2 = new Vec2f(e2.y / l2, -e2.x / l2);
                Vec2f s = n1 + n2;
                float k = Math.Max(0.35f, (1f + n1.x * n2.x + n1.y * n2.y) * 0.5f);
                o[i] = b + s * (d * 0.5f / k);
            }
            return o;
        }

        /// <summary>시계 방향 다각형을 귀 자르기로 나눈다.</summary>
        public static List<int> Triangulate(Vec2f[] p)
        {
            var outp = new List<int>();
            var left = new List<int>();
            for (int i = 0; i < p.Length; i++) left.Add(i);
            int guard = p.Length * p.Length + 8;
            while (left.Count > 3 && guard-- > 0)
            {
                bool cut = false;
                for (int i = 0; i < left.Count; i++)
                {
                    int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                    if (Area(p[a], p[b], p[c]) >= -1e-14f) continue;            // 시계 방향이면 음수
                    bool blocked = false;
                    for (int k = 0; k < left.Count && !blocked; k++)
                    {
                        int q = left[k];
                        if (q == a || q == b || q == c) continue;
                        blocked = Area(p[a], p[b], p[q]) <= 0f && Area(p[b], p[c], p[q]) <= 0f && Area(p[c], p[a], p[q]) <= 0f;
                    }
                    if (blocked) continue;
                    outp.Add(a); outp.Add(b); outp.Add(c);
                    left.RemoveAt(i);
                    cut = true;
                    break;
                }
                if (!cut) break;
            }
            if (left.Count == 3) { outp.Add(left[0]); outp.Add(left[1]); outp.Add(left[2]); }
            return outp;
        }

        static float Area(Vec2f a, Vec2f b, Vec2f c) { return (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); }

        /// <summary>(u, v) 0~1을 자리로 옮기는 면. 위(+y)에서 볼 때 앞면이다.</summary>
        public static MeshData Sheet(int nu, int nv, Func<float, float, Vec3f> at, Func<float, float, Paint> paint, float creaseDeg = 60f, bool twoSided = false)
        {
            var m = new MeshData();
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float u = i / (float)nu, v = j / (float)nv;
                    m.Add(at(u, v), V3.Up, new Vec2f(u, v), paint(u, v));
                }
            int w = nu + 1;
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = j * w + i;
                    m.Quad(a, a + w, a + w + 1, a + 1);
                }
            m.Smooth(creaseDeg);
            if (!twoSided) return m;
            var both = new MeshData().Append(m);
            int start = both.VertexCount;
            for (int i = 0; i < m.VertexCount; i++) both.Add(V3.Mad(m.pos[i], m.nrm[i], -0.0004f), V3.Mul(m.nrm[i], -1f), m.uv[i], m.paint[i]);
            for (int i = 0; i < m.tri.Count; i += 3) both.Tri(start + m.tri[i], start + m.tri[i + 2], start + m.tri[i + 1]);
            return both;
        }
    }
}
