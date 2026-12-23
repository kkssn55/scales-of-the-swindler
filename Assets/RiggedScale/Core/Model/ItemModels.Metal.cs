using System;
using System.Collections.Generic;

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

        // ───── 납 ─────

        static readonly Paint LeadDull = Paint.Of(0.235f, 0.275f, 0.345f, 0.92f, 0.56f), LeadRust = Paint.Of(0.43f, 0.47f, 0.53f, 0.25f, 0.82f),
            LeadDeep = Paint.Of(0.055f, 0.065f, 0.090f, 0.6f, 0.80f), LeadFresh = Paint.Of(0.66f, 0.71f, 0.80f, 1f, 0.30f);

        // 두들겨 맞은 자리 (mm): 자리, 크기, 깊이. 납은 물러서 떨어뜨리기만 해도 모서리가 뭉개진다
        static readonly float[] LeadDents =
        {
            -24f, 13f, -24f, 13f, 4.2f,   24f, 15f, 20f, 12f, 4.0f,   9f, 15f, -25f, 9f, 2.6f,   -25f, 2f, 6f, 11f, 2.2f,
            25f, -4f, -14f, 10f, 2.0f,   17f, 17f, 8f, 7f, 1.3f,   -4f, 17f, 23f, 9f, 2.4f,   -20f, -13f, -25f, 9f, 1.8f,
        };

        /// <summary>
        /// 납덩이: 흙바닥 거푸집에 아무렇게나 부어 낸 주괴. 아래로 처져 퍼지고, 넘친 쇳물이 앞으로 흘러내린 채 굳었고,
        /// 윗면에는 비뚤게 찍은 "Pb"가 깊이 박혀 있다.
        /// </summary>
        static MeshData Lead()
        {
            const float hx = 0.0240f, hy = 0.0165f, hz = 0.0235f, round = 0.0070f;
            MetalInk ink = new MetalInk(0.0048f).Write('P', -0.0172f, -0.0110f, 0.0150f, 0.0225f, -4f).Write('b', 0.0022f, -0.0122f, 0.0150f, 0.0225f, 5f);
            Func<Vec3f, MetalTools.Node> skin = q =>
            {
                float cut = q.y > hy - 1e-6f ? ink.Snap(ref q.x, ref q.z, 0.0015f, 0.0006f) : 0f;
                Vec3f outward, p = MetalTools.Soften(q, hx, hy, hz, round, out outward);
                float up = V3.Clamp01(p.y / (hy * 2f) + 0.5f);
                float push = (Noise.Fbm(p.x * 85f + 3f, p.y * 85f, p.z * 85f, 3) - 0.5f) * 0.0030f;
                for (int i = 0; i < LeadDents.Length; i += 5)
                    push -= MetalTools.Dent(p, LeadDents[i] * 0.001f, LeadDents[i + 1] * 0.001f, LeadDents[i + 2] * 0.001f, LeadDents[i + 3] * 0.001f) * LeadDents[i + 4] * 0.001f;
                // 넘쳐 흐른 쇳물: 앞면 왼쪽을 타고 내려오다 멎은 혀
                float run = LeadRun(p, hz);
                push += run * 0.0024f;
                // 식으며 꺼진 윗면
                float dish = up > 0.98f ? V3.Clamp01(1f - (p.x * p.x / (hx * hx) + p.z * p.z / (hz * hz))) : 0f;
                p = V3.Mad(p, outward, push);
                float wide = 1.055f - 0.185f * up + 0.045f * V3.Sin(V3.Pi * V3.Clamp01(up * 1.2f));
                p.x *= wide;
                p.z *= wide;
                p.y += -0.0012f * dish - 0.0026f * cut + 0.0010f * p.x / hx;
                Paint c = LeadDull;
                c = Paint.Lerp(c, LeadDeep, cut * 0.85f);
                c.cavity = 1f - 0.75f * cut;
                return new MetalTools.Node(p, c);
            };
            float[] xs = MetalTools.Cuts(hx, round, 3, 24), zs = MetalTools.Cuts(hz, round, 3, 24), ys = MetalTools.Cuts(hy, round, 3, 7);
            MeshData m = MetalTools.Cage(xs, ys, zs, skin, 60f);
            MetalTools.Weather(m, 2, (p, n, bend, c) =>
            {
                float spot = Noise.Fbm(p.x * 130f, p.y * 130f + 7f, p.z * 130f, 4);
                // 하얀 녹은 윗면과 트인 곳에 얼룩지고, 닳은 모서리에는 속살이 비친다
                c = Paint.Lerp(c, LeadRust, V3.Step(0.50f, 0.66f, spot) * V3.Clamp01(n.y * 0.7f + 0.45f) * c.cavity * 0.75f);
                c = Paint.Lerp(c, LeadFresh, V3.Step(55f, 190f, bend) * 0.42f * c.cavity);
                c = Paint.Lerp(c, LeadDeep, V3.Step(-20f, -150f, bend) * 0.65f);
                float low = V3.Clamp01((p.y + hy) / 0.010f);
                c.cavity *= 0.55f + 0.45f * low;
                return c;
            });
            // 칼로 그어 본 자국: 무른 납의 속살이 드러난다
            Func<Vec3f, Vec3f> over = q =>
            {
                Vec3f outward;
                MetalTools.Soften(q, hx, hy, hz, round, out outward);
                return V3.Mad(skin(q).p, outward, 0.00016f);
            };
            MetalTools.Scratch(m, over, V3.Of(0.0120f, hy, -0.0190f), V3.Of(0.0195f, hy, -0.0060f), V3.Of(0.87f, 0f, -0.5f), 0.0013f, 8, LeadFresh);
            MetalTools.Scratch(m, over, V3.Of(0.0150f, hy, -0.0185f), V3.Of(0.0212f, hy, -0.0085f), V3.Of(0.87f, 0f, -0.5f), 0.0009f, 7, LeadFresh);
            return new MeshData().Append(m, Xform.Move(0f, hy - ItemHeight * 0.5f, 0f));
        }

        // 앞면을 타고 흐른 혀의 두께 (0~1)
        static float LeadRun(Vec3f p, float hz)
        {
            if (p.z > -hz * 0.6f) return 0f;
            float bottom = -0.0035f + 0.0012f * V3.Sin(p.x * 900f), half = 0.0048f + 0.0010f * V3.Sin(p.y * 420f);
            float x = p.x + 0.0085f, y = Math.Min(0f, p.y - bottom), d = (float)Math.Sqrt(x * x + y * y) / half;
            return d >= 1f ? 0f : (float)Math.Sqrt(1f - d * d) * V3.Step(-hz * 0.6f, -hz * 0.85f, p.z);
        }

        // ───── 납탄 ─────

        static readonly Paint ShotDark = Paint.Of(0.150f, 0.165f, 0.205f, 1f, 0.36f), ShotWorn = Paint.Of(0.50f, 0.54f, 0.62f, 1f, 0.26f),
            ShotTray = Paint.Of(0.205f, 0.190f, 0.185f, 1f, 0.48f), ShotRust = Paint.Of(0.42f, 0.185f, 0.070f, 0.15f, 0.88f);

        /// <summary>포탄 하나: 거푸집이 맞물린 자리의 이음매와, 쇳물 들어간 목을 잘라 낸 자리가 남아 있다.</summary>
        static MeshData ShotBall(float r, int seed)
        {
            float[] deg = { -90f, -70f, -50f, -31f, -14f, -2.6f, 0f, 2.6f, 14f, 31f, 50f, 64f, 71f };
            var profile = new Vec2f[deg.Length + 2];
            for (int i = 0; i < deg.Length; i++)
            {
                float k = deg[i] == 0f ? 1.045f : 1f;
                profile[i] = new Vec2f(i == 0 ? 0f : V3.Cos(deg[i] * V3.Deg) * r * k, V3.Sin(deg[i] * V3.Deg) * r);
            }
            float neck = V3.Cos(72f * V3.Deg) * r * 0.90f, cutY = V3.Sin(72f * V3.Deg) * r * 1.012f;
            profile[deg.Length] = new Vec2f(neck, cutY);
            profile[deg.Length + 1] = new Vec2f(0f, cutY);
            MeshData m = Shapes.Lathe(profile, 28, ShotDark, 40f, null, (a, y) => y > cutY - 1e-5f ? ShotWorn : (Math.Abs(y) < 1e-6f ? Paint.Lerp(ShotDark, ShotWorn, 0.75f) : ShotDark));
            m.Warp(p =>
            {
                float n = Noise.Fbm(p.x * 210f + seed * 7.1f, p.y * 210f, p.z * 210f, 2) - 0.5f;
                return V3.Mul(p, 1f + n * 0.055f);
            });
            return m.Smooth(50f);
        }

        /// <summary>
        /// 초중량 납탄: 쇠 쟁반에 쌓은 포탄 다섯 개. 무게에 눌려 쟁반의 테가 가운데로 처졌고, 앞에는 "3 KG" 쪽지가 박혀 있다.
        /// </summary>
        static MeshData LeadShot()
        {
            const float r = 0.0101f, floor = 0.0014f;
            var m = new MeshData();
            var at = new[]
            {
                V3.Of(-0.0100f, floor + r, -0.0102f), V3.Of(0.0103f, floor + r, -0.0099f), V3.Of(-0.0102f, floor + r, 0.0101f), V3.Of(0.0100f, floor + r, 0.0103f),
                V3.Of(0.0001f, floor + r * 2.40f, 0f),
            };
            float[] lean = { 62f, -48f, 80f, 30f, 24f }, turn = { 20f, 110f, 200f, 300f, 118f };
            for (int i = 0; i < at.Length; i++)
            {
                int first = m.VertexCount;
                m.Append(ShotBall(r, i), Xform.Move(at[i]) * Xform.RotY(turn[i]) * Xform.RotZ(lean[i]));
                for (int v = first; v < m.VertexCount; v++)
                {
                    // 맞닿은 공과 쟁반이 하늘을 가린 만큼 어둡다
                    Vec3f p = m.pos[v], n = m.nrm[v];
                    float open = 1f;
                    for (int j = 0; j < at.Length; j++) if (j != i) open *= 1f - 0.85f * MetalTools.Hide(p, n, at[j], r);
                    open *= V3.Mix(0.30f, 1f, V3.Clamp01((p.y - floor) / 0.009f + V3.Clamp01(n.y)));
                    Paint c = m.paint[v];
                    c = Paint.Lerp(c, ShotWorn, V3.Step(0.60f, 0.78f, Noise.Fbm(p.x * 160f, p.y * 160f, p.z * 160f, 3)) * 0.35f);
                    m.paint[v] = c.Cavity(open).Shade(0.45f + 0.55f * open);
                }
            }

            // 쟁반: 벽을 세우고 끝을 말았다. 무게에 눌려 변의 가운데가 처진다
            Func<Vec3f, Vec3f> sag = p =>
            {
                float side = Math.Max(Math.Abs(p.x), Math.Abs(p.z)), across = Math.Min(Math.Abs(p.x), Math.Abs(p.z));
                float k = V3.Clamp01(1f - across / 0.022f);
                return V3.Of(p.x * (1f + 0.030f * k * p.y / 0.008f), p.y - 0.0013f * k * V3.Clamp01(p.y / 0.007f) * V3.Step(0.015f, 0.022f, side), p.z * (1f + 0.030f * k * p.y / 0.008f));
            };
            Paint rim = Paint.Lerp(ShotTray, ShotWorn, 0.45f), inside = ShotTray.Shade(0.55f).Cavity(0.45f);
            var rows = new[]
            {
                new MetalTools.Row(0f, 4.2f, 5.0f, ShotTray), new MetalTools.Row(0.5f, 3.4f, 5.4f, ShotTray), new MetalTools.Row(3.4f, 2.3f, 6.2f, ShotTray), new MetalTools.Row(6.2f, 1.2f, 7.0f, ShotTray),
                new MetalTools.Row(6.7f, 0.4f, 7.6f, ShotTray), new MetalTools.Row(7.6f, 0.2f, 7.8f, rim), new MetalTools.Row(8.2f, 0.9f, 7.2f, rim), new MetalTools.Row(8.0f, 1.8f, 6.6f, rim),
                new MetalTools.Row(7.0f, 2.2f, 6.3f, inside), new MetalTools.Row(2.2f, 3.9f, 5.2f, inside), new MetalTools.Row(1.4f, 5.0f, 4.6f, inside),
            };
            int tray = m.VertexCount;
            m.Append(MetalTools.Stack(0.0250f, 0.0250f, rows, 4, 8, 50f, sag));
            for (int v = tray; v < m.VertexCount; v++)
            {
                Vec3f p = m.pos[v];
                float corner = V3.Clamp01((Math.Abs(p.x) + Math.Abs(p.z) - 0.028f) / 0.014f);
                float rust = V3.Step(0.46f, 0.62f, Noise.Fbm(p.x * 150f, p.y * 150f + 4f, p.z * 150f, 3) + corner * 0.16f);
                m.paint[v] = Paint.Lerp(m.paint[v], ShotRust.Cavity(m.paint[v].cavity), rust * 0.8f);
            }
            ShotTag(m);
            return new MeshData().Append(m, Xform.Move(0f, -ItemHeight * 0.5f, 0f));
        }

        // 쟁반 앞벽에 못 둘로 박은 놋쇠 쪽지
        static void ShotTag(MeshData m)
        {
            Xform face = Xform.Move(0f, 0.0036f, -0.0238f) * Xform.RotX(-21f);
            var tag = new MeshData();
            tag.Append(Shapes.Box(0.0190f, 0.0058f, 0.0010f, 0.0004f, Paint.Of(0.78f, 0.60f, 0.30f, 1f, 0.34f), 1));
            Paint black = Paint.Of(0.05f, 0.03f, 0.02f, 0f, 0.7f).Cavity(0.4f);
            MetalInk ink = new MetalInk(0.0008f).Write('3', -0.0058f, -0.0019f, 0.0026f, 0.0038f).Write('K', -0.0012f, -0.0019f, 0.0028f, 0.0038f).Write('G', 0.0026f, -0.0019f, 0.0030f, 0.0038f);
            tag.Append(ink.Fill((x, y) => V3.Of(x, y, -0.00056f), black));
            for (int s = -1; s <= 1; s += 2)
                tag.Append(Shapes.Ball(0.0008f, 0.0008f, 0.0005f, 8, Paint.Of(0.55f, 0.42f, 0.22f, 1f, 0.35f)), Xform.Move(s * 0.0081f, 0f, -0.0005f));
            m.Append(tag, face);
        }

        // ───── 놋쇠 추: 정품과 속 빈 것 ─────

        static readonly Paint WeightBrass = Paint.Of(0.92f, 0.72f, 0.37f, 1f, 0.17f), WeightGroove = Paint.Of(0.20f, 0.120f, 0.045f, 0.9f, 0.62f);

        // 단면 (mm): 반지름, 높이, 모서리. 굽, 몸통, 새긴 줄 둘, 어깨, 허리, 목테. 어깨의 기울기는 등빛이 플레이어 쪽으로 튀는 각이다
        static readonly float[] WeightBase =
        {
            0f, 0.5f, 0f,   11.0f, 0.5f, 0f,   11.6f, 0f, 0f,   13.8f, 0f, 0f,   14.9f, 1.1f, 0f,   14.9f, 3.8f, 0.7f,   14.0f, 4.5f, 0f,   14.0f, 5.0f, 0f,
            14.5f, 5.4f, 0f,   14.5f, 13.6f, 0f,   14.0f, 13.9f, 0f,   14.0f, 14.3f, 0f,   14.5f, 14.6f, 0f,   14.5f, 16.0f, 0f,
        };
        static readonly float[] WeightTop =
        {
            14.0f, 16.35f, 0f,   14.0f, 16.75f, 0f,   14.5f, 17.1f, 0f,   14.5f, 18.6f, 1.3f,   9.3f, 21.3f, 1.8f,   5.2f, 22.3f, 1.6f,   4.7f, 25.2f, 1.0f,
            7.0f, 26.2f, 0.5f,   7.2f, 27.3f, 0f,   6.0f, 27.9f, 0f,
        };
        const int WeightSides = 52;

        static Paint WeightPaint(float mm)
        {
            bool groove = mm > 4.3f && mm < 5.1f || mm > 13.8f && mm < 14.4f || mm > 16.3f && mm < 16.8f || mm > 27.6f && mm < 28.6f;
            if (groove) return WeightGroove.Cavity(0.30f);
            // 손잡이 밑과 허리는 하늘이 가려 어둡다
            float shade = mm > 19f && mm < 28f ? 1f - 0.45f * V3.Sin(V3.Pi * V3.Clamp01((mm - 19f) / 9f)) : (mm < 3f ? 0.62f + 0.38f * mm / 3f : 1f);
            return WeightBrass.Cavity(shade);
        }

        static MeshData WeightLathe(List<Vec2f> profile) { return Shapes.Lathe(profile.ToArray(), WeightSides, WeightBrass, 42f, null, (a, y) => WeightPaint(y * 1000f)); }

        /// <summary>몸통 앞의 검정 도장: 둥근 테 안의 왕관. 금괴의 도장과 같다.</summary>
        static MeshData WeightSeal()
        {
            Paint mark = WeightBrass.Rough(0.24f);
            var m = new MeshData();
            m.Append(Shapes.Lathe(Shapes.Profile(0f, 0f, 0.0036f, 0f, 0.0036f, 0.0003f, 0f, 0.0003f), 28, WeightGroove.Cavity(0.55f)), Xform.RotX(-90f));
            m.Append(Shapes.Torus(0.0037f, 0.00048f, 28, 6, mark), Xform.RotX(90f) * Xform.Move(0f, 0.0002f, 0f));
            m.Append(Crown(0.0024f, 0.0012f, mark), Xform.Move(0f, -0.0002f, -0.0003f));
            return MetalTools.Wrap(m, 0.0145f, 0.0095f, 35f);
        }

        /// <summary>
        /// 놋쇠 추. 정품은 한 덩어리이고, 속 빈 것은 위 새김줄이 사실은 뚜껑의 이음매다:
        /// 뚜껑이 덜 닫혀 플레이어 쪽으로 틈이 벌어졌고, 틈으로 나사산과 빈속이 보인다. 보스 쪽에서는 멀쩡해 보인다.
        /// </summary>
        static MeshData BrassWeight(bool hollow)
        {
            var m = new MeshData();
            List<Vec2f> low = MetalTools.Turned(3, WeightBase), top = MetalTools.Turned(3, WeightTop).Bow(31.7f, 8.9f, 4.3f, -50f, 90f, 9);
            if (!hollow)
            {
                low.AddRange(top);
                m.Append(WeightLathe(low));
            }
            else
            {
                m.Append(WeightLathe(low));
                Paint fresh = Paint.Of(1.00f, 0.86f, 0.52f, 1f, 0.24f), dark = Paint.Of(0.035f, 0.022f, 0.012f, 0.2f, 0.9f).Cavity(0.1f);
                // 몸통의 입술과 어두운 속
                m.Append(Shapes.Lathe(MetalTools.Turned(2, 14.5f, 16.0f, 0f, 14.2f, 16.3f, 0f, 12.6f, 16.3f, 0f, 12.4f, 15.8f, 0f, 12.4f, 9f, 0f, 0f, 9f, 0f).ToArray(), WeightSides, fresh, 30f, null,
                    (a, y) => y < 0.0160f ? dark : fresh));
                var lid = new MeshData();
                lid.Append(Shapes.Lathe(MetalTools.Turned(2, 0f, 12.6f, 0f, 11.2f, 12.6f, 0f, 11.7f, 13.0f, 0f, 11.2f, 13.6f, 0f, 11.7f, 14.2f, 0f, 11.2f, 14.8f, 0f, 11.7f, 15.4f, 0f, 11.4f, 16.4f, 0f, 14.0f, 16.4f, 0f).ToArray(),
                    28, dark, 20f, null, (a, y) => y > 0.0163f ? fresh.Shade(0.5f) : (Math.Abs(y * 1000f % 1.2f - 0.6f) < 0.3f ? dark : fresh.Shade(0.55f).Cavity(0.5f))));
                lid.Append(WeightLathe(top));
                // 뒤쪽을 축으로 앞이 들린다
                Xform hinge = Xform.RotY(16f) * Xform.Move(0f, 0.0165f, 0.0142f) * Xform.RotX(4.2f) * Xform.Move(0f, -0.0165f, -0.0142f) * Xform.RotY(-16f);
                m.Append(lid, hinge);
            }
            m.Append(WeightSeal());
            return new MeshData().Append(m, Xform.Move(0f, -ItemHeight * 0.5f, 0f));
        }

        static MeshData HollowWeight() { return BrassWeight(true); }
        static MeshData RealWeight() { return BrassWeight(false); }

        // ───── 유령 추 ─────

        /// <summary>
        /// 유령 추: 추의 모양을 한 차가운 안개. 몸통에 눈구멍과 이빨이 비쳐 해골처럼 보이고, 밑동이 풀려 두 가닥 연기로 말려 오른다.
        /// </summary>
        static MeshData GhostWeight()
        {
            const float y0 = -ItemHeight * 0.5f;
            var wisps = new[]
            {
                Shapes.Spline(new[] { V3.Of(0.0100f, y0 + 0.0035f, -0.0040f), V3.Of(0.0185f, y0 + 0.0045f, -0.0060f), V3.Of(0.0215f, y0 + 0.0115f, -0.0010f), V3.Of(0.0170f, y0 + 0.0190f, 0.0040f), V3.Of(0.0195f, y0 + 0.0270f, 0.0050f), V3.Of(0.0235f, y0 + 0.0310f, 0.0020f) }, 3),
                Shapes.Spline(new[] { V3.Of(-0.0100f, y0 + 0.0035f, 0.0020f), V3.Of(-0.0185f, y0 + 0.0040f, 0.0010f), V3.Of(-0.0225f, y0 + 0.0090f, -0.0040f), V3.Of(-0.0190f, y0 + 0.0150f, -0.0060f), V3.Of(-0.0205f, y0 + 0.0205f, -0.0030f) }, 3),
            };
            Func<Vec3f, float> sdf = p =>
            {
                float d = Sculpt.Can(p, V3.Of(0f, y0 + 0.0110f, 0f), 0.0138f, 0.0088f, 0.0036f);
                d = Sculpt.Blend(d, Sculpt.Egg(p, V3.Of(0f, y0 + 0.0175f, 0f), 0.0125f, 0.0060f, 0.0125f), 0.004f);
                d = Sculpt.Blend(d, Sculpt.Limb(p, V3.Of(0f, y0 + 0.0180f, 0f), V3.Of(0f, y0 + 0.0290f, 0f), 0.0048f, 0.0044f), 0.0045f);
                d = Sculpt.Blend(d, Sculpt.Egg(p, V3.Of(0f, y0 + 0.0312f, 0f), 0.0088f, 0.0048f, 0.0088f), 0.0022f);
                d = Sculpt.Blend(d, Sculpt.Ring(p, V3.Of(0f, y0 + 0.0022f, 0f), 0.0140f, 0.0024f), 0.0030f);
                for (int w = 0; w < wisps.Length; w++)
                {
                    Vec3f[] path = wisps[w];
                    if (Math.Abs(p.x) < 0.006f || p.x * path[path.Length - 1].x < 0f) continue;
                    float best = 1f;
                    for (int i = 0; i < path.Length - 1; i++)
                        best = Math.Min(best, Sculpt.Limb(p, path[i], path[i + 1], V3.Mix(0.0036f, 0.0007f, i / (path.Length - 1f)), V3.Mix(0.0036f, 0.0007f, (i + 1) / (path.Length - 1f))));
                    d = Sculpt.Blend(d, best, 0.0045f);
                }
                if (p.z < 0f)
                {
                    float x = Math.Abs(p.x);
                    var q = V3.Of(x, p.y, p.z);
                    d = Sculpt.Carve(d, Sculpt.Egg(q, V3.Of(0.0048f, y0 + 0.0135f, -0.0135f), 0.0032f, 0.0034f, 0.0046f), 0.0014f);
                    d = Sculpt.Carve(d, Sculpt.Egg(q, V3.Of(0.0007f, y0 + 0.0086f, -0.0142f), 0.0012f, 0.0019f, 0.0024f), 0.0008f);
                }
                return Math.Max(d, y0 - p.y);
            };
            Paint mist = Paint.Clear(0.26f, 0.46f, 0.50f, 0.10f);
            return Sculpt.Mesh(sdf, V3.Of(-0.0260f, y0 - 0.0014f, -0.0180f), V3.Of(0.0262f, y0 + 0.0385f, 0.0180f), 0.00140f, (p, n) =>
            {
                float up = (p.y - y0) / ItemHeight, r = (float)Math.Sqrt(p.x * p.x + p.z * p.z);
                Paint c = mist.Glow(0.35f + 0.9f * V3.Step(0.75f, 0.10f, up) * V3.Step(0.024f, 0.010f, r));
                return c;
            });
        }

        // ───── 밑걸이 추 ─────

        /// <summary>
        /// 밑걸이 추: 접시 밑에 숨겨 매다는 양파 모양의 추. 접시 그늘에서도 보이게 배에 골을 파서 되비침을 잘게 나눈다.
        /// 위의 갈고리는 접시 밑 고리에 걸린다.
        /// </summary>
        static MeshData UnderWeight()
        {
            const int flutes = 12;
            Paint brass = Paint.Of(0.90f, 0.70f, 0.37f, 1f, 0.20f), dark = Paint.Of(0.20f, 0.115f, 0.045f, 0.9f, 0.60f);
            var m = new MeshData();
            var p = new List<Vec2f>(Shapes.SmoothProfile(Shapes.Profile(
                0f, 0f, 0.0017f, 0.0006f, 0.0024f, 0.0022f, 0.0016f, 0.0039f, 0.0014f, 0.0048f, 0.0040f, 0.0066f, 0.0085f, 0.0104f, 0.0128f, 0.0156f, 0.0155f, 0.0212f, 0.0161f, 0.0246f), 3));
            p.AddRange(MetalTools.Turned(3, 16.1f, 25.0f, 0f, 15.6f, 25.4f, 0f, 15.6f, 25.8f, 0f, 16.1f, 26.2f, 0f, 16.1f, 27.6f, 0f, 15.6f, 28.0f, 0f, 15.6f, 28.4f, 0f, 16.0f, 28.8f, 0f));
            p.AddRange(Shapes.SmoothProfile(Shapes.Profile(0.0157f, 0.0300f, 0.0136f, 0.0338f, 0.0096f, 0.0368f, 0.0062f, 0.0386f, 0.0046f, 0.0402f), 3));
            p.AddRange(MetalTools.Turned(2, 6.3f, 41.0f, 0.4f, 6.5f, 42.2f, 0.4f, 4.4f, 43.0f, 0f, 3.0f, 44.4f, 0.8f, 2.6f, 47f, 0f, 0f, 47f, 0f));
            m.Append(Shapes.Lathe(p.ToArray(), 72, brass, 40f, (a, y) => 1f - 0.075f * UnderFlute(a, y, flutes), (a, y) =>
            {
                float mm = y * 1000f;
                if (mm > 25.2f && mm < 26f || mm > 27.8f && mm < 28.6f || mm > 42.6f && mm < 43.2f) return dark.Cavity(0.35f);
                return Paint.Lerp(brass, dark, 0.85f * UnderFlute(a, y, flutes)).Cavity(1f - 0.5f * UnderFlute(a, y, flutes));
            }));
            // 갈고리: 고리의 구멍을 비스듬히 지난다
            Paint steel = Paint.Of(0.52f, 0.52f, 0.55f, 1f, 0.30f);
            var hook = Shapes.Spline(new[]
            {
                V3.Of(0f, 0.0440f, 0f), V3.Of(0f, 0.0478f, 0f), V3.Of(0.0040f, 0.0500f, 0f), V3.Of(0.0068f, 0.0548f, 0f), V3.Of(0.0052f, 0.0602f, 0f), V3.Of(0f, 0.0625f, 0f),
                V3.Of(-0.0052f, 0.0602f, 0f), V3.Of(-0.0066f, 0.0560f, 0f), V3.Of(-0.0078f, 0.0535f, 0f),
            }, 4);
            m.Append(Shapes.Tube(hook, k => V3.Mix(0.0019f, 0.0012f, V3.Step(0.55f, 1f, k)), 10, false, steel), Xform.RotY(28f));
            return new MeshData().Append(m, Xform.Move(0f, -0.030f, 0f));
        }

        // 배에 판 골 (0 등성이, 1 골짜기): 아래 뾰족한 끝에서 허리까지
        static float UnderFlute(float a, float y, int flutes)
        {
            float k = V3.Step(0.0052f, 0.0100f, y) * V3.Step(0.0238f, 0.0205f, y);
            return k <= 0f ? 0f : k * V3.Step(0.75f, 0.05f, Math.Abs(V3.Sin(a * flutes * 0.5f)));
        }

        // ───── 쇠 받침 ─────

        static readonly Paint PlateIron = Paint.Of(0.215f, 0.215f, 0.230f, 1f, 0.46f), PlateRust = Paint.Of(0.47f, 0.205f, 0.075f, 0.10f, 0.90f), PlateWorn = Paint.Of(0.60f, 0.60f, 0.62f, 1f, 0.30f);

        /// <summary>쇠 받침: 두꺼운 철판에 테를 덧대어 대갈못으로 박고 작은 발 넷을 달았다. 구석마다 녹이 슬었다.</summary>
        static MeshData IronPlate()
        {
            const float half = 0.0250f, hy = 0.0036f, round = 0.0011f, field = 0.0155f, wall = 0.0009f, feet = 0.0036f;
            Func<Vec3f, MetalTools.Node> skin = q =>
            {
                Vec3f outward, p = MetalTools.Soften(q, half, hy, half, round, out outward);
                float side = Math.Max(Math.Abs(q.x), Math.Abs(q.z));
                Paint c = PlateIron;
                if (q.y > hy - 1e-6f)
                {
                    float sunk = V3.Clamp01((field + wall - side) / wall);
                    // 가운데는 망치 자국이 남은 판, 둘레는 덧댄 테
                    float hammer = sunk >= 1f ? Noise.At(p.x * 260f, 3f, p.z * 260f) : 0f;
                    p.y -= sunk * 0.0015f + hammer * 0.0007f;
                    c = c.Cavity(sunk > 0.5f && side > field - 0.0004f ? 0.35f : 1f);
                }
                return new MetalTools.Node(p, c);
            };
            var line = new List<float>();
            float[] edge = MetalTools.Cuts(half, round, 2, 1);
            line.Add(edge[0]); line.Add(edge[1]); line.Add(edge[2]);
            for (int i = 1; i < 5; i++) line.Add(V3.Mix(-half + round, -field - wall, i / 5f));
            line.Add(-field - wall);
            for (int i = 0; i <= 18; i++) line.Add(V3.Mix(-field, field, i / 18f));
            for (int i = 7; i >= 0; i--) line.Add(-line[i]);
            float[] xs = line.ToArray();
            MeshData plate = MetalTools.Cage(xs, MetalTools.Cuts(hy, round, 2, 3), xs, skin, 35f);
            MetalTools.Weather(plate, 1, (p, n, bend, c) =>
            {
                float corner = V3.Clamp01((Math.Abs(p.x) + Math.Abs(p.z) - 0.026f) / 0.022f);
                float rust = V3.Step(0.52f, 0.66f, Noise.Fbm(p.x * 140f + 9f, p.y * 140f, p.z * 140f, 4) + corner * 0.24f - 0.04f);
                c = Paint.Lerp(c, PlateWorn, V3.Step(90f, 420f, bend) * 0.55f);
                c = Paint.Lerp(c, PlateRust.Cavity(c.cavity), rust * 0.9f);
                return Paint.Lerp(c, PlateIron.Shade(0.3f).Cavity(0.3f), V3.Step(-60f, -400f, bend) * 0.6f);
            });
            var m = new MeshData();
            m.Append(plate, Xform.Move(0f, feet + hy, 0f));
            float ring = (half + field) * 0.5f, top = feet + hy * 2f;
            MeshData rivet = Shapes.Lathe(MetalTools.Turned(2, 2.9f, -0.2f, 0f, 2.9f, 0.2f, 0f, 2.5f, 1.1f, 0.5f, 1.4f, 1.8f, 0.5f, 0f, 2.0f, 0f).ToArray(), 14, Paint.Lerp(PlateIron, PlateWorn, 0.35f), 60f);
            for (int i = 0; i < 8; i++)
            {
                int x = i < 3 ? i - 1 : (i == 3 || i == 4 ? (i == 3 ? -1 : 1) : i - 6), z = i < 3 ? -1 : (i < 5 ? 0 : 1);
                m.Append(rivet, Xform.Move(x * ring, top, z * ring));
            }
            MeshData foot = Shapes.Lathe(MetalTools.Turned(2, 0f, 0f, 0f, 3.0f, 0f, 0.5f, 3.6f, 1.0f, 0.6f, 3.0f, 2.2f, 0.6f, 3.4f, 4.0f, 0f).ToArray(), 14, PlateIron.Shade(0.8f).Cavity(0.7f), 50f);
            for (int i = 0; i < 4; i++) m.Append(foot, Xform.Move((i % 2 * 2 - 1) * 0.0195f, 0f, (i / 2 * 2 - 1) * 0.0195f));
            return new MeshData().Append(m, Xform.Move(0f, -ItemHeight * 0.5f, 0f));
        }

        // ───── 달군 쇳덩이 ─────

        /// <summary>
        /// 달군 쇳덩이: 모루에서 막 내려놓은 쇠. 검은 비늘이 조각조각 갈라졌고, 금마다 속불이 샌다.
        /// 가운데일수록 희고 뜨겁고, 접시에 닿은 아래와 모서리는 식어서 검붉다.
        /// </summary>
        static MeshData HotIron()
        {
            const float hx = 0.0235f, hy = 0.0145f, hz = 0.0205f, round = 0.0040f, cell = 0.0017f;
            var rng = new XorShift32(90210);
            var site = new List<Vec3f>();
            var tilt = new List<Vec3f>();
            var lift = new List<float>();
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 3; j++)
                    for (int k = 0; k < 4; k++)
                    {
                        site.Add(V3.Of((i - 2f + (rng.NextFloat() - 0.5f) * 0.85f) * 0.0104f, (j - 1f + (rng.NextFloat() - 0.5f) * 0.8f) * 0.0108f, (k - 1.5f + (rng.NextFloat() - 0.5f) * 0.85f) * 0.0114f));
                        tilt.Add(V3.Of(rng.NextFloat() - 0.5f, rng.NextFloat() - 0.5f, rng.NextFloat() - 0.5f));
                        lift.Add(rng.NextFloat());
                    }
            Func<Vec3f, MetalTools.Node> skin = q =>
            {
                Vec3f outward, p = MetalTools.Soften(q, hx, hy, hz, round, out outward);
                int a = 0, b = 1;
                float da = float.MaxValue, db = float.MaxValue;
                for (int i = 0; i < site.Count; i++)
                {
                    float d = V3.Dist(p, site[i]);
                    if (d < da) { db = da; b = a; da = d; a = i; }
                    else if (d < db) { db = d; b = i; }
                }
                Vec3f across = V3.Sub(site[b], site[a]);
                float span = V3.Len(across), edge = (db * db - da * da) / (2f * span);
                float heat = V3.Clamp01(1.10f - V3.Len(V3.Of(p.x / (hx * 1.45f), (p.y - 0.003f) / (hy * 1.75f), (p.z + 0.002f) / (hz * 1.50f))));
                bool bare = lift[a] > 0.74f && heat > 0.25f;                // 비늘이 떨어져 나가 속이 드러난 조각
                bool crack = edge < cell * 0.55f;
                if (crack)
                {
                    // 정점을 금 위로 옮긴다: 성긴 격자로도 금이 가늘고 이어진다
                    Vec3f t = V3.Mul(across, 1f / span);
                    t = V3.Mad(t, outward, -V3.Dot(t, outward));
                    float l = V3.Len(t);
                    if (l > 0.35f) p = V3.Mad(p, t, V3.Clamp(edge / (l * l), 0f, cell * 0.6f));
                }
                float push = crack ? -0.0013f : (bare ? -0.0008f : 0.0004f + 0.0006f * lift[a] + V3.Dot(V3.Sub(p, site[a]), tilt[a]) * 0.16f);
                p = V3.Mad(p, outward, push);
                p.x *= 1f + 0.035f * V3.Sin(p.z * 150f + 1f);
                p.z *= 1f + 0.040f * V3.Sin(p.x * 130f);

                Paint hot = Paint.Lerp(Paint.Of(1f, 0.16f, 0.02f, 0f, 0.7f).Glow(1.5f), Paint.Of(1f, 0.60f, 0.20f, 0f, 0.6f).Glow(6f), heat);
                Paint scale = Paint.Lerp(Paint.Of(0.075f, 0.060f, 0.060f, 0.5f, 0.66f), Paint.Of(0.36f, 0.055f, 0.020f, 0.2f, 0.75f).Glow(1.1f), heat * 0.75f);
                Paint c = crack ? hot : (bare ? Paint.Lerp(hot, scale, 0.35f + 0.3f * Noise.Fbm(p.x * 300f, p.y * 300f, p.z * 300f, 2)) : scale);
                return new MetalTools.Node(p, c);
            };
            float[] xs = MetalTools.Cuts(hx, round, 2, 22), ys = MetalTools.Cuts(hy, round, 2, 12), zs = MetalTools.Cuts(hz, round, 2, 19);
            MeshData m = MetalTools.Cage(xs, ys, zs, skin, 28f);
            return new MeshData().Append(m, Xform.Move(0f, hy - ItemHeight * 0.5f, 0f) * Xform.RotY(-7f));
        }
    }

    /// <summary>
    /// 쇠붙이를 다듬는 도구: 겉에 격자를 두른 덩어리, 선반으로 깎은 단면, 닳은 모서리와 때 낀 틈.
    /// 재질이 정점에 있으므로, 무늬가 있는 곳에는 정점이 있어야 한다. 그래서 상자 대신 격자를 두른 덩어리를 쓴다.
    /// </summary>
    static class MetalTools
    {
        public const float Mm = 0.001f;

        /// <summary>격자의 한 점: 자리와 재질.</summary>
        public struct Node
        {
            public Vec3f p;
            public Paint c;
            public Node(Vec3f p, Paint c) { this.p = p; this.c = c; }
        }

        /// <summary>둥근 사각형 고리 하나: 높이, 안으로 들인 정도, 모서리 반지름 (mm).</summary>
        public struct Row
        {
            public float y, inset, round;
            public Paint c;
            public Row(float y, float inset, float round, Paint c) { this.y = y * Mm; this.inset = inset * Mm; this.round = round * Mm; this.c = c; }
        }

        /// <summary>한 축을 나눈 자리 (m). 둥근 모서리에 edge칸씩, 그 사이에 mid칸.</summary>
        public static float[] Cuts(float half, float round, int edge, int mid)
        {
            var o = new float[edge * 2 + mid + 1];
            for (int i = 0; i <= edge; i++)
            {
                o[i] = round - half - round * (float)Math.Tan(V3.Pi * 0.25f * (edge - i) / edge);
                o[o.Length - 1 - i] = -o[i];
            }
            for (int i = 1; i < mid; i++) o[edge + i] = V3.Mix(o[edge], o[edge + mid], i / (float)mid);
            return o;
        }

        /// <summary>상자 겉의 점 q를 모서리가 둥근 상자의 겉으로 옮긴다. outward는 그 자리에서 바깥으로 나가는 방향.</summary>
        public static Vec3f Soften(Vec3f q, float hx, float hy, float hz, float round, out Vec3f outward)
        {
            var inner = V3.Of(V3.Clamp(q.x, round - hx, hx - round), V3.Clamp(q.y, round - hy, hy - round), V3.Clamp(q.z, round - hz, hz - round));
            outward = V3.Norm(V3.Sub(q, inner));
            return V3.Mad(inner, outward, round);
        }

        /// <summary>
        /// 상자 겉에 격자를 두르고 점마다 at으로 옮긴다. 이웃한 면은 같은 점을 같은 자리로 옮기므로 틈이 없다.
        /// 바닥은 보이지 않아서 부채꼴로 성기게 막는다.
        /// </summary>
        public static MeshData Cage(float[] xs, float[] ys, float[] zs, Func<Vec3f, Node> at, float creaseDeg)
        {
            var m = new MeshData();
            float x0 = xs[0], x1 = xs[xs.Length - 1], y0 = ys[0], y1 = ys[ys.Length - 1], z0 = zs[0], z1 = zs[zs.Length - 1];
            var backX = (float[])xs.Clone();
            var backZ = (float[])zs.Clone();
            Array.Reverse(backX);
            Array.Reverse(backZ);
            Grid(m, xs, zs, (u, v) => at(V3.Of(u, y1, v)));
            Grid(m, zs, ys, (u, v) => at(V3.Of(x1, v, u)));
            Grid(m, backZ, ys, (u, v) => at(V3.Of(x0, v, u)));
            Grid(m, backX, ys, (u, v) => at(V3.Of(u, v, z1)));
            Grid(m, xs, ys, (u, v) => at(V3.Of(u, v, z0)));

            Node mid = at(V3.Of((x0 + x1) * 0.5f, y0, (z0 + z1) * 0.5f));
            int center = m.Add(mid.p, mid.c), first = m.VertexCount;
            for (int i = 0; i < xs.Length - 1; i++) Put(m, at(V3.Of(xs[i], y0, z0)));
            for (int i = 0; i < zs.Length - 1; i++) Put(m, at(V3.Of(x1, y0, zs[i])));
            for (int i = xs.Length - 1; i > 0; i--) Put(m, at(V3.Of(xs[i], y0, z1)));
            for (int i = zs.Length - 1; i > 0; i--) Put(m, at(V3.Of(x0, y0, zs[i])));
            int n = m.VertexCount - first;
            for (int i = 0; i < n; i++) m.Tri(center, first + i, first + (i + 1) % n);
            return m.Smooth(creaseDeg);
        }

        static void Put(MeshData m, Node n) { m.Add(n.p, n.c); }

        static void Grid(MeshData m, float[] us, float[] vs, Func<float, float, Node> at)
        {
            int start = m.VertexCount, w = us.Length;
            for (int j = 0; j < vs.Length; j++)
                for (int i = 0; i < w; i++) Put(m, at(us[i], vs[j]));
            for (int j = 0; j < vs.Length - 1; j++)
                for (int i = 0; i < w - 1; i++)
                {
                    // 짧은 대각선으로 가른다: 새김의 벽과 금이 톱니처럼 깨지지 않는다
                    int a = start + j * w + i, b = a + w, c = b + 1, d = a + 1;
                    if (V3.Dist(m.pos[a], m.pos[c]) <= V3.Dist(m.pos[b], m.pos[d])) m.Quad(a, b, c, d);
                    else m.Quad(b, c, d, a);
                }
        }

        /// <summary>둥근 사각형 고리를 층층이 이어 붙인다: 주괴, 쟁반. 맨 아래와 맨 위는 막는다.</summary>
        public static MeshData Stack(float hx, float hz, Row[] rows, int corner, int side, float creaseDeg, Func<Vec3f, Vec3f> warp = null)
        {
            var m = new MeshData();
            int part = corner + side, per = part * 4;
            for (int j = 0; j < rows.Length; j++)
            {
                float x = hx - rows[j].inset, z = hz - rows[j].inset, r = Math.Min(rows[j].round, Math.Min(x, z));
                for (int i = 0; i < per; i++)
                {
                    int s = i / part, k = i % part;
                    Vec3f p = Corner(x, z, r, s, Math.Min(k, corner) * 90f / corner);
                    if (k > corner) p = V3.Lerp(p, Corner(x, z, r, (s + 1) % 4, 0f), (k - corner) / (float)side);
                    p.y = rows[j].y;
                    m.Add(warp != null ? warp(p) : p, rows[j].c);
                }
            }
            for (int j = 0; j < rows.Length - 1; j++)
                for (int i = 0; i < per; i++)
                {
                    int a = j * per + i, b = j * per + (i + 1) % per;
                    m.Quad(a, a + per, b + per, b);
                }
            int top = (rows.Length - 1) * per;
            Vec3f low = V3.Of(0f, rows[0].y, 0f), high = V3.Of(0f, rows[rows.Length - 1].y, 0f);
            int c0 = m.Add(warp != null ? warp(low) : low, rows[0].c), c1 = m.Add(warp != null ? warp(high) : high, rows[rows.Length - 1].c);
            for (int i = 0; i < per; i++)
            {
                m.Tri(c0, i, (i + 1) % per);
                m.Tri(c1, top + (i + 1) % per, top + i);
            }
            return m.Smooth(creaseDeg);
        }

        static Vec3f Corner(float x, float z, float r, int side, float deg)
        {
            float a = (side * 90f + deg) * V3.Deg;
            return V3.Of((side == 0 || side == 3 ? x - r : r - x) + V3.Cos(a) * r, 0f, (side < 2 ? z - r : r - z) + V3.Sin(a) * r);
        }

        /// <summary>선반으로 깎은 단면: (반지름, 높이, 모서리를 둥글리는 길이)를 mm로 적는다. 셋째가 0이면 날을 세운다.</summary>
        public static List<Vec2f> Turned(int seg, params float[] rhk)
        {
            var o = new List<Vec2f>();
            int n = rhk.Length / 3;
            for (int i = 0; i < n; i++)
            {
                Vec2f p = Spot(rhk, i);
                float k = rhk[i * 3 + 2] * Mm;
                if (k <= 0f || i == 0 || i == n - 1) { o.Add(p); continue; }
                Vec2f a = Spot(rhk, i - 1) - p, b = Spot(rhk, i + 1) - p;
                Vec2f s = p + a * Math.Min(k / a.Length, 0.5f), e = p + b * Math.Min(k / b.Length, 0.5f);
                for (int j = 0; j <= seg; j++)
                {
                    float t = j / (float)seg;
                    o.Add((s * (1f - t) + p * t) * (1f - t) + (p * (1f - t) + e * t) * t);
                }
            }
            return o;
        }

        static Vec2f Spot(float[] rhk, int i) { return new Vec2f(rhk[i * 3] * Mm, rhk[i * 3 + 1] * Mm); }

        /// <summary>단면에 타원의 호를 잇는다 (mm, 도): 손잡이처럼 둥근 곳.</summary>
        public static List<Vec2f> Bow(this List<Vec2f> o, float cy, float rx, float ry, float fromDeg, float toDeg, int steps)
        {
            for (int i = 0; i <= steps; i++)
            {
                float a = V3.Mix(fromDeg, toDeg, i / (float)steps) * V3.Deg;
                o.Add(new Vec2f(Math.Max(0f, V3.Cos(a) * rx) * Mm, (cy + V3.Sin(a) * ry) * Mm));
            }
            if (toDeg >= 90f) o[o.Count - 1] = new Vec2f(0f, o[o.Count - 1].y);
            return o;
        }

        /// <summary>
        /// 정점마다 굽은 정도 (1/m): 볼록하면 +, 오목하면 −. blur는 이웃과 섞어 넓히는 횟수.
        /// 볼록한 모서리는 닳아 빛나고 오목한 틈에는 때가 낀다. 모양이 달라져도 닳은 자리가 저절로 따라간다.
        /// </summary>
        public static float[] Bend(MeshData m, int blur)
        {
            var id = new int[m.VertexCount];
            var seen = new Dictionary<long, int>(m.VertexCount);
            for (int i = 0; i < id.Length; i++)
            {
                long key = Key(m.pos[i]);
                if (!seen.TryGetValue(key, out id[i])) seen[key] = id[i] = seen.Count;
            }
            var p = new Vec3f[seen.Count];
            var n = new Vec3f[seen.Count];
            for (int i = 0; i < id.Length; i++) p[id[i]] = m.pos[i];
            for (int t = 0; t < m.tri.Count; t += 3)
            {
                int a = id[m.tri[t]], b = id[m.tri[t + 1]], c = id[m.tri[t + 2]];
                Vec3f f = V3.Cross(V3.Sub(p[b], p[a]), V3.Sub(p[c], p[a]));
                n[a] = V3.Add(n[a], f);
                n[b] = V3.Add(n[b], f);
                n[c] = V3.Add(n[c], f);
            }
            for (int i = 0; i < n.Length; i++) n[i] = V3.Norm(n[i]);

            var bend = new float[p.Length];
            for (int pass = 0; pass <= blur; pass++)
            {
                var sum = new float[p.Length];
                var hits = new int[p.Length];
                for (int t = 0; t < m.tri.Count; t++)
                {
                    int a = id[m.tri[t]], b = id[m.tri[t % 3 == 2 ? t - 2 : t + 1]];
                    if (a == b) continue;
                    if (pass > 0) { sum[a] += bend[b]; sum[b] += bend[a]; }
                    else
                    {
                        Vec3f d = V3.Sub(p[b], p[a]);
                        float k = V3.Dot(V3.Sub(n[b], n[a]), d) / Math.Max(1e-12f, V3.Dot(d, d));
                        sum[a] += k;
                        sum[b] += k;
                    }
                    hits[a]++;
                    hits[b]++;
                }
                for (int i = 0; i < bend.Length; i++)
                {
                    float mean = hits[i] > 0 ? sum[i] / hits[i] : 0f;
                    bend[i] = pass == 0 ? mean : (bend[i] + mean) * 0.5f;
                }
            }
            var o = new float[id.Length];
            for (int i = 0; i < o.Length; i++) o[i] = bend[id[i]];
            return o;
        }

        static long Key(Vec3f p)
        {
            long x = (long)Math.Round(p.x * 100000.0) & 0x1FFFFF, y = (long)Math.Round(p.y * 100000.0) & 0x1FFFFF, z = (long)Math.Round(p.z * 100000.0) & 0x1FFFFF;
            return x | (y << 21) | (z << 42);
        }

        /// <summary>자리, 법선, 굽은 정도를 보고 다시 칠한다.</summary>
        public static MeshData Weather(MeshData m, int blur, Func<Vec3f, Vec3f, float, Paint, Paint> f)
        {
            float[] bend = Bend(m, blur);
            for (int i = 0; i < bend.Length; i++) m.paint[i] = f(m.pos[i], m.nrm[i], bend[i], m.paint[i]);
            return m;
        }

        /// <summary>반지름 r인 공이 하늘을 가리는 정도 (0~1): 맞닿은 곳의 그늘.</summary>
        public static float Hide(Vec3f p, Vec3f n, Vec3f c, float r)
        {
            Vec3f to = V3.Sub(c, p);
            float d2 = Math.Max(1e-9f, V3.Dot(to, to));
            return V3.Clamp01(r * r / d2 * V3.Clamp01(V3.Dot(n, to) / (float)Math.Sqrt(d2) * 0.8f + 0.2f));
        }

        /// <summary>둥근 자국 하나: c에서 r 안쪽이 1에서 0으로 매끄럽게 줄어든다.</summary>
        public static float Dent(Vec3f p, float x, float y, float z, float r)
        {
            float k = 1f - V3.Dist(p, V3.Of(x, y, z)) / r;
            return k <= 0f ? 0f : k * k * (3f - 2f * k);
        }

        /// <summary>평평한 장식(앞면이 −z)을 y축 원기둥의 앞면에 감아 붙인다.</summary>
        public static MeshData Wrap(MeshData m, float radius, float y, float creaseDeg)
        {
            m.Warp(p =>
            {
                float a = p.x / radius, r = radius - p.z;
                return V3.Of(V3.Sin(a) * r, p.y + y, -V3.Cos(a) * r);
            });
            return m.Smooth(creaseDeg);
        }

        /// <summary>
        /// 겉을 따라 난 긁힌 자국: from에서 to까지, 양 끝이 뾰족한 얇은 띠. skin은 상자 겉의 점을 실제 겉(조금 띄운 자리)으로 옮긴다.
        /// 격자보다 가는 흠은 정점 색으로 낼 수 없어서 띠를 얹는다.
        /// </summary>
        public static void Scratch(MeshData m, Func<Vec3f, Vec3f> skin, Vec3f from, Vec3f to, Vec3f side, float width, int steps, Paint c)
        {
            var strip = new MeshData();
            for (int i = 0; i <= steps; i++)
            {
                float k = i / (float)steps, w = width * 0.5f * V3.Sin(V3.Pi * V3.Clamp(k, 0.02f, 0.98f));
                Vec3f q = V3.Lerp(from, to, k);
                strip.Add(skin(V3.Mad(q, side, -w)), c);
                strip.Add(skin(V3.Mad(q, side, w)), c);
            }
            for (int i = 0; i < steps; i++) strip.Quad(i * 2, i * 2 + 2, i * 2 + 3, i * 2 + 1);
            m.Append(strip.Smooth(60f));
        }
    }

    /// <summary>찍거나 새긴 글자: 글자의 뼈대가 되는 선분들과 획의 굵기. 거리가 음수면 획 안이다.</summary>
    sealed class MetalInk
    {
        readonly List<Vec2f> from = new List<Vec2f>(), to = new List<Vec2f>();
        readonly float half;
        float x0, y0, wide, high, cos, sin;         // 지금 적는 글자의 자리

        public MetalInk(float stroke) { half = stroke * 0.5f; cos = 1f; wide = high = 1f; }

        /// <summary>글자 하나를 왼쪽 아래가 (x, y)인 자리에 적는다. deg만큼 비뚤어지게 찍는다.</summary>
        public MetalInk Write(char glyph, float x, float y, float width, float height, float deg = 0f)
        {
            wide = width - half * 2f;
            high = height - half * 2f;
            x0 = x + width * 0.5f;
            y0 = y + height * 0.5f;
            cos = V3.Cos(deg * V3.Deg);
            sin = V3.Sin(deg * V3.Deg);
            switch (glyph)
            {
                case 'P': Line(0f, 0f, 0f, 1f, 0.45f, 1f); Arc(0.45f, 0.73f, 0.55f, 0.27f, 90f, -90f); Line(0.45f, 0.46f, 0f, 0.46f); break;
                case 'b': Line(0f, 1f, 0f, 0f, 0.42f, 0f); Arc(0.42f, 0.29f, 0.58f, 0.29f, -90f, 90f); Line(0.42f, 0.58f, 0f, 0.58f); break;
                case 'K': Line(0f, 0f, 0f, 1f); Line(1f, 1f, 0f, 0.42f); Line(0.34f, 0.62f, 1f, 0f); break;
                case 'G': Arc(0.5f, 0.5f, 0.5f, 0.5f, 42f, 300f); Line(0.75f, 0.067f, 1f, 0.16f, 1f, 0.46f, 0.58f, 0.46f); break;
                case '1': Line(0.08f, 0.76f, 0.5f, 1f, 0.5f, 0f); Line(0.1f, 0f, 0.9f, 0f); break;
                case '2': Arc(0.5f, 0.72f, 0.5f, 0.28f, 165f, -20f); Line(0.97f, 0.624f, 0f, 0f, 1f, 0f); break;
                case '3': Arc(0.46f, 0.76f, 0.48f, 0.24f, 150f, -90f); Arc(0.46f, 0.26f, 0.54f, 0.26f, 90f, -150f); break;
                default: throw new ArgumentException("no glyph " + glyph);
            }
            return this;
        }

        void Line(params float[] xy)
        {
            for (int i = 0; i + 3 < xy.Length; i += 2)
            {
                from.Add(Place(xy[i], xy[i + 1]));
                to.Add(Place(xy[i + 2], xy[i + 3]));
            }
        }

        void Arc(float cx, float cy, float rx, float ry, float a0, float a1)
        {
            int n = Math.Max(2, (int)Math.Ceiling(Math.Abs(a1 - a0) / 24f));
            for (int i = 0; i < n; i++)
            {
                float a = V3.Mix(a0, a1, i / (float)n) * V3.Deg, b = V3.Mix(a0, a1, (i + 1) / (float)n) * V3.Deg;
                Line(cx + V3.Cos(a) * rx, cy + V3.Sin(a) * ry, cx + V3.Cos(b) * rx, cy + V3.Sin(b) * ry);
            }
        }

        Vec2f Place(float u, float v)
        {
            float x = (u - 0.5f) * wide, y = (v - 0.5f) * high;
            return new Vec2f(x0 + x * cos - y * sin, y0 + x * sin + y * cos);
        }

        /// <summary>획의 가장자리까지의 거리 (m, 음수가 획 안).</summary>
        public float At(float x, float y)
        {
            float best = float.MaxValue;
            for (int i = 0; i < from.Count; i++)
            {
                float ax = to[i].x - from[i].x, ay = to[i].y - from[i].y, px = x - from[i].x, py = y - from[i].y;
                float k = V3.Clamp01((px * ax + py * ay) / Math.Max(1e-12f, ax * ax + ay * ay));
                float dx = px - ax * k, dy = py - ay * k, d2 = dx * dx + dy * dy;
                if (d2 < best) best = d2;
            }
            return (float)Math.Sqrt(best) - half;
        }

        /// <summary>
        /// 격자점을 획의 가장자리에 붙인다: 가까우면 윗모서리로, 바로 안쪽이면 벽 아래로. 그래서 성긴 격자로도 글자가 또렷하다.
        /// 돌려주는 값은 파인 정도 (0 겉, 1 바닥).
        /// </summary>
        public float Snap(ref float x, ref float y, float cell, float wall)
        {
            float d = At(x, y);
            if (d > cell * 0.55f) return 0f;
            if (d < -cell * 1.4f) return 1f;
            float e = cell * 0.1f, gx = At(x + e, y) - At(x - e, y), gy = At(x, y + e) - At(x, y - e), g = (float)Math.Sqrt(gx * gx + gy * gy);
            if (g < 1e-9f) return d < 0f ? 1f : 0f;
            bool rim = d > -cell * 0.45f;
            float move = V3.Clamp((rim ? 0f : -wall) - d, -cell * 0.6f, cell * 0.6f);
            x += gx / g * move;
            y += gy / g * move;
            return rim ? 0f : 1f;
        }

        /// <summary>획을 따라 얇은 띠를 얹는다: 검은 칠을 메운 가는 새김. map은 글자 자리를 겉으로 옮긴다.</summary>
        public MeshData Fill(Func<float, float, Vec3f> map, Paint c)
        {
            var m = new MeshData();
            for (int i = 0; i < from.Count; i++)
            {
                Vec2f d = to[i] - from[i];
                float l = Math.Max(1e-9f, d.Length), nx = -d.y / l * half, ny = d.x / l * half, ex = d.x / l * half * 0.6f, ey = d.y / l * half * 0.6f;
                int a = m.Add(map(from[i].x - ex + nx, from[i].y - ey + ny), c), b = m.Add(map(to[i].x + ex + nx, to[i].y + ey + ny), c);
                int e = m.Add(map(to[i].x + ex - nx, to[i].y + ey - ny), c), f = m.Add(map(from[i].x - ex - nx, from[i].y - ey - ny), c);
                m.Quad(a, b, e, f);
            }
            return m.Smooth(60f);
        }
    }
}
