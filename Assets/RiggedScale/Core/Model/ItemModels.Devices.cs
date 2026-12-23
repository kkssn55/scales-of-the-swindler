using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    // 자석과 장치: 자석 넷, 수동 드릴, C4
    // 등이 거의 바로 위에서 비추어 곧게 선 앞면은 어둡다. 그래서 보여 줄 면은 뒤로 눕히거나 모서리를 크게 깎아 빛을 받게 한다.
    public static partial class ItemModels
    {
        const float DeviceFloor = -ItemHeight * 0.5f;           // 상자의 바닥: 모델이 접시에 닿는 높이

        // ───── 이 파일의 도구 ─────

        /// <summary>둥글린 네모 단면 한 장: 가운데, 두 축, 절반 크기, 모서리 반지름, 평평한 변의 배부름, 재질.</summary>
        struct DeviceRow
        {
            public Vec3f c, a, b;
            public float ha, hb, r, crown;
            public Paint paint;
        }

        static DeviceRow DeviceRowAt(Vec3f c, Vec3f a, Vec3f b, float ha, float hb, float r, Paint paint)
        {
            return new DeviceRow { c = c, a = a, b = b, ha = ha, hb = hb, r = r, paint = paint };
        }

        /// <summary>xz 평면에 누운 단면 (상자를 아래에서 위로 쌓을 때).</summary>
        static DeviceRow DeviceFlat(float x, float y, float z, float hx, float hz, float r, Paint paint)
        {
            return DeviceRowAt(V3.Of(x, y, z), V3.Of(1f, 0f, 0f), V3.Of(0f, 0f, 1f), hx, hz, r, paint);
        }

        /// <summary>
        /// 둥글린 네모 단면들을 차례로 이어 붙인다. 나아가는 방향은 b × a 여야 바깥이 앞면이 된다.
        /// seg는 모서리 하나를 나누는 수, na와 nb는 a쪽과 b쪽 평평한 변을 나누는 수. 양 끝은 막는다.
        /// </summary>
        static MeshData DeviceLoft(List<DeviceRow> rows, int seg, int na, int nb, float creaseDeg)
        {
            var m = new MeshData();
            int per = 0;
            for (int j = 0; j < rows.Count; j++)
            {
                DeviceRow q = rows[j];
                float r = Math.Min(q.r, Math.Min(q.ha, q.hb)), xa = q.ha - r, xb = q.hb - r;
                int start = m.VertexCount;
                for (int side = 0; side < 4; side++)
                {
                    float sa = side == 0 || side == 3 ? 1f : -1f, sb = side < 2 ? 1f : -1f;
                    float ea = 0f, eb = 0f;
                    for (int i = 0; i <= seg; i++)
                    {
                        float w = (side + i / (float)seg) * 90f * V3.Deg;
                        ea = sa * xa + V3.Cos(w) * r;
                        eb = sb * xb + V3.Sin(w) * r;
                        m.Add(V3.Mad(V3.Mad(q.c, q.a, ea), q.b, eb), q.paint);
                    }
                    // 다음 모서리까지의 평평한 변
                    int cut = side % 2 == 0 ? na : nb;
                    float ta = side == 0 ? -xa : (side == 1 ? -q.ha : (side == 2 ? xa : q.ha));
                    float tb = side == 0 ? q.hb : (side == 1 ? -xb : (side == 2 ? -q.hb : xb));
                    for (int i = 1; i < cut; i++)
                    {
                        // 살짝 배부른 면은 등빛이 고이지 않고 흐른다
                        float t = i / (float)cut, puff = 4f * t * (1f - t) * q.crown;
                        float pa = V3.Mix(ea, ta, t) + (side == 1 ? -puff : (side == 3 ? puff : 0f)), pb = V3.Mix(eb, tb, t) + (side == 0 ? puff : (side == 2 ? -puff : 0f));
                        m.Add(V3.Mad(V3.Mad(q.c, q.a, pa), q.b, pb), q.paint);
                    }
                }
                per = m.VertexCount - start;
            }
            int last = (rows.Count - 1) * per;
            for (int j = 0; j < rows.Count - 1; j++)
                for (int i = 0; i < per; i++)
                {
                    int a = j * per + i, b = j * per + (i + 1) % per;
                    m.Quad(a, a + per, b + per, b);
                }
            int low = m.Add(rows[0].c, rows[0].paint), top = m.Add(rows[rows.Count - 1].c, rows[rows.Count - 1].paint);
            for (int i = 0; i < per; i++)
            {
                m.Tri(low, i, (i + 1) % per);
                m.Tri(top, last + (i + 1) % per, last + i);
            }
            return m.Smooth(creaseDeg);
        }

        /// <summary>
        /// 면에 무늬를 박아 넣는 칼. field(자리)가 문턱을 넘는 선을 따라 삼각형을 잘라 안쪽만 다시 칠하므로 칠의 경계가 또렷하다.
        /// field는 대략 경계까지의 거리(m)이고 양수가 안쪽이다. 법선은 이미 세워 둔 것을 잇는다. Refine을 한 번 부른 뒤 Cut을 문턱을 높여 가며 부른다.
        /// </summary>
        sealed class DeviceKnife
        {
            readonly MeshData m;
            readonly Func<Vec3f, float> field;
            readonly List<float> f;
            readonly Dictionary<long, int> made = new Dictionary<long, int>();
            float level;

            public DeviceKnife(MeshData m, Func<Vec3f, float> field)
            {
                this.m = m;
                this.field = field;
                f = new List<float>(m.VertexCount * 2);
                for (int i = 0; i < m.VertexCount; i++) f.Add(field(m.pos[i]));
            }

            /// <summary>경계가 지나는 곳만 변이 fine보다 짧아질 때까지 나눈다. 나눌지는 변의 두 끝만 보고 정하므로 이웃과 틈이 생기지 않는다.</summary>
            public DeviceKnife Refine(float fine)
            {
                for (int pass = 0; pass < 6; pass++)
                {
                    made.Clear();
                    var next = new List<int>(m.tri.Count * 2);
                    for (int i = 0; i < m.tri.Count; i += 3)
                    {
                        int a = m.tri[i], b = m.tri[i + 1], c = m.tri[i + 2];
                        int ab = Halve(a, b, fine), bc = Halve(b, c, fine), ca = Halve(c, a, fine);
                        int cuts = (ab >= 0 ? 1 : 0) + (bc >= 0 ? 1 : 0) + (ca >= 0 ? 1 : 0);
                        // 나뉜 변이 앞에 오게 돌려 놓는다: 하나면 ab, 둘이면 ab와 bc
                        while ((cuts == 1 && ab < 0) || (cuts == 2 && ca >= 0))
                        {
                            int t = a; a = b; b = c; c = t;
                            t = ab; ab = bc; bc = ca; ca = t;
                        }
                        switch (cuts)
                        {
                            case 0: Push(next, a, b, c); break;
                            case 1: Push(next, a, ab, c); Push(next, ab, b, c); break;
                            case 2: Push(next, ab, b, bc); Push(next, a, ab, bc); Push(next, a, bc, c); break;
                            default: Push(next, a, ab, ca); Push(next, ab, b, bc); Push(next, ca, bc, c); Push(next, ab, bc, ca); break;
                        }
                    }
                    bool done = next.Count == m.tri.Count;
                    Replace(next);
                    if (done) break;
                }
                return this;
            }

            /// <summary>field가 at인 선을 따라 자르고 안쪽을 ink로 칠한다. 안쪽 삼각형은 새 정점을 쓰므로 색이 번지지 않는다.</summary>
            public DeviceKnife Cut(float at, Func<Vec3f, Vec3f, Paint, Paint> ink)
            {
                level = at;
                made.Clear();
                var outside = new List<int>(m.tri.Count);
                var inside = new List<int>();
                for (int i = 0; i < m.tri.Count; i += 3)
                {
                    int a = m.tri[i], b = m.tri[i + 1], c = m.tri[i + 2];
                    int plus = (f[a] > level ? 1 : 0) + (f[b] > level ? 1 : 0) + (f[c] > level ? 1 : 0);
                    if (plus == 0) { Push(outside, a, b, c); continue; }
                    if (plus == 3) { Push(inside, a, b, c); continue; }
                    bool lone = plus == 1;                          // 혼자 다른 쪽에 있는 정점을 a로 돌려 놓는다
                    while (f[a] > level != lone) { int t = a; a = b; b = c; c = t; }
                    int p = Cross(a, b), q = Cross(a, c);
                    Push(lone ? inside : outside, a, p, q);
                    Push(lone ? outside : inside, p, b, c);
                    Push(lone ? outside : inside, p, c, q);
                }
                var inked = new int[m.VertexCount];
                for (int i = 0; i < inside.Count; i++)
                {
                    int v = inside[i];
                    if (inked[v] == 0)
                    {
                        inked[v] = 1 + m.Add(m.pos[v], m.nrm[v], m.uv[v], ink(m.pos[v], m.nrm[v], m.paint[v]));
                        f.Add(f[v]);
                    }
                    outside.Add(inked[v] - 1);
                }
                Replace(outside);
                return this;
            }

            void Replace(List<int> tri) { m.tri.Clear(); m.tri.AddRange(tri); }
            static void Push(List<int> tri, int a, int b, int c) { tri.Add(a); tri.Add(b); tri.Add(c); }

            int Halve(int a, int b, float fine)
            {
                float len = V3.Dist(m.pos[a], m.pos[b]), fa = f[a], fb = f[b];
                if (len <= fine || (fa > 0f == fb > 0f && Math.Min(Math.Abs(fa), Math.Abs(fb)) > len)) return -1;    // 짧거나, 경계가 닿지 않을 만큼 멀다
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                int v;
                if (made.TryGetValue(key, out v)) return v;
                Vec3f mid = V3.Mul(V3.Add(m.pos[a], m.pos[b]), 0.5f);
                float at = field(mid);
                v = -1;
                if (at > 0f != fa > 0f || at > 0f != fb > 0f || Math.Abs(at) < len * 0.3f)
                {
                    v = m.Add(mid, V3.Norm(V3.Add(m.nrm[a], m.nrm[b])), (m.uv[a] + m.uv[b]) * 0.5f, Paint.Lerp(m.paint[a], m.paint[b], 0.5f));
                    f.Add(at);
                }
                return made[key] = v;
            }

            int Cross(int a, int b)
            {
                if (a > b) { int s = a; a = b; b = s; }
                long key = ((long)a << 32) | (uint)b;
                int v;
                if (made.TryGetValue(key, out v)) return v;
                // 경계가 휘어 있어도 그 위에 놓이게 두 번 좁힌다
                float lo = 0f, hi = 1f, flo = f[a] - level, fhi = f[b] - level, k = 0.5f;
                for (int i = 0; i < 3; i++)
                {
                    k = V3.Mix(lo, hi, V3.Clamp(flo / (flo - fhi), 0.02f, 0.98f));
                    if (i == 2) break;
                    float at = field(V3.Lerp(m.pos[a], m.pos[b], k)) - level;
                    if (at > 0f == flo > 0f) { lo = k; flo = at; }
                    else { hi = k; fhi = at; }
                }
                v = m.Add(V3.Lerp(m.pos[a], m.pos[b], k), V3.Norm(V3.Lerp(m.nrm[a], m.nrm[b], k)), m.uv[a] * (1f - k) + m.uv[b] * k, Paint.Lerp(m.paint[a], m.paint[b], k));
                f.Add(level);
                return made[key] = v;
            }
        }

        /// <summary>모델을 상자의 바닥에 내려놓고 가로세로 가운데에 맞춘다.</summary>
        static MeshData DeviceSettle(MeshData m)
        {
            Vec3f lo, hi;
            m.Bounds(out lo, out hi);
            float dx = -(lo.x + hi.x) * 0.5f, dy = DeviceFloor - lo.y, dz = -(lo.z + hi.z) * 0.5f;
            return m.Warp(p => V3.Of(p.x + dx, p.y + dy, p.z + dz));
        }

        /// <summary>글자의 한 획: 점을 잇는 띠를 도톰하게 돋운다. xy 평면에 서고 앞면은 −z, 뒤는 막지 않는다 (면에 묻어 쓴다).</summary>
        static MeshData DeviceStroke(Vec2f[] line, float width, float depth, float bevel, Paint c)
        {
            var m = new MeshData();
            int n = line.Length;
            float h = width * 0.5f, z = -depth * 0.5f;
            for (int j = -1; j <= n; j++)
            {
                // 양 끝은 한 줄을 더 두어 비스듬히 깎는다
                int i = Math.Max(0, Math.Min(n - 1, j));
                Vec2f d = line[Math.Min(n - 1, i + 1)] - line[Math.Max(0, i - 1)];
                d = d * (1f / Math.Max(1e-9f, d.Length));
                var right = new Vec2f(d.y, -d.x);
                bool end = j < 0 || j == n;
                Vec2f at = line[i] + d * (j == 0 ? bevel : (j == n - 1 ? -bevel : 0f));
                float front = end ? z + bevel : z;
                for (int k = 0; k < 6; k++)
                {
                    float x = k < 2 ? -h : (k == 2 ? -h + bevel : (k == 3 ? h - bevel : h));
                    Vec2f p = at + right * x;
                    m.Add(V3.Of(p.x, p.y, k == 0 || k == 5 ? -z : (k == 1 || k == 4 ? z + bevel : front)), c);
                }
            }
            for (int j = 0; j <= n; j++)
                for (int k = 0; k < 5; k++)
                {
                    int a = j * 6 + k;
                    m.Quad(a, a + 6, a + 7, a + 1);
                }
            int e = (n + 1) * 6;
            m.Quad(0, 1, 4, 5);
            m.Quad(e + 5, e + 4, e + 1, e);
            return m.Smooth(38f);
        }

        static Vec2f[] DeviceCurve(int per, params float[] xy)
        {
            var points = new Vec3f[xy.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = V3.Of(xy[i * 2], xy[i * 2 + 1], 0f);
            Vec3f[] path = Shapes.Spline(points, per);
            var o = new Vec2f[path.Length];
            for (int i = 0; i < o.Length; i++) o[i] = new Vec2f(path[i].x, path[i].y);
            return o;
        }

        /// <summary>극을 적은 돋을새김 글자 N과 S. h는 글자의 높이.</summary>
        static MeshData DevicePoleMark(bool north, float h, float depth, Paint c)
        {
            float w = h * 0.36f, t = h * 0.21f, y = h * 0.5f;
            if (north)
            {
                var o = new[]
                {
                    new Vec2f(-w, -y), new Vec2f(-w, y), new Vec2f(-w + t * 1.12f, y), new Vec2f(w - t, -y + t * 1.55f), new Vec2f(w - t, y),
                    new Vec2f(w, y), new Vec2f(w, -y), new Vec2f(w - t * 1.12f, -y), new Vec2f(-w + t, y - t * 1.55f), new Vec2f(-w + t, -y),
                };
                return Shapes.Plate(o, depth, depth * 0.3f, c);
            }
            y -= t * 0.5f;
            w -= t * 0.35f;
            return DeviceStroke(DeviceCurve(3, w, y * 0.52f, w * 0.50f, y * 0.96f, -w * 0.45f, y * 0.97f, -w, y * 0.50f, -w * 0.45f, y * 0.10f,
                w * 0.45f, -y * 0.10f, w, -y * 0.50f, w * 0.45f, -y * 0.97f, -w * 0.50f, -y * 0.96f, -w, -y * 0.52f), t, depth, depth * 0.3f, c);
        }

        /// <summary>칠이 벗겨진 자리 하나: 가운데, 길쭉한 방향, 반지름, 길쭉한 정도.</summary>
        struct DeviceChip
        {
            public Vec3f at, along;
            public float r, stretch;
        }

        static DeviceChip DeviceChipAt(Vec3f at, Vec3f along, float r, float stretch)
        {
            return new DeviceChip { at = at, along = V3.Norm(along), r = r, stretch = stretch };
        }

        /// <summary>벗겨진 자리의 가장자리까지의 거리 (양수가 벗겨진 곳). 가장자리는 잡음으로 들쭉날쭉하게 뜯는다.</summary>
        static float DeviceChipField(List<DeviceChip> chips, Vec3f p)
        {
            float best = -1f;
            for (int i = 0; i < chips.Count; i++)
            {
                DeviceChip c = chips[i];
                Vec3f d = V3.Sub(p, c.at);
                float along = V3.Dot(d, c.along), k = 1f - 1f / (c.stretch * c.stretch);
                best = Math.Max(best, c.r - (float)Math.Sqrt(Math.Max(0f, V3.Dot(d, d) - along * along * k)));
            }
            if (best < -0.0012f) return best;                   // 먼 곳은 뜯어도 닿지 않는다
            return best + (Noise.At(p.x * 720f + 5.3f, p.y * 720f + 2.9f, p.z * 720f) - 0.5f) * 0.0019f;
        }

        /// <summary>칠을 벗긴다: 거뭇하게 녹슨 가장자리와 그 안쪽의 맨 쇠.</summary>
        static MeshData DeviceWear(MeshData m, float fine, Func<Vec3f, float> field)
        {
            new DeviceKnife(m, field).Refine(fine)
                .Cut(0f, (p, n, c) => Paint.Of(0.17f, 0.075f, 0.05f, 0.2f, 0.66f).Cavity(0.75f))
                .Cut(0.00034f, (p, n, c) => Paint.Of(0.52f, 0.50f, 0.48f, 1f, 0.40f));
            return m;
        }

        /// <summary>가는 흠집: 면 위에 얹은 길쭉한 마름모. n은 면의 법선.</summary>
        static void DeviceScratch(MeshData m, Vec3f from, Vec3f to, float width, Vec3f n, Paint c)
        {
            Vec3f side = V3.Norm(V3.Cross(n, V3.Sub(to, from))), mid = V3.Lerp(from, to, 0.42f);
            int a = m.Add(from, n, new Vec2f(0f, 0f), c);
            m.Add(V3.Mad(mid, side, width * 0.5f), n, new Vec2f(0f, 1f), c);
            m.Add(to, n, new Vec2f(1f, 1f), c);
            m.Add(V3.Mad(mid, side, -width * 0.5f), n, new Vec2f(1f, 0f), c);
            m.Quad(a, a + 1, a + 2, a + 3);
        }

        /// <summary>육각 머리 볼트: 머리가 from, 나사산이 난 끝이 to.</summary>
        static MeshData DeviceBolt(Vec3f from, Vec3f to, float r, Paint c)
        {
            float len = V3.Dist(from, to), head = r * 1.35f;
            var m = new MeshData();
            m.Append(Shapes.Lathe(Shapes.Profile(0f, 0f, r * 1.75f, 0f, r * 2.05f, head * 0.18f, r * 2.05f, head, r * 1.0f, head), 6, c, 25f));
            var p = new List<Vec2f> { new Vec2f(r, head), new Vec2f(r, len * 0.40f) };
            const int turns = 9;
            for (int i = 0; i < turns; i++)
            {
                float y = V3.Mix(len * 0.42f, len - r * 0.5f, i / (float)turns), step = (len * 0.58f - r * 0.5f) / turns;
                p.Add(new Vec2f(r * 0.80f, y));
                p.Add(new Vec2f(r * 1.04f, y + step * 0.5f));
            }
            p.Add(new Vec2f(r * 0.72f, len));
            p.Add(new Vec2f(0f, len));
            m.Append(Shapes.Lathe(p.ToArray(), 9, c, 50f, null, (a, y) => y > len * 0.42f ? c.Cavity(0.75f) : c));
            return new MeshData().Append(m, Xform.Move(from) * Xform.YTo(V3.Sub(to, from)));
        }

        // ───── 자석 ─────

        const float MagnetBend = 0.0166f, MagnetLeg = 0.0262f, MagnetTip = 0.0112f;     // 굽은 곳의 반지름(단면 가운데), 다리 길이, 맨 쇠 끝의 길이
        const float MagnetHalf = 0.0064f, MagnetCoat = 0.00045f;                       // 쇠의 절반 두께, 칠의 두께

        /// <summary>
        /// 붉은 말굽 자석. 뒤로 비스듬히 누워서 U자와 두 쇠 끝이 등빛을 받는다. 등 뒤에는 달라붙은 볼트 둘이 받침 다리가 되고,
        /// 두 극에는 쇳가루가 곤두서 있다. 모서리의 칠은 벗겨져 쇠가 드러났다.
        /// </summary>
        static MeshData Magnet()
        {
            MeshData body = MagnetBody();
            Paint white = Paint.Of(0.74f, 0.68f, 0.56f, 0f, 0.42f);
            for (int side = -1; side <= 1; side += 2)
                body.Append(DevicePoleMark(side < 0, 0.0084f, 0.0014f, white), Xform.Move(side * MagnetBend, MagnetLeg - MagnetTip - 0.0066f, -MagnetHalf - MagnetCoat - 0.0004f));
            MagnetFilings(body);

            Xform pose = Xform.RotY(10f) * Xform.RotX(46f);
            var m = new MeshData().Append(body, pose);
            Vec3f lo, hi;
            m.Bounds(out lo, out hi);
            // 받침이 된 볼트: 다리의 등에 붙어 접시까지 내려온다
            Paint bolt = Paint.Of(0.42f, 0.38f, 0.35f, 1f, 0.46f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vec3f from = pose.Point(V3.Of(side * MagnetBend, 0.0175f, MagnetHalf + 0.0006f)), dir = V3.Norm(V3.Of(side * 0.10f, -1f, 0.34f));
                m.Append(DeviceBolt(from, V3.Mad(from, dir, (from.y - lo.y - 0.0008f) / -dir.y), 0.0022f, bolt));
            }
            return DeviceSettle(m);
        }

        // 자석의 몸을 제 좌표(xy 평면의 U자, 끝이 +y)로 만든다
        static MeshData MagnetBody()
        {
            Paint steel = Paint.Of(0.72f, 0.72f, 0.73f, 1f, 0.27f);
            var rows = new List<DeviceRow>();
            float top = MagnetLeg, line = MagnetLeg - MagnetTip;
            // 왼쪽 끝에서 내려가 굽은 곳을 돌아 오른쪽 끝으로 올라간다
            float[] y = { top, top - 0.0004f, top - 0.0013f, line, line + 0.00005f, line - 0.00035f, line - 0.0050f, line - 0.0100f };
            float[] grow = { -0.0013f, -0.0004f, 0f, 0f, 0.00022f, MagnetCoat, MagnetCoat, MagnetCoat };
            for (int i = 0; i < y.Length; i++) rows.Add(MagnetRow(-1f, y[i], 0f, grow[i], i < 4 ? steel : MagnetRed(y[i])));
            const int bend = 24;
            for (int i = 0; i <= bend; i++) rows.Add(MagnetRow(0f, 0f, 180f + 180f * i / bend, MagnetCoat, MagnetRed(-V3.Sin(V3.Pi * i / bend) * MagnetBend)));
            for (int i = y.Length - 1; i >= 0; i--) rows.Add(MagnetRow(1f, y[i], 0f, grow[i], i < 4 ? steel : MagnetRed(y[i])));
            MeshData m = DeviceLoft(rows, 3, 3, 3, 42f);

            // 벗겨진 자리: 부딪히기 쉬운 앞쪽 모서리와 쇠 끝의 경계에 모은다
            var chips = new List<DeviceChip>();
            MagnetNick(chips, 0f, 203f, 1f, -1f, 0.0013f);
            MagnetNick(chips, 0f, 238f, 1f, -1f, 0.0008f);
            MagnetNick(chips, 0f, 288f, 1f, -1f, 0.0017f);
            MagnetNick(chips, 0f, 326f, 1f, -1f, 0.0010f);
            MagnetNick(chips, 0f, 254f, -1f, -1f, 0.0009f);
            MagnetNick(chips, 0f, 316f, -1f, -1f, 0.0012f);
            MagnetNick(chips, -1f, line - 0.0010f, 1f, -1f, 0.0016f);
            MagnetNick(chips, -1f, 0.0050f, -1f, -1f, 0.0009f);
            MagnetNick(chips, 1f, line - 0.0004f, -1f, -1f, 0.0012f);
            MagnetNick(chips, 1f, 0.0062f, 1f, -1f, 0.0019f);
            MagnetNick(chips, 1f, 0.0098f, -1f, -1f, 0.0014f);
            MagnetNick(chips, -1f, 0.0040f, 1f, 1f, 0.0016f);
            MagnetNick(chips, 0f, 270f, 1f, 1f, 0.0018f);
            DeviceWear(m, 0.0012f, p => Math.Min(line - 0.00005f - p.y, DeviceChipField(chips, p)));

            // 앞면의 흠집
            Paint bare = Paint.Of(0.58f, 0.40f, 0.36f, 0.6f, 0.40f);
            float z = -MagnetHalf - MagnetCoat - 0.00031f;
            DeviceScratch(m, V3.Of(-0.0085f, -0.0128f, z), V3.Of(0.0006f, -0.0165f, z), 0.00030f, V3.Of(0f, 0f, -1f), bare);
            DeviceScratch(m, V3.Of(-0.0070f, -0.0142f, z), V3.Of(-0.0005f, -0.0174f, z), 0.00022f, V3.Of(0f, 0f, -1f), bare);
            DeviceScratch(m, V3.Of(0.0154f, 0.0036f, z), V3.Of(0.0172f, -0.0030f, z), 0.00026f, V3.Of(0f, 0f, -1f), bare);
            return m;
        }

        // 아래로 갈수록 손때가 앉아 어두워지는 붉은 칠
        static Paint MagnetRed(float y)
        {
            float line = MagnetLeg - MagnetTip;
            return Paint.Lerp(Paint.Of(0.47f, 0.020f, 0.020f, 0f, 0.24f), Paint.Of(0.33f, 0.012f, 0.016f, 0f, 0.30f), V3.Step(0.010f, -0.020f, y)).Cavity(y > line - 0.0002f ? 0.6f : 1f);
        }

        static DeviceRow MagnetRow(float side, float y, float deg, float grow, Paint c)
        {
            Vec3f at, outward;
            MagnetPath(side, side != 0f ? y : deg, out at, out outward);
            DeviceRow q = DeviceRowAt(at, outward, V3.Of(0f, 0f, 1f), MagnetHalf + grow, MagnetHalf + grow, 0.0021f, c);
            q.crown = 0.00030f;
            return q;
        }

        // 단면의 가운데와 바깥 방향. side가 −1과 1이면 다리의 높이, 0이면 굽은 곳의 각도로 자리를 고른다
        static void MagnetPath(float side, float v, out Vec3f at, out Vec3f outward)
        {
            if (side != 0f) { at = V3.Of(side * MagnetBend, v, 0f); outward = V3.Of(side, 0f, 0f); }
            else { outward = V3.Of(V3.Cos(v * V3.Deg), V3.Sin(v * V3.Deg), 0f); at = V3.Mul(outward, MagnetBend); }
        }

        // 단면의 네 모서리 가운데 하나(a: 바깥 1, 안쪽 −1 / b: 앞 −1, 뒤 1)에 벗겨진 자리를 둔다
        static void MagnetNick(List<DeviceChip> chips, float side, float v, float a, float b, float r)
        {
            Vec3f at, outward;
            MagnetPath(side, v, out at, out outward);
            const float half = MagnetHalf + MagnetCoat - 0.0006f;
            chips.Add(DeviceChipAt(V3.Of(at.x + outward.x * a * half, at.y + outward.y * a * half, b * half), V3.Of(-outward.y, outward.x, 0f), r, 1.9f));
        }

        // 극의 모서리에 곤두선 쇳가루: 자력선을 따라 뭉치로 뻗고, 뭉치마다 끝이 모인다
        static void MagnetFilings(MeshData m)
        {
            var rng = new XorShift32(41);
            Paint c = Paint.Of(0.17f, 0.16f, 0.16f, 0.9f, 0.45f);
            for (int side = -1; side <= 1; side += 2)
                for (int tuft = 0; tuft < 15; tuft++)
                {
                    float a = (tuft + rng.NextFloat() * 0.7f) / 15f * V3.Tau, u = V3.Cos(a), v = V3.Sin(a), k = 0.93f / Math.Max(Math.Abs(u), Math.Abs(v));
                    Vec3f root = V3.Of(side * MagnetBend + u * k * MagnetHalf, MagnetLeg - 0.0009f, v * k * MagnetHalf);
                    Vec3f tip = V3.Mad(root, V3.Norm(V3.Of(u * 0.8f, 0.9f, v * 0.8f)), 0.0014f + 0.0012f * rng.NextFloat());
                    for (int i = 0; i < 7; i++)
                    {
                        Vec3f from = V3.Add(root, V3.Of((rng.NextFloat() - 0.5f) * 0.0022f, (rng.NextFloat() - 0.6f) * 0.0009f, (rng.NextFloat() - 0.5f) * 0.0022f));
                        Vec3f to = V3.Lerp(tip, V3.Add(from, V3.Sub(tip, root)), 0.65f);
                        DeviceNeedle(m, from, V3.Lerp(from, to, 0.6f + 0.6f * rng.NextFloat()), 0.00030f, c);
                    }
                }
        }

        /// <summary>세모뿔 바늘 하나 (쇳가루, 붓털, 가시).</summary>
        static void DeviceNeedle(MeshData m, Vec3f from, Vec3f to, float r, Paint c)
        {
            Xform turn = Xform.YTo(V3.Sub(to, from));
            int start = m.VertexCount;
            for (int i = 0; i < 3; i++)
            {
                Vec3f d = turn.Dir(V3.Of(V3.Cos(i * V3.Tau / 3f), 0f, V3.Sin(i * V3.Tau / 3f)));
                m.Add(V3.Mad(from, d, r), d, new Vec2f(0f, 0f), c);
            }
            for (int i = 0; i < 3; i++)
            {
                Vec3f d = turn.Dir(V3.Of(V3.Cos((i + 0.5f) * V3.Tau / 3f), 0f, V3.Sin((i + 0.5f) * V3.Tau / 3f)));
                m.Tri(start + i, m.Add(to, d, new Vec2f(0f, 1f), c), start + (i + 1) % 3);
            }
        }

        static MeshData Electromagnet() { return Shapes.Box(0.040f, 0.030f, 0.040f, 0.003f, Paint.Of(0.85f, 0.42f, 0.14f, 1f, 0.35f)); }
        static MeshData RepelMagnet() { return Shapes.Box(0.044f, 0.014f, 0.044f, 0.003f, Paint.Of(0.15f, 0.25f, 0.8f, 0f, 0.35f)); }
        static MeshData MilitaryMagnet() { return Shapes.Box(0.044f, 0.024f, 0.044f, 0.003f, Paint.Of(0.28f, 0.33f, 0.18f, 0f, 0.6f)); }
        static MeshData Drill() { return Shapes.Box(0.016f, 0.030f, 0.050f, 0.003f, Paint.Steel); }
        static MeshData C4() { return Shapes.Box(0.046f, 0.020f, 0.034f, 0.003f, Paint.Of(0.8f, 0.74f, 0.58f, 0f, 0.7f)); }
    }
}
