using System;

namespace RiggedScale.Core
{
    public static partial class BossModels
    {
        sealed partial class Bust
        {
            static readonly Paint Horn = Paint.Of(.094f, .064f, .061f, .24f, .48f);
            static readonly Paint Scale = Paint.Of(.176f, .046f, .036f, .17f, .46f);
            static readonly Paint Fire = Paint.Of(.96f, .152f, .036f, .03f, .68f).Glow(1.47f);

            // A ram's pair curls behind the temples, and forward again past the
            // ears. The bronze cuffs use the tangent of each horn at its base.
            void Crown()
            {
                var ram = new MeshData();
                const int turns = 19;
                Vec3f[] spiral = Shapes.Spline(new[] { Mm(40, 53, -27), Mm(67, 93, -40), Mm(103, 131, -24),
                    Mm(142, 117, 19), Mm(160, 61, 46), Mm(155, 18, 37), Mm(132, -6, -1),
                    Mm(111, 8, -46), Mm(120, 40, -76) }, turns);
                float Thick(float t) => .0014f + .038f * (1 - t * t) * (1f - .43f * t);
                // Sample the ridge and its ember from the same continuous
                // curve. Sparse, binary grooves produced uneven flashing bands.
                float Ring(float t) => .5f + .5f * V3.Sin((t + t * t * .29f) * 84);
                ram.Append(Shapes.Tube(spiral, t => Thick(t) * (.936f + .106f * Ring(t)), 24, false, Horn,
                    .91f, null, true, 80f, (t, a) =>
                    {
                        float ridge = Ring(t);
                        Paint bone = Paint.Of(.48f, .327f, .225f, .15f, .40f);
                        Paint c = Paint.Lerp(Horn, bone, .14f * ridge + .8f * V3.Step(.56f, 1f, t));
                        float split = V3.Step(.275f, .015f, ridge) * V3.Step(.93f, .60f, t);
                        float grain = V3.Sin(a * 7 + t * 13);
                        return Paint.Lerp(c.Shade(.77f + .31f * ridge + .11f * grain), Fire, split * (.46f + .095f * grain));
                    }));
                foreach (float offset in new[] { .82f, 1.18f })
                {
                    int i = (int)Math.Round(offset * turns);
                    var cuff = Xform.Move(spiral[i]) * Xform.YTo(V3.Norm(V3.Sub(spiral[i + 1], spiral[i - 1])));
                    ram.Append(Shapes.Torus(offset < 1 ? .0375f : .035f, .0029f, 32, 8, Paint.OldBrass), cuff * Xform.Scale(.945f, 1f, 1f));
                }
                // Vertical split crown. The small barbs follow the line of the brow.
                for (int i = 0; i < 3; ++i)
                {
                    float x = 12 + i * 15;
                    var spur = Shapes.Spline(new[] { Mm(x, 27 + 6 * i, -64 + i * 6),
                        Mm(x * 1.12f, 75, -57 + i * 4), Mm(x * 1.39f, 132 - 12 * i, -21 + 11 * i),
                        Mm(x * 1.46f, 186 - 21 * i, -43 + i * 15) }, 6);
                    ram.Append(Shapes.Tube(spur, t => .00045f + .016f * (1 - t * t) * (.22f + .78f * V3.Step(0, .27f, t)),
                        14, false, Horn, .86f, null, true, 60, (t, a) =>
                            Paint.Lerp(Scale, Horn, .34f * V3.Cos(4 * a) + t)));
                }
                // Temples and backward swept ears.
                var ear = Shapes.Spline(new[] { Mm(58, -21, -22), Mm(76, -19, -16),
                    Mm(105, -27, 6), Mm(152, -15, 3) }, 4);
                ram.Append(Shapes.Tube(ear, t => .0009f + .020f * (1f - t),
                    7, false, Scale, .32f, null, true, 52, (t, a) => Paint.Lerp(skin, Horn, t)));
                Both(m, ram);
            }

            void Scales(int s)
            {
                // The ridges run over the skull, not through the cornea.
                for (int i = 0; i < 3; i++)
                {
                    float x0 = 7f + 7 * i;
                    var ridge = new Vec3f[17];
                    for (int j = 0; j < ridge.Length; j++)
                    {
                        float t = j / 16f;
                        float x = V3.Mix(x0, 58, t);
                        ridge[j] = Skin(s * x, Brow(x) + 9 * i + t * t * 14, 3f + i * 1.3f);
                    }
                    m.Append(Shapes.Tube(ridge, t => .0012f + .0076f * V3.Sin(t * V3.Pi),
                        8, false, Scale, 1f, null, true, 55f, (t, a) => Paint.Lerp(Scale, Horn, t * .74f + .18f * V3.Sin(3 * a))));
                    Seam(t => Skin(s * (12 + 36 * t), Brow(12 + 36 * t) - 6 + i * 9 + 11 * t * t, 3), Fire.Shade(.76f), .68f);
                }
                for (int j = 0; j < 4; j++)
                {
                    float y = -24 - j * 14;
                    float x = Width(y) * .78f;
                    Vec3f a = Skin(x * s, y, 0);
                    var spur = Shapes.Spline(new[] { Skin(x * s * .62f, y - 8), a,
                        V3.Add(a, Mm(s * 27, 16, 15)), V3.Add(a, Mm(s * (50 - j * 4), 21 + 2 * j, 34)) }, 4);
                    m.Append(Shapes.Tube(spur, t => .0008f + .012f * (1f - t) * (.6f + .79f * V3.Sin(t * V3.Pi)),
                        6, false, Scale, .72f, null, true, 42f, (t, w) => Paint.Lerp(skin, Horn, t * 1.75f)));
                    Seam(t => Skin(s * V3.Mix(x * .65f, x, t), y - 13 + 10 * t, 1.4f), Fire.Shade(.72f), .73f, 8);
                }
                Seam(t => Skin(s * (5 + 10 * t), -34 + 3f * V3.Sin(t * 2.5f), .8f), Paint.Black, 1.85f);
                Seam(t => Skin(s * (2 + 7 * t + V3.Sin(t * 19)), 23 + 43 * t, 1.2f), Fire, .87f, 14);
            }

            void Grin()
            {
                Paint bone = Paint.Of(.785f, .67f, .441f, .1f, .39f);
                float Jaw(float x) => -58 + x * x * .0113f + 1.25f * V3.Sin(x * .081f);
                float Gap(float x) => 13.5f * V3.Clamp01(1 - x * x / 1849f);
                m.Append(Shapes.Sheet(38, 7, (u, v) =>
                {
                    float x = (u - .5f) * 86f;
                    return Skin(x, Jaw(x) + (2 * v - 1) * Gap(x), 1.5f);
                }, (u, v) => Paint.Lerp(Paint.Of(.038f, .009f, .006f, 0, .71f), Fire, .25f * Bulge(v - .5f, .41f)), 100f));
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Seam(t =>
                    {
                        float x = V3.Mix(-44, 44, t);
                        return Skin(x, Jaw(x) + sign * Gap(x), 3.2f);
                    }, Horn, 2.83f, 35);
                    for (int i = -6; i <= 6; i++)
                    {
                        float x = i * 5.7f + (sign < 0 ? 1.45f : -1.45f);
                        float rootY = Jaw(x) + sign * Gap(x);
                        bool longTooth = Math.Abs(i) == (sign < 0 ? 3 : 4);
                        float length = Gap(x) * (longTooth ? 1.86f : sign < 0 ? .72f : .92f);
                        var guide = new Vec3f[6];
                        for (int k = 0; k < guide.Length; k++)
                        {
                            float u = k / 5f;
                            float y = rootY - u * length * sign;
                            guide[k] = Skin(x * (1 - .039f * u), y, (longTooth ? 6 : 3.9f) + V3.Sin(u * V3.Pi));
                        }
                        m.Append(Shapes.Tube(guide, t => .0003f + (longTooth ? .0034f : .0025f) * (1 - t * t),
                            9, false, bone, .77f, null, true, 64f, (t, a) => bone.Shade(.49f + t * .59f)));
                    }
                }
                var chin = Shapes.Spline(new[] { Mm(0, -78, -76), Mm(0, -98, -89), Mm(0, -128, -76), Mm(0, -160, -88) }, 4);
                m.Append(Shapes.Tube(chin, t => .001f + .019f * (1 - t * t) * (.35f + .65f * V3.Step(0f, .26f, t)), 7, false, Horn, .76f, null, true, 40f,
                    (t, a) => Paint.Lerp(Scale, Horn, .7f * t + .28f * V3.Sin(3 * a))));
            }
        }
    }
}
