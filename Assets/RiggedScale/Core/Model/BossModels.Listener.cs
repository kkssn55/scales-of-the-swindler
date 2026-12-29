using System;

namespace RiggedScale.Core
{
    public static partial class BossModels
    {
        static void Lock(MeshData m, Vec3f a, Vec3f b, Vec3f c, Vec3f d, float thick, Paint dark, Paint tip)
        {
            var guide = Shapes.Spline(new[] { a, b, c, d }, 3);
            m.Append(Shapes.Tube(guide, t => thick * (.83f + .25f * V3.Sin(t * V3.Pi) - .81f * t * t),
                7, false, dark, .72f, null, true, 83f, (t, phi) =>
                    Paint.Lerp(dark, tip, .18f + .59f * t + .22f * V3.Cos(phi * 3 - t * 4))));
        }

        static void ListenerCoat(MeshData m)
        {
            Paint cloth = Paint.Of(.067f, .135f, .126f, 0, .51f);
            var drape = new MeshData();
            drape.Append(Shapes.Sheet(8, 14, (u, v) =>
            {
                float w = v * (62 - 39 * v);
                return Mm(5 + 53 * v + w * u, 114 + 271 * v - 47 * u * v,
                    -123 + 58 * v * v - 11 * V3.Sin(u * V3.Pi) - 8 * u);
            }, (u, v) => cloth.Shade(u < .21f ? 1.9f : 1.31f), 80f, true));
            drape.Append(Shapes.Tube(Shapes.Spline(new[] { Mm(1, 113, -129), Mm(30, 232, -121), Mm(54, 321, -98), Mm(61, 382, -78) }, 4),
                .0025f, 6, false, Paint.OldBrass));
            Both(m, drape);
            m.Append(Shapes.Sheet(8, 9, (u, v) => Mm((u - .5f) * (27 + 34 * v), 136 + v * 194,
                -123f + 32 * v * v + 3 * V3.Sin(15 * u + v * 3)), (u, v) => cloth.Shade(.43f + .35f * V3.Sin(11 * u))), Xform.Identity);
            var pin = Xform.Move(0, .277f, -.121f);
            m.Append(Shapes.Box(.026f, .026f, .008f, .002f, Paint.Brass), pin * Xform.RotZ(45));
            m.Append(Shapes.Ball(.008f, .012f, .005f, 8, Paint.Of(.05f, .34f, .225f, .12f, .13f)), pin * Xform.Move(0, 0, -.005f));
        }

        static void Listener(MeshData h)
        {
            Paint graphite = Paint.Fuzzy(.226f, .222f, .226f), frost = Paint.Fuzzy(.788f, .77f, .699f);
            Paint rim = Paint.Of(.681f, .543f, .326f, .92f, .37f);
            Paint black = Paint.Of(.081f, .069f, .057f, .54f, .46f);
            for (int s = -1; s <= 1; s += 2)
            {
                // Swept back above the ear, then forward under the cheek.
                for (int i = 0; i < 10; ++i)
                {
                    float z = (i - 5f) * 7f, k = i * 2f;
                    Lock(h, Mm(s * 57, 62, z), Mm(s * (69 + k * .4f), 24 - k, z + 1),
                        Mm(s * (80 + k), 8 - k, z + 33), Mm(s * (77 + k), 29 - k, z + 65),
                        .0098f, graphite, frost);
                }
                for (int i = 0; i < 6; i++)
                {
                    float x = i * 6;
                    Lock(h, Mm(s * (43 - x), -70 - i * 4, -53 - i * 3), Mm(s * (29 - x * .7f), -97, -74 - i * 3),
                        Mm(s * (15 - x * .28f), -121 - x * .4f, -81 - i * 3), Mm(s * (22 - x * .53f), -147 - x * .5f, -99 + i * 2),
                        .011f, graphite, frost);
                    Lock(h, Mm(s * 2, -43 + i * .7f, -91), Mm(s * 20, -49 + i, -87),
                        Mm(s * 32, -66 + i * 2, -69 - i * 3), Mm(s * (52 - i * 2), -75 + i * 3, -62 - i * 4),
                        .0035f, graphite, frost);
                }
                // Smoke glass recessed inside the bevel of a cut brass rim.
                var eye = Xform.Move(Mm(s * 32, 1f, -97)) * Xform.RotY(-s * 11) * Xform.RotZ(s * 8f) * Xform.RotX(-90);
                h.Append(Shapes.Lathe(Shapes.Profile(.018f, -.012f, .024f, -.010f, .0243f, -.004f,
                    .0233f, .001f, .0212f, .001f, .0209f, -.005f), 44, black, 30f), eye);
                h.Append(Shapes.Lathe(Shapes.Profile(.024f, -.004f, .025f, -.002f, .024f, .0013f,
                    .0225f, .0019f, .0213f, .0012f, .021f, 0f), 44, rim, 38f), eye);
                var smoke = Paint.Of(.026f, .061f, .073f, .20f, .235f);
                h.Append(Shapes.Lathe(Shapes.Profile(.0218f, .0003f, .019f, .0017f, .015f, .0026f,
                    .009f, .0033f, 0f, .0036f), 44, smoke, 80, null, (a, y) =>
                    smoke.Shade(.76f + .48f * V3.Step(.0025f, .0005f, y)).Glow(.04f)), eye);
                var hinge = Xform.Move(Mm(s * 55, 4, -92)) * Xform.RotY(-s * 25);
                h.Append(Shapes.Box(.009f, .010f, .008f, .002f, rim), hinge);
                h.Append(Shapes.Ball(.0021f, .0021f, .0012f, 9, black), hinge * Xform.Move(0, 0, -.004f));
                var bar = Shapes.Spline(new[] { Mm(s * 56, 5, -89), Mm(s * 65, 7, -70), Mm(s * 71, 3, -21), Mm(s * 69, -6, 5) }, 3);
                h.Append(Shapes.Tube(bar, .0029f, 7, false, black));
                for (int i = 0; i < 3; i++)
                {
                    float x = (14f - i * 7f) * s;
                    var arc = Shapes.Spline(new[] { Mm(x - 3.4f, 3, -7.4f), Mm(x - .5f, 3.7f, -10.8f), Mm(x, 3.1f, -13) }, 2);
                    h.Append(Shapes.Tube(arc, .00064f, 4, false, Paint.Of(.72f, .884f, .899f, .1f, .4f).Glow(.86f)), eye);
                }
            }
            h.Append(Shapes.Tube(Shapes.Spline(new[] { Mm(-11, 6, -97), Mm(-8, 9, -103), Mm(0, 10, -105), Mm(8, 9, -103), Mm(11, 6, -97) }, 3), .0025f, 6, false, rim));
            // An old acoustic trumpet. The rolled bell faces the player.
            var tube = Shapes.Spline(new[] { Mm(-72, -13, -6), Mm(-91, -18, -10), Mm(-94, -41, -28),
                Mm(-110, -53, -42), Mm(-126, -42, -55) }, 4);
            h.Append(Shapes.Tube(tube, t => .0048f + .0017f * t, 9, false, rim));
            var bell = Xform.Move(tube[tube.Length - 1]) * Xform.YTo(V3.Norm(V3.Of(-.31f, .46f, -.81f)));
            var horn = Shapes.Lathe(Shapes.Profile(.0058f, -.006f, .0077f, .001f, .009f, .021f,
                .012f, .036f, .018f, .048f, .029f, .055f, .035f, .056f, .0356f, .059f,
                .032f, .060f, .022f, .056f, .012f, .046f, .007f, .032f, 0, .030f), 44, rim, 59f,
                null, (a, y) => y < .035f ? black : rim.Shade(.86f + .14f * V3.Sin(a * 12)));
            h.Append(horn, bell);
            h.Append(Shapes.Torus(.034f, .002f, 44, 8, Paint.Gold.Rough(.34f)), bell * Xform.Move(0, .058f, 0));
            h.Append(Shapes.Torus(.009f, .0018f, 16, 5, Paint.Brass), bell * Xform.Move(0, .021f, 0));
            // A chain secures the right temple to the earpiece.
            var link = Shapes.Link(.0082f, .0049f, .0011f, 9, 4, rim);
            for (int i = 0; i <= 25; i++)
            {
                float u = i / 25f;
                Vec3f point = Mm(56 + 28 * u + 6 * V3.Sin(u * V3.Pi), -6 - 77 * V3.Sin(u * V3.Pi) - u * 15, -88 + u * 71);
                h.Append(link, Xform.Move(point) * Xform.RotX(-79 + 129 * u) * Xform.RotY(i * 83));
            }
        }
    }
}
