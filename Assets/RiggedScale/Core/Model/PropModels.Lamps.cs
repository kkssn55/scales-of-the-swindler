using System;

namespace RiggedScale.Core
{
    // 보스의 불빛: 백열등, 성화, 배의 등불, 지하실의 알전구
    // 유리는 셰이더에서 불투명하게 그려지므로, 안쪽을 보는 껍질만 세운다: 앞벽은 컬링으로 사라지고 뒷벽 앞에 불이 보인다.
    public static partial class PropModels
    {
        // ───── 백열등 ─────

        static readonly Paint HeatLampEnamel = Paint.Of(0.055f, 0.215f, 0.135f, 0.15f, 0.24f), HeatLampChip = Paint.Of(0.30f, 0.25f, 0.21f, 0.9f, 0.55f),
            HeatLampSteel = Paint.Of(0.62f, 0.60f, 0.57f, 1f, 0.30f), HeatLampDark = Paint.Of(0.07f, 0.065f, 0.06f, 0.6f, 0.6f),
            HeatLampHot = Paint.Of(1f, 0.56f, 0.16f, 0f, 0.5f);

        /// <summary>
        /// 탁상용 백열등. 원점은 받침 바닥의 가운데, 높이 약 0.28. 전구는 (0, 0.24, −0.06)에서 −z 아래를 비춘다.
        /// 팔은 앞에서도 꺾인 모양이 읽히게 옆(+x)으로 접혀 있다.
        /// </summary>
        static MeshData MakeHeatLamp()
        {
            var m = new MeshData();
            // 무거운 받침: 두 단으로 부은 주철에 칠을 올리고 놋쇠 띠를 둘렀다
            m.Append(Shapes.Lathe(Shapes.Profile(0f, 0f, 0.0530f, 0f, 0.0555f, 0.0012f, 0.0560f, 0.0036f, 0.0560f, 0.0085f, 0.0545f, 0.0110f, 0.0520f, 0.0122f,
                0.0500f, 0.0124f, 0.0500f, 0.0142f, 0.0480f, 0.0160f, 0.0400f, 0.0196f, 0.0280f, 0.0232f, 0.0190f, 0.0262f, 0.0170f, 0.0290f), 28, HeatLampEnamel, 32f, null,
                (a, y) => HeatLampCoat(V3.Of(V3.Cos(a) * 0.05f, y, V3.Sin(a) * 0.05f), y > 0.0085f && y < 0.0115f ? 0.55f : 0f, y < 0.002f || (y > 0.0121f && y < 0.0143f) ? 0.3f : 1f)));
            m.Append(Shapes.Torus(0.0512f, 0.0013f, 30, 5, Paint.Brass), Xform.Move(0f, 0.0130f, 0f));
            m.Append(Shapes.Lathe(Shapes.Profile(0.0190f, 0.0268f, 0.0195f, 0.0290f, 0.0180f, 0.0310f, 0.0095f, 0.0325f, 0.0085f, 0.0400f, 0f, 0.0400f), 16, Paint.Brass, 30f));
            // 앞쪽의 똑딱 스위치
            Xform sw = Xform.Move(0f, 0.0188f, -0.0385f) * Xform.RotX(-22f);
            m.Append(Shapes.Lathe(Shapes.Profile(0.0088f, -0.003f, 0.0088f, 0.0010f, 0.0076f, 0.0020f, 0.0050f, 0.0020f, 0.0044f, 0.0010f, 0f, 0.0010f), 14, Paint.Brass, 30f), sw);
            m.Append(Shapes.Rod(V3.Zero, V3.Of(0.0022f, 0.0098f, -0.0018f), 0.0021f, 6, HeatLampSteel), sw);
            m.Append(Shapes.Ball(0.0030f, 0.0030f, 0.0030f, 8, HeatLampSteel), sw * Xform.Move(0.0023f, 0.0104f, -0.0019f));
            for (int s = -1; s <= 1; s += 2)
                m.Append(Shapes.Ball(0.0030f, 0.0018f, 0.0030f, 8, Paint.Brass), Xform.Move(s * 0.0300f, 0.0226f, -0.0060f));

            // 두 마디 팔: 나란한 막대 한 쌍씩, 마디마다 나비너트
            Vec3f root = V3.Of(0f, 0.0440f, 0.0060f), elbow = V3.Of(0.0720f, 0.1560f, 0.0340f), head = V3.Of(0f, 0.2520f, 0.0140f);
            Vec3f axis = V3.Norm(V3.Cross(V3.Sub(elbow, root), V3.Sub(head, root)));
            if (axis.z > 0f) axis = V3.Mul(axis, -1f);
            HeatLampArm(m, root, elbow, axis, 0.0062f);
            HeatLampArm(m, elbow, head, axis, 0.0052f);
            HeatLampJoint(m, root, axis, 0.0105f);
            HeatLampJoint(m, elbow, axis, 0.0125f);
            HeatLampJoint(m, head, axis, 0.0085f);

            // 천을 감은 전선이 팔을 따라 늘어진다
            Vec3f[] cord = Shapes.Spline(new[] { V3.Of(0.0060f, 0.0240f, 0.0220f), V3.Of(0.0340f, 0.0500f, 0.0420f), V3.Of(0.0830f, 0.1160f, 0.0500f), V3.Of(0.0930f, 0.1680f, 0.0480f),
                V3.Of(0.0620f, 0.2200f, 0.0420f), V3.Of(0.0220f, 0.2760f, 0.0300f), V3.Of(0f, 0.2700f, 0.0020f) }, 5);
            m.Append(Shapes.Tube(cord, k => 0.0019f, 5, false, Paint.Black, 1f, null, true, 60f,
                (k, w) => (int)(k * 84f + w * 0.95f) % 2 == 0 ? Paint.Fuzzy(0.34f, 0.23f, 0.10f) : Paint.Fuzzy(0.10f, 0.065f, 0.04f)));

            // 갓: 이 좌표계는 전구가 원점이고 +y가 갓의 꽁무니다
            Xform hood = Xform.Move(0f, 0.2400f, -0.0600f) * Xform.YTo(V3.Of(0f, 0.469f, 0.883f));
            m.Append(HeatLampHood(), hood);
            return m;
        }

        // 법랑: 모서리(edge)는 까져서 쇠가 보이고 넓은 곳은 군데군데 얼룩진다
        static Paint HeatLampCoat(Vec3f p, float edge, float open)
        {
            float n = Noise.Fbm(p.x * 170f + 5f, p.y * 170f, p.z * 170f, 3);
            return Paint.Lerp(HeatLampEnamel, HeatLampChip, V3.Step(0.72f - edge * 0.38f, 0.78f - edge * 0.38f, n)).Cavity(open);
        }

        // 팔 한 마디: 막대 둘, 가운데 이음쇠, 그 위로 당겨진 용수철
        static void HeatLampArm(MeshData m, Vec3f a, Vec3f b, Vec3f axis, float half)
        {
            Vec3f dir = V3.Norm(V3.Sub(b, a)), side = V3.Cross(axis, dir);
            float len = V3.Dist(a, b);
            for (int s = -1; s <= 1; s += 2)
                m.Append(Shapes.Rod(V3.Mad(a, side, s * half), V3.Mad(b, side, s * half), 0.0027f, 6, Paint.Brass));
            Vec3f low = V3.Mad(a, dir, len * 0.17f), high = V3.Mad(a, dir, len * 0.80f);
            foreach (Vec3f p in new[] { low, high })
                m.Append(Shapes.Rod(V3.Mad(p, side, -half - 0.0032f), V3.Mad(p, side, half + 0.0032f), 0.0032f, 6, Paint.Brass));
            // 앞으로 살짝 띄워 막대에 묻히지 않게 한다
            low = V3.Mad(low, axis, 0.0030f);
            high = V3.Mad(high, axis, 0.0030f);
            const int turns = 8, per = 6;
            var path = new Vec3f[turns * per + 1];
            for (int i = 0; i < path.Length; i++)
            {
                float w = V3.Tau * i / per;
                path[i] = V3.Mad(V3.Mad(V3.Lerp(low, high, 0.06f + 0.88f * i / (path.Length - 1f)), side, V3.Cos(w) * 0.0037f), axis, V3.Sin(w) * 0.0037f);
            }
            m.Append(Shapes.Tube(path, 0.0011f, 3, false, Paint.Of(0.78f, 0.74f, 0.66f, 1f, 0.26f)));
        }

        // 마디: 두툼한 원반과 놋쇠 나비너트
        static void HeatLampJoint(MeshData m, Vec3f at, Vec3f axis, float r)
        {
            Xform x = Xform.Move(at) * Xform.YTo(axis);
            m.Append(Shapes.Lathe(Shapes.Profile(0f, -0.0052f, r, -0.0050f, r, 0.0040f, r * 0.88f, 0.0054f, r * 0.60f, 0.0054f, r * 0.55f, 0.0048f, r * 0.42f, 0.0048f,
                r * 0.40f, 0.0085f, r * 0.28f, 0.0100f, 0f, 0.0100f), 12, HeatLampEnamel, 32f, null,
                (a, y) => y > 0.0047f && y < 0.0050f ? HeatLampDark.Cavity(0.3f) : (y > 0.005f ? Paint.Brass : HeatLampCoat(V3.Of(at.x + a * 0.01f, y, at.z), 0.3f, 1f))), x);
            for (int s = -1; s <= 1; s += 2)
                m.Append(Shapes.Box(r * 0.62f, 0.0046f, 0.0018f, 0f, Paint.Brass), x * Xform.RotY(28f) * Xform.Move(s * r * 0.52f, 0.0095f, 0f) * Xform.RotZ(s * 24f));
        }

        // 갓과 그 안의 전구
        static MeshData HeatLampHood()
        {
            var m = new MeshData();
            // 바깥: 말아 접은 입술, 원뿔, 눌러 만든 마디, 통풍 구멍이 뚫린 통, 둥근 뚜껑
            m.Append(Shapes.Lathe(Shapes.Profile(0.0500f, -0.0238f, 0.0518f, -0.0244f, 0.0532f, -0.0232f, 0.0532f, -0.0214f, 0.0516f, -0.0202f, 0.0502f, -0.0190f, 0.0440f, -0.0080f, 0.0385f, 0.0010f,
                0.0376f, 0.0018f, 0.0370f, 0.0040f, 0.0300f, 0.0150f, 0.0236f, 0.0245f, 0.0226f, 0.0262f, 0.0232f, 0.0276f, 0.0232f, 0.0292f, 0.0218f, 0.0300f, 0.0214f, 0.0306f, 0.0210f, 0.0480f,
                0.0222f, 0.0490f, 0.0222f, 0.0508f, 0.0205f, 0.0530f, 0.0150f, 0.0580f, 0.0075f, 0.0608f), 30, HeatLampEnamel, 34f, null,
                (a, y) =>
                {
                    float edge = y < -0.0195f ? 0.62f : (y > 0.0480f && y < 0.0515f ? 0.45f : 0.05f);
                    return HeatLampCoat(V3.Of(V3.Cos(a) * 0.04f, y, V3.Sin(a) * 0.04f), edge, y > 0.0255f && y < 0.0265f || y > 0.0299f && y < 0.0308f ? 0.35f : 1f);
                }));
            // 안쪽: 흰 법랑이 전구 빛을 받아 달아오른다
            m.Append(Shapes.Lathe(Shapes.Profile(0f, 0.0240f, 0.0200f, 0.0236f, 0.0270f, 0.0150f, 0.0340f, 0.0040f, 0.0415f, -0.0080f, 0.0470f, -0.0175f, 0.0500f, -0.0238f), 30, HeatLampHot, 60f, null,
                (a, y) =>
                {
                    float near = V3.Step(-0.0240f, 0.0160f, y);
                    return Paint.Of(1f, 0.50f + 0.14f * near, 0.16f + 0.10f * near, 0f, 0.35f).Glow(0.16f + 1.5f * near * near);
                }));
            // 통풍 구멍: 새어 나오는 빛
            for (int i = 0; i < 12; i++)
            {
                Xform at = Xform.RotY(i * 30f + 15f) * Xform.Move(0f, 0.0393f, -0.0211f);
                m.Append(Shapes.Box(0.0052f, 0.0132f, 0.0016f, 0f, HeatLampDark), at);
                m.Append(Shapes.Box(0.0028f, 0.0104f, 0.0016f, 0f, HeatLampHot.Glow(2.6f)), at * Xform.Move(0f, 0f, -0.0004f));
            }
            // 전구: 배는 하얗게 타고 목으로 갈수록 붉다
            m.Append(Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0f, -0.0240f, 0.0100f, -0.0208f, 0.0172f, -0.0110f, 0.0180f, -0.0030f, 0.0120f, 0.0080f, 0.0085f, 0.0150f), 2), 18, HeatLampHot, 80f, null,
                (a, y) => Paint.Lerp(Paint.Of(1f, 0.80f, 0.46f, 0f, 0.2f).Glow(5.5f), Paint.Of(1f, 0.40f, 0.09f, 0f, 0.3f).Glow(1.6f), V3.Step(-0.006f, 0.014f, y))));
            m.Append(Shapes.Lathe(Shapes.Profile(0.0092f, 0.0136f, 0.0102f, 0.0150f, 0.0092f, 0.0164f, 0.0102f, 0.0180f, 0.0092f, 0.0196f, 0.0092f, 0.0236f), 12, Paint.Brass, 50f));
            // 꽁무니를 팔에 잇는 목과 손잡이
            m.Append(Shapes.Rod(V3.Of(0f, 0.0560f, 0f), V3.Of(0f, 0.0760f, -0.0010f), 0.0052f, 10, Paint.Brass));
            m.Append(Shapes.Lathe(Shapes.Profile(0f, 0.0600f, 0.0082f, 0.0602f, 0.0090f, 0.0616f, 0.0082f, 0.0634f, 0f, 0.0634f), 16, Paint.Brass, 30f));
            return m;
        }

        // ───── 성화 ─────

        static readonly Paint HolyFireBrass = Paint.Of(0.80f, 0.57f, 0.25f, 1f, 0.34f), HolyFireSoot = Paint.Of(0.13f, 0.09f, 0.065f, 0.7f, 0.68f),
            HolyFireIron = Paint.Of(0.20f, 0.17f, 0.16f, 1f, 0.45f);

        /// <summary>
        /// 성화를 담은 놋쇠 화로. 원점은 바닥 가운데, 지름 약 0.09, 높이 약 0.07 (앞의 십자가 끝). 불꽃은 따로 그린다.
        /// 테두리에는 가시관이 얹혀 있고, 십자가 넷 사이로 사슬이 늘어진다. 불씨의 윗면은 y = 0.056 근처다.
        /// </summary>
        static MeshData MakeHolyFire()
        {
            var m = new MeshData();
            // 그릇: 아래는 꽃잎처럼 골이 지고 위는 매끈한 띠
            m.Append(Shapes.Lathe(Shapes.Profile(0f, 0.0140f, 0.0125f, 0.0160f, 0.0110f, 0.0178f, 0.0170f, 0.0196f, 0.0245f, 0.0230f, 0.0305f, 0.0275f, 0.0338f, 0.0325f, 0.0344f, 0.0348f,
                0.0362f, 0.0356f, 0.0353f, 0.0374f, 0.0366f, 0.0470f, 0.0385f, 0.0482f, 0.0405f, 0.0492f, 0.0408f, 0.0508f, 0.0392f, 0.0520f, 0.0366f, 0.0520f,
                0.0340f, 0.0450f), 36, HolyFireBrass, 36f,
                (a, y) => 1f + 0.055f * Math.Abs(V3.Sin(a * 4.5f)) * V3.Step(0.0178f, 0.0240f, y) * V3.Step(0.0345f, 0.0310f, y),
                (a, y) =>
                {
                    float groove = y < 0.034f && y > 0.018f ? V3.Step(0.45f, 0f, Math.Abs(V3.Sin(a * 4.5f))) : 0f;
                    float smoke = V3.Step(0.42f, 0.70f, Noise.Fbm(V3.Cos(a) * 4f + 9f, y * 110f, V3.Sin(a) * 4f, 3) + V3.Step(0.040f, 0.052f, y) * 0.15f);
                    Paint c = Paint.Lerp(HolyFireBrass, HolyFireSoot, Math.Max(groove * 0.85f, smoke * 0.55f));
                    return c.Cavity(1f - 0.7f * groove - (y > 0.0368f && y < 0.0380f ? 0.5f : 0f));
                }));
            // 바닥의 불: 숯 사이로만 보인다
            m.Append(Shapes.Lathe(Shapes.Profile(0.0350f, 0.0462f, 0f, 0.0476f), 20, Paint.Of(1f, 0.30f, 0.05f, 0f, 0.9f).Glow(3.2f)));
            // 숯: 한가운데가 높게 쌓인다. 타다 남은 껍질의 틈이 벌겋다
            var rng = new XorShift32(7711u);
            for (int i = 0; i < 14; i++)
            {
                float turn = i * 2.39996f, far = i == 0 ? 0f : 0.0305f * (float)Math.Sqrt((i + 0.2f) / 14f), size = 0.0066f + rng.NextFloat() * 0.0024f, seed = i * 3.7f;
                MeshData coal = Shapes.Ball(1f, 0.78f, 0.86f, 9, HolyFireSoot).Warp(p => V3.Mul(p, 0.72f + 0.62f * Noise.At(p.x * 1.5f + seed, p.y * 1.5f + 4f, p.z * 1.5f))).Smooth(24f);
                Xform at = Xform.Move(V3.Cos(turn) * far, 0.0515f - far * 0.10f, V3.Sin(turn) * far) * Xform.RotY(rng.NextFloat() * 360f) * Xform.RotX(rng.NextFloat() * 60f) * Xform.Scale(size);
                m.Append(new MeshData().Append(coal, at).Repaint((p, n, c) =>
                {
                    float vein = V3.Step(0.50f, 0.66f, Noise.Fbm(p.x * 260f + 2f, p.y * 260f, p.z * 260f, 2)), low = V3.Step(0.0530f, 0.0475f, p.y);
                    float hot = V3.Clamp01(Math.Max(vein, low));
                    return Paint.Lerp(Paint.Of(0.055f, 0.045f, 0.045f, 0f, 0.85f), Paint.Of(1f, 0.33f, 0.055f, 0f, 0.8f).Glow(5f), hot);
                }));
            }

            // 가시관: 두 줄기가 서로 감기고 가시가 바깥과 위로 뻗는다
            for (int k = 0; k < 2; k++)
            {
                float phase = k * V3.Pi;
                var vine = new Vec3f[42];
                for (int i = 0; i < vine.Length; i++)
                {
                    float a = V3.Tau * i / vine.Length, w = a * 9f + phase, r = 0.0398f + 0.0017f * V3.Cos(w);
                    vine[i] = V3.Of(V3.Cos(a) * r, 0.0536f + 0.0017f * V3.Sin(w), V3.Sin(a) * r);
                }
                m.Append(Shapes.Tube(vine, 0.0015f, 4, true, HolyFireIron));
            }
            for (int i = 0; i < 18; i++)
            {
                float a = V3.Tau * (i + 0.5f) / 18f, up = i % 2 == 0 ? 1.1f : 0.25f;
                Vec3f from = V3.Of(V3.Cos(a) * 0.0400f, 0.0538f, V3.Sin(a) * 0.0400f), lean = V3.Of(-V3.Sin(a) * 0.6f, 0f, V3.Cos(a) * 0.6f);
                Vec3f dir = V3.Norm(V3.Of(V3.Cos(a) + lean.x, up, V3.Sin(a) + lean.z));
                m.Append(Shapes.Lathe(Shapes.Profile(0.0013f, 0f, 0.0008f, 0.0030f, 0f, 0.0072f), 5, HolyFireIron, 70f, null,
                    (w, y) => Paint.Lerp(HolyFireIron, Paint.Brass, y / 0.0072f)), Xform.Move(from) * Xform.YTo(dir));
            }

            // 발 셋: 하나는 뒤, 둘은 앞 양옆. 무릎이 불거지고 발끝이 말린다
            for (int i = 0; i < 3; i++)
            {
                Xform at = Xform.RotY(i * 120f);
                Vec3f[] leg = Shapes.Spline(new[] { V3.Of(0f, 0.0235f, 0.0200f), V3.Of(0f, 0.0240f, 0.0330f), V3.Of(0f, 0.0150f, 0.0385f), V3.Of(0f, 0.0060f, 0.0330f), V3.Of(0f, 0.0032f, 0.0390f) }, 3);
                m.Append(Shapes.Tube(leg, k => 0.0046f - 0.0020f * V3.Sin(k * V3.Pi * 0.72f), 6, false, HolyFireBrass, 1f, V3.Of(1f, 0f, 0f)), at);
                m.Append(Shapes.Ball(0.0052f, 0.0036f, 0.0056f, 8, HolyFireBrass), at * Xform.Move(0f, 0.0036f, 0.0392f));
                for (int s = -1; s <= 1; s++)
                    m.Append(Shapes.Ball(0.0018f, 0.0020f, 0.0034f, 6, HolyFireBrass), at * Xform.Move(s * 0.0033f, 0.0022f, 0.0428f - Math.Abs(s) * 0.0012f));
            }
            // 발을 묶는 아래쪽 고리와 매달린 방울
            m.Append(Shapes.Torus(0.0325f, 0.0012f, 24, 4, HolyFireIron), Xform.Move(0f, 0.0085f, 0f));
            m.Append(Shapes.Lathe(Shapes.Profile(0f, 0.0042f, 0.0032f, 0.0062f, 0.0042f, 0.0090f, 0.0026f, 0.0120f, 0.0050f, 0.0142f, 0f, 0.0142f), 10, HolyFireBrass, 50f));

            // 십자가 넷과 그 사이의 사슬. 앞의 것이 가장 크다
            for (int i = 0; i < 4; i++)
            {
                Xform at = Xform.RotY(i * 90f);
                float k = i == 0 ? 1f : 0.62f;
                m.Append(HolyFireCross(k), at * Xform.Move(0f, i == 0 ? 0.0490f : 0.0440f, -0.0412f) * Xform.RotX(-4f));
                if (i == 0) m.Append(Shapes.Ball(0.0021f, 0.0021f, 0.0016f, 8, Paint.Of(0.60f, 0.015f, 0.045f, 0f, 0.08f).Glow(0.25f)), at * Xform.Move(0f, 0.0532f, -0.0434f));
                // 늘어진 사슬: 고리마다 엇갈려 선다
                const int links = 6;
                MeshData link = Shapes.Link(0.0128f, 0.0066f, 0.0011f, 8, 4, HolyFireBrass);
                for (int j = 0; j < links; j++)
                {
                    Vec3f a = HolyFireSwag(i, j / (float)links), b = HolyFireSwag(i, (j + 1f) / links);
                    m.Append(link, Xform.Move(V3.Lerp(a, b, 0.5f)) * Xform.YTo(V3.Sub(b, a)) * Xform.RotY(j % 2 == 0 ? 20f : 105f));
                }
            }
            return m;
        }

        // 십자가 사이에 늘어진 사슬의 길
        static Vec3f HolyFireSwag(int side, float k)
        {
            float a = (-90f + side * 90f + 90f * k) * V3.Deg, sag = 4f * k * (1f - k), r = 0.0405f - 0.0010f * sag;
            return V3.Of(V3.Cos(a) * r, 0.0415f - 0.0125f * sag, V3.Sin(a) * r);
        }

        /// <summary>끝이 벌어진 십자가 (xy 평면, 앞면 −z). 가운데는 가로대 자리이고 k는 크기.</summary>
        static MeshData HolyFireCross(float k)
        {
            float a = 0.0021f * k, f = 0.0042f * k, up = 0.0125f * k, side = 0.0112f * k, low = 0.0200f * k, lift = 0.0042f * k;
            // 중심을 가로대에 두고 시계 방향으로 돈다
            var o = new[]
            {
                new Vec2f(-f, lift + up), new Vec2f(f, lift + up), new Vec2f(a, lift + a), new Vec2f(side, lift + f), new Vec2f(side, lift - f), new Vec2f(a, lift - a),
                new Vec2f(f, lift - low), new Vec2f(-f, lift - low), new Vec2f(-a, lift - a), new Vec2f(-side, lift - f), new Vec2f(-side, lift + f), new Vec2f(-a, lift + a),
            };
            return Shapes.Plate(o, 0.0034f, 0.0008f * k, Paint.Gold);
        }

        // ───── 배의 등불 ─────

        static readonly Paint CabinLampBrass = Paint.Of(0.78f, 0.55f, 0.24f, 1f, 0.33f), CabinLampGreen = Paint.Of(0.16f, 0.36f, 0.29f, 0.25f, 0.80f);

        /// <summary>배의 등불. 원점은 매단 고리이고 아래(−y)로 0.16쯤 내려온다. 불꽃은 y = −0.095 근처, 폭은 약 0.09.</summary>
        static MeshData MakeCabinLamp()
        {
            var m = new MeshData();
            // 고리와 손잡이 활
            m.Append(Shapes.Torus(0.0088f, 0.0019f, 18, 6, CabinLampBrass), Xform.Move(0f, -0.0070f, 0f) * Xform.RotX(90f));
            Vec3f[] bail = Shapes.Spline(new[] { V3.Of(-0.0270f, -0.0500f, 0f), V3.Of(-0.0265f, -0.0330f, 0f), V3.Of(-0.0140f, -0.0190f, 0f), V3.Of(0f, -0.0160f, 0f), V3.Of(0.0140f, -0.0190f, 0f),
                V3.Of(0.0265f, -0.0330f, 0f), V3.Of(0.0270f, -0.0500f, 0f) }, 4);
            m.Append(Shapes.Tube(bail, 0.0017f, 5, false, Paint.Steel));
            // 갓: 굴뚝 뚜껑, 바람구멍 띠, 넓은 처마
            m.Append(Shapes.Lathe(Shapes.Profile(0.0300f, -0.0590f, 0.0385f, -0.0590f, 0.0405f, -0.0580f, 0.0405f, -0.0560f, 0.0385f, -0.0545f, 0.0330f, -0.0520f, 0.0255f, -0.0465f, 0.0215f, -0.0425f,
                0.0200f, -0.0415f, 0.0195f, -0.0340f, 0.0245f, -0.0335f, 0.0252f, -0.0322f, 0.0240f, -0.0308f, 0.0180f, -0.0272f, 0.0100f, -0.0240f, 0.0050f, -0.0230f, 0.0042f, -0.0205f, 0f, -0.0200f),
                28, CabinLampBrass, 34f, null, (a, y) => CabinLampAge(a, y, y > -0.0416f && y < -0.0339f ? 0.45f : 1f)));
            for (int i = 0; i < 12; i++)
                m.Append(Shapes.Ball(0.0026f, 0.0024f, 0.0009f, 6, Paint.Of(1f, 0.42f, 0.10f, 0f, 0.6f).Glow(1.4f)), Xform.RotY(i * 30f + 15f) * Xform.Move(0f, -0.0378f, -0.0196f));

            // 아래: 기름통과 받침 테
            m.Append(Shapes.Lathe(Shapes.Profile(0f, -0.1600f, 0.0330f, -0.1600f, 0.0350f, -0.1588f, 0.0350f, -0.1565f, 0.0325f, -0.1550f, 0.0318f, -0.1535f, 0.0345f, -0.1480f, 0.0350f, -0.1420f, 0.0330f, -0.1360f,
                0.0325f, -0.1340f, 0.0395f, -0.1328f, 0.0405f, -0.1315f, 0.0405f, -0.1292f, 0.0390f, -0.1280f, 0.0300f, -0.1272f, 0.0140f, -0.1262f, 0f, -0.1262f), 28, CabinLampBrass, 34f, null,
                (a, y) => CabinLampAge(a, y, y < -0.1530f && y > -0.1556f || y > -0.1362f && y < -0.1335f ? 0.3f : 1f)));
            // 심지 조절 손잡이와 기름 마개
            m.Append(Shapes.Rod(V3.Of(0f, -0.1440f, -0.0320f), V3.Of(0f, -0.1440f, -0.0430f), 0.0016f, 8, Paint.Steel));
            m.Append(Shapes.Lathe(Shapes.Profile(0f, 0f, 0.0062f, 0f, 0.0072f, 0.0010f, 0.0072f, 0.0030f, 0.0062f, 0.0040f, 0f, 0.0040f), 24, Paint.Brass, 30f,
                (a, y) => 1f + 0.07f * V3.Cos(a * 12f)), Xform.Move(0f, -0.1440f, -0.0405f) * Xform.RotX(-90f));
            // 심지통과 불꽃
            m.Append(Shapes.Lathe(Shapes.Profile(0.0140f, -0.1264f, 0.0145f, -0.1235f, 0.0100f, -0.1205f, 0.0078f, -0.1180f, 0.0082f, -0.1140f, 0.0040f, -0.1125f, 0f, -0.1125f), 18, CabinLampBrass, 40f));
            MeshData flame = Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0f, -0.1135f, 0.0062f, -0.1090f, 0.0084f, -0.1030f, 0.0060f, -0.0920f, 0.0026f, -0.0820f, 0f, -0.0745f), 3), 12, Paint.White, 90f, null, (a, y) =>
            {
                Paint c = Paint.Lerp(Paint.Of(0.55f, 0.45f, 0.85f, 0f, 0.5f).Glow(1.5f), Paint.Of(1f, 0.80f, 0.42f, 0f, 0.5f).Glow(6.5f), V3.Step(-0.1125f, -0.1060f, y));
                return Paint.Lerp(c, Paint.Of(1f, 0.43f, 0.09f, 0f, 0.5f).Glow(4f), V3.Step(-0.0980f, -0.0780f, y));
            });
            m.Append(flame.Warp(p => V3.Of(p.x + 0.0018f * V3.Sin((p.y + 0.1135f) * 130f), p.y, p.z * 0.75f)).Smooth(90f));

            // 유리통: 안쪽만 보는 벽. 불꽃 높이에서 은은히 물든다
            MeshData glass = Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0.0270f, -0.1275f, 0.0310f, -0.1160f, 0.0325f, -0.0980f, 0.0310f, -0.0760f, 0.0275f, -0.0590f), 2), 24, Paint.White, 80f, null, (a, y) =>
            {
                float near = V3.Step(0.030f, 0f, Math.Abs(y + 0.098f));
                return Paint.Clear(0.44f, 0.31f, 0.18f, 0.08f).Glow(0.20f * near * near);
            });
            m.Append(LampInside(glass));
            LampGlint(m, 0.0322f, -0.1130f, -0.0730f, -112f, 0.0009f);

            // 창살: 배가 부른 세로 여섯, 가로 둘. 정면은 불꽃이 보이게 비운다
            for (int i = 0; i < 6; i++)
            {
                Xform at = Xform.RotY(i * 60f + 30f);
                Vec3f[] bar = Shapes.Spline(new[] { V3.Of(0f, -0.1300f, -0.0365f), V3.Of(0f, -0.1190f, -0.0400f), V3.Of(0f, -0.0950f, -0.0415f), V3.Of(0f, -0.0700f, -0.0395f), V3.Of(0f, -0.0565f, -0.0355f) }, 2);
                m.Append(Shapes.Tube(bar, 0.0016f, 5, false, CabinLampBrass), at);
                m.Append(Shapes.Ball(0.0027f, 0.0020f, 0.0027f, 6, Paint.Brass), at * Xform.Move(0f, -0.1284f, -0.0365f));
            }
            m.Append(Shapes.Torus(0.0424f, 0.0014f, 30, 5, CabinLampBrass), Xform.Move(0f, -0.1100f, 0f));
            m.Append(Shapes.Torus(0.0422f, 0.0014f, 30, 5, CabinLampBrass), Xform.Move(0f, -0.0800f, 0f));
            // 활이 걸리는 귀
            for (int s = -1; s <= 1; s += 2)
                m.Append(Shapes.Ball(0.0036f, 0.0036f, 0.0036f, 8, Paint.Brass), Xform.Move(s * 0.0275f, -0.0490f, 0f));
            return m;
        }

        // 바닷바람에 삭은 놋쇠: 틈에는 푸른 녹이 앉는다
        static Paint CabinLampAge(float a, float y, float open)
        {
            float n = Noise.Fbm(V3.Cos(a) * 3.5f + 5f, y * 90f, V3.Sin(a) * 3.5f, 3);
            return Paint.Lerp(CabinLampBrass, CabinLampGreen, V3.Step(0.56f, 0.70f, n + (1f - open) * 0.25f) * 0.75f).Cavity(open);
        }

        // 껍질을 뒤집는다: 안쪽 면만 남아 유리 너머가 보인다
        static MeshData LampInside(MeshData shell)
        {
            var m = new MeshData();
            for (int i = 0; i < shell.VertexCount; i++) m.Add(shell.pos[i], V3.Mul(shell.nrm[i], -1f), shell.uv[i], shell.paint[i]);
            for (int i = 0; i < shell.tri.Count; i += 3) m.Tri(shell.tri[i], shell.tri[i + 2], shell.tri[i + 1]);
            return m;
        }

        // 유리 앞벽에 맺힌 세로 반사광 한 줄 (deg는 xz 평면의 각, −90이 정면). 양 끝이 뾰족하다
        static void LampGlint(MeshData m, float r, float low, float high, float deg, float half)
        {
            m.Append(Shapes.Tube(LampArc(r, low, high, deg), k => 0.0001f + half * V3.Sin(k * V3.Pi), 6, false, Paint.Clear(1f, 0.93f, 0.82f, 0.08f).Glow(0.22f), 0.12f, V3.Of(V3.Cos(deg * V3.Deg), 0f, V3.Sin(deg * V3.Deg))));
        }

        static Vec3f[] LampArc(float r, float low, float high, float deg)
        {
            var p = new Vec3f[9];
            for (int i = 0; i < p.Length; i++)
            {
                float k = i / 8f, b = r * (1f - 0.05f * (2f * k - 1f) * (2f * k - 1f));
                p[i] = V3.Of(V3.Cos(deg * V3.Deg) * b, V3.Mix(low, high, k), V3.Sin(deg * V3.Deg) * b);
            }
            return p;
        }

        // ───── 알전구 ─────

        static readonly Paint BasementBulbBakelite = Paint.Of(0.17f, 0.075f, 0.040f, 0f, 0.24f);

        /// <summary>지하실의 알전구. 원점은 소켓이고 아래로 0.075쯤, 위로는 두 가닥을 꼰 전선 0.6. 필라멘트는 y = −0.048 근처.</summary>
        static MeshData MakeBasementBulb()
        {
            var m = new MeshData();
            // 베이클라이트 소켓: 손으로 돌리는 골진 허리, 위는 좁은 목
            m.Append(Shapes.Lathe(Shapes.Profile(0.0110f, -0.0150f, 0.0142f, -0.0150f, 0.0152f, -0.0140f, 0.0152f, -0.0112f, 0.0140f, -0.0100f, 0.0146f, -0.0092f, 0.0146f, 0.0030f, 0.0138f, 0.0040f, 0.0150f, 0.0050f,
                0.0150f, 0.0070f, 0.0135f, 0.0092f, 0.0095f, 0.0135f, 0.0066f, 0.0160f, 0.0062f, 0.0215f, 0.0050f, 0.0228f, 0f, 0.0228f), 40, BasementBulbBakelite, 34f,
                (a, y) => y > -0.0093f && y < 0.0031f ? 1f + 0.035f * V3.Cos(a * 20f) : 1f,
                (a, y) =>
                {
                    bool rib = y > -0.0093f && y < 0.0031f;
                    float dust = V3.Step(0.45f, 0.75f, Noise.Fbm(V3.Cos(a) * 3f + 4f, y * 120f, V3.Sin(a) * 3f, 3)) * V3.Step(0.004f, 0.012f, y);
                    return Paint.Lerp(BasementBulbBakelite, Paint.Of(0.38f, 0.30f, 0.22f, 0f, 0.85f), dust * 0.6f).Cavity(rib ? 0.60f + 0.40f * V3.Cos(a * 20f) : (y > 0.0035f && y < 0.0045f || y < -0.0095f && y > -0.0105f ? 0.25f : 1f));
                }));
            // 놋쇠 나사산
            m.Append(Shapes.Lathe(Shapes.Profile(0.0098f, -0.0235f, 0.0118f, -0.0220f, 0.0108f, -0.0205f, 0.0118f, -0.0190f, 0.0108f, -0.0175f, 0.0118f, -0.0160f, 0.0110f, -0.0145f), 20, Paint.Brass, 60f));
            // 열쇠 손잡이 스위치
            m.Append(Shapes.Rod(V3.Of(0.0130f, -0.0010f, 0f), V3.Of(0.0215f, -0.0010f, 0f), 0.0016f, 8, Paint.Brass));
            m.Append(Shapes.Box(0.0030f, 0.0100f, 0.0060f, 0.0014f, BasementBulbBakelite, 1), Xform.Move(0.0222f, -0.0010f, 0f) * Xform.RotX(25f));

            // 유리알: 안쪽 벽만 있다
            MeshData glass = Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0f, -0.0752f, 0.0125f, -0.0722f, 0.0222f, -0.0620f, 0.0245f, -0.0500f, 0.0205f, -0.0375f, 0.0132f, -0.0280f, 0.0104f, -0.0215f), 3), 24, Paint.White, 80f, null, (a, y) =>
            {
                float near = V3.Step(0.030f, 0f, Math.Abs(y + 0.048f));
                return Paint.Clear(0.42f, 0.30f, 0.18f, 0.07f).Glow(0.26f * near * near);
            });
            m.Append(LampInside(glass));
            LampGlint(m, 0.0240f, -0.0610f, -0.0390f, -128f, 0.0010f);

            // 유리 기둥, 받침 철사, 달아오른 필라멘트
            m.Append(Shapes.Lathe(Shapes.Profile(0f, -0.0400f, 0.0022f, -0.0390f, 0.0024f, -0.0320f, 0.0060f, -0.0225f), 10, Paint.Clear(1f, 0.80f, 0.52f, 0.12f).Glow(0.12f), 70f));
            for (int s = -1; s <= 1; s += 2)
                m.Append(Shapes.Tube(Shapes.Spline(new[] { V3.Of(s * 0.0022f, -0.0260f, 0f), V3.Of(s * 0.0040f, -0.0360f, 0f), V3.Of(s * 0.0125f, -0.0465f, 0f) }, 4), 0.0006f, 5, false, Paint.Steel));
            m.Append(Shapes.Tube(new[] { V3.Of(0f, -0.0395f, 0f), V3.Of(0f, -0.0540f, 0f) }, 0.0005f, 5, false, Paint.Steel));
            const int turns = 14, per = 6;
            var wire = new Vec3f[turns * per + 1];
            for (int i = 0; i < wire.Length; i++)
            {
                float k = i / (wire.Length - 1f), w = V3.Tau * i / per;
                // 두 받침 사이에서 W로 처진 용수철
                float sag = -0.0465f - 0.0075f * Math.Abs(V3.Sin(k * V3.Tau));
                wire[i] = V3.Of(V3.Mix(-0.0125f, 0.0125f, k), sag + 0.0015f * V3.Cos(w), 0.0015f * V3.Sin(w));
            }
            m.Append(Shapes.Tube(wire, 0.0008f, 3, false, Paint.Of(1f, 0.74f, 0.34f, 0f, 0.5f).Glow(8f)));

            // 꼬인 전선: 천을 입힌 두 가닥
            for (int k = 0; k < 2; k++)
            {
                const int spans = 125;
                var cord = new Vec3f[spans + 1];
                float phase = k * V3.Pi;
                for (int i = 0; i <= spans; i++)
                {
                    float t = i / (float)spans, w = t * V3.Tau * 25f + phase, bend = 0.0025f * V3.Sin(t * V3.Pi * 3f);
                    cord[i] = V3.Of(bend + V3.Cos(w) * 0.0021f, 0.0200f + 0.5800f * t, V3.Sin(w) * 0.0021f);
                }
                Paint cloth = k == 0 ? Paint.Fuzzy(0.42f, 0.28f, 0.13f) : Paint.Fuzzy(0.13f, 0.085f, 0.055f);
                m.Append(Shapes.Tube(cord, 0.0022f, 5, false, cloth));
            }
            return m;
        }
    }
}
