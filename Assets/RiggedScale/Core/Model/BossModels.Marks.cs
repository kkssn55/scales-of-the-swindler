using System;

namespace RiggedScale.Core
{
    public static partial class BossModels
    {
        sealed partial class Bust
        {
            void Seam(Func<float, Vec3f> along, Paint paint, float radius, int count = 11, int sides = 5)
            {
                var path = new Vec3f[count];
                for (int i = 0; i < count; i++) path[i] = along(i / (float)(count - 1));
                m.Append(Shapes.Tube(path, t => .001f * radius * (.14f + .86f * V3.Sin(V3.Pi * t)), sides, false, paint));
            }

            void Lips()
            {
                float span = don ? 33 : 30;
                Paint plum = Paint.Lerp(skin, Paint.Of(.32f, .112f, .090f, 0, .52f), .66f);
                for (int i = 0; i <= 1; ++i)
                {
                    bool upper = i == 1;
                    m.Append(Shapes.Sheet(32, 6, (u, v) =>
                    {
                        float k = u * 2 - 1, x = k * span;
                        float fold = 1f - k * k;
                        float t = upper ? v : 1 - v;
                        float rise = upper ? 5.9f + .86f * Bulge(Math.Abs(x) - 6f, 5f) : -8.1f;
                        float y = Mouth(x) + (rise * t + (upper ? .75f : -.75f)) * fold;
                        return Skin(x, y, .25f + fold * (1.5f + (upper ? 2.4f : 4.1f) * V3.Sin(t * 3.04f)) - .93f * t);
                    }, (u, v) =>
                    {
                        float t = upper ? v : 1 - v;
                        return Paint.Lerp(shadow, plum.Shade(upper ? .86f : 1.03f), V3.Step(0, .40f, t));
                    }, 94));
                }
                Seam(t => { float x = (2f * t - 1) * (span + 3); return Skin(x, Mouth(x), 1.13f); }, shadow, 1.46f, 30);
                Seam(t => Skin(34 * t - 17, -69 - 2f * V3.Sin(V3.Pi * t), .38f), shadow.Shade(1.33f), .94f);
            }

            void HumanDetails(int s)
            {
                Paint crease = Paint.Lerp(skin, shadow, .66f);
                float tip = old ? -34 : -27;
                Seam(t => Skin(s * (6 + 9 * t), tip - 7.5f + 1.7f * V3.Sin(3.14f * t), .51f), shadow, 1.61f, 9);
                Seam(t => Skin(s * (17 + 4 * V3.Sin(t * 3.05f)), tip + 3 - 11 * t, .48f), crease, .62f);
                Seam(t => Skin(s * (19 + 16 * t + 1.6f * V3.Sin(t * 3.14f)), tip - 5 - 35 * t, .25f), crease, .82f, 18);
                Seam(t => Skin(s * (35 + 3 * t), -60 + s * 3 - 16 * t, .27f), crease, .64f);
                Seam(t => Skin(s * (4 + 3 * t * t), 15 + 24 * t, .49f), crease, .68f);
                // Three unequal arcs under the socket, tapering into the temple.
                for (int i = 0; i < 3; i++)
                    Seam(t => Skin(s * (16 + i * 8 + (33 - i * 4) * t), -4 - i * 3 + 2 * i * t -
                        (9 - i) * V3.Sin(t * V3.Pi), .34f), crease.Shade(1.10f + i * .11f), .74f - .09f * i);
                for (int i = 0; i < 2; i++)
                    Seam(t => Skin(s * (48 + t * 12), 2 - i * 3 + (2 - 5 * i) * t, .30f), crease, .48f, 7);
                for (int i = 0; i < 2; i++)
                    Seam(t => Skin(s * (4 + (45 - 6 * i) * t), 33 + i * 7 + 2.5f * V3.Sin(5f * t) - t * 2 + s, .25f), crease.Shade(1.28f), .52f);

                float BrowAt(float x) => Brow(x) + (s < 0 ? 1.4f : -.7f) - 3.6f * V3.Step(42, 60, x);
                // Split the right brow where the old knife cut crosses it.
                void Sweep(float from, float to)
                {
                    m.Append(Shapes.Sheet(16, 4, (u, v) =>
                    {
                        float x = V3.Mix(from, to, s > 0 ? u : 1 - u);
                        float tail = (1f - .9f * V3.Step(38, 62, x)) * (.48f + .52f * V3.Step(8, 14, x));
                        float y = BrowAt(x) + (v - .5f) * tail * (old ? 15 : 10) + 1f;
                        return Skin(x * s, y, .86f + 2.8f * V3.Sin(v * V3.Pi) * tail);
                    }, (u, v) => Paint.Lerp(hair, silver, v * .24f), 100));
                }
                if (don && s > 0) { Sweep(8, 31); Sweep(36, 60); }
                else Sweep(8, 60);
                var rng = new XorShift32((uint)(33 + s));
                for (int i = 0; i < 23; i++)
                {
                    float x = 8 + i * 1.97f, y = BrowAt(x);
                    if (don && s > 0 && x > 23 && x < 36) continue;
                    float rise = Math.Max(-5, 4 - .16f * (x - 10)) + (old ? 4 : 0);
                    float height = 1.7f + 2.8f * rng.NextFloat();
                    Paint tone = Paint.Lerp(hair, silver, (old ? .87f : .24f) * rng.NextFloat());
                    Seam(t => Skin(s * (x + t * 10), y + rise * t + height * V3.Sin(t * 2.5f), 2.9f), tone, old ? 1.48f : 1.09f, 5, 4);
                }
                if (don) Sideburn(s);
            }

            void Sideburn(int s)
            {
                float X(float y) => Width(y) - 10.2f + 4 * V3.Step(12, -24, y);
                m.Append(Shapes.Sheet(9, 15, (u, v) =>
                {
                    float k = s > 0 ? u : 1 - u;
                    float y = -31f + 90f * v + 4.6f * k;
                    return Skin(s * V3.Mix(X(y), Width(y), k), y, 1.45f);
                }, (u, v) => hair.Shade(1f + v * .26f), 100));
                for (int i = 0; i < 16; i++)
                {
                    float z = (i % 4 + 1) * .17f;
                    float from = 52f - i * 3.7f;
                    Seam(t => {
                        float y = from - 28f * t;
                        return Skin(s * V3.Mix(X(y), Width(y), z + .12f * t), y, 2.37f);
                    }, i % 3 == 0 ? silver : hair.Shade(1.69f), .85f, 7, 4);
                }
            }

            void Stubble()
            {
                // The dark base is painted on the skin. A few salt-and-pepper
                // hairs break up the contour of the jaw in the close shot.
                var dice = new XorShift32(937u);
                for (int s = -1; s <= 1; s += 2)
                {
                    float Centre(float x) => Mouth(x) + 7f - 11f * V3.Step(23f, 37f, x);
                    m.Append(Shapes.Sheet(20, 4, (u, v) =>
                    {
                        float k = s > 0 ? u : 1 - u;
                        float x = V3.Mix(1, 35, k);
                        float y = Centre(x) + (v - .5f) * (11 - 7 * V3.Step(.6f, 1, k));
                        return Skin(s * x, y, 3.8f + 1.6f * V3.Sin(v * V3.Pi));
                    }, (u, v) => hair.Shade(.80f + .59f * v), 87f));
                    for (int i = 0; i < 34; ++i)
                    {
                        float x = 1 + i * .86f, y = Centre(x) + 3.6f;
                        float strand = 5.4f + 3f * dice.NextFloat();
                        Seam(t => Skin(s * (x + 5f * t), y - t * strand, 5.5f - .92f * t),
                            Paint.Lerp(hair, silver, dice.NextFloat() * .54f), .65f, 5, 4);
                    }
                    for (int i = 0; i < 145; i++)
                    {
                        float y = -42 - 66 * dice.NextFloat(), x = dice.NextFloat() * Width(y) * .92f;
                        if (y > -73 && x < 38 || y > -60 && x < 51) continue;
                        Paint c = Paint.Lerp(hair, silver, dice.NextFloat() < .9f ? .20f : .55f)
                            .Rough(.78f).Cavity(.6f);
                        Strand(m, Skin(s * x, y, .32f), V3.Of(.14f * s, -.98f, -.16f),
                            .00146f + .00054f * dice.NextFloat(), .00042f, .00009f, c, c, 3);
                    }
                }
            }

            void KnifeScar()
            {
                Paint healed = Paint.Of(.738f, .418f, .314f, 0, .43f);
                Paint gouge = Paint.Of(.263f, .077f, .06f, 0, .69f);
                float CutX(float y) => 40f - .35f * y + 1.25f * V3.Sin(y * .17f);
                void Cut(float a, float b)
                {
                    for (int i = -1; i <= 1; i++)
                        Seam(t =>
                        {
                            float y = V3.Mix(a, b, t);
                            return Skin(CutX(y) + i * (1.04f + V3.Sin(t * 3.14f)), y, .90f);
                        }, i == 0 ? gouge : i > 0 ? healed : skin.Shade(.81f), i == 0 ? 1.4f : .97f, 21);
                }
                Cut(48, 8);
                Cut(-5, -56);
                foreach (float y in new[] { -18f, -27f, -34f })
                    Seam(t => Skin(CutX(y) + 10 * (t - .5f), y - 2.4f * t, 1.75f), healed.Shade(.85f), .66f, 7);
            }
        }
    }
}
