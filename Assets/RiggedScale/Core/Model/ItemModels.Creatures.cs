using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 생물끼리 같이 쓰는 도구. 생물은 mm로 빚는다: 바닥이 y = 0이고 앞이 −z다. 다 만들고 나서 Seat가 m로 줄여 상자 바닥에 앉힌다.
    /// </summary>
    static class Beast
    {
        /// <summary>mm로 만든 모델을 m로 줄이고 상자 바닥에 앉힌다.</summary>
        public static MeshData Seat(MeshData mm)
        {
            return new MeshData().Append(mm, Xform.Move(0f, -ItemModels.ItemHeight * 0.5f, 0f) * Xform.Scale(0.001f));
        }

        // ───── 자세 ─────

        /// <summary>
        /// 곧게 빚은 몸을 등뼈를 따라 휜다. z마다 고개를 돌린 각(yaw)을 주면 그 각을 쌓아 등뼈의 길을 만들고, 정점을 그 길로 옮긴다.
        /// 좌우 대칭으로 빚고 나중에 비틀 수 있어서 자세가 살아난다.
        /// </summary>
        public sealed class Spine
        {
            const float Step = 0.5f;
            readonly float from;
            readonly Xform[] at;

            public Spine(float zMin, float zMax, Vec3f origin, Func<float, float> yawDeg)
            {
                from = zMin;
                int n = (int)Math.Ceiling((zMax - zMin) / Step) + 2, zero = (int)Math.Round(-zMin / Step);
                at = new Xform[n];
                for (int i = 0; i < n; i++) at[i] = Xform.RotY(yawDeg(zMin + i * Step));
                // z = 0인 자리가 origin에 오게 양쪽으로 쌓는다
                Vec3f p = origin;
                for (int i = zero; i < n; i++) { at[i].t = p; p = V3.Mad(p, at[i].z, Step); }
                p = origin;
                for (int i = zero - 1; i >= 0; i--) { p = V3.Mad(p, at[i].z, -Step); at[i].t = p; }
            }

            public Vec3f Point(Vec3f p)
            {
                Xform a, b;
                float k = Pick(p.z, out a, out b);
                float da = p.z - from - Step * (float)Math.Floor((p.z - from) / Step);
                return V3.Lerp(a.Point(V3.Of(p.x, p.y, da)), b.Point(V3.Of(p.x, p.y, da - Step)), k);
            }

            float Pick(float z, out Xform a, out Xform b)
            {
                float u = V3.Clamp((z - from) / Step, 0f, at.Length - 1.001f);
                int i = (int)u;
                a = at[i];
                b = at[i + 1];
                return u - i;
            }

            public MeshData Bend(MeshData m)
            {
                for (int i = 0; i < m.pos.Count; i++)
                {
                    Xform a, b;
                    float k = Pick(m.pos[i].z, out a, out b);
                    m.nrm[i] = V3.Norm(V3.Lerp(a.Dir(m.nrm[i]), b.Dir(m.nrm[i]), k));
                    m.pos[i] = Point(m.pos[i]);
                }
                return m;
            }
        }

        // ───── 살갗 ─────

        /// <summary>
        /// 떠낸 살갗을 법선 쪽으로 조금 밀어 돋을새김을 넣는다 (사마귀, 알갱이, 털결). 격자를 곱게 뜨지 않아도 법선이 기울어 도드라져 보인다.
        /// high는 자리에서의 높이(mm), eps는 기울기를 재는 폭이다.
        /// </summary>
        public static MeshData Emboss(MeshData m, float eps, Func<Vec3f, Vec3f, float> high)
        {
            for (int i = 0; i < m.pos.Count; i++)
            {
                Vec3f p = m.pos[i], n = m.nrm[i];
                Vec3f a = V3.Norm(V3.Cross(n, Math.Abs(n.y) > 0.8f ? V3.Of(1f, 0f, 0f) : V3.Up)), b = V3.Cross(n, a);
                float h = high(p, n), ha = high(V3.Mad(p, a, eps), n), hb = high(V3.Mad(p, b, eps), n);
                m.pos[i] = V3.Mad(p, n, h);
                m.nrm[i] = V3.Norm(V3.Mad(V3.Mad(n, a, (h - ha) / eps), b, (h - hb) / eps));
            }
            return m;
        }

        /// <summary>털 한 뭉치의 모양: 눕는 쪽, 길이, 폭, 끝이 들리는 높이, 뿌리와 끝의 색, 1 mm²에 심는 수.</summary>
        public struct Tuft
        {
            public Vec3f flow;
            public float length, width, lift, density;
            public Paint root, tip;
        }

        /// <summary>
        /// 살갗에 털 뭉치를 심는다. 뭉치 하나는 삼각형 둘짜리 연 모양이고, 법선을 양옆으로 벌려 둥글게 보인다.
        /// 넓이에 고르게 심되 자리와 방향을 씨앗으로 흩어서 결이 헝클어져 보인다.
        /// </summary>
        public static void Fur(MeshData to, MeshData skin, uint seed, Func<Vec3f, Vec3f, Tuft> style)
        {
            var rng = new XorShift32(seed);
            float due = 0f;
            for (int t = 0; t < skin.tri.Count; t += 3)
            {
                int ia = skin.tri[t], ib = skin.tri[t + 1], ic = skin.tri[t + 2];
                Vec3f a = skin.pos[ia], b = skin.pos[ib], c = skin.pos[ic];
                float area = V3.Len(V3.Cross(V3.Sub(b, a), V3.Sub(c, a))) * 0.5f;
                due += area * style(a, skin.nrm[ia]).density;
                while (due > rng.NextFloat())
                {
                    due -= 1f;
                    float u = rng.NextFloat(), v = rng.NextFloat();
                    if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                    Vec3f p = V3.Mad(V3.Mad(a, V3.Sub(b, a), u), V3.Sub(c, a), v);
                    Vec3f n = V3.Norm(V3.Add(skin.nrm[ia], V3.Add(V3.Mul(V3.Sub(skin.nrm[ib], skin.nrm[ia]), u), V3.Mul(V3.Sub(skin.nrm[ic], skin.nrm[ia]), v))));
                    Tuft s = style(p, n);
                    if (s.density <= 0f) continue;
                    Vec3f flow = V3.Mad(s.flow, n, -V3.Dot(s.flow, n)), side = V3.Cross(n, V3.Norm(flow));
                    flow = V3.Norm(V3.Mad(V3.Norm(flow), side, (rng.NextFloat() - 0.5f) * 0.7f));
                    side = V3.Cross(n, flow);
                    float size = 0.7f + 0.6f * rng.NextFloat(), len = s.length * size, half = s.width * size * 0.5f, tone = 0.80f + 0.4f * rng.NextFloat();
                    int r = to.Add(V3.Mad(V3.Mad(p, flow, -len * 0.38f), n, -0.10f), V3.Norm(V3.Mad(n, flow, -0.25f)), new Vec2f(0f, 0f), s.root.Shade(tone));
                    int l = to.Add(V3.Mad(V3.Mad(p, side, half), n, 0.16f), V3.Norm(V3.Mad(n, side, 0.55f)), new Vec2f(0f, 0f), Paint.Lerp(s.root, s.tip, 0.4f).Shade(tone));
                    int q = to.Add(V3.Mad(V3.Mad(p, side, -half), n, 0.16f), V3.Norm(V3.Mad(n, side, -0.55f)), new Vec2f(0f, 0f), Paint.Lerp(s.root, s.tip, 0.4f).Shade(tone));
                    int e = to.Add(V3.Mad(V3.Mad(p, flow, len * 0.62f), n, s.lift * size), V3.Norm(V3.Mad(n, flow, 0.30f)), new Vec2f(0f, 0f), s.tip.Shade(tone));
                    Facing(to, r, l, q, n);
                    Facing(to, l, e, q, n);
                }
            }
        }

        /// <summary>법선 쪽에서 볼 때 시계 방향이 되게 넣는다.</summary>
        static void Facing(MeshData m, int a, int b, int c, Vec3f n)
        {
            if (V3.Dot(V3.Cross(V3.Sub(m.pos[b], m.pos[a]), V3.Sub(m.pos[c], m.pos[a])), n) >= 0f) m.Tri(a, b, c);
            else m.Tri(a, c, b);
        }

        // ───── 눈 ─────

        /// <summary>
        /// 눈알: 바깥으로 보이는 쪽만 만든 둥근 껍질. toward가 눈이 보는 쪽이고, 아래쪽에는 되비친 빛이 초승달처럼 고인다.
        /// </summary>
        public static MeshData Eyeball(float r, Vec3f toward, int sides, Paint c, Paint low)
        {
            var profile = new Vec2f[6];
            for (int i = 0; i < 6; i++)
            {
                float a = V3.Mix(112f, 0f, i / 5f) * V3.Deg;
                profile[i] = new Vec2f(i == 5 ? 0f : V3.Sin(a) * r, V3.Cos(a) * r);
            }
            MeshData m = new MeshData().Append(Shapes.Lathe(profile, sides, c, 180f), Xform.YTo(toward));
            for (int i = 0; i < m.pos.Count; i++)
            {
                m.nrm[i] = V3.Norm(m.pos[i]);
                m.paint[i] = Paint.Lerp(c, low, V3.Step(-0.15f, -0.65f, m.nrm[i].y));
            }
            return m;
        }

        /// <summary>눈알에 찍는 빛점. 등이 어디 있든 살아 있는 눈으로 보이게 하는 오래된 수법이다.</summary>
        public static void Glint(MeshData m, Vec3f eye, float radius, Vec3f toward, float size)
        {
            Vec3f d = V3.Norm(toward);
            m.Append(Shapes.Ball(size, size * 0.35f, size, 8, Paint.Of(1f, 0.93f, 0.80f, 0f, 0.3f).Glow(2.2f)), Xform.Move(V3.Mad(eye, d, radius * 0.985f)) * Xform.YTo(d));
        }
    }

    // 생물: 쥐, 게, 달팽이, 두꺼비, 뱀
    public static partial class ItemModels
    {
        // ───── 쥐 ─────

        /// <summary>
        /// 하수구 쥐. 굽은 등을 비스듬히 두고 고개만 이쪽으로 돌려 눈치를 본다. 한쪽 귀는 찢겨 있고 앞니 하나는 금니다.
        /// 몸은 곧게 빚은 뒤 등뼈를 따라 휘고, 머리는 따로 빚어 목에 끼우고, 꼬리는 바닥을 돌아 앞으로 나온다.
        /// </summary>
        static MeshData Rat()
        {
            var body = new MeshData();
            MeshData torso = Sculpt.Mesh(RatTorso, V3.Of(-15f, -0.6f, -9.5f), V3.Of(15f, 31.5f, 33f), 2.05f, RatSkin);
            body.Append(torso);
            Beast.Fur(body, torso, 71u, RatTuft);
            for (int s = -1; s <= 1; s += 2)
            {
                Xform mirror = Xform.Scale(s, 1f, 1f);
                body.Append(RatPaw(4, 2.9f, false), mirror * Xform.Move(5.9f, 0f, -6.6f) * Xform.RotY(8f));
                body.Append(RatPaw(5, 3.4f, true), mirror * Xform.Move(10.8f, 0f, 9.0f) * Xform.RotY(-14f));
            }
            var spine = new Beast.Spine(-12f, 34f, V3.Of(7.5f, 0f, -3.6f), z => V3.Mix(4f, -36f, V3.Step(-7f, 13f, z)));
            spine.Bend(body);
            body.Append(RatHead(), Xform.Move(spine.Point(V3.Of(0f, 16.4f, -2.8f))) * Xform.RotY(6f) * Xform.RotX(9f) * Xform.RotZ(-7f));
            body.Append(RatTail(spine.Point(V3.Of(0f, 8.5f, 28.5f)), spine.Point(V3.Of(0f, 5.0f, 34f))));
            return Beast.Seat(body);
        }

        /// <summary>곧게 선 몸통의 거리 함수 (mm). 앞발이 z = −7, 엉덩이가 z = 31이다.</summary>
        static float RatTorso(Vec3f p)
        {
            Vec3f q = V3.Of(Math.Abs(p.x), p.y, p.z);
            float d = 50f;
            if (p.z > -4f)
            {
                // 엉덩이, 굽은 등, 허벅지
                d = Sculpt.Egg(q, V3.Of(0f, 12.6f, 19.5f), 10.4f, 11.8f, 11.8f);
                d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(0f, 17.6f, 9f), 9.2f, 11.6f, 11.5f), 6f);
                d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(8.8f, 8.4f, 16.0f), 4.9f, 8.0f, 7.8f), 1.4f);
            }
            if (p.z < 14f)
            {
                // 가슴, 앞다리, 머리를 끼울 목
                d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(0f, 12.2f, -0.5f), 8.0f, 9.2f, 8.6f), 5f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(5.6f, 9.6f, -1.0f), V3.Of(6.0f, 1.9f, -5.6f), 3.5f, 1.5f), 2.0f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(0f, 17.0f, 2f), V3.Of(0f, 16.4f, -4f), 7.6f, 6.0f), 4f);
            }
            return Math.Max(d, 0.5f - p.y);
        }

        /// <summary>머리의 거리 함수. 원점은 목에 끼우는 자리, 코끝이 z = −18이다.</summary>
        static float RatSkull(Vec3f p)
        {
            Vec3f q = V3.Of(Math.Abs(p.x), p.y, p.z);
            float d = Sculpt.Egg(q, V3.Of(0f, 0.2f, -6.6f), 6.9f, 6.3f, 7.6f);
            // 볼, 가늘어지는 주둥이, 수염이 나는 살, 턱
            d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(3.8f, -2.8f, -8.4f), 3.6f, 3.4f, 4.6f), 2.5f);
            d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(0f, -1.0f, -10f), V3.Of(0f, -3.2f, -16.4f), 4.2f, 2.0f), 3f);
            if (p.z < -9f)
            {
                d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(1.6f, -4.3f, -15.2f), 1.7f, 1.5f, 2.2f), 0.9f);
                d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(0f, -5.9f, -12.0f), 2.3f, 1.5f, 3.6f), 0.8f);
            }
            // 눈구멍은 얕게, 귀뿌리는 털 속에서 솟는다
            if (p.z < -6f) d = Sculpt.Carve(d, Sculpt.Ball(q, V3.Of(5.3f, 1.2f, -11.0f), 1.9f), 0.7f);
            else d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(6.0f, 4.0f, -2.6f), 2.6f, 3.2f, 2.2f), 2f);
            return d;
        }

        // 털빛: 등은 검고 배와 턱은 옅다. 등불이 위에서 내리쬐므로 위를 더 어둡게 두어야 털로 보인다
        static readonly Paint RatBack = Paint.Fuzzy(0.055f, 0.046f, 0.046f), RatFlank = Paint.Fuzzy(0.180f, 0.138f, 0.110f), RatBelly = Paint.Fuzzy(0.38f, 0.32f, 0.265f);
        static readonly Paint RatPink = Paint.Of(0.56f, 0.27f, 0.235f, 0f, 0.62f);

        static Paint RatCoat(Vec3f p, Vec3f n)
        {
            // 등줄기의 검은 띠는 몸을 곧게 폈을 때의 x로 잰다: 휘고 나면 등뼈를 따라 흐른다
            float up = V3.Clamp01(n.y * 0.5f + 0.5f), wave = Noise.At(p.x * 0.35f + 40f, p.y * 0.35f, p.z * 0.35f) - 0.5f;
            Paint c = Paint.Lerp(RatBelly, RatFlank, V3.Step(0.10f, 0.45f, up + wave * 0.25f));
            return Paint.Lerp(c, RatBack, V3.Step(7.5f, 2.5f, Math.Abs(p.x) + wave * 5f) * V3.Step(0.45f, 0.75f, up));
        }

        static Paint RatSkin(Vec3f p, Vec3f n)
        {
            return RatCoat(p, n).Shade(0.55f + 0.55f * Noise.At(p.x * 1.1f + 9f, p.y * 1.1f, p.z * 0.45f));
        }

        static Beast.Tuft RatTuft(Vec3f p, Vec3f n)
        {
            float back = V3.Step(0.2f, 0.9f, n.y);
            Paint c = RatCoat(p, n);
            return new Beast.Tuft
            {
                // 털은 꼬리 쪽으로 눕고 옆구리에서는 아래로 흐른다
                flow = V3.Of(0f, -0.55f * (1f - back), 1f), length = 4.4f, width = 1.05f, lift = 0.75f + 0.35f * back,
                density = p.y < 3f || n.y < -0.55f ? 0f : 0.30f,
                root = c.Shade(0.60f), tip = Paint.Lerp(c.Shade(1.35f), Paint.Fuzzy(0.30f, 0.225f, 0.165f), 0.25f),
            };
        }

        static Paint RatFaceCoat(Vec3f p, Vec3f n)
        {
            Paint c = RatCoat(p, n);
            float x = Math.Abs(p.x);
            // 주둥이는 허옇게 셌고 눈둘레는 밝은 테가 돌아 검은 눈이 멀리서도 보인다
            c = Paint.Lerp(c, Paint.Fuzzy(0.27f, 0.215f, 0.18f), 0.85f * V3.Step(-11.5f, -16f, p.z));
            return Paint.Lerp(c, Paint.Fuzzy(0.33f, 0.26f, 0.20f), 0.8f * V3.Step(3.6f, 2.4f, V3.Dist(V3.Of(x, p.y, p.z), V3.Of(5.3f, 0.9f, -11.0f))));
        }

        static Beast.Tuft RatFaceTuft(Vec3f p, Vec3f n)
        {
            float x = Math.Abs(p.x);
            Paint c = RatFaceCoat(p, n);
            var t = new Beast.Tuft
            {
                flow = V3.Of(p.x * 0.05f, 0.15f, 1f), length = V3.Mix(1.7f, 3.0f, V3.Step(-13f, -5f, p.z)), width = 0.66f, lift = 0.30f, density = 0.62f,
                root = c.Shade(0.62f), tip = Paint.Lerp(c.Shade(1.30f), Paint.Fuzzy(0.30f, 0.225f, 0.165f), 0.25f),
            };
            // 코끝, 눈, 귀가 붙는 자리, 목에 묻히는 자리에는 심지 않는다
            if (p.z < -15.5f || p.z > 0.5f || V3.Dist(V3.Of(x, p.y, p.z), V3.Of(5.3f, 1.2f, -11.4f)) < 2.7f || (p.z > -5f && x > 6f && p.y > 3f)) t.density = 0f;
            return t;
        }

        static MeshData RatHead()
        {
            var m = new MeshData();
            MeshData skull = Sculpt.Mesh(RatSkull, V3.Of(-10f, -9f, -19.5f), V3.Of(10f, 9f, 2.0f), 1.3f,
                (p, n) => RatFaceCoat(p, n).Shade(0.62f + 0.5f * Noise.At(p.x * 1.4f + 9f, p.y * 1.4f, p.z * 0.6f)));
            m.Append(skull);
            Beast.Fur(m, skull, 72u, RatFaceTuft);
            for (int s = -1; s <= 1; s += 2)
            {
                Xform mirror = Xform.Scale(s, 1f, 1f);
                m.Append(RatEar(s > 0), mirror * Xform.Move(8.6f, 7.4f, -2.6f) * Xform.YTo(V3.Of(0.40f, 0.40f, -0.82f)));
                Vec3f eye = V3.Of(s * 4.75f, 1.15f, -10.6f);
                m.Append(Beast.Eyeball(2.05f, V3.Of(s * 0.75f, 0.1f, -0.66f), 14, Paint.Of(0.018f, 0.013f, 0.013f, 0f, 0.09f), Paint.Of(0.17f, 0.075f, 0.04f, 0f, 0.14f)), Xform.Move(eye));
                // 눈꺼풀이 코 쪽으로 내려와 눈매가 엉큼하다
                m.Append(RatLid(), Xform.Move(eye) * Xform.YTo(V3.Of(s * 0.05f, 0.80f, 0.28f)));
                Beast.Glint(m, eye, 2.0f, V3.Of(s * 0.35f - 0.18f, 0.50f, -0.80f), 0.36f);
                for (int i = 0; i < 4; i++) RatWhisker(m, s, i);
            }
            RatMuzzle(m);
            return m;
        }

        static MeshData RatLid()
        {
            const float r = 2.27f;
            var profile = new Vec2f[4];
            for (int i = 0; i < 4; i++)
            {
                float a = V3.Mix(76f, 0f, i / 3f) * V3.Deg;
                profile[i] = new Vec2f(i == 3 ? 0f : V3.Sin(a) * r, V3.Cos(a) * r);
            }
            Paint skin = Paint.Fuzzy(0.20f, 0.15f, 0.125f);
            return Shapes.Lathe(profile, 14, skin, 180f, null, (a, y) => y < 0.6f ? skin.Shade(0.45f) : skin);
        }

        /// <summary>귀: 앞이 우묵하고 밑동이 좁은 접시. y축이 귀가 보는 쪽이고 z축이 위다. torn이면 가장자리가 찢겨 있다.</summary>
        static MeshData RatEar(bool torn)
        {
            const float r = 7.1f;
            var profile = Shapes.Profile(0f, -0.70f, r * 0.55f, -0.45f, r * 0.93f, 0.95f, r, 1.75f, r * 0.94f, 1.80f, r * 0.66f, 0.55f, r * 0.34f, 0.0f, 0f, -0.10f);
            MeshData m = Shapes.Lathe(profile, 24, RatPink, 180f, (a, y) =>
            {
                float s = V3.Sin(a), w = 1f - 0.24f * V3.Step(-0.35f, -1f, s) + 0.03f * V3.Sin(a * 3f + 1f);
                if (torn && y > 0.8f) w *= 1f - 0.34f * V3.Step(0.28f, 0.02f, Math.Abs(a - 1.05f)) - 0.12f * V3.Step(0.2f, 0.02f, Math.Abs(a - 0.52f));
                return w;
            });
            // 안쪽 가장자리는 앞으로 말리고 끝은 뒤로 젖혀진다
            m.Warp(p => V3.Of(p.x, p.y + 1.5f * V3.Step(-0.2f, -1f, p.x / r) - 1.1f * V3.Step(0.35f, 1f, p.z / r) + 1.2f * V3.Step(-0.3f, -1f, p.z / r), p.z)).Smooth(180f);
            return m.Repaint((p, n, c) =>
            {
                float q = (float)Math.Sqrt(p.x * p.x + p.z * p.z) / r;
                // 안쪽은 핏줄이 비치는 분홍, 깊은 곳은 어둡다. 살이 얇아 빛이 스며 스스로 조금 밝다
                Paint inside = Paint.Lerp(RatPink.Shade(0.26f).Cavity(0.4f), RatPink, V3.Step(0.12f, 0.86f, q + 0.30f * p.z / r)).Glow(0.14f);
                float vein = Math.Abs(V3.Sin((float)Math.Atan2(p.z + r * 0.8f, p.x) * 8f));
                inside = Paint.Lerp(inside.Shade(0.74f), inside, V3.Step(0.0f, 0.35f, vein));
                Paint outside = Paint.Lerp(RatFlank.Shade(0.8f), RatPink.Shade(0.6f), 0.35f);
                return Paint.Lerp(outside, inside, V3.Step(-0.1f, 0.35f, n.y));
            });
        }

        /// <summary>발: 분홍 발바닥과 벌린 발가락, 끝에 짧은 발톱. 발목이 원점이고 앞은 −z.</summary>
        static MeshData RatPaw(int toes, float reach, bool hind)
        {
            var m = new MeshData();
            Paint skin = Paint.Of(0.50f, 0.28f, 0.235f, 0f, 0.55f);
            m.Append(Shapes.Ball(hind ? 2.0f : 1.8f, 1.05f, hind ? 4.0f : 2.0f, 8, skin.Shade(0.85f)), Xform.Move(0f, 1.05f, hind ? 1.2f : 0f));
            for (int i = 0; i < toes; i++)
            {
                float k = i / (toes - 1f) * 2f - 1f, len = reach * (1f - 0.18f * k * k);
                Vec3f a = V3.Of(k * 1.15f, 1.15f, hind ? -1.8f : -1.0f), b = V3.Of(k * 1.9f, 1.25f, a.z - len * 0.55f), c = V3.Of(k * 2.45f, 0.62f, a.z - len);
                m.Append(Shapes.Tube(new[] { a, b, c }, t => 0.72f - 0.16f * t, 5, false, skin));
                Vec3f dir = V3.Norm(V3.Sub(c, b));
                m.Append(Shapes.Lathe(Shapes.Profile(0.40f, -0.2f, 0f, 1.1f), 4, Paint.Of(0.55f, 0.47f, 0.36f, 0f, 0.35f), 180f), Xform.Move(V3.Mad(c, dir, 0.3f)) * Xform.YTo(dir));
            }
            return m;
        }

        static void RatWhisker(MeshData m, int side, int i)
        {
            float up = (i - 1.2f) * 2.3f;
            var path = Shapes.Spline(new[] { V3.Of(side * 2.7f, -4.6f + i * 0.5f, -15.6f + i * 0.35f), V3.Of(side * 7.0f, -4.0f + up * 0.7f, -16.2f + i * 0.8f),
                V3.Of(side * 13.0f, -5.0f + up * 1.25f, -12.8f + i * 1.7f) }, 2);
            m.Append(Shapes.Tube(path, k => 0.16f - 0.10f * k, 3, false, Paint.Of(0.46f, 0.39f, 0.31f, 0f, 0.45f), 1f, null, false));
        }

        /// <summary>코, 콧구멍, 앞니 둘. 하나는 금니다: 저울 앞에 앉은 쥐가 어디서 났는지는 묻지 않는다.</summary>
        static void RatMuzzle(MeshData m)
        {
            Paint nose = Paint.Of(0.58f, 0.235f, 0.21f, 0f, 0.22f);
            m.Append(Shapes.Ball(1.60f, 1.25f, 1.15f, 12, nose), Xform.Move(0f, -2.85f, -17.9f));
            for (int s = -1; s <= 1; s += 2)
            {
                m.Append(Shapes.Ball(0.40f, 0.34f, 0.40f, 6, nose.Shade(0.12f).Cavity(0.2f)), Xform.Move(s * 0.72f, -3.0f, -18.8f));
                Paint tooth = s > 0 ? Paint.Of(1f, 0.70f, 0.24f, 0.7f, 0.25f).Glow(0.14f) : Paint.Of(0.66f, 0.56f, 0.36f, 0f, 0.28f).Glow(0.10f);
                var edge = new[] { new Vec2f(-0.46f, -1.0f), new Vec2f(-0.46f, 1.2f), new Vec2f(0.46f, 1.2f), new Vec2f(0.46f, -1.0f), new Vec2f(0.22f, -1.35f), new Vec2f(-0.22f, -1.35f) };
                m.Append(Shapes.Plate(edge, 0.75f, 0.16f, tooth), Xform.Move(s * 0.47f, -5.9f, -16.9f) * Xform.RotX(-8f));
            }
        }

        /// <summary>마디진 꼬리: 엉덩이에서 나와 바닥을 돌아 앞에서 끝이 말린다.</summary>
        static MeshData RatTail(Vec3f root, Vec3f next)
        {
            var path = Shapes.Spline(new[]
            {
                root, next, V3.Of(-20.0f, 2.3f, 21.5f), V3.Of(-24.2f, 2.0f, 12.5f), V3.Of(-24.6f, 1.8f, 1.0f), V3.Of(-22.4f, 1.6f, -10.0f),
                V3.Of(-16.0f, 1.5f, -18.4f), V3.Of(-7.6f, 1.3f, -20.4f), V3.Of(-3.2f, 1.2f, -15.6f), V3.Of(-7.0f, 1.5f, -12.2f),
            }, 8);
            int n = path.Length - 1;
            Paint pink = Paint.Of(0.44f, 0.235f, 0.20f, 0f, 0.62f);
            return Shapes.Tube(path, k => V3.Mix(2.5f, 0.55f, (float)Math.Pow(k, 0.8)) * ((int)Math.Round(k * n) % 2 == 0 ? 0.96f : 1.02f), 6, false, pink, 1f, V3.Up, true, 80f,
                (k, w) => (int)Math.Round(k * n) % 2 == 0 ? pink.Shade(0.58f).Cavity(0.5f) : pink);
        }

        // ───── 게 ─────

        /// <summary>
        /// 싸움꾼 게. 큰 집게를 권투 선수처럼 치켜들고 자루 끝의 눈을 반쯤 내리깐다. 등딱지에는 부두에서 붙은 따개비가 있다.
        /// 등딱지와 집게는 거리 함수로, 다리는 마디마다 관으로 만든다.
        /// </summary>
        static MeshData Crab()
        {
            var m = new MeshData();
            MeshData shell = Sculpt.Mesh(CrabShell, V3.Of(-18f, 2.5f, -8.5f), V3.Of(18f, 21f, 18.5f), 1.35f, CrabShellPaint);
            m.Append(Beast.Emboss(shell, 0.35f, (p, n) => CrabRelief(p) * V3.Step(-0.1f, 0.4f, n.y)));
            for (int s = -1; s <= 1; s += 2)
            {
                Xform mirror = Xform.Scale(s, 1f, 1f);
                // 등딱지 앞옆 가장자리의 톱니
                for (int i = 0; i < 5; i++)
                {
                    float a = V3.Mix(-62f, 4f, i / 4f) * V3.Deg;
                    Vec3f at = V3.Of(V3.Cos(a) * 15.6f, 10.4f, 4.5f + V3.Sin(a) * 10.6f), outward = V3.Norm(V3.Of(V3.Cos(a), 0.12f, V3.Sin(a) * 1.1f - 0.25f));
                    m.Append(CrabThorn(1.35f, 3.1f), mirror * Xform.Move(at) * Xform.YTo(outward));
                }
                CrabEye(m, s);
                CrabLeg(m, mirror, 11.5f, 0.5f, -34f, 0.92f);
                CrabLeg(m, mirror, 12.5f, 4.2f, -8f, 1.00f);
                CrabLeg(m, mirror, 12.0f, 8.0f, 17f, 0.98f);
                CrabLeg(m, mirror, 10.0f, 12.0f, 46f, 0.90f);
            }
            // 큰 집게는 보는 쪽에서 왼쪽에 높이, 작은 집게는 오른쪽에 낮게 든다
            CrabArm(m, -1, V3.Of(20.5f, 11.5f, -10.5f), V3.Of(-0.12f, 0.90f, -0.22f), 1.0f, -14f);
            CrabArm(m, 1, V3.Of(20.0f, 9.5f, -12.0f), V3.Of(-0.30f, 0.62f, -0.62f), 0.74f, 10f);
            CrabMouth(m);
            CrabBarnacle(m, V3.Of(8.6f, 16.6f, 8.6f), V3.Of(0.35f, 1f, 0.15f), 1.9f);
            CrabBarnacle(m, V3.Of(11.3f, 15.0f, 6.0f), V3.Of(0.6f, 1f, 0f), 1.3f);
            CrabBarnacle(m, V3.Of(6.2f, 16.6f, 11.6f), V3.Of(0.2f, 1f, 0.5f), 1.2f);
            return Beast.Seat(m);
        }

        static readonly Paint CrabRed = Paint.Of(0.46f, 0.070f, 0.028f, 0f, 0.30f), CrabOrange = Paint.Of(0.62f, 0.165f, 0.045f, 0f, 0.26f);
        static readonly Paint CrabDark = Paint.Of(0.19f, 0.022f, 0.016f, 0f, 0.42f), CrabPale = Paint.Of(0.62f, 0.43f, 0.27f, 0f, 0.38f);

        /// <summary>등딱지의 거리 함수 (mm): 앞이 넓은 둥근 사다리꼴, 가운데 높이에 날이 선 가장자리.</summary>
        static float CrabShell(Vec3f p)
        {
            Vec3f q = V3.Of(Math.Abs(p.x), p.y, p.z);
            float top = Sculpt.Egg(q, V3.Of(0f, 9.6f, 5.6f), 15.0f, 8.0f, 11.6f);
            top = Sculpt.Blend(top, Sculpt.Egg(q, V3.Of(7.2f, 9.8f, 2.2f), 9.2f, 6.8f, 8.4f), 3f);
            // 아래쪽은 납작한 배. 위아래를 잘라 붙여 가장자리에 날을 세운다
            float low = Sculpt.Egg(q, V3.Of(0f, 10.6f, 4.8f), 14.2f, 6.4f, 10.8f);
            float d = p.y > 10.2f ? top : Math.Max(top, low);
            // 눈이 들어앉는 자리
            return Sculpt.Carve(d, Sculpt.Ball(q, V3.Of(4.6f, 13.2f, -6.6f), 2.0f), 1.0f);
        }

        /// <summary>등딱지의 높낮이 (mm): 위장, 심장, 아가미 자리가 봉긋하고 사이가 골이 진다. 그 위에 고운 알갱이가 돋는다.</summary>
        static float CrabRelief(Vec3f p)
        {
            float x = Math.Abs(p.x), z = p.z;
            float h = CrabBoss(x, z, 0f, -0.2f, 4.0f) + CrabBoss(x, z, 4.8f, -1.6f, 2.9f) + CrabBoss(x, z, 0f, 9.0f, 3.9f)
                + CrabBoss(x, z, 9.0f, 5.4f, 4.7f) + CrabBoss(x, z, 5.6f, 12.0f, 3.1f) + CrabBoss(x, z, 11.4f, -0.6f, 2.8f);
            float grain = Noise.At(p.x * 0.95f + 30f, 3f, p.z * 0.95f) - 0.45f;
            return Math.Min(h, 1f) * (0.95f + 0.75f * Math.Max(0f, grain));
        }

        static float CrabBoss(float x, float z, float cx, float cz, float r)
        {
            float k = 1f - ((x - cx) * (x - cx) + (z - cz) * (z - cz)) / (r * r);
            return k <= 0f ? 0f : (float)Math.Sqrt(k);
        }

        static Paint CrabShellPaint(Vec3f p, Vec3f n)
        {
            float h = CrabRelief(p), mottle = Noise.Fbm(p.x * 0.28f + 7f, p.y * 0.2f, p.z * 0.28f, 2);
            Paint back = Paint.Lerp(CrabDark.Cavity(0.45f), Paint.Lerp(CrabRed, CrabOrange, V3.Step(0.45f, 0.65f, mottle)), V3.Step(0.05f, 0.75f, h));
            // 소금기 같은 옅은 점
            float fleck = Noise.At(p.x * 1.3f, 11f, p.z * 1.3f);
            back = Paint.Lerp(back, CrabPale, 0.75f * V3.Step(0.74f, 0.86f, fleck) * V3.Step(0.4f, 0.8f, h));
            Paint rim = Paint.Lerp(back, CrabOrange, V3.Step(0.45f, 0.05f, Math.Abs(n.y)) * 0.8f);
            return Paint.Lerp(CrabPale, rim, V3.Step(8.6f, 10.0f, p.y));
        }

        static MeshData CrabThorn(float r, float len)
        {
            return Shapes.Lathe(Shapes.Profile(r, -0.8f, r * 0.62f, len * 0.45f, 0f, len), 6, CrabOrange, 180f, null, (a, y) => y > len * 0.9f ? CrabPale : CrabOrange);
        }

        static void CrabEye(MeshData m, int s)
        {
            // 한쪽 눈자루가 조금 낮아 삐딱해 보인다
            float tall = s < 0 ? 1.4f : 0f;
            Vec3f root = V3.Of(s * 4.4f, 12.6f, -5.4f), eye = V3.Of(s * 5.6f, 20.0f + tall, -8.6f);
            m.Append(Shapes.Tube(Shapes.Spline(new[] { root, V3.Of(s * 4.7f, 15.6f, -7.6f), eye }, 3), k => 1.55f - 0.35f * V3.Sin(V3.Pi * k), 8, false, CrabRed, 1f, null, false, 60f,
                (k, w) => Paint.Lerp(CrabDark, CrabOrange, V3.Step(0f, 0.7f, k))));
            m.Append(Beast.Eyeball(2.45f, V3.Of(s * 0.15f, 0.15f, -1f), 16, Paint.Of(0.016f, 0.012f, 0.014f, 0f, 0.07f), Paint.Of(0.20f, 0.07f, 0.03f, 0f, 0.12f)), Xform.Move(eye));
            var lid = new Vec2f[4];
            for (int i = 0; i < 4; i++)
            {
                float a = V3.Mix(84f, 0f, i / 3f) * V3.Deg;
                lid[i] = new Vec2f(i == 3 ? 0f : V3.Sin(a) * 2.72f, V3.Cos(a) * 2.72f);
            }
            m.Append(Shapes.Lathe(lid, 16, CrabOrange, 180f, null, (a, y) => y < 0.5f ? CrabDark : CrabOrange), Xform.Move(eye) * Xform.YTo(V3.Of(-s * 0.32f, 0.80f, 0.42f)));
            Beast.Glint(m, eye, 2.45f, V3.Of(s * 0.10f - 0.30f, 0.34f, -0.90f), 0.42f);
        }

        /// <summary>걷는 다리 하나: 넓적다리, 정강이, 뾰족한 발끝. deg는 앞(−)뒤(+)로 벌린 각.</summary>
        static void CrabLeg(MeshData m, Xform mirror, float x0, float z0, float deg, float size)
        {
            float c = V3.Cos(deg * V3.Deg), s = V3.Sin(deg * V3.Deg);
            Func<float, float, Vec3f> at = (reach, y) => V3.Of(x0 + c * reach * size, y, z0 + s * reach * size);
            CrabBone(m, mirror, at(-2f, 7.6f), at(7.6f, 13.6f), 2.0f, 1.55f);
            CrabBone(m, mirror, at(7.2f, 13.6f), at(11.8f, 10.4f), 1.65f, 1.35f);
            CrabBone(m, mirror, at(11.4f, 10.6f), at(14.4f, 4.8f), 1.40f, 1.00f);
            m.Append(Shapes.Tube(new[] { at(14.3f, 5.1f), at(15.4f, 2.4f), at(15.7f, 0f) }, k => V3.Mix(1.0f, 0.18f, k), 5, false, CrabDark, 1f, null, false, 80f,
                (k, w) => Paint.Lerp(CrabOrange, CrabDark, V3.Step(0.1f, 0.6f, k))), mirror);
        }

        static void CrabBone(MeshData m, Xform mirror, Vec3f a, Vec3f b, float ra, float rb)
        {
            var path = new[] { a, V3.Lerp(a, b, 0.14f), V3.Lerp(a, b, 0.5f), V3.Lerp(a, b, 0.88f), b };
            m.Append(Shapes.Tube(path, k => V3.Mix(ra, rb, k) * (k < 0.1f || k > 0.95f ? 0.72f : 1f), 6, false, CrabRed, 1.25f, V3.Up, true, 70f,
                (k, w) => Paint.Lerp(CrabPale, Paint.Lerp(CrabRed, CrabOrange, 0.5f + 0.5f * V3.Sin(w)), V3.Step(0.02f, 0.2f, k) * V3.Step(1.0f, 0.86f, k))), mirror);
        }

        /// <summary>팔과 집게. elbow는 +x 쪽으로 적고 side가 −1이면 뒤집는다. dir은 집게가 뻗는 쪽, roll은 납작한 면을 돌리는 각.</summary>
        static void CrabArm(MeshData m, int side, Vec3f elbow, Vec3f dir, float size, float roll)
        {
            Xform mirror = Xform.Scale(side, 1f, 1f);
            CrabBone(m, mirror, V3.Of(10.5f, 8.6f, -1.5f), V3.Mad(elbow, V3.Of(1f, 0.6f, -0.6f), -1.5f), 2.6f * size + 0.5f, 3.0f * size + 0.3f);
            m.Append(Shapes.Ball(3.5f * size + 0.4f, 3.4f * size + 0.4f, 3.5f * size + 0.4f, 12, CrabOrange), mirror * Xform.Move(elbow));
            MeshData claw = Sculpt.Mesh(CrabClaw, V3.Of(-11.5f, -2f, -5.6f), V3.Of(8.5f, 26.5f, 5.6f), 1.25f / (0.45f + 0.55f * size), CrabClawPaint);
            Beast.Emboss(claw, 0.4f, (p, n) => 0.55f * Math.Max(0f, Noise.At(p.x * 0.75f + 5f, p.y * 0.75f, p.z * 0.75f + 2f) - 0.52f) * V3.Step(17f, 12f, p.y));
            m.Append(claw, mirror * Xform.Move(elbow) * Xform.YTo(dir) * Xform.RotY(roll) * Xform.Scale(size));
        }

        /// <summary>집게의 거리 함수: 손목이 원점, +y로 뻗고 납작한 면이 ±z를 본다. 두 손가락은 벌어져 있다.</summary>
        static float CrabClaw(Vec3f p)
        {
            float d = Sculpt.Egg(p, V3.Of(0.2f, 7.4f, 0f), 6.6f, 8.2f, 4.7f);
            d = Sculpt.Blend(d, Sculpt.Egg(p, V3.Of(2.0f, 12.2f, 0f), 4.4f, 5.4f, 3.7f), 3f);
            if (p.y > 8f)
            {
                float still = Sculpt.Limb(p, V3.Of(3.0f, 14.5f, 0f), V3.Of(5.0f, 19.8f, 0f), 2.9f, 2.0f);
                still = Sculpt.Blend(still, Sculpt.Limb(p, V3.Of(5.0f, 19.8f, 0f), V3.Of(2.6f, 24.6f, 0f), 2.0f, 0.6f), 1.2f);
                float move = Sculpt.Limb(p, V3.Of(-3.8f, 12.6f, 0f), V3.Of(-7.6f, 17.8f, 0f), 2.7f, 2.2f);
                move = Sculpt.Blend(move, Sculpt.Limb(p, V3.Of(-7.6f, 17.8f, 0f), V3.Of(-5.0f, 24.2f, 0f), 2.2f, 0.6f), 1.4f);
                // 안쪽 날의 이빨
                still = Sculpt.Blend(still, Math.Min(Sculpt.Ball(p, V3.Of(1.7f, 17.2f, 0f), 1.15f), Sculpt.Ball(p, V3.Of(2.8f, 20.2f, 0f), 1.0f)), 0.5f);
                move = Sculpt.Blend(move, Math.Min(Sculpt.Ball(p, V3.Of(-4.6f, 17.4f, 0f), 1.1f), Sculpt.Ball(p, V3.Of(-5.2f, 20.4f, 0f), 0.95f)), 0.5f);
                d = Sculpt.Blend(Sculpt.Blend(d, still, 2.2f), move, 0.7f);
            }
            return d;
        }

        static Paint CrabClawPaint(Vec3f p, Vec3f n)
        {
            float mottle = Noise.Fbm(p.x * 0.3f + 17f, p.y * 0.3f, p.z * 0.3f, 2);
            Paint c = Paint.Lerp(CrabRed, CrabOrange, V3.Step(0.40f, 0.62f, mottle));
            // 손바닥 안쪽은 옅고, 손가락 끝은 숯처럼 검다
            c = Paint.Lerp(c, CrabPale, 0.75f * V3.Step(6f, 1f, p.y) + 0.45f * V3.Step(0.78f, 0.9f, Noise.At(p.x * 0.9f, p.y * 0.9f, 4f)));
            return Paint.Lerp(c, Paint.Of(0.045f, 0.026f, 0.024f, 0f, 0.24f), V3.Step(17.2f, 20.0f, p.y));
        }

        /// <summary>입: 겹친 턱다리 두 짝.</summary>
        static void CrabMouth(MeshData m)
        {
            for (int s = -1; s <= 1; s += 2)
                m.Append(Shapes.Ball(2.1f, 3.0f, 1.3f, 10, CrabPale), Xform.Move(s * 1.95f, 8.2f, -5.9f) * Xform.RotX(-18f) * Xform.RotZ(s * 10f));
        }

        static void CrabBarnacle(MeshData m, Vec3f at, Vec3f up, float r)
        {
            Paint chalk = Paint.Of(0.50f, 0.45f, 0.38f, 0f, 0.8f);
            m.Append(Shapes.Lathe(Shapes.Profile(r, -0.6f, r * 0.72f, r * 0.55f, r * 0.46f, r * 0.95f, r * 0.34f, r * 0.90f, r * 0.20f, r * 0.45f, 0f, r * 0.40f), 9, chalk, 40f,
                (a, y) => 1f + 0.09f * V3.Cos(a * 4.5f), (a, y) => y > r * 0.35f && y < r * 0.5f ? chalk.Shade(0.15f).Cavity(0.2f) : chalk.Shade(0.75f + 0.25f * V3.Cos(a * 4.5f))), Xform.Move(at) * Xform.YTo(up));
        }

        static MeshData Snail() { return Shapes.Ball(0.018f, 0.016f, 0.018f, 24, Paint.Of(0.75f, 0.6f, 0.4f, 0f, 0.35f)); }
        static MeshData Toad() { return Shapes.Ball(0.022f, 0.016f, 0.020f, 24, Paint.Of(0.35f, 0.5f, 0.22f, 0f, 0.45f)); }
        static MeshData Snake() { return Shapes.Ball(0.020f, 0.014f, 0.052f, 24, Paint.Of(0.5f, 0.65f, 0.2f, 0f, 0.4f)); }
    }
}
