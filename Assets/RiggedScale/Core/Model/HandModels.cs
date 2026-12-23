using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>손의 모양: 테이블에 얹은 손, 위에서 쥔 손(도장, 추), 손가락을 튕기는 손.</summary>
    public enum HandShape { Rest, Grip, Snap }

    /// <summary>
    /// 보스의 오른손과 소매. 왼손은 x를 뒤집어 쓴다. 원점은 손바닥 가운데의 바닥(테이블에 닿는 높이)이고,
    /// 손가락은 −z(플레이어 쪽), 소매는 +z로 0.5쯤 뻗어 어둠 속으로 들어간다.
    /// Grip은 원점 위로 선 손잡이(지름 약 0.02)를 손가락으로 감싼 모양이다: 도장의 손잡이가 원점에서 +y로 지나간다.
    /// </summary>
    public static class HandModels
    {
        public static readonly string[] Bosses = { "moneylender", "appraiser", "captain", "zealot", "devil" };

        public static string Name(string boss, HandShape shape) { return "hand_" + boss + "_" + shape.ToString().ToLowerInvariant(); }

        public static MeshData Build(string boss, HandShape shape)
        {
            var form = new Form(new Look(), shape);
            var m = new MeshData();
            form.Skin(m, s => Paint.Of(0.75f, 0.55f, 0.45f, 0f, 0.6f));
            return m;
        }

        // 손의 좌표: x는 엄지 쪽, y는 손등 쪽, −z는 손끝 쪽이고 손목이 원점이다. 주인은 +z에 앉아 −z를 본다.
        // 왼손 좌표계에서 주인의 오른쪽은 up × forward = (0,1,0) × (0,0,−1) = −x이므로, 손바닥을 엎은 오른손의 엄지는 +x에 온다.

        /// <summary>손의 생김새. 길이는 m, 비율은 보통 어른 손이 1이다.</summary>
        sealed class Look
        {
            public float fat = 1f, length = 1f, wide = 1f, thick = 1f;
            public float knuckle = 1f;          // 손가락 뿌리 관절이 솟은 정도 (음수면 살에 묻혀 보조개가 된다)
            public float joint = 1f;            // 손가락 마디가 굵은 정도
            public float tendon = 0.5f;         // 손등의 힘줄
            public float crease = 1f;           // 마디의 주름
        }

        // ───── 손가락 ─────

        /// <summary>
        /// 손가락 하나: 관절 셋과 끝, 마디마다의 축과 굵기. 단면은 등과 바닥의 두께가 다른 타원이다.
        /// 자리는 (s, 각)으로 말한다: s는 뿌리 관절에서 잰 길이, 각은 등이 0이고 엄지 쪽이 +다.
        /// </summary>
        sealed class Digit
        {
            public readonly Vec3f[] joint = new Vec3f[4], dir = new Vec3f[3], up = new Vec3f[3];
            public Vec3f side;
            public readonly float[] len = new float[3], from = new float[4], bend = new float[3];
            // 굵기: 뿌리, 첫 마디, 둘째 관절, 둘째 마디, 끝 관절, 끝 마디, 손끝
            public readonly float[] wide = new float[7], back = new float[7], belly = new float[7];
            public float tip;                   // 손끝이 앞으로 둥글게 나온 길이
            public float root;                  // 손바닥과 섞이는 너비
            public float crease;
            public Vec3f mid;                   // 감싸는 공
            public float reach;

            /// <summary>뿌리의 자리와 방향에서 마디를 차례로 굽혀 나간다 (도).</summary>
            public void Pose(Vec3f at, Vec3f forward, Vec3f dorsal, float b0, float b1, float b2)
            {
                forward = V3.Norm(forward);
                dorsal = V3.Norm(V3.Mad(dorsal, forward, -V3.Dot(dorsal, forward)));
                side = V3.Cross(dorsal, forward);
                side = V3.Mul(side, -1f);
                bend[0] = b0; bend[1] = b1; bend[2] = b2;
                joint[0] = at;
                Vec3f f = forward, u = dorsal;
                for (int k = 0; k < 3; k++)
                {
                    float c = V3.Cos(bend[k] * V3.Deg), n = V3.Sin(bend[k] * V3.Deg);
                    Vec3f f1 = V3.Add(V3.Mul(f, c), V3.Mul(u, -n)), u1 = V3.Add(V3.Mul(u, c), V3.Mul(f, n));
                    f = f1; u = u1;
                    dir[k] = f; up[k] = u;
                    joint[k + 1] = V3.Mad(joint[k], f, len[k]);
                    from[k + 1] = from[k] + len[k];
                }
                mid = V3.Mul(V3.Add(V3.Add(joint[0], joint[1]), V3.Add(joint[2], joint[3])), 0.25f);
                reach = 0f;
                for (int k = 0; k < 4; k++) reach = Math.Max(reach, V3.Dist(mid, joint[k]));
                reach += Math.Max(wide[0], Math.Max(back[0], belly[0])) + 0.002f;
            }

            /// <summary>살갗까지의 거리. s는 그 자리의 길이, top은 등 쪽 1에서 바닥 쪽 −1.</summary>
            public float Dist(Vec3f p, out float s, out float top)
            {
                float d = 1f, near = 1f;
                s = 0f; top = 0f;
                for (int k = 0; k < 3; k++)
                {
                    float x = p.x - joint[k].x, y = p.y - joint[k].y, z = p.z - joint[k].z;
                    float raw = x * dir[k].x + y * dir[k].y + z * dir[k].z;
                    float t = raw < 0f ? 0f : (raw > len[k] ? len[k] : raw), over = raw - t;
                    float du = x * up[k].x + y * up[k].y + z * up[k].z, ds = x * side.x + y * side.y + z * side.z;
                    float h = t / len[k] * 2f;
                    int a = k * 2;
                    if (h > 1f) { a++; h -= 1f; }
                    h = h * h * (3f - 2f * h);
                    float rw = wide[a] + (wide[a + 1] - wide[a]) * h;
                    float ru = du > 0f ? back[a] + (back[a + 1] - back[a]) * h : belly[a] + (belly[a + 1] - belly[a]) * h;
                    float rl = k == 2 && over > 0f ? tip : (rw + ru) * 0.5f;
                    float qs = ds / rw, qu = du / ru, ql = over / rl;
                    float q = (float)Math.Sqrt(qs * qs + qu * qu + ql * ql);
                    float gs = qs / rw, gu = qu / ru, gl = ql / rl;
                    float g = (float)Math.Sqrt(gs * gs + gu * gu + gl * gl);
                    float e = g < 1e-3f ? -Math.Min(rw, ru) : q * (q - 1f) / g;
                    if (e < near)
                    {
                        near = e;
                        s = from[k] + (k == 2 ? raw : t);
                        top = du / ((float)Math.Sqrt(du * du + ds * ds) + 1e-6f);
                    }
                    d = k == 0 ? e : Soft(d, e, 0.0024f);
                }
                if (d < 0.004f) d += Fold(s, top);
                return d;
            }

            public float Dist(Vec3f p) { float s, top; return Dist(p, out s, out top); }

            /// <summary>마디의 주름이 파인 깊이.</summary>
            float Fold(float s, float top)
            {
                float d = 0f;
                for (int j = 1; j <= 2; j++)
                {
                    float x = s - from[j];
                    if (x < -0.009f || x > 0.009f) continue;
                    float straight = V3.Clamp01(1f - bend[j] / 80f);
                    if (top > 0f) d += 0.00042f * crease * (0.25f + 0.75f * straight) * top * top * Wrinkle(x, j == 1 ? 4 : 2);
                    else d += 0.0008f * top * top * Notch(x, 0.0012f);
                }
                if (top < 0f) d += 0.0007f * top * top * Notch(s - from[1] * 0.48f, 0.0012f);
                return d;
            }

            /// <summary>등 쪽 주름의 깊이 (0~1): 관절 앞뒤로 나란한 골 count개. 그물의 줄이 이 골에 놓인다.</summary>
            public static float Wrinkle(float x, int count)
            {
                float v = Math.Max(Notch(x - 0.0012f, 0.0006f), Notch(x + 0.0012f, 0.0006f));
                if (count > 2) v = Math.Max(v, 0.8f * Math.Max(Notch(x - 0.0036f, 0.0006f), Notch(x + 0.0036f, 0.0006f)));
                return v;
            }

            /// <summary>s에서의 가운데, 앞, 등 방향. 관절에서는 두 마디의 방향이 부채처럼 이어진다.</summary>
            public void Frame(float s, out Vec3f c, out Vec3f f, out Vec3f u)
            {
                int k = s < from[1] ? 0 : (s < from[2] ? 1 : 2);
                c = V3.Mad(joint[k], dir[k], Math.Min(s, from[3]) - from[k]);
                f = dir[k]; u = up[k];
                const float w = 0.0060f;
                for (int j = 1; j <= 2; j++)
                {
                    float h = (s - from[j]) / w * 0.5f + 0.5f;
                    if (h <= 0f || h >= 1f) continue;
                    f = V3.Norm(V3.Lerp(dir[j - 1], dir[j], h));
                    u = V3.Norm(V3.Lerp(up[j - 1], up[j], h));
                }
            }
        }

        static float Notch(float x, float w) { float k = x / w; return 1f / (1f + k * k * (1f + k * k)); }

        static float Soft(float a, float b, float k)
        {
            float h = k - Math.Abs(a - b), m = a < b ? a : b;
            return h > 0f ? m - h * h * 0.25f / k : m;
        }

        /// <summary>살갗의 한 점: 칠하는 함수가 어디인지 알고 색을 고른다.</summary>
        struct Spot
        {
            public int part;            // 0 엄지 … 4 새끼, 5 손바닥
            public float s;             // 손가락: 뿌리에서 잰 길이. 손바닥: 손목 0에서 뿌리 관절 1까지
            public float top;           // 등 쪽 1, 바닥 쪽 −1
            public float g;             // 손바닥: 검지 0 … 새끼 3의 줄
            public Vec3f p, n;          // 손의 좌표
            public float open;          // 트인 정도 (0 틈)
            public Digit digit;
        }

        /// <summary>둥근 막대 덩어리 하나 (손바닥을 쌓는 흙덩이).</summary>
        struct Lump
        {
            public Vec3f a, ab;
            public float inv, ra, rb, k;
        }

        // ───── 손 전체 ─────

        /// <summary>
        /// 자세를 잡은 손의 거리 함수와, 그것을 감싸는 그물. 손바닥과 손가락 다섯을 저마다의 그물로 뜨되,
        /// 맞닿는 데서는 모두 같은 면(섞은 거리 함수의 0) 위에 놓여서 이음매가 보이지 않는다.
        /// </summary>
        sealed class Form
        {
            public readonly Digit[] digits = new Digit[5];
            public readonly Look look;
            public Xform root;                              // 손의 좌표 → 모델의 좌표
            public Vec3f arm;                               // 손목에서 팔꿈치 쪽 (손의 좌표)
            public Vec3f armUp;
            readonly List<Lump> lumps = new List<Lump>();
            readonly Vec3f[] bases = new Vec3f[4], heads = new Vec3f[4];       // 손등뼈의 두 끝: 검지 … 새끼
            readonly Vec3f[] webFrom = new Vec3f[3], webTo = new Vec3f[3];     // 손가락 사이 물갈퀴의 심
            Vec3f webA, webB, webC;                         // 엄지와 검지 사이의 살
            float webR;
            float wristW, wristH;

            static Vec3f Mm(float r, float u, float f) { return V3.Of(r * 0.001f, u * 0.001f, -f * 0.001f); }

            public Form(Look look, HandShape shape)
            {
                this.look = look;
                Bones();
                PoseRest();
                Flesh();
            }

            // 뼈의 길이와 굵기 (mm): 엄지, 검지, 중지, 약지, 새끼
            static readonly float[][] Lengths =
            {
                new[] { 45f, 32f, 20f }, new[] { 42f, 24f, 16f }, new[] { 46f, 28f, 17f }, new[] { 43f, 27f, 17f }, new[] { 34f, 20f, 15f },
            };
            static readonly float[] Thick = { 1.10f, 1.00f, 1.02f, 0.96f, 0.85f };
            static readonly float[] Wide = { 9.6f, 9.1f, 9.3f, 8.5f, 8.3f, 8.0f, 6.9f }, Back = { 9.0f, 7.6f, 8.2f, 7.0f, 6.9f, 5.9f, 4.8f }, Belly = { 9.8f, 9.4f, 8.0f, 8.6f, 7.2f, 7.8f, 5.6f };
            static readonly float[] ThumbWide = { 12.5f, 11.0f, 10.4f, 9.6f, 10.2f, 10.4f, 8.4f }, ThumbBack = { 11.0f, 9.8f, 9.6f, 8.0f, 8.0f, 6.6f, 5.0f }, ThumbBelly = { 12.5f, 11.5f, 9.8f, 9.4f, 8.2f, 8.8f, 6.0f };

            void Bones()
            {
                for (int i = 0; i < 5; i++)
                {
                    var d = digits[i] = new Digit();
                    for (int k = 0; k < 3; k++) d.len[k] = Lengths[i][k] * 0.001f * (i == 0 && k == 0 ? 1f : look.length);
                    for (int k = 0; k < 7; k++)
                    {
                        float swell = k == 2 || k == 4 ? look.joint : 1f, scale = 0.001f * look.fat * swell * (i == 0 ? 1f : Thick[i]);
                        d.wide[k] = (i == 0 ? ThumbWide : Wide)[k] * scale;
                        d.back[k] = (i == 0 ? ThumbBack : Back)[k] * scale;
                        d.belly[k] = (i == 0 ? ThumbBelly : Belly)[k] * scale;
                    }
                    d.tip = d.wide[6] * 1.05f;
                    d.root = i == 0 ? 0.012f : 0.007f;
                    d.crease = look.crease;
                }
                float w = look.wide;
                bases[0] = Mm(13f * w, 1f, 14f); bases[1] = Mm(4f * w, 2.5f, 13f); bases[2] = Mm(-6f * w, 2f, 12f); bases[3] = Mm(-15f * w, -1f, 10f);
                heads[0] = Mm(26f * w, 0f, 88f); heads[1] = Mm(5f * w, 2.5f, 91f); heads[2] = Mm(-14.5f * w, 1f, 84f); heads[3] = Mm(-31.5f * w, -3f, 74f);
                wristW = 0.0285f * w;
                wristH = 0.0195f * look.thick;
            }

            void PoseRest()
            {
                root = Xform.Move(0f, 0.030f, 0.052f) * Xform.RotX(8f);
                arm = V3.Norm(V3.Of(-0.05f, 0.02f, 1f));
                armUp = V3.Up;
                float[] spread = { 0f, 6f, 1f, -5f, -13f }, mid = { 0f, 24f, 28f, 30f, 28f }, end = { 0f, 12f, 14f, 15f, 13f };
                for (int i = 1; i < 5; i++)
                {
                    Vec3f f = V3.Of(V3.Sin(spread[i] * V3.Deg), 0f, -V3.Cos(spread[i] * V3.Deg));
                    // 손끝이 테이블에 닿을 때까지 뿌리 관절을 굽힌다
                    float lo = -20f, hi = 80f;
                    for (int n = 0; n < 14; n++)
                    {
                        float b = (lo + hi) * 0.5f;
                        digits[i].Pose(heads[i - 1], f, V3.Up, b, mid[i], end[i]);
                        if (root.Point(digits[i].joint[3]).y - digits[i].belly[6] > 0.0002f) lo = b; else hi = b;
                    }
                }
                var thumb = digits[0];
                float down = -0.8f, high = 0.4f;
                for (int n = 0; n < 14; n++)
                {
                    float y = (down + high) * 0.5f;
                    thumb.Pose(Mm(20f * look.wide, -9f, 15f), V3.Of(0.60f, y, -0.74f), V3.Of(0.62f, 0.78f, 0f), 0f, 14f, 16f);
                    if (root.Point(thumb.joint[3]).y - thumb.wide[6] * 0.95f > 0.0002f) high = y; else down = y;
                }
            }

            void Add(Vec3f a, Vec3f b, float ra, float rb, float k)
            {
                Vec3f ab = V3.Sub(b, a);
                lumps.Add(new Lump { a = a, ab = ab, inv = 1f / Math.Max(1e-10f, V3.Dot(ab, ab)), ra = ra, rb = rb, k = k });
            }

            /// <summary>손바닥을 쌓는다: 손등뼈 넷, 손가락 밑의 두툼한 살, 엄지두덩과 새끼두덩, 손가락 사이의 물갈퀴.</summary>
            void Flesh()
            {
                float w = look.wide, h = look.thick * 0.001f;
                float[] r0 = { 9.0f, 9.5f, 9.0f, 9.0f }, r1 = { 9.2f, 9.4f, 8.8f, 8.2f };
                for (int i = 0; i < 4; i++) Add(bases[i], heads[i], r0[i] * h, r1[i] * h, 0.009f);
                Add(Mm(24f * w, -8f, 78f), Mm(-29f * w, -9f, 66f), 9.4f * h, 8.6f * h, 0.010f);
                Vec3f ball = V3.Lerp(digits[0].joint[0], digits[0].joint[1], 0.62f);
                Add(Mm(11f * w, -12f, 15f), V3.Add(ball, V3.Of(-0.004f, -0.002f, 0f)), 12.5f * h, 10.5f * h, 0.011f);
                Add(Mm(-16f * w, -12f, 10f), Mm(-30f * w, -9f, 56f), 12.0f * h, 9.5f * h, 0.010f);
                Add(Mm(-10f * w, -4f, 3f), Mm(10f * w, -4f, 3f), 15.5f * h, 15.5f * h, 0.012f);
                for (int i = 0; i < 3; i++)
                {
                    Digit a = digits[i + 1], b = digits[i + 2];
                    Vec3f pa = V3.Mad(V3.Mad(a.joint[0], a.dir[0], 0.0135f * look.length), a.up[0], -0.0030f), pb = V3.Mad(V3.Mad(b.joint[0], b.dir[0], 0.0125f * look.length), b.up[0], -0.0030f);
                    webFrom[i] = pa;
                    webTo[i] = pb;
                    Add(pa, pb, 0.0046f * look.fat, 0.0046f * look.fat, 0.006f);
                }
                webA = Mm(25f * w, -7f, 74f);
                webB = V3.Lerp(digits[0].joint[0], digits[0].joint[1], 0.86f);
                webC = Mm(14f * w, -8f, 22f);
                webR = 0.0055f * look.fat;
            }

            /// <summary>손바닥만의 거리 (손목과 팔뚝까지).</summary>
            float Palm(Vec3f p)
            {
                float d = Wrist(p);
                for (int i = 0; i < lumps.Count; i++)
                {
                    Lump l = lumps[i];
                    float x = p.x - l.a.x, y = p.y - l.a.y, z = p.z - l.a.z;
                    float t = (x * l.ab.x + y * l.ab.y + z * l.ab.z) * l.inv;
                    t = t < 0f ? 0f : (t > 1f ? 1f : t);
                    x -= l.ab.x * t; y -= l.ab.y * t; z -= l.ab.z * t;
                    d = Soft(d, (float)Math.Sqrt(x * x + y * y + z * z) - (l.ra + (l.rb - l.ra) * t), l.k);
                }
                return Soft(d, Triangle(p, webA, webB, webC) - webR, 0.008f);
            }

            /// <summary>납작한 손목에서 팔뚝으로 이어지는 타원 기둥.</summary>
            float Wrist(Vec3f p)
            {
                float t = V3.Dot(p, arm), over = t < 0f ? t : 0f;
                float u = V3.Dot(p, armUp) - t * V3.Dot(arm, armUp) + 0.003f;
                Vec3f side = V3.Cross(armUp, arm);
                float s = V3.Dot(p, side), k = V3.Clamp01(t / 0.07f);
                float rw = wristW * (1f + 0.10f * k), rh = wristH * (1f + 0.14f * k), rl = 0.016f;
                float qs = s / rw, qu = u / rh, ql = over / rl;
                float q = (float)Math.Sqrt(qs * qs + qu * qu + ql * ql), gs = qs / rw, gu = qu / rh, gl = ql / rl;
                float g = (float)Math.Sqrt(gs * gs + gu * gu + gl * gl);
                return g < 1e-3f ? -rh : q * (q - 1f) / g;
            }

            static float Triangle(Vec3f p, Vec3f a, Vec3f b, Vec3f c)
            {
                Vec3f ba = V3.Sub(b, a), pa = V3.Sub(p, a), cb = V3.Sub(c, b), pb = V3.Sub(p, b), ac = V3.Sub(a, c), pc = V3.Sub(p, c), n = V3.Cross(ba, ac);
                if (V3.Dot(V3.Cross(ba, n), pa) >= 0f && V3.Dot(V3.Cross(cb, n), pb) >= 0f && V3.Dot(V3.Cross(ac, n), pc) >= 0f)
                    return Math.Abs(V3.Dot(n, pa)) / Math.Max(1e-9f, V3.Len(n));
                return Math.Min(ToEdge(pa, ba), Math.Min(ToEdge(pb, cb), ToEdge(pc, ac)));
            }

            static float ToEdge(Vec3f p, Vec3f e) { return V3.Dist(p, V3.Mul(e, V3.Clamp01(V3.Dot(p, e) / Math.Max(1e-12f, V3.Dot(e, e))))); }

            /// <summary>손가락 i가 s에서 손바닥과 섞이는 너비. 뿌리에서만 섞이고, 굽힌 손끝은 손바닥에 닿아도 붙지 않는다.</summary>
            float Join(int i, float s)
            {
                float end = i == 0 ? digits[0].len[0] * 1.25f : digits[i].len[0] * 0.56f;
                return digits[i].root * V3.Step(end, end * 0.55f, s);
            }

            /// <summary>손 전체의 거리. skip번 손가락은 뺀다.</summary>
            public float Whole(Vec3f p, int skip = -1)
            {
                float d = Palm(p);
                for (int i = 0; i < 5; i++)
                {
                    if (i == skip) continue;
                    Digit g = digits[i];
                    float x = p.x - g.mid.x, y = p.y - g.mid.y, z = p.z - g.mid.z, far = g.reach + d + 0.012f;
                    if (far < 0f || x * x + y * y + z * z > far * far) continue;
                    float s, top, e = g.Dist(p, out s, out top), k = Join(i, s);
                    d = k > 0.0002f ? Soft(d, e, k) : Math.Min(d, e);
                }
                return d;
            }

            // ───── 그물 ─────

            static readonly float[] Around = { 0f, 22f, 44f, 66f, 90f, 118f, 150f, 180f, 210f, 242f, 270f, 294f, 316f, 338f };

            /// <summary>손 전체를 뜬다. 색은 color가 고른다.</summary>
            public void Skin(MeshData m, Func<Spot, Paint> color)
            {
                PalmNet(m, color);
                for (int i = 0; i < 3; i++) WebNet(m, i, color);
                for (int i = 0; i < 5; i++) DigitNet(m, i, color);
            }

            struct Knot
            {
                public Vec3f p, n;
                public bool hidden;
                public Spot spot;
            }

            void DigitNet(MeshData m, int i, Func<Spot, Paint> color)
            {
                Digit g = digits[i];
                var rows = new List<float>();
                if (i == 0) { rows.Add(-0.004f); rows.Add(0.006f); rows.Add(0.016f); rows.Add(0.026f); rows.Add(0.034f); }
                else { rows.Add(-0.006f); rows.Add(0f); rows.Add(0.0060f); rows.Add(0.0110f); rows.Add(0.0145f); rows.Add(0.0180f); rows.Add(0.0225f); rows.Add(0.029f * look.length); }
                foreach (float x in new[] { -0.0062f, -0.0036f, -0.0024f, -0.0012f, 0f, 0.0012f, 0.0024f, 0.0036f, 0.0062f }) rows.Add(g.from[1] + x);
                rows.Add(g.from[1] + g.len[1] * 0.52f);
                foreach (float x in new[] { -0.0040f, -0.0024f, -0.0012f, 0f, 0.0012f, 0.0024f, 0.0040f }) rows.Add(g.from[2] + x);
                rows.Add(g.from[2] + g.len[2] * 0.55f);
                rows.Add(g.from[3] - 0.0005f);
                int body = rows.Count;
                float[] cap = { 22f, 44f, 66f, 84f };
                int cols = Around.Length, total = body + cap.Length;
                var net = new Knot[total * cols];
                for (int j = 0; j < total; j++)
                    for (int c = 0; c < cols; c++)
                    {
                        float a = Around[c] * V3.Deg, s = j < body ? rows[j] : g.from[3];
                        Vec3f o, f, u;
                        g.Frame(s, out o, out f, out u);
                        Vec3f ray = V3.Add(V3.Mul(u, V3.Cos(a)), V3.Mul(g.side, V3.Sin(a)));
                        if (j >= body)
                        {
                            float e = cap[j - body] * V3.Deg;
                            ray = V3.Add(V3.Mul(ray, V3.Cos(e)), V3.Mul(f, V3.Sin(e)));
                        }
                        net[j * cols + c] = OnDigit(i, o, ray, s, j == 0);
                    }
                Weave(m, net, total, cols, color);
            }

            Knot OnDigit(int i, Vec3f o, Vec3f ray, float s, bool dive)
            {
                Digit g = digits[i];
                float r = 0.008f, at, top;
                for (int n = 0; n < 6; n++)
                {
                    float d = g.Dist(V3.Mad(o, ray, r), out at, out top);
                    r = V3.Clamp(r - d, 0.002f, 0.0150f * look.fat);
                    if (Math.Abs(d) < 0.00004f) break;
                }
                float own = r, k = Join(i, s);
                if (k > 0.0002f)
                    for (int n = 0; n < 6; n++)
                    {
                        float d = Whole(V3.Mad(o, ray, r));
                        r = V3.Clamp(r - d, own, own + k * 0.45f);
                        if (Math.Abs(d) < 0.00004f) break;
                    }
                if (dive) r = own * 0.6f;
                var q = new Knot { p = V3.Mad(o, ray, r) };
                q.n = k > 0.0002f ? Slope(q.p, -1) : Slope(q.p, i);
                q.hidden = (k > 0.0002f ? Whole(q.p) : Whole(q.p, i)) < -0.0006f;
                g.Dist(q.p, out at, out top);
                q.spot = new Spot { part = i, s = s, top = top, p = q.p, n = q.n, digit = g, open = Open(q.p, q.n) };
                return q;
            }

            /// <summary>거리 함수의 기울기. only가 손가락 번호면 그 손가락만 본다.</summary>
            Vec3f Slope(Vec3f p, int only)
            {
                const float h = 0.0004f;
                float a = At(V3.Of(p.x + h, p.y - h, p.z - h), only), b = At(V3.Of(p.x - h, p.y - h, p.z + h), only),
                    c = At(V3.Of(p.x - h, p.y + h, p.z - h), only), d = At(V3.Of(p.x + h, p.y + h, p.z + h), only);
                return V3.Norm(V3.Of(a - b - c + d, -a - b + c + d, -a + b - c + d));
            }

            float At(Vec3f p, int only) { return only < 0 ? Whole(p) : (only == 5 ? Palm(p) : digits[only].Dist(p)); }

            /// <summary>트인 정도: 살갗에서 조금 떨어진 자리가 다른 살이나 테이블에 얼마나 가까운가.</summary>
            float Open(Vec3f p, Vec3f n)
            {
                float a = V3.Clamp01(Whole(V3.Mad(p, n, 0.0025f)) / 0.0025f), b = V3.Clamp01(Whole(V3.Mad(p, n, 0.008f)) / 0.008f);
                float floor = V3.Clamp01(root.Point(V3.Mad(p, n, 0.006f)).y / 0.010f);
                return (0.40f + 0.60f * a) * (0.45f + 0.55f * b) * (0.55f + 0.45f * floor);
            }

            void PalmNet(MeshData m, Func<Spot, Paint> color)
            {
                // 줄: 손가락마다 가운데와 양옆, 그 사이의 골. 행: 팔뚝, 손목, 손등, 뿌리 관절, 그리고 앞으로 둥글게 닫는 데
                float[] g = { 3.42f, 3.2f, 3f, 2.8f, 2.5f, 2.2f, 2f, 1.8f, 1.5f, 1.2f, 1f, 0.8f, 0.5f, 0.2f, 0f, -0.2f };
                float[] e = { -0.55f, -0.36f, -0.18f, -0.04f, 0.10f, 0.22f, 0.34f, 0.46f, 0.57f, 0.67f, 0.76f, 0.84f, 0.91f, 0.97f };
                float[] tilt = { 20f, 55f, 90f };
                const int extra = 3, turn = 3;
                int half = g.Length + extra, cols = half * 2 + turn * 2, rows = e.Length + tilt.Length;
                var net = new Knot[rows * cols];
                var spots = new Vec3f[half];
                for (int j = 0; j < rows; j++)
                {
                    float along = e[Math.Min(j, e.Length - 1)], lean = j < e.Length ? 0f : tilt[j - e.Length] * V3.Deg;
                    for (int c = 0; c < g.Length; c++) spots[c] = Middle(g[c], along);
                    // 엄지 쪽은 살이 끝나는 데까지 재서 줄 몇 개를 더 놓는다
                    Vec3f start = spots[g.Length - 1], outward = V3.Norm(V3.Sub(Middle(-0.6f, along), Middle(0.2f, along)));
                    float reach = 0.006f;
                    for (int n = 0; n < 10; n++) reach = V3.Clamp(reach - Palm(V3.Mad(start, outward, reach)), 0.004f, 0.045f);
                    float inner = Math.Max(0.001f, reach - 0.0055f);
                    for (int c = 0; c < extra; c++) spots[g.Length + c] = V3.Mad(start, outward, inner * (c + 1) / extra);
                    Vec3f across = V3.Norm(V3.Sub(spots[half - 1], spots[0]));
                    Vec3f ahead = along < 0f ? V3.Mul(arm, -1f) : V3.Norm(V3.Sub(Middle(1.5f, along + 0.1f), Middle(1.5f, along)));
                    Vec3f dorsal = V3.Norm(V3.Cross(ahead, across));
                    if (dorsal.y < 0f) dorsal = V3.Mul(dorsal, -1f);
                    for (int c = 0; c < cols; c++)
                    {
                        Vec3f o, ray;
                        float gc;
                        if (c < half) { o = spots[c]; ray = dorsal; gc = c < g.Length ? g[c] : -0.2f - 0.4f * (c - g.Length + 1); }
                        else if (c < half + turn) { float a = (c - half + 1) * 180f / (turn + 1) * V3.Deg; o = spots[half - 1]; ray = V3.Add(V3.Mul(dorsal, V3.Cos(a)), V3.Mul(across, V3.Sin(a))); gc = -1.4f; }
                        else if (c < half * 2 + turn) { int b = half * 2 + turn - 1 - c; o = spots[b]; ray = V3.Mul(dorsal, -1f); gc = b < g.Length ? g[b] : -1f; }
                        else { float a = (c - half * 2 - turn + 1) * 180f / (turn + 1) * V3.Deg; o = spots[0]; ray = V3.Add(V3.Mul(dorsal, -V3.Cos(a)), V3.Mul(across, -V3.Sin(a))); gc = 3.6f; }
                        if (lean > 0f) ray = V3.Norm(V3.Add(V3.Mul(ray, V3.Cos(lean)), V3.Mul(ahead, V3.Sin(lean))));
                        net[j * cols + c] = OnPalm(o, ray, along + lean * 0.1f, gc, V3.Dot(ray, dorsal));
                    }
                }
                Weave(m, net, rows, cols, color);
            }

            /// <summary>손가락 사이의 물갈퀴 한 장: 두 손가락의 옆구리 사이를 잇는 안장 모양. 등 쪽 골에서 앞으로 돌아 바닥 쪽까지 간다.</summary>
            void WebNet(MeshData m, int i, Func<Spot, Paint> color)
            {
                Digit a = digits[i + 1], b = digits[i + 2];
                Vec3f across = V3.Sub(webTo[i], webFrom[i]);
                float gap = V3.Len(across);
                across = V3.Mul(across, 1f / gap);
                Vec3f ahead = V3.Norm(V3.Add(a.dir[0], b.dir[0])), dorsal = V3.Norm(V3.Add(a.up[0], b.up[0]));
                ahead = V3.Norm(V3.Mad(ahead, across, -V3.Dot(ahead, across)));
                dorsal = V3.Norm(V3.Mad(V3.Mad(dorsal, across, -V3.Dot(dorsal, across)), ahead, -V3.Dot(dorsal, ahead)));
                float ra = a.wide[0] * 0.80f, rb = b.wide[0] * 0.80f;
                float[] sweep = { -62f, -38f, -14f, 12f, 38f, 64f, 90f, 122f, 160f, 200f };
                const int cols = 7;
                var net = new Knot[sweep.Length * cols];
                for (int j = 0; j < sweep.Length; j++)
                    for (int c = 0; c < cols; c++)
                    {
                        float k = c / (cols - 1f), w = sweep[j] * V3.Deg;
                        Vec3f o = V3.Mad(webFrom[i], across, V3.Mix(ra, Math.Max(ra + 0.0005f, gap - rb), k));
                        Vec3f ray = V3.Add(V3.Mul(dorsal, V3.Cos(w)), V3.Mul(ahead, V3.Sin(w)));
                        float r = 0.004f;
                        for (int n = 0; n < 8; n++)
                        {
                            float d = Whole(V3.Mad(o, ray, r));
                            r = V3.Clamp(r - d, 0.001f, 0.016f);
                            if (Math.Abs(d) < 0.00004f) break;
                        }
                        var q = new Knot { p = V3.Mad(o, ray, r) };
                        q.n = Slope(q.p, -1);
                        q.hidden = Whole(q.p) < -0.0006f;
                        q.spot = new Spot { part = 5, s = 1.1f, top = V3.Cos(w), g = i + k, p = q.p, n = q.n, open = Open(q.p, q.n) };
                        net[j * cols + c] = q;
                    }
                Weave(m, net, sweep.Length, cols, color, false);
            }

            /// <summary>손바닥 속의 자리. g는 손가락 줄(검지 0 … 새끼 3), e는 손목 0에서 뿌리 관절 1까지, 음수는 팔뚝.</summary>
            Vec3f Middle(float g, float e)
            {
                int i = g < 1f ? 0 : (g < 2f ? 1 : 2);
                float k = g - i;
                Vec3f b = V3.Lerp(bases[i], bases[i + 1], k), h = V3.Lerp(heads[i], heads[i + 1], k);
                b.y -= 0.004f;
                h.y -= 0.004f;
                if (e >= 0f) return V3.Lerp(b, h, e);
                Vec3f w = V3.Of(b.x * 0.95f, -0.003f, 0f);
                Vec3f near = V3.Lerp(b, w, V3.Clamp01(-e / 0.15f));
                return V3.Mad(near, arm, Math.Max(0f, -e - 0.10f) * 0.090f);
            }

            Knot OnPalm(Vec3f o, Vec3f ray, float e, float g, float top)
            {
                float r = 0.008f;
                for (int n = 0; n < 9; n++)
                {
                    float d = Palm(V3.Mad(o, ray, r));
                    r = V3.Clamp(r - d, 0.001f, 0.050f);
                    if (Math.Abs(d) < 0.00004f) break;
                }
                float own = r;
                for (int n = 0; n < 6; n++)
                {
                    float d = Whole(V3.Mad(o, ray, r));
                    r = V3.Clamp(r - d, own, own + 0.0045f);
                    if (Math.Abs(d) < 0.00004f) break;
                }
                var q = new Knot { p = V3.Mad(o, ray, r) };
                q.n = Slope(q.p, -1);
                q.hidden = Whole(q.p) < -0.0006f;
                q.spot = new Spot { part = 5, s = e, top = top, g = g, p = q.p, n = q.n, open = Open(q.p, q.n) };
                return q;
            }

            /// <summary>그물을 삼각형으로 옮긴다. 다른 살 속에 묻힌 조각은 버린다. 둘레는 이어지고, 앞뒤 방향은 법선을 보고 맞춘다.</summary>
            void Weave(MeshData m, Knot[] net, int rows, int cols, Func<Spot, Paint> color, bool round = true)
            {
                int spans = round ? cols : cols - 1;
                var index = new int[net.Length];
                for (int i = 0; i < net.Length; i++) index[i] = -1;
                float turn = 0f;
                for (int j = 0; j < rows - 1; j++)
                    for (int c = 0; c < spans; c++)
                    {
                        Knot a = net[j * cols + c], b = net[(j + 1) * cols + c], d = net[j * cols + (c + 1) % cols];
                        turn += V3.Dot(V3.Cross(V3.Sub(b.p, a.p), V3.Sub(d.p, a.p)), a.n) * 1e6f;
                    }
                for (int j = 0; j < rows - 1; j++)
                    for (int c = 0; c < spans; c++)
                    {
                        int a = j * cols + c, b = (j + 1) * cols + c, d = j * cols + (c + 1) % cols, e = (j + 1) * cols + (c + 1) % cols;
                        if (turn < 0f) { int t = b; b = d; d = t; }
                        Piece(m, net, index, a, b, e, color);
                        Piece(m, net, index, a, e, d, color);
                    }
            }

            void Piece(MeshData m, Knot[] net, int[] index, int a, int b, int c, Func<Spot, Paint> color)
            {
                if (net[a].hidden && net[b].hidden && net[c].hidden) return;
                if (V3.Len(V3.Cross(V3.Sub(net[b].p, net[a].p), V3.Sub(net[c].p, net[a].p))) < 1e-10f) return;
                m.Tri(Put(m, net, index, a, color), Put(m, net, index, b, color), Put(m, net, index, c, color));
            }

            int Put(MeshData m, Knot[] net, int[] index, int i, Func<Spot, Paint> color)
            {
                if (index[i] >= 0) return index[i];
                Knot k = net[i];
                Paint c = color(k.spot);
                c.cavity *= k.spot.open;
                Vec3f p = root.Point(k.p);
                if (p.y < 0f) p.y = 0f;
                return index[i] = m.Add(p, root.Dir(k.n), new Vec2f(p.x, p.z), c);
            }
        }
    }
}
