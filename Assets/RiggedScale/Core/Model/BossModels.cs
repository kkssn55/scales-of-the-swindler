using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>
    /// 맞은편 다섯 손님. 저울 앞은 -z, 몸통 원점은 테이블 높이다.
    /// 얼굴과 몸통은 목의 같은 점을 기준으로 회전한다. 손, 소매와 저울의 좌표는 독립적이다.
    /// </summary>
    public static partial class BossModels
    {
        /// <summary>보스가 앉는 자리 (저울 좌표).</summary>
        public static readonly Vec3f At = new Vec3f(-0.355f, StageGeometry.TableY, 0.87f);

        public static string Name(string boss) { return "boss_" + boss; }

        /// <summary>
        /// 보스를 어둠에서 떼어 내는 빛 둘. 둘 다 뒤에서 윤곽을 긋는다: 3번은 왼쪽 창의 찬 빛, 4번은 오른쪽 네온의 분홍빛.
        /// 등의 빛줄기가 몸의 오른쪽을 뿌옇게 덮으므로 4번이 없으면 그쪽 윤곽이 사라진다. 얼굴은 일부러 어둡게 둔다.
        /// </summary>
        public static void Light(NoirRig rig, string boss, float power = 1f)
        {
            Vec3f cold = V3.Of(4.0f, 5.2f, 8.0f), pink = V3.Of(6.4f, 1.15f, 1.7f);
            switch (boss)
            {
                case "appraiser": cold = V3.Mul(cold, 0.70f); pink = V3.Mul(pink, 0.80f); break;        // 흰 수염과 깃이 타지 않게
                case "captain": cold = V3.Mul(cold, 0.72f); pink = V3.Mul(pink, 0.85f); break;
                case "zealot": cold = V3.Mul(cold, 0.95f); break;
                case "devil": cold = V3.Mul(cold, 1.0f); pink = V3.Of(9.0f, 0.75f, 0.68f); break;       // 악마의 윤곽은 핏빛이다
            }
            rig.Point(3, V3.Add(At, V3.Of(-0.46f, 0.72f, 0.20f)), V3.Mul(cold, power), 1.0f);
            rig.Point(4, V3.Add(At, V3.Of(0.44f, 0.66f, 0.26f)), V3.Mul(pink, power), 0.9f);
        }

        // Offline previews and the model catalogue use the assembled figure.
        // The player caches just the two articulated parts once per merchant.
        public static MeshData Build(string boss) { return Coat(boss).Append(Head(boss)); }

        public static MeshData Coat(string boss)
        {
            switch (boss)
            {
                case "moneylender": return Moneylender();
                case "appraiser": return Appraiser();
                case "captain": return Captain();
                case "zealot": return Zealot();
                default: return Devil();
            }
        }

        public static MeshData Head(string boss)
        {
            switch (boss)
            {
                case "moneylender": return LenderHead();
                case "appraiser": return ListenerHead();
                case "captain": return CaptainHead();
                case "zealot":
                    var m = new MeshData();
                    Reliquary(m);
                    return m;
                default: return DevilHead();
            }
        }

        // ───── 같이 쓰는 도구 ─────

        const float BodyCell = 0.0190f;

        /// <summary>
        /// 어깨와 소매 끝. 팔 모델의 끝(±0.17, 0.25, −0.06, 반지름 0.085)을 조금 큰 소매산이 덮는다.
        /// q의 x는 이미 절댓값이다. wide는 어깨 끝, high는 어깨 위 높이.
        /// </summary>
        static float Shoulders(Vec3f q, float wide, float high, float round)
        {
            float d = Sculpt.Limb(q, V3.Of(0.045f, high + 0.022f, 0.012f), V3.Of(wide, high, 0f), 0.070f, round);
            // Fill the coat below the moving shoulder joint. Without the
            // dropped seam each sleeve reads as a separate ball in profile.
            d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(.15f, .25f, -.034f), V3.Of(.171f, .19f, -.076f), .099f, .10f), .056f);
            d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(.154f, .032f, -.052f), V3.Of(.172f, .216f, -.059f), .082f, .098f), .044f);
            return Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(.078f, .191f, -.083f), V3.Of(.12f, .23f, -.071f), .073f, .075f), .050f);
        }

        /// <summary>앞에서 쏘아 몸에 닿는 자리.</summary>
        static Vec3f Hit(Func<Vec3f, float> sdf, float x, float y)
        {
            var p = V3.Of(x, y, -0.36f);
            for (int i = 0; i < 70; i++)
            {
                float d = sdf(p);
                if (d < 0.0004f || p.z > 0.06f) break;
                p.z += Math.Max(0.0004f, d * 0.8f);
            }
            return p;
        }

        static Vec3f Slope(Func<Vec3f, float> sdf, Vec3f p)
        {
            const float h = 0.004f;
            return V3.Norm(V3.Of(sdf(V3.Of(p.x + h, p.y, p.z)) - sdf(V3.Of(p.x - h, p.y, p.z)), sdf(V3.Of(p.x, p.y + h, p.z)) - sdf(V3.Of(p.x, p.y - h, p.z)),
                sdf(V3.Of(p.x, p.y, p.z + h)) - sdf(V3.Of(p.x, p.y, p.z - h))));
        }

        /// <summary>
        /// 몸 위에 얹은 천 조각 (깃, 셔츠, 넥타이). at은 앞에서 본 (x, y)이고 u는 오른쪽, v는 위로 간다.
        /// 가장자리는 몸속으로 접어 넣어 두께가 보이게 한다.
        /// </summary>
        static MeshData Panel(Func<Vec3f, float> sdf, int nu, int nv, Func<float, float, Vec2f> at, float lift, Func<float, float, Paint> paint)
        {
            return Shapes.Sheet(nu + 2, nv + 2, (a, b) =>
            {
                float i = a * (nu + 2), j = b * (nv + 2);
                bool edge = i < 0.5f || j < 0.5f || i > nu + 1.5f || j > nv + 1.5f;
                Vec2f t = at(V3.Clamp01((i - 1f) / nu), V3.Clamp01((j - 1f) / nv));
                Vec3f p = Hit(sdf, t.x, t.y);
                return V3.Mad(p, Slope(sdf, p), edge ? -0.004f : lift);
            }, (a, b) => paint(V3.Clamp01((a * (nu + 2) - 1f) / nu), V3.Clamp01((b * (nv + 2) - 1f) / nv)), 50f);
        }

        /// <summary>몸을 타고 내리는 가는 줄 (핀 스트라이프, 솔기, 시곗줄의 바탕).</summary>
        static void Stripe(MeshData m, Func<Vec3f, float> sdf, Func<float, Vec2f> at, int steps, float width, Paint c)
        {
            m.Append(Shapes.Sheet(1, steps, (u, v) =>
            {
                Vec2f t = at(v);
                Vec3f p = Hit(sdf, t.x + (u - 0.5f) * width, t.y);
                return V3.Mad(p, Slope(sdf, p), 0.0036f);
            }, (u, v) => c, 80f));
        }

        static void Both(MeshData m, MeshData right)
        {
            m.Append(right);
            m.Append(right, Xform.Scale(-1f, 1f, 1f));
        }

        /// <summary>털 한 올, 술 한 가닥: 끝이 열린 가는 뿔. 아주 싸서 수백 개를 심는다. skin을 주면 살의 법선을 따라 빛을 받아 털이 한 덩어리로 보인다.</summary>
        static void Strand(MeshData m, Vec3f root, Vec3f dir, float len, float r0, float r1, Paint a, Paint b, int sides = 3, Vec3f? skin = null)
        {
            Xform t = Xform.YTo(dir);
            int start = m.VertexCount;
            for (int i = 0; i < sides; i++)
            {
                float w = V3.Tau * i / sides;
                Vec3f o = V3.Add(V3.Mul(t.x, V3.Cos(w)), V3.Mul(t.z, V3.Sin(w)));
                m.Add(V3.Mad(root, o, r0), skin.HasValue ? V3.Norm(V3.Mad(o, skin.Value, 0.45f)) : o, new Vec2f(0f, 0f), a);
                m.Add(V3.Add(V3.Mad(root, t.y, len), V3.Mul(o, r1)), skin.HasValue ? V3.Norm(V3.Mad(V3.Mad(o, skin.Value, 0.45f), t.y, 0.3f)) : V3.Norm(V3.Mad(o, t.y, 0.5f)), new Vec2f(0f, 1f), b);
            }
            for (int i = 0; i < sides; i++)
            {
                int p = start + i * 2, q = start + (i + 1) % sides * 2;
                m.Tri(p, p + 1, q + 1);
                m.Tri(p, q + 1, q);
            }
        }

        static void Button(MeshData m, Func<Vec3f, float> sdf, float x, float y, float r, Paint c, float lift = 0.002f)
        {
            Vec3f p = Hit(sdf, x, y), n = Slope(sdf, p);
            m.Append(Shapes.Lathe(Shapes.Profile(r, -0.003f, r, 0.0015f, r * 0.86f, 0.0030f, r * 0.62f, 0.0022f, 0f, 0.0034f), 9, c), Xform.Move(V3.Mad(p, n, lift)) * Xform.YTo(n));
        }

        /// <summary>머리에 얹는 모자: 물레로 깎고 앞뒤로 길쭉하게 늘린 뒤, 챙의 양옆을 말아 올린다.</summary>
        static MeshData Hat(Vec2f[] profile, int sides, float curl, float brimFrom, Func<Vec3f, Vec3f> dent, Func<float, float, Paint> paint)
        {
            MeshData m = Shapes.Lathe(profile, sides, Paint.Black, 35f, null, paint);
            m.Warp(p =>
            {
                float r = (float)Math.Sqrt(p.x * p.x + p.z * p.z), out_ = Math.Max(0f, r - brimFrom), s = r > 1e-5f ? p.x / r : 0f, f = r > 1e-5f ? -p.z / r : 0f;
                p.y += out_ * curl * s * s - out_ * curl * 0.45f * Math.Max(0f, f);
                p.z *= 1.14f;
                return dent != null ? dent(p) : p;
            });
            return m.Smooth(40f);
        }

        // A rolled, raised ribbon follows the oval crown. Two narrow
        // welts keep a crisp material boundary instead of interpolating
        // from felt to silk across the coarse rows of the hat profile.
        static MeshData Ribbon(float radius, float low, float high, Paint silk, bool onyx)
        {
            var profile = Shapes.Profile(radius - .001f, low, radius + .0016f, low,
                radius + .0023f, low + .0014f, radius + .0015f, low + .003f,
                radius + .0012f, high - .003f, radius + .0018f, high - .0016f,
                radius + .0014f, high, radius - .002f, high);
            var band = Shapes.Lathe(profile, 68, silk, 44, null, (a, y) =>
            {
                float edge = Math.Min(y - low, high - y);
                return edge < .001f ? silk.Shade(.39f) :
                    edge < .002f ? silk.Shade(1.28f) : silk.Shade(.88f + .09f * V3.Cos(6 * a));
            });
            band.Warp(p => V3.Of(p.x, p.y, p.z * 1.14f)).Smooth(46f);
            if (onyx)
            {
                // A small gilt lozenge repeats the signet on the dealer's hand.
                var pin = Xform.Scale(1, 1, 1.14f) * Xform.RotY(31f) *
                    Xform.Move(0, (low + high) * .5f, -radius - .003f) * Xform.RotZ(45f);
                band.Append(Shapes.Box(.014f, .014f, .0026f, .0012f, Paint.OldBrass), pin);
                band.Append(Shapes.Box(.0102f, .0102f, .0028f, .0012f, Paint.Of(.061f, .049f, .052f, .24f, .24f)),
                    pin * Xform.Move(0, 0, -.0015f));
                band.Append(Shapes.Box(.0045f, .0045f, .001f, .0004f, Paint.Gold), pin * Xform.Move(0, 0, -.0031f));
            }
            return band;
        }

        /// <summary>양복 윗도리의 깃 한쪽: 목에서 내려오다 벌어져 뾰족하게 꺾이고 단추로 모인다.</summary>
        static MeshData Lapel(Func<Vec3f, float> sdf, float neckX, float neckY, float peakX, float peakY, float endY, Paint cloth, float lift = 0.007f)
        {
            return Panel(sdf, 4, 12, (u, v) =>
            {
                float y = V3.Mix(endY, neckY, v), inner = V3.Mix(0.004f, neckX, (float)Math.Pow(v, 1.25f));
                float k = (peakY - endY) / (neckY - endY);
                float outer = v < k ? V3.Mix(0.010f, peakX, (float)Math.Pow(v / k, 0.8f)) : V3.Mix(peakX * 0.80f, neckX + 0.022f, V3.Step(k, 1f, v));
                return new Vec2f(V3.Mix(inner, outer, u), y + (v >= k - 0.09f && v <= k ? u * 0.012f : 0f));
            }, lift, (u, v) => cloth.Shade(u > 0.8f ? 1.25f : 1f));
        }

        // ───── 고리대금업자 ─────

        /// <summary>
        /// 넓은 어깨와 줄무늬 정장, 깃의 카네이션과 회중시계 줄. 모자 아래로 오른쪽 눈썹을 가른 흉터가 보인다.
        /// </summary>
        static MeshData Moneylender()
        {
            Paint suit = Paint.Fuzzy(.097f, .102f, .131f), chalk = Paint.Fuzzy(.326f, .32f, .325f);
            Func<Vec3f, float> body = p =>
            {
                var q = V3.Of(Math.Abs(p.x), p.y, p.z);
                float d = Sculpt.Egg(q, V3.Of(0f, 0.075f, 0.000f), 0.245f, 0.250f, 0.170f);
                d = Sculpt.Blend(d, Shoulders(q, 0.225f, 0.262f, 0.092f), 0.060f);
                // 단추가 당기는 주름
                float pull = V3.Sin((p.y + Math.Abs(p.x) * 0.55f) * 95f) * V3.Step(0.16f, 0.03f, Math.Abs(p.x)) * V3.Step(0.20f, 0.05f, Math.Abs(p.y - 0.06f));
                return d + pull * 0.0022f + (Noise.At(p.x * 24f, p.y * 24f, p.z * 24f) - 0.5f) * 0.005f;
            };
            MeshData m = Sculpt.Mesh(body, V3.Of(-0.335f, -0.08f, -0.215f), V3.Of(0.335f, 0.375f, 0.078f), 0.0210f, (p, n) => suit.Shade(0.85f + 0.3f * Noise.At(p.x * 60f, p.y * 60f, p.z * 60f)));
            for (int i = 0; i < 8; i++)
            {
                float x = 0.030f + i * 0.0262f, top = 0.27f + Math.Min(0.05f, i * 0.008f);
                var stripe = new MeshData();
                Stripe(stripe, body, v => new Vec2f(x * (0.90f + 0.14f * v), V3.Mix(-0.09f, top, v)), 10, 0.0021f, chalk);
                Both(m, stripe);
            }

            // 셔츠 가슴과 넥타이, 넥타이의 보석 핀
            m.Append(Panel(body, 6, 6, (u, v) => new Vec2f((u - 0.5f) * V3.Mix(0.012f, 0.13f, v), V3.Mix(0.13f, 0.345f, v)), 0.004f, (u, v) => Paint.Fuzzy(0.62f, 0.60f, 0.56f)));
            m.Append(Panel(body, 4, 8, (u, v) => new Vec2f((u - 0.5f) * (0.026f + 0.026f * V3.Step(0.8f, 0.1f, v)), V3.Mix(0.10f, 0.335f, v)), 0.012f,
                (u, v) => Paint.Of(0.42f, 0.05f, 0.07f, 0f, 0.38f).Shade(Math.Abs(u - 0.5f) < 0.2f ? 1.2f : 0.8f)));
            Vec3f pin = Hit(body, 0f, 0.225f);
            m.Append(Shapes.Ball(0.0075f, 0.0075f, 0.006f, 10, Paint.Gold), Xform.Move(0f, 0.225f, pin.z - 0.015f));
            for (int i = 0; i < 2; i++) Button(m, body, 0.012f, 0.075f - i * 0.062f, 0.011f, Paint.Of(0.06f, 0.05f, 0.05f, 0f, 0.25f));

            Tailor(m, body);

            return m;
        }

        static MeshData LenderHead()
        {
            var m = new MeshData();
            var h = new Bust(Portrait.Don).Build();

            // 챙이 긴 펠트 페도라
            Paint felt = Paint.Fuzzy(.115f, .113f, .139f), silk = Paint.Of(.288f, .038f, .059f, 0f, .48f);
            var tilt = Xform.Move(0f, .045f, .004f) * Xform.RotX(-3f) * Xform.RotZ(-4.5f);
            Vec2f[] cut = Shapes.SmoothProfile(Shapes.Profile(0.080f, 0.004f, 0.136f, 0.000f, 0.153f, 0.004f, 0.152f, 0.008f, 0.136f, 0.006f, 0.091f, 0.012f, 0.0905f, 0.040f, 0.086f, 0.082f, 0.070f, 0.110f, 0.038f, 0.117f, 0f, 0.116f), 2, 0, 5);
            h.Append(Hat(cut, 76, 0.205f, 0.094f, p =>
            {
                float t = V3.Step(0.060f, 0.112f, p.y);
                p.y -= t * 0.021f * V3.Step(0.034f, 0.004f, Math.Abs(p.x)) + t * 0.010f * V3.Step(0.02f, 0.09f, p.z);
                p.x *= 1f - t * 0.16f * V3.Step(-0.01f, -0.08f, p.z);
                return p;
            }, (a, y) => felt.Shade(.86f + .28f * Noise.At(V3.Cos(a) * 5f, y * 60f, V3.Sin(a) * 5f))), tilt);
            h.Append(Ribbon(.091f, .013f, .041f, silk, true), tilt);

            // 시가: 잎이 감긴 몸통, 금띠, 재, 불
            Vec3f mouth = Mm(-19, -60, -82), end = Mm(-81, -74, -161), way = V3.Norm(V3.Sub(end, mouth));
            float len = V3.Dist(mouth, end);
            var cigar = Shapes.Lathe(Shapes.Profile(.0095f, 0f, .0120f, len * .29f,
                .0126f, len * .30f, .0128f, len * .32f, .0126f, len * .33f,
                .0126f, len * .40f, .0128f, len * .41f, .0127f, len * .43f,
                .0121f, len * .44f, .0124f, len * .76f, .0122f, len * .842f,
                .0127f, len * .858f, .0121f, len * .874f, .0123f, len * .913f,
                .0118f, len * .962f, .0113f, len * .985f, .0094f, len,
                .0068f, len * 1.009f, .0036f, len * 1.013f, 0f, len * 1.015f),
                36, Paint.Wood, 48f, (a, y) => 1 + V3.Step(.84f, 1f, y / len) *
                    (.05f * V3.Sin(7 * a) + .03f * V3.Sin(13 * a + y * 460)), (a, y) =>
            {
                if (y > len * .295f && y < len * .435f)
                    return y > len * .325f && y < len * .405f ? silk : Paint.Gold.Rough(.34f);
                if (y > len * .87f)
                {
                    float crack = Noise.At(V3.Sin(a) * 3.4f, V3.Cos(a) * 3.4f, y * 267f);
                    var ash = Paint.Of(.226f, .194f, .178f, 0, .85f).Shade(.72f + crack);
                    var coal = Paint.Of(.98f, .287f, .058f, 0, .69f).Glow(1.88f);
                    return Paint.Lerp(ash, coal, V3.Step(.42f, .76f, crack) * V3.Step(1.016f, .988f, y / len));
                }
                if (y > len * .85f) return Paint.Of(.97f, .265f, .04f, 0, .8f).Glow(2.6f);
                return Paint.Of(0.27f, 0.15f, 0.08f, 0f, 0.6f).Shade(0.8f + 0.35f * V3.Sin(a + y * 260f));
            });
            h.Append(cigar, Xform.Move(mouth) * Xform.YTo(way));
            m.Append(h, Xform.Move(0f, 0.502f, -0.035f) * Xform.RotY(-7f) * Xform.RotX(-5f) * Xform.Scale(1.123f));
            return m;
        }

        // ───── 맹인 감정사 ─────

        /// <summary>
        /// 마르고 꼿꼿한 노인. 높은 실크해트, 빳빳한 깃, 나비넥타이. 빛나는 것은 검고 둥근 안경알에 맺힌 등불이다.
        /// </summary>
        static MeshData Appraiser()
        {
            Paint tweed = Paint.Fuzzy(.087f, .138f, .137f), fleck = Paint.Fuzzy(.376f, .427f, .384f), linen = Paint.Fuzzy(0.78f, 0.76f, 0.70f);
            Func<Vec3f, float> body = p =>
            {
                var q = V3.Of(Math.Abs(p.x), p.y, p.z);
                float d = Sculpt.Egg(q, V3.Of(0f, 0.110f, 0.004f), 0.168f, 0.270f, 0.116f);
                d = Sculpt.Blend(d, Shoulders(q, 0.180f, 0.262f, 0.078f), 0.030f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(0f, 0.30f, 0.010f), V3.Of(0f, 0.42f, 0.000f), 0.052f, 0.040f), 0.030f);
                return d + (Noise.At(p.x * 26f, p.y * 14f, p.z * 26f) - 0.5f) * 0.006f;
            };
            MeshData m = Sculpt.Mesh(body, V3.Of(-0.285f, -0.10f, -0.215f), V3.Of(0.285f, 0.42f, 0.078f), BodyCell,
                (p, n) => Paint.Lerp(tweed, fleck, V3.Step(0.55f, 0.85f, Noise.At(p.x * 130f, p.y * 130f, p.z * 130f)) * 0.22f).Shade(0.85f + 0.2f * Noise.At(p.x * 30f, p.y * 30f, p.z * 30f)));

            // 셔츠 가슴, 조끼, 깃
            m.Append(Panel(body, 6, 6, (u, v) => new Vec2f((u - 0.5f) * V3.Mix(0.020f, 0.092f, v), V3.Mix(0.13f, 0.335f, v)), 0.004f, (u, v) => linen.Shade(Math.Abs(u - 0.5f) < 0.09f ? 0.8f : 1f)));
            Paint vest = Paint.Of(0.22f, 0.12f, 0.10f, 0f, 0.5f);
            Both(m, Panel(body, 3, 8, (u, v) => new Vec2f(V3.Mix(V3.Mix(0.001f, 0.040f, V3.Step(0.45f, 1f, v)), 0.055f, u), V3.Mix(-0.05f, 0.25f, v)), 0.006f, (u, v) => vest.Shade(u < 0.2f ? 1.5f : 1f)));
            Both(m, Lapel(body, 0.040f, 0.335f, 0.094f, 0.225f, 0.010f, tweed.Shade(1.25f), 0.010f));
            for (int i = 0; i < 4; i++) Button(m, body, 0f, 0.115f - i * 0.038f, 0.0065f, Paint.OldBrass, 0.008f);
            for (int i = 0; i < 4; i++) { var seam = new MeshData(); float x = 0.115f + i * 0.02f; Stripe(seam, body, v => new Vec2f(x + 0.02f * v, V3.Mix(-0.08f, 0.24f, v)), 10, 0.0022f, fleck.Shade(0.8f)); Both(m, seam); }
            // 회중시계 줄
            m.Append(Shapes.Tube(Shapes.Spline(new[] { Hang(body, -0.066f, 0.055f), Hang(body, -0.034f, 0.022f), Hang(body, 0f, 0.030f), Hang(body, 0.034f, 0.022f), Hang(body, 0.066f, 0.055f) }, 5), 0.0026f, 5, false, Paint.Gold));

            // 턱까지 올라온 빳빳한 깃과 앞으로 꺾인 두 날개
            m.Append(Shapes.Lathe(Shapes.Profile(0.056f, 0.335f, 0.052f, 0.400f, 0.0495f, 0.402f, 0.047f, 0.398f, 0.048f, 0.36f), 28, linen), Xform.Move(0f, 0f, 0.002f));
            var wing = Shapes.Sheet(2, 3, (u, v) => V3.Of(0.004f + 0.036f * u, 0.350f + 0.048f * v - u * 0.006f, -0.056f - 0.012f * (1f - v) + u * u * 0.018f), (u, v) => linen, 60f, true);
            Both(m, wing);

            // 나비넥타이
            Paint silk = Paint.Of(.051f, .104f, .098f, .06f, .41f);
            var bow = Sculpt.Mesh(p =>
            {
                var q = V3.Of(Math.Abs(p.x), p.y, p.z);
                float half = 0.008f + 0.42f * q.x - V3.Step(0.046f, 0.062f, q.x) * 0.006f;
                float d = Sculpt.Box(q, V3.Of(0.033f, 0f, 0f), 0.028f, half, 0.008f, 0.005f) + V3.Sin(q.y * 420f) * 0.0012f * V3.Step(0.045f, 0.012f, q.x);
                return Sculpt.Blend(d, Sculpt.Egg(q, V3.Zero, 0.0105f, 0.0130f, 0.0115f), 0.003f);
            }, V3.Of(-0.068f, -0.034f, -0.016f), V3.Of(0.068f, 0.034f, 0.016f), 0.0058f, (p, n) => silk.Shade(0.8f + 0.5f * V3.Step(0.01f, 0.05f, Math.Abs(p.x))));
            m.Append(bow, Xform.Move(0f, 0.340f, -0.078f) * Xform.RotX(8f));
            ListenerCoat(m);

            return m;
        }

        static MeshData ListenerHead()
        {
            var m = new MeshData();
            var h = new Bust(Portrait.Listener).Build();
            Listener(h);

            // 실크해트
            Paint plush = Paint.Of(0.13f, 0.125f, 0.15f, 0f, 0.95f), band = Paint.Of(0.38f, 0.07f, 0.09f, 0f, 0.32f);
            Vec2f[] cut = Shapes.SmoothProfile(Shapes.Profile(0.066f, 0.002f, 0.104f, 0.000f, 0.117f, 0.006f, 0.115f, 0.010f, 0.100f, 0.006f, 0.0725f, 0.010f, 0.0700f, 0.060f, 0.0735f, 0.105f, 0.0800f, 0.146f, 0.0770f, 0.150f, 0f, 0.151f), 2, 0, 5, 8, 9);
            var tilt = Xform.Move(0f, .052f, .004f) * Xform.RotX(-3f) * Xform.RotZ(2f);
            h.Append(Hat(cut, 68, .55f, .076f, null,
                (a, y) => plush.Shade(.8f + .5f * V3.Step(.3f, .9f, V3.Sin(a * 2f + .6f)))), tilt);
            h.Append(Ribbon(.0725f, .011f, .034f, band.Rough(.5f), false), tilt);
            m.Append(h, Xform.Move(0f, 0.514f, -0.026f) * Xform.RotY(-11f) * Xform.RotX(-3.5f) * Xform.RotZ(-4f) * Xform.Scale(1.065f));
            return m;
        }

        /// <summary>몸에서 조금 뜬 자리 (늘어진 줄).</summary>
        static Vec3f Hang(Func<Vec3f, float> sdf, float x, float y)
        {
            Vec3f p = Hit(sdf, x, y);
            return V3.Mad(p, Slope(sdf, p), 0.011f);
        }

        // ───── 밀수선장 ─────

        /// <summary>
        /// 떡 벌어진 어깨에 금빛 견장, 놋쇠 닻을 단 흰 모자, 가슴까지 내려온 수염. 빛나는 것은 파이프의 불이다.
        /// </summary>
        static MeshData Captain()
        {
            Paint navy = Paint.Fuzzy(0.135f, 0.165f, 0.235f), brass = Paint.Brass;
            Func<Vec3f, float> body = p =>
            {
                var q = V3.Of(Math.Abs(p.x), p.y, p.z);
                float d = Sculpt.Egg(q, V3.Of(0f, 0.110f, 0.000f), 0.205f, 0.270f, 0.148f);
                d = Sculpt.Blend(d, Shoulders(q, 0.225f, 0.268f, 0.080f), 0.045f);
                return d + (Noise.At(p.x * 20f, p.y * 14f, p.z * 20f) - 0.5f) * 0.007f;
            };
            MeshData m = Sculpt.Mesh(body, V3.Of(-0.325f, -0.08f, -0.215f), V3.Of(0.325f, 0.385f, 0.078f), 0.0210f, (p, n) => navy.Shade(0.8f + 0.4f * Noise.At(p.x * 70f, p.y * 70f, p.z * 70f)));

            // 두 줄 단추의 외투: 넓은 깃, 앞섶의 끝, 단추
            Both(m, Lapel(body, 0.050f, 0.345f, 0.112f, 0.258f, 0.060f, navy.Shade(1.18f), 0.010f));
            var hem = new MeshData();
            Stripe(hem, body, v => new Vec2f(0.095f - 0.01f * v, V3.Mix(-0.09f, 0.16f, v)), 10, 0.005f, navy.Shade(0.4f));
            m.Append(hem);
            for (int i = 0; i < 3; i++) { Button(m, body, 0.066f, 0.150f - i * 0.058f, 0.0125f, brass, 0.004f); Button(m, body, -0.066f, 0.150f - i * 0.058f, 0.0125f, brass, 0.004f); }

            // 견장: 끈과 타원 판, 가장자리를 따라 늘어진 술
            var ep = new MeshData();
            Paint gold = Paint.Of(0.88f, 0.64f, 0.28f, 1f, 0.40f);
            ep.Append(Shapes.Lathe(Shapes.Profile(0f, -0.006f, 0.052f, -0.006f, 0.056f, 0f, 0.052f, 0.006f, 0.044f, 0.004f, 0.040f, 0.009f, 0f, 0.011f), 18, gold), Xform.Scale(1f, 1f, 1.16f));
            ep.Append(Shapes.Box(0.085f, 0.011f, 0.062f, 0.004f, navy.Shade(1.6f), 1), Xform.Move(-0.060f, 0.004f, 0f) * Xform.RotZ(-7f));
            ep.Append(Shapes.Box(0.087f, 0.012f, 0.009f, 0.003f, gold, 1), Xform.Move(-0.060f, 0.006f, -0.028f) * Xform.RotZ(-7f));
            ep.Append(Shapes.Torus(0.047f, 0.0060f, 18, 5, gold), Xform.Move(0f, 0.004f, 0f) * Xform.Scale(1f, 1f, 1.16f));
            for (int i = 0; i < 27; i++)
            {
                float a = V3.Mix(-128f, 128f, i / 26f) * V3.Deg;
                Vec3f o = V3.Of(V3.Cos(a), 0f, V3.Sin(a) * 1.16f);
                Strand(ep, V3.Mad(V3.Of(0f, 0.000f, 0f), o, 0.050f), V3.Add(V3.Mul(o, 0.34f), V3.Of(0f, -1f, 0f)), 0.044f, 0.0050f, 0.0056f, gold, gold.Shade(0.8f), 4);
            }
            Both(m, new MeshData().Append(ep, Xform.Move(0.236f, 0.335f, -0.026f) * Xform.RotZ(-7f) * Xform.RotX(6f)));

            // 머리와 수염
            return m;
        }

        static MeshData CaptainHead()
        {
            var m = new MeshData();
            Paint gold = Paint.Of(.88f, .64f, .28f, 1f, .40f), brass = Paint.Brass;
            var h = new Bust(Portrait.Skipper).Build();
            Paint wool = Paint.Fuzzy(.118f, .102f, .089f), frost = Paint.Fuzzy(.393f, .352f, .30f);
            Func<Vec3f, float> beard = p =>
            {
                var q = V3.Of(Math.Abs(p.x), p.y, p.z);
                float d = Sculpt.Egg(q, V3.Of(0f, -0.108f, -0.052f), 0.074f, 0.068f, 0.044f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(0f, -0.13f, -0.062f), V3.Of(0f, -0.205f, -0.085f), 0.050f, 0.012f), 0.035f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(0.077f, 0.005f, -0.012f), V3.Of(0.060f, -0.085f, -0.036f), 0.013f, 0.030f), 0.02f);
                d = Sculpt.Carve(d, Sculpt.Egg(q, V3.Of(0f, -0.055f, -0.098f), 0.024f, 0.009f, 0.020f), 0.006f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(0.006f, -0.040f, -0.096f), V3.Of(0.056f, -0.066f, -0.074f), 0.0125f, 0.0060f), 0.006f);
                // 결: 아래로 모이는 가닥
                float flow = q.x / (0.35f + 2.2f * Math.Max(0.02f, p.y + 0.24f));
                return d + V3.Sin(flow * 300f + 2.5f * V3.Sin(p.y * 60f)) * 0.0026f + V3.Sin(p.z * 210f + p.y * 60f) * 0.0014f;
            };
            h.Append(Sculpt.Mesh(beard, V3.Of(-0.098f, -0.222f, -0.128f), V3.Of(0.098f, 0.022f, 0.012f), 0.0110f, (p, n) => Paint.Lerp(wool, frost, V3.Step(0.35f, 0.8f, Noise.At(p.x * 110f, p.y * 22f, p.z * 60f)) * 0.8f + V3.Step(-0.15f, -0.20f, p.y) * 0.3f)));
            Skipper(h);

            // 모자: 검은 띠, 부푼 흰 윗판, 번들거리는 챙, 금 끈과 닻
            Paint white = Paint.Fuzzy(0.72f, 0.70f, 0.64f), cloth = Paint.Fuzzy(0.10f, 0.11f, 0.15f);
            Vec2f[] cut = Shapes.SmoothProfile(Shapes.Profile(0.080f, 0f, 0.0835f, 0.003f, 0.0850f, 0.036f, 0.092f, 0.040f, 0.122f, 0.066f, 0.124f, 0.074f, 0.112f, 0.083f, 0.060f, 0.088f, 0f, 0.086f), 2, 2, 5);
            MeshData cap = Shapes.Lathe(cut, 60, white, 46f, (a, y) => y > 0.045f ? 1f + 0.018f * V3.Sin(a * 9f) * V3.Step(0.045f, 0.062f, y) : 1f, (a, y) => y < 0.0365f ? cloth : white.Shade(0.85f + 0.14f * V3.Sin(a * 9f)));
            // 앞이 들리고 뒤가 처진 윗판
            cap.Warp(p => V3.Of(p.x, p.y + V3.Step(0.038f, 0.07f, p.y) * (-p.z * 0.24f), p.z * 1.08f)).Smooth(40f);
            cap.Append(Shapes.Torus(0.0850f, 0.0032f, 48, 8, gold), Xform.Move(0f, 0.036f, 0f) * Xform.Scale(1f, 1f, 1.08f));
            cap.Append(Shapes.Sheet(32, 4, (u, v) =>
            {
                float a = V3.Mix(-76f, 76f, u) * V3.Deg, r = 0.083f + 0.046f * (1f - v) * (float)Math.Sqrt(Math.Max(0f, V3.Cos(a * 1.15f)));
                return V3.Of(V3.Sin(a) * r, 0.006f - 0.022f * (1f - v) * V3.Cos(a), -V3.Cos(a) * r * 1.08f);
            }, (u, v) => Paint.Of(.042f, .044f, .062f, 0f, .29f), 60f, true));
            var braid = new Vec3f[13];
            for (int i = 0; i < 13; i++) { float a = V3.Mix(-74f, 74f, i / 12f) * V3.Deg; braid[i] = V3.Of(V3.Sin(a) * 0.088f, 0.010f, -V3.Cos(a) * 0.088f * 1.08f); }
            cap.Append(Shapes.Tube(braid, k => 0.0036f + 0.0008f * V3.Sin(k * 120f), 6, false, gold));
            // 휘장: 닻과 둘레의 잎
            Xform badge = Xform.Move(0f, 0.043f, -0.108f) * Xform.RotX(-14f);
            var face = badge * Xform.RotX(-90f) * Xform.Scale(1f, 1f, 1.22f);
            cap.Append(Shapes.Lathe(Shapes.Profile(.021f, -.004f, .021f, .001f, .018f, .003f, .0165f, .001f, 0f, .001f), 36, brass), face);
            cap.Append(Shapes.Lathe(Shapes.Profile(.0165f, .001f, .016f, .0017f, 0, .0017f), 32,
                Paint.Of(.056f, .104f, .138f, .18f, .36f)), face);
            cap.Append(Shapes.Torus(.0036f, .0011f, 16, 6, gold), badge *
                Xform.Move(0f, .014f, -.004f) * Xform.RotX(90f));
            cap.Append(Shapes.Rod(V3.Of(0f, -0.013f, 0f), V3.Of(0f, 0.013f, 0f), 0.0024f, 8, Paint.Gold), badge * Xform.Move(0f, 0f, -0.0036f));
            cap.Append(Shapes.Rod(V3.Of(-0.007f, 0.007f, 0f), V3.Of(0.007f, 0.007f, 0f), 0.0018f, 8, Paint.Gold), badge * Xform.Move(0f, 0f, -0.0036f));
            cap.Append(Shapes.Tube(new[] { V3.Of(-0.012f, -0.004f, 0f), V3.Of(-0.008f, -0.011f, 0f), V3.Of(0f, -0.014f, 0f), V3.Of(0.008f, -0.011f, 0f), V3.Of(0.012f, -0.004f, 0f) }, 0.0022f, 6, false, Paint.Gold), badge * Xform.Move(0f, 0f, -0.0036f));
            h.Append(cap, Xform.Move(0f, 0.044f, 0.004f) * Xform.RotX(3f) * Xform.RotZ(-7f));

            // 파이프: 휜 물부리, 옹이진 대통, 부풀어 오른 불
            Paint briar = Paint.Of(0.34f, 0.15f, 0.07f, 0f, 0.28f);
            Vec3f[] stem = Shapes.Spline(new[] { V3.Of(-0.014f, -0.055f, -0.084f), V3.Of(-0.036f, -0.060f, -0.122f), V3.Of(-0.058f, -0.076f, -0.150f), V3.Of(-0.072f, -0.084f, -0.166f) }, 4);
            h.Append(Shapes.Tube(stem, k => 0.0046f + 0.0040f * k, 8, false, Paint.Black, 1f, null, true, 50f, (k, a) => k > 0.42f && k < 0.52f ? Paint.Gold : (k < 0.5f ? Paint.Of(0.04f, 0.035f, 0.035f, 0f, 0.2f) : briar)));
            var bowl = Shapes.Lathe(Shapes.SmoothProfile(Shapes.Profile(0f, -0.018f, 0.014f, -0.013f, 0.0205f, 0.002f, 0.0195f, 0.020f, 0.0180f, 0.026f, 0.0145f, 0.0265f, 0.0135f, 0.023f), 2, 4, 5), 14, briar, 40f, null, (a, y) => briar.Shade(y > 0.018f ? 0.45f : 0.85f + 0.3f * V3.Sin(a * 3f + y * 200f)));
            bowl.Append(Shapes.Ball(0.0140f, 0.0080f, 0.0140f, 10, Paint.Of(1f, 0.36f, 0.07f, 0f, 0.9f).Glow(8f)), Xform.Move(0f, 0.0245f, 0f));
            h.Append(bowl, Xform.Move(-0.077f, -0.078f, -0.174f) * Xform.RotZ(6f));
            m.Append(h, Xform.Move(0f, 0.505f, -0.030f) * Xform.RotY(-11f) * Xform.RotX(-2f) * Xform.Scale(1.06f));
            return m;
        }

        // ───── 광신도 ─────

        /// <summary>
        /// 진홍색 두건의 가시와 겹판 청동 가면. 깊은 눈구멍에 불씨가 보인다. 목에는 밧줄과 염주.
        /// </summary>
        static MeshData Zealot()
        {
            Paint sack = Paint.Fuzzy(.236f, .067f, .071f), void_ = Paint.Of(0.004f, 0.003f, 0.004f, 0f, 0.88f).Cavity(0f);
            Func<Vec3f, float> hood = p =>
            {
                var q = V3.Of(Math.Abs(p.x), p.y, p.z);
                float d = Sculpt.Egg(q, V3.Of(0f, 0.505f, 0.000f), 0.098f, 0.130f, 0.110f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(0f, 0.600f, 0.000f), V3.Of(0f, 0.652f, 0.062f), 0.078f, 0.036f), 0.060f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(0f, 0.41f, 0.012f), V3.Of(0f, 0.33f, 0.012f), 0.088f, 0.112f), 0.050f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(0.030f, 0.335f, 0.008f), V3.Of(0.185f, 0.235f, -0.010f), 0.090f, 0.086f), 0.050f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(.166f, .238f, -.049f), V3.Of(.163f, .182f, -.085f), .096f, .103f), .044f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(.149f, .021f, -.059f), V3.Of(.164f, .212f, -.064f), .089f, .097f), .040f);
                d = Sculpt.Blend(d, Sculpt.Egg(q, V3.Of(0f, 0.060f, 0.000f), 0.185f, 0.300f, 0.135f), 0.050f);
                // 앞으로 나온 두건의 테
                float a = V3.Clamp((p.y - 0.500f) / 0.110f, -1.2f, 1.2f), ex = q.x / (0.073f * (1f - 0.24f * a)), ey = (p.y - 0.500f) / 0.112f, ez = p.z + 0.092f + 0.020f * a;
                float ring = ((float)Math.Sqrt(ex * ex + ey * ey) - 1f) * 0.086f;
                d = Sculpt.Blend(d, (float)Math.Sqrt(ring * ring + ez * ez) - 0.0140f, 0.024f);
                // 주름: 어깨에서 아래로 흐르고 두건에서는 뒤로 감긴다
                d += Fold(p) * 0.0130f * (0.4f + 0.6f * V3.Step(0.03f, 0.10f, q.x));
                d += V3.Sin(p.y * 105f - q.x * 60f + p.z * 60f) * 0.0030f * V3.Step(0.33f, 0.40f, p.y) * V3.Step(0.66f, 0.56f, p.y) * V3.Step(-0.10f, -0.02f, p.z);
                return Sculpt.Carve(d, Sculpt.Egg(q, V3.Of(0f, 0.500f, -0.100f), 0.0625f * (1f - 0.24f * a), 0.101f, 0.094f), 0.008f);
            };
            Func<Vec3f, bool> inside = p =>
            {
                float y = (p.y - 0.500f) / 0.103f, x = p.x / (0.0640f * (1f - 0.26f * y));
                return x * x + y * y < 1f && p.z > -0.098f && p.z < 0.02f;
            };
            // 두건은 곱게, 어깨 밑은 성기게 뜬다: 같은 면이라 겹쳐도 이음매가 없다
            Func<Vec3f, Vec3f, Paint> cloth = (p, n) => inside(p) ? void_ : sack.Shade((0.78f + 0.4f * Noise.At(p.x * 85f, p.y * 40f, p.z * 85f)) * (1f + 0.38f * Fold(p)));
            MeshData m = Sculpt.Mesh(hood, V3.Of(-0.300f, -0.10f, -0.225f), V3.Of(0.300f, 0.372f, 0.078f), 0.0190f, cloth);
            m.Append(Sculpt.Mesh(hood, V3.Of(-0.140f, 0.335f, -0.135f), V3.Of(0.140f, 0.720f, 0.070f), 0.0082f, cloth));

            // 두건 안쪽을 한 번 더 막는 어둠과 눈
            MeshData dark = Shapes.Ball(0.068f, 0.106f, 0.048f, 24, void_);
            dark.Warp(p => V3.Of(p.x * (1f - 2.2f * p.y), p.y, p.z - 0.18f * p.y));
            m.Append(dark, Xform.Move(0f, 0.500f, -0.036f));

            // 두건 테의 성긴 바느질
            Paint thread = Paint.Fuzzy(0.70f, 0.58f, 0.40f);
            for (int i = 0; i < 26; i++)
            {
                float a = V3.Mix(-215f, 35f, (i + 0.5f) / 26f) * V3.Deg, x = V3.Cos(a + V3.Pi) * 0.086f, y = 0.503f - V3.Sin(a + V3.Pi) * 0.118f;
                if (i % 2 == 1) continue;
                Vec3f p = Hit(hood, x, y), t = V3.Of(-V3.Sin(a) * 0.8f, V3.Cos(a), 0f);
                Strand(m, V3.Mad(V3.Of(p.x, p.y, p.z - 0.001f), t, -0.007f), t, 0.014f, 0.0020f, 0.0014f, thread, thread, 4);
            }

            // 밧줄: 두 가닥이 꼬여 목을 돌아 가슴에서 매듭지고 두 끝이 늘어진다
            Paint hemp = Paint.Fuzzy(0.62f, 0.50f, 0.33f);
            var loop = new List<Vec3f>();
            for (int i = 0; i <= 12; i++)
            {
                float a = V3.Mix(12f, 168f, i / 12f) * V3.Deg, k = V3.Sin(a);
                loop.Add(Out(hood, V3.Cos(a) * 0.142f, 0.355f - 0.135f * k * k, 0.007f));
            }
            Rope(m, Shapes.Spline(loop.ToArray(), 4), 0.0085f, hemp);
            Vec3f knot = Out(hood, 0f, 0.212f, 0.012f);
            m.Append(Shapes.Torus(0.013f, 0.0085f, 14, 7, hemp.Shade(0.9f)), Xform.Move(knot) * Xform.RotX(-70f) * Xform.RotZ(20f));
            m.Append(Shapes.Ball(0.015f, 0.013f, 0.013f, 12, hemp.Shade(0.8f)), Xform.Move(knot));
            for (int s = -1; s <= 1; s += 2)
            {
                var tail = new Vec3f[5];
                for (int i = 0; i < 5; i++) tail[i] = Out(hood, s * (0.006f + 0.006f * i), 0.202f - i * (s < 0 ? 0.040f : 0.030f), 0.008f);
                Rope(m, Shapes.Spline(tail, 3), 0.0075f, hemp);
                for (int i = 0; i < 9; i++) Strand(m, tail[4], V3.Of((i - 4f) * 0.12f, -1f, -0.3f + 0.12f * (i % 3)), 0.026f, 0.0028f, 0.0010f, hemp, hemp.Shade(1.2f));
            }

            // 염주와 저울 모양의 패
            Paint bead = Paint.Of(0.26f, 0.09f, 0.06f, 0f, 0.22f);
            for (int i = 0; i <= 26; i++)
            {
                float a = V3.Mix(14f, 166f, i / 26f) * V3.Deg, k = V3.Sin(a);
                m.Append(Shapes.Ball(0.0088f, 0.0088f, 0.0088f, 6, i % 6 == 1 ? Paint.OldBrass : bead), Xform.Move(Out(hood, V3.Cos(a) * 0.128f, 0.335f - 0.245f * k * k, 0.006f)));
            }
            Vec3f hang = Out(hood, 0f, 0.070f, 0.010f);
            m.Append(Shapes.Torus(0.024f, 0.0034f, 24, 6, Paint.Brass), Xform.Move(hang.x, hang.y - 0.010f, hang.z) * Xform.RotX(-90f));
            m.Append(Shapes.Rod(V3.Of(0f, -0.034f, 0f), V3.Of(0f, 0.024f, 0f), 0.0032f, 8, Paint.Brass), Xform.Move(hang.x, hang.y - 0.010f, hang.z));
            m.Append(Shapes.Rod(V3.Of(-0.024f, 0.004f, 0f), V3.Of(0.024f, -0.004f, 0f), 0.0032f, 8, Paint.Brass), Xform.Move(hang.x, hang.y - 0.010f, hang.z));
            return m;
        }

        /// <summary>자루옷의 주름 (−1 골 ~ 1 마루). 어깨 위에서는 사라진다.</summary>
        static float Fold(Vec3f p)
        {
            float turn = (float)Math.Atan2(p.x, -p.z + 0.05f);
            return V3.Sin(turn * 9f + 1.6f * V3.Sin(p.y * 14f + p.x * 6f)) * V3.Step(0.38f, 0.26f, p.y);
        }

        static Vec3f Out(Func<Vec3f, float> sdf, float x, float y, float lift)
        {
            Vec3f p = Hit(sdf, x, y);
            return V3.Mad(p, Slope(sdf, p), lift);
        }

        /// <summary>두 가닥을 꼰 밧줄.</summary>
        static void Rope(MeshData m, Vec3f[] path, float r, Paint c)
        {
            for (int s = 0; s < 2; s++)
            {
                var line = new Vec3f[path.Length];
                for (int i = 0; i < path.Length; i++)
                {
                    Vec3f t = V3.Norm(V3.Sub(path[Math.Min(path.Length - 1, i + 1)], path[Math.Max(0, i - 1)])), a = V3.Norm(V3.Cross(t, V3.Of(0f, 0f, 1f))), b = V3.Cross(t, a);
                    float w = i * 1.15f + s * V3.Pi;
                    line[i] = V3.Add(path[i], V3.Add(V3.Mul(a, V3.Cos(w) * r * 0.5f), V3.Mul(b, V3.Sin(w) * r * 0.5f)));
                }
                Paint p = s == 0 ? c : c.Shade(0.72f);
                m.Append(Shapes.Tube(line, r * 0.62f, 5, false, p));
            }
        }

        // ───── 악마 ─────

        /// <summary>
        /// 검붉은 정장, 관자놀이 뒤로 말린 뿔과 청동 고리, 세로 동공과 삐죽한 송곳니.
        /// </summary>
        static MeshData Devil()
        {
            Paint suit = Paint.Fuzzy(0.120f, 0.105f, 0.125f), satin = Paint.Of(0.075f, 0.055f, 0.070f, 0f, 0.22f), lining = Paint.Of(0.27f, 0.012f, 0.020f, 0.80f, 0.88f);
            Func<Vec3f, float> body = p =>
            {
                var q = V3.Of(Math.Abs(p.x), p.y, p.z);
                float d = Sculpt.Egg(q, V3.Of(0f, 0.120f, 0.000f), 0.178f, 0.260f, 0.122f);
                // 솜을 넣어 끝이 들린 어깨
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(0.050f, 0.302f, 0.010f), V3.Of(0.215f, 0.306f, 0.000f), 0.056f, 0.044f), 0.030f);
                d = Sculpt.Blend(d, Shoulders(q, .189f, .263f, .073f), .043f);
                d = Sculpt.Blend(d, Sculpt.Limb(q, V3.Of(0f, 0.31f, 0.010f), V3.Of(0f, 0.43f, -0.004f), 0.050f, 0.042f), 0.030f);
                return d + (Noise.At(p.x * 22f, p.y * 12f, p.z * 22f) - 0.5f) * 0.005f;
            };
            MeshData m = Sculpt.Mesh(body, V3.Of(-0.290f, -0.10f, -0.215f), V3.Of(0.290f, 0.43f, 0.078f), BodyCell, (p, n) => suit.Shade(0.85f + 0.3f * Noise.At(p.x * 60f, p.y * 60f, p.z * 60f)));

            // 핏빛 셔츠, 검은 넥타이와 루비, 새틴 깃
            m.Append(Panel(body, 6, 7, (u, v) => new Vec2f((u - 0.5f) * V3.Mix(0.010f, 0.105f, v), V3.Mix(0.060f, 0.350f, v)), 0.004f, (u, v) => Paint.Of(0.36f, 0.025f, 0.035f, 0f, 0.6f)));
            m.Append(Panel(body, 4, 8, (u, v) => new Vec2f((u - 0.5f) * (0.018f + 0.018f * V3.Step(0.85f, 0.1f, v)), V3.Mix(0.050f, 0.345f, v)), 0.011f, (u, v) => satin.Shade(Math.Abs(u - 0.5f) < 0.2f ? 1.6f : 1f)));
            Vec3f gem = Hit(body, 0f, 0.235f);
            m.Append(Shapes.Ball(0.0085f, 0.0105f, 0.006f, 8, Paint.Of(0.95f, 0.05f, 0.08f, -0.6f, 0.08f).Glow(0.5f)), Xform.Move(0f, 0.235f, gem.z - 0.014f));
            m.Append(Shapes.Torus(0.0098f, 0.0018f, 16, 5, Paint.Gold), Xform.Move(0f, 0.235f, gem.z - 0.0125f) * Xform.RotX(-90f) * Xform.Scale(1f, 1f, 1.2f));
            Both(m, Lapel(body, 0.045f, 0.345f, 0.098f, 0.262f, 0.020f, satin.Shade(1.7f).Rough(0.52f), 0.009f));
            Button(m, body, 0f, 0.000f, 0.0095f, Paint.Gold, 0.006f);
            Button(m, body, 0f, -0.048f, 0.0095f, Paint.Gold, 0.006f);
            // 주머니의 손수건 세 귀
            for (int i = 0; i < 3; i++) Strand(m, Out(body, 0.098f + i * 0.012f, 0.150f, 0.001f), V3.Of(-0.25f + i * 0.25f, 1f, -0.25f), 0.030f, 0.0095f, 0.0008f, lining, lining.Shade(1.5f), 4);

            // 치솟은 깃: 앞은 턱 옆에서 벌어지고 뒤는 정수리까지 간다. 안감이 붉다
            Func<float, float, float, Vec3f> stand = (u, v, off) =>
            {
                float a = V3.Mix(-142f, 142f, u) * V3.Deg, side = Math.Abs(u - 0.5f) * 2f;
                float flare = 0.062f + off + v * (0.070f + 0.030f * V3.Sin(V3.Pi * side)) + v * v * 0.020f;
                float top = 0.222f - 0.075f * V3.Step(0.55f, 1f, side) + 0.035f * V3.Step(0.35f, 0.62f, side) * V3.Step(0.95f, 0.66f, side);
                return V3.Of(V3.Sin(a) * flare * 1.10f, 0.330f + v * top, V3.Cos(a) * flare * 0.88f + 0.006f);
            };
            m.Append(Shapes.Sheet(26, 5, (u, v) => stand(u, v, 0f), (u, v) => lining.Shade(0.55f + 0.75f * v).Glow(0.05f * v), 70f));
            m.Append(Shapes.Sheet(26, 5, (u, v) => stand(1f - u, v, 0.005f), (u, v) => suit.Shade(1.1f), 70f));
            var lip = new Vec3f[31];
            for (int i = 0; i < 31; i++) lip[i] = stand(i / 30f, 1f, 0.0025f);
            m.Append(Shapes.Tube(lip, 0.0042f, 6, false, Paint.Of(0.40f, 0.30f, 0.33f, 0f, 1f)));

            return m;
        }

        static MeshData DevilHead()
        {
            var m = new MeshData();
            var h = new Bust(Portrait.Fiend).Build();
            m.Append(h, Xform.Move(0f, 0.492f, -0.018f) * Xform.RotY(-10f) * Xform.RotX(-7f));
            return m;
        }
    }
}
