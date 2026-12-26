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

        /// <summary>눈동자를 얹을 온전한 눈알. 보는 쪽(toward)에서 바깥으로 가며 iris에서 rim으로 어두워진다.</summary>
        public static MeshData Orb(float r, Vec3f toward, int sides, Paint iris, Paint rim)
        {
            const int rows = 8;
            var profile = new Vec2f[rows + 1];
            for (int i = 0; i <= rows; i++)
            {
                float a = V3.Pi * (1f - i / (float)rows);
                profile[i] = new Vec2f(i == 0 || i == rows ? 0f : V3.Sin(a) * r, V3.Cos(a) * r);
            }
            return new MeshData().Append(Shapes.Lathe(profile, sides, iris, 180f, null, (a, y) => Paint.Lerp(rim, iris, V3.Step(0.15f, 0.62f, y / r))), Xform.YTo(toward));
        }

        /// <summary>눈동자: 눈알 겉에 붙인 얇은 타원. 가로로 길면 두꺼비, 세로로 길면 뱀이다. pointed가 크면 양 끝이 뾰족하다.</summary>
        public static void Pupil(MeshData m, Vec3f eye, float r, Vec3f toward, float halfWide, float halfHigh, float pointed, Paint c)
        {
            const int sides = 16, rings = 3;
            Xform x = Xform.Move(eye) * Xform.YTo(toward);
            Vec3f d = V3.Norm(toward);
            int start = m.VertexCount;
            m.Add(x.Point(V3.Of(0f, r * 1.022f, 0f)), d, new Vec2f(0f, 0f), c);
            for (int k = 1; k <= rings; k++)
                for (int i = 0; i < sides; i++)
                {
                    float a = V3.Tau * i / sides, s = V3.Sin(a), q = V3.Cos(a);
                    // 긴 쪽 끝으로 갈수록 짧은 쪽을 더 좁힌다
                    float along = halfWide > halfHigh ? Math.Abs(q) : Math.Abs(s), thin = 1f - pointed * along * along;
                    float px = halfWide * q * k / rings * (halfWide > halfHigh ? 1f : thin), pz = halfHigh * s * k / rings * (halfWide > halfHigh ? thin : 1f);
                    float up = (float)Math.Sqrt(Math.Max(0f, r * r - px * px - pz * pz));
                    Vec3f p = V3.Of(px, up, pz);
                    m.Add(x.Point(V3.Mul(p, 1.022f)), V3.Norm(x.Dir(p)), new Vec2f(0f, 0f), c);
                }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides, a = start + 1 + i, b = start + 1 + j;
                Facing(m, start, a, b, d);
                for (int k = 0; k < rings - 1; k++, a += sides, b += sides)
                {
                    Facing(m, a, a + sides, b + sides, d);
                    Facing(m, a, b + sides, b, d);
                }
            }
        }

        /// <summary>
        /// 눈꺼풀: 눈알을 덮는 두툼한 반구. open은 보는 쪽에서 꺼풀 끝까지의 각(작을수록 졸리다), roll은 눈매의 기울기,
        /// upper가 거짓이면 아래 꺼풀이다. 끝은 도톰하게 접히고 안쪽은 어둡다.
        /// </summary>
        public static MeshData Lid(float r, float thick, Vec3f toward, float open, float roll, bool upper, int sides, Paint c)
        {
            const float cap = 84f;
            Xform x = Xform.YTo(toward);
            float a = (cap + open) * V3.Deg, t = roll * V3.Deg;
            Vec3f up = V3.Add(V3.Mul(x.z, V3.Cos(t)), V3.Mul(x.x, V3.Sin(t)));
            Vec3f pole = V3.Add(V3.Mul(V3.Norm(toward), V3.Cos(a)), V3.Mul(up, (upper ? 1f : -1f) * V3.Sin(a)));
            float o = r + thick;
            var p = new Vec2f[7];
            p[0] = new Vec2f(V3.Sin(cap * V3.Deg) * r * 0.99f, V3.Cos(cap * V3.Deg) * r);
            p[1] = new Vec2f((r + thick * 0.55f), V3.Cos((cap + 4f) * V3.Deg) * r);
            for (int i = 0; i < 5; i++)
            {
                float b = V3.Mix(cap - 6f, 0f, i / 4f) * V3.Deg;
                p[2 + i] = new Vec2f(i == 4 ? 0f : V3.Sin(b) * o, V3.Cos(b) * o);
            }
            float low = p[1].y + 0.001f, fold = V3.Cos((cap - 30f) * V3.Deg) * o;
            return new MeshData().Append(Shapes.Lathe(p, sides, c, 80f, null,
                (w, y) => y <= low + r * 0.02f ? c.Shade(0.45f).Cavity(0.6f) : (y < fold ? c.Shade(1.25f) : c)), Xform.YTo(pole));
        }

        /// <summary>밖에서 안으로 걸어가 살갗에 닿는 자리. 사마귀나 입술 선을 떠낸 몸 위에 얹을 때 쓴다.</summary>
        public static Vec3f Onto(Func<Vec3f, float> sdf, Vec3f from, Vec3f dir)
        {
            Vec3f d = V3.Norm(dir), p = from;
            for (int i = 0; i < 48; i++)
            {
                float h = sdf(p);
                if (h < 0.02f) break;
                p = V3.Mad(p, d, h * 0.85f);
            }
            return p;
        }

        public static Vec3f Slope(Func<Vec3f, float> sdf, Vec3f p)
        {
            const float h = 0.4f;
            return V3.Norm(V3.Of(sdf(V3.Of(p.x + h, p.y, p.z)) - sdf(V3.Of(p.x - h, p.y, p.z)),
                sdf(V3.Of(p.x, p.y + h, p.z)) - sdf(V3.Of(p.x, p.y - h, p.z)), sdf(V3.Of(p.x, p.y, p.z + h)) - sdf(V3.Of(p.x, p.y, p.z - h))));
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

        // ───── 달팽이 ─────

        /// <summary>
        /// 졸린 달팽이. 줄무늬 껍데기의 소용돌이가 이쪽을 보게 비스듬히 기어가고, 고개만 돌려 눈을 반쯤 감고 쳐다본다.
        /// 몸은 곧게 빚어 등뼈를 따라 휘고, 껍데기는 로그 나선을 따라 감은 관이다.
        /// </summary>
        static MeshData Snail()
        {
            var body = new MeshData();
            body.Append(Beast.Emboss(Sculpt.Mesh(SnailFlesh, V3.Of(-11.5f, -0.6f, -31f), V3.Of(11.5f, 23f, 30f), 1.84f, SnailSkin), 0.4f, SnailGrain));
            for (int s = -1; s <= 1; s += 2) SnailHorns(body, s);
            var spine = new Beast.Spine(-40f, 34f, V3.Of(1.5f, 0f, -1.0f), z => V3.Mix(V3.Mix(80f, 22f, V3.Step(-9f, -26f, z)), 96f, V3.Step(8f, 30f, z)));
            spine.Bend(body);
            body.Append(SnailShell(), Xform.Move(spine.Point(V3.Of(0f, 0f, 3f))) * Xform.RotY(80f) * Xform.RotZ(7f));
            return Beast.Seat(body);
        }

        /// <summary>곧게 편 살의 거리 함수 (mm). 머리가 z = −29, 꼬리 끝이 z = 28이다.</summary>
        static float SnailFlesh(Vec3f p)
        {
            Vec3f q = V3.Of(Math.Abs(p.x), p.y, p.z);
            // 물결치는 치마: 폭을 z에 따라 출렁이게 한다
            float wave = 1f + 0.075f * V3.Sin(p.z * 0.95f) + 0.03f * V3.Sin(p.z * 2.1f + 1f);
            float d = Sculpt.Egg(V3.Of(q.x / wave, q.y, q.z), V3.Of(0f, 1.0f, 0f), 9.4f, 2.5f, 28.5f);
            float back = Sculpt.Limb(q, V3.Of(0f, 2.6f, 23f), V3.Of(0f, 5.8f, 5f), 1.6f, 6.2f);
            back = Sculpt.Blend(back, Sculpt.Limb(q, V3.Of(0f, 5.8f, 5f), V3.Of(0f, 7.6f, -11f), 6.2f, 5.6f), 4f);
            back = Sculpt.Blend(back, Sculpt.Limb(q, V3.Of(0f, 7.6f, -11f), V3.Of(0f, 11.4f, -21.5f), 5.6f, 4.7f), 4f);
            d = Sculpt.Blend(d, back, 2.2f);
            if (p.z < -14f)
            {
                // 뺨, 윗입술 두 쪽, 더듬이 뿌리
                d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(2.2f, 9.2f, -24.4f), 3.1f, 2.7f, 3.3f), 0.9f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(2.2f, 13.6f, -22.4f), V3.Of(3.5f, 18.0f, -23.4f), 2.4f, 1.6f), 1.2f);
            }
            return Math.Max(d, 0.4f - p.y);
        }

        /// <summary>젖은 살갗의 그물 같은 알갱이 (mm).</summary>
        static float SnailGrain(Vec3f p, Vec3f n)
        {
            float k = V3.Sin(p.z * 0.95f + p.y * 0.45f) * V3.Sin(p.y * 0.95f - p.z * 0.30f + 0.8f);
            return 0.20f * k * V3.Step(1.0f, 3.5f, p.y);
        }

        static Paint SnailSkin(Vec3f p, Vec3f n)
        {
            float k = SnailGrain(p, n) / 0.20f, x = Math.Abs(p.x);
            Paint skin = Paint.Lerp(Paint.Of(0.46f, 0.345f, 0.27f, 0f, 0.22f), Paint.Of(0.70f, 0.55f, 0.42f, 0f, 0.15f), V3.Step(-0.8f, 0.7f, k));
            // 목덜미에는 어두운 줄 둘이 더듬이까지 흐른다
            skin = Paint.Lerp(skin, Paint.Of(0.24f, 0.17f, 0.14f, 0f, 0.18f), 0.65f * V3.Step(1.5f, 0.2f, Math.Abs(x - 2.6f)) * V3.Step(0.2f, 0.7f, n.y) * V3.Step(4f, -8f, p.z));
            // 치마는 밝고 가장자리에 빗살이 진다
            Paint skirt = Paint.Of(0.74f, 0.60f, 0.43f, 0f, 0.10f).Shade(0.82f + 0.18f * V3.Sin(p.z * 2.9f));
            skin = Paint.Lerp(skin, skirt, V3.Step(3.4f, 1.8f, p.y));
            // 입: 뺨 아래의 짧은 가로 주름
            float mouth = V3.Step(0.9f, 0.2f, Math.Abs(p.y - 7.6f - 0.12f * x * x)) * V3.Step(4.0f, 3.0f, x) * V3.Step(-25.5f, -26.5f, p.z);
            return Paint.Lerp(skin, Paint.Of(0.16f, 0.05f, 0.04f, 0f, 0.3f).Cavity(0.3f), mouth);
        }

        /// <summary>긴 더듬이 끝의 졸린 눈과 아래쪽 짧은 더듬이.</summary>
        static void SnailHorns(MeshData m, int s)
        {
            Paint dark = Paint.Of(0.25f, 0.20f, 0.18f, 0f, 0.16f), pale = Paint.Of(0.58f, 0.47f, 0.38f, 0f, 0.14f);
            float lift = s > 0 ? 0f : -2.2f;    // 한쪽을 낮게 들어 표정을 준다
            Vec3f eye = V3.Of(s * 7.0f, 29.6f + lift, -28.6f);
            var stalk = Shapes.Spline(new[] { V3.Of(s * 2.7f, 13.8f, -22.4f), V3.Of(s * 4.2f, 20.5f, -24.0f), V3.Of(s * 6.0f, 25.0f + lift * 0.6f, -25.8f), V3.Of(s * 6.9f, 28.4f + lift, -28.2f) }, 4);
            m.Append(Shapes.Tube(stalk, k => V3.Mix(2.0f, 1.2f, V3.Step(0f, 0.75f, k)) * (1f + 0.05f * V3.Sin(k * 40f)), 9, false, pale, 1f, null, false, 180f, (k, w) => Paint.Lerp(pale, dark, 0.35f + 0.4f * V3.Sin(k * 40f))));
            Vec3f gaze = V3.Of(s * 0.16f - 0.04f, 0.52f, -0.85f);
            const float r = 3.0f;
            Paint white = Paint.Of(0.90f, 0.80f, 0.56f, 0f, 0.08f);
            m.Append(Beast.Orb(r, gaze, 18, white, white.Shade(0.55f)), Xform.Move(eye));
            Beast.Pupil(m, eye, r, V3.Add(gaze, V3.Of(0f, -0.10f, 0f)), 1.45f, 1.5f, 0f, Paint.Of(0.02f, 0.014f, 0.012f, 0f, 0.06f));
            Paint lid = Paint.Of(0.46f, 0.36f, 0.30f, 0f, 0.18f);
            m.Append(Beast.Lid(r, 0.42f, gaze, 12f, s * 10f, true, 18, lid), Xform.Move(eye));
            m.Append(Beast.Lid(r, 0.30f, gaze, 42f, 0f, false, 16, lid.Shade(0.85f)), Xform.Move(eye));
            Beast.Glint(m, eye, r, V3.Of(-0.30f, 0.50f, -0.85f), 0.42f);
            var feeler = Shapes.Spline(new[] { V3.Of(s * 2.6f, 9.6f, -25.4f), V3.Of(s * 3.7f, 8.4f, -28.4f), V3.Of(s * 4.8f, 7.6f, -31.0f) }, 3);
            m.Append(Shapes.Tube(feeler, k => V3.Mix(1.25f, 0.80f, k), 8, false, pale, 1f, null, false, 180f));
            m.Append(Shapes.Ball(1.15f, 1.1f, 1.15f, 8, pale.Shade(1.1f)), Xform.Move(s * 4.9f, 7.5f, -31.2f));
        }

        /// <summary>
        /// 껍데기: 한 바퀴에 0.55배로 줄어드는 나선. 앞 아래의 입구에서 시작해 앞, 위, 뒤로 감기고, 안쪽으로 갈수록 +x로 솟는다.
        /// 보이는 바깥쪽 둘레에 정점을 몰아 띠무늬를 곱게 낸다. 원점은 바닥, 축은 x다.
        /// </summary>
        static MeshData SnailShell()
        {
            const int turn = 30, rows = 96, sides = 22;
            const float reach = 13.4f, centre = 20.0f;
            var m = new MeshData();
            for (int i = 0; i <= rows; i++)
            {
                float t = i / (float)turn, size = (float)Math.Pow(0.55, t), a = (-52f + 360f * t) * V3.Deg;
                float c = reach * size, w = c * 0.44f, lip = 1f + 0.13f * V3.Step(0.09f, 0.0f, t);
                float ridge = 1f + 0.022f * V3.Sin(t * V3.Tau * 13f) + 0.02f * (Noise.At(t * 9f, 5f, 1f) - 0.5f);
                for (int s = 0; s <= sides; s++)
                {
                    float u = V3.Tau * (s % sides) / sides, b = u - 0.42f * V3.Sin(u);
                    float outward = V3.Cos(b) * w * lip * ridge, side = V3.Sin(b) * w * 1.42f * lip * ridge;
                    float q = c + outward, x = side + 6.4f * (1f - size);
                    m.Add(V3.Of(x, centre + V3.Sin(a) * q, -V3.Cos(a) * q), V3.Up, new Vec2f(t, u), SnailShellPaint(t, b));
                }
            }
            for (int i = 0; i < rows; i++)
                for (int s = 0; s < sides; s++)
                {
                    int p = i * (sides + 1) + s, q = p + sides + 1;
                    m.Quad(p, q, q + 1, p + 1);
                }
            m.Smooth(180f);
            // 소용돌이의 눈: 관이 끝나는 자리를 둥근 꼭지로 막는다
            m.Append(Shapes.Ball(2.3f, 1.75f, 1.75f, 12, Paint.Of(0.62f, 0.27f, 0.085f, 0f, 0.18f)), Xform.Move(5.0f, centre, 0f));
            // 입구 안: 껍데기 속은 비어 보이지 않게 살로 막는다
            m.Append(Shapes.Ball(8.6f, 6.2f, 5.2f, 14, Paint.Of(0.44f, 0.35f, 0.29f, 0f, 0.14f)), Xform.Move(0f, 9.4f, -9.0f) * Xform.RotX(24f));
            return m;
        }

        static Paint SnailShellPaint(float t, float b)
        {
            Paint honey = Paint.Lerp(Paint.Of(0.90f, 0.70f, 0.33f, 0f, 0.20f), Paint.Of(0.70f, 0.36f, 0.13f, 0f, 0.20f), V3.Step(0.9f, 2.8f, t));
            honey = honey.Shade(0.86f + 0.22f * Noise.At(t * 26f, 2f, 7f));
            float side = b > V3.Pi ? b - V3.Tau : b;
            // 굵은 초콜릿색 띠 하나와 가는 띠 둘이 나선을 따라 돈다
            float band = V3.Step(0.27f, 0.17f, Math.Abs(side - 0.62f));
            band = Math.Max(band, V3.Step(0.17f, 0.08f, Math.Abs(side - 1.22f)));
            band = Math.Max(band, V3.Step(0.25f, 0.15f, Math.Abs(side + 0.10f)));
            band = Math.Max(band, V3.Step(0.30f, 0.20f, Math.Abs(side + 0.9f)));
            Paint c = Paint.Lerp(honey, Paint.Of(0.115f, 0.040f, 0.022f, 0f, 0.16f), band * V3.Step(0.015f, 0.05f, t));
            // 자란 자국: 어두운 실금
            c = c.Shade(1f - 0.32f * V3.Step(0.90f, 1f, V3.Sin(t * V3.Tau * 6.5f + 0.6f)));
            // 바퀴와 바퀴 사이의 골
            c = Paint.Lerp(c, c.Shade(0.35f).Cavity(0.35f), V3.Step(1.55f, 2.1f, side));
            // 입술은 크림색으로 두툼하다
            return Paint.Lerp(Paint.Of(0.94f, 0.84f, 0.62f, 0f, 0.18f), c, V3.Step(0.02f, 0.05f, t));
        }

        // ───── 두꺼비 ─────

        /// <summary>
        /// 뚱뚱한 두꺼비. 입을 한일자로 다물고 금빛 눈을 반쯤 내리깐 채 버티고 앉았다. 전당포 주인보다 이 자리에 오래 앉아 있었을 얼굴이다.
        /// 몸과 다리는 한 덩어리로 빚고, 사마귀는 살갗을 찾아 하나씩 얹는다.
        /// </summary>
        static MeshData Toad()
        {
            var m = new MeshData();
            MeshData skin = Sculpt.Mesh(ToadBody, V3.Of(-28f, -0.8f, -23f), V3.Of(28f, 33f, 28f), 2.2f, ToadSkin);
            m.Append(Beast.Emboss(skin, 0.5f, (p, n) => 0.28f * (Noise.At(p.x * 0.75f + 50f, p.y * 0.75f, p.z * 0.75f) - 0.5f) * V3.Step(-0.3f, 0.3f, n.y)));
            ToadWarts(m);
            ToadMouth(m);
            for (int s = -1; s <= 1; s += 2)
            {
                Xform mirror = Xform.Scale(s, 1f, 1f);
                ToadEye(m, s);
                // 얼굴에도 사마귀 몇 개: 눈 밑과 입가
                for (int i = 0; i < 4; i++)
                {
                    float a = (38f + i * 17f + s * 3f) * V3.Deg;
                    Vec3f d = V3.Of(s * V3.Sin(a), 0f, -V3.Cos(a)), p = Beast.Onto(ToadBody, V3.Of(d.x * 36f, 20.4f + (i & 1) * 1.5f, -7f + d.z * 36f), V3.Mul(d, -1f));
                    m.Append(ToadWartDome(1.25f - 0.12f * i), Xform.Move(p) * Xform.YTo(Beast.Slope(ToadBody, p)));
                }
                m.Append(ToadFoot(4, 5.6f, 0.78f), mirror * Xform.Move(14.0f, 0f, -14.2f) * Xform.RotY(12f));
                m.Append(ToadFoot(5, 8.2f, 0.62f), mirror * Xform.Move(21.0f, 0f, 5.0f) * Xform.RotY(16f));
                m.Append(Shapes.Ball(0.75f, 0.55f, 0.6f, 8, Paint.Of(0.03f, 0.022f, 0.012f, 0f, 0.3f).Cavity(0.3f)),
                    Xform.Move(Beast.Onto(ToadBody, V3.Of(s * 2.7f, 22.4f, -40f), V3.Of(0f, 0f, 1f))));
            }
            return Beast.Seat(new MeshData().Append(m, Xform.Move(0f, 0f, -1.5f) * Xform.RotY(13f)));
        }

        /// <summary>두꺼비 몸의 거리 함수 (mm). 앞이 z = −20, 엉덩이가 z = 25다.</summary>
        static float ToadBody(Vec3f p)
        {
            Vec3f q = V3.Of(Math.Abs(p.x), p.y, p.z);
            float d = Sculpt.Egg(q, V3.Of(0f, 11.8f, 9f), 18.6f, 12.0f, 16.0f);
            d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(0f, 12.8f, -3f), 16.2f, 12.4f, 13.0f), 5f);
            if (p.z < 12f)
            {
                // 아래턱과 멱, 그 위에 넓적한 머리: 둘을 얕게만 붙여 입 자리에 골이 남는다
                d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(0f, 13.8f, -8.2f), 14.4f, 7.4f, 11.2f), 2.0f);
                d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(0f, 20.6f, -8.8f), 15.4f, 6.4f, 12.0f), 0.9f);
                // 눈두덩과 귀 뒤의 독샘
                d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(9.0f, 24.0f, -7.0f), 5.6f, 5.4f, 5.8f), 1.6f);
                d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(12.2f, 20.6f, 3.0f), 4.0f, 3.6f, 6.4f), 1.0f);
                // 앞다리: 어깨, 팔꿈치, 손목
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(13.2f, 12.6f, -5.5f), V3.Of(18.2f, 7.8f, -6.8f), 4.9f, 3.9f), 1.6f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(18.2f, 7.8f, -6.8f), V3.Of(14.0f, 1.6f, -13.6f), 3.8f, 2.3f), 1.2f);
            }
            if (p.z > -9f)
            {
                // 접은 뒷다리: 허벅지, 무릎, 정강이, 긴 발
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(14.5f, 9.4f, 16f), V3.Of(21.4f, 10.6f, 2.6f), 7.4f, 4.9f), 1.0f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(22.2f, 8.4f, 3.0f), V3.Of(21.6f, 3.0f, 16.5f), 3.6f, 2.8f), 0.8f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(21.6f, 2.2f, 16.5f), V3.Of(21.4f, 1.4f, 4.6f), 2.5f, 1.9f), 0.8f);
            }
            return Math.Max(d, 0.4f - p.y);
        }

        static readonly Paint ToadBack = Paint.Of(0.265f, 0.285f, 0.075f, 0f, 0.27f), ToadDark = Paint.Of(0.060f, 0.062f, 0.024f, 0f, 0.24f);
        static readonly Paint ToadPale = Paint.Of(0.80f, 0.69f, 0.38f, 0f, 0.26f), ToadWart = Paint.Of(0.48f, 0.38f, 0.12f, 0f, 0.22f);

        static Paint ToadSkin(Vec3f p, Vec3f n)
        {
            float x = Math.Abs(p.x), blot = Noise.Fbm(x * 0.17f + 3f, p.y * 0.15f, p.z * 0.17f + 9f, 2);
            Paint c = Paint.Lerp(ToadBack, ToadDark, V3.Step(0.50f, 0.60f, blot));
            c = c.Shade(0.8f + 0.45f * Noise.At(p.x * 0.8f, p.y * 0.8f + 20f, p.z * 0.8f));
            // 등 한가운데의 밝은 줄, 다리의 가로 띠
            c = Paint.Lerp(c, ToadPale.Shade(0.75f), 0.8f * V3.Step(1.5f, 0.5f, x) * V3.Step(0.3f, 0.7f, n.y) * V3.Step(-17f, -10f, p.z));
            if (x > 17.5f && p.y < 17f) c = Paint.Lerp(c, ToadDark, 0.85f * V3.Step(0.2f, 0.6f, V3.Sin(p.z * 0.85f + 1f)));
            // 멱과 배는 누렇게 옅고 잔점이 있다
            float under = Math.Max(V3.Step(-0.02f, -0.45f, n.y), x < 13.6f && p.z < -7f ? V3.Step(18.0f, 15.6f, p.y) : 0f);
            Paint pale = Paint.Lerp(ToadPale, ToadBack.Shade(0.8f), 0.7f * V3.Step(0.62f, 0.74f, Noise.At(p.x * 0.6f + 5f, p.y * 0.6f, p.z * 0.6f)));
            c = Paint.Lerp(c, pale, under);
            // 윗입술의 밝은 테
            return p.z < -4f ? Paint.Lerp(c, ToadPale.Shade(0.72f), 0.75f * V3.Step(1.6f, 0.5f, Math.Abs(p.y - 18.9f)) * V3.Step(0.2f, -0.2f, n.z)) : c;
        }

        /// <summary>등과 옆구리에 사마귀를 뿌린다. 위에서 내린 선이 살갗에 닿는 자리에, 서로 겹치지 않게 큰 것부터 얹는다.</summary>
        static void ToadWarts(MeshData m)
        {
            const int count = 50;
            var rng = new XorShift32(4417u);
            var at = new Vec3f[count];
            var size = new float[count];
            int made = 0;
            for (int tries = 0; tries < 900 && made < count; tries++)
            {
                float r = V3.Mix(2.15f, 0.75f, (float)Math.Sqrt(made / (float)count)) * (0.9f + 0.25f * rng.NextFloat());
                float x = (rng.NextFloat() * 2f - 1f) * 25f, z = V3.Mix(-9f, 24f, rng.NextFloat()), q = Math.Abs(x);
                // 눈과 등줄은 비워 둔다
                if (q < 2.2f || (z < 0f && q > 3f && q < 16f)) continue;
                Vec3f p = Beast.Onto(ToadBody, V3.Of(x * 1.25f, 44f, z), V3.Of(-x * 0.25f, -36f, 0f));
                if (p.y < 4f) continue;
                bool free = true;
                for (int i = 0; i < made && free; i++) free = V3.Dist(at[i], p) > (size[i] + r) * 1.12f;
                if (!free) continue;
                at[made] = p;
                size[made++] = r;
                m.Append(ToadWartDome(r), Xform.Move(p) * Xform.YTo(Beast.Slope(ToadBody, p)));
            }
        }

        static MeshData ToadWartDome(float r)
        {
            Paint foot = Paint.Lerp(ToadBack, ToadDark, 0.6f).Cavity(0.6f);
            return Shapes.Lathe(Shapes.Profile(r * 1.12f, -0.35f * r, r * 0.92f, r * 0.20f, r * 0.55f, r * 0.50f, 0f, r * 0.60f), r > 1.3f ? 8 : 6, foot, 180f, null,
                (a, y) => Paint.Lerp(foot, ToadWart, V3.Step(0.05f, 0.55f, y / r)));
        }

        /// <summary>귀밑까지 찢어진 입: 턱과 머리 사이의 골을 따라 검은 선을 눕힌다. 가운데는 처지고 끝은 살짝 올라가 거만하다.</summary>
        static void ToadMouth(MeshData m)
        {
            const int n = 26;
            var path = new Vec3f[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float k = i / (float)n * 2f - 1f, a = k * 88f * V3.Deg, y = 17.3f - 0.5f * V3.Cos(k * V3.Pi) + 1.3f * V3.Step(0.72f, 1f, Math.Abs(k));
                Vec3f d = V3.Of(V3.Sin(a), 0f, -V3.Cos(a));
                path[i] = Beast.Onto(ToadBody, V3.Of(d.x * 34f, y, -6f + d.z * 34f), V3.Mul(d, -1f));
                path[i] = V3.Mad(path[i], d, 0.05f);
            }
            m.Append(Shapes.Tube(path, k => 0.72f * (0.55f + 0.45f * V3.Step(0f, 0.08f, Math.Min(k, 1f - k))), 6, false, Paint.Of(0.040f, 0.020f, 0.014f, 0f, 0.35f).Cavity(0.4f), 1f, V3.Up, true, 180f));
        }

        static void ToadEye(MeshData m, int s)
        {
            const float r = 5.1f;
            Vec3f eye = V3.Of(s * 9.4f, 25.2f, -9.4f), gaze = V3.Norm(V3.Of(s * 0.42f - 0.04f, 0.40f, -0.85f));
            Paint gold = Paint.Of(1f, 0.66f, 0.10f, 0.25f, 0.07f).Glow(0.22f);
            m.Append(Beast.Orb(r, gaze, 20, gold, Paint.Of(0.42f, 0.17f, 0.02f, 0.2f, 0.09f)), Xform.Move(eye));
            Beast.Pupil(m, eye, r, gaze, 3.5f, 1.55f, 0.35f, Paint.Of(0.012f, 0.010f, 0.008f, 0f, 0.05f));
            Paint lid = Paint.Of(0.30f, 0.29f, 0.085f, 0f, 0.24f);
            m.Append(Beast.Lid(r, 0.80f, gaze, 21f, s * -7f, true, 18, lid).Repaint((p, n, c) => Paint.Lerp(c, ToadDark, 0.8f * V3.Step(0.54f, 0.62f, Noise.At(p.x * 0.42f + 7f, p.y * 0.42f + s, p.z * 0.42f)))), Xform.Move(eye));
            m.Append(Beast.Lid(r, 0.55f, gaze, 30f, 0f, false, 18, ToadPale.Shade(0.62f)), Xform.Move(eye));
            Beast.Glint(m, eye, r, V3.Add(gaze, V3.Of(-0.26f, 0.16f, 0f)), 0.62f);
        }

        /// <summary>발: 벌린 발가락과 둥근 끝. 발목이 원점이고 앞은 −z, spread는 벌어진 정도.</summary>
        static MeshData ToadFoot(int toes, float reach, float spread)
        {
            var m = new MeshData();
            Paint skin = ToadPale.Shade(0.72f), tip = Paint.Of(0.80f, 0.60f, 0.28f, 0f, 0.18f);
            m.Append(Shapes.Ball(2.6f, 1.3f, 2.5f, 9, ToadBack.Shade(0.9f)), Xform.Move(0f, 1.3f, 0f));
            for (int i = 0; i < toes; i++)
            {
                float k = i / (toes - 1f) * 2f - 1f, a = k * spread, len = reach * (1f - 0.22f * k * k);
                Vec3f d = V3.Of(V3.Sin(a), 0f, -V3.Cos(a)), p = V3.Mad(V3.Of(k * 1.1f, 1.35f, -0.6f), d, 0.4f), q = V3.Mad(V3.Of(0f, 1.55f, 0f), d, len * 0.6f), e = V3.Mad(V3.Of(0f, 0.85f, 0f), d, len);
                m.Append(Shapes.Tube(new[] { p, q, e }, t => 1.15f - 0.30f * t, 5, false, skin, 1f, null, false, 180f, (t, w) => Paint.Lerp(ToadBack, skin, V3.Step(0.2f, 0.8f, t))));
                m.Append(Shapes.Ball(1.22f, 0.92f, 1.22f, 6, tip), Xform.Move(e.x, 0.92f, e.z));
            }
            return m;
        }

        // ───── 뱀 ─────

        /// <summary>
        /// 마름모무늬 독사. 두 칸을 S자로 채우고 앞에서 목을 세워 이쪽을 노려본다. 두 칸짜리로 읽히도록 몸을 굵게, 굽이를 크게 두었다.
        /// 몸은 배가 납작한 단면을 길을 따라 이은 관이고, 무늬는 등뼈에서 잰 각과 길이로 칠한다.
        /// </summary>
        static MeshData Snake()
        {
            var m = new MeshData();
            m.Append(SnakeCoils());
            m.Append(SnakeHead(), Xform.Move(-1.0f, 29.4f, -37.6f) * Xform.RotY(10f) * Xform.RotX(4f) * Xform.Scale(1.17f));
            return Beast.Seat(m);
        }

        /// <summary>k(0 꼬리 ~ 1 목)에서의 몸 굵기 (mm).</summary>
        static float SnakeGirth(float k)
        {
            float r = V3.Mix(0.7f, 7.1f, (float)Math.Pow(V3.Clamp01(k / 0.48f), 0.75));
            return V3.Mix(r, 4.3f, V3.Step(0.70f, 0.97f, k));
        }

        static MeshData SnakeCoils()
        {
            const int sides = 20, rows = 148;
            const float flat = 0.74f;       // 배가 눌린 높이
            // y는 바닥에 놓였을 때보다 얼마나 떠 있는가다
            Vec3f[] path = SnakeEven(Shapes.Spline(new[]
            {
                V3.Of(8.5f, 0.6f, 47f), V3.Of(15.5f, 0f, 52.0f), V3.Of(21.0f, 0f, 45f), V3.Of(13.5f, 0f, 36.5f), V3.Of(-4f, 0f, 36f), V3.Of(-17.5f, 0f, 27f),
                V3.Of(-14.5f, 0f, 12.5f), V3.Of(2f, 0f, 8.5f), V3.Of(17.0f, 0f, 1f), V3.Of(17.5f, 0f, -14f), V3.Of(3f, 0f, -20f), V3.Of(-12.5f, 0f, -24.5f),
                V3.Of(-17.0f, 0.6f, -35.5f), V3.Of(-9.0f, 5.0f, -43.0f), V3.Of(-2.0f, 13.5f, -41.5f), V3.Of(-0.6f, 21.5f, -37.0f), V3.Of(-0.8f, 25.8f, -35.8f), V3.Of(-1.2f, 26.6f, -39.5f),
            }, 10), rows);
            var m = new MeshData();
            float phase = 0f;
            for (int i = 0; i <= rows; i++)
            {
                float k = i / (float)rows, r = SnakeGirth(k);
                Vec3f t = V3.Norm(V3.Sub(path[Math.Min(rows, i + 1)], path[Math.Max(0, i - 1)]));
                if (i > 0) phase += V3.Dist(path[i], path[i - 1]) / (4.2f + 1.45f * r);
                // 선 목에서는 등이 뒤(+z)를 보아 배가 이쪽으로 드러난다
                Vec3f up = V3.Lerp(V3.Up, V3.Of(0f, 0.75f, 0.75f), V3.Step(0.80f, 0.90f, k));
                up = V3.Norm(V3.Mad(up, t, -V3.Dot(up, t)));
                Vec3f side = V3.Cross(up, t), c = V3.Of(path[i].x, path[i].y + flat * r, path[i].z);
                for (int s = 0; s <= sides; s++)
                {
                    float w = V3.Tau * (s % sides) / sides, a = w - 0.32f * V3.Sin(w);
                    // 엇갈린 비늘: 이웃한 정점을 번갈아 돋우고 밝힌다
                    bool scale = ((i + s % sides) & 1) == 0;
                    float bump = r * (scale ? 1.018f : 0.972f), high = Math.Max(V3.Cos(a) * bump, -flat * r);
                    m.Add(V3.Add(c, V3.Add(V3.Mul(up, high), V3.Mul(side, V3.Sin(a) * bump * 1.04f))), V3.Up, new Vec2f(k, w), SnakeSkin(phase, a > V3.Pi ? V3.Tau - a : a, scale, (i & 1) == 0));
                }
            }
            for (int i = 0; i < rows; i++)
                for (int s = 0; s < sides; s++)
                {
                    int p = i * (sides + 1) + s, q = p + sides + 1;
                    // 대각선은 늘 어두운 정점끼리 잇는다: 밝은 정점이 하나씩 떨어져 비늘 한 장으로 보인다
                    if (((i + s) & 1) != 0) m.Quad(p, q, q + 1, p + 1);
                    else m.Quad(q, q + 1, p + 1, p);
                }
            return m.Smooth(180f);
        }

        /// <summary>길을 같은 간격으로 다시 나눈다. 비늘과 무늬가 굽이에서 뭉치지 않는다.</summary>
        static Vec3f[] SnakeEven(Vec3f[] path, int rows)
        {
            float total = 0f, gone = 0f;
            for (int i = 1; i < path.Length; i++) total += V3.Dist(path[i], path[i - 1]);
            var even = new Vec3f[rows + 1];
            int at = 1;
            for (int i = 0; i <= rows; i++)
            {
                float want = total * i / rows, step = V3.Dist(path[at], path[at - 1]);
                while (at < path.Length - 1 && gone + step < want) { gone += step; at++; step = V3.Dist(path[at], path[at - 1]); }
                even[i] = V3.Lerp(path[at - 1], path[at], V3.Clamp01((want - gone) / Math.Max(1e-5f, step)));
            }
            return even;
        }

        static readonly Paint SnakeGreen = Paint.Of(0.30f, 0.38f, 0.050f, 0f, 0.30f), SnakeInk = Paint.Of(0.050f, 0.040f, 0.022f, 0f, 0.22f);
        static readonly Paint SnakeCream = Paint.Of(0.86f, 0.76f, 0.40f, 0f, 0.28f);

        /// <summary>a는 등에서 잰 각 (0 등, π 배), phase는 마름모 한 개가 1인 길이.</summary>
        static Paint SnakeSkin(float phase, float a, bool scale, bool even)
        {
            float u = Math.Abs((phase - (float)Math.Floor(phase)) * 2f - 1f), d = u + a / 1.30f;
            // 검은 마름모, 크림색 테, 그 사이 옆구리의 작은 점
            Paint c = Paint.Lerp(SnakeInk, SnakeCream, V3.Step(0.74f, 0.86f, d));
            c = Paint.Lerp(c, SnakeGreen, V3.Step(1.04f, 1.18f, d));
            c = Paint.Lerp(c, Paint.Of(0.36f, 0.17f, 0.045f, 0f, 0.24f), V3.Step(0.42f, 0.26f, d));
            c = Paint.Lerp(c, SnakeInk, V3.Step(0.44f, 0.30f, (1f - u) + Math.Abs(a - 1.72f) * 1.1f));
            c = c.Shade(scale ? 1.22f : 0.62f);
            Paint belly = even ? SnakeCream : SnakeCream.Shade(0.60f).Cavity(0.7f);
            return Paint.Lerp(c, belly, V3.Step(2.02f, 2.22f, a));
        }

        /// <summary>머리의 거리 함수. 원점은 목에 끼우는 자리, 코끝이 z = −14다. 뺨이 벌어진 세모꼴이고 눈썹뼈가 눈을 누른다.</summary>
        static float SnakeSkull(Vec3f p)
        {
            Vec3f q = V3.Of(Math.Abs(p.x), p.y, p.z);
            float d = Sculpt.Egg(q, V3.Of(0f, 0.6f, -3.4f), 6.0f, 3.9f, 6.4f);
            d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(4.3f, -0.2f, -1.6f), 3.6f, 3.3f, 5.0f), 1.8f);
            d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(0f, 0.6f, -6f), V3.Of(0f, 0.2f, -11.2f), 4.0f, 2.8f), 2.4f);
            // 아래턱은 얕게만 붙여 입 자리에 골이 남는다
            d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(0f, -2.6f, -5.6f), 5.2f, 2.1f, 7.8f), 0.6f);
            d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(4.9f, 3.3f, -4.2f), V3.Of(2.8f, 2.9f, -9.2f), 1.5f, 0.9f), 0.9f);
            return d;
        }

        static Paint SnakeFace(Vec3f p, Vec3f n)
        {
            float x = Math.Abs(p.x);
            Paint c = SnakeGreen.Shade(0.85f + 0.4f * Noise.At(p.x * 1.3f + 4f, p.y, p.z * 1.3f));
            // 정수리의 검은 화살촉과 크림색 테, 눈에서 뺨으로 흐르는 검은 줄
            float arrow = Math.Abs(x - V3.Mix(0.2f, 3.9f, V3.Clamp01((p.z + 11.5f) / 11f)));
            c = Paint.Lerp(c, SnakeInk, V3.Step(1.05f, 0.45f, arrow) * V3.Step(0.35f, 0.7f, n.y));
            c = Paint.Lerp(c, SnakeInk, V3.Step(1.25f, 0.7f, Math.Abs(p.y - 0.9f - 0.10f * (p.z + 7f))) * V3.Step(0.3f, 0.6f, Math.Abs(n.x)) * V3.Step(-8.5f, -7f, p.z));
            return Paint.Lerp(c, SnakeCream, V3.Step(-0.9f, -1.6f, p.y));
        }

        static MeshData SnakeHead()
        {
            var m = new MeshData();
            m.Append(Sculpt.Mesh(SnakeSkull, V3.Of(-9.5f, -6f, -15.5f), V3.Of(9.5f, 6.5f, 5f), 1.12f, SnakeFace));
            const int n = 20;
            var path = new Vec3f[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float k = i / (float)n * 2f - 1f, a = k * 112f * V3.Deg;
                Vec3f d = V3.Of(V3.Sin(a), 0f, -V3.Cos(a));
                float y = -1.35f + 0.9f * V3.Step(0.55f, 1f, Math.Abs(k));
                path[i] = Beast.Onto(SnakeSkull, V3.Of(d.x * 22f, y, -5f + d.z * 22f), V3.Mul(d, -1f));
            }
            m.Append(Shapes.Tube(path, k => 0.34f, 5, false, SnakeInk.Cavity(0.4f), 1f, V3.Up, true, 180f));
            for (int s = -1; s <= 1; s += 2)
            {
                const float r = 2.25f;
                Vec3f eye = V3.Of(s * 3.75f, 1.35f, -7.6f), gaze = V3.Norm(V3.Of(s * 0.62f, 0.26f, -0.74f));
                m.Append(Beast.Orb(r, gaze, 18, Paint.Of(1f, 0.58f, 0.06f, 0.1f, 0.06f).Glow(0.5f), Paint.Of(0.45f, 0.13f, 0.01f, 0f, 0.09f)), Xform.Move(eye));
                Beast.Pupil(m, eye, r, gaze, 0.50f, 1.85f, 0.75f, Paint.Of(0.01f, 0.008f, 0.006f, 0f, 0.05f));
                m.Append(Beast.Lid(r, 0.45f, gaze, 27f, s * -18f, true, 16, Paint.Lerp(SnakeGreen, SnakeInk, 0.55f)), Xform.Move(eye));
                Beast.Glint(m, eye, r, V3.Add(gaze, V3.Of(-0.22f, 0.22f, 0f)), 0.32f);
                m.Append(Shapes.Ball(0.38f, 0.38f, 0.38f, 6, SnakeInk.Cavity(0.3f)), Xform.Move(Beast.Onto(SnakeSkull, V3.Of(s * 1.3f, 1.2f, -25f), V3.Of(0f, 0f, 1f))));
            }
            SnakeTongue(m);
            return m;
        }

        /// <summary>날름거리는 혀: 뿌리는 하나, 끝은 두 갈래로 벌어져 위아래로 휜다.</summary>
        static void SnakeTongue(MeshData m)
        {
            Paint red = Paint.Of(0.62f, 0.030f, 0.045f, 0f, 0.18f).Glow(0.25f);
            Vec3f fork = V3.Of(0f, -2.5f, -17.2f);
            m.Append(Shapes.Tube(Shapes.Spline(new[] { V3.Of(0f, -1.5f, -11.5f), V3.Of(0f, -1.5f, -14.6f), fork }, 3), k => 0.72f, 6, false, red, 1f, V3.Up, true, 180f));
            for (int s = -1; s <= 1; s += 2)
                m.Append(Shapes.Tube(Shapes.Spline(new[] { V3.Of(0f, -2.4f, -16.8f), V3.Of(s * 1.3f, -2.9f, -18.2f), V3.Of(s * 3.0f, -1.9f, -19.4f) }, 3), k => V3.Mix(0.62f, 0.18f, k), 5, false, red, 1f, V3.Up, true, 180f));
        }
    }
}
