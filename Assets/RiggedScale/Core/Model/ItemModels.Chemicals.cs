using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    // 얼음과 약품: 얼음, 드라이아이스, 냉각 스프레이, 화약, 염산, 연막 향, 광택제, 스펀지
    public static partial class ItemModels
    {
        const float ChemFloor = -ItemHeight * 0.5f;         // 상자의 바닥: 여기에 닿게 세운다

        // 플레이어의 눈이 있는 쪽 (두 접시의 가운데로 잡았다). 비치는 것은 불투명하게 그려지므로,
        // 얼음과 유리의 속은 이쪽에서 들여다본 모습을 겉면에 미리 칠해 둔다
        static readonly Vec3f ChemEye = V3.Norm(V3.Of(-0.06f, 0.50f, -0.86f));

        /// <summary>
        /// 앞면을 살리는 옅은 빛. 등이 바로 위에 있어서 앞을 보는 면은 까맣게 죽는다. 눈 쪽을 보는 만큼 제 색을 조금 내게 한다.
        /// </summary>
        static Paint ChemFill(Paint p, Vec3f n, float k)
        {
            float front = V3.Clamp01(V3.Dot(n, ChemEye) * 1.1f), dark = 1f - V3.Clamp01(n.y * 1.3f);
            p.glow += k * front * dark * (0.35f + 0.65f * p.cavity);
            return p;
        }

        static MeshData ChemLit(MeshData m, float k) { return m.Repaint((p, n, c) => ChemFill(c, n, k)); }

        /// <summary>눈에서 온 시선이 겉면에서 꺾여 속으로 들어가는 방향 (eta: 공기에서 속으로 갈 때의 굴절비).</summary>
        static Vec3f ChemBend(Vec3f n, float eta)
        {
            float c = V3.Clamp01(V3.Dot(n, ChemEye)), k = Math.Max(0f, 1f - eta * eta * (1f - c * c));
            return V3.Norm(V3.Add(V3.Mul(ChemEye, -eta), V3.Mul(n, eta * c - (float)Math.Sqrt(k))));
        }

        /// <summary>두 덩어리가 겹친 곳을 k만큼 둥글게 남긴다 (평면으로 깎아 낸 돌의 모서리).</summary>
        static float ChemMeet(float a, float b, float k) { return -Sculpt.Blend(-a, -b, k); }

        /// <summary>
        /// 칠이 급하게 바뀌는 모서리만 반으로 나눈다. 정점에 칠하는 무늬는 격자보다 고울 수 없으므로, 금이나 글씨가 지나는 곳만 촘촘하게 한다.
        /// look은 자리와 법선에서 칠을 정하고, snap은 나눈 점을 면 위로 되돌린다 (없으면 그대로). 눈에서 등진 곳과 shortest보다 짧은 모서리는 나누지 않는다.
        /// </summary>
        static MeshData ChemRefine(MeshData m, int rounds, int maxTriangles, float tolerance, float shortest, Func<Vec3f, Vec3f, Paint> look, Func<Vec3f, Vec3f, Vec3f> snap = null)
        {
            var settled = new HashSet<long>();              // 이미 재 본 모서리는 다시 재지 않는다
            for (int round = 0; round < rounds && m.TriangleCount < maxTriangles; round++)
            {
                var split = new Dictionary<long, int>();
                var tris = m.tri.ToArray();
                int room = maxTriangles - m.TriangleCount;
                for (int i = 0; i < tris.Length; i++)
                {
                    int a = tris[i], b = tris[i % 3 == 2 ? i - 2 : i + 1];
                    long key = ChemEdge(a, b);
                    if (split.ContainsKey(key)) continue;
                    split[key] = -1;
                    if (room <= 0 || !settled.Add(key)) continue;
                    Vec3f n = V3.Norm(V3.Add(m.nrm[a], m.nrm[b]));
                    if (V3.Dot(n, ChemEye) < -0.05f || V3.Dist(m.pos[a], m.pos[b]) < shortest) continue;
                    Vec3f p = V3.Lerp(m.pos[a], m.pos[b], 0.5f);
                    if (snap != null) p = snap(p, n);
                    Paint c = look(p, n);
                    if (ChemDiffer(c, m.paint[a], m.paint[b]) < tolerance) continue;
                    split[key] = m.Add(p, n, new Vec2f((m.uv[a].x + m.uv[b].x) * 0.5f, (m.uv[a].y + m.uv[b].y) * 0.5f), c);
                    room -= 2;
                }
                m.tri.Clear();
                for (int i = 0; i < tris.Length; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2], ab = ChemMid(split, a, b), bc = ChemMid(split, b, c), ca = ChemMid(split, c, a);
                    int cuts = (ab >= 0 ? 1 : 0) + (bc >= 0 ? 1 : 0) + (ca >= 0 ? 1 : 0);
                    if (cuts == 0) { m.Tri(a, b, c); continue; }
                    if (cuts == 3) { m.Tri(a, ab, ca); m.Tri(ab, b, bc); m.Tri(ca, bc, c); m.Tri(ab, bc, ca); continue; }
                    // 자른 모서리가 앞에 오게 돌려 놓고 둘이나 셋으로 나눈다
                    while (cuts == 1 ? ab < 0 : ca >= 0)
                    {
                        int t = a; a = b; b = c; c = t;
                        t = ab; ab = bc; bc = ca; ca = t;
                    }
                    if (cuts == 1) { m.Tri(a, ab, c); m.Tri(ab, b, c); }
                    else { m.Tri(ab, b, bc); m.Tri(a, ab, bc); m.Tri(a, bc, c); }
                }
            }
            return m;
        }

        // 비트를 밀어 붙이면 이웃한 번호끼리 해시가 몰려 느려진다. 소수를 곱해 흩는다 (정점은 65537개보다 적다)
        static long ChemEdge(int a, int b) { return a < b ? a * 65537L + b : b * 65537L + a; }

        static int ChemMid(Dictionary<long, int> split, int a, int b) { return split[ChemEdge(a, b)]; }

        static float ChemDiffer(Paint c, Paint a, Paint b)
        {
            return Math.Abs(c.r - (a.r + b.r) * 0.5f) + Math.Abs(c.g - (a.g + b.g) * 0.5f) + Math.Abs(c.b - (a.b + b.b) * 0.5f)
                + Math.Abs(c.glow - (a.glow + b.glow) * 0.5f) * 0.5f + Math.Abs(c.metal - (a.metal + b.metal) * 0.5f) * 0.5f;
        }

        // ───── 얼음 ─────

        // 깎인 면: 법선(xyz)과 가운데에서의 거리(m). 앞의 여섯이 얼음의 큰 면, 나머지는 모서리가 깨져 나간 자리다
        static readonly Vec4f[] IceFaces =
        {
            IceFace(1f, 0.02f, 0.07f, 0.0196f), IceFace(-1f, 0.05f, -0.04f, 0.0194f), IceFace(0.05f, 0.05f, 1f, 0.0194f), IceFace(-0.05f, 0.04f, -1f, 0.0196f),
            IceFace(0.08f, 1f, -0.06f, 0.0162f), IceFace(0f, -1f, 0f, 0.0166f),
            IceFace(0.95f, 1.05f, 0.35f, 0.0246f), IceFace(-0.55f, 0.95f, -0.85f, 0.0268f), IceFace(1f, 0.25f, -0.80f, 0.0264f),
            IceFace(-1f, 0.7f, 0.9f, 0.0268f), IceFace(0.7f, -1f, -0.75f, 0.0276f), IceFace(-1f, -0.5f, -0.9f, 0.0276f),
        };

        static Vec4f IceFace(float x, float y, float z, float h) { return new Vec4f(V3.Norm(V3.Of(x, y, z)), h); }

        // 얼음은 30° 돌아앉아 두 옆면을 함께 보인다
        static Vec3f IceTurn(Vec3f v) { return V3.Of(0.8660254f * v.x - 0.5f * v.z, v.y, 0.5f * v.x + 0.8660254f * v.z); }

        /// <summary>얼음의 거리 함수: 평면으로 깎고, 모서리에서 조개 모양으로 두 번 떼어 내고, 겉을 녹여 물결지게 한다.</summary>
        static float IceBody(Vec3f p)
        {
            float x = 0.8660254f * p.x - 0.5f * p.z, y = p.y + 0.0012f, z = 0.5f * p.x + 0.8660254f * p.z, d = -1f;
            for (int i = 0; i < IceFaces.Length; i++)
            {
                Vec4f f = IceFaces[i];
                float e = f.x * x + f.y * y + f.z * z - f.w, k = i < 6 ? 0.0030f : 0.0010f, gap = d > e ? d - e : e - d;
                if (e > d) d = e;
                if (gap < k) d += (k - gap) * (k - gap) * 0.25f / k;
            }
            if (d > 0.006f || d < -0.012f) return d;        // 겉에서 먼 곳은 여기까지만 봐도 된다
            var q = V3.Of(x, y, z);
            d = Sculpt.Carve(d, Sculpt.Ball(q, V3.Of(0.0270f, 0.0215f, -0.0225f), 0.0122f), 0.0008f);
            d = Sculpt.Carve(d, Sculpt.Ball(q, V3.Of(-0.0285f, 0.0010f, -0.0275f), 0.0122f), 0.0008f);
            return d + 0.00022f * (V3.Sin(x * 330f + y * 210f) + V3.Sin(z * 290f - y * 260f + 1.3f));
        }

        /// <summary>모서리인 정도 (0 평평한 면, 1 날 선 모서리): 속으로 조금 들어간 곳이 생각보다 얕으면 모서리다.</summary>
        static float IceEdge(Vec3f p, Vec3f n, float deep) { return V3.Clamp01((IceBody(V3.Mad(p, n, -deep)) + deep * 0.93f) / (deep * 0.34f)); }

        // 속의 금: 자리, 향한 쪽, 반지름. 시선이 이 원반을 지나면 하얗게 보인다
        static readonly Vec3f[] IceCrackAt = { V3.Of(0.006f, 0.000f, -0.004f), V3.Of(-0.007f, -0.004f, -0.005f), V3.Of(-0.002f, 0.008f, 0.003f) };
        static readonly Vec3f[] IceCrackUp = { V3.Norm(V3.Of(0.85f, 0.25f, -0.30f)), V3.Norm(V3.Of(-0.45f, 0.70f, -0.35f)), V3.Norm(V3.Of(0.25f, 1f, 0.75f)) };
        static readonly float[] IceCrackR = { 0.0105f, 0.0080f, 0.0085f };

        /// <summary>
        /// 얼음의 겉에 칠하는 속: 꺾인 시선을 나가는 자리까지 따라가며 두께, 금, 뒤쪽 면과 모서리를 본다.
        /// 두꺼운 곳은 푸르게 깊고, 모서리와 금은 희다.
        /// </summary>
        static Paint IceLook(Vec3f p, Vec3f n)
        {
            // 뒤쪽 면까지: 깎은 평면마다 닿는 거리를 재어 가장 가까운 것이 나가는 면이다. 둘째와 비슷하면 그 자리가 뒤쪽 모서리다
            Vec3f t = ChemBend(n, 0.76f), from = IceTurn(p), along0 = IceTurn(t), exit = V3.Up;
            from.y += 0.0012f;
            float s = 0.06f, second = 0.06f;
            for (int i = 0; i < IceFaces.Length; i++)
            {
                var f = V3.Of(IceFaces[i].x, IceFaces[i].y, IceFaces[i].z);
                float go = V3.Dot(f, along0);
                if (go < 0.02f) continue;
                float reach = Math.Max(0.0008f, (IceFaces[i].w - V3.Dot(f, from)) / go);
                if (reach < s) { second = s; s = reach; exit = f; }
                else if (reach < second) second = reach;
            }
            float ridge = V3.Step(0.0030f, 0.0004f, second - s);

            // 금: 조개껍데기처럼 가장자리가 가장 희고 안으로 갈수록 옅다
            float white = 0f;
            for (int i = 0; i < IceCrackAt.Length; i++)
            {
                float along = V3.Dot(t, IceCrackUp[i]);
                if (Math.Abs(along) < 0.02f) continue;
                float at = V3.Dot(V3.Sub(IceCrackAt[i], p), IceCrackUp[i]) / along;
                if (at < 0f || at > s) continue;
                Vec3f k = V3.Sub(V3.Mad(p, t, at), IceCrackAt[i]);
                float len = V3.Len(k), r = len / IceCrackR[i];
                if (r > 1.6f) continue;
                Vec3f dir = V3.Mul(k, 1f / Math.Max(1e-5f, len));
                r /= 0.72f + 0.45f * Noise.At(dir.x * 1.5f + i * 5f, dir.y * 1.5f, dir.z * 1.5f);
                float rim = r < 1f ? 0.08f + 0.92f * (float)Math.Exp((r - 1f) * 4.5f) : V3.Step(1.32f, 1.0f, r);
                white += rim * (0.45f + 0.55f * Noise.At(dir.x * 3f + i * 3f, dir.y * 3f, dir.z * 3f)) * Math.Min(1f, 0.45f / Math.Abs(along) + 0.2f);
            }
            // 가운데에는 공기가 갇혀 있다: 한가운데에서 바늘처럼 뻗는 하얀 줄기
            float cloud = 0f;
            Vec3f core = V3.Sub(V3.Of(0.001f, -0.005f, 0.003f), p);
            float near = V3.Dot(core, t);
            if (near > 0f && V3.Dist(core, V3.Mul(t, near)) < 0.0085f)
                for (int i = -2; i <= 2; i++)
                {
                    float at = near + i * 0.0032f;
                    if (at < 0f || at > s) continue;
                    Vec3f k = V3.Sub(V3.Mul(t, at), core);
                    float r = V3.Len(k);
                    if (r > 0.0085f) continue;
                    Vec3f dir = V3.Mul(k, 1f / Math.Max(1e-5f, r));
                    cloud += V3.Step(0.0085f, 0.001f, r) * V3.Step(0.40f, 0.80f, Noise.At(dir.x * 4f + 9f, dir.y * 4f, dir.z * 4f) + 0.30f * V3.Step(0.005f, 0.001f, r));
                }
            white += 0.40f * cloud;

            // 뒤쪽 면이 어디를 보느냐에 따라 비치는 밝기가 뚝뚝 끊긴다: 깎은 면이 겹쳐 보이는 까닭이다
            float facet = V3.Clamp01(0.34f + 0.60f * V3.Dot(exit, V3.Of(-0.77f, 0.25f, 0.13f)) - 0.25f * V3.Clamp01(-exit.y));
            Paint c = Paint.Lerp(Paint.Clear(0.08f, 0.28f, 0.47f, 0.10f), Paint.Clear(0.34f, 0.65f, 0.92f, 0.10f), facet);
            // 밑면으로 나간 시선은 접시의 놋쇠를 본다. 뒤쪽 모서리는 밝은 줄로 비친다
            c = Paint.Lerp(c, Paint.Clear(0.52f, 0.50f, 0.42f, 0.10f), 0.40f * V3.Clamp01(-exit.y) * V3.Step(0.026f, 0.006f, s));
            c = Paint.Lerp(c, Paint.Clear(0.52f, 0.80f, 1f, 0.15f), 0.55f * ridge);
            // 윗면은 성에가 앉아 뽀얗다
            c = Paint.Lerp(c, Paint.Clear(0.56f, 0.82f, 1f, 0.35f), 0.40f * V3.Step(0.55f, 0.95f, n.y) * (0.5f + Noise.At(p.x * 210f, 5f, p.z * 210f)));
            c = Paint.Lerp(c, Paint.Clear(0.74f, 0.88f, 1f, 0.25f), V3.Clamp01(white));
            // 모서리: 얇은 가장자리에 빛이 모인다
            return Paint.Lerp(c, Paint.Clear(0.66f, 0.86f, 1f, 0.75f), 0.90f * IceEdge(p, n, 0.0024f));
        }

        /// <summary>깨진 얼음 한 덩이: 모서리가 떨어져 나가고 겉이 녹아 물이 고였다. 속에는 하얀 금과 공기 방울이 비친다.</summary>
        static MeshData Ice()
        {
            MeshData m = Sculpt.Mesh(IceBody, V3.Of(-0.030f, -0.0205f, -0.030f), V3.Of(0.030f, 0.019f, 0.030f), 0.0025f, IceLook);
            ChemRefine(m, 3, 5000, 0.12f, 0.0011f, IceLook, (p, n) => V3.Mad(p, n, -IceBody(p)));

            // 녹은 물: 둘레가 들쭉날쭉한 얕은 웅덩이와 튄 방울
            IcePool(m, -0.0015f, -0.0020f, 0.0255f, 0.0008f, 44, 3f);
            IcePool(m, -0.0235f, -0.0225f, 0.0022f, 0.0010f, 12, 11f);
            IcePool(m, 0.0245f, -0.0190f, 0.0015f, 0.0008f, 10, 17f);
            return m;
        }

        /// <summary>바닥에 고인 물: 가장자리가 도톰하게 말려 빛을 문다.</summary>
        static void IcePool(MeshData m, float x, float z, float radius, float height, int sides, float seed)
        {
            Paint body = Paint.Clear(0.20f, 0.37f, 0.52f, 0.06f), rim = Paint.Clear(0.50f, 0.74f, 0.92f, 0.35f);
            float h = height;
            m.Append(Shapes.Lathe(Shapes.Profile(radius, 0f, radius * 0.985f, h * 0.55f, radius * 0.95f, h * 0.92f, radius * 0.85f, h, 0f, h), sides, body, 80f,
                (a, y) => 0.74f + 0.52f * Noise.At(V3.Cos(a) * 1.9f + seed, V3.Sin(a) * 1.9f + seed, seed),
                (a, y) => y > h * 0.4f && y < h * 0.7f ? rim : body), Xform.Move(x, ChemFloor, z));
        }

        // ───── 드라이아이스 ─────

        const float DryHx = 0.0190f, DryHy = 0.0150f, DryHz = 0.0165f;

        // 드라이아이스는 얼음과 반대쪽으로 돌아앉는다 (−20°)
        static Vec3f DryIceTurn(Vec3f v) { return V3.Of(0.9396926f * v.x + 0.3420201f * v.z, v.y, -0.3420201f * v.x + 0.9396926f * v.z); }

        /// <summary>톱으로 켠 덩어리: 면은 반듯하고, 모서리는 가루가 되어 부스러지고, 한쪽 귀퉁이는 떨어져 나갔다.</summary>
        static float DryIceBlock(Vec3f p)
        {
            Vec3f q = DryIceTurn(p);
            q.y -= -0.0015f;
            float d = Sculpt.Box(q, V3.Zero, DryHx, DryHy, DryHz, 0.0012f);
            if (d > 0.004f || d < -0.007f) return d;
            // 두 면이 만나는 곳까지의 거리: 가까울수록 많이 부스러졌다
            float x = DryHx - Math.Abs(q.x), y = DryHy - Math.Abs(q.y), z = DryHz - Math.Abs(q.z);
            float edge = Math.Max(Math.Min(x, y), Math.Max(Math.Min(y, z), Math.Min(x, z)));
            edge = Math.Min(Math.Max(x, y), Math.Min(Math.Max(y, z), Math.Max(x, z)));
            float crumb = V3.Step(0.0050f, 0f, edge), grit = Noise.At(q.x * 300f + 5f, q.y * 300f, q.z * 300f), lump = Noise.At(q.x * 130f, q.y * 130f + 9f, q.z * 130f);
            d += crumb * (0.0006f + 0.0024f * lump * lump + 0.0009f * grit) + (grit - 0.5f) * 0.00035f;
            // 떨어져 나간 귀퉁이: 거친 단면
            float cut = q.x * 0.62f + q.y * 0.66f - q.z * 0.42f - 0.0212f + (lump - 0.5f) * 0.0030f;
            return Math.Max(d, cut);
        }

        static Paint DryIceSkin(Vec3f p, Vec3f n)
        {
            Vec3f q = DryIceTurn(p);
            float grain = Noise.Fbm(q.x * 260f, q.y * 260f, q.z * 260f, 2), saw = Noise.At(q.x * 40f, q.y * 900f, q.z * 40f);
            // 등빛이 누렇기 때문에 푸른 쪽으로 치우쳐야 흰 서리로 보인다
            Paint chalk = Paint.Of(0.56f, 0.70f, 0.94f, 0f, 1f), shade = Paint.Of(0.30f, 0.44f, 0.72f, 0f, 0.96f);
            float open = DryIceBlock(V3.Mad(p, n, -0.0026f)) + 0.0026f;                 // 모서리일수록 크다
            float bright = 0.42f + 0.36f * grain + 0.30f * V3.Clamp01(open / 0.0012f) - 0.16f * saw * V3.Clamp01(1f - Math.Abs(n.y) * 1.4f);
            Paint c = Paint.Lerp(shade, chalk, V3.Clamp01(bright + 0.18f * n.y));
            // 밑은 안개에 잠겨 푸르게 어둡다
            return ChemFill(c.Cavity(V3.Mix(0.55f, 1f, V3.Step(-0.014f, -0.004f, p.y))), n, 0.55f);
        }

        // 바닥을 기는 안개: 덩이마다 자리(xz)와 반지름, 높이
        static readonly Vec4f[] DryIceFogs =
        {
            new Vec4f(-0.0200f, -0.0150f, 0.0088f, 0.0068f), new Vec4f(-0.0075f, -0.0212f, 0.0085f, 0.0060f), new Vec4f(0.0062f, -0.0205f, 0.0092f, 0.0074f), new Vec4f(0.0195f, -0.0145f, 0.0084f, 0.0058f),
            new Vec4f(0.0228f, -0.0010f, 0.0072f, 0.0064f), new Vec4f(0.0205f, 0.0135f, 0.0086f, 0.0060f), new Vec4f(0.0070f, 0.0210f, 0.0080f, 0.0066f), new Vec4f(-0.0090f, 0.0205f, 0.0088f, 0.0058f),
            new Vec4f(-0.0215f, 0.0120f, 0.0078f, 0.0068f), new Vec4f(-0.0232f, -0.0015f, 0.0070f, 0.0058f),
        };

        static float DryIceFog(Vec3f p)
        {
            float d = 1f;
            for (int i = 0; i < DryIceFogs.Length; i++)
            {
                Vec4f f = DryIceFogs[i];
                float dx = p.x - f.x, dz = p.z - f.y;
                if (dx * dx + dz * dz > 0.0004f) continue;
                d = Sculpt.Blend(d, Sculpt.Egg(p, V3.Of(f.x, ChemFloor + f.w * 0.30f, f.y), f.z, f.w * 0.85f, f.z), 0.0040f);
            }
            float roll = Noise.At(p.x * 170f + 2f, p.y * 230f, p.z * 170f + 4f);
            d += (roll - 0.55f) * 0.0030f;
            return Math.Max(d, ChemFloor - p.y);
        }

        /// <summary>드라이아이스: 서리가 앉은 하얀 덩어리와, 그 밑에서 흘러나와 바닥을 기는 찬 안개.</summary>
        static MeshData DryIce()
        {
            MeshData m = Sculpt.Mesh(DryIceBlock, V3.Of(-0.0275f, -0.0185f, -0.0265f), V3.Of(0.0275f, 0.0175f, 0.0265f), 0.0022f, DryIceSkin);
            m.Append(Sculpt.Mesh(DryIceFog, V3.Of(-0.0320f, -0.0200f, -0.0320f), V3.Of(0.0320f, -0.0065f, 0.0320f), 0.0024f, (p, n) =>
            {
                float up = V3.Step(ChemFloor, ChemFloor + 0.0075f, p.y);
                Paint c = Paint.Lerp(Paint.Of(0.26f, 0.36f, 0.56f, 0f, 1f), Paint.Of(0.46f, 0.58f, 0.80f, 0f, 1f), up);
                c.glow = 0.30f + 0.25f * up;
                return c;
            }));
            return m;
        }

        static MeshData Coolant() { return Shapes.Box(0.022f, 0.036f, 0.022f, 0.004f, Paint.Of(0.15f, 0.5f, 0.85f, 0.6f, 0.3f)); }
        static MeshData Gunpowder() { return Shapes.Box(0.034f, 0.032f, 0.034f, 0.004f, Paint.Of(0.35f, 0.2f, 0.1f, 0f, 0.6f)); }
        static MeshData Acid() { return Shapes.Box(0.026f, 0.036f, 0.026f, 0.004f, Paint.Clear(0.65f, 0.95f, 0.15f, 0.05f)); }
        static MeshData Smoke() { return Shapes.Box(0.026f, 0.030f, 0.026f, 0.004f, Paint.OldBrass); }
        static MeshData Polish() { return Shapes.Box(0.030f, 0.020f, 0.030f, 0.004f, Paint.Of(0.95f, 0.9f, 0.7f, 0f, 0.4f)); }
        // ───── 스펀지 ─────

        // 구멍을 미리 칸에 나눠 담아 둔다: 점마다 가까운 구멍만 보면 된다
        const float SpongeBin = 0.008f;
        const int SpongeNx = 8, SpongeNy = 5, SpongeNz = 7;

        sealed class SpongeHoles
        {
            public readonly List<Vec4f>[] bins = new List<Vec4f>[SpongeNx * SpongeNy * SpongeNz];

            public static int Bin(float v, int n, float half) { return Math.Max(0, Math.Min(n - 1, (int)((v + half) / SpongeBin))); }

            public List<Vec4f> Near(Vec3f p) { return bins[(Bin(p.z, SpongeNz, 0.028f) * SpongeNy + Bin(p.y, SpongeNy, 0.020f)) * SpongeNx + Bin(p.x, SpongeNx, 0.032f)]; }

            public void Add(Vec3f c, float r)
            {
                float reach = r + 0.0045f;
                for (int k = Bin(c.z - reach, SpongeNz, 0.028f); k <= Bin(c.z + reach, SpongeNz, 0.028f); k++)
                    for (int j = Bin(c.y - reach, SpongeNy, 0.020f); j <= Bin(c.y + reach, SpongeNy, 0.020f); j++)
                        for (int i = Bin(c.x - reach, SpongeNx, 0.032f); i <= Bin(c.x + reach, SpongeNx, 0.032f); i++)
                        {
                            int at = (k * SpongeNy + j) * SpongeNx + i;
                            (bins[at] ?? (bins[at] = new List<Vec4f>())).Add(new Vec4f(c, r));
                        }
            }
        }

        const float SpongeHx = 0.0238f, SpongeHy = 0.0118f, SpongeHz = 0.0178f;

        /// <summary>스펀지의 겉모양: 오른쪽 앞 귀퉁이가 눌려 납작하고, 가운데가 조금 부풀었다.</summary>
        static float SpongeBody(Vec3f q)
        {
            float dx = q.x - SpongeHx, dz = q.z + SpongeHz, squeeze = V3.Step(0.021f, 0.004f, (float)Math.Sqrt(dx * dx + dz * dz));
            float y = q.y + SpongeHy;                       // 바닥에서 잰 높이
            y *= 1f + 0.95f * squeeze;
            float puff = 0.0010f * (1f - Math.Abs(q.x) / SpongeHx * 0.8f);
            return Sculpt.Box(V3.Of(q.x * (1f - 0.05f * squeeze), y - SpongeHy, q.z), V3.Zero, SpongeHx, SpongeHy + puff, SpongeHz, 0.0036f) * (1f - 0.35f * squeeze);
        }

        /// <summary>스펀지: 크고 작은 구멍이 숭숭 뚫린 노란 덩어리. 한 귀퉁이가 눌렸고 밑은 물을 먹어 짙다.</summary>
        static MeshData Sponge()
        {
            var holes = new SpongeHoles();
            var placed = new List<Vec4f>();
            var rng = new XorShift32(90210);
            // 면마다 구멍을 던져 보고, 이미 있는 구멍과 너무 겹치면 버린다. 큰 것부터 놓는다
            for (int i = 0; i < 900 && placed.Count < 120; i++)
            {
                float big = 1f - placed.Count / 120f, r = V3.Mix(0.0011f, 0.0040f, big * big) * (0.8f + 0.4f * rng.NextFloat());
                float u = rng.NextFloat() * 2f - 1f, v = rng.NextFloat() * 2f - 1f, face = rng.NextFloat();
                Vec3f c = face < 0.40f ? V3.Of(u * SpongeHx, SpongeHy + r * 0.10f, v * SpongeHz)
                    : face < 0.68f ? V3.Of(u * SpongeHx, v * SpongeHy, -SpongeHz - r * 0.10f)
                    : face < 0.80f ? V3.Of(u * SpongeHx, v * SpongeHy, SpongeHz + r * 0.10f)
                    : V3.Of((face < 0.92f ? -1f : 1f) * (SpongeHx + r * 0.10f), v * SpongeHy, u * SpongeHz);
                bool clash = false;
                for (int k = 0; k < placed.Count && !clash; k++) clash = V3.Dist(c, V3.Of(placed[k].x, placed[k].y, placed[k].z)) < (r + placed[k].w) * 0.98f + 0.0007f;
                if (clash) continue;
                placed.Add(new Vec4f(c, r));
                holes.Add(c, r);
            }
            Func<Vec3f, float> sdf = p =>
            {
                Vec3f q = SpongeTurn(p);
                float d = SpongeBody(q);
                if (d > 0.004f || d < -0.006f) return d;
                List<Vec4f> near = holes.Near(q);
                if (near == null) return d;
                for (int i = 0; i < near.Count; i++)
                {
                    Vec4f h = near[i];
                    d = Sculpt.Carve(d, Sculpt.Ball(q, V3.Of(h.x, h.y, h.z), h.w), 0.0009f);
                }
                return d;
            };
            return Sculpt.Mesh(sdf, V3.Of(-0.0300f, -0.0200f, -0.0270f), V3.Of(0.0300f, 0.0090f, 0.0270f), 0.0020f, (p, n) =>
            {
                Vec3f q = SpongeTurn(p);
                float deep = V3.Clamp01(-SpongeBody(q) / 0.0024f), wet = V3.Step(-0.0095f, -0.0150f, p.y + 0.0040f * (Noise.At(p.x * 110f, 3f, p.z * 110f) - 0.5f));
                float pore = Noise.At(q.x * 420f, q.y * 420f, q.z * 420f);
                Paint dry = Paint.Of(0.68f, 0.58f, 0.12f, 0f, 1f), hole = Paint.Of(0.34f, 0.21f, 0.03f, 0f, 0.95f), damp = Paint.Of(0.42f, 0.28f, 0.03f, 0f, 0.42f);
                Paint c = Paint.Lerp(dry.Shade(0.86f + 0.24f * pore), hole, deep);
                c = Paint.Lerp(c, damp, wet * 0.85f);
                c.cavity = 1f - 0.55f * deep;
                return ChemFill(c, n, 0.55f);
            });
        }

        // 스펀지는 −12° 돌아앉고, 바닥이 상자의 바닥에 닿는다
        static Vec3f SpongeTurn(Vec3f v) { return V3.Of(0.9781476f * v.x + 0.2079117f * v.z, v.y - ChemFloor - SpongeHy, -0.2079117f * v.x + 0.9781476f * v.z); }
    }
}
