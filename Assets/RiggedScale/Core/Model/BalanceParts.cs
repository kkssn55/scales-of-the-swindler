using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 보이는 저울의 치수. 계산에 쓰는 저울(ScaleGeometry)은 접시가 피벗 바로 아래 0.10 m에 붙어 있지만,
    /// 화면에서는 접시가 긴 사슬에 매달려 있다. 그래서 접시와 그 위의 물건을 전부 PanSink만큼 내려 그린다. 판정에는 영향이 없다.
    /// </summary>
    public static class StageGeometry
    {
        public const float PanSink = 0.165f;
        public const float TableY = -0.455f;            // 벨벳을 깐 테이블 윗면
        public const float HookX = ScaleGeometry.PanCenterX;
        public const float HookY = -0.020f;             // 사슬이 모이는 고리
        public const float PanFloorR = 0.129f;          // 3×3칸의 모서리(0.127)까지 들어간다
        public const float PanRimR = 0.147f;
        public const float PanRimH = 0.017f;
        public const float WindowZ = 1.62f;

        /// <summary>고리에서 접시 바닥까지 (m).</summary>
        public const float HangLength = HookY + ScaleGeometry.PanDrop + PanSink;

        /// <summary>
        /// 빔이 thetaDeg만큼 기울었을 때 접시 바닥의 가운데 (저울 좌표, m). 접시는 빔 끝의 고리에 사슬로 매달려 있고, 고리를 축으로 조금 기운다.
        /// side는 −1 보스 쪽, +1 플레이어 쪽.
        /// </summary>
        public static Vec3f PanFloor(int side, float thetaDeg, float tiltDeg)
        {
            float a = thetaDeg * V3.Deg, c = V3.Cos(a), s = V3.Sin(a), t = tiltDeg * V3.Deg;
            float x = side * HookX, y = HookY;
            return new Vec3f(x * c - y * s + V3.Sin(t) * HangLength, x * s + y * c - V3.Cos(t) * HangLength, 0f);
        }

        /// <summary>접시가 기우는 정도 (도). 사슬에 매달려 거의 수평이고, 빔이 크게 넘어가면 휘둘려 기운다.</summary>
        public static float PanTiltDeg(float thetaDeg)
        {
            float a = Math.Abs(thetaDeg);
            float k = V3.Step(4f, ScaleGeometry.HingeLimitDeg, a);
            return Math.Sign(thetaDeg) * (a * 0.12f + 13f * k);
        }
    }

    /// <summary>놋쇠 천칭의 부품: 받침, 기둥, 소용돌이 장식을 단 팔, 바늘과 눈금판의 틀, 접시와 사슬.</summary>
    public static class BalanceParts
    {
        static readonly Paint Brass = Paint.Of(0.83f, 0.61f, 0.29f, 1f, 0.30f);
        static readonly Paint Dark = Paint.Of(0.50f, 0.34f, 0.16f, 1f, 0.46f);

        /// <summary>높이에 따라 홈이 깊어지는 돋을새김: 홈은 어둡고 거칠게 칠한다.</summary>
        static Paint Relief(Paint top, float depth01)
        {
            return Paint.Lerp(top, Dark.Shade(0.6f), depth01).Cavity(1f - 0.75f * depth01);
        }

        /// <summary>진엔딩에서 날아가는 빔 조각: x로 count등분한 index번째를 한 변 1짜리 상자에 맞춘 것. size는 그 상자의 실제 크기, center는 빔에서의 자리.</summary>
        public static MeshData BeamSlice(int index, int count, out Vec3f center, out Vec3f size)
        {
            MeshData beam = Beam();
            Vec3f lo, hi;
            beam.Bounds(out lo, out hi);
            float from = lo.x + (hi.x - lo.x) * index / count, to = lo.x + (hi.x - lo.x) * (index + 1) / count;
            var part = new MeshData();
            var moved = new System.Collections.Generic.Dictionary<int, int>();
            for (int i = 0; i < beam.tri.Count; i += 3)
            {
                float x = (beam.pos[beam.tri[i]].x + beam.pos[beam.tri[i + 1]].x + beam.pos[beam.tri[i + 2]].x) / 3f;
                if (x < from || x >= to && index < count - 1) continue;
                for (int k = 0; k < 3; k++)
                {
                    int v = beam.tri[i + k], at;
                    if (!moved.TryGetValue(v, out at)) moved[v] = at = part.Add(beam.pos[v], beam.nrm[v], beam.uv[v], beam.paint[v]);
                    part.tri.Add(at);
                }
            }
            part.Bounds(out lo, out hi);
            center = V3.Lerp(lo, hi, 0.5f);
            size = V3.Sub(hi, lo);
            var unit = new MeshData();
            return unit.Append(part, Xform.Scale(1f / size.x, 1f / size.y, 1f / size.z) * Xform.Move(V3.Mul(center, -1f)));
        }

        // ───── 받침과 기둥 ─────

        public static MeshData Stand()
        {
            var m = new MeshData();
            float y0 = StageGeometry.TableY + 0.024f;
            // 받침: 겹겹이 쌓인 단과 배흘림. 배흘림에는 아칸서스 잎 여덟 장을 돋을새김하고, 아랫단에는 구슬 띠를 두른다
            var baseLow = Shapes.SmoothProfile(Shapes.Profile(
                0.000f, 0.000f, 0.098f, 0.000f, 0.104f, 0.004f, 0.104f, 0.011f, 0.097f, 0.015f, 0.092f, 0.020f,
                0.0945f, 0.025f, 0.0935f, 0.031f, 0.084f, 0.044f, 0.066f, 0.058f, 0.050f, 0.068f, 0.044f, 0.074f), 9, 0, 1, 2, 3, 4, 5, 6, 11);
            m.Append(Shapes.Lathe(baseLow, 208, Brass, 50f,
                (a, y) => 1f + 0.085f * Acanthus(a * 8f / V3.Tau, (y - 0.028f) / 0.040f),
                (a, y) => Relief(Brass, y < 0.027f || y > 0.069f ? 0f : V3.Step(0.55f, 0f, Acanthus(a * 8f / V3.Tau, (y - 0.028f) / 0.040f)))), Xform.Move(0f, y0, 0f));
            for (int i = 0; i < 40; i++)
            {
                float a = V3.Tau * i / 40f;
                m.Append(Shapes.Ball(0.0036f, 0.0036f, 0.0036f, 8, Brass), Xform.Move(V3.Cos(a) * 0.0985f, y0 + 0.0165f, V3.Sin(a) * 0.0985f));
            }
            // 발: 소용돌이와 사자 발 넷
            for (int i = 0; i < 4; i++)
            {
                Xform turn = Xform.RotY(45f + i * 90f);
                m.Append(Foot(), turn * Xform.Move(0f, StageGeometry.TableY, -0.098f));
            }

            // 기둥: 받침 위에서 피벗 아래까지. 매듭, 골이 진 몸통, 항아리, 목
            float y1 = y0 + 0.072f;
            var shaft = Shapes.SmoothProfile(Shapes.Profile(
                0.044f, 0.000f, 0.036f, 0.004f, 0.020f, 0.012f, 0.0165f, 0.020f, 0.026f, 0.028f, 0.0275f, 0.033f, 0.019f, 0.040f,
                0.0150f, 0.046f, 0.0185f, 0.060f, 0.0205f, 0.090f, 0.0190f, 0.130f, 0.0145f, 0.170f, 0.0125f, 0.186f, 0.0205f, 0.194f, 0.0215f, 0.199f, 0.0135f, 0.206f,
                0.0120f, 0.214f, 0.0190f, 0.236f, 0.0235f, 0.256f, 0.0190f, 0.276f, 0.0110f, 0.288f, 0.0105f, 0.296f, 0.0190f, 0.304f, 0.0200f, 0.309f, 0.0120f, 0.314f), 5, 0, 1, 24);
            m.Append(Shapes.Lathe(shaft, 48, Brass, 40f,
                (a, y) => 1f - 0.10f * Bulge(y, 0.050f, 0.178f) * V3.Step(0.55f, 1f, Math.Abs(V3.Cos(a * 6f))) - 0.07f * Bulge(y, 0.222f, 0.282f) * V3.Step(0.6f, 1f, Math.Abs(V3.Cos(a * 5f))),
                (a, y) => Relief(Brass, Bulge(y, 0.050f, 0.178f) * V3.Step(0.6f, 1f, Math.Abs(V3.Cos(a * 6f))) * 0.9f + Bulge(y, 0.222f, 0.282f) * V3.Step(0.65f, 1f, Math.Abs(V3.Cos(a * 5f))) * 0.8f)),
                Xform.Move(0f, y1, 0f));
            for (int i = 0; i < 6; i++)
                m.Append(Leaf(0.034f, 0.020f, 0.75f, Brass), Xform.RotY(i * 60f) * Xform.Move(0f, y1 + 0.202f, -0.0115f) * Xform.RotX(-78f));

            // 피벗을 감싸는 머리: 앞뒤로 난 굴대와 장미 무늬
            float head = y1 + 0.314f;
            m.Append(Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0.012f, 0f, 0.016f, 0.010f, 0.0225f, 0.022f, 0.0240f, 0.034f, 0.0200f, 0.046f, 0.0120f, 0.054f, 0.0080f, 0.060f), 4), 36, Brass),
                Xform.Move(0f, head, 0f));
            m.Append(Shapes.Lathe(Shapes.Profile(0f, -0.034f, 0.0085f, -0.034f, 0.0105f, -0.031f, 0.0105f, 0.031f, 0.0085f, 0.034f, 0f, 0.034f), 24, Brass, 30f), Xform.RotX(90f));
            m.Append(Rosette(0.0185f, 8), Xform.Move(0f, 0f, -0.0335f));

            // 머리 위로 뻗어 눈금판을 받치는 대: 바늘 뒤에 선다
            float z = 0.016f;
            m.Append(Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0.0070f, 0.030f, 0.0050f, 0.040f, 0.0042f, 0.070f, 0.0075f, 0.080f, 0.0042f, 0.090f, 0.0038f, 0.160f,
                0.0072f, 0.172f, 0.0040f, 0.184f, 0.0040f, 0.232f), 4), 20, Brass), Xform.Move(0f, 0f, z));
            for (int side = -1; side <= 1; side += 2)
            {
                // 눈금판 양옆을 받치는 소용돌이
                var path = Shapes.Spline(new[] { V3.Of(0f, 0.168f, z), V3.Of(0.022f, 0.186f, z), V3.Of(0.050f, 0.204f, z), V3.Of(0.066f, 0.230f, z), V3.Of(0.064f, 0.252f, z) }, 8);
                m.Append(Shapes.Tube(path, k => 0.0036f - 0.0012f * k, 10, false, Brass), Xform.Scale(side, 1f, 1f));
                m.Append(Volute(0.012f, 1.4f, 0.0026f, 0.0016f), Xform.Scale(side, 1f, 1f) * Xform.Move(0.030f, 0.204f, z) * Xform.RotZ(150f));
            }
            return m;
        }

        /// <summary>
        /// 둘레에 늘어선 잎의 돋을새김 (0 바탕, 1 잎의 가장 높은 곳). u는 잎 한 장을 1로 센 자리, v는 밑동 0에서 끝 1까지.
        /// 큰 잎 사이의 틈에는 작은 잎이 뒤에서 솟는다.
        /// </summary>
        static float Acanthus(float u, float v)
        {
            if (v <= 0f || v >= 1f) return 0f;
            float front = AcanthusLeaf(u - (float)Math.Floor(u) - 0.5f, v, 0.46f), back = AcanthusLeaf(u + 0.5f - (float)Math.Floor(u + 0.5f) - 0.5f, v, 0.34f);
            return Math.Max(front, back * 0.62f);
        }

        static float AcanthusLeaf(float x, float v, float half)
        {
            // 잎 가장자리는 다섯 갈래로 갈라지고, 갈래마다 잎맥이 가운데로 모인다
            float lobe = v * 5f + Math.Abs(x) * 2.2f, bite = Math.Abs(V3.Cos(lobe * V3.Pi));
            float edge = half * (float)Math.Pow(Math.Max(0f, V3.Sin(V3.Pi * V3.Clamp01(v * 0.86f + 0.12f))), 0.55) * (0.70f + 0.30f * (float)Math.Sqrt(bite));
            float inside = (edge - Math.Abs(x)) / half;
            if (inside <= 0f) return 0f;
            float round = V3.Step(0f, 0.22f, inside);
            float vein = 1f - 0.34f * V3.Step(0.42f, 0f, bite) * V3.Step(0f, 0.25f, Math.Abs(x) / half);
            float rib = 0.72f + 0.28f * V3.Step(0.14f, 0.02f, Math.Abs(x));
            return round * vein * rib * V3.Step(1.0f, 0.82f, v);
        }

        static float Bulge(float y, float from, float to)
        {
            if (y <= from || y >= to) return 0f;
            return V3.Sin(V3.Pi * (y - from) / (to - from));
        }

        static MeshData Foot()
        {
            // 앞을 보는 발: 발가락 넷과 뒤로 말린 다리
            MeshData m = Sculpt.Mesh(p =>
            {
                float d = Sculpt.Egg(p, V3.Of(0f, 0.012f, 0.004f), 0.015f, 0.012f, 0.017f);
                for (int i = 0; i < 4; i++)
                {
                    float x = (i - 1.5f) * 0.0078f;
                    d = Sculpt.Blend(d, Sculpt.Limb(p, V3.Of(x, 0.011f, -0.006f), V3.Of(x * 1.12f, 0.0055f, -0.018f), 0.0048f, 0.0044f), 0.004f);
                }
                d = Sculpt.Blend(d, Sculpt.Limb(p, V3.Of(0f, 0.016f, 0.010f), V3.Of(0f, 0.034f, 0.026f), 0.0105f, 0.0085f), 0.012f);
                return Math.Max(d, -p.y);
            }, V3.Of(-0.024f, -0.003f, -0.026f), V3.Of(0.024f, 0.046f, 0.040f), 0.0022f, (p, n) => Brass);
            m.Append(Volute(0.011f, 1.5f, 0.0040f, 0.0020f), Xform.Move(-0.012f, 0.026f, 0.004f) * Xform.RotY(90f));
            m.Append(Volute(0.011f, 1.5f, 0.0040f, 0.0020f), Xform.Move(0.012f, 0.026f, 0.004f) * Xform.RotY(90f));
            return m;
        }

        /// <summary>한 점으로 말려 들어가는 소용돌이 (xy 평면).</summary>
        public static MeshData Volute(float radius, float turns, float thick, float thin)
        {
            int n = (int)(turns * 22f);
            var path = new Vec3f[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float k = i / (float)n, a = k * turns * V3.Tau, r = radius * (float)Math.Pow(1f - k * 0.88f, 1.25);
                path[i] = V3.Of(V3.Cos(a) * r, V3.Sin(a) * r, 0f);
            }
            MeshData m = Shapes.Tube(path, k => V3.Mix(thick, thin, k), 10, false, Brass, 1.15f);
            m.Append(Shapes.Ball(thin * 2.0f, thin * 2.0f, thin * 2.0f, 12, Brass), Xform.Move(path[n]));
            return m;
        }

        /// <summary>끝이 말린 아칸서스 잎 한 장. 밑동이 원점, +y로 자라고 앞면이 −z를 본다.</summary>
        public static MeshData Leaf(float length, float width, float curl, Paint c)
        {
            return Shapes.Sheet(10, 16, (u, v) =>
            {
                float s = u * 2f - 1f;
                float lobes = 0.80f + 0.20f * Math.Abs(V3.Cos(v * V3.Pi * 3.5f));
                float w = width * 0.5f * (float)Math.Pow(Math.Max(0f, V3.Sin(V3.Pi * V3.Clamp01(0.12f + v * 0.88f))), 0.65) * lobes;
                float bend = curl * v * v * 1.7f;
                float y = length * (v - 0.25f * bend * v), z = -length * 0.30f * bend;
                float rib = (1f - Math.Abs(s)) * 0.10f * width * V3.Sin(V3.Pi * V3.Clamp01(v * 1.05f));
                float cup = s * s * 0.16f * width;
                return V3.Of(-s * w, y, z - rib + cup);
            }, (u, v) =>
            {
                float s = Math.Abs(u * 2f - 1f);
                float vein = Math.Abs(V3.Cos((v * 5f - s * 1.6f) * V3.Pi));
                return Relief(c, 0.75f * V3.Step(0.35f, 0.05f, vein) * (1f - s * 0.4f));
            }, 70f, true);
        }

        static MeshData Rosette(float radius, int petals)
        {
            MeshData m = Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(radius, 0f, radius, 0.003f, radius * 0.75f, 0.0065f, radius * 0.40f, 0.0055f, radius * 0.30f, 0.0085f, 0f, 0.0110f), 5, 0, 1), 64, Brass, 40f,
                (a, y) => 1f - (y < 0.0075f ? 0.10f * V3.Step(0.35f, 0f, Math.Abs(V3.Cos(a * petals * 0.5f))) : 0f),
                (a, y) => Relief(Brass, y < 0.0068f && y > 0.001f ? V3.Step(0.4f, 0.05f, Math.Abs(V3.Cos(a * petals * 0.5f))) : 0f));
            return new MeshData().Append(m, Xform.RotX(-90f));
        }

        // ───── 팔 ─────

        /// <summary>빔: 가운데 굴대에서 양쪽 고리까지 뻗은 팔. 등에는 물결치는 잎과 소용돌이가 붙어 있다.</summary>
        public static MeshData Beam()
        {
            var half = new MeshData();
            var spine = Shapes.Spline(new[] { V3.Of(0.010f, 0.000f, 0f), V3.Of(0.050f, 0.013f, 0f), V3.Of(0.105f, 0.021f, 0f), V3.Of(0.165f, 0.015f, 0f),
                V3.Of(0.220f, 0.003f, 0f), V3.Of(0.262f, -0.002f, 0f), V3.Of(0.292f, 0.004f, 0f) }, 10);
            half.Append(Shapes.Tube(spine, k => V3.Mix(0.0118f, 0.0060f, (float)Math.Pow(k, 0.8)), 16, false, Brass, 0.72f, null, true, 60f,
                (k, w) => Relief(Brass, 0.55f * V3.Step(0.94f, 1f, Math.Abs(V3.Sin(w))))));
            // 끝에서 위로 말리는 큰 소용돌이
            half.Append(Volute(0.0185f, 1.7f, 0.0062f, 0.0026f), Xform.Move(0.3005f, 0.0215f, 0f) * Xform.RotZ(-112f));
            // 등의 물결: 앞에서 뒤로 작아지는 소용돌이 셋
            Crest(half, 0.040f, 0.012f, 0.090f, 0.048f, 0.0150f, 0.0056f);
            Crest(half, 0.108f, 0.020f, 0.150f, 0.043f, 0.0120f, 0.0046f);
            Crest(half, 0.170f, 0.013f, 0.208f, 0.029f, 0.0095f, 0.0038f);
            // 배 쪽: 가운데로 말려 들어가는 소용돌이
            var belly = Shapes.Spline(new[] { V3.Of(0.150f, 0.010f, 0f), V3.Of(0.112f, -0.008f, 0f), V3.Of(0.072f, -0.020f, 0f), V3.Of(0.042f, -0.021f, 0f) }, 8);
            half.Append(Shapes.Tube(belly, k => V3.Mix(0.0030f, 0.0050f, k), 12, false, Brass, 0.9f));
            half.Append(Volute(0.0125f, 1.6f, 0.0050f, 0.0022f), Xform.Move(0.0405f, -0.0335f, 0f) * Xform.RotZ(88f));
            // 잎: 물결 사이를 메운다. 앞뒤로 한 장씩
            for (int face = -1; face <= 1; face += 2)
            {
                half.Append(Leaf(0.052f, 0.024f, 0.30f, Brass), Place(0.028f, 0.004f, face, -62f));
                half.Append(Leaf(0.050f, 0.021f, 0.30f, Brass), Place(0.092f, 0.018f, face, -84f));
                half.Append(Leaf(0.046f, 0.018f, 0.30f, Brass), Place(0.152f, 0.015f, face, -100f));
                half.Append(Leaf(0.040f, 0.015f, 0.30f, Brass), Place(0.208f, 0.004f, face, -96f));
                half.Append(Leaf(0.034f, 0.016f, 0.35f, Brass), Place(0.116f, -0.004f, face, 118f));
            }
            // 사슬이 걸리는 고리
            half.Append(Shapes.Torus(0.0085f, 0.0024f, 24, 10, Brass), Xform.Move(StageGeometry.HookX, -0.0105f, 0f) * Xform.RotX(90f));
            half.Append(Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0f, -0.0050f, 0.0045f, -0.0035f, 0.0070f, 0.0005f, 0.0050f, 0.0050f, 0f, 0.0070f), 4), 18, Brass), Xform.Move(StageGeometry.HookX, 0.0005f, 0f));

            var m = new MeshData().Append(half).Append(half, Xform.Scale(-1f, 1f, 1f));
            // 가운데: 굴대를 무는 원반과 바늘이 박히는 자리
            m.Append(Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0f, -0.0135f, 0.0215f, -0.0135f, 0.0240f, -0.0110f, 0.0250f, 0f, 0.0240f, 0.0110f, 0.0215f, 0.0135f, 0f, 0.0135f), 3, 0, 1, 5, 6), 40, Brass), Xform.RotX(90f));
            m.Append(Shapes.Torus(0.0190f, 0.0020f, 40, 8, Brass), Xform.Move(0f, 0f, -0.0140f) * Xform.RotX(90f));
            return m;
        }

        static Xform Place(float x, float y, int face, float deg)
        {
            // 잎의 앞면이 바깥(±z)을 보게 세우고, 자라는 방향을 팔을 따라 눕힌다
            Xform turn = Xform.RotZ(face < 0 ? deg : -deg);
            if (face > 0) turn = Xform.RotY(180f) * turn;
            return Xform.Move(x, y, face * 0.0068f) * turn;
        }

        static void Crest(MeshData m, float x0, float y0, float x1, float y1, float volute, float thick)
        {
            var path = Shapes.Spline(new[] { V3.Of(x0, y0, 0f), V3.Of(V3.Mix(x0, x1, 0.35f), V3.Mix(y0, y1, 0.70f), 0f), V3.Of(V3.Mix(x0, x1, 0.75f), y1, 0f), V3.Of(x1, y1 - volute * 0.10f, 0f) }, 8);
            m.Append(Shapes.Tube(path, k => V3.Mix(thick * 1.15f, thick, k), 12, false, Brass, 0.9f));
            m.Append(Volute(volute, 1.55f, thick, thick * 0.42f), Xform.Move(x1 + volute * 0.18f, y1 - volute * 1.08f, 0f) * Xform.Scale(1f, 1f, 1f) * Mirror(100f));
        }

        // 시계 방향으로 말리는 소용돌이 (Volute는 반시계 방향이다)
        static Xform Mirror(float deg) { return Xform.RotZ(deg) * Xform.Scale(1f, -1f, 1f); }

        /// <summary>바늘: 피벗에서 눈금까지. 끝은 화살촉이고 중간에 마름모가 있다.</summary>
        public static MeshData Needle()
        {
            var m = new MeshData();
            float len = ScaleDial.NeedleLength;
            Paint ivory = Paint.Of(1.0f, 0.88f, 0.60f, 1f, 0.22f).Glow(0.10f);
            m.Append(Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0.0052f, 0f, 0.0036f, len * 0.10f, 0.0026f, len * 0.45f, 0.0020f, len * 0.86f, 0.0012f, len * 0.93f), 4), 12, ivory));
            var tip = new[] { new Vec2f(0f, len), new Vec2f(0.0088f, len - 0.026f), new Vec2f(0f, len - 0.020f), new Vec2f(-0.0088f, len - 0.026f) };
            m.Append(Shapes.Plate(tip, 0.0040f, 0.0010f, Paint.Of(1f, 0.72f, 0.28f, 1f, 0.2f).Glow(0.6f)));
            var rhomb = new[] { new Vec2f(0f, len * 0.60f), new Vec2f(0.0068f, len * 0.545f), new Vec2f(0f, len * 0.49f), new Vec2f(-0.0068f, len * 0.545f) };
            m.Append(Shapes.Plate(rhomb, 0.0060f, 0.0016f, ivory));
            return m;
        }

        /// <summary>눈금판의 틀: 부채꼴 어두운 바탕, 놋쇠 테, 꼭대기의 장식과 루비 자리.</summary>
        public static MeshData DialFrame()
        {
            var m = new MeshData();
            const float inner = ScaleDial.DialRadius - 0.040f, outer = ScaleDial.OuterRadius + 0.010f, half = ScaleDial.RangeDeg + 3.2f;
            m.Append(Shapes.Plate(ArcOutline(inner, outer, half, 24), 0.0050f, 0.0010f, Paint.Of(0.045f, 0.038f, 0.036f, 0.1f, 0.38f)));
            var rim = new Vec3f[2 * 25];
            for (int i = 0; i <= 24; i++)
            {
                float a = V3.Mix(-half, half, i / 24f);
                rim[i] = ScaleDial.Point(a, outer);
                rim[49 - i] = ScaleDial.Point(a, inner);
            }
            m.Append(Shapes.Tube(rim, k => 0.0038f, 10, true, Brass, 1f, V3.Of(0f, 0f, 1f), false, 40f));
            // 꼭대기: 마주 보는 소용돌이와 그 사이의 둥근 자리
            for (int side = -1; side <= 1; side += 2)
            {
                m.Append(Volute(0.0150f, 1.5f, 0.0042f, 0.0020f), Xform.Scale(side, 1f, 1f) * Xform.Move(0.0225f, outer + 0.0120f, 0f) * Xform.RotZ(-120f));
                m.Append(Leaf(0.034f, 0.018f, 0.25f, Brass), Xform.Move(side * 0.004f, outer + 0.004f, -0.002f) * Xform.RotZ(-side * 26f));
                Vec3f end = ScaleDial.Point(side * half, (inner + outer) * 0.5f);
                m.Append(Volute(0.0115f, 1.4f, 0.0036f, 0.0018f), Xform.Move(end.x, end.y, 0f) * Xform.Scale(-side, 1f, 1f) * Xform.RotZ(20f));
            }
            m.Append(Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0.0105f, 0f, 0.0125f, 0.003f, 0.0105f, 0.007f, 0.0080f, 0.0055f, 0f, 0.0050f), 4, 0), 28, Brass), Xform.Move(0f, outer + 0.0200f, 0.002f) * Xform.RotX(-90f));
            return m;
        }

        /// <summary>눈금 띠의 한 구역: 각도 from부터 to까지의 부채꼴 조각. 가운데가 원점이 되게 옮기고, 상자 크기로 나눠 둔다.</summary>
        public static Vec2f[] ArcOutline(float inner, float outer, float halfDeg, int steps)
        {
            var p = new Vec2f[(steps + 1) * 2];
            for (int i = 0; i <= steps; i++)
            {
                Vec3f o = ScaleDial.Point(V3.Mix(halfDeg, -halfDeg, i / (float)steps), outer);
                Vec3f n = ScaleDial.Point(V3.Mix(-halfDeg, halfDeg, i / (float)steps), inner);
                p[i] = new Vec2f(o.x, o.y);
                p[steps + 1 + i] = new Vec2f(n.x, n.y);
            }
            return p;
        }

        // ───── 접시와 사슬 ─────

        /// <summary>접시. 칸이 놓이는 바닥이 y = 0이고 가운데가 원점이다. 바닥에는 칸을 가르는 금이 새겨져 있다.</summary>
        public static MeshData Pan()
        {
            const float f = StageGeometry.PanFloorR, r = StageGeometry.PanRimR, h = StageGeometry.PanRimH;
            var profile = Shapes.SmoothProfile(Shapes.Profile(
                0.000f, -0.0210f, 0.050f, -0.0205f, 0.092f, -0.0165f, 0.126f, -0.0060f, r - 0.002f, h - 0.006f, r + 0.0015f, h - 0.002f, r + 0.0005f, h + 0.0012f, r - 0.0030f, h,
                f + 0.0060f, 0.0035f, f, 0.0002f, 0.100f, 0f, 0.050f, 0f, 0f, 0f), 5, 0, 5, 6, 7, 9, 10, 11);
            // 바닥은 평평해서 윤이 나면 창의 네온이 통째로 비쳐 붉은 얼룩처럼 보인다: 물건에 닳은 바닥이라 거칠다
            Paint inside = Paint.Of(0.70f, 0.53f, 0.27f, 1f, 0.33f), outside = Paint.Of(0.60f, 0.42f, 0.20f, 1f, 0.34f), floor = Paint.Of(0.56f, 0.38f, 0.17f, 0.86f, 0.50f);
            var m = new MeshData();
            m.Append(Shapes.Lathe(profile, 80, Brass, 32f, null, (a, y) => y < h - 0.007f && y < -0.0002f ? outside : y < 0.0008f ? floor : inside));
            // 가운데에 새긴 둥근 무늬는 그늘로만 낸다. 칸을 가르는 금은 바닥에 얇게 얹는다
            Paint groove = Paint.Of(0.30f, 0.19f, 0.08f, 0.8f, 0.62f).Cavity(0.35f);
            for (int i = -1; i <= 1; i += 2)
            {
                m.Append(Shapes.Box(0.0016f, 0.0004f, 0.236f, 0f, groove), Xform.Move(i * ScaleGeometry.CellSize * 0.5f, 0.0003f, 0f));
                m.Append(Shapes.Box(0.236f, 0.0004f, 0.0016f, 0f, groove), Xform.Move(0f, 0.0003f, i * ScaleGeometry.CellSize * 0.5f));
            }
            for (int i = -1; i <= 1; i += 2)
            {
                m.Append(Shapes.Box(0.0010f, 0.0004f, 0.180f, 0f, groove), Xform.Move(i * ScaleGeometry.CellSize * 1.5f, 0.0003f, 0f));
                m.Append(Shapes.Box(0.180f, 0.0004f, 0.0010f, 0f, groove), Xform.Move(0f, 0.0003f, i * ScaleGeometry.CellSize * 1.5f));
            }
            for (int i = 0; i < ChainAngles.Length; i++)
            {
                // 사슬을 무는 고리와 귀
                float a = ChainAngles[i] * V3.Deg;
                Xform at = Xform.RotY(-ChainAngles[i]) * Xform.Move(r + 0.0010f, h - 0.002f, 0f);
                m.Append(Shapes.Ball(0.0055f, 0.0050f, 0.0055f, 12, Brass), at);
                m.Append(Shapes.Torus(0.0105f, 0.0019f, 22, 8, Brass), at * Xform.Move(0.0010f, 0.0070f, 0f) * Xform.RotZ(64f));
            }
            return m;
        }

        // 사슬이 걸리는 방향 (도, 플레이어 쪽 +x에서 보스 쪽 +z로): 앞을 비우고 양옆과 뒤에 건다
        static readonly float[] ChainAngles = { -14f, 90f, 194f };

        /// <summary>접시의 테에서 빔의 고리까지 잇는 사슬 세 줄. 접시와 같은 좌표(바닥이 y = 0)다.</summary>
        public static MeshData Chains()
        {
            var m = new MeshData();
            float top = ScaleGeometry.PanDrop + StageGeometry.PanSink + StageGeometry.HookY - 0.004f;
            for (int i = 0; i < ChainAngles.Length; i++)
            {
                float a = ChainAngles[i] * V3.Deg, r = StageGeometry.PanRimR + 0.0075f;
                var from = V3.Of(V3.Cos(a) * r, StageGeometry.PanRimH + 0.0125f, V3.Sin(a) * r);
                var to = V3.Of(V3.Cos(a) * 0.004f, top - 0.010f, V3.Sin(a) * 0.004f);
                m.Append(Shapes.Chain(from, to, 0.0150f, 0.0094f, 0.00165f, 18, 7, Paint.Of(0.74f, 0.53f, 0.25f, 1f, 0.34f)));
            }
            m.Append(Shapes.Link(0.022f, 0.0125f, 0.0021f, 22, 8, Brass), Xform.Move(0f, top - 0.003f, 0f) * Xform.RotY(90f));
            m.Append(Shapes.Ball(0.0058f, 0.0050f, 0.0058f, 14, Brass), Xform.Move(0f, top - 0.0135f, 0f));
            return m;
        }

        /// <summary>밑걸이 고리: 접시 밑에서 추 위까지. 상자 자리에 맞춰 한 변이 1인 크기로 만든다.</summary>
        public static MeshData Hanger()
        {
            var m = new MeshData();
            m.Append(Shapes.Rod(V3.Of(0f, 0.25f, 0f), V3.Of(0f, 0.5f, 0f), 0.42f, 12, Brass));
            m.Append(Shapes.Torus(0.30f, 0.11f, 18, 8, Brass), Xform.Move(0f, -0.10f, 0f) * Xform.RotX(90f));
            return m;
        }
    }
}
