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

        public static string ArmName(string boss) { return "arm_" + boss; }

        /// <summary>
        /// 팔: 손의 소매가 끝나는 자리에서 어깨까지. z = 0이 손 쪽(반지름 0.050), z = 1이 어깨 쪽(반지름 0.085)이고,
        /// 게임이 z로 늘려서 손과 어깨를 잇는다 (0.4~1.1 m).
        /// </summary>
        public static MeshData Arm(string boss)
        {
            var m = new MeshData();
            var s = new Sleeve(V3.Zero, V3.Of(0f, 0f, 1f), 0f);
            Func<float, float, float> folds = (t, w) => Folds(t / 0.15f, w, 7);
            s.radius = (t, w) => V3.Mix(0.050f, 0.085f, t) + 0.0050f * (folds(t, w) - 0.35f) * V3.Step(0f, 0.08f, t);
            var rows = new List<float>();
            for (int i = 0; i <= 24; i++) rows.Add(i / 24f);
            Weft weft = WeftOf(boss);
            s.Weave(m, rows.ToArray(), weft.columns, 0f, 0f, (t, w) => weft.paint(t * 0.55f + 0.15f, w, folds(t, w)), weft.lining);
            return m;
        }

        /// <summary>보스의 손 하나: 살갗이나 장갑을 뜨고, 저마다의 장신구와 소매를 입힌다.</summary>
        public static MeshData Build(string boss, HandShape shape)
        {
            var form = new Form(LookOf(boss), shape);
            var m = new MeshData();
            form.Skin(m, s => SkinOf(boss, s));
            if (shape != HandShape.Rest) form.Core(m, s => SkinOf(boss, s));
            var s0 = new Sleeve(form.root.t, form.elbow, form);
            Weft weft = WeftOf(boss);
            switch (boss)
            {
                case "moneylender": Moneylender(m, form, s0, weft); break;
                case "appraiser": Appraiser(m, form, s0, weft); break;
                case "captain": Captain(m, form, s0, weft); break;
                case "zealot": Zealot(m, form, s0, weft); break;
                default: Devil(m, form, s0, weft); break;
            }
            return m;
        }

        static Look LookOf(string boss)
        {
            switch (boss)
            {
                case "moneylender": return new Look { fat = 1.40f, length = 0.90f, wide = 1.20f, thick = 1.28f, knuckle = 0f, joint = 0.92f, tendon = 0f, crease = 0.6f };
                case "appraiser": return new Look { fat = 0.96f, length = 1.10f, wide = 0.94f, thick = 0.96f, knuckle = 1.4f, joint = 1f, tendon = 0f, crease = 0.7f };
                case "captain": return new Look { fat = 1.16f, length = 1.02f, wide = 1.08f, thick = 1.10f, knuckle = 2f, joint = 1.03f, tendon = 0f, crease = 1.3f };
                case "zealot": return new Look { fat = 0.80f, length = 1.12f, wide = 0.94f, thick = 0.88f, knuckle = 2.4f, joint = 1.17f, tendon = 1.1f, crease = 1.0f };
                default: return new Look { fat = 0.88f, length = 1.16f, wide = 1.00f, thick = 0.98f, knuckle = 2.8f, joint = 1.14f, tendon = 1.4f, crease = 1.2f, claw = 0.024f };
            }
        }

        // ───── 살갗과 장갑의 색 ─────

        /// <summary>손가락 등의 관절에 가까운 정도 (0~1).</summary>
        static float Knuckles(Spot s)
        {
            if (s.part == 5) return V3.Clamp01(s.top) * V3.Step(0.80f, 1.02f, s.s) * (1f - V3.Step(1.12f, 1.35f, s.s));
            float d = Math.Min(Math.Abs(s.s - s.digit.from[1]), Math.Abs(s.s - s.digit.from[2])) / 0.007f;
            return (float)Math.Exp(-d * d) * V3.Clamp01(s.top * 1.5f);
        }

        /// <summary>마디 주름의 골 (0~1).</summary>
        static float Creases(Spot s)
        {
            if (s.part == 5) return 0f;
            float a = s.s - s.digit.from[1], b = s.s - s.digit.from[2];
            return V3.Clamp01(s.top * 1.6f) * Math.Max(Math.Abs(a) < 0.009f ? Digit.Wrinkle(a, 4) : 0f, Math.Abs(b) < 0.006f ? Digit.Wrinkle(b, 2) : 0f);
        }

        static Paint SkinOf(string boss, Spot s)
        {
            float blot = Noise.Fbm(s.p.x * 90f + 7f, s.p.y * 90f + 3f, s.p.z * 90f + 11f, 3), joint = Knuckles(s), fold = Creases(s);
            float tip = s.part < 5 ? V3.Step(s.digit.from[2], s.digit.from[3], s.s) : 0f;
            // 손등에서 손가락뼈 사이의 골: 솔기가 놓이는 줄이기도 하다
            float lane = s.part == 5 ? Math.Abs(s.g - (float)Math.Floor(s.g) - 0.5f) : 1f;
            bool back = s.part == 5 && s.top > 0.7f && s.g > 0.2f && s.g < 2.8f && s.s > 0.15f && s.s < 1.05f;
            switch (boss)
            {
                case "moneylender":
                {
                    Paint c = Paint.Of(0.43f, 0.275f, 0.195f, 0f, 0.52f);
                    c = Paint.Lerp(c, Paint.Of(0.47f, 0.225f, 0.165f, 0f, 0.46f), 0.6f * joint + 0.4f * tip + 0.5f * V3.Step(0.45f, 0.75f, blot));
                    return c.Shade(1f - 0.18f * fold).Cavity(1f - 0.25f * fold);
                }
                case "appraiser":
                {
                    Paint c = Paint.Of(0.63f, 0.60f, 0.54f, 0f, 0.96f).Shade(0.92f + 0.16f * blot);
                    if (back && lane < 0.02f) c = c.Shade(0.55f).Cavity(0.45f);
                    c = Paint.Lerp(c, Paint.Of(0.50f, 0.44f, 0.35f, 0f, 0.95f), 0.7f * tip * V3.Clamp01(0.3f - s.top));
                    return c.Shade(1f - 0.12f * fold).Cavity(c.cavity * (1f - 0.2f * fold));
                }
                case "captain":
                {
                    Paint c = Paint.Of(0.060f, 0.050f, 0.048f, 0f, 0.36f);
                    // 닳은 데는 갈색 속가죽이 비친다
                    c = Paint.Lerp(c, Paint.Of(0.20f, 0.125f, 0.080f, 0f, 0.42f), 0.75f * joint * V3.Step(0.30f, 0.60f, blot) + 0.35f * tip * V3.Step(0.45f, 0.7f, blot));
                    if (back && lane < 0.02f) c = c.Shade(0.45f).Cavity(0.4f);
                    return c.Shade(1f - 0.45f * fold).Cavity(c.cavity * (1f - 0.5f * fold)).Rough(c.rough + 0.12f * blot);
                }
                case "zealot":
                {
                    Paint c = Paint.Of(0.50f, 0.445f, 0.385f, 0f, 0.62f);
                    c = Paint.Lerp(c, Paint.Of(0.40f, 0.27f, 0.275f, 0f, 0.55f), 0.65f * joint + 0.55f * tip + 0.35f * V3.Step(0.5f, 0.8f, blot));
                    if (back && lane < 0.25f) c = c.Shade(0.78f).Cavity(0.75f);
                    return c.Shade(1f - 0.22f * fold).Cavity(c.cavity * (1f - 0.3f * fold));
                }
                default:
                {
                    Paint c = Paint.Of(0.150f, 0.015f, 0.018f, 0f, 0.42f);
                    c = Paint.Lerp(c, Paint.Of(0.055f, 0.010f, 0.014f, 0f, 0.34f), 0.9f * tip + 0.45f * V3.Step(0.45f, 0.75f, blot));
                    c = Paint.Lerp(c, Paint.Of(0.20f, 0.020f, 0.018f, 0f, 0.38f), 0.6f * joint);
                    // 갈라진 틈으로 속의 불씨가 비친다
                    float vein = Math.Abs(Noise.Fbm(s.p.x * 60f + 40f, s.p.y * 60f, s.p.z * 42f + 9f, 2) - 0.5f), crack = s.part == 5 ? 1f - V3.Step(0.004f, 0.020f, vein) : 0f;
                    crack = Math.Max(s.s > 1f ? 0f : crack * V3.Clamp01(s.top * 1.5f), fold > 0.95f && s.digit.bend[1] < 45f ? 0.35f : 0f);
                    if (back && lane < 0.02f && s.s > 0.45f) crack = Math.Max(crack, 0.35f);
                    return Paint.Lerp(c, Paint.Of(1f, 0.20f, 0.03f, 0f, 0.6f).Glow(1.0f), 0.8f * crack);
                }
            }
        }

        // ───── 천 ─────

        /// <summary>소매 옷감: 세로줄이 놓일 각과 칠. paint(소매 길이, 각, 접힌 높이 0~1).</summary>
        sealed class Weft
        {
            public float[] columns;
            public Func<float, float, float, Paint> paint;
            public Paint lining;
        }

        static float[] Columns(int n)
        {
            var c = new float[n];
            for (int i = 0; i < n; i++) c[i] = 360f * i / n;
            return c;
        }

        static Weft WeftOf(string boss)
        {
            switch (boss)
            {
                case "moneylender":
                {
                    // 가는 세로줄은 줄마다 좁은 칸을 따로 두어야 번지지 않는다
                    const int stripes = 15;
                    const float half = 0.75f, step = 360f / stripes;
                    var c = new float[stripes * 5];
                    for (int i = 0; i < stripes; i++)
                    {
                        float at = step * i;
                        c[i * 5] = at - half - 0.3f; c[i * 5 + 1] = at - half; c[i * 5 + 2] = at + half; c[i * 5 + 3] = at + half + 0.3f; c[i * 5 + 4] = at + step * 0.5f;
                    }
                    return new Weft
                    {
                        columns = c, lining = Paint.Of(0.10f, 0.03f, 0.035f, 0f, 0.5f),
                        paint = (t, w, f) => (Math.Abs(w - step * (float)Math.Round(w / step)) < half + 0.1f ? Paint.Of(0.40f, 0.37f, 0.33f, 0f, 0.92f) : Paint.Of(0.050f, 0.046f, 0.052f, 0f, 0.93f)).Shade(0.70f + 0.45f * f).Cavity(0.6f + 0.5f * f),
                    };
                }
                case "appraiser":
                {
                    // 창살 무늬의 줄도 좁은 칸에 놓는다
                    var c8 = new float[48];
                    for (int i = 0; i < 8; i++)
                    {
                        float at = 45f * i;
                        c8[i * 6] = at - 1.5f; c8[i * 6 + 1] = at - 1.1f; c8[i * 6 + 2] = at + 1.1f; c8[i * 6 + 3] = at + 1.5f; c8[i * 6 + 4] = at + 15.5f; c8[i * 6 + 5] = at + 29.5f;
                    }
                    return new Weft
                    {
                        columns = c8, lining = Paint.Of(0.16f, 0.10f, 0.06f, 0f, 0.6f),
                        paint = (t, w, f) =>
                        {
                            // 트위드: 갈색 실의 옅은 얼룩 위로 황갈색 창살 무늬가 지난다
                            Paint c = Paint.Lerp(Paint.Of(0.150f, 0.092f, 0.052f, 0f, 1f), Paint.Of(0.225f, 0.145f, 0.082f, 0f, 1f), Noise.At(t * 400f, w * 0.31f, 3f));
                            float bar = Math.Abs(w - 45f * (float)Math.Round(w / 45f)), line = t - 0.052f - 0.024f * (float)Math.Round((t - 0.052f) / 0.024f);
                            if (bar < 1.2f || (t < 0.13f && t > 0.05f && Math.Abs(line) < 0.0010f)) c = Paint.Of(0.31f, 0.205f, 0.110f, 0f, 1f);
                            return c.Shade(0.72f + 0.42f * f).Cavity(0.6f + 0.5f * f);
                        },
                    };
                }
                case "captain":
                    return new Weft
                    {
                        columns = Columns(44), lining = Paint.Of(0.03f, 0.03f, 0.05f, 0f, 0.6f),
                        paint = (t, w, f) => Paint.Of(0.040f, 0.062f, 0.135f, 0f, 0.95f).Shade((0.66f + 0.5f * f) * (0.92f + 0.16f * Noise.At(t * 300f, w * 0.3f, 5f))).Cavity(0.6f + 0.5f * f),
                    };
                case "zealot":
                    return new Weft
                    {
                        columns = Columns(38), lining = Paint.Of(0.035f, 0.02f, 0.02f, 0f, 0.9f),
                        paint = (t, w, f) => Paint.Lerp(Paint.Of(0.105f, 0.062f, 0.058f, 0f, 1f), Paint.Of(0.19f, 0.125f, 0.095f, 0f, 1f), Noise.Fbm(t * 60f, w * 0.05f, 2f, 3) * 1.4f - 0.4f).Shade(0.58f + 0.62f * f).Cavity(0.5f + 0.6f * f),
                    };
                default:
                    return new Weft
                    {
                        columns = Columns(44), lining = Paint.Of(0.22f, 0.012f, 0.016f, 0f, 0.35f),
                        paint = (t, w, f) => Paint.Of(0.048f, 0.040f, 0.046f, 0f, 0.62f).Shade(0.62f + 0.6f * f).Cavity(0.6f + 0.5f * f),
                    };
            }
        }

        /// <summary>천의 접힌 골과 등 (0~1). u의 1이 주름 사이의 거리, w는 둘레의 각 (도).</summary>
        static float Folds(float u, float w, int seed)
        {
            float v = 0f, a = w * V3.Deg;
            int near = (int)Math.Floor(u);
            for (int i = near - 1; i <= near + 2; i++)
            {
                float h = Noise.At(i * 3.7f + 0.5f, seed * 5.1f, 0.5f), q = Noise.At(i * 2.3f + 0.5f, seed * 7.7f, 9.5f);
                float c = i + 0.5f * h + 0.42f * V3.Sin(a + q * 9f), d = (u - c) / 0.30f;
                v += (float)Math.Exp(-d * d) * (0.62f + 0.38f * V3.Cos(a - h * 11f));
            }
            return Math.Min(1f, v);
        }

        /// <summary>
        /// 손목에서 팔꿈치로 가는 천의 관. 길이 t(m)와 둘레의 각 w(도, 위가 0, +x가 90)로 자리를 말한다.
        /// 테이블 아래로 내려가는 데는 눌려서 옆으로 퍼진다.
        /// </summary>
        sealed class Sleeve
        {
            public readonly Vec3f from, axis, side, up;
            public readonly float length, roll;
            public Func<float, float, float> radius;

            public Sleeve(Vec3f from, Vec3f to, float roll)
            {
                this.from = from;
                this.roll = roll;
                length = V3.Dist(from, to);
                axis = V3.Norm(V3.Sub(to, from));
                side = V3.Norm(V3.Cross(V3.Up, axis));
                up = V3.Cross(axis, side);
            }

            public Sleeve(Vec3f from, Vec3f to, Form form) : this(from, to, 0f)
            {
                Vec3f back = form.root.Dir(form.armUp);
                roll = (float)Math.Atan2(V3.Dot(back, side), V3.Dot(back, up)) / V3.Deg;
                floor = true;
            }

            readonly bool floor;

            /// <summary>손목처럼 납작한 타원의 반지름: 손의 너비 쪽 rx, 두께 쪽 ry.</summary>
            public float Oval(float w, float rx, float ry)
            {
                float s = V3.Sin((w - roll) * V3.Deg) / rx, c = V3.Cos((w - roll) * V3.Deg) / ry;
                return 1f / (float)Math.Sqrt(s * s + c * c);
            }

            public Vec3f Out(float w) { return V3.Add(V3.Mul(up, V3.Cos(w * V3.Deg)), V3.Mul(side, V3.Sin(w * V3.Deg))); }

            public Vec3f Point(float t, float w, float lift)
            {
                Vec3f p = V3.Mad(V3.Mad(from, axis, t), Out(w), radius(t, w) + lift);
                if (floor && p.y < 0.0012f)
                {
                    p.x += Math.Sign(p.x - from.x) * (0.0012f - p.y) * 0.5f;
                    p.y = 0.0012f - Math.Min(0f, lift) * 0.5f;
                }
                return p;
            }

            /// <summary>단추 같은 것이 앉는 자리: +y가 바깥.</summary>
            public Xform Seat(float t, float w, float lift)
            {
                Vec3f p = Point(t, w, lift), a = V3.Sub(Point(t + 0.004f, w, 0f), Point(t - 0.004f, w, 0f)), b = V3.Sub(Point(t, w + 5f, 0f), Point(t, w - 5f, 0f));
                Vec3f n = V3.Norm(V3.Cross(a, b));
                if (V3.Dot(n, Out(w)) < 0f) n = V3.Mul(n, -1f);
                return Xform.Move(p) * Xform.YTo(n);
            }

            /// <summary>천을 짠다. thick이 있으면 입구를 말아 안감까지 inner만큼 들어가고, 뒤끝은 막는다.</summary>
            public void Weave(MeshData m, float[] rows, float[] cols, float thick, float inner, Func<float, float, Paint> paint, Paint lining)
            {
                var o = new MeshData();
                int n = cols.Length, count = 0;
                Action<float, float, bool> row = (t, lift, inside) =>
                {
                    for (int c = 0; c < n; c++) o.Add(Point(t, cols[c], lift), inside ? lining.Cavity(0.45f) : paint(t, cols[c]));
                    count++;
                };
                float open = rows[0];
                if (thick > 0f)
                {
                    row(open + inner, -thick * 1.6f, true);
                    row(open + thick, -thick, true);
                    row(open - thick * 0.2f, -thick * 0.75f, false);
                    row(open - thick * 0.35f, -thick * 0.30f, false);
                }
                for (int j = 0; j < rows.Length; j++) row(rows[j], 0f, false);
                for (int j = 0; j < count - 1; j++)
                    for (int c = 0; c < n; c++)
                    {
                        int a = j * n + c, b = j * n + (c + 1) % n;
                        o.Quad(a, a + n, b + n, b);
                    }
                if (thick <= 0f) End(o, 0, n, false);
                End(o, (count - 1) * n, n, true);
                m.Append(o.Smooth(55f));
            }

            void End(MeshData o, int ring, int n, bool far)
            {
                Vec3f mid = V3.Zero;
                for (int c = 0; c < n; c++) mid = V3.Mad(mid, o.pos[ring + c], 1f / n);
                int k = o.Add(mid, o.paint[ring].Shade(0.5f));
                for (int c = 0; c < n; c++)
                    if (far) o.Tri(k, ring + (c + 1) % n, ring + c); else o.Tri(k, ring + c, ring + (c + 1) % n);
            }
        }

        static float[] Rows(float a, float b, int n, params float[] more)
        {
            var r = new List<float>(more);
            for (int i = 0; i < n; i++) r.Add(V3.Mix(a, b, i / (n - 1f)));
            r.Sort();
            return r.ToArray();
        }

        // ───── 작은 장식 ─────

        static MeshData Button(float r, float h, Paint c, Paint mark)
        {
            return Shapes.Lathe(Shapes.Profile(r * 0.7f, -h, r, 0f, r, h * 0.55f, r * 0.86f, h, r * 0.70f, h * 0.70f, r * 0.55f, h * 0.72f, r * 0.30f, h * 1.05f, 0f, h * 1.12f), 14, c, 32f, null,
                (a, y) => y > h * 0.66f && y < h * 0.8f ? mark : c);
        }

        /// <summary>면이 살아 있게 깎은 보석. 면마다 밝기를 달리해 작은 크기에서도 반짝여 보인다.</summary>
        static MeshData Gem(float r, float h, Paint c)
        {
            MeshData g = Shapes.Lathe(Shapes.Profile(r * 0.6f, -h * 0.4f, r, h * 0.15f, r * 0.94f, h * 0.35f, r * 0.60f, h, 0f, h), 8, c, 8f);
            return g.Repaint((p, n, q) => n.y > 0.95f ? q.Shade(0.85f) : q.Shade(0.55f + 0.75f * V3.Clamp01(0.5f + 0.5f * V3.Sin(n.x * 9f + n.z * 14f))));
        }

        // ───── 다섯 보스 ─────

        static void Moneylender(MeshData m, Form form, Sleeve s, Weft weft)
        {
            form.Nails(m, Paint.Of(0.56f, 0.33f, 0.26f, 0f, 0.20f), Paint.Of(0.66f, 0.56f, 0.44f, 0f, 0.25f));
            Paint gold = Paint.Of(0.95f, 0.66f, 0.22f, 1f, 0.24f), dark = Paint.Of(0.36f, 0.20f, 0.06f, 1f, 0.5f);

            // 검지: 도장 반지, 중지: 루비, 약지: 골이 진 굵은 고리
            float a = form.digits[1].from[1] * 0.70f, b = form.digits[2].from[1] * 0.68f, c = form.digits[3].from[1] * 0.68f;
            form.Ring(m, 1, a, 0.0036f, 0.0019f, 20, (w, x) => gold);
            m.Append(Shapes.Lathe(Shapes.Profile(0.0066f, -0.0015f, 0.0080f, 0.0008f, 0.0080f, 0.0022f, 0.0072f, 0.0030f, 0.0060f, 0.0030f, 0.0055f, 0.0022f, 0f, 0.0022f), 16, gold, 30f, null,
                (w, y) => y > 0.0020f && y < 0.0024f ? dark : gold), form.Seat(1, a, 0.0012f) * Xform.Scale(1f, 1f, 0.86f));
            // An onyx signet with a raised spade sits above the cloth as he pulls it.
            var signet = form.Seat(1, a, .0044f);
            m.Append(Shapes.Ball(.0059f, .00092f, .0051f, 12, Paint.Of(.033f, .026f, .024f, .12f, .16f)), signet);
            for (int side = -1; side <= 1; side += 2)
                m.Append(Shapes.Ball(.00205f, .00042f, .00208f, 8, gold),
                    signet * Xform.Move(side * .00148f, .00091f, .00045f));
            m.Append(Shapes.Box(.0039f, .00056f, .0039f, .00033f, gold, 1),
                signet * Xform.Move(0, .00107f, -.00112f) * Xform.RotY(45));
            m.Append(Shapes.Box(.0011f, .00056f, .0031f, .00022f, gold, 1), signet * Xform.Move(0, .00096f, .00233f));

            form.Ring(m, 2, b, 0.0034f, 0.0019f, 20, (w, x) => gold);
            m.Append(Shapes.Lathe(Shapes.Profile(0.0060f, -0.0015f, 0.0074f, 0.0010f, 0.0082f, 0.0036f, 0.0074f, 0.0042f, 0.0060f, 0.0030f), 16, gold, 30f, (w, y) => 1f + 0.05f * V3.Cos(w * 8f)), form.Seat(2, b, 0.0012f));
            m.Append(Gem(0.0072f, 0.0052f, Paint.Of(0.80f, 0.012f, 0.040f, 0f, 0.06f).Glow(0.35f)), form.Seat(2, b, 0.0044f));

            form.Ring(m, 3, c, 0.0044f, 0.0020f, 24, (w, x) => Math.Abs(x) < 0.3f && (int)Math.Round(w / 15f) % 2 == 0 ? dark : gold);

            // 셔츠 소매: 풀 먹인 흰 천, 끝에서 조금 들어간 데 박음질이 있다
            s.radius = (t, w) => V3.Mix(s.Oval(w, 0.0405f, 0.0320f), 0.0435f, V3.Step(0.02f, 0.10f, t)) + 0.0007f * V3.Sin(w * 3f * V3.Deg + 1f);
            Paint linen = Paint.Of(0.66f, 0.63f, 0.57f, 0f, 0.80f);
            s.Weave(m, Rows(0.018f, 0.060f, 6, 0.0205f, 0.0212f, 0.0219f), Columns(40), 0.0022f, 0.016f, (t, w) => t > 0.0208f && t < 0.0216f ? linen.Shade(0.58f).Cavity(0.5f) : linen, linen.Shade(0.5f));
            Xform link = s.Seat(0.0285f, -32f, 0.0004f);
            m.Append(Button(0.0052f, 0.0026f, gold, dark), link);

            s.radius = (t, w) => V3.Mix(s.Oval(w, 0.0470f, 0.0385f), 0.0500f, V3.Step(0.03f, 0.12f, t)) + 0.0042f * (Folds(t / 0.030f, w, 1) - 0.35f) * V3.Step(0.040f, 0.062f, t) * (1f - V3.Step(0.135f, 0.15f, t));
            s.Weave(m, Rows(0.039f, s.length, 14), weft.columns, 0.0028f, 0.014f, (t, w) => weft.paint(t, w, t < 0.045f ? 0.75f : Folds(t / 0.030f, w, 1)), weft.lining);
        }

        static void Appraiser(MeshData m, Form form, Sleeve s, Weft weft)
        {
            Paint cotton = Paint.Of(0.66f, 0.62f, 0.55f, 0f, 0.95f), stitch = Paint.Of(0.70f, 0.67f, 0.60f, 0f, 0.8f), gap = Paint.Of(0.26f, 0.22f, 0.17f, 0f, 0.9f);
            form.Seams(m, 0.00105f, stitch, gap);
            // 장갑 목: 말아 박은 단과 진주 단추
            form.Band(m, -0.30f, 0.060f, 0f, 0.0004f, 0.0018f, 36, (w, x) => Math.Abs(x) > 0.9f ? cotton.Shade(0.7f) : cotton);
            Vec3f at = form.root.Point(form.OnBand(-0.29f, 12f, 0.0020f));
            m.Append(Button(0.0038f, 0.0022f, Paint.Of(0.62f, 0.56f, 0.46f, 0f, 0.15f), gap), Xform.Move(at) * Xform.YTo(form.root.Dir(form.armUp)));

            s.radius = (t, w) => V3.Mix(s.Oval(w, 0.0385f, 0.0335f), 0.0500f, V3.Step(0.02f, 0.12f, t)) + 0.0046f * (Folds(t / 0.033f, w, 2) - 0.35f) * V3.Step(0.036f, 0.060f, t) * (1f - V3.Step(0.135f, 0.15f, t));
            var rows = new List<float> { 0.0365f, 0.0372f };
            for (int i = 0; i < 4; i++) foreach (float x in new[] { -0.0013f, -0.0009f, 0.0009f, 0.0013f }) if (0.053f + 0.024f * i < s.length) rows.Add(0.052f + 0.024f * i + x);
            s.Weave(m, Rows(0.031f, s.length, 11, rows.ToArray()), weft.columns, 0.0036f, 0.012f, (t, w) => weft.paint(t, w, t < 0.0362f ? 0.95f : (t < 0.0375f ? 0f : Folds(t / 0.033f, w, 2))), weft.lining);
            Paint horn = Paint.Of(0.20f, 0.10f, 0.045f, 0f, 0.28f);
            for (int i = 0; i < 3; i++) m.Append(Button(0.0045f, 0.0024f, horn, horn.Shade(0.4f)), s.Seat(0.047f + i * 0.0135f, -48f, 0.0002f));
        }

        static void Captain(MeshData m, Form form, Sleeve s, Weft weft)
        {
            Paint hide = Paint.Of(0.070f, 0.055f, 0.050f, 0f, 0.34f), edge = Paint.Of(0.19f, 0.115f, 0.070f, 0f, 0.45f);
            Paint brass = Paint.Of(0.90f, 0.62f, 0.24f, 1f, 0.28f), dark = Paint.Of(0.30f, 0.18f, 0.07f, 1f, 0.5f), lace = Paint.Of(0.86f, 0.58f, 0.17f, 0.75f, 0.42f);
            form.Seams(m, 0.00120f, Paint.Of(0.17f, 0.11f, 0.075f, 0f, 0.5f), hide.Shade(0.5f));
            // 손목의 조임끈과 버클, 그 뒤로 두툼한 장갑 단
            form.Band(m, -0.10f, 0.070f, 0.02f, 0.0006f, 0.0022f, 36, (w, x) => Math.Abs(x) > 0.8f ? edge : hide.Shade(1.5f));
            form.Band(m, -0.33f, 0.050f, 0f, 0.0004f, 0.0026f, 36, (w, x) => Math.Abs(x) > 0.9f ? edge : hide);
            Vec3f p = form.root.Point(form.OnBand(-0.10f, -14f, 0.0034f)), q = form.root.Point(form.OnBand(-0.10f, 16f, 0.0034f)), f = form.root.Point(form.OnBand(-0.18f, 0f, 0.0034f));
            Vec3f x0 = V3.Norm(V3.Sub(q, p)), y0 = V3.Norm(V3.Cross(V3.Sub(f, p), x0));
            if (V3.Dot(y0, form.root.Dir(form.armUp)) < 0f) y0 = V3.Mul(y0, -1f);
            var seat = new Xform { x = x0, y = y0, z = V3.Cross(x0, y0), t = V3.Mad(V3.Lerp(p, q, 0.5f), y0, 0.0012f) };
            const float bx = 0.0078f, bz = 0.0084f, wire = 0.0013f;
            var frame = new[] { V3.Of(-bx, 0f, -bz), V3.Of(0f, 0f, -bz), V3.Of(bx, 0f, -bz), V3.Of(bx, 0f, 0f), V3.Of(bx, 0f, bz), V3.Of(0f, 0f, bz), V3.Of(-bx, 0f, bz), V3.Of(-bx, 0f, 0f) };
            m.Append(Shapes.Tube(frame, k => wire, 6, true, brass, 1f, V3.Up), seat);
            m.Append(Shapes.Rod(V3.Of(-bx, 0.0004f, 0f), V3.Of(bx * 1.15f, 0.0010f, 0f), 0.0010f, 6, brass), seat);

            // 금줄은 좁은 칸을 따로 두어 가장자리가 또렷하다
            const float a = 0.058f, b = 0.0665f, c = 0.0740f, d = 0.0825f, thin = 0.0004f;
            Func<float, bool> gold = t => (t > a - 0.0001f && t < b + 0.0001f) || (t > c - 0.0001f && t < d + 0.0001f);
            s.radius = (t, w) => V3.Mix(s.Oval(w, 0.0430f, 0.0375f), 0.0500f, V3.Step(0.02f, 0.11f, t)) + (gold(t) ? 0.0011f : 0f)
                + 0.0044f * (Folds(t / 0.032f, w, 3) - 0.35f) * V3.Step(0.085f, 0.100f, t) * (1f - V3.Step(0.135f, 0.15f, t)) + 0.0012f * (Folds(t / 0.032f, w, 3) - 0.35f) * V3.Step(0.040f, 0.055f, t);
            float mid = (a + b) * 0.5f, mid2 = (c + d) * 0.5f;
            s.Weave(m, Rows(0.036f, s.length, 18, a - thin, a, a + 0.0028f, mid + 0.0014f, b, b + thin, c - thin, c, c + 0.0028f, mid2 + 0.0014f, d, d + thin), weft.columns, 0.0030f, 0.012f,
                (t, w) => gold(t) ? lace.Shade(0.80f + 0.35f * ((int)Math.Round(w / 8.18f) % 2)) : weft.paint(t, w, t < 0.041f ? 0.8f : Folds(t / 0.032f, w, 3)), weft.lining);
            // 윗줄의 고리 무늬와 놋단추
            var curl = new Vec3f[16];
            for (int i = 0; i < 16; i++) curl[i] = s.Point(d + 0.0060f - 0.0072f * V3.Cos(V3.Tau * i / 16f), 10f + 9f * V3.Sin(V3.Tau * i / 16f), 0.0008f);
            m.Append(Shapes.Tube(curl, k => 0.0019f, 6, true, lace, 0.6f, V3.Up));
            for (int i = 0; i < 3; i++) m.Append(Button(0.0054f, 0.0032f, brass, dark), s.Seat(0.0475f + i * 0.0225f + (i == 2 ? 0.003f : 0f), -42f, i == 0 ? 0.0002f : 0.0004f));
        }

        static void Zealot(MeshData m, Form form, Sleeve s, Weft weft)
        {
            form.Nails(m, Paint.Of(0.42f, 0.34f, 0.27f, 0f, 0.32f), Paint.Of(0.13f, 0.09f, 0.07f, 0f, 0.6f));
            // 붕대: 가장자리는 때가 끼고, 군데군데 마른 피가 배어 있다
            Func<int, Func<float, float, Paint>> gauze = i => (w, x) =>
            {
                float n = Noise.Fbm(w * 0.022f + i * 3f, x * 1.4f, i * 1.7f, 3);
                Paint c = Paint.Lerp(Paint.Of(0.60f, 0.53f, 0.41f, 0f, 0.96f), Paint.Of(0.36f, 0.29f, 0.20f, 0f, 0.96f), 1.5f * n - 0.35f);
                if (i < 20) c = Paint.Lerp(c, Paint.Of(0.27f, 0.045f, 0.030f, 0f, 0.8f), 0.85f * V3.Step(0.60f, 0.74f, Noise.Fbm(w * 0.016f + 5f, i * 0.45f + x * 0.2f, 4f, 2)));
                return Math.Abs(x) > 0.93f ? c.Shade(0.50f).Cavity(0.5f) : c;
            };
            float[] e = { 0.74f, 0.60f, 0.47f, 0.33f, 0.19f, 0.05f, -0.07f, -0.37f }, lean = { 0.05f, -0.06f, 0.06f, -0.05f, 0.07f, -0.04f, 0.03f, 0.02f };
            for (int i = 0; i < e.Length; i++) form.Band(m, e[i], 0.088f, lean[i], 0.0003f + 0.0005f * (i % 3), 0.0014f, 28, gauze(i));
            float[] f1 = { 0.0215f, 0.0285f, 0.0350f }, f3 = { 0.62f, 0.76f }, f0 = { 0.0300f, 0.0370f };
            for (int i = 0; i < 3; i++) form.FingerWrap(m, 1, f1[i], 0.0042f, (i % 2 == 0 ? 1f : -1f) * 0.0014f, 0.0003f * (i + 1), gauze(20 + i));
            for (int i = 0; i < 2; i++) form.FingerWrap(m, 3, V3.Mix(form.digits[3].from[1], form.digits[3].from[2], f3[i] - 0.25f), 0.0042f, i == 0 ? 0.0012f : -0.0012f, 0.0003f * (i + 1), gauze(24 + i));
            for (int i = 0; i < 2; i++) form.FingerWrap(m, 0, f0[i], 0.0048f, i == 0 ? 0.0014f : -0.0010f, 0.0003f * (i + 1), gauze(26 + i));

            // 풀린 붕대 끝: 손날에서 테이블로 흘러내린다
            Vec3f knot = form.root.Point(form.OnBand(0.20f, 96f, 0.0012f));
            Trail(m, knot, V3.Of(0.030f, 0f, -0.010f), 0.0065f, gauze(28));

            // 묵주: 손목을 두른 알과 아래로 늘어진 가닥
            Paint wood = Paint.Of(0.110f, 0.022f, 0.018f, 0f, 0.16f), eye = Paint.Of(0.80f, 0.54f, 0.22f, 1f, 0.32f);
            const int fine = 72;
            var ring = new Vec3f[fine + 1];
            var run = new float[fine + 1];
            for (int i = 0; i <= fine; i++)
            {
                float w = 360f * i / fine;
                ring[i] = form.root.Point(form.OnBand(-0.205f + 0.02f * V3.Sin(w * V3.Deg), w, 0.0040f));
                if (ring[i].y < 0.0046f) ring[i].y = 0.0046f;
                if (i > 0) run[i] = run[i - 1] + V3.Dist(ring[i], ring[i - 1]);
            }
            int beads = (int)Math.Round(run[fine] / 0.0094f);
            MeshData ball = Shapes.Ball(0.0046f, 0.0046f, 0.0046f, 7, wood);
            for (int i = 0, k = 0; i < beads; i++)
            {
                float at = run[fine] * i / beads;
                while (run[k + 1] < at) k++;
                m.Append(ball, Xform.Move(V3.Lerp(ring[k], ring[k + 1], (at - run[k]) / (run[k + 1] - run[k]))));
            }
            Vec3f hang = form.root.Point(form.OnBand(-0.19f, -92f, 0.0050f));
            var strand = new Vec3f[9];
            for (int i = 0; i < 9; i++)
            {
                hang = V3.Add(hang, V3.Mul(V3.Norm(hang.y > 0.0125f && i < 5 ? V3.Of(-0.35f, -1f, -0.15f) : V3.Of(-0.45f + 0.10f * i, 0f, -1f)), 0.0090f));
                if (hang.y < 0.0048f) hang.y = 0.0048f;
                strand[i] = hang;
                if (i < 8) m.Append(i == 6 ? Shapes.Ball(0.0050f, 0.0050f, 0.0050f, 10, eye) : ball, Xform.Move(hang));
            }
            bool flat = strand[8].y < 0.010f;
            Xform charm = Xform.Move(strand[8].x, flat ? 0.0016f : strand[8].y - 0.004f, strand[8].z - 0.0035f) * (flat ? Xform.RotY(20f) : Xform.RotX(-80f));
            m.Append(Shapes.Lathe(Shapes.Profile(0.0070f, -0.0012f, 0.0082f, 0f, 0.0082f, 0.0012f, 0.0070f, 0.0022f, 0.0052f, 0.0012f, 0.0036f, 0.0012f, 0.0026f, 0.0030f, 0f, 0.0036f), 16, eye, 30f, null,
                (w, y) => y > 0.0010f && y < 0.00125f ? eye.Shade(0.3f) : eye), charm);

            // 넓은 수도복 소매: 입구가 크고 단이 해졌다
            Func<float, float, float> drape = (t, w) => 0.5f + 0.5f * V3.Sin(w * 7f * V3.Deg + 14f * t + 1.3f * V3.Sin(w * 2f * V3.Deg));
            s.radius = (t, w) => V3.Mix(s.Oval(w, 0.0600f, 0.0480f), 0.0500f, V3.Step(0.045f, 0.13f, t)) + 0.0066f * (drape(t, w) - 0.5f) * (1f - V3.Step(0.06f, 0.14f, t))
                + 0.0050f * (Folds(t / 0.036f, w, 4) - 0.35f) * V3.Step(0.055f, 0.080f, t) * (1f - V3.Step(0.135f, 0.15f, t)) + 0.0010f * V3.Sin(w * 31f) * (1f - V3.Step(0.030f, 0.036f, t));
            Paint hem = Paint.Of(0.30f, 0.040f, 0.032f, 0f, 0.95f);
            s.Weave(m, Rows(0.030f, s.length, 12, 0.0350f, 0.0356f, 0.0400f, 0.0406f), weft.columns, 0.0036f, 0.030f,
                (t, w) => t > 0.0353f && t < 0.0403f ? hem.Shade(0.7f + 0.5f * drape(t, w)) : weft.paint(t, w, V3.Mix(drape(t, w), Folds(t / 0.036f, w, 4), V3.Step(0.05f, 0.09f, t))), weft.lining);
        }

        /// <summary>붕대의 풀린 끝: p에서 떨어져 테이블에 닿으면 toward로 눕는 얇은 띠. 끝은 올이 풀렸다.</summary>
        static void Trail(MeshData m, Vec3f p, Vec3f toward, float half, Func<float, float, Paint> paint)
        {
            float drop = Math.Min(p.y - 0.0012f, 0.045f);
            Vec3f dir = V3.Norm(toward);
            bool lies = p.y - drop < 0.002f;
            m.Append(Shapes.Sheet(4, 12, (u, v) =>
            {
                float fall = V3.Clamp01(v / 0.55f), run = lies ? V3.Len(toward) * v : 0.010f * V3.Sin(v * 3f);
                float x = (u * 2f - 1f) * half * (v > 0.95f ? 0.8f + 0.3f * V3.Sin(u * 21f) : 1f);
                Vec3f q = V3.Mad(p, dir, run + 0.002f);
                q.y = p.y - drop * (lies ? fall * fall * (3f - 2f * fall) : v) + (lies ? 0.0022f * V3.Clamp01(V3.Sin(v * 14f)) * V3.Step(0.6f, 0.75f, v) : 0f) + 0.0003f;
                return V3.Add(q, V3.Of(0f, 0f, x + 0.006f * V3.Sin(v * 4f)));
            }, (u, v) => paint(v * 200f, (u * 2f - 1f) * (v > 0.95f ? 0.95f : 1f)), 60f, true));
        }

        static void Devil(MeshData m, Form form, Sleeve s, Weft weft)
        {
            form.Claws(m, Paint.Of(0.022f, 0.016f, 0.020f, 0f, 0.10f), Paint.Of(0.16f, 0.018f, 0.020f, 0f, 0.35f));
            Paint silk = Paint.Of(0.32f, 0.010f, 0.018f, 0f, 0.42f), gold = Paint.Of(0.90f, 0.60f, 0.22f, 1f, 0.24f), dark = Paint.Of(0.25f, 0.13f, 0.05f, 1f, 0.5f);
            s.radius = (t, w) => V3.Mix(s.Oval(w, 0.0360f, 0.0290f), 0.0420f, V3.Step(0.02f, 0.10f, t)) + 0.0008f * V3.Sin(w * 3f * V3.Deg);
            s.Weave(m, Rows(0.016f, 0.058f, 6, 0.0190f, 0.0197f, 0.0204f), Columns(40), 0.0022f, 0.016f, (t, w) => t > 0.0193f && t < 0.0201f ? silk.Shade(0.35f).Cavity(0.5f) : silk, silk.Shade(0.35f));
            Xform link = s.Seat(0.0265f, -30f, 0.0004f);
            m.Append(Button(0.0052f, 0.0024f, gold, dark), link);
            m.Append(Gem(0.0036f, 0.0026f, Paint.Of(0.9f, 0.10f, 0.02f, 0f, 0.1f).Glow(1.2f)), link * Xform.Move(0f, 0.0022f, 0f));

            s.radius = (t, w) => V3.Mix(s.Oval(w, 0.0425f, 0.0360f), 0.0500f, V3.Step(0.03f, 0.12f, t)) + 0.0042f * (Folds(t / 0.034f, w, 6) - 0.35f) * V3.Step(0.040f, 0.065f, t) * (1f - V3.Step(0.135f, 0.15f, t));
            Paint satin = Paint.Of(0.085f, 0.070f, 0.080f, 0f, 0.26f);
            s.Weave(m, Rows(0.038f, s.length, 14, 0.0465f, 0.0470f), weft.columns, 0.0028f, 0.014f, (t, w) => t < 0.0467f ? satin : weft.paint(t, w, Folds(t / 0.034f, w, 6)), weft.lining);
            Paint jet = Paint.Of(0.03f, 0.022f, 0.026f, 0f, 0.12f);
            for (int i = 0; i < 3; i++) m.Append(Button(0.0046f, 0.0028f, jet, silk), s.Seat(0.055f + i * 0.0130f, -44f, 0.0003f));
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
            public float claw;                  // 손톱이 손끝 앞으로 나온 길이 (m)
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
            public readonly HandShape shape;
            public Vec3f elbow;                             // 소매가 끝나는 자리 (모델의 좌표)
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
                this.shape = shape;
                Bones();
                if (shape == HandShape.Grip) PoseGrip();
                else if (shape == HandShape.Snap) PoseSnap();
                else PoseRest();
                Forearm();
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
                        if (Lowest(digits[i], digits[i].belly[6]) > 0.0002f) lo = b; else hi = b;
                    }
                }
                var thumb = digits[0];
                float down = -0.8f, high = 0.4f;
                for (int n = 0; n < 14; n++)
                {
                    float y = (down + high) * 0.5f;
                    thumb.Pose(Mm(20f * look.wide, -9f, 15f), V3.Of(0.60f, y, -0.74f), V3.Of(0.62f, 0.78f, 0f), 0f, 14f, 16f);
                    if (Lowest(thumb, thumb.wide[6] * 0.95f) > 0.0002f) high = y; else down = y;
                }
            }

            /// <summary>손끝(긴 손톱이 있으면 그 끝)의 높이.</summary>
            float Lowest(Digit d, float belly)
            {
                float y = root.Point(d.joint[3]).y - belly;
                if (look.claw > 0f) y = Math.Min(y, root.Point(ClawTip(d)).y - 0.0008f);
                return y;
            }

            Vec3f ClawTip(Digit d) { return V3.Mad(V3.Mad(d.joint[3], d.dir[2], d.tip + look.claw), d.up[2], -0.18f * look.claw); }

            /// <summary>원점에 선 손잡이를 감싼 주먹: 손날을 아래로 세우고, 마디마다 손잡이에 닿을 때까지 굽힌다.</summary>
            void PoseGrip()
            {
                const float handle = 0.0145f;
                float w = look.wide, hy = -(0.0165f * look.thick + handle), hz = -0.069f;
                root = Xform.Move(0f, 0.056f, 0f) * Xform.RotY(12f) * Xform.RotZ(90f) * Xform.Move(0.003f * w, -hy, -hz);
                float[] most = { 88f, 108f, 62f };
                for (int i = 1; i < 5; i++)
                {
                    Digit d = digits[i];
                    var b = new float[3];
                    Vec3f f = V3.Of(0.02f * (i - 2.5f), 0f, -1f);
                    for (int k = 0; k < 3; k++)
                    {
                        float near = handle + d.belly[k * 2 + 1] * 0.96f;
                        for (b[k] = 8f; b[k] < most[k]; b[k] += 2f)
                        {
                            d.Pose(heads[i - 1], f, V3.Up, b[0], b[1], b[2]);
                            Vec3f p = d.joint[k], e = V3.Sub(d.joint[k + 1], p), q = V3.Of(0f, hy - p.y, hz - p.z);
                            e.x = 0f;
                            if (ToEdge(q, e) < near) break;
                        }
                    }
                    d.Pose(heads[i - 1], f, V3.Up, b[0], b[1], b[2]);
                }
                // 엄지는 검지와 중지의 둘째 마디 위를 덮는다
                Digit one = digits[1], two = digits[2], thumb = digits[0];
                Vec3f outward = V3.Norm(V3.Add(one.up[1], two.up[1]));
                Vec3f rest = V3.Lerp(V3.Lerp(one.joint[1], one.joint[2], 0.55f), V3.Lerp(two.joint[1], two.joint[2], 0.55f), 0.30f);
                // 살이 두꺼운 손에서는 엄지가 손가락을 뚫지 않을 때까지 바깥으로 돌아간다
                float best = -1f, pick = 0f;
                for (int n = 0; n <= 14; n++)
                {
                    float off = n < 14 ? 0.0015f * n : pick;
                    Vec3f at = V3.Mad(rest, outward, one.back[3] + thumb.belly[5] * 0.92f + off);
                    at.x += off * 0.6f;
                    Reach(thumb, Mm(21f * w, -9f, 17f), at, V3.Of(0.75f, -0.8f, 0.4f));
                    float clear = 1f;
                    for (int k = 0; k <= 12; k++)
                    {
                        Vec3f p = k < 6 ? V3.Lerp(thumb.joint[1], thumb.joint[2], k / 6f) : V3.Lerp(thumb.joint[2], thumb.joint[3], (k - 6) / 6f);
                        clear = Math.Min(clear, Math.Min(one.Dist(p), two.Dist(p)) - thumb.belly[k < 6 ? 3 : 5]);
                    }
                    // 닿지 못할 만큼 멀면 엄지가 뻣뻣이 뻗으므로 꺼린다
                    float score = Math.Min(clear + 0.0022f, 0f) - 0.03f * off - (thumb.bend[1] < 6f ? 0.012f : 0f);
                    if (score > best) { best = score; pick = off; }
                }
                // 그래도 앞을 덮지 못하는 두툼한 손은 엄지를 검지 위에 얹는다
                if (best < -0.0045f)
                    Reach(thumb, Mm(21f * w, -9f, 17f), V3.Add(V3.Lerp(one.joint[1], one.joint[2], 0.35f), V3.Of(one.wide[2] + thumb.belly[5] * 0.80f, 0f, 0f)), V3.Of(1f, -0.2f, 0.3f));
            }

            /// <summary>엄지와 중지를 맞댄 손: 튕기기 직전. 손날을 비스듬히 세워 맞댄 손끝이 플레이어에게 보인다.</summary>
            void PoseSnap()
            {
                root = Xform.Move(-0.020f, 0.066f, 0.066f) * Xform.RotY(10f) * Xform.RotZ(62f) * Xform.RotX(-6f);
                float[] b0 = { 0f, 38f, 60f, 74f, 72f }, b1 = { 0f, 92f, 54f, 88f, 88f }, b2 = { 0f, 48f, 22f, 46f, 44f }, spread = { 0f, 6f, 2f, -2f, -6f };
                for (int i = 1; i < 5; i++)
                    digits[i].Pose(heads[i - 1], V3.Of(V3.Sin(spread[i] * V3.Deg), 0f, -V3.Cos(spread[i] * V3.Deg)), V3.Up, b0[i], b1[i], b2[i]);
                Digit mid = digits[2], thumb = digits[0];
                Vec3f pad = V3.Mad(V3.Lerp(mid.joint[2], mid.joint[3], 0.75f), mid.up[2], -(mid.belly[5] + thumb.belly[5] * 0.55f));
                pad.x += thumb.belly[5] * 0.55f;
                Reach(thumb, Mm(20f * look.wide, -9f, 15f), pad, V3.Of(0.9f, -0.15f, 0.35f));
            }

            /// <summary>손끝이 target에 오도록 마디를 굽힌다. 관절은 outward 쪽으로 불룩해진다.</summary>
            static void Reach(Digit d, Vec3f at, Vec3f target, Vec3f outward)
            {
                Vec3f to = V3.Sub(target, at);
                float want = V3.Len(to), lo = 0f, hi = 95f, x = 0f, y = 0f;
                to = V3.Norm(to);
                outward = V3.Norm(V3.Mad(outward, to, -V3.Dot(outward, to)));
                for (int n = 0; n < 16; n++)
                {
                    float b = (lo + hi) * 0.5f, a1 = b * V3.Deg, a2 = b * 1.7f * V3.Deg;
                    x = d.len[0] + d.len[1] * V3.Cos(a1) + d.len[2] * V3.Cos(a2);
                    y = d.len[1] * V3.Sin(a1) + d.len[2] * V3.Sin(a2);
                    if (x * x + y * y > want * want) lo = b; else hi = b;
                }
                float r = (float)Math.Sqrt(x * x + y * y), c = x / r, s = y / r;
                d.Pose(at, V3.Add(V3.Mul(to, c), V3.Mul(outward, s)), V3.Add(V3.Mul(outward, c), V3.Mul(to, -s)), 0f, lo, lo * 0.7f);
            }

            /// <summary>팔뚝은 손목에서 소매 끝(모델의 좌표로 늘 같은 자리)을 향한다.</summary>
            void Forearm()
            {
                elbow = V3.Of(0f, shape == HandShape.Rest ? 0.045f : 0.052f, 0.200f);
                Vec3f a = V3.Norm(V3.Sub(elbow, root.t));
                arm = V3.Of(V3.Dot(a, root.x), V3.Dot(a, root.y), V3.Dot(a, root.z));
                armUp = V3.Norm(V3.Mad(V3.Up, arm, -arm.y));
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
                for (int i = 0; i < 4; i++)
                {
                    // 뿌리 관절의 혹과, 거기서 손목으로 가는 힘줄
                    if (look.knuckle > 1f)
                    {
                        Vec3f top = V3.Add(heads[i], V3.Of(0f, 0.0022f * (look.knuckle - 1f), 0f));
                        Add(top, top, 9.0f * h, 9.0f * h, 0.005f);
                    }
                    if (look.tendon > 0.6f)
                    {
                        float lift = 0.0065f + 0.0022f * look.tendon;
                        Add(V3.Add(V3.Lerp(bases[1], bases[2], 0.2f + 0.2f * i), V3.Of(0f, lift - 0.002f, 0f)), V3.Add(heads[i], V3.Of(0f, lift, 0f)), 0.0022f, 0.0028f, 0.0035f);
                    }
                }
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

            /// <summary>
            /// 굽힌 자세에서 엄지 뿌리의 그물 사이가 벌어지는 데를 메우는 속살. 겉면보다 조금 안쪽이라 틈으로만 보인다.
            /// </summary>
            public void Core(MeshData m, Func<Spot, Paint> color)
            {
                Digit t = digits[0];
                Vec3f a = t.joint[0], b = V3.Lerp(t.joint[0], t.joint[1], 0.9f), c = digits[1].joint[0], pad = V3.Of(0.013f, 0.013f, 0.009f);
                var lo = V3.Of(Math.Min(a.x, Math.Min(b.x, c.x)), Math.Min(a.y, Math.Min(b.y, c.y)), Math.Min(a.z, Math.Min(b.z, c.z)));
                var hi = V3.Of(Math.Max(a.x, Math.Max(b.x, c.x)), Math.Max(a.y, Math.Max(b.y, c.y)), Math.Max(a.z, Math.Max(b.z, c.z)));
                MeshData o = Sculpt.Mesh(p => Whole(p) + 0.0007f, V3.Sub(lo, pad), V3.Add(hi, pad), look.fat < 1f ? 0.0054f : 0.0064f,
                    (p, n) => color(new Spot { part = 5, s = 0.5f, top = 0.3f, g = 0.1f, p = p, n = n, open = 0.7f }));
                m.Append(o, root);
            }

            // ───── 손에 걸치는 것 ─────

            /// <summary>손가락 살갗의 한 점 (손의 좌표). s는 손끝을 넘어도 되고, deg는 등이 0, 엄지 쪽이 +다.</summary>
            Vec3f On(Digit g, float s, float deg, float lift)
            {
                Vec3f o, f, u;
                g.Frame(Math.Min(s, g.from[3]), out o, out f, out u);
                if (s > g.from[3]) o = V3.Mad(o, f, s - g.from[3]);
                Vec3f ray = V3.Add(V3.Mul(u, V3.Cos(deg * V3.Deg)), V3.Mul(g.side, V3.Sin(deg * V3.Deg)));
                float r = 0.006f;
                for (int n = 0; n < 8; n++) r = V3.Clamp(r - g.Dist(V3.Mad(o, ray, r)), 0.0004f, 0.024f);
                return V3.Mad(o, ray, r + lift);
            }

            /// <summary>짧게 깎은 손톱: 살에 묻힌 뿌리에서 손끝까지 휘어진 얇은 판.</summary>
            public void Nails(MeshData m, Paint nail, Paint edge)
            {
                for (int i = 0; i < 5; i++)
                {
                    Digit g = digits[i];
                    float a = g.from[2] + g.len[2] * 0.42f, b = g.from[3] + g.tip * 0.62f;
                    MeshData plate = Shapes.Sheet(6, 5, (u, v) =>
                    {
                        float rim = Math.Max(Math.Abs(u * 2f - 1f), v < 0.5f ? 1f - v * 2f : 0f), round = 1f - 0.30f * (1f - V3.Clamp01(v * 3f)) * Math.Abs(u * 2f - 1f);
                        float s = V3.Mix(a, b, v + (1f - v) * 0.16f * (u * 2f - 1f) * (u * 2f - 1f));
                        return root.Point(On(g, s, (u * 2f - 1f) * 54f * round, rim > 0.95f && v < 0.95f ? -0.0004f : 0.0007f));
                    }, (u, v) => v > 0.9f ? edge : (Math.Abs(u * 2f - 1f) > 0.95f || v < 0.05f ? nail.Shade(0.55f).Cavity(0.4f) : Paint.Lerp(edge, nail, V3.Step(0.10f, 0.36f, v))), 60f);
                    Face(plate, g, 2);
                    m.Append(plate);
                }
            }

            /// <summary>면이 손가락 등 쪽을 보게 맞춘다.</summary>
            void Face(MeshData sheet, Digit g, int k)
            {
                Vec3f up = root.Dir(g.up[k]), sum = V3.Zero;
                for (int i = 0; i < sheet.nrm.Count; i++) sum = V3.Add(sum, sheet.nrm[i]);
                if (V3.Dot(sum, up) >= 0f) return;
                for (int i = 0; i < sheet.nrm.Count; i++) sheet.nrm[i] = V3.Mul(sheet.nrm[i], -1f);
                for (int i = 0; i < sheet.tri.Count; i += 3) { int t = sheet.tri[i + 1]; sheet.tri[i + 1] = sheet.tri[i + 2]; sheet.tri[i + 2] = t; }
            }

            /// <summary>짐승 같은 긴 손톱: 마디의 등에서 솟아 손끝을 지나 아래로 휜다.</summary>
            public void Claws(MeshData m, Paint horn, Paint root0)
            {
                for (int i = 0; i < 5; i++)
                {
                    Digit g = digits[i];
                    float claw = look.claw * (shape == HandShape.Grip && i > 0 ? 0.35f : 1f);
                    var key = new[]
                    {
                        V3.Mad(V3.Mad(g.joint[2], g.dir[2], g.len[2] * 0.34f), g.up[2], g.back[4] * 0.62f),
                        V3.Mad(V3.Mad(g.joint[2], g.dir[2], g.len[2] * 0.80f), g.up[2], g.back[5] * 0.80f),
                        V3.Mad(V3.Mad(g.joint[3], g.dir[2], g.tip + claw * 0.30f), g.up[2], g.back[6] * 0.55f),
                        V3.Mad(V3.Mad(g.joint[3], g.dir[2], g.tip + claw), g.up[2], -0.18f * claw),
                    };
                    for (int k = 0; k < 4; k++) key[k] = root.Point(key[k]);
                    float r = g.back[5] * 0.62f, wide = g.wide[6] * 1.02f / r;
                    m.Append(Shapes.Tube(Shapes.Spline(key, 4), k => r * (k < 0.15f ? 0.7f + 2f * k : 1f - 0.92f * (float)Math.Pow((k - 0.15f) / 0.85f, 1.6f)), 9, false, horn, wide, root.Dir(g.side), true, 60f,
                        (k, w) => Paint.Lerp(root0, horn, V3.Step(0.05f, 0.35f, k)).Rough(horn.rough)));
                }
            }

            /// <summary>손가락에 낀 고리. 앞뒤 half, 두께 thick. paint(각, 앞뒤 −1~1)로 칠한다.</summary>
            public void Ring(MeshData m, int i, float s, float half, float thick, int around, Func<float, float, Paint> paint)
            {
                Digit g = digits[i];
                float[] x = { -1f, -1f, -0.62f, 0f, 0.62f, 1f, 1f }, y = { -0.5f, 0.62f, 1f, 1.12f, 1f, 0.62f, -0.5f };
                Loop(m, x.Length, around, (a, k) =>
                {
                    float fit = 0f;
                    Vec3f o, f, u;
                    g.Frame(s, out o, out f, out u);
                    fit = Math.Max(V3.Dist(o, On(g, s, a, 0f)), V3.Dist(V3.Mad(o, f, half * x[k]), On(g, s + half * x[k], a, 0f)));
                    Vec3f ray = V3.Add(V3.Mul(u, V3.Cos(a * V3.Deg)), V3.Mul(g.side, V3.Sin(a * V3.Deg)));
                    return V3.Mad(V3.Mad(o, f, half * x[k]), ray, fit + thick * y[k]);
                }, (a, k) => paint(a, x[k]).Cavity(y[k] < 0f ? 0.3f : 1f), 40f);
            }

            /// <summary>반지의 알이 앉는 자리: +y가 손가락 등 바깥, z가 손가락 방향.</summary>
            public Xform Seat(int i, float s, float lift)
            {
                Digit g = digits[i];
                Vec3f o, f, u;
                g.Frame(s, out o, out f, out u);
                f = V3.Norm(V3.Mad(f, u, -V3.Dot(f, u)));
                Vec3f x = V3.Cross(u, f);
                return root * new Xform { x = x, y = u, z = f, t = On(g, s, 0f, lift) };
            }

            /// <summary>손가락에 감은 붕대 한 바퀴. lean만큼 비스듬하다.</summary>
            public void FingerWrap(MeshData m, int i, float s, float half, float lean, float lift, Func<float, float, Paint> paint)
            {
                Digit g = digits[i];
                float[] x = { -1f, -0.90f, 0.90f, 1f }, y = { -0.0004f, 0.0007f, 0.0007f, -0.0004f };
                Loop(m, 4, 12, (a, k) => On(g, s + half * x[k] + lean * V3.Sin(a * V3.Deg), a, lift + y[k]), (a, k) => paint(a, x[k]), 55f);
            }

            /// <summary>손바닥과 손목을 두른 띠의 한 점. e는 손목 0에서 뿌리 관절 1까지 (음수는 팔뚝).</summary>
            public Vec3f OnBand(float e, float deg, float lift)
            {
                Vec3f o, ray;
                float r = BandRay(e, deg, out o, out ray);
                return V3.Mad(o, ray, r + lift);
            }

            float BandRay(float e, float deg, out Vec3f o, out Vec3f ray)
            {
                o = Middle(1.45f, e);
                Vec3f across = V3.Norm(V3.Sub(Middle(0f, e), Middle(3f, e))), ahead = e < 0f ? V3.Mul(arm, -1f) : V3.Norm(V3.Sub(Middle(1.5f, e + 0.1f), Middle(1.5f, e)));
                across = V3.Norm(V3.Mad(across, ahead, -V3.Dot(across, ahead)));
                Vec3f dorsal = V3.Cross(ahead, across);
                if (dorsal.y < 0f) dorsal = V3.Mul(dorsal, -1f);
                float c = V3.Cos(deg * V3.Deg), s = V3.Sin(deg * V3.Deg) * 1.8f, l = (float)Math.Sqrt(c * c + s * s);
                ray = V3.Add(V3.Mul(dorsal, c / l), V3.Mul(across, s / l));
                float r = 0.012f;
                for (int n = 0; n < 14; n++) r = V3.Clamp(r - Palm(V3.Mad(o, ray, r)), 0.004f, 0.060f);
                // 뿌리 관절 가까이서는 손가락 살이 손등 위로 올라온다
                float own = r;
                if (e > 0f) for (int n = 0; n < 7; n++) r = V3.Clamp(r - Whole(V3.Mad(o, ray, r)), own, own + 0.0075f);
                return r;
            }

            /// <summary>손바닥이나 손목을 한 바퀴 두른 띠. half는 e로 잰 반너비, lean은 비스듬한 정도.</summary>
            public void Band(MeshData m, float e, float half, float lean, float lift, float thick, int around, Func<float, float, Paint> paint)
            {
                float[] x = { -1f, -0.94f, 0.94f, 1f }, y = { -0.6f, 1f, 1f, -0.6f };
                var o = new Vec3f[4 * around];
                var ray = new Vec3f[4 * around];
                var r = new float[4 * around];
                for (int k = 0; k < 4; k++)
                {
                    for (int c = 0; c < around; c++)
                    {
                        float a = 360f * c / around;
                        r[k * around + c] = BandRay(e + half * x[k] + lean * V3.Sin((a + 20f) * V3.Deg), a, out o[k * around + c], out ray[k * around + c]);
                    }
                    // 팽팽한 띠는 골을 따라 들어가지 않고 건너뛴다: 이웃 사이의 곧은 줄보다 안으로 못 들어가게 당긴다
                    for (int n = 0; n < 12; n++)
                        for (int c = 0; c < around; c++)
                        {
                            int i = k * around + c, p = k * around + (c + 1) % around, q = k * around + (c + around - 1) % around;
                            Vec3f mid = V3.Lerp(V3.Mad(o[p], ray[p], r[p]), V3.Mad(o[q], ray[q], r[q]), 0.5f);
                            r[i] = Math.Max(r[i], V3.Dot(V3.Sub(mid, o[i]), ray[i]));
                        }
                }
                Loop(m, 4, around, (a, k) =>
                {
                    int i = k * around + (int)Math.Round(a * around / 360f) % around;
                    return V3.Mad(o[i], ray[i], r[i] + lift + thick * y[k]);
                }, (a, k) => paint(a, x[k]).Cavity(y[k] < 0f ? 0.35f : 1f), 50f);
            }

            /// <summary>닫힌 고리 모양 그물. at(각, 줄)은 손의 좌표를 준다. 바깥을 보게 방향을 맞춘다.</summary>
            void Loop(MeshData m, int rows, int around, Func<float, int, Vec3f> at, Func<float, int, Paint> paint, float crease)
            {
                var o = new MeshData();
                Vec3f mid = V3.Zero;
                for (int k = 0; k < rows; k++)
                    for (int c = 0; c < around; c++)
                    {
                        float a = 360f * c / around;
                        Vec3f p = root.Point(at(a, k));
                        if (p.y < 0.0004f) p.y = 0.0004f;
                        mid = V3.Mad(mid, p, 1f / (rows * around));
                        o.Add(p, paint(a, k));
                    }
                float turn = 0f;
                int h = rows / 2 - 1;
                for (int c = 0; c < around; c++)
                {
                    Vec3f p = o.pos[h * around + c], q = o.pos[h * around + (c + 1) % around], r = o.pos[(h + 1) * around + c];
                    turn += V3.Dot(V3.Cross(V3.Sub(q, p), V3.Sub(r, p)), V3.Sub(p, mid));
                }
                for (int k = 0; k < rows - 1; k++)
                    for (int c = 0; c < around; c++)
                    {
                        int a = k * around + c, b = k * around + (c + 1) % around, d = a + around, e = b + around;
                        if (turn > 0f) o.Quad(a, b, e, d); else o.Quad(a, d, e, b);
                    }
                m.Append(o.Smooth(crease));
            }

            /// <summary>장갑 손등의 솔기 세 줄: 도톰한 실 위로 땀이 하나씩 솟는다.</summary>
            public void Seams(MeshData m, float radius, Paint thread, Paint gap)
            {
                for (int i = 0; i < 3; i++)
                {
                    const int n = 27;
                    var path = new Vec3f[n];
                    for (int k = 0; k < n; k++)
                    {
                        float e = V3.Mix(0.24f, 0.86f, k / (n - 1f)), g = 1.5f + (i - 1) * V3.Mix(0.78f, 1f, k / (n - 1f));
                        Vec3f o = V3.Add(Middle(g, e), V3.Of(0f, 0.030f, 0f));
                        for (int j = 0; j < 14; j++) o.y -= Math.Max(-0.002f, Whole(o));
                        path[k] = root.Point(V3.Add(o, V3.Of(0f, k == 0 || k == n - 1 ? -0.0008f : radius * 0.35f, 0f)));
                    }
                    m.Append(Shapes.Tube(path, k => radius * ((int)Math.Round(k * (n - 1)) % 2 == 0 ? 1.15f : 0.62f), 5, false, thread, 1f, null, false, 60f,
                        (k, w) => (int)Math.Round(k * (n - 1)) % 2 == 0 ? thread : gap));
                }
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
                Vec3f face = V3.Cross(V3.Sub(net[b].p, net[a].p), V3.Sub(net[c].p, net[a].p));
                if (V3.Len(face) < 1e-10f) return;
                // 깊이 굽힌 뿌리에서는 줄이 겹쳐 뒤집힌 조각이 생긴다. 어차피 보이지 않으므로 버린다
                if (V3.Dot(V3.Norm(face), V3.Add(net[a].n, V3.Add(net[b].n, net[c].n))) < -0.1f) return;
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
