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

        // ───── 이 아래 모델들이 같이 쓰는 도구 ─────

        /// <summary>물레로 깎은 것을 from에 놓고 단면의 높이 방향이 dir을 향하게 눕힌다.</summary>
        static void DeviceTurned(MeshData m, MeshData lathe, Vec3f from, Vec3f dir) { m.Append(lathe, Xform.Move(from) * Xform.YTo(dir)); }

        /// <summary>꺾인 외곽선의 모서리를 반지름 r로 둥글린 닫힌 길.</summary>
        static List<Vec2f> DeviceRound(Vec2f[] corner, float r, int seg)
        {
            var o = new List<Vec2f>();
            int n = corner.Length;
            for (int i = 0; i < n; i++)
            {
                Vec2f b = corner[i], a = corner[(i + n - 1) % n] - b, c = corner[(i + 1) % n] - b;
                Vec2f p = b + a * (r / a.Length), q = b + c * (r / c.Length);
                for (int k = 0; k <= seg; k++)
                {
                    float t = k / (float)seg, s = 1f - t;
                    o.Add(p * (s * s) + b * (2f * s * t) + q * (t * t));
                }
            }
            return o;
        }

        /// <summary>yz 평면의 닫힌 길을 감는 납작한 띠 (테이프, 끈). 길은 (z, y)로, z를 오른쪽에 두고 볼 때 시계 방향이다.</summary>
        static MeshData DeviceStrap(List<Vec2f> zy, float x, float half, float thick, Paint c)
        {
            var m = new MeshData();
            int n = zy.Count;
            for (int i = 0; i < n; i++)
            {
                Vec2f d = zy[(i + 1) % n] - zy[(i + n - 1) % n];
                d = d * (1f / Math.Max(1e-9f, d.Length));
                Vec2f o = zy[i] + new Vec2f(-d.y, d.x) * thick;
                // 손으로 감은 테이프라 가장자리가 조금씩 어긋난다
                float w = half * (0.94f + 0.12f * Noise.At(i * 0.7f, x * 300f, 3f));
                Paint p = c.Shade(0.8f + 0.5f * Noise.At(i * 1.3f, x * 200f, 9f));
                m.Add(V3.Of(x - w, zy[i].y, zy[i].x), p);
                m.Add(V3.Of(x - w, o.y, o.x), p);
                m.Add(V3.Of(x + w, o.y, o.x), p);
                m.Add(V3.Of(x + w, zy[i].y, zy[i].x), p);
            }
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 3; k++)
                {
                    int a = i * 4 + k, b = (i + 1) % n * 4 + k;
                    m.Quad(a, b, b + 1, a + 1);
                }
            return m.Smooth(40f);
        }

        /// <summary>반구처럼 봉긋한 나사 머리: 위(+y)를 보고, 일자 홈이 파여 있다.</summary>
        static MeshData DeviceScrew(float r, Paint c)
        {
            MeshData m = Shapes.Lathe(Shapes.Profile(r * 1.15f, -r * 0.3f, r, r * 0.25f, r * 0.72f, r * 0.55f, 0f, r * 0.62f), 10, c, 40f);
            return m.Append(Shapes.Box(r * 1.5f, r * 0.1f, r * 0.34f, 0f, Paint.Of(0.05f, 0.04f, 0.04f, 0f, 0.8f).Cavity(0.3f)), Xform.Move(0f, r * 0.62f, 0f) * Xform.RotY(28f));
        }

        // ───── 전자석 ─────

        /// <summary>
        /// 눕힌 철심에 굵은 구리선을 한 바퀴씩 감은 실험실 전자석. 앞쪽 베이클라이트 받침 위에 붉은 누름단추와 황동 단자 둘이 있고,
        /// 붉은 선과 푸른 선이 단자에서 코일의 양 끝으로 올라간다.
        /// </summary>
        static MeshData Electromagnet()
        {
            var m = new MeshData();
            Paint bake = Paint.Of(0.27f, 0.085f, 0.045f, 0f, 0.24f), worn = Paint.Of(0.40f, 0.16f, 0.09f, 0f, 0.34f);
            const float top = 0.0064f;
            m.Append(DeviceLoft(new List<DeviceRow>
            {
                DeviceFlat(0f, 0f, 0f, 0.0236f, 0.0236f, 0.0040f, bake.Cavity(0.4f)), DeviceFlat(0f, 0.0012f, 0f, 0.0246f, 0.0246f, 0.0046f, bake.Cavity(0.6f)),
                DeviceFlat(0f, 0.0014f, 0f, 0.0260f, 0.0260f, 0.0054f, bake), DeviceFlat(0f, 0.0036f, 0f, 0.0260f, 0.0260f, 0.0054f, bake),
                DeviceFlat(0f, 0.0046f, 0f, 0.0255f, 0.0255f, 0.0052f, worn), DeviceFlat(0f, 0.0050f, 0f, 0.0242f, 0.0242f, 0.0046f, bake.Cavity(0.6f)),
                DeviceFlat(0f, 0.0060f, 0f, 0.0236f, 0.0236f, 0.0044f, worn), DeviceFlat(0f, top, 0f, 0.0230f, 0.0230f, 0.0040f, bake),
            }, 4, 1, 1, 30f));

            // 철심과 두 극
            var axis = V3.Of(0f, 0.0198f, 0.0078f);
            Paint iron = Paint.Of(0.34f, 0.34f, 0.37f, 1f, 0.42f), pole = Paint.Of(0.74f, 0.74f, 0.76f, 1f, 0.24f), fibre = Paint.Of(0.10f, 0.045f, 0.035f, 0f, 0.4f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vec3f dir = V3.Of(side, 0f, 0f);
                DeviceTurned(m, Shapes.Lathe(Shapes.Profile(0.0100f, 0f, 0.0134f, 0f, 0.0140f, 0.0005f, 0.0140f, 0.0017f, 0.0132f, 0.0022f, 0.0076f, 0.0022f), 24, fibre, 35f, null,
                    (a, y) => y > 0.0004f && y < 0.0018f ? Paint.Of(0.34f, 0.15f, 0.09f, 0f, 0.4f) : fibre), V3.Add(axis, V3.Mul(dir, 0.0158f)), dir);
                DeviceTurned(m, Shapes.Lathe(Shapes.Profile(0.0062f, 0f, 0.0062f, 0.0030f, 0.0080f, 0.0036f, 0.0080f, 0.0088f, 0.0070f, 0.0098f, 0.0024f, 0.0098f, 0.0018f, 0.0090f, 0f, 0.0090f), 22, iron, 30f, null,
                    (a, y) => y > 0.0092f ? pole : (y > 0.0086f ? pole : (y < 0.0032f ? iron.Cavity(0.5f) : iron))), V3.Add(axis, V3.Mul(dir, 0.0180f)), dir);
                // 코일을 받침에 붙드는 황동 발
                m.Append(Shapes.Box(0.0026f, 0.0040f, 0.0150f, 0.0007f, Paint.OldBrass, 1), Xform.Move(side * 0.0170f, top + 0.0014f, axis.z));
                for (int k = -1; k <= 1; k += 2) m.Append(DeviceScrew(0.0016f, Paint.Brass), Xform.Move(side * 0.0208f, top, axis.z + k * 0.0125f));
            }

            // 구리선: 진짜로 이어진 나선 한 가닥
            const int turns = 11, per = 19;
            const float reach = 0.0144f, ring = 0.0112f;
            DeviceTurned(m, Shapes.Lathe(Shapes.Profile(ring - 0.0004f, 0f, ring - 0.0004f, reach * 2f + 0.002f), 18, Paint.Of(0.22f, 0.08f, 0.03f, 1f, 0.6f).Cavity(0.25f), 60f), V3.Of(-reach - 0.001f, axis.y, axis.z), V3.Of(1f, 0f, 0f));
            var coil = new Vec3f[turns * per + 1];
            for (int i = 0; i < coil.Length; i++)
            {
                float w = V3.Tau * i / per, x = V3.Mix(-reach, reach, i / (float)(turns * per));
                coil[i] = V3.Of(x, axis.y + V3.Sin(w) * ring, axis.z - V3.Cos(w) * ring);
            }
            Paint copper = Paint.Of(0.95f, 0.47f, 0.20f, 1f, 0.24f), dull = Paint.Of(0.55f, 0.20f, 0.09f, 1f, 0.45f);
            m.Append(Shapes.Tube(coil, k => 0.00138f, 6, false, copper, 1f, V3.Of(1f, 0f, 0f), true, 70f,
                (k, w) => Paint.Lerp(copper, dull, V3.Step(0.45f, 0.75f, Noise.At(k * 60f, 4f, 1f))).Cavity(1f - 0.75f * Math.Abs(V3.Sin(w)))));

            // 단자, 단추, 선
            Paint brass = Paint.Brass;
            for (int side = -1; side <= 1; side += 2)
            {
                var at = V3.Of(side * 0.0168f, top, -0.0158f);
                m.Append(Shapes.Lathe(Shapes.Profile(0.0046f, -0.0004f, 0.0046f, 0.0008f, 0.0040f, 0.0013f, 0.0018f, 0.0013f, 0.0018f, 0.0030f, 0.0034f, 0.0030f, 0.0038f, 0.0035f, 0.0038f, 0.0062f, 0.0033f, 0.0068f, 0.0016f, 0.0068f, 0.0016f, 0.0088f, 0.0011f, 0.0093f, 0f, 0.0093f), 18, brass, 30f,
                    (a, y) => y > 0.0033f && y < 0.0064f ? 1f + 0.05f * V3.Cos(a * 9f) : 1f, (a, y) => y > 0.0012f && y < 0.0031f ? Paint.OldBrass.Cavity(0.4f) : brass), Xform.Move(at));
                Paint wire = side < 0 ? Paint.Of(0.68f, 0.05f, 0.04f, 0f, 0.42f) : Paint.Of(0.08f, 0.20f, 0.62f, 0f, 0.42f);
                Vec3f end = side < 0 ? coil[0] : coil[coil.Length - 1];
                var path = Shapes.Spline(new[]
                {
                    V3.Of(at.x, top + 0.0022f, at.z), V3.Of(at.x + side * 0.0048f, top + 0.0026f, at.z + 0.0004f), V3.Of(at.x + side * 0.0070f, top + 0.0066f, at.z + 0.0050f),
                    V3.Of(at.x + side * 0.0030f, top + 0.0116f, at.z + 0.0070f), V3.Of(end.x + side * 0.0004f, end.y + 0.0012f, end.z - 0.0018f), end,
                }, 5);
                m.Append(Shapes.Tube(path, k => k < 0.10f || k > 0.93f ? 0.0008f : 0.00125f, 7, false, wire, 1f, null, true, 60f, (k, w) => k < 0.10f || k > 0.93f ? copper : wire));
                // 극성 표시: 왼쪽 +, 오른쪽 −
                Paint mark = Paint.Of(0.80f, 0.72f, 0.56f, 0f, 0.5f);
                m.Append(Shapes.Box(0.0036f, 0.0004f, 0.0010f, 0f, mark), Xform.Move(side * 0.0098f, top + 0.0001f, -0.0205f));
                if (side < 0) m.Append(Shapes.Box(0.0010f, 0.0004f, 0.0036f, 0f, mark), Xform.Move(side * 0.0098f, top + 0.00012f, -0.0205f));
            }
            var button = Xform.Move(0f, top, -0.0142f) * Xform.RotX(-6f);
            m.Append(Shapes.Lathe(Shapes.Profile(0.0082f, -0.0010f, 0.0082f, 0.0014f, 0.0074f, 0.0022f, 0.0064f, 0.0022f, 0.0061f, 0.0010f), 24, brass, 30f, null, (a, y) => y < 0.0012f && y > 0f ? brass.Cavity(0.5f) : brass), button);
            Paint red = Paint.Of(0.78f, 0.025f, 0.02f, 0f, 0.20f);
            m.Append(Shapes.Lathe(Shapes.Profile(0.0058f, 0.0008f, 0.0058f, 0.0046f, 0.0053f, 0.0056f, 0.0042f, 0.0061f, 0.0022f, 0.0059f, 0f, 0.0058f), 24, red, 50f, null, (a, y) => y < 0.001f ? red.Cavity(0.2f) : red), button);
            return DeviceSettle(m);
        }

        // ───── 반발 자석 ─────

        /// <summary>
        /// 황동 막대에 꿴 푸른 고리 자석 둘. 같은 극(N)끼리 마주 보아 위의 고리가 떠 있고, 살짝 기울어 막대에 기댄다.
        /// 바깥 모서리를 크게 깎아서 흰 N이 등빛을 받는다.
        /// </summary>
        static MeshData RepelMagnet()
        {
            var m = new MeshData();
            Paint brass = Paint.Brass, dark = Paint.OldBrass.Cavity(0.45f);
            m.Append(Shapes.Lathe(Shapes.Profile(0f, 0f, 0.0250f, 0f, 0.0260f, 0.0008f, 0.0260f, 0.0022f, 0.0250f, 0.0032f, 0.0236f, 0.0034f, 0.0228f, 0.0030f, 0.0070f, 0.0030f, 0.0060f, 0.0045f,
                0.0031f, 0.0045f, 0.0031f, 0.0362f, 0.0040f, 0.0366f, 0.0040f, 0.0374f, 0.0026f, 0.0380f, 0.0040f, 0.0392f, 0.0046f, 0.0408f, 0.0040f, 0.0424f, 0.0022f, 0.0433f, 0f, 0.0435f), 28, brass, 32f, null,
                (a, y) => y > 0.0029f && y < 0.0031f || y > 0.0376f && y < 0.0384f ? dark : brass));
            m.Append(RepelRing(3), Xform.Move(0f, 0.0034f, 0f) * Xform.RotY(9f) * Xform.Scale(1f, 0.86f, 1f));
            m.Append(RepelRing(8), Xform.Move(0f, 0.0240f, 0f) * Xform.RotZ(-4.5f) * Xform.RotX(-1f) * Xform.RotY(-8f) * Xform.Scale(0.84f));
            return DeviceSettle(m);
        }

        // 고리 하나: 바닥이 y = 0. seed로 벗겨진 자리가 달라진다
        static MeshData RepelRing(uint seed)
        {
            Paint blue = Paint.Of(0.03f, 0.12f, 0.52f, 0f, 0.26f), deep = Paint.Of(0.02f, 0.07f, 0.36f, 0f, 0.34f), steel = Paint.Of(0.62f, 0.63f, 0.66f, 1f, 0.32f);
            MeshData m = Shapes.Lathe(Shapes.Profile(0.0052f, 0.0008f, 0.0060f, 0f, 0.0222f, 0f, 0.0236f, 0.0010f, 0.0236f, 0.0034f, 0.0230f, 0.0044f, 0.0168f, 0.0100f, 0.0156f, 0.0105f, 0.0098f, 0.0105f,
                0.0094f, 0.0099f, 0.0076f, 0.0099f, 0.0060f, 0.0099f, 0.0052f, 0.0092f, 0.0052f, 0.0008f), 36, blue, 28f, null,
                (a, y) => y < 0.0009f ? deep.Cavity(0.6f) : blue);
            // 가운데 구멍 둘레는 맨 쇠
            m.Repaint((p, n, c) => p.x * p.x + p.z * p.z < 0.0096f * 0.0096f && p.y > 0.0005f ? steel : c);
            var rng = new XorShift32(seed * 97 + 5);
            var chips = new List<DeviceChip>();
            for (int i = 0; i < 9; i++)
            {
                float a = V3.Tau * (i + 0.8f * rng.NextFloat()) / 9f;
                bool low = i % 2 == 0;
                float r = low ? 0.0232f : 0.0163f;
                chips.Add(DeviceChipAt(V3.Of(V3.Cos(a) * r, low ? 0.0038f : 0.0102f, V3.Sin(a) * r), V3.Of(-V3.Sin(a), 0f, V3.Cos(a)), 0.0007f + 0.0009f * rng.NextFloat(), 2.0f));
            }
            DeviceWear(m, 0.0022f, p => DeviceChipField(chips, p));
            Paint white = Paint.Of(0.88f, 0.86f, 0.80f, 0f, 0.42f);
            // 글자를 고리의 둥근 비탈에 맞게 휜다: 평평한 채로 두면 옆에서 볼 때 양 끝이 떠 보인다
            MeshData mark = new MeshData().Append(DevicePoleMark(true, 0.0080f, 0.0011f, white), Xform.Move(0f, 0.0072f, -0.0199f) * Xform.RotX(48f));
            mark.Warp(p => V3.Of(p.x, p.y, -(float)Math.Sqrt(p.z * p.z - p.x * p.x))).Smooth(30f);
            for (int i = 0; i < 3; i++) m.Append(mark, Xform.RotY(i * 120f));
            return m;
        }

        // ───── 군용 자석 ─────

        /// <summary>
        /// 밀수한 군용 자석: 두꺼운 쇠 극판 둘 사이에 국방색 몸통을 끼웠다. 비스듬한 앞면에 형판으로 찍은 별과 노랑·검정 경고 띠,
        /// 위에는 고무 손잡이.
        /// </summary>
        static MeshData MilitaryMagnet()
        {
            var m = new MeshData();
            Paint olive = Paint.Of(0.27f, 0.31f, 0.13f, 0f, 0.56f), white = Paint.Of(0.84f, 0.82f, 0.72f, 0f, 0.6f);
            Paint steel = Paint.Of(0.60f, 0.61f, 0.64f, 1f, 0.34f), bolt = Paint.Of(0.30f, 0.30f, 0.32f, 1f, 0.42f);
            // 외곽선은 (z, y), 앞에서 위로 뒤로
            MeshData body = new MeshData().Append(Shapes.Plate(new[]
            {
                new Vec2f(-0.0225f, 0.0028f), new Vec2f(-0.0225f, 0.0090f), new Vec2f(-0.0035f, 0.0230f), new Vec2f(0.0205f, 0.0230f), new Vec2f(0.0205f, 0.0028f),
            }, 0.0350f, 0.0006f, olive), Xform.RotY(-90f));
            Vec3f foot = V3.Of(0f, 0.0090f, -0.0225f), up = V3.Norm(V3.Of(0f, 0.0140f, 0.0190f)), face = V3.Of(0f, up.z, -up.y);
            float lean = (float)Math.Atan2(up.y, up.z) / V3.Deg;                    // 비스듬한 면이 누운 각도
            Func<float, float, Vec3f> on = (s, h) => V3.Mad(V3.Mad(foot, up, s), face, h);
            // 별: 형판의 살이 남긴 끊긴 자리까지
            new DeviceKnife(body, p =>
            {
                Vec3f d = V3.Sub(p, on(0.0148f, 0f));
                return Math.Min(MilitaryStar(d.x, V3.Dot(d, up), 0.0094f), 0.0012f - Math.Abs(V3.Dot(d, face)));
            }).Refine(0.0012f).Cut(0f, (p, n, c) => Paint.Lerp(white, olive, 0.55f * V3.Step(0.55f, 0.80f, Noise.Fbm(p.x * 420f, p.y * 420f, p.z * 420f, 2))));
            var chips = new List<DeviceChip>
            {
                DeviceChipAt(V3.Of(-0.0125f, 0.0230f, -0.0035f), V3.Of(1f, 0f, 0f), 0.0010f, 2.6f), DeviceChipAt(V3.Of(0.0090f, 0.0230f, -0.0035f), V3.Of(1f, 0f, 0f), 0.0010f, 2.6f),
                DeviceChipAt(V3.Of(0.0135f, 0.0150f, -0.0143f), V3.Of(1f, 1f, 1f), 0.0009f, 1.8f), DeviceChipAt(V3.Of(0.0030f, 0.0230f, 0.0060f), V3.Of(1f, 0f, 0.4f), 0.0008f, 2.4f),
                DeviceChipAt(V3.Of(-0.0060f, 0.0090f, -0.0225f), V3.Of(1f, 0f, 0f), 0.0012f, 2.4f),
            };
            DeviceWear(body, 0.0013f, p => DeviceChipField(chips, p));
            m.Append(body);

            // 경고 띠
            m.Append(MilitaryHazard(0.0330f, 0.0064f), Xform.Move(on(0.0036f, 0.0003f)) * Xform.RotX(lean));

            for (int side = -1; side <= 1; side += 2)
            {
                // 극판: 몸통보다 한 치수 크고 접시에 직접 닿는다
                MeshData plate = Shapes.Plate(new[]
                {
                    new Vec2f(-0.0250f, 0f), new Vec2f(-0.0250f, 0.0104f), new Vec2f(-0.0238f, 0.0116f), new Vec2f(-0.0052f, 0.0252f), new Vec2f(-0.0036f, 0.0258f), new Vec2f(0.0208f, 0.0258f),
                    new Vec2f(0.0226f, 0.0240f), new Vec2f(0.0226f, 0f),
                }, 0.0092f, 0.0010f, steel);
                m.Append(plate, Xform.Move(side * 0.0216f, 0f, 0f) * Xform.RotY(-90f));
                foreach (float s in new[] { 0.0048f, 0.0190f })
                    DeviceTurned(m, Shapes.Lathe(Shapes.Profile(0.0030f, 0f, 0.0030f, 0.0004f, 0.0026f, 0.0005f, 0.0026f, 0.0018f, 0.0020f, 0.0022f, 0f, 0.0022f), 6, bolt, 25f), V3.Add(on(s, 0.0016f), V3.Of(side * 0.0216f, 0f, 0f)), face);
                // 손잡이의 발
                m.Append(Shapes.Box(0.0060f, 0.0030f, 0.0090f, 0.0008f, bolt, 1), Xform.Move(side * 0.0128f, 0.0240f, 0.0100f));
            }
            // 손잡이
            Vec3f[] arch = Shapes.Spline(new[]
            {
                V3.Of(-0.0128f, 0.0235f, 0.0100f), V3.Of(-0.0128f, 0.0320f, 0.0106f), V3.Of(-0.0098f, 0.0386f, 0.0112f), V3.Of(0f, 0.0398f, 0.0114f), V3.Of(0.0098f, 0.0386f, 0.0112f), V3.Of(0.0128f, 0.0320f, 0.0106f), V3.Of(0.0128f, 0.0235f, 0.0100f),
            }, 6);
            m.Append(Shapes.Tube(arch, k => 0.0018f, 8, false, steel));
            Paint rubber = Paint.Of(0.045f, 0.045f, 0.045f, 0f, 0.62f);
            var grip = new List<float>();
            for (int i = 0; i <= 7; i++)
            {
                float y = i * 0.0023f;
                grip.AddRange(new[] { 0.0028f, y, 0.0036f, y + 0.0005f, 0.0036f, y + 0.0014f, 0.0028f, y + 0.0018f });
            }
            DeviceTurned(m, Shapes.Lathe(Shapes.Profile(grip.ToArray()), 12, rubber, 40f, null, null), V3.Of(-0.0090f, 0.0393f, 0.0114f), V3.Of(1f, 0f, 0f));
            return DeviceSettle(m);
        }

        /// <summary>오각별까지의 거리 (양수가 안쪽). 가운데에서 골짜기로 나가는 형판의 살은 비워 둔다.</summary>
        static float MilitaryStar(float x, float y, float r)
        {
            float a = (float)Math.Atan2(x, y), len = (float)Math.Sqrt(x * x + y * y), slice = V3.Tau / 5f;
            a -= slice * (float)Math.Round(a / slice);
            a = Math.Abs(a);
            // 뾰족한 끝 (0, r)과 골짜기 (각 36°, 0.42r)를 잇는 변
            float px = V3.Sin(a) * len, py = V3.Cos(a) * len, qx = V3.Sin(slice * 0.5f) * r * 0.42f, qy = V3.Cos(slice * 0.5f) * r * 0.42f;
            float ex = qx, ey = qy - r, l = (float)Math.Sqrt(ex * ex + ey * ey);
            float edge = (px * ey - (py - r) * ex) / l;
            float web = (qx / (r * 0.42f)) * py - (qy / (r * 0.42f)) * px;
            return Math.Min(edge, Math.Abs(web) - 0.00020f);
        }

        /// <summary>노란 판 위에 검은 빗금을 친 경고 띠. 앞은 −z.</summary>
        static MeshData MilitaryHazard(float w, float h)
        {
            Paint yellow = Paint.Of(0.90f, 0.62f, 0.04f, 0f, 0.46f), black = Paint.Of(0.03f, 0.03f, 0.03f, 0f, 0.5f);
            MeshData m = Shapes.Box(w, h, 0.0012f, 0f, yellow);
            const float pitch = 0.0062f;
            float hw = w * 0.5f - 0.0001f, hh = h * 0.5f - 0.0001f;
            for (float x = -hw - h; x < hw; x += pitch)
            {
                // 평행사변형을 판의 양 끝에서 자른다: 왼쪽과 오른쪽 변이 끝을 넘으면 그 끝까지만
                var p = new List<Vec2f> { new Vec2f(x, -hh), new Vec2f(x + hh * 2f, hh), new Vec2f(x + hh * 2f + pitch * 0.5f, hh), new Vec2f(x + pitch * 0.5f, -hh) };
                p = MilitaryClip(MilitaryClip(p, 1f, -hw), -1f, -hw);
                if (p.Count >= 3) m.Append(Shapes.Plate(p.ToArray(), 0.0003f, 0f, black), Xform.Move(0f, 0f, -0.0007f));
            }
            return m;
        }

        // 다각형에서 side·x가 limit보다 큰 쪽만 남긴다
        static List<Vec2f> MilitaryClip(List<Vec2f> p, float side, float limit)
        {
            var o = new List<Vec2f>();
            for (int i = 0; i < p.Count; i++)
            {
                Vec2f a = p[i], b = p[(i + 1) % p.Count];
                float da = a.x * side - limit, db = b.x * side - limit;
                if (da >= 0f) o.Add(a);
                if (da > 0f != db > 0f && Math.Abs(da - db) > 1e-7f) o.Add(a + (b - a) * (da / (da - db)));
            }
            return o;
        }

        // ───── 수동 드릴 ─────

        /// <summary>
        /// 옆으로 누운 손돌림 드릴. 붉은 큰 톱니바퀴가 위를 보고, 그 위에 크랭크와 나무 손잡이가 있다.
        /// 나무 자루는 왼쪽 뒤, 나선 날은 오른쪽 앞으로 뻗어 상자의 대각선을 다 쓴다.
        /// </summary>
        static MeshData Drill()
        {
            var m = new MeshData();
            Paint wood = Paint.Of(0.50f, 0.24f, 0.09f, 0f, 0.34f), grain = Paint.Of(0.27f, 0.11f, 0.04f, 0f, 0.42f);
            Paint steel = Paint.Of(0.68f, 0.69f, 0.72f, 1f, 0.26f), iron = Paint.Of(0.13f, 0.14f, 0.15f, 0.6f, 0.40f);
            Vec3f ahead = V3.Of(1f, 0f, 0f);
            Func<float, float, Paint> timber = (a, y) => Paint.Lerp(wood, grain, V3.Step(0.42f, 0.68f, Noise.Fbm(V3.Cos(a) * 3f, y * 90f, V3.Sin(a) * 3f, 2)));

            // 자루: 배가 부른 나무와 황동 테
            DeviceTurned(m, Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0f, 0f, 0.0044f, 0.0005f, 0.0066f, 0.0030f, 0.0072f, 0.0075f, 0.0064f, 0.0125f, 0.0046f, 0.0168f, 0.0050f, 0.0185f), 3, 0), 18, wood, 60f, null, timber), V3.Of(-0.0345f, 0f, 0f), ahead);
            DeviceTurned(m, Shapes.Lathe(Shapes.Profile(0.0046f, 0f, 0.0054f, 0.0003f, 0.0054f, 0.0026f, 0.0046f, 0.0032f, 0.0030f, 0.0032f), 18, Paint.Brass, 30f), V3.Of(-0.0163f, 0f, 0f), ahead);

            // 몸틀과 축
            DeviceTurned(m, Shapes.Lathe(Shapes.Profile(0.0030f, 0f, 0.0036f, 0.0030f, 0.0032f, 0.0060f, 0.0032f, 0.0210f, 0.0044f, 0.0220f, 0.0044f, 0.0250f, 0.0030f, 0.0258f), 14, iron, 35f), V3.Of(-0.0135f, 0f, 0f), ahead);
            m.Append(Shapes.Lathe(Shapes.Profile(0.0054f, -0.0052f, 0.0054f, 0.0030f, 0.0044f, 0.0038f, 0.0030f, 0.0038f), 16, iron, 35f), Xform.Move(-0.0010f, 0f, 0f));
            // 옆 손잡이 (뒤쪽으로 짧게)
            DeviceTurned(m, Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0.0022f, 0f, 0.0022f, 0.0060f, 0.0040f, 0.0070f, 0.0046f, 0.0110f, 0.0030f, 0.0140f, 0f, 0.0146f), 2, 1), 12, wood, 45f, null, (a, y) => y < 0.0062f ? steel : timber(a, y)), V3.Of(-0.0010f, -0.0004f, 0.0040f), V3.Of(0f, 0f, 1f));

            // 큰 톱니바퀴, 작은 톱니
            m.Append(DrillGear(), Xform.Move(-0.0010f, 0.0062f, 0f));
            DeviceTurned(m, Shapes.Lathe(Shapes.Profile(0.0030f, 0f, 0.0056f, 0f, 0.0044f, 0.0034f, 0.0028f, 0.0034f), 40, Paint.Brass, 25f, (a, y) => V3.Cos(a * 10f) > 0f ? 1f : 0.78f), V3.Of(0.0118f, 0.0004f, 0f), ahead);

            // 크랭크: 톱니바퀴를 가리지 않게 뒤로 뻗고 끝에 나무 손잡이가 선다
            Vec3f hub = V3.Of(-0.0010f, 0.0098f, 0f), knob = V3.Of(0.0045f, 0.0108f, 0.0190f);
            m.Append(Shapes.Lathe(Shapes.Profile(0.0040f, -0.0030f, 0.0040f, 0.0012f, 0.0032f, 0.0020f, 0.0018f, 0.0020f, 0.0014f, 0.0030f, 0f, 0.0032f), 14, steel, 30f), Xform.Move(hub));
            m.Append(Shapes.Tube(Shapes.Spline(new[] { hub, V3.Lerp(hub, knob, 0.5f), knob }, 3), k => V3.Mix(0.0026f, 0.0021f, k), 8, false, steel, 0.55f, V3.Up));
            m.Append(Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0.0030f, -0.0008f, 0.0030f, 0.0010f, 0.0022f, 0.0016f, 0.0040f, 0.0044f, 0.0048f, 0.0080f, 0.0036f, 0.0110f, 0f, 0.0120f), 2, 1, 2), 16, wood, 40f, null, (a, y) => y < 0.0012f ? Paint.Brass : timber(a, y)), Xform.Move(knob));

            // 척: 우툴두툴한 몸통과 오므린 코
            DeviceTurned(m, Shapes.Lathe(Shapes.Profile(0.0030f, 0f, 0.0052f, 0.0004f, 0.0058f, 0.0010f, 0.0058f, 0.0058f, 0.0052f, 0.0064f, 0.0050f, 0.0070f, 0.0054f, 0.0076f, 0.0032f, 0.0118f, 0.0016f, 0.0118f), 36, steel, 28f,
                (a, y) => y > 0.0009f && y < 0.0059f ? (V3.Cos(a * 12f) > 0f ? 1f : 0.92f) : 1f, (a, y) => y > 0.0062f && y < 0.0072f ? steel.Cavity(0.35f) : (y > 0.0009f && y < 0.0059f && V3.Cos(a * 12f) <= 0f ? steel.Cavity(0.5f) : steel)), V3.Of(0.0146f, 0f, 0f), ahead);

            // 나선 날: 단면의 두 골이 돌며 나아간다
            const float bit = 0.0165f, twist = 860f;
            var edge = new Vec2f[29];
            for (int i = 0; i < edge.Length; i++)
            {
                float y = bit * i / (edge.Length - 1f);
                edge[i] = new Vec2f(i == edge.Length - 1 ? 0f : 0.0032f * Math.Min(1f, (bit - y) / 0.0028f), y);
            }
            DeviceTurned(m, Shapes.Lathe(edge, 14, steel, 50f, (a, y) => 1f - 0.52f * DrillFlute(a, y * twist), (a, y) => Paint.Lerp(Paint.Of(0.82f, 0.82f, 0.84f, 1f, 0.18f), Paint.Of(0.18f, 0.17f, 0.18f, 1f, 0.5f).Cavity(0.3f), DrillFlute(a, y * twist))), V3.Of(0.0258f, 0f, 0f), ahead);

            // 큰 바퀴가 보이게 앞으로 조금 기울여 눕힌다
            return DeviceSettle(new MeshData().Append(m, Xform.RotY(42f) * Xform.RotZ(-4f) * Xform.RotX(-10f)));
        }

        static float DrillFlute(float a, float turn)
        {
            float c = V3.Cos(a - turn);
            return V3.Step(0.25f, 0.95f, c * c);
        }

        /// <summary>붉게 칠한 톱니바퀴 (y축, 위가 앞). 이 끝과 둘레는 닳아서 쇠가 드러났고, 휜 살 다섯 사이로 뒤가 보인다.</summary>
        static MeshData DrillGear()
        {
            const int teeth = 24, per = 4;
            Paint red = Paint.Of(0.62f, 0.035f, 0.025f, 0f, 0.28f), steel = Paint.Of(0.74f, 0.73f, 0.72f, 1f, 0.28f);
            // 단면을 한 바퀴: 반지름, 이의 높이(골에서 더하는 양), 높이
            float[] r = { 0.0100f, 0.0104f, 0.0124f, 0.0128f, 0.0130f, 0.0130f, 0.0104f, 0.0100f };
            float[] tooth = { 0f, 0f, 0f, 0f, 0.0024f, 0.0024f, 0f, 0f };
            float[] y = { 0.0014f, 0.0019f, 0.0019f, 0.0012f, 0.0010f, -0.0012f, -0.0014f, -0.0010f };
            var m = new MeshData();
            int n = teeth * per, rows = r.Length;
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < n; i++)
                {
                    float a = V3.Tau * (i + (i % per == 1 ? 0.25f : (i % per == 2 ? -0.25f : 0f))) / n;
                    bool tip = i % per == 1 || i % per == 2;
                    float rr = r[j] + (tip ? tooth[j] : 0f);
                    m.Add(V3.Of(V3.Cos(a) * rr, y[j], V3.Sin(a) * rr), j >= 3 && j <= 5 ? (tip ? steel : steel.Cavity(0.45f)) : red);
                }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * n + i, b = j * n + (i + 1) % n, c = (j + 1) % rows * n + i, d = (j + 1) % rows * n + (i + 1) % n;
                    m.Quad(a, b, d, c);
                }
            m.Smooth(30f);
            for (int s = 0; s < 5; s++)
            {
                float a = V3.Tau * s / 5f + 0.2f;
                var path = new Vec3f[6];
                for (int i = 0; i < path.Length; i++)
                {
                    float k = i / 5f, w = a + 0.55f * V3.Sin(k * V3.Pi * 0.5f), l = V3.Mix(0.0026f, 0.0106f, k);
                    path[i] = V3.Of(V3.Cos(w) * l, 0.0002f, V3.Sin(w) * l);
                }
                m.Append(Shapes.Tube(path, k => 0.0015f - 0.0006f * V3.Sin(k * V3.Pi), 6, false, red, 0.8f, V3.Up));
            }
            m.Append(Shapes.Lathe(Shapes.Profile(0f, -0.0018f, 0.0044f, -0.0018f, 0.0048f, 0.0012f, 0.0040f, 0.0020f, 0f, 0.0020f), 16, red, 35f));
            return m;
        }

        // ───── C4 ─────

        /// <summary>
        /// 테이프로 묶은 점토빛 폭약 세 덩이. 아래 둘, 뒤로 하나를 얹은 계단에 시한장치가 비스듬히 기대어 붉은 숫자를 보인다.
        /// 뇌관은 위 덩이에 꽂혀 있고 붉은 선과 푸른 선이 말려 들어간다.
        /// </summary>
        static MeshData C4()
        {
            var m = new MeshData();
            m.Append(C4Brick(0.0505f, 0.0140f, 0.0232f, 1f), Xform.Move(0f, 0.0070f, -0.0120f) * Xform.RotY(0.8f));
            m.Append(C4Brick(0.0500f, 0.0140f, 0.0232f, 2f), Xform.Move(0.0005f, 0.0070f, 0.0120f) * Xform.RotY(-0.7f));
            m.Append(C4Brick(0.0490f, 0.0132f, 0.0226f, 3f), Xform.Move(-0.0004f, 0.0204f, 0.0112f) * Xform.RotY(1.2f));

            // 테이프: 계단을 팽팽하게 가로질러 감는다
            Paint tape = Paint.Of(0.040f, 0.040f, 0.045f, 0f, 0.36f);
            List<Vec2f> wrap = DeviceRound(new[] { new Vec2f(-0.0240f, -0.0002f), new Vec2f(-0.0240f, 0.0142f), new Vec2f(-0.0008f, 0.0274f), new Vec2f(0.0240f, 0.0274f), new Vec2f(0.0240f, -0.0002f) }, 0.0026f, 3);
            m.Append(DeviceStrap(wrap, -0.0194f, 0.0032f, 0.0005f, tape));
            m.Append(DeviceStrap(wrap, 0.0194f, 0.0032f, 0.0005f, tape));

            // 덩이 위에 찍힌 글자
            Paint ink = Paint.Of(0.16f, 0.10f, 0.05f, 0f, 0.7f);
            Xform stamp = Xform.Move(-0.0072f, 0.0271f, 0.0118f) * Xform.RotX(90f);
            m.Append(DeviceStroke(DeviceCurve(4, 0.0024f, 0.0030f, 0.0004f, 0.0050f, -0.0024f, 0.0036f, -0.0030f, 0f, -0.0024f, -0.0036f, 0.0004f, -0.0050f, 0.0024f, -0.0030f), 0.0017f, 0.0006f, 0.0001f, ink), stamp * Xform.Move(-0.0042f, 0f, 0f));
            m.Append(DeviceStroke(new[] { new Vec2f(0.0038f, -0.0018f), new Vec2f(-0.0030f, -0.0018f), new Vec2f(0.0012f, 0.0050f) }, 0.0016f, 0.0006f, 0.0001f, ink), stamp * Xform.Move(0.0046f, 0f, 0f));
            m.Append(DeviceStroke(new[] { new Vec2f(0.0018f, 0.0052f), new Vec2f(0.0018f, -0.0052f) }, 0.0017f, 0.00064f, 0.0001f, ink), stamp * Xform.Move(0.0046f, 0f, 0f));

            // 시한장치
            Vec3f up = V3.Norm(V3.Of(0f, 0.0132f, 0.0232f)), face = V3.Of(0f, up.z, -up.y);
            Xform lean = Xform.Move(V3.Mad(V3.Of(0f, 0.0208f, -0.0124f), face, 0.0022f)) * Xform.RotX((float)Math.Atan2(up.y, up.z) / V3.Deg);
            m.Append(C4Timer(), lean);

            // 뇌관: 위 덩이에 비스듬히 꽂힌 알루미늄 관
            Vec3f root = V3.Of(0.0095f, 0.0262f, 0.0150f), dir = V3.Norm(V3.Of(-0.12f, 1f, 0.10f)), cap = V3.Mad(root, dir, 0.0130f);
            DeviceTurned(m, Shapes.Lathe(Shapes.Profile(0.0046f, 0f, 0.0044f, 0.0012f, 0.0028f, 0.0016f, 0.0028f, 0.0068f, 0.0024f, 0.0072f, 0.0028f, 0.0076f, 0.0028f, 0.0104f, 0.0020f, 0.0110f, 0.0018f, 0.0136f, 0f, 0.0138f), 16, Paint.Steel, 32f, null,
                (a, y) => y < 0.0014f ? Paint.Of(0.52f, 0.42f, 0.26f, 0f, 0.8f).Cavity(0.5f) : (y > 0.0107f ? Paint.Black : (y > 0.0070f && y < 0.0074f ? Paint.Steel.Cavity(0.3f) : Paint.Of(0.80f, 0.80f, 0.82f, 1f, 0.26f)))), root, dir);

            // 선: 시한장치의 양옆에서 나와 용수철처럼 말린 뒤 뇌관으로
            m.Append(C4Wire(new[] { lean.Point(V3.Of(-0.0130f, 0.0060f, 0f)), V3.Of(-0.0185f, 0.0285f, -0.0050f), V3.Of(-0.0180f, 0.0315f, 0.0050f) }, V3.Of(-0.0160f, 0.0318f, 0.0195f), V3.Of(0.0030f, 0.0322f, 0.0205f), 5, V3.Add(cap, V3.Of(-0.0010f, 0f, 0f)), Paint.Of(0.80f, 0.04f, 0.03f, 0f, 0.36f)));
            m.Append(C4Wire(new[] { lean.Point(V3.Of(0.0130f, 0.0060f, 0f)), V3.Of(0.0170f, 0.0275f, -0.0065f) }, V3.Of(0.0195f, 0.0316f, -0.0020f), V3.Of(0.0195f, 0.0320f, 0.0125f), 4, V3.Add(cap, V3.Of(0.0010f, 0f, 0f)), Paint.Of(0.05f, 0.20f, 0.80f, 0f, 0.36f)));
            return DeviceSettle(m);
        }

        /// <summary>손으로 눌러 빚은 폭약 한 덩이: 면이 울퉁불퉁하고 모서리가 물렁하게 뭉개졌다.</summary>
        static MeshData C4Brick(float sx, float sy, float sz, float seed)
        {
            Paint clay = Paint.Of(0.66f, 0.54f, 0.33f, 0f, 0.72f), dirt = Paint.Of(0.44f, 0.33f, 0.18f, 0f, 0.8f);
            var rows = new List<DeviceRow>();
            const int n = 9;
            for (int i = -2; i <= n + 2; i++)
            {
                // 양 끝은 세 줄에 걸쳐 둥글게 오므린다
                int off = i < 0 ? -i : (i > n ? i - n : 0);
                float shrink = off == 0 ? 0f : (off == 1 ? 0.0007f : 0.0022f), poke = off == 0 ? 0.0022f : (off == 1 ? 0.0007f : 0f);
                float x = i <= 0 ? -sx * 0.5f + poke : (i >= n ? sx * 0.5f - poke : V3.Mix(-sx * 0.5f + 0.0022f, sx * 0.5f - 0.0022f, i / (float)n));
                rows.Add(DeviceRowAt(V3.Of(x, 0f, 0f), V3.Of(0f, 0f, 1f), V3.Of(0f, 1f, 0f), sz * 0.5f - shrink, sy * 0.5f - shrink, 0.0022f, clay));
            }
            MeshData m = DeviceLoft(rows, 2, 5, 3, 60f);
            m.Warp(p =>
            {
                float d = (Noise.At(p.x * 170f + seed * 7f, p.y * 170f, p.z * 170f) - 0.62f) * 0.0011f;
                return V3.Of(p.x, p.y + d * Math.Sign(p.y) * V3.Step(0f, 0.004f, Math.Abs(p.y)), p.z + d * Math.Sign(p.z) * V3.Step(0.004f, 0.009f, Math.Abs(p.z)));
            }).Smooth(60f);
            return m.Repaint((p, nn, c) => Paint.Lerp(clay, dirt, 0.75f * V3.Step(0.50f, 0.85f, Noise.Fbm(p.x * 130f + seed * 3f, p.y * 130f, p.z * 130f, 2))).Cavity(V3.Mix(0.55f, 1f, V3.Step(-sy * 0.5f, -sy * 0.2f, p.y))));
        }

        /// <summary>시한장치 (앞은 −z): 검은 상자, 붉은 창, 일곱 획 숫자 00:13, 단추 셋과 붉은 등.</summary>
        static MeshData C4Timer()
        {
            Paint shell = Paint.Of(0.13f, 0.135f, 0.15f, 0f, 0.40f), rim = Paint.Of(0.42f, 0.43f, 0.45f, 1f, 0.35f);
            var m = new MeshData();
            m.Append(Shapes.Box(0.0300f, 0.0210f, 0.0066f, 0.0014f, shell));
            m.Append(Shapes.Box(0.0276f, 0.0130f, 0.0012f, 0.0005f, rim, 1), Xform.Move(0f, 0.0026f, -0.0033f));
            m.Append(Shapes.Box(0.0260f, 0.0114f, 0.0006f, 0f, Paint.Of(0.045f, 0.004f, 0.004f, 0f, 0.18f)), Xform.Move(0f, 0.0026f, -0.0038f));
            Paint lit = Paint.Of(1f, 0.07f, 0.03f, 0f, 0.4f).Glow(4.5f), off = Paint.Of(0.13f, 0.010f, 0.008f, 0f, 0.4f);
            int[] digits = { 0x3F, 0x3F, 0x06, 0x4F };                                 // 0, 0, 1, 3 (획 a부터 g)
            float[] at = { -0.0098f, -0.0040f, 0.0040f, 0.0098f };
            for (int d = 0; d < 4; d++)
                for (int s = 0; s < 7; s++)
                {
                    bool on = (digits[d] >> s & 1) != 0, flat = s == 0 || s == 3 || s == 6;
                    float half = flat ? 0.0017f : 0.0019f, t = on ? 0.00052f : 0.00038f;
                    float x = flat ? 0f : (s == 1 || s == 2 ? 0.0019f : -0.0019f), y = s == 0 ? 0.0040f : (s == 3 ? -0.0040f : (s == 6 ? 0f : (s == 1 || s == 5 ? 0.0020f : -0.0020f)));
                    var o = new[] { new Vec2f(-half, 0f), new Vec2f(-half + t, t), new Vec2f(half - t, t), new Vec2f(half, 0f), new Vec2f(half - t, -t), new Vec2f(-half + t, -t) };
                    m.Append(Shapes.Plate(o, 0.0004f, 0f, on ? lit : off), Xform.Move(at[d] + x + y * 0.08f, 0.0026f + y, -0.0042f) * Xform.RotZ(flat ? 0f : 86f));
                }
            for (int k = -1; k <= 1; k += 2) m.Append(Shapes.Box(0.0010f, 0.0010f, 0.0004f, 0f, lit), Xform.Move(0f, 0.0026f + k * 0.0019f, -0.0042f));
            for (int i = 0; i < 3; i++)
                m.Append(Shapes.Box(0.0044f, 0.0026f, 0.0016f, 0.0005f, i == 2 ? Paint.Of(0.66f, 0.04f, 0.03f, 0f, 0.4f) : Paint.Of(0.50f, 0.50f, 0.48f, 0f, 0.5f), 1), Xform.Move(-0.0100f + i * 0.0062f, -0.0071f, -0.0036f));
            m.Append(Shapes.Ball(0.0013f, 0.0013f, 0.0010f, 8, Paint.Of(1f, 0.10f, 0.04f, 0f, 0.3f).Glow(5f)), Xform.Move(0.0104f, -0.0071f, -0.0034f));
            return m;
        }

        /// <summary>처음 점들을 지나 a에서 b까지 용수철처럼 말리고 end로 꺾여 들어가는 피복선.</summary>
        static MeshData C4Wire(Vec3f[] lead, Vec3f a, Vec3f b, int turns, Vec3f end, Paint c)
        {
            const int per = 8;
            const float r = 0.0026f;
            var p = new List<Vec3f>(lead);
            Vec3f dir = V3.Norm(V3.Sub(b, a)), side = V3.Norm(V3.Cross(dir, V3.Up)), up = V3.Cross(side, dir);
            for (int i = 0; i <= turns * per; i += 1)
            {
                float w = V3.Tau * i / per - V3.Pi * 0.5f;
                p.Add(V3.Add(V3.Lerp(a, b, i / (float)(turns * per)), V3.Add(V3.Mul(up, V3.Sin(w) * r), V3.Mul(side, V3.Cos(w) * r))));
            }
            p.Add(V3.Add(end, V3.Of(0f, 0.0022f, 0.0020f)));
            p.Add(end);
            return Shapes.Tube(Shapes.Spline(p.ToArray(), 2), 0.00095f, 5, false, c);
        }
    }
}
