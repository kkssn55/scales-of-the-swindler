using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    // 보스의 도구: 도장, 봉인, 계약서, 나무판, 청진기
    public static partial class PropModels
    {
        // ───── 같이 쓰는 것 ─────

        /// <summary>납작한 왕관 (xy 평면, 앞면이 −z). half는 폭의 절반이고, 세 뿔 끝에 구슬이 달린다.</summary>
        static MeshData ToolsCrown(float half, float depth, Paint c, float creaseDeg)
        {
            var o = new[]
            {
                new Vec2f(-half * 0.80f, -half * 0.70f), new Vec2f(-half, half * 0.38f), new Vec2f(-half * 0.48f, -half * 0.08f), new Vec2f(0f, half * 0.74f),
                new Vec2f(half * 0.48f, -half * 0.08f), new Vec2f(half, half * 0.38f), new Vec2f(half * 0.80f, -half * 0.70f),
            };
            MeshData m = Shapes.Plate(o, depth, depth * 0.35f, c, creaseDeg);
            MeshData bead = Shapes.Ball(half * 0.17f, half * 0.17f, depth * 0.62f, 10, c);
            m.Append(bead, Xform.Move(-half, half * 0.46f, 0f));
            m.Append(bead, Xform.Move(0f, half * 0.84f, 0f));
            m.Append(bead, Xform.Move(half, half * 0.46f, 0f));
            return m;
        }

        /// <summary>면 위에 붙는 붓 자국: xz의 길을 따라가는 얇은 띠. on은 (x, z)를 면 위의 자리로, width는 길의 비율(0~1)을 굵기로 바꾼다.</summary>
        static void ToolsInk(MeshData m, List<Vec2f> path, Func<float, float> width, Func<float, float, Vec3f> on, Func<float, Paint> paint)
        {
            int n = path.Count, start = m.VertexCount;
            if (n < 2) return;
            for (int i = 0; i < n; i++)
            {
                Vec2f d = path[Math.Min(n - 1, i + 1)] - path[Math.Max(0, i - 1)];
                float l = Math.Max(1e-7f, d.Length), k = i / (float)(n - 1), w = width(k) * 0.5f;
                var side = new Vec2f(-d.y / l * w, d.x / l * w);
                Vec2f a = path[i] - side, b = path[i] + side;
                Paint c = paint(k);
                m.Add(on(a.x, a.y), c);
                m.Add(on(b.x, b.y), c);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int a = start + i * 2;
                ToolsUp(m, a, a + 1, a + 3);
                ToolsUp(m, a, a + 3, a + 2);
            }
        }

        // 붓이 급히 꺾이는 곳에서는 띠가 접혀 뒤집히므로, 삼각형마다 위를 보게 놓는다
        static void ToolsUp(MeshData m, int a, int b, int c)
        {
            if (V3.Cross(V3.Sub(m.pos[b], m.pos[a]), V3.Sub(m.pos[c], m.pos[a])).y >= 0f) m.Tri(a, b, c);
            else m.Tri(a, c, b);
        }

        /// <summary>곧은 획. 굽은 면에 파묻히지 않게 3 mm마다 나눈다.</summary>
        static List<Vec2f> ToolsLine(float x0, float z0, float x1, float z1)
        {
            var a = new Vec2f(x0, z0);
            var b = new Vec2f(x1, z1);
            int n = Math.Max(1, (int)Math.Ceiling((b - a).Length / 0.003f));
            var p = new List<Vec2f>();
            for (int i = 0; i <= n; i++) p.Add(a + (b - a) * (i / (float)n));
            return p;
        }

        // ───── 도장 ─────

        /// <summary>
        /// 도장: 물레로 깎은 검은 나무 손잡이, 놋쇠 목, 골이 진 넓은 머리. 원점은 찍는 면의 가운데이고 손잡이가 +y로 선다.
        /// 높이 약 0.09, 머리의 지름 약 0.056.
        /// </summary>
        static MeshData MakeStamp()
        {
            var m = new MeshData();
            Paint brass = Paint.Brass, dark = Paint.OldBrass.Shade(0.45f).Cavity(0.3f).Rough(0.65f);

            // 찍는 면: 테두리 안쪽을 파내고 왕관을 뒤집어 새겼다. 파인 바닥은 밀랍 때가 남아 검붉다
            Paint waxed = Paint.Of(0.30f, 0.05f, 0.03f, 0.3f, 0.5f).Cavity(0.5f);
            m.Append(Shapes.Lathe(Shapes.Profile(0f, 0.0016f, 0.0205f, 0.0016f, 0.0215f, 0f, 0.0255f, 0f, 0.0268f, 0.0008f, 0.0272f, 0.0022f, 0.0262f, 0.0034f), 48, brass, 35f, null,
                (a, y) => y > 0.0014f && y < 0.0018f ? waxed : brass));
            m.Append(ToolsCrown(0.0125f, 0.0014f, brass, 30f), Xform.Move(0f, 0.0009f, 0f) * Xform.RotX(-90f));

            // 골이 진 허리띠: 골은 어둡고 등은 닳아 밝다
            const int flutes = 24;
            m.Append(Shapes.Lathe(Shapes.Profile(0.0258f, 0.0032f, 0.0268f, 0.0042f, 0.0276f, 0.0062f, 0.0278f, 0.0088f, 0.0276f, 0.0114f, 0.0268f, 0.0134f, 0.0258f, 0.0144f), 96, brass, 60f,
                (a, y) => y < 0.0036f || y > 0.0140f ? 1f : 0.976f + 0.026f * Math.Abs(V3.Cos(a * flutes * 0.5f)),
                (a, y) =>
                {
                    float ridge = Math.Abs(V3.Cos(a * flutes * 0.5f));
                    return Paint.Lerp(dark, Paint.Brass.Shade(1.08f).Rough(0.24f), y < 0.0036f || y > 0.0140f ? 0f : V3.Step(0.10f, 0.75f, ridge));
                }));

            // 어깨에서 목까지: 둥근 테, 오목한 목, 마디 두 개
            Vec2f[] neck = Shapes.Profile(0.0258f, 0.0142f, 0.0274f, 0.0148f, 0.0280f, 0.0162f, 0.0274f, 0.0176f, 0.0256f, 0.0182f, 0.0246f, 0.0180f, 0.0238f, 0.0186f,
                0.0205f, 0.0206f, 0.0168f, 0.0232f, 0.0140f, 0.0262f, 0.0124f, 0.0296f, 0.0122f, 0.0304f, 0.0142f, 0.0310f, 0.0150f, 0.0322f, 0.0142f, 0.0334f,
                0.0122f, 0.0340f, 0.0120f, 0.0346f, 0.0134f, 0.0352f, 0.0138f, 0.0360f, 0.0132f, 0.0368f, 0.0112f, 0.0374f);
            m.Append(Shapes.Lathe(neck, 40, brass, 40f, null, (a, y) =>
            {
                bool groove = (y > 0.0179f && y < 0.0184f) || (y > 0.0300f && y < 0.0306f) || (y > 0.0338f && y < 0.0348f) || y < 0.0144f;
                if (groove) return dark;
                // 목의 오목한 곳엔 손때가 얼룩진다
                float grime = V3.Step(0.45f, 0.75f, Noise.Fbm(V3.Cos(a) * 3f + 5f, y * 220f, V3.Sin(a) * 3f, 3)) * V3.Step(0.030f, 0.021f, y);
                return Paint.Lerp(brass, Paint.OldBrass.Shade(0.75f).Rough(0.55f), grime * 0.8f);
            }));

            // 손잡이: 쥐는 곳은 잘록하고 위는 손바닥에 차는 배 모양
            Vec2f[] grip = Shapes.SmoothProfile(Shapes.Profile(0.0116f, 0.0372f, 0.0104f, 0.0400f, 0.0096f, 0.0450f, 0.0112f, 0.0520f, 0.0152f, 0.0600f,
                0.0178f, 0.0685f, 0.0170f, 0.0765f, 0.0128f, 0.0830f, 0.0092f, 0.0850f), 3);
            m.Append(Shapes.Lathe(grip, 32, Paint.Wood, 60f, null, StampWood));
            // 배 아래에 돌린 놋쇠 테
            m.Append(Shapes.Torus(0.0117f, 0.0012f, 32, 6, brass), Xform.Move(0f, 0.0520f, 0f));

            // 꼭대기의 놋쇠 단추와 왕관
            m.Append(Shapes.Lathe(Shapes.Profile(0.0100f, 0.0838f, 0.0112f, 0.0846f, 0.0112f, 0.0858f, 0.0100f, 0.0868f, 0.0086f, 0.0868f, 0.0080f, 0.0872f, 0.0076f, 0.0880f, 0f, 0.0881f), 36, brass, 35f, null,
                (a, y) => y > 0.0867f && y < 0.0873f ? dark : (y > 0.08805f ? Paint.OldBrass.Shade(0.6f) : brass)));
            m.Append(ToolsCrown(0.0058f, 0.0014f, Paint.Gold, 30f), Xform.Move(0f, 0.0884f, -0.0002f) * Xform.RotX(90f));
            return m;
        }

        // 윤을 낸 흑단: 세로로 흐르는 결, 손이 닿는 배는 닳아서 붉은 속살이 비친다
        static Paint StampWood(float a, float y)
        {
            float grain = Noise.Fbm(V3.Cos(a) * 7f + 9f, y * 26f, V3.Sin(a) * 7f + 3f, 3);
            Paint p = Paint.Lerp(Paint.Of(0.085f, 0.030f, 0.020f, 0f, 0.26f), Paint.Of(0.34f, 0.125f, 0.060f, 0f, 0.30f), V3.Step(0.35f, 0.70f, grain));
            float worn = V3.Step(0.058f, 0.070f, y) * V3.Step(0.083f, 0.074f, y);
            p = Paint.Lerp(p, Paint.Of(0.42f, 0.17f, 0.08f, 0f, 0.22f), worn * 0.35f);
            return p.Cavity(0.35f + 0.65f * V3.Step(0.0372f, 0.0420f, y) * V3.Step(0.0850f, 0.0815f, y));
        }

        // ───── 봉인 ─────

        const float SealDish = 0.0158f;         // 도장이 누른 자리의 반지름

        // 밀랍이 번진 가장자리: 몇 갈래로 불룩하고 앞 오른쪽으로 한 줄기가 흘렀다
        static float SealEdge(float a)
        {
            float r = 0.0218f + 0.0009f * V3.Sin(a * 2f + 0.6f) + 0.0010f * V3.Sin(a * 5f + 2.1f) + 0.0008f * V3.Sin(a * 8f + 1.0f);
            float d = a - 5.25f;
            return r + 0.0042f * (float)Math.Exp(-d * d * 22f);
        }

        /// <summary>종이에 찍힌 붉은 밀랍 봉인: 눌린 자리에 왕관이 돋고 둘레로 밀랍이 밀려 올라왔다. 원점은 바닥의 가운데, 지름 약 0.05, 두께 0.006.</summary>
        static MeshData MakeSealMark()
        {
            var m = new MeshData();
            Paint wax = Paint.Of(0.30f, 0.012f, 0.018f, 0f, 0.16f), deep = Paint.Of(0.12f, 0.004f, 0.010f, 0f, 0.30f).Cavity(0.40f), lit = Paint.Of(0.40f, 0.020f, 0.022f, 0f, 0.15f);

            // 안쪽 줄은 도장의 모양대로 둥글고, 바깥 줄은 번진 가장자리까지 비율로 나눈다
            float[] dish = { 0f, 0.0050f, 0.0095f, 0.0112f, 0.0119f, 0.0125f, 0.0131f, 0.0138f, 0.0148f, 0.0154f, 0.0158f };
            float[] high = { 0.0029f, 0.0028f, 0.0027f, 0.0027f, 0.0034f, 0.0037f, 0.0034f, 0.0027f, 0.0026f, 0.0030f, 0.0044f };
            float[] outer = { 0.10f, 0.25f, 0.42f, 0.60f, 0.76f, 0.89f, 0.97f, 1f };
            const int sides = 72;
            int rows = dish.Length + outer.Length;
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < sides; i++)
                {
                    float a = V3.Tau * i / sides, c = V3.Cos(a), s = V3.Sin(a), r, y;
                    Paint p;
                    if (j < dish.Length)
                    {
                        r = dish[j];
                        y = high[j];
                        p = j == 5 ? lit : (j == 3 || j == 7 || j == 8 || j == 9 ? deep : Paint.Lerp(wax, deep, 0.70f));
                    }
                    else
                    {
                        float t = outer[j - dish.Length], swell = Noise.Fbm(c * 2.2f + 4f, s * 2.2f + 4f, 1.7f, 2);
                        r = V3.Mix(SealDish, SealEdge(a), t);
                        // 밀려 올라온 테: 안쪽 가까이가 가장 높고 바깥은 물방울처럼 떨어진다
                        float dome = (float)Math.Sqrt(Math.Max(0f, 1f - (t - 0.22f) * (t - 0.22f) / 0.6084f));
                        y = (0.0042f + 0.0022f * swell) * dome;
                        p = Paint.Lerp(lit, wax, V3.Step(0.2f, 0.7f, t));
                        if (t > 0.95f) p = deep;
                    }
                    m.Add(V3.Of(c * r, y, s * r), p);
                }
            for (int j = 0; j < rows - 1; j++)
                for (int i = 0; i < sides; i++)
                {
                    int a = j * sides + i, b = j * sides + (i + 1) % sides;
                    if (j == 0) m.Tri(a, b + sides, a + sides);
                    else m.Quad(a, b, b + sides, a + sides);
                }
            m.Smooth(70f);

            m.Append(ToolsCrown(0.0082f, 0.0028f, lit.Shade(1.15f), 60f), Xform.Move(0f, 0.0031f, -0.0004f) * Xform.RotX(90f));
            // 왕관의 띠에 박힌 눌린 자국 셋
            for (int i = -1; i <= 1; i++) m.Append(Shapes.Ball(0.0008f, 0.0004f, 0.0008f, 8, deep), Xform.Move(i * 0.0036f, 0.00452f, -0.0040f));

            // 따로 튄 방울
            MeshData drop = Shapes.Lathe(Shapes.Profile(0.0019f, 0f, 0.0021f, 0.0004f, 0.0019f, 0.0009f, 0.0012f, 0.0014f, 0f, 0.0016f), 14, wax, 70f);
            m.Append(drop, Xform.Move(-0.0232f, 0f, -0.0085f) * Xform.Scale(1f, 1f, 0.85f));
            m.Append(drop, Xform.Move(-0.0215f, 0f, -0.0128f) * Xform.Scale(0.55f));
            return m;
        }

        // ───── 계약서 ─────

        // 말린 모서리: 방향(sx, sz), 말리기 시작하는 거리, 말린 반지름
        static readonly float[] ContractCurls = { -1f, -1f, 0.104f, 0.0105f, 1f, -1f, 0.102f, 0.0150f, 1f, 1f, 0.101f, 0.0120f, -1f, 1f, 0.107f, 0.0110f };

        /// <summary>펼친 종이의 (x, z)를 실제 자리로 옮긴다. 가운데는 거의 평평하고(접힌 자국만 솟는다) 네 모서리는 원통에 감기듯 말려 올라간다.</summary>
        static Vec3f ContractAt(float x, float z, float lift)
        {
            float y = 0.0010f + 0.0010f * (Noise.At(x * 26f + 7f, z * 26f + 3f, 0.5f) - 0.3f);
            y += 0.0009f * V3.Step(0.006f, 0f, Math.Abs(z - 0.034f)) + 0.0007f * V3.Step(0.006f, 0f, Math.Abs(z + 0.036f));
            var p = new Vec3f(x, y + lift, z);
            for (int i = 0; i < ContractCurls.Length; i += 4)
            {
                float dx = ContractCurls[i] * 0.7071f, dz = ContractCurls[i + 1] * 0.7071f, r = ContractCurls[i + 3];
                float s = x * dx + z * dz - ContractCurls[i + 2];
                if (s <= 0f) continue;
                float a = s / r, back = (r - lift) * V3.Sin(a) - s;
                p = V3.Add(p, V3.Of(dx * back, (r - lift) * (1f - V3.Cos(a)), dz * back));
            }
            return p;
        }

        // 불에 먹힌 오른쪽 가장자리의 x
        static float ContractBurn(float z)
        {
            return 0.0735f - 0.017f * V3.Step(0.38f, 0.75f, Noise.Fbm(z * 38f + 11f, 2.3f, 0f, 2)) - 0.0045f * Noise.At(z * 190f + 5f, 0.5f, 0.5f);
        }

        static Paint ContractPaper(float x, float z, float edge)
        {
            Paint p = Paint.Lerp(Paint.Of(0.66f, 0.54f, 0.36f, 0f, 0.80f), Paint.Of(0.48f, 0.345f, 0.195f, 0f, 0.84f), V3.Step(0.40f, 0.72f, Noise.Fbm(x * 30f + 3f, z * 30f + 9f, 4f, 3)));
            // 손을 탄 가장자리는 누렇게 짙고, 접힌 자국에는 때가 낀다
            float rim = Math.Min(x + 0.075f, 0.105f - Math.Abs(z));
            p = Paint.Lerp(Paint.Of(0.33f, 0.20f, 0.095f, 0f, 0.85f), p, 0.25f + 0.75f * V3.Step(0f, 0.016f, rim));
            float fold = Math.Max(V3.Step(0.0035f, 0f, Math.Abs(z - 0.034f)), V3.Step(0.0035f, 0f, Math.Abs(z + 0.036f)));
            p = Paint.Lerp(p, Paint.Of(0.30f, 0.20f, 0.11f, 0f, 0.85f), fold * 0.65f);
            // 탄 자리: 바깥부터 숯, 짙은 갈색, 그을음
            float burn = edge - x + 0.002f * Noise.At(z * 120f, x * 120f, 2f);
            p = Paint.Lerp(Paint.Of(0.36f, 0.17f, 0.06f, 0f, 0.85f), p, V3.Step(0.004f, 0.019f, burn));
            return Paint.Lerp(Paint.Of(0.022f, 0.016f, 0.014f, 0f, 0.88f), p, V3.Step(0.0028f, 0.0072f, burn));
        }

        /// <summary>
        /// 테이블에 펼쳐 둔 낡은 계약서: 플레이어(−z) 쪽에서 바로 읽히는 제목과 글줄과 서명, 불에 탄 오른쪽 가장자리, 말린 모서리.
        /// 원점은 가운데 바닥, 약 0.15 × 0.21 (x × z).
        /// </summary>
        static MeshData MakeContract()
        {
            const int left = 15;
            float[] near = { 0.018f, 0.0125f, 0.0085f, 0.0058f, 0.0032f, 0f };
            int nu = left + near.Length, nv = 46;
            // 바둑판 번호를 종이 위의 자리로: 오른쪽 칸들은 탄 가장자리를 따라간다
            Func<float, float> zOf = v => -0.105f + 0.21f * v;
            Func<float, float, float> xOf = (u, v) =>
            {
                int i = (int)Math.Round(u * nu);
                float z = zOf(v), edge = ContractBurn(z), torn = -0.075f + 0.0022f * Noise.At(z * 160f, 8f, 0f);
                return i <= left ? V3.Mix(torn, edge - 0.025f, i / (float)left) : edge - near[i - left - 1];
            };
            MeshData m = Shapes.Sheet(nu, nv, (u, v) => ContractAt(xOf(u, v), zOf(v), 0f), (u, v) => ContractPaper(xOf(u, v), zOf(v), ContractBurn(zOf(v))), 60f, true);

            var ink = new MeshData();
            Paint black = Paint.Of(0.055f, 0.030f, 0.028f, 0f, 0.55f), faded = Paint.Of(0.20f, 0.115f, 0.070f, 0f, 0.7f), red = Paint.Of(0.42f, 0.035f, 0.030f, 0f, 0.6f);
            Func<float, float, Vec3f> on = (x, z) => ContractAt(x, z, 0.00045f);
            ContractTitle(ink, on, black);
            ToolsInk(ink, ToolsLine(-0.050f, 0.0575f, 0.040f, 0.0575f), k => 0.0011f, on, k => red);
            ToolsInk(ink, ToolsLine(-0.042f, 0.0552f, 0.032f, 0.0552f), k => 0.0006f, on, k => red);

            for (int line = 0; line < 8; line++)
            {
                float z = 0.0465f - line * 0.0112f;
                float end = line == 3 || line == 7 ? 0.004f : 0.046f;          // 문단이 끝나는 줄은 짧다
                ContractWriting(ink, on, line, line == 0 || line == 4 ? -0.050f : -0.060f, end, z, black, faded);
            }

            // 서명: 줄 위에 크게 휘갈긴 이름과 밑으로 되돌아오는 꼬리
            ToolsInk(ink, ToolsLine(-0.058f, -0.0745f, 0.006f, -0.0745f), k => 0.0007f, on, k => faded);
            var name = new[]
            {
                V3.Of(-0.054f, 0f, -0.066f), V3.Of(-0.046f, 0f, -0.053f), V3.Of(-0.040f, 0f, -0.051f), V3.Of(-0.043f, 0f, -0.062f), V3.Of(-0.050f, 0f, -0.0765f), V3.Of(-0.046f, 0f, -0.077f),
                V3.Of(-0.036f, 0f, -0.064f), V3.Of(-0.032f, 0f, -0.066f), V3.Of(-0.031f, 0f, -0.071f), V3.Of(-0.026f, 0f, -0.064f), V3.Of(-0.022f, 0f, -0.070f), V3.Of(-0.015f, 0f, -0.056f),
                V3.Of(-0.013f, 0f, -0.053f), V3.Of(-0.016f, 0f, -0.070f), V3.Of(-0.009f, 0f, -0.066f), V3.Of(-0.004f, 0f, -0.070f), V3.Of(0.008f, 0f, -0.064f), V3.Of(0.010f, 0f, -0.070f),
                V3.Of(-0.010f, 0f, -0.080f), V3.Of(-0.040f, 0f, -0.0825f),
            };
            var sign = new List<Vec2f>();
            foreach (Vec3f p in Shapes.Spline(name, 5)) sign.Add(new Vec2f(p.x, p.z));
            ToolsInk(ink, sign, k => 0.0011f + 0.0014f * Noise.At(k * 22f, 3f, 0f), on, k => black);
            return m.Append(ink.Smooth(60f));
        }

        /// <summary>제목 "계약서"를 굵은 붓으로 쓴다.</summary>
        static void ContractTitle(MeshData ink, Func<float, float, Vec3f> on, Paint c)
        {
            // 글자 번호, 획의 시작과 끝 (글자 칸의 0~1, 위가 1)
            float[] s =
            {
                0f, 0.02f, 0.86f, 0.46f, 0.86f,  0f, 0.40f, 0.90f, 0.10f, 0.18f,  0f, 0.40f, 0.62f, 0.68f, 0.62f,  0f, 0.34f, 0.38f, 0.68f, 0.38f,  0f, 0.68f, 0.98f, 0.68f, 0.04f,  0f, 0.94f, 1.02f, 0.94f, -0.04f,
                1f, 0.76f, 1.02f, 0.76f, 0.38f,  1f, 0.76f, 0.84f, 1.00f, 0.84f,  1f, 0.76f, 0.60f, 1.00f, 0.60f,  1f, 0.16f, 0.27f, 0.80f, 0.27f,  1f, 0.76f, 0.30f, 0.76f, -0.06f,
                2f, 0.32f, 0.94f, 0.02f, 0.12f,  2f, 0.27f, 0.62f, 0.56f, 0.12f,  2f, 0.54f, 0.56f, 0.86f, 0.56f,  2f, 0.86f, 1.02f, 0.86f, -0.04f,
            };
            const float size = 0.0205f, step = 0.0290f, x0 = -0.0440f, z0 = 0.0645f;
            for (int i = 0; i < s.Length; i += 5)
            {
                float x = x0 + s[i] * step;
                // 붓은 대는 곳이 굵고 떼는 곳이 가늘다
                ToolsInk(ink, ToolsLine(x + s[i + 1] * size, z0 + s[i + 2] * size, x + s[i + 3] * size, z0 + s[i + 4] * size), k => 0.0031f - 0.0011f * k, on, k => c);
            }
            var ring = new List<Vec2f>();
            for (int i = 0; i <= 18; i++)
            {
                float a = V3.Tau * i / 18f;
                ring.Add(new Vec2f(x0 + step + (0.30f + V3.Cos(a) * 0.21f) * size, z0 + (0.72f + V3.Sin(a) * 0.23f) * size));
            }
            ToolsInk(ink, ring, k => 0.0024f, on, k => c);
        }

        /// <summary>펜으로 이어 쓴 글줄 하나: 낱말마다 길이와 진하기가 다르고, 군데군데 획이 위아래로 길게 뻗는다.</summary>
        static void ContractWriting(MeshData ink, Func<float, float, Vec3f> on, int line, float from, float to, float z, Paint black, Paint faded)
        {
            float x = from;
            for (int word = 0; x < to - 0.004f; word++)
            {
                float long01 = Noise.At(word * 3.7f + 0.5f, line * 5.3f + 0.5f, 6f), end = Math.Min(to, x + 0.006f + 0.015f * long01);
                var p = new List<Vec2f>();
                int n = Math.Max(4, (int)((end - x) / 0.00068f));
                for (int i = 0; i <= n; i++)
                {
                    float a = i * 1.20f, tall = Noise.At(i * 0.42f + word * 9f, line * 7f, 1.5f);
                    float up = V3.Sin(a) * (0.0016f + 0.0030f * V3.Step(0.60f, 0.80f, tall));
                    p.Add(new Vec2f(V3.Mix(x, end, i / (float)n) + 0.0006f * V3.Cos(a) + up * 0.3f, z + up));
                }
                float age = 0.35f * Noise.At(word * 2.1f, line * 3.3f, 9f);
                ToolsInk(ink, p, k => 0.0012f, on, k => Paint.Lerp(black, faded, age + 0.3f * k));
                x = end + 0.0032f;
            }
        }

        // ───── 나무판 ─────

        const float BoardHalf = 0.0975f, BoardCut = 0.0785f, BoardTop = 0.0027f, BoardLow = -0.0012f;

        // 모서리를 비스듬히 자른 판의 z에서의 반폭
        static float BoardReach(float z) { return Math.Min(BoardHalf, BoardHalf + BoardCut - Math.Abs(z)); }

        static Paint BoardGrain(float x, float z, int plank)
        {
            // 결은 x로 길게 흐르고 옹이를 만나면 돌아간다
            float kx = plank == 0 ? 0.041f : (plank == 1 ? -0.066f : 0.012f), kz = plank == 0 ? -0.070f : (plank == 1 ? 0.013f : 0.062f);
            float dx = (x - kx) * 0.55f, dz = z - kz, knot = (float)Math.Exp(-(dx * dx + dz * dz) / 0.00006f);
            float line = Noise.Fbm(x * 15f + plank * 13f, (z + (dz > 0f ? 0.006f : -0.006f) * knot) * 230f, plank * 3.1f, 2);
            Paint light = plank == 1 ? Paint.Of(0.40f, 0.235f, 0.120f, 0f, 0.66f) : (plank == 0 ? Paint.Of(0.33f, 0.180f, 0.088f, 0f, 0.64f) : Paint.Of(0.29f, 0.170f, 0.092f, 0f, 0.66f));
            Paint p = Paint.Lerp(Paint.Of(0.115f, 0.055f, 0.027f, 0f, 0.75f), light, V3.Step(0.30f, 0.62f, line));
            p = Paint.Lerp(p, Paint.Of(0.09f, 0.040f, 0.020f, 0f, 0.7f), V3.Step(0.35f, 0.85f, knot));
            // 바닷물에 절어 희끗한 얼룩과 기름때
            float salt = V3.Step(0.58f, 0.78f, Noise.Fbm(x * 22f + 31f, z * 22f, 2f, 3)), oil = V3.Step(0.60f, 0.76f, Noise.Fbm(x * 17f, z * 17f + 40f, 5f, 2));
            p = Paint.Lerp(p, Paint.Of(0.44f, 0.36f, 0.28f, 0f, 0.88f), salt * 0.40f);
            return Paint.Lerp(p, Paint.Of(0.12f, 0.065f, 0.035f, 0f, 0.42f), oil * 0.35f);
        }

        /// <summary>널 한 장 (z0에서 z1까지). 윗면은 닳아서 조금 우묵하고, 모서리는 깎여 밝은 속살이 보인다.</summary>
        static void BoardPlank(MeshData m, float z0, float z1, int plank)
        {
            const int nx = 25, nz = 19;
            var top = new MeshData();
            float chamfer = 0.0016f;
            // 가로줄: 가장자리, 깎인 안쪽, 가운데 여럿. 바깥 널은 잘린 모서리가 시작하는 z를 꼭 지난다
            var zs = new float[nz + 1];
            for (int j = 0; j <= nz; j++) zs[j] = j == 0 ? z0 : (j == nz ? z1 : V3.Mix(z0 + chamfer, z1 - chamfer, (j - 1) / (float)(nz - 2)));
            for (int j = 1; j < nz; j++) if (Math.Abs(Math.Abs(zs[j]) - BoardCut) < 0.0017f) zs[j] = Math.Sign(zs[j]) * BoardCut;
            int w = nx + 1;
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float reach = BoardReach(zs[j]);
                    float x = i == 0 ? -reach : (i == nx ? reach : V3.Mix(-reach + chamfer, reach - chamfer, (i - 1) / (float)(nx - 2)));
                    bool rim = i == 0 || i == nx || j == 0 || j == nz;
                    float y = BoardTop - (rim ? 0.0011f : 0.0005f * Noise.Fbm(x * 30f + 2f, zs[j] * 60f, plank * 5f, 2));
                    Paint p = BoardGrain(x, zs[j], plank);
                    // 깎인 모서리는 닳아 밝거나 때가 껴 어둡다
                    if (rim) p = Paint.Lerp(p.Shade(0.55f), Paint.Of(0.52f, 0.34f, 0.19f, 0f, 0.70f), V3.Step(0.42f, 0.62f, Noise.At(x * 70f, zs[j] * 70f, plank)));
                    top.Add(V3.Of(x, y, zs[j]), p);
                }
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * w + i;
                    top.Quad(a, a + w, a + w + 1, a + 1);
                }
            // 옆면과 밑면: 둘레를 따라 아래로 내린다 (위에서 볼 때 시계 반대 방향)
            var loop = new List<int>();
            for (int i = 0; i < nx; i++) loop.Add(i);
            for (int j = 0; j < nz; j++) loop.Add(j * w + nx);
            for (int i = nx; i > 0; i--) loop.Add(nz * w + i);
            for (int j = nz; j > 0; j--) loop.Add(j * w);
            int low = top.VertexCount;
            for (int k = 0; k < loop.Count; k++)
            {
                Vec3f p = top.pos[loop[k]];
                top.Add(V3.Of(p.x, BoardLow, p.z), top.paint[loop[k]].Shade(0.6f).Cavity(0.6f));
            }
            int mid = top.Add(V3.Of(0f, BoardLow, (z0 + z1) * 0.5f), Paint.Wood.Shade(0.6f));
            for (int k = 0; k < loop.Count; k++)
            {
                int n = (k + 1) % loop.Count;
                top.Quad(loop[k], loop[n], low + n, low + k);
                top.Tri(mid, low + k, low + n);
            }
            m.Append(top.Smooth(28f));
        }

        /// <summary>
        /// 접시 바닥에 까는 나무판 (밀수선장의 규칙): 널 세 장을 밑의 가로대 둘에 못으로 박고 닻을 지져 새겼다. 네 모서리를 잘라 둥근 접시에 들어간다.
        /// 원점은 가운데, 0.196 × 0.006 × 0.196 상자와 반지름 0.126 원의 안.
        /// </summary>
        static MeshData MakeBoard()
        {
            var m = new MeshData();
            BoardPlank(m, -BoardHalf, -0.0339f, 0);
            BoardPlank(m, -0.0315f, 0.0311f, 1);
            BoardPlank(m, 0.0335f, BoardHalf, 2);
            for (int s = -1; s <= 1; s += 2)
                m.Append(Shapes.Box(0.018f, 0.0020f, 0.172f, 0.0005f, Paint.Wood.Shade(0.55f), 1), Xform.Move(s * 0.066f, -0.0020f, 0f));

            // 결을 따라 갈라진 금과 긁힌 자국: 정점 칠보다 가늘어서 따로 긋는다
            Paint crack = Paint.Of(0.045f, 0.020f, 0.012f, 0f, 0.8f).Cavity(0.4f), scratch = Paint.Of(0.50f, 0.36f, 0.23f, 0f, 0.8f);
            for (int i = 0; i < 21; i++)
            {
                float mid = -0.066f + 0.0660f * (i % 3), z = mid + 0.050f * (Noise.At(i * 1.7f, 4.5f, 0f) - 0.5f), run = 0.020f + 0.050f * Noise.At(i * 2.3f, 9.5f, 0f);
                float x0 = V3.Mix(-0.092f, 0.092f - run, Noise.At(i * 3.1f, 1.5f, 0f)), phase = i * 2.1f;
                if (Math.Abs(z) > 0.075f) x0 = V3.Clamp(x0, -0.075f, 0.075f - run);
                bool light = i % 7 == 3;
                var path = new List<Vec2f>();
                for (int k = 0; k <= 8; k++) path.Add(new Vec2f(x0 + run * k / 8f, z + 0.0008f * V3.Sin(phase + k * 0.7f) + (light ? 0.0012f * k : 0f)));
                ToolsInk(m, path, k => (light ? 0.0007f : 0.0010f) * (0.15f + V3.Sin(k * V3.Pi)), (x, zz) => V3.Of(x, BoardTop + 0.00010f, zz), k => light ? scratch : crack);
            }

            // 못: 녹슨 머리, 둘레의 나무는 쇳물이 배어 검다
            Paint iron = Paint.Of(0.36f, 0.33f, 0.32f, 1f, 0.42f), stain = Paint.Of(0.060f, 0.032f, 0.022f, 0f, 0.8f).Cavity(0.5f);
            float[] nailZ = { -0.080f, -0.048f, -0.018f, 0.018f, 0.047f, 0.080f };
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < nailZ.Length; i++)
                {
                    float x = s * 0.066f + 0.0030f * (Noise.At(i * 3.3f, s * 2f, 0f) - 0.5f), z = nailZ[i];
                    m.Append(Shapes.Lathe(Shapes.Profile(0.0052f, 0.0020f, 0.0046f, 0.00275f, 0f, 0.00280f), 14, stain), Xform.Move(x, 0f, z));
                    m.Append(Shapes.Lathe(Shapes.Profile(0.0034f, 0.0022f, 0.0033f, 0.0027f, 0.0024f, 0.0030f, 0f, 0.0030f), 14, iron, 50f), Xform.Move(x, 0f, z));
                }

            // 가운데 널에 지져 새긴 닻
            Paint burnt = Paint.Of(0.050f, 0.024f, 0.016f, 0f, 0.75f).Cavity(0.6f);
            Func<float, float, Vec3f> on = (x, z) => V3.Of(x, BoardTop + 0.00020f, z);
            ToolsInk(m, ToolsLine(0f, 0.0130f, 0f, -0.0215f), k => 0.0042f, on, k => burnt);
            ToolsInk(m, ToolsLine(-0.0100f, 0.0085f, 0.0100f, 0.0085f), k => 0.0036f, on, k => burnt);
            var ring = new List<Vec2f>();
            for (int i = 0; i <= 16; i++) ring.Add(new Vec2f(V3.Cos(V3.Tau * i / 16f) * 0.0044f, 0.0178f + V3.Sin(V3.Tau * i / 16f) * 0.0044f));
            ToolsInk(m, ring, k => 0.0026f, on, k => burnt);
            var arms = new List<Vec2f>();
            for (int i = 0; i <= 20; i++)
            {
                float a = (195f + 150f * i / 20f) * V3.Deg;
                arms.Add(new Vec2f(V3.Cos(a) * 0.0185f, -0.0030f + V3.Sin(a) * 0.0185f));
            }
            ToolsInk(m, arms, k => 0.0024f + 0.0028f * V3.Sin(k * V3.Pi), on, k => burnt);
            // 닻의 두 갈고리
            for (int s = -1; s <= 1; s += 2)
                ToolsInk(m, ToolsLine(s * 0.0190f, -0.0010f, s * 0.0165f, -0.0110f), k => 0.0006f + 0.0085f * k, on, k => burnt);
            return m;
        }

        // ───── 청진기 ─────

        /// <summary>
        /// 청진기: 두 겹의 강철 머리(위아래로 막이 있다), 뒤(+z)로 한 바퀴 감겨 올라가는 검은 고무관, 그 끝에서 갈라지는 귀 관 둘.
        /// 원점은 머리의 바닥 가운데, 머리의 지름 약 0.034, 관의 끝은 높이 약 0.13.
        /// </summary>
        static MeshData MakeStethoscope()
        {
            var m = new MeshData();
            Paint steel = Paint.Steel, seam = Paint.Iron.Shade(0.4f).Cavity(0.3f), rubber = Paint.Of(0.105f, 0.098f, 0.112f, 0f, 0.27f), film = Paint.Of(0.80f, 0.75f, 0.62f, 0f, 0.30f);

            // 아래의 큰 막과 그것을 문 고무 테
            m.Append(Shapes.Lathe(Shapes.Profile(0f, 0.0006f, 0.0142f, 0.0006f, 0.0148f, 0f, 0.0162f, 0f, 0.0170f, 0.0008f, 0.0170f, 0.0026f, 0.0162f, 0.0034f, 0.0150f, 0.0034f), 40, rubber, 40f, null,
                (a, y) => y > 0.0005f && y < 0.0007f ? film : rubber));
            // 강철 몸통: 넓은 접시, 잘록한 목, 위의 작은 종
            Vec2f[] body = Shapes.Profile(0.0152f, 0.0032f, 0.0160f, 0.0038f, 0.0160f, 0.0050f, 0.0152f, 0.0058f, 0.0120f, 0.0066f, 0.0082f, 0.0076f, 0.0066f, 0.0090f, 0.0066f, 0.0104f,
                0.0078f, 0.0118f, 0.0104f, 0.0130f, 0.0122f, 0.0138f, 0.0126f, 0.0146f, 0.0122f, 0.0150f);
            m.Append(Shapes.Lathe(body, 40, steel, 40f, null, (a, y) => y < 0.0034f ? seam : steel.Cavity(1f - 0.5f * V3.Step(0.0036f, 0f, Math.Abs(y - 0.0097f)))));
            // 위의 막: 고무 테 안에 상앗빛 막이 우묵하고 가운데에 동심원이 눌려 있다
            m.Append(Shapes.Lathe(Shapes.Profile(0.0118f, 0.0148f, 0.0128f, 0.0150f, 0.0131f, 0.0158f, 0.0126f, 0.0166f, 0.0114f, 0.0168f, 0.0106f, 0.0162f), 40, rubber, 60f));
            m.Append(Shapes.Lathe(Shapes.Profile(0.0109f, 0.0162f, 0.0098f, 0.0157f, 0.0072f, 0.0157f, 0.0068f, 0.0160f, 0.0064f, 0.0157f, 0.0030f, 0.0157f, 0f, 0.0158f), 40, film, 25f, null,
                (a, y) => y > 0.0161f ? film.Shade(0.35f).Cavity(0.3f) : (y > 0.01595f ? film.Shade(0.55f) : film)));

            // 관이 꽂히는 대롱
            Xform stem = Xform.Move(0f, 0.0097f, 0.0050f) * Xform.RotX(90f);
            m.Append(Shapes.Lathe(Shapes.Profile(0f, 0f, 0.0026f, 0f, 0.0026f, 0.0090f, 0.0040f, 0.0094f, 0.0042f, 0.0106f, 0.0040f, 0.0118f, 0.0026f, 0.0122f, 0.0024f, 0.0190f, 0f, 0.0190f), 20, steel, 35f), stem);

            // 고무관: 뒤로 나가 한 바퀴 감기고 위로 오른다. 어두운 방에서 묻히지 않게 실제보다 굵고 조금 밝다
            var way = new List<Vec3f> { V3.Of(0f, 0.0097f, 0.0185f), V3.Of(0f, 0.0094f, 0.0270f), V3.Of(-0.0010f, 0.0070f, 0.0400f) };
            for (int i = 0; i <= 7; i++)
            {
                float a = V3.Pi - i * V3.Tau / 8f, k = i / 7f;
                way.Add(V3.Of(0.0190f + V3.Cos(a) * 0.0200f, 0.0050f + 0.0135f * k * k, 0.0600f + V3.Sin(a) * 0.0200f));
            }
            way.Add(V3.Of(-0.0020f, 0.0270f, 0.0640f));
            way.Add(V3.Of(-0.0030f, 0.0460f, 0.0800f));
            way.Add(V3.Of(0f, 0.0680f, 0.0860f));
            way.Add(V3.Of(0f, 0.0760f, 0.0862f));
            m.Append(Shapes.Tube(Shapes.Spline(way.ToArray(), 5), k => k < 0.035f ? 0.0048f : 0.0043f, 10, false, rubber));

            // 갈래: 강철 이음쇠에서 고무관 둘이 벌어지고, 끝에 강철 귀 관과 귀마개가 달린다
            m.Append(Shapes.Lathe(Shapes.Profile(0f, 0f, 0.0038f, 0f, 0.0044f, 0.0010f, 0.0044f, 0.0030f, 0.0036f, 0.0040f, 0.0050f, 0.0062f, 0.0050f, 0.0084f, 0f, 0.0096f), 20, steel, 35f), Xform.Move(0f, 0.0725f, 0.0862f));
            for (int s = -1; s <= 1; s += 2)
            {
                var soft = new[] { V3.Of(s * 0.0022f, 0.0790f, 0.0862f), V3.Of(s * 0.0070f, 0.0860f, 0.0862f), V3.Of(s * 0.0150f, 0.0930f, 0.0855f), V3.Of(s * 0.0200f, 0.1010f, 0.0840f) };
                m.Append(Shapes.Tube(Shapes.Spline(soft, 5), k => 0.0033f, 8, false, rubber));
                var hard = new[] { V3.Of(s * 0.0193f, 0.0995f, 0.0843f), V3.Of(s * 0.0218f, 0.1090f, 0.0815f), V3.Of(s * 0.0190f, 0.1200f, 0.0770f), V3.Of(s * 0.0120f, 0.1260f, 0.0740f) };
                m.Append(Shapes.Tube(Shapes.Spline(hard, 5), k => k < 0.08f ? 0.0038f : 0.0024f, 8, false, steel.Shade(1.2f).Rough(0.38f)));
                m.Append(Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0f, -0.0010f, 0.0024f, -0.0006f, 0.0036f, 0.0014f, 0.0030f, 0.0040f, 0f, 0.0052f), 3), 14, rubber, 60f),
                    Xform.Move(s * 0.0125f, 0.1256f, 0.0742f) * Xform.YTo(V3.Of(-s * 0.85f, 0.45f, -0.25f)));
            }
            return m;
        }
    }
}
