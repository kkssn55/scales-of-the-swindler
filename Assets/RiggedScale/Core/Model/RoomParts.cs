using System;

namespace RiggedScale.Core
{
    /// <summary>방: 나무 테이블과 보라색 벨벳, 천장에서 드리운 등, 비 내리는 창과 네온, 커튼.</summary>
    public static class RoomParts
    {
        // 벨벳이 덮는 넓이 (테이블 윗면에서). 앞쪽 끝은 테이블보다 조금 안쪽에서 접혀 나무가 드러난다
        public const float ClothHalfX = 0.98f, ClothFrontZ = -0.355f, ClothBackZ = 0.62f;
        public const float TableHalfX = 1.25f, TableFrontZ = -0.50f, TableBackZ = 0.86f, TableThick = 0.055f;

        /// <summary>벨벳 윗면의 높이 (m). 저울이 서는 가운데는 평평하고, 앞자락으로 갈수록 주름이 진다.</summary>
        public static float ClothHeight(float x, float z)
        {
            float front = V3.Step(-0.16f, ClothFrontZ, z);                        // 0 안쪽, 1 앞자락
            float side = V3.Step(0.55f, ClothHalfX, Math.Abs(x));
            float edge = Math.Max(front, side);
            float fold = V3.Sin(x * 17f + V3.Sin(z * 9f + x * 3f) * 1.4f) * 0.5f + V3.Sin(x * 31f - z * 21f) * 0.25f;
            float soft = (Noise.Fbm(x * 5f + 7f, z * 5f + 3f, 0.5f, 3) - 0.5f) * 2f;
            float lift = edge * edge * (0.0085f + 0.0075f * fold) + (0.0012f + 0.0045f * edge) * soft;
            return Math.Max(-0.0004f, lift);
        }

        public static MeshData Cloth()
        {
            Paint velvet = Paint.Of(0.165f, 0.092f, 0.150f, 0f, 0.85f);
            return Shapes.Sheet(150, 90, (u, v) =>
            {
                // 앞쪽과 가운데를 촘촘하게 나눈다
                float x = (u * 2f - 1f) * ClothHalfX;
                float z = V3.Mix(ClothFrontZ, ClothBackZ, (float)Math.Pow(v, 1.35));
                // 앞자락은 곧은 선이 아니라 물결친다
                float ragged = (V3.Sin(x * 8.3f + 0.6f) * 0.5f + V3.Sin(x * 19f) * 0.22f + (Noise.Fbm(x * 9f, 4.2f, 0f, 3) - 0.5f)) * 0.030f;
                z += ragged * V3.Step(0.30f, 0f, v);
                float y = StageGeometry.TableY + ClothHeight(x, z);
                // 끝단은 말려 내려가 나무에 닿는다
                float hem = V3.Step(0.022f, 0f, v);
                y = V3.Mix(y, StageGeometry.TableY - 0.0035f, hem);
                return V3.Of(x, y, z - hem * 0.004f);
            }, (u, v) => velvet.Cavity(0.75f + 0.25f * V3.Step(0f, 0.05f, v)), 80f);
        }

        /// <summary>앞 모서리를 둥글린 두꺼운 나무 상판.</summary>
        public static MeshData Table()
        {
            Paint wood = Paint.Of(0.36f, 0.20f, 0.11f, 0f, 0.42f);
            const float top = -0.004f, w = TableHalfX;
            // 앞에서 뒤로 자른 단면을 x로 뽑는다
            var edge = Shapes.SmoothProfile(Shapes.Profile(
                TableBackZ, top, TableFrontZ + 0.030f, top, TableFrontZ + 0.010f, top - 0.004f, TableFrontZ, top - 0.016f, TableFrontZ + 0.006f, top - 0.028f, TableFrontZ + 0.020f, top - 0.033f,
                TableFrontZ + 0.016f, top - 0.042f, TableFrontZ + 0.030f, top - TableThick, TableBackZ, top - TableThick), 4, 0, 1, 5, 7, 8);
            var m = new MeshData();
            const int nx = 48;
            for (int j = 0; j < edge.Length; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float x = V3.Mix(-w, w, i / (float)nx);
                    m.Add(V3.Of(x, StageGeometry.TableY + edge[j].y, edge[j].x), V3.Up, new Vec2f(x, edge[j].x + edge[j].y), wood);
                }
            for (int j = 0; j < edge.Length - 1; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i;
                    m.Quad(a, a + 1, a + nx + 2, a + nx + 1);
                }
            return m.Smooth(40f);
        }

        // ───── 등 ─────

        /// <summary>천장에서 드리운 갓등. 갓의 아랫면이 원점이고 아래를 비춘다.</summary>
        public static MeshData LampShade()
        {
            Paint enamel = Paint.Of(0.055f, 0.060f, 0.065f, 0.2f, 0.34f), inside = Paint.Of(0.95f, 0.86f, 0.68f, 0f, 0.6f).Glow(2.2f);
            var outer = Shapes.SmoothProfile(Shapes.Profile(0.150f, 0f, 0.146f, 0.010f, 0.118f, 0.050f, 0.070f, 0.092f, 0.036f, 0.112f, 0.030f, 0.140f, 0.022f, 0.158f, 0f, 0.162f), 6, 0);
            var inner = Shapes.SmoothProfile(Shapes.Profile(0f, 0.104f, 0.034f, 0.102f, 0.068f, 0.086f, 0.114f, 0.046f, 0.141f, 0.010f, 0.147f, 0.001f), 6, 0);
            var m = new MeshData();
            m.Append(Shapes.Lathe(outer, 56, enamel));
            m.Append(Shapes.Lathe(inner, 56, inside));
            m.Append(Shapes.Torus(0.1490f, 0.0030f, 56, 8, Paint.OldBrass));
            m.Append(Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0f, 0.010f, 0.020f, 0.016f, 0.029f, 0.036f, 0.024f, 0.058f, 0.014f, 0.074f, 0.014f, 0.100f), 6), 28, Paint.Of(1f, 0.93f, 0.78f, 0f, 0.3f).Glow(9f)));
            m.Append(Shapes.Rod(V3.Of(0f, 0.155f, 0f), V3.Of(0f, 0.90f, 0f), 0.0035f, 8, Paint.Black));
            return m;
        }

        // ───── 창 ─────

        public const float WindowHalfX = 0.98f, WindowBottom = -0.12f, WindowTop = 1.28f;

        /// <summary>창틀: 두꺼운 테두리와 세로살 둘, 가로살 하나, 창턱.</summary>
        public static MeshData WindowFrame()
        {
            var m = new MeshData();
            Paint wood = Paint.Of(0.16f, 0.085f, 0.055f, 0f, 0.5f);
            float mid = (WindowBottom + WindowTop) * 0.5f, high = WindowTop - WindowBottom;
            for (int side = -1; side <= 1; side += 2)
            {
                m.Append(Shapes.Box(0.11f, high + 0.2f, 0.09f, 0.014f, wood), Xform.Move(side * (WindowHalfX + 0.045f), mid, 0f));
                m.Append(Shapes.Box(0.042f, high, 0.05f, 0.008f, wood), Xform.Move(side * WindowHalfX * 0.36f, mid, 0f));
            }
            m.Append(Shapes.Box(WindowHalfX * 2f + 0.2f, 0.10f, 0.09f, 0.014f, wood), Xform.Move(0f, WindowTop + 0.045f, 0f));
            m.Append(Shapes.Box(WindowHalfX * 2f, 0.036f, 0.05f, 0.008f, wood), Xform.Move(0f, WindowBottom + high * 0.66f, 0f));
            m.Append(Shapes.Box(WindowHalfX * 2f + 0.36f, 0.055f, 0.20f, 0.018f, wood), Xform.Move(0f, WindowBottom - 0.026f, -0.06f));
            return m;
        }

        /// <summary>유리 한 장. uv가 창 전체에서 0~1이다.</summary>
        public static MeshData Pane()
        {
            var m = new MeshData();
            const float x = WindowHalfX + 0.05f, lo = WindowBottom - 0.05f, hi = WindowTop + 0.05f;
            var n = V3.Of(0f, 0f, -1f);
            m.Add(V3.Of(-x, lo, 0f), n, new Vec2f(0f, 0f), Paint.White);
            m.Add(V3.Of(-x, hi, 0f), n, new Vec2f(0f, 1f), Paint.White);
            m.Add(V3.Of(x, hi, 0f), n, new Vec2f(1f, 1f), Paint.White);
            m.Add(V3.Of(x, lo, 0f), n, new Vec2f(1f, 0f), Paint.White);
            m.Quad(0, 1, 2, 3);
            return m;
        }

        /// <summary>벽: 창 둘레를 막는 어두운 나무 판벽.</summary>
        public static MeshData Wall()
        {
            var m = new MeshData();
            Paint panel = Paint.Of(0.115f, 0.070f, 0.055f, 0f, 0.62f);
            const float reach = 3.2f;
            float side = reach - WindowHalfX - 0.08f;
            for (int s = -1; s <= 1; s += 2)
            {
                float cx = s * (WindowHalfX + 0.08f + side * 0.5f);
                m.Append(Shapes.Box(side, 4.2f, 0.06f, 0f, panel), Xform.Move(cx, 0.4f, 0.05f));
                for (int i = 0; i < 4; i++)
                    m.Append(Shapes.Box(0.40f, 1.25f, 0.03f, 0.012f, panel.Shade(1.15f)), Xform.Move(s * (WindowHalfX + 0.42f + i * 0.50f), 0.42f, 0.010f));
            }
            m.Append(Shapes.Box(WindowHalfX * 2f + 0.3f, 1.2f, 0.06f, 0f, panel), Xform.Move(0f, WindowTop + 0.64f, 0.05f));
            m.Append(Shapes.Box(WindowHalfX * 2f + 0.3f, 1.6f, 0.06f, 0f, panel), Xform.Move(0f, WindowBottom - 0.83f, 0.05f));
            return m;
        }

        /// <summary>창 한쪽에 걷어 묶은 커튼. side −1이 왼쪽.</summary>
        public static MeshData Curtain(int side)
        {
            Paint velvet = Paint.Of(0.34f, 0.055f, 0.085f, 0f, 0.85f);
            float outer = WindowHalfX + 0.30f;
            var m = Shapes.Sheet(72, 40, (u, v) =>
            {
                float y = V3.Mix(WindowTop + 0.10f, WindowBottom - 0.42f, v);
                // 위에서는 창을 덮다가 묶은 데서 모이고, 아래로 다시 퍼진다
                float tie = 1f - V3.Step(0f, 0.62f, v) * 0.72f + V3.Step(0.66f, 1f, v) * 0.18f;
                float width = 0.62f * tie;
                float x = outer - width * u;
                float wave = V3.Sin(u * 46f + V3.Sin(v * 3f) * 0.8f) * 0.022f + V3.Sin(u * 21f + 1.3f) * 0.016f;
                return V3.Of(side * x, y, -0.13f + wave * (0.6f + 0.4f * tie));
            }, (u, v) => velvet.Cavity(0.55f + 0.45f * (0.5f + 0.5f * V3.Sin(u * 46f + V3.Sin(v * 3f) * 0.8f + V3.Pi))), 80f, true);
            m.Append(Shapes.Torus(0.085f, 0.012f, 28, 8, Paint.OldBrass), Xform.Move(side * (outer - 0.10f), V3.Mix(WindowTop + 0.10f, WindowBottom - 0.42f, 0.63f), -0.13f) * Xform.Scale(1f, 1f, 0.55f));
            return m;
        }

        // ───── 네온 ─────

        /// <summary>창에 걸린 네온 글자. 거리에서 읽게 걸어 둔 것이라 안에서는 뒤집혀 보인다.</summary>
        public static MeshData NeonSign(string word)
        {
            Paint tube = Paint.Of(1f, 0.28f, 0.33f, 0f, 0.4f).Glow(1f);
            var m = new MeshData();
            Vec3f[][] strokes = NeonScript.Strokes(word);
            for (int i = 0; i < strokes.Length; i++)
                m.Append(Shapes.Tube(strokes[i], k => 0.0115f, 10, false, tube));
            return m;
        }
    }

    /// <summary>네온 글자의 획. 한 획이 유리관 하나다. 단위는 m이고 글자 높이는 약 0.3 m, 전체를 가운데로 맞춘다.</summary>
    public static class NeonScript
    {
        public static Vec3f[][] Strokes(string word)
        {
            // 필기체 Pawn: 관 하나로 이어 쓴 획. 좌표는 (x, y) 글자 칸
            float[][] raw =
            {
                new[] { 0.05f, -0.10f, 0.10f, 0.20f, 0.17f, 0.62f, 0.22f, 0.98f, 0.10f, 0.86f, 0.20f, 1.04f, 0.46f, 1.08f, 0.60f, 0.88f, 0.52f, 0.62f, 0.30f, 0.52f, 0.17f, 0.56f },
                new[] { 0.98f, 0.42f, 0.84f, 0.50f, 0.70f, 0.36f, 0.68f, 0.12f, 0.80f, 0.00f, 0.94f, 0.14f, 1.00f, 0.46f, 0.98f, 0.12f, 1.08f, 0.00f, 1.20f, 0.14f,
                    1.28f, 0.46f, 1.28f, 0.14f, 1.38f, 0.00f, 1.50f, 0.16f, 1.56f, 0.46f, 1.57f, 0.16f, 1.68f, 0.00f, 1.80f, 0.18f, 1.84f, 0.46f, 1.96f, 0.40f },
                new[] { 2.02f, 0.46f, 2.05f, 0.20f, 2.03f, 0.00f, 2.10f, 0.28f, 2.24f, 0.47f, 2.36f, 0.38f, 2.36f, 0.14f, 2.46f, 0.00f, 2.60f, 0.10f, 2.72f, 0.26f },
                new[] { 0.02f, -0.26f, 0.70f, -0.20f, 1.50f, -0.24f, 2.30f, -0.18f, 2.76f, -0.08f },
            };
            const float unit = 0.30f;
            var strokes = new Vec3f[raw.Length][];
            for (int i = 0; i < raw.Length; i++)
            {
                var pts = new Vec3f[raw[i].Length / 2];
                for (int k = 0; k < pts.Length; k++) pts[k] = V3.Of(-(raw[i][k * 2] - 1.38f) * unit, (raw[i][k * 2 + 1] - 0.42f) * unit, 0f);
                strokes[i] = Shapes.Spline(pts, 8);
            }
            return strokes;
        }
    }
}
