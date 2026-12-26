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

        // ───── 약품이 같이 쓰는 도구 ─────

        const float ChemMm = 0.001f;

        /// <summary>y = 0을 바닥으로 만든 모델을 상자의 바닥에 내려놓고, 앞면을 살린다.</summary>
        static MeshData ChemStand(MeshData m, float fill) { return ChemLit(new MeshData().Append(m, Xform.Move(0f, ChemFloor, 0f)), fill); }

        /// <summary>적은 점(mm)을 지나는 매끄러운 단면. sharp의 점은 꺾인다.</summary>
        static Vec2f[] ChemTurned(int per, float[] ry, params int[] sharp)
        {
            Vec2f[] p = Shapes.Profile(ry);
            for (int i = 0; i < p.Length; i++) p[i] = p[i] * ChemMm;
            return per <= 1 ? p : Shapes.SmoothProfile(p, per, sharp);
        }

        /// <summary>아래에서 위로만 가는 단면에서 높이 y의 반지름.</summary>
        static float ChemRadius(Vec2f[] profile, float y)
        {
            for (int i = 1; i < profile.Length; i++)
                if (y <= profile[i].y)
                {
                    float span = profile[i].y - profile[i - 1].y;
                    return span < 1e-7f ? profile[i].x : V3.Mix(profile[i - 1].x, profile[i].x, V3.Clamp01((y - profile[i - 1].y) / span));
                }
            return profile[profile.Length - 1].x;
        }

        /// <summary>둥근 몸통의 앞에 감은 종이: (u, v)는 앞 가운데에서 오른쪽으로 잰 길이와 높이. turn은 앞에서 돌아간 각이다.</summary>
        static Func<float, float, Vec3f> ChemWrap(Vec2f[] profile, float round, float lift, float turn = 0f)
        {
            return (u, v) =>
            {
                float a = -V3.Pi * 0.5f + turn * V3.Deg + u / round, r = ChemRadius(profile, v) + lift;
                return V3.Of(V3.Cos(a) * r, v, V3.Sin(a) * r);
            };
        }

        static int ChemInk(MeshData m, Func<float, float, Vec3f> on, Vec2f p, Paint c)
        {
            const float e = 0.0003f;
            Vec3f at = on(p.x, p.y), du = V3.Sub(on(p.x + e, p.y), on(p.x - e, p.y)), dv = V3.Sub(on(p.x, p.y + e), on(p.x, p.y - e));
            return m.Add(at, V3.Norm(V3.Cross(dv, du)), p, c);
        }

        /// <summary>면 위에 긋는 획. 정점 칠로는 번지는 무늬를, 얇은 판으로 얹어 칼같이 갈리게 한다. 단위는 mm.</summary>
        static void ChemStroke(MeshData m, Func<float, float, Vec3f> on, float ax, float ay, float bx, float by, float wide, Paint c, float wideEnd = -1f)
        {
            Vec2f a = new Vec2f(ax, ay) * ChemMm, b = new Vec2f(bx, by) * ChemMm, d = b - a;
            float len = Math.Max(1e-6f, d.Length);
            var left = new Vec2f(-d.y / len, d.x / len);
            int n = Math.Max(1, (int)Math.Ceiling(len / 0.0018f)), last = 0;
            for (int i = 0; i <= n; i++)
            {
                float k = i / (float)n, w = V3.Mix(wide, wideEnd < 0f ? wide : wideEnd, k) * 0.5f * ChemMm;
                Vec2f p = a + d * k;
                int at = ChemInk(m, on, p + left * w, c);
                ChemInk(m, on, p - left * w, c);
                if (i > 0) m.Quad(last, at, at + 1, last + 1);
                last = at;
            }
        }

        /// <summary>면 위에 붙이는 조각. 외곽선은 (cx, cy)에서 다 보이는 모양을 시계 방향으로 적는다 (mm). 가운데에서 가장자리로 칠이 변한다.</summary>
        static void ChemPatch(MeshData m, Func<float, float, Vec3f> on, float cx, float cy, Vec2f[] outline, int rings, Paint middle, Paint edge)
        {
            var c = new Vec2f(cx, cy) * ChemMm;
            int center = ChemInk(m, on, c, middle), n = outline.Length;
            for (int j = 1; j <= rings; j++)
            {
                float k = j / (float)rings;
                int ring = m.VertexCount;
                for (int i = 0; i < n; i++) ChemInk(m, on, c + outline[i] * (ChemMm * k), Paint.Lerp(middle, edge, k));
                for (int i = 0; i < n; i++)
                {
                    int e = (i + 1) % n;
                    if (j == 1) m.Tri(center, ring + i, ring + e);
                    else m.Quad(ring - n + i, ring + i, ring + e, ring - n + e);
                }
            }
        }

        static Vec2f[] ChemOval(float rx, float ry, int n)
        {
            var o = new Vec2f[n];
            for (int i = 0; i < n; i++) o[i] = new Vec2f(V3.Sin(V3.Tau * i / n) * rx, V3.Cos(V3.Tau * i / n) * ry);
            return o;
        }

        // ───── 냉각 스프레이 ─────

        const float CoolantR = 0.0125f, CoolantLow = 0.0024f, CoolantHigh = 0.0262f;

        // 찌그러진 자리: 앞에서 잰 각, 높이, 가로와 세로 반지름, 깊이 (mm)
        static readonly float[] CoolantDents = { 60f, 17f, 6.5f, 5.0f, 3.0f, -58f, 17f, 5.5f, 4.2f, 2.8f, -100f, 11f, 5f, 5f, 2.2f };

        static Vec3f CoolantSkin(float a, float y, float lift)
        {
            float r = CoolantR + lift;
            for (int i = 0; i < CoolantDents.Length; i += 5)
            {
                float d = a + V3.Pi * 0.5f - CoolantDents[i] * V3.Deg;
                d -= V3.Tau * (float)Math.Round(d / V3.Tau);
                float u = d * CoolantR / (CoolantDents[i + 2] * ChemMm), v = (y - CoolantDents[i + 1] * ChemMm) / (CoolantDents[i + 3] * ChemMm);
                r -= CoolantDents[i + 4] * ChemMm * V3.Step(1f, 0.1f, (float)Math.Sqrt(u * u + v * v));
            }
            return V3.Of(V3.Cos(a) * r, y, V3.Sin(a) * r);
        }

        /// <summary>냉각 스프레이: 찌그러진 파란 깡통에 하얀 눈송이. 빨간 빨대가 꽂혔고, 밑동에는 서리가 엉겼다.</summary>
        static MeshData Coolant()
        {
            Paint steel = Paint.Of(0.74f, 0.77f, 0.82f, 1f, 0.26f), blue = Paint.Of(0.02f, 0.20f, 0.68f, 0.25f, 0.28f), navy = Paint.Of(0.01f, 0.05f, 0.22f, 0.25f, 0.30f);
            Paint white = Paint.Of(0.92f, 0.96f, 1f, 0f, 0.42f), frost = Paint.Of(0.80f, 0.92f, 1f, 0f, 1f), red = Paint.Of(0.92f, 0.05f, 0.03f, 0f, 0.28f);
            var m = new MeshData();
            m.Append(Shapes.Sheet(56, 18, (u, v) => CoolantSkin(u >= 1f ? 0f : u * V3.Tau, V3.Mix(CoolantLow, CoolantHigh, v), 0f), (u, v) =>
            {
                float y = V3.Mix(CoolantLow, CoolantHigh, v), a = u * V3.Tau;
                Vec3f p = CoolantSkin(a, y, 0f);
                Paint c = y < 0.0070f ? navy : (y > 0.0240f ? white : blue);
                c.cavity = 1f - 0.60f * V3.Clamp01((CoolantR - (float)Math.Sqrt(p.x * p.x + p.z * p.z)) / 0.0018f);
                float worn = Noise.Fbm(p.x * 520f, p.y * 420f, p.z * 520f, 2);
                c = Paint.Lerp(c, steel, V3.Step(0.74f, 0.80f, worn) * 0.8f);
                float ice = p.y + (Noise.Fbm(p.x * 210f + 4f, p.y * 130f, p.z * 210f, 3) - 0.5f) * 0.012f;
                return Paint.Lerp(c, frost, V3.Step(0.0068f, 0.0040f, ice));
            }, 40f));
            // 밑테, 어깨의 말린 테, 둥근 지붕, 노즐 받침
            m.Append(Shapes.Lathe(ChemTurned(1, new[] { 0f, 0f, 11.6f, 0f, 12.6f, 0.5f, 12.9f, 1.2f, 12.6f, 2.0f, 12.3f, 2.5f }), 40, frost, 60f));
            m.Append(Shapes.Lathe(ChemTurned(1, new[] { 12.3f, 25.9f, 12.9f, 26.3f, 13.2f, 26.9f, 13.0f, 27.6f, 12.3f, 27.9f, 11.7f, 27.7f, 11.4f, 28.1f, 10.6f, 29.7f, 9.2f, 31.3f, 7.4f, 32.4f, 6.0f, 32.8f,
                6.1f, 33.4f, 5.7f, 34.0f, 5.0f, 34.0f, 4.6f, 33.3f, 0f, 33.3f }), 40, steel, 40f, null, (a, y) => steel.Cavity(y > 0.0276f && y < 0.0282f || y > 0.0326f && y < 0.0334f ? 0.35f : 1f)));
            m.Append(Shapes.Lathe(ChemTurned(1, new[] { 3.5f, 33.2f, 3.6f, 38.4f, 3.2f, 39.4f, 2.4f, 39.6f, 1.2f, 39.1f, 0f, 39.0f }), 24, white, 40f, (a, y) => 1f + (y < 0.038f ? 0.035f * V3.Sin(a * 12f) : 0f)));
            // 빨대는 왼쪽 앞으로 길게 뻗는다: 멀리서도 스프레이로 읽히게
            Vec3f mouth = V3.Of(-0.0026f, 0.0368f, -0.0014f), along = V3.Norm(V3.Of(-0.86f, 0.12f, -0.42f));
            m.Append(Shapes.Rod(mouth, V3.Mad(mouth, along, 0.0032f), 0.0019f, 14, Paint.Of(0.10f, 0.11f, 0.14f, 0f, 0.4f)));
            Vec3f tip = V3.Mad(mouth, along, 0.0245f);
            m.Append(Shapes.Tube(new[] { V3.Mad(mouth, along, 0.002f), V3.Mad(mouth, along, 0.013f), V3.Add(tip, V3.Of(0f, -0.0007f, 0f)) }, 0.00105f, 12, false, red));
            m.Append(Shapes.Rod(V3.Add(tip, V3.Of(0f, -0.0007f, 0f)), V3.Add(V3.Mad(tip, along, 0.0002f), V3.Of(0f, -0.0007f, 0f)), 0.00065f, 8, Paint.Black));

            // 눈송이: 여섯 가지에 곁가지 두 쌍씩
            Func<float, float, Vec3f> on = (u, v) => CoolantSkin(-V3.Pi * 0.5f + u / CoolantR, v, 0.00022f);
            Paint ink = white.Glow(0.12f);
            for (int i = 0; i < 6; i++)
            {
                float a = (i * 60f + 90f) * V3.Deg, x = V3.Cos(a), y = V3.Sin(a);
                ChemStroke(m, on, 0f, 15.6f, x * 7.2f, 15.6f + y * 7.2f, 1.25f, ink);
                for (int s = -1; s <= 1; s += 2)
                    for (int k = 0; k < 2; k++)
                    {
                        float at = 3.0f + k * 2.1f, b = a + s * 55f * V3.Deg, len = 2.6f - k * 0.6f;
                        ChemStroke(m, on, x * at, 15.6f + y * at, x * at + V3.Cos(b) * len, 15.6f + y * at + V3.Sin(b) * len, 0.95f, ink);
                    }
            }
            // 밑동의 서리: 울퉁불퉁한 덩이가 테를 감싸고 바닥으로 번진다
            var rng = new XorShift32(77);
            Paint ice = Paint.Of(0.62f, 0.84f, 1f, 0f, 0.35f);
            MeshData crystal = Shapes.Lathe(Shapes.Profile(0.6f, -0.4f, 1f, 0.2f, 0.7f, 1.1f, 0f, 1.7f), 6, ice, 20f);
            m.Append(Shapes.Lathe(ChemTurned(1, new[] { 15.6f, 0f, 14.4f, 0.7f, 12.8f, 1.5f, 12.4f, 2.6f }), 40, frost, 60f, (a, y) => y > 0.0012f ? 1f : 0.90f + 0.24f * Noise.At(V3.Cos(a) * 3.5f + 5f, 2f, V3.Sin(a) * 3.5f)));
            for (int i = 0; i < 20; i++)
            {
                // 결정: 모난 조각이 바깥으로 비스듬히 자란다
                float a = V3.Tau * (i + 0.8f * rng.NextFloat()) / 20f, k = rng.NextFloat(), size = 0.0010f + 0.0014f * k * k, r = 0.0128f + 0.0008f * rng.NextFloat();
                Vec3f outward = V3.Of(V3.Cos(a), 0.9f + rng.NextFloat(), V3.Sin(a));
                m.Append(crystal, Xform.Move(V3.Cos(a) * r, size * 1.05f, V3.Sin(a) * r) * Xform.YTo(outward) * Xform.Scale(size, size * (1.1f + 0.8f * k), size));
            }
            return ChemStand(m, 0.16f);
        }

        // ───── 화약 ─────

        /// <summary>화약통: 쇠테를 두른 작은 나무통. 뚜껑에서 심지가 말려 나와 끝이 타고, 앞에는 까만 알갱이가 샜다.</summary>
        static MeshData Gunpowder()
        {
            const int staves = 14;
            Paint wood = Paint.Of(0.52f, 0.27f, 0.11f, 0f, 0.55f), dark = Paint.Of(0.13f, 0.055f, 0.025f, 0f, 0.75f), iron = Paint.Of(0.36f, 0.37f, 0.41f, 1f, 0.42f), rust = Paint.Of(0.36f, 0.15f, 0.07f, 0.4f, 0.75f);
            Vec2f[] belly = ChemTurned(4, new[] { 13.2f, 0f, 15.2f, 6f, 16.2f, 14.5f, 15.2f, 23f, 13.2f, 29f });
            var keg = new MeshData();
            // 널: 하나마다 네 점, 첫 점이 틈이다
            keg.Append(Shapes.Sheet(staves * 4, 13, (u, v) =>
            {
                float s = u * staves * 4f, k = s - 4f * (float)Math.Floor(s / 4f), y = v * 0.029f;
                float part = k < 0.5f ? 0f : (k < 1.5f ? 0.16f : (k < 2.5f ? 0.5f : 0.84f)), a = u >= 1f ? 0f : ((float)Math.Floor(s / 4f + 0.01f) + part) / staves * V3.Tau;
                float r = ChemRadius(belly, y) - (k < 0.5f ? 0.0011f : 0f) + (k > 1.5f && k < 2.5f ? 0.0002f : 0f);
                return V3.Of(V3.Cos(a) * r, y, V3.Sin(a) * r);
            }, (u, v) =>
            {
                float s = u * staves * 4f;
                int i = (int)Math.Floor(s / 4f + 0.01f) % staves;
                bool gap = s - 4f * (float)Math.Floor(s / 4f + 0.01f) < 0.5f;
                float grain = Noise.At(s * 1.7f, v * 5f, 2f), tone = 0.74f + 0.5f * Noise.At(i * 3.7f, 1f, 5f);
                Paint c = Paint.Lerp(wood, dark, V3.Step(0.55f, 0.95f, grain) * 0.6f).Shade(tone);
                c = Paint.Lerp(c, dark, V3.Step(0.16f, 0f, v) * 0.7f);
                return gap ? dark.Cavity(0.15f) : c;
            }, 28f));
            // 널의 마구리와 안쪽 턱, 뚜껑
            keg.Append(Shapes.Lathe(ChemTurned(1, new[] { 13.0f, 28.9f, 12.6f, 29.6f, 11.6f, 29.6f, 11.3f, 27.2f, 0f, 27.2f }), staves * 4, wood, 30f, null,
                (a, y) => y < 0.0275f ? Paint.Lerp(wood, dark, 0.25f) : wood.Shade(1.25f)));
            keg.Append(Shapes.Lathe(ChemTurned(1, new[] { 0f, 0f, 13.2f, 0f }), 28, dark));
            Func<float, float, Vec3f> lid = (u, v) => V3.Of(u, 0.0274f, v);
            for (int i = -1; i <= 1; i++)
            {
                float half = (float)Math.Sqrt(11.1f * 11.1f - i * i * 30f);
                ChemStroke(keg, lid, -half, i * 5.5f, half, i * 5.5f, 0.7f, dark.Cavity(0.2f));
            }
            // 쇠테 넷과 못
            float[] hoops = { 1.6f, 7.0f, 21.4f, 26.6f };
            for (int i = 0; i < hoops.Length; i++)
            {
                float y = hoops[i], half = 1.25f, lo = ChemRadius(belly, (y - half) * ChemMm) * 1000f, hi = ChemRadius(belly, (y + half) * ChemMm) * 1000f;
                keg.Append(Shapes.Lathe(ChemTurned(1, new[] { lo - 0.6f, y - half, lo + 0.45f, y - half, lo + 0.75f, y - half + 0.35f, hi + 0.75f, y + half - 0.35f, hi + 0.45f, y + half, hi - 0.6f, y + half }), 36, iron, 30f, null,
                    (a, h) => Paint.Lerp(iron, rust, V3.Step(0.50f, 0.72f, Noise.Fbm(V3.Cos(a) * 5f, h * 300f, V3.Sin(a) * 5f + 3f, 3)))));
                for (int k = 0; k < 2; k++)
                {
                    float a = (-128f + k * 9f + i * 3f) * V3.Deg, r = (lo + hi) * 0.5f * ChemMm + 0.0008f;
                    keg.Append(Shapes.Ball(0.0008f, 0.0008f, 0.0008f, 6, iron.Shade(1.5f)), Xform.Move(V3.Cos(a) * r, y * ChemMm, V3.Sin(a) * r));
                }
            }
            // 경고: 빨간 마름모에 까만 불꽃
            Paint red = Paint.Of(0.86f, 0.035f, 0.02f, 0f, 0.45f).Glow(0.10f), cream = Paint.Of(0.96f, 0.84f, 0.60f, 0f, 0.6f), black = Paint.Of(0.02f, 0.012f, 0.012f, 0f, 0.6f);
            ChemPatch(keg, ChemWrap(belly, 0.0162f, 0.0005f), 0f, 14.2f, ChemDiamond(7.6f), 5, cream, cream);
            ChemPatch(keg, ChemWrap(belly, 0.0162f, 0.0008f), 0f, 14.2f, ChemDiamond(6.6f), 5, red, red);
            Vec2f[] flame =
            {
                new Vec2f(0.3f, 4.6f), new Vec2f(1.0f, 2.8f), new Vec2f(2.2f, 1.2f), new Vec2f(2.7f, -0.6f), new Vec2f(2.0f, -2.4f), new Vec2f(0f, -3.2f),
                new Vec2f(-2.0f, -2.4f), new Vec2f(-2.7f, -0.6f), new Vec2f(-2.2f, 1.5f), new Vec2f(-1.3f, 0.9f), new Vec2f(-0.9f, 2.7f),
            };
            ChemPatch(keg, ChemWrap(belly, 0.0162f, 0.0011f), 0f, 13.9f, flame, 2, black, black);
            ChemPatch(keg, ChemWrap(belly, 0.0162f, 0.0014f), 0f, 12.6f, ChemOval(0.9f, 1.4f, 10), 1, red, red);

            // 심지: 뚜껑의 마개에서 한 바퀴 말려 오른쪽 위로 나온다
            Paint cord = Paint.Of(0.80f, 0.68f, 0.46f, 0f, 0.95f), burnt = Paint.Of(0.05f, 0.035f, 0.03f, 0f, 0.9f), ember = Paint.Of(1f, 0.36f, 0.06f, 0f, 0.8f);
            keg.Append(Shapes.Lathe(ChemTurned(1, new[] { 3.3f, 27f, 3.1f, 29f, 2.6f, 29.5f, 0f, 29.3f }), 18, dark.Shade(1.6f), 30f));
            Vec3f[] fuse = Shapes.Spline(new[]
            {
                V3.Of(0f, 0.0285f, 0f), V3.Of(0.0005f, 0.0335f, -0.0005f), V3.Of(-0.0040f, 0.0368f, -0.0030f), V3.Of(-0.0085f, 0.0345f, -0.0025f),
                V3.Of(-0.0075f, 0.0312f, 0.0020f), V3.Of(-0.0005f, 0.0320f, 0.0035f), V3.Of(0.0065f, 0.0350f, 0.0000f), V3.Of(0.0112f, 0.0395f, -0.0035f),
            }, 6);
            keg.Append(Shapes.Tube(fuse, k => 0.00115f, 7, false, cord, 1f, null, true, 60f, (k, w) =>
            {
                float twist = V3.Sin(w + k * 80f);
                Paint c = Paint.Lerp(cord, dark, V3.Step(0.1f, 0.9f, twist) * 0.65f);
                return k > 0.95f ? ember.Glow(5f) : Paint.Lerp(c, burnt, V3.Step(0.80f, 0.90f, k));
            }));
            Vec3f tip = fuse[fuse.Length - 1];
            keg.Append(Shapes.Ball(0.0017f, 0.0017f, 0.0017f, 10, ember.Glow(6f)), Xform.Move(tip));
            var rng = new XorShift32(4242);
            for (int i = 0; i < 9; i++)
            {
                Vec3f d = V3.Norm(V3.Of(rng.NextFloat() * 2f - 1f, rng.NextFloat() * 1.2f - 0.2f, rng.NextFloat() * 2f - 1f));
                keg.Append(Shapes.Tube(new[] { V3.Mad(tip, d, 0.0010f), V3.Mad(tip, d, 0.0026f + 0.0014f * rng.NextFloat()) }, k => 0.00035f * (1f - 0.8f * k), 4, false, Paint.Of(1f, 0.66f, 0.18f, 0f, 0.8f).Glow(5f)));
            }

            var m = new MeshData().Append(keg, Xform.Move(-0.0045f, 0f, 0.0060f));
            // 샌 화약: 통 앞의 작은 더미와 굴러 나간 알갱이
            Paint powder = Paint.Of(0.045f, 0.045f, 0.055f, 0.35f, 0.38f);
            m.Append(Shapes.Lathe(ChemTurned(3, new[] { 9.0f, 0f, 6.0f, 1.2f, 2.6f, 3.0f, 0f, 3.7f }), 26, powder, 50f, (a, y) => 0.84f + 0.32f * Noise.At(V3.Cos(a) * 2f + 5f, y * 900f, V3.Sin(a) * 2f)), Xform.Move(0.0150f, 0f, -0.0130f));
            MeshData grain = Shapes.Ball(1f, 0.8f, 0.9f, 5, powder.Shade(2.2f)).Smooth(10f);
            for (int i = 0; i < 34; i++)
            {
                float a = V3.Tau * rng.NextFloat(), far = 0.0105f * (float)Math.Sqrt(rng.NextFloat()), size = 0.0005f + 0.0006f * rng.NextFloat();
                float x = 0.0150f + V3.Cos(a) * far * (i % 4 == 0 ? 1.0f : 0.8f) - (i % 4 == 0 ? 0.008f * rng.NextFloat() : 0f), z = -0.0130f + V3.Sin(a) * far;
                float dx = x - 0.0150f, dz = z + 0.0130f, up = 0.0037f * V3.Clamp01(1f - (float)Math.Sqrt(dx * dx + dz * dz) / 0.0085f);
                m.Append(grain, Xform.Move(x, up + size * 0.5f, z) * Xform.RotY(a * 57f) * Xform.Scale(size));
            }
            return ChemStand(m, 0.20f);
        }

        /// <summary>모서리마다 변을 셋으로 나눈 마름모 (둥근 몸통에 감기도록).</summary>
        static Vec2f[] ChemDiamond(float r)
        {
            var o = new Vec2f[16];
            for (int i = 0; i < 16; i++)
            {
                float k = (i % 4) / 4f;
                Vec2f a = new Vec2f(V3.Sin(V3.Tau * (i / 4) / 4f), V3.Cos(V3.Tau * (i / 4) / 4f)), b = new Vec2f(V3.Sin(V3.Tau * (i / 4 + 1) / 4f), V3.Cos(V3.Tau * (i / 4 + 1) / 4f));
                o[i] = (a * (1f - k) + b * k) * r;
            }
            return o;
        }

        // ───── 염산 ─────

        /// <summary>염산: 땅딸막한 유리병에 연둣빛 액체가 찰랑인다. 흘러내린 방울이 해골 딱지를 파먹었다.</summary>
        static MeshData Acid()
        {
            const float level = 0.0205f;
            Vec2f[] wall = ChemTurned(3, new[] { 14.6f, 0.6f, 16.2f, 2.2f, 16.6f, 6f, 16.6f, 16f, 15.6f, 20.5f, 11.5f, 24.4f, 6.4f, 26.6f, 5.4f, 28.6f, 5.4f, 30.4f });
            Paint pale = Paint.Clear(0.42f, 0.55f, 0.46f, 0.05f), acid = Paint.Clear(0.55f, 0.84f, 0.02f, 0.05f), deep = Paint.Clear(0.16f, 0.36f, 0.01f, 0.06f), line = Paint.Clear(0.86f, 1f, 0.32f, 0.08f);
            var m = new MeshData();
            MeshData glass = Shapes.Lathe(wall, 44, pale, 60f);
            // 비치는 속은 겉에 칠한다: 액체는 가운데가 밝고 가장자리가 깊으며, 수면에는 밝은 줄이 선다
            m.Append(glass.Repaint((p, n, c) =>
            {
                float face = V3.Clamp01(V3.Dot(n, ChemEye)), wave = 0.0004f * V3.Sin(p.x * 260f);
                Paint liquid = Paint.Lerp(deep, acid, V3.Step(0.05f, 0.75f, face)).Glow(0.30f + 0.35f * face);
                float bubble = V3.Step(0.68f, 0.80f, Noise.At(p.x * 420f, p.y * 420f, p.z * 420f));
                liquid = Paint.Lerp(liquid, line.Glow(0.7f), bubble * 0.6f);
                if (p.y < 0.0025f) liquid = Paint.Lerp(liquid, pale, 0.5f);
                Paint r = Paint.Lerp(liquid, pale, V3.Step(level - 0.0004f, level + 0.0008f, p.y + wave));
                return Paint.Lerp(r, line.Glow(0.9f), V3.Step(0.0011f, 0.0003f, Math.Abs(p.y + wave - level + 0.0002f)));
            }));
            m.Append(Shapes.Lathe(ChemTurned(1, new[] { 0f, 0f, 13.6f, 0f, 14.6f, 0.6f }), 48, deep, 30f));
            // 두툼한 입술과 유리 마개
            Paint lip = Paint.Clear(0.55f, 0.68f, 0.56f, 0.05f);
            m.Append(Shapes.Lathe(ChemTurned(1, new[] { 5.4f, 29.8f, 7.0f, 30.2f, 7.5f, 31.1f, 7.0f, 32.0f, 5.6f, 32.3f, 4.0f, 32.1f }), 32, lip, 50f));
            m.Append(Shapes.Lathe(ChemTurned(3, new[] { 3.9f, 31.6f, 3.5f, 33.2f, 5.6f, 34.6f, 6.7f, 37.2f, 5.6f, 40.2f, 3.0f, 42.0f, 0f, 42.5f }), 8, lip, 30f, null,
                (a, y) => Paint.Lerp(Paint.Clear(0.10f, 0.24f, 0.20f, 0.04f), Paint.Clear(0.46f, 0.70f, 0.58f, 0.04f), 0.5f + 0.5f * V3.Sin(a * 4f + 0.8f) * V3.Step(0.0425f, 0.0385f, y))));

            // 딱지: 가장자리가 삭아 들쭉날쭉하다
            Paint paper = Paint.Of(0.97f, 0.88f, 0.64f, 0f, 0.7f).Glow(0.42f), scorch = Paint.Of(0.28f, 0.13f, 0.03f, 0f, 0.8f), ink = Paint.Of(0.025f, 0.02f, 0.02f, 0f, 0.6f);
            const float round = 0.0166f;
            Func<float, Func<float, float, Vec3f>> layer = h => ChemWrap(wall, round, h * ChemMm);
            const int edge = 64;
            Vec2f[] sheet = new Vec2f[edge], burn = new Vec2f[edge];
            for (int i = 0; i < edge; i++)
            {
                float a = V3.Tau * i / edge, sx = V3.Sin(a), sy = V3.Cos(a), box = Math.Min(10.2f / Math.Max(1e-3f, Math.Abs(sx)), 7.6f / Math.Max(1e-3f, Math.Abs(sy)));
                float x = sx * box, bite = 0.9f * Noise.At(i * 0.7f, 3f, 1f);
                // 방울이 지난 자리는 위에서부터 파였다
                if (sy > 0f) bite += 4.6f * V3.Step(2.3f, 0.6f, Math.Abs(x - 6.6f)) + 2.4f * V3.Step(1.8f, 0.5f, Math.Abs(x + 7.2f));
                if (sy < 0f) bite += 2.2f * V3.Step(2.2f, 0.5f, Math.Abs(x + 6.0f));
                burn[i] = new Vec2f(sx, sy) * (box - bite + 0.35f);
                sheet[i] = new Vec2f(sx, sy) * (box - bite - 0.5f);
            }
            ChemPatch(m, layer(0.25f), 0f, 10.6f, burn, 6, scorch, scorch);
            ChemPatch(m, layer(0.50f), 0f, 10.6f, sheet, 6, paper, Paint.Lerp(paper, scorch, 0.12f));
            // 엇갈린 뼈와 해골
            for (int s = -1; s <= 1; s += 2)
            {
                ChemStroke(m, layer(0.70f), -6.2f, 10.4f - s * 4.2f, 6.2f, 10.4f + s * 4.2f, 1.5f, ink);
                for (int e = -1; e <= 1; e += 2)
                    for (int k = -1; k <= 1; k += 2) ChemPatch(m, layer(0.72f), e * 6.2f - k * s * e * 0.5f, 10.4f + e * s * 4.2f + k * 0.8f, ChemOval(1.15f, 1.15f, 10), 1, ink, ink);
            }
            ChemPatch(m, layer(0.85f), 0f, 11.8f, ChemOval(5.3f, 5.0f, 24), 4, paper, paper);
            ChemPatch(m, layer(1.00f), 0f, 12.1f, ChemOval(4.6f, 4.2f, 24), 4, ink, ink);
            ChemPatch(m, layer(1.05f), 0f, 7.6f, new[] { new Vec2f(-2.7f, 1.8f), new Vec2f(0f, 1.8f), new Vec2f(2.7f, 1.8f), new Vec2f(2.4f, -1.8f), new Vec2f(0f, -2.1f), new Vec2f(-2.4f, -1.8f) }, 2, ink, ink);
            for (int s = -1; s <= 1; s += 2)
            {
                ChemPatch(m, layer(1.25f), s * 1.95f, 11.3f, ChemOval(1.35f, 1.45f, 12), 1, paper, paper);
                ChemStroke(m, layer(1.25f), s * 0.85f, 8.0f, s * 0.85f, 5.9f, 0.5f, paper);
            }
            ChemPatch(m, layer(1.25f), 0f, 9.1f, new[] { new Vec2f(0f, 0.9f), new Vec2f(0.75f, -0.5f), new Vec2f(-0.75f, -0.5f) }, 1, paper, paper);

            // 입술에서 흘러내린 방울: 어깨를 타고 내려와 딱지를 녹인다
            Paint drop = Paint.Clear(0.68f, 0.96f, 0.05f, 0.04f).Glow(0.65f);
            AcidDrip(m, wall, 23f, 30.5f, 10.2f, 1.25f, drop);
            AcidDrip(m, wall, -25f, 30.5f, 14.6f, 1.05f, drop);
            AcidDrip(m, wall, -58f, 30.5f, 18.5f, 0.95f, drop);
            // 바닥에 고인 산: 거품이 인다
            m.Append(Shapes.Lathe(ChemTurned(1, new[] { 5.6f, 0f, 5.4f, 0.6f, 4.6f, 0.9f, 0f, 0.8f }), 28, drop, 60f, (a, y) => 0.82f + 0.4f * Noise.At(V3.Cos(a) * 1.6f + 3f, 1f, V3.Sin(a) * 1.6f)), Xform.Move(0.0150f, 0f, -0.0130f));
            var rng = new XorShift32(91);
            for (int i = 0; i < 7; i++)
            {
                float a = V3.Tau * rng.NextFloat(), far = 0.0035f * rng.NextFloat(), size = 0.0006f + 0.0007f * rng.NextFloat();
                m.Append(Shapes.Ball(size, size, size, 8, line.Glow(0.5f)), Xform.Move(0.0160f + V3.Cos(a) * far, 0.0009f, -0.0145f + V3.Sin(a) * far));
            }
            return ChemStand(m, 0.10f);
        }

        /// <summary>병의 겉을 타고 내려오는 방울 줄기 (각은 앞에서, 높이와 굵기는 mm). 끝이 통통하다.</summary>
        static void AcidDrip(MeshData m, Vec2f[] wall, float deg, float from, float to, float thick, Paint c)
        {
            var path = new Vec3f[16];
            for (int i = 0; i < path.Length; i++)
            {
                float k = i / 15f, y = V3.Mix(from, to, k), a = (deg - 90f + 2.5f * V3.Sin(k * 5f)) * V3.Deg, r = Math.Max(ChemRadius(wall, y * ChemMm), y > 29.5f ? 0.0070f : 0f) + 0.0005f;
                path[i] = V3.Of(V3.Cos(a) * r, y * ChemMm, V3.Sin(a) * r);
            }
            m.Append(Shapes.Tube(path, k => thick * ChemMm * (0.55f + 0.20f * k + 0.75f * V3.Step(0.78f, 0.93f, k)) * (k > 0.97f ? 0.6f : 1f), 10, false, c));
        }

        // ───── 연막 향 ─────

        /// <summary>연막 향: 세 발 달린 놋쇠 향로. 뚫린 뚜껑 속에서 숯이 타고, 향 세 대의 끝이 빨갛다.</summary>
        static MeshData Smoke()
        {
            Paint brass = Paint.Of(0.84f, 0.60f, 0.27f, 1f, 0.30f), old = Paint.Of(0.30f, 0.19f, 0.09f, 1f, 0.55f), soot = Paint.Of(0.05f, 0.03f, 0.02f, 0.3f, 0.8f);
            Paint ember = Paint.Of(1f, 0.13f, 0.01f, 0f, 0.8f), hot = Paint.Of(1f, 0.40f, 0.06f, 0f, 0.8f);
            var m = new MeshData();
            Vec2f[] bowl = ChemTurned(2, new[] { 0f, 4.0f, 6.0f, 4.3f, 12.6f, 7.4f, 15.2f, 11.6f, 13.8f, 15.6f, 12.2f, 17.0f, 13.6f, 18.0f, 15.0f, 18.4f, 15.0f, 19.8f, 13.4f, 20.2f }, 6, 7, 8);
            m.Append(Shapes.Lathe(bowl, 40, brass, 40f, null, (a, y) =>
            {
                float grime = V3.Step(0.0022f, 0.0004f, Math.Abs(y - 0.0170f)) + 0.6f * V3.Step(0.42f, 0.70f, Noise.Fbm(V3.Cos(a) * 3f, y * 180f, V3.Sin(a) * 3f, 3)) + 0.6f * V3.Step(0.009f, 0.004f, y);
                return Paint.Lerp(brass, old, V3.Clamp01(grime));
            }));
            // 배에 두른 돋을 구슬과 연꽃잎
            for (int i = 0; i < 24; i++)
            {
                float a = V3.Tau * i / 24f;
                m.Append(Shapes.Ball(0.00105f, 0.00105f, 0.00105f, 6, brass.Shade(1.12f)), Xform.Move(V3.Cos(a) * 0.0143f, 0.0147f, V3.Sin(a) * 0.0143f));
            }
            // 뚜껑
            Vec2f[] dome = ChemTurned(3, new[] { 13.6f, 20.0f, 13.2f, 22.2f, 10.8f, 26.0f, 6.6f, 28.8f, 2.6f, 29.8f });
            m.Append(Shapes.Lathe(dome, 40, brass, 50f, null, (a, y) => Paint.Lerp(brass, old, V3.Step(0.0216f, 0.0203f, y) + 0.45f * V3.Step(0.45f, 0.70f, Noise.Fbm(V3.Cos(a) * 3f + 9f, y * 180f, V3.Sin(a) * 3f, 3)))));
            m.Append(Shapes.Lathe(ChemTurned(3, new[] { 3.4f, 29.4f, 3.4f, 30.4f, 1.8f, 31.2f, 3.1f, 33.2f, 2.3f, 35.0f, 0.6f, 36.8f, 0f, 37.2f }, 1), 20, brass, 40f));
            // 뚫린 구멍: 두 줄로 엇갈리고, 속의 숯이 아래에서 비친다
            Vec2f[] drop = { new Vec2f(0f, 1.25f), new Vec2f(0.42f, 0.5f), new Vec2f(0.78f, -0.2f), new Vec2f(0.72f, -0.75f), new Vec2f(0f, -1.1f), new Vec2f(-0.72f, -0.75f), new Vec2f(-0.78f, -0.2f), new Vec2f(-0.42f, 0.5f) };
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < 10; i++)
                {
                    float turn = (i + row * 0.5f) * 36f, big = row == 0 ? 2.45f : 1.65f, y = row == 0 ? 23.2f : 27.0f;
                    SmokeHole(m, ChemWrap(dome, 0.0125f, 0.00012f, turn), y, drop, big * 1.36f, brass.Shade(1.2f), brass.Shade(1.2f));
                    SmokeHole(m, ChemWrap(dome, 0.0125f, 0.00030f, turn), y, drop, big, soot, soot);
                    SmokeHole(m, ChemWrap(dome, 0.0125f, 0.00045f, turn), y - 0.15f * big, drop, big * 0.70f, hot.Glow(5f), ember.Glow(3.0f));
                }
            // 세 발: 무릎이 나온 짐승 발. 앞에 둘, 뒤에 하나
            for (int i = 0; i < 3; i++)
            {
                float a = (i * 120f - 145f) * V3.Deg, x = V3.Cos(a), z = V3.Sin(a);
                Vec3f[] leg = Shapes.Spline(new[] { V3.Of(x * 0.0100f, 0.0072f, z * 0.0100f), V3.Of(x * 0.0142f, 0.0058f, z * 0.0142f), V3.Of(x * 0.0138f, 0.0026f, z * 0.0138f), V3.Of(x * 0.0160f, 0.0012f, z * 0.0160f) }, 4);
                m.Append(Shapes.Tube(leg, k => k < 0.5f ? V3.Mix(0.0028f, 0.0015f, k * 2f) : 0.0015f, 8, false, brass));
                m.Append(Shapes.Ball(0.0021f, 0.0013f, 0.0021f, 12, brass), Xform.Move(x * 0.0165f, 0.0013f, z * 0.0165f));
            }
            // 양옆의 손잡이: 선 고리
            for (int s = -1; s <= 1; s += 2)
            {
                Vec3f[] ear = Shapes.Spline(new[] { V3.Of(s * 0.0138f, 0.0120f, 0f), V3.Of(s * 0.0190f, 0.0125f, 0f), V3.Of(s * 0.0218f, 0.0175f, 0f), V3.Of(s * 0.0205f, 0.0225f, 0f), V3.Of(s * 0.0172f, 0.0218f, 0f), V3.Of(s * 0.0145f, 0.0190f, 0f) }, 4);
                m.Append(Shapes.Tube(ear, k => 0.00135f, 8, false, brass));
            }
            // 향 세 대: 뚜껑에 꽂혀 부챗살로 벌어진다
            Paint stick = Paint.Of(0.50f, 0.20f, 0.10f, 0f, 0.85f);
            for (int i = 0; i < 3; i++)
            {
                float lean = i == 0 ? -0.62f : (i == 1 ? 0.30f : 0.80f), top = i == 1 ? 0.0432f : (i == 0 ? 0.0425f : 0.0400f);
                Vec3f root = V3.Of(lean * 0.0085f, 0.0255f, 0.0055f), end = V3.Of(lean * 0.0185f, top, 0.0090f - i * 0.0015f);
                m.Append(Shapes.Tube(new[] { root, V3.Lerp(root, end, 0.5f), V3.Lerp(root, end, 0.86f), V3.Lerp(root, end, 0.87f), V3.Lerp(root, end, 0.96f), end }, k => k > 0.80f ? 0.00125f : 0.00095f, 8, false, stick, 1f, null, true, 50f,
                    (k, w) => k > 0.865f ? ember.Glow(6f) : Paint.Lerp(stick, soot, V3.Step(0.7f, 0.87f, k))));
            }
            return ChemStand(m, 0.16f);
        }

        static void SmokeHole(MeshData m, Func<float, float, Vec3f> on, float y, Vec2f[] shape, float size, Paint middle, Paint edge)
        {
            var o = new Vec2f[shape.Length];
            for (int i = 0; i < o.Length; i++) o[i] = shape[i] * size;
            ChemPatch(m, on, 0f, y, o, size > 1f && middle.glow <= 0f ? 1 : 2, middle, edge);
        }

        // ───── 광택제 ─────

        /// <summary>광택제: 손가락으로 훑은 크림색 왁스가 든 납작한 깡통. 금테 두른 뚜껑을 기대어 놓았고, 밑에 걸레가 깔렸다.</summary>
        static MeshData Polish()
        {
            Paint enamel = Paint.Of(0.015f, 0.17f, 0.13f, 0.15f, 0.22f), gold = Paint.Of(1f, 0.74f, 0.30f, 1f, 0.24f), tin = Paint.Of(0.72f, 0.72f, 0.70f, 1f, 0.30f);
            Paint wax = Paint.Of(0.80f, 0.58f, 0.26f, 0f, 0.20f), rich = Paint.Of(0.42f, 0.21f, 0.05f, 0f, 0.25f);
            var pot = new MeshData();
            pot.Append(Shapes.Lathe(ChemTurned(1, new[] { 0f, 0f, 17.0f, 0f, 17.8f, 0.5f, 17.8f, 1.4f, 17.3f, 1.8f, 17.3f, 7.6f, 17.8f, 8.0f, 17.8f, 9.0f, 17.0f, 9.4f, 16.8f, 11.8f, 16.4f, 12.3f, 15.9f, 12.2f, 15.7f, 11.6f, 15.7f, 9.0f }), 56, enamel, 35f, null,
                (a, y) => y > 0.0092f ? tin : (y > 0.0019f && y < 0.0077f ? enamel : gold)));
            // 왁스: 네모 격자를 원으로 눌러 편 윗면에 손가락 자국을 판다
            pot.Append(Shapes.Sheet(34, 34, (u, v) => PolishWax(u, v, out _), (u, v) =>
            {
                float cut;
                Vec3f p = PolishWax(u, v, out cut);
                Paint c = Paint.Lerp(wax, rich, V3.Clamp01(cut) * 0.75f);
                return c.Shade(0.94f + 0.12f * Noise.At(p.x * 300f, 1f, p.z * 300f)).Cavity(1f - 0.45f * V3.Clamp01(cut));
            }, 80f));

            // 뚜껑: 앞면에 금테와 반짝임 무늬
            var lid = new MeshData();
            lid.Append(Shapes.Lathe(ChemTurned(1, new[] { 14.6f, 0.4f, 15.4f, 0f, 15.7f, 0.5f, 15.4f, 1.0f, 15.4f, 3.6f, 14.8f, 4.5f, 13.6f, 4.7f, 12.9f, 4.2f, 0f, 4.4f }), 56, enamel, 35f, (a, y) => 1f + (y > 0.0008f && y < 0.0040f ? 0.012f * V3.Sin(a * 28f) : 0f),
                (a, y) => y > 0.0040f && y < 0.0043f || y > 0.00435f && y < 0.0048f ? gold : (y < 0.0008f ? gold : enamel)));
            lid.Append(Shapes.Lathe(ChemTurned(1, new[] { 0f, 1.2f, 14.6f, 0.4f }), 40, tin));      // 뒤집어 본 안쪽
            Func<float, float, Vec3f> face = (u, v) => V3.Of(u, 0.0046f, v), over = (u, v) => V3.Of(u, 0.0048f, v);
            Vec2f[] disk = ChemOval(13.0f, 13.0f, 40), ring = ChemOval(9.6f, 9.6f, 36), hole = ChemOval(8.8f, 8.8f, 36);
            ChemPatch(lid, face, 0f, 0f, disk, 2, enamel, enamel);
            for (int i = 0; i < 36; i++)
            {
                int j = (i + 1) % 36;
                int a = ChemInk(lid, over, hole[i] * ChemMm, gold), b = ChemInk(lid, over, ring[i] * ChemMm, gold), c = ChemInk(lid, over, ring[j] * ChemMm, gold), d = ChemInk(lid, over, hole[j] * ChemMm, gold);
                lid.Quad(a, b, c, d);
            }
            Paint shine = Paint.Of(1f, 0.86f, 0.52f, 0.6f, 0.3f).Glow(0.25f);
            ChemPatch(lid, over, -0.6f, -0.4f, PolishSpark(7.2f), 1, shine, shine);
            ChemPatch(lid, over, 4.6f, 4.4f, PolishSpark(2.8f), 1, shine, shine);

            var m = new MeshData();
            const float px = -0.0065f, pz = 0.0065f;
            m.Append(pot, Xform.Move(px, 0.0006f, pz));
            // 기댄 뚜껑: 오른쪽 앞에서 깡통의 테에 걸친다
            const float tilt = 44f;
            Vec3f outward = V3.Norm(V3.Of(0.62f, 0f, -0.78f)), up = V3.Add(V3.Mul(outward, V3.Sin(tilt * V3.Deg)), V3.Of(0f, V3.Cos(tilt * V3.Deg), 0f));
            Vec3f slope = V3.Add(V3.Mul(outward, -V3.Cos(tilt * V3.Deg)), V3.Of(0f, V3.Sin(tilt * V3.Deg), 0f));
            var turn = new Xform { x = V3.Cross(up, slope), y = up, z = slope };
            float reach = 0.0178f + 0.0126f / (float)Math.Tan(tilt * V3.Deg) + 0.0010f;
            Vec3f foot = V3.Of(px + outward.x * reach, 0.0002f, pz + outward.z * reach);
            turn.t = V3.Mad(foot, slope, 0.0157f);
            m.Append(lid, turn);

            // 걸레 한 귀퉁이: 깡통 밑에서 왼쪽 앞으로 비어져 나왔다
            Paint cloth = Paint.Of(0.05f, 0.08f, 0.24f, 0f, 0.88f), pallid = Paint.Of(0.56f, 0.42f, 0.24f, 0f, 0.88f);
            m.Append(Shapes.Sheet(20, 16, (u, v) =>
            {
                float x = V3.Mix(-0.0255f, 0.0040f, u), z = V3.Mix(-0.0250f, -0.0010f, v);
                x += 0.0022f * V3.Sin(v * 6f) * (1f - u);
                z += 0.0024f * V3.Sin(u * 7f + 0.6f) * (1f - v) + 0.0030f * u * (1f - v);
                float dx = x - px, dz = z - pz, free = V3.Step(0.0175f, 0.0215f, (float)Math.Sqrt(dx * dx + dz * dz));
                float fold = 0.5f + 0.5f * V3.Sin((u * 0.8f - v * 0.5f) * 17f + 1.2f), edge = Math.Min(1f, Math.Min(Math.Min(u, v), 1f - u) * 5f);
                return V3.Of(x, 0.0005f + free * (0.0009f + 0.0052f * fold * fold * (0.35f + 0.65f * edge)), z);
            }, (u, v) =>
            {
                float fold = 0.5f + 0.5f * V3.Sin((u * 0.8f - v * 0.5f) * 17f + 1.2f);
                bool stripe = u > 0.08f && u < 0.19f || v > 0.10f && v < 0.22f;
                return (stripe ? pallid : cloth).Cavity(0.30f + 0.70f * fold);
            }, 70f, true));
            return ChemStand(m, 0.18f);
        }

        /// <summary>왁스 윗면의 점. cut에는 손가락이 파낸 정도를 돌려준다.</summary>
        static Vec3f PolishWax(float u, float v, out float cut)
        {
            float a = u * 2f - 1f, b = v * 2f - 1f;
            float x = a * (float)Math.Sqrt(1f - b * b * 0.5f) * 0.0158f, z = b * (float)Math.Sqrt(1f - a * a * 0.5f) * 0.0158f;
            // 자국은 활처럼 휜 길이다: 왼쪽 앞에서 떠서 오른쪽 뒤로 밀고 갔다
            float cx = x - 0.0030f, cz = z + 0.0100f, far = (float)Math.Sqrt(cx * cx + cz * cz), along = (float)Math.Atan2(cz, -cx);
            float off = (far - 0.0128f) / 0.0036f, ends = V3.Step(0.10f, 0.42f, along) * V3.Step(2.05f, 1.85f, along);
            cut = V3.Step(1f, 0.25f, Math.Abs(off)) * ends;
            float bank = (float)Math.Exp(-(Math.Abs(off) - 1.15f) * (Math.Abs(off) - 1.15f) * 9f) * ends;
            float hx = x - 0.0012f, hz = z - 0.0030f - 0.0002f;
            float heap = (float)Math.Exp(-((along - 2.12f) * (along - 2.12f) * 45f + off * off * 0.8f));
            float round = 1f - (x * x + z * z) / (0.0158f * 0.0158f);
            float y = 0.0104f + 0.0011f * V3.Clamp01(round * 2f) - 0.0026f * cut + 0.0010f * bank + 0.0026f * heap + 0.0002f * V3.Sin(hx * 700f + hz * 300f);
            return V3.Of(x, y, z);
        }

        /// <summary>네 갈래로 반짝이는 별.</summary>
        static Vec2f[] PolishSpark(float r)
        {
            var o = new Vec2f[16];
            for (int i = 0; i < 16; i++)
            {
                float a = V3.Tau * i / 16f, k = i % 4 == 0 ? 1f : (i % 4 == 2 ? 0.20f : 0.36f);
                o[i] = new Vec2f(V3.Sin(a) * k * r, V3.Cos(a) * k * r);
            }
            return o;
        }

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
