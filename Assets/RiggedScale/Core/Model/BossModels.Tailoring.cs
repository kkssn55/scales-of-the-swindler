using System;

namespace RiggedScale.Core
{
    public static partial class BossModels
    {
        static void Tailor(MeshData m, Func<Vec3f, float> body)
        {
            var black = Paint.Of(.058f, .056f, .073f, .03f, .67f);
            var satin = Paint.Of(.145f, .143f, .163f, .04f, .56f);
            var linen = Paint.Fuzzy(.813f, .742f, .62f);
            var tie = Paint.Of(.38f, .038f, .05f, .05f, .38f);
            m.Append(Shapes.Ball(.091f, .116f, .072f, 18, Paint.Of(.229f, .135f, .099f, 0, .69f)),
                Xform.Move(0, .331f, -.01f));
            // Raised collar, followed by the lapels that meet at the waist.
            var fold = new MeshData();
            fold.Append(Shapes.Sheet(12, 7, (u, v) =>
            {
                float a = V3.Mix(.31f, 2.22f, u), r = .080f + .022f * v + .004f * V3.Sin(v * V3.Pi);
                return V3.Of(r * V3.Sin(a), .290f + v * (.049f + .070f * u), -.021f - r * V3.Cos(a));
            }, (u, v) => linen.Shade(.75f + .25f * v), 100f, true));
            fold.Append(Shapes.Sheet(9, 6, (u, v) =>
            {
                float y = .271f + .077f * v + u * .009f;
                return V3.Of(.027f + v * -.024f + (.025f + .045f * v) * u,
                    y, -.129f + .02f * u + .004f * v - .012f * V3.Sin(u * V3.Pi));
            }, (u, v) => linen.Shade(.96f - .34f * u), 60f, true));
            fold.Append(Lapel(body, .080f, .344f, .184f, .285f, .067f, satin, .018f));
            // Return the standing collar to the shoulder instead of leaving
            // a gap between the piping and the coat.
            fold.Append(Shapes.Sheet(13, 6, (u, v) =>
            {
                float a = u * 2.12f - .72f;
                return Mm((96 + 63 * u + 16 * v) * V3.Cos(a),
                    281 + 20 * u + v * (38 + 68 * V3.Sin(u * 2.05f)), -36 + (110 - v * 11) * V3.Sin(a));
            }, (u, v) => black.Shade(.75f + v * .44f), 90f, true));
            var roll = Shapes.Spline(new[] { Mm(64, 385, 66), Mm(111, 393, 31), Mm(145, 373, -27),
                Mm(109, 317, -103), Mm(79, 269, -145), Mm(47, 178, -173), Mm(8, 69, -178) }, 5);
            fold.Append(Shapes.Tube(roll, t => .026f + .012f * V3.Sin(t * V3.Pi) - .024f * t, 12, false,
                black, .31f, V3.Of(0, 0, -1), true, 74f, (u, t) => Paint.Lerp(black, satin, .52f + .4f * V3.Sin(t * 3f))));
            // Satin welt along the raised lapel, with a sharp peak.
            fold.Append(Shapes.Sheet(9, 8, (u, v) =>
            {
                float x = V3.Mix(45 + v * 58, 115 + v * 79, u);
                float y = 168 + 142 * v + 20 * u;
                float z = V3.Mix(-169 + v * 61, -152 + v * 81, u) - 10 * V3.Sin(u * V3.Pi);
                return Mm(x, y, z);
            }, (u, v) => satin.Shade(.68f + .55f * u), 72f, true));
            fold.Append(Shapes.Tube(Shapes.Spline(new[] { Mm(49, 178, -172), Mm(83, 274, -142), Mm(109, 316, -109),
                Mm(146, 319, -100), Mm(195, 331, -70) }, 4), .00155f, 5, false, satin.Shade(1.6f)));
            Both(m, fold);
            // Woven knot, collar pin and shirt taper to the same line as the lapels.
            var knot = Shapes.Lathe(Shapes.Profile(.010f, -.026f, .017f, -.023f, .029f, .010f, .030f, .022f,
                .027f, .027f, .016f, .027f, .012f, .044f), 26, tie, 48,
                (a, y) => 1f + .06f * V3.Sin(a * 4 + 26 * y),
                (a, y) => tie.Shade(.86f + .14f * V3.Cos(a * 6 + y * 29)));
            m.Append(knot, Xform.Move(0, .304f, -.129f) * Xform.RotZ(-5f) * Xform.Scale(1f, 1f, .65f));
            m.Append(Shapes.Box(.074f, .0052f, .005f, .0018f, Paint.Gold), Xform.Move(0, .239f, -.156f) * Xform.RotZ(4f));
            // Carnation, three offset whorls of creased petals, on the breast pocket.
            var rose = new MeshData();
            Paint red = Paint.Of(.675f, .038f, .066f, 0, .61f);
            rose.Append(Shapes.Ball(.024f, .024f, .014f, 14, red.Shade(.42f)));
            for (int j = 0; j < 3; j++)
            {
                int count = 3 + j * 3;
                for (int i = 0; i < count; i++)
                {
                    int seed = j * 3 + i;
                    var petal = Shapes.Sheet(8, 4, (u, v) =>
                    {
                        float a = (u - .5f) * (1.38f - .23f * j);
                        float r = (4 + j * 6f) + v * (8f + 2.2f * j);
                        float z = 1.9f * V3.Sin(a * 18f + seed) + 3f * V3.Sin(v * 3.9f);
                        return Mm(r * V3.Sin(a), r * V3.Cos(a), -11 - v * (25 - 6 * j) + 6 * a + z * v);
                    }, (u, v) => red.Shade(.58f + .66f * v), 83f, true);
                    rose.Append(petal, Xform.RotZ(360 * i / (float)count + 39 * j));
                }
            }
            m.Append(rose, Xform.Move(.143f, .283f, -.193f) * Xform.RotY(-12f) * Xform.RotX(11f) * Xform.Scale(1.16f));
            // Fob chain and two rows of brass buttons.
            for (int s = -1; s <= 1; s += 2)
            {
                Button(m, body, s * .087f, .066f, .012f, Paint.OldBrass);
                Button(m, body, s * .094f, .003f, .012f, Paint.OldBrass);
            }
            var link = Shapes.Link(.0106f, .007f, .00153f, 10, 4, Paint.Gold);
            for (int i = 0; i < 20; i++)
            {
                float t = i / 19f;
                Vec3f p = Hit(body, .088f + .126f * t, .07f + .056f * t - .044f * V3.Sin(t * V3.Pi));
                m.Append(link, Xform.Move(V3.Add(p, Mm(0, 0, -11))) * Xform.RotZ(-101 + t * 73) * Xform.RotY(i * 78));
            }
        }
    }
}
