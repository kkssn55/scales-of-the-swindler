using System;

namespace RiggedScale.Core
{
    public static partial class BossModels
    {
        // Hollow bronze reliquary under the cowl. The brow and each cheek
        // are separate plates, leaving the eye openings and grille unfilled.
        static void Reliquary(MeshData m)
        {
            var mask = new MeshData();
            Paint soot = Paint.Of(.105f, .083f, .062f, .69f, .60f);
            Paint bone = Paint.Of(.641f, .515f, .321f, .69f, .39f);
            Paint edge = Paint.Of(.851f, .625f, .254f, .82f, .40f);
            Paint ember = Paint.Of(1f, .234f, .028f, 0, .67f).Glow(2.8f);
            Paint ivory = Paint.Of(.827f, .714f, .52f, .09f, .44f);
            float Depth(float x, float y) => 115f - .009f * x * x - .002f * (y - 10) * (y - 10);
            Vec3f Plate(float x, float y, float lift = 0) => Mm(x, y, -Depth(x, y) - lift);
            Paint Patina(float u, float v)
            {
                float hammered = .46f + .39f * Noise.At(9 * u, 6 * v, .8f);
                float border = V3.Step(0, .1f, Math.Min(v, 1 - v));
                return Paint.Lerp(soot, bone, hammered * (.58f + .42f * border));
            }
            var side = new MeshData();
            side.Append(Shapes.Sheet(32, 16, (u, v) =>
            {
                float x = (55 - 21 * v) * u;
                float y = V3.Mix(3 + 33 * u - 11 * u * u, 100 - 59 * u, v);
                return Plate(x, y, 8f * (1 - u) + 8f * (1 - v) + 2f * V3.Sin(18 * u));
            }, Patina, 58f, true));
            // Bell-shaped brow swept down to the bridge of the nose.
            side.Append(Shapes.Tube(Shapes.Spline(new[] { Plate(0, 2, 18), Plate(17, 11, 18), Plate(38, 24, 14),
                Plate(55, 29, 11), Plate(64, 47, 4) }, 4), t => .0012f + .0046f * V3.Sin(t * V3.Pi),
                12, false, edge, .84f));
            side.Append(Shapes.Sheet(32, 14, (u, v) =>
            {
                float x = V3.Mix(9 + 40 * u, 16 + 44 * u, v);
                float y = V3.Mix(-39 - 43 * (1 - u) + 11 * u, -19 + 3 * u + 23 * u * u, v);
                return Plate(x, y, 7 * v + 9 * V3.Sin(u * V3.Pi) + 5 * V3.Sin(u * V3.Pi * 3f));
            }, Patina, 59f, true));
            side.Append(Shapes.Tube(Shapes.Spline(new[] { Plate(9, -68, 2), Plate(12, -27, 10),
                Plate(31, -15, 13), Plate(55, -1, 12), Plate(62, 17, 2) }, 4), .0025f, 6, false, bone));
            // Hot slit behind the overhang, set well back from the nose ridge.
            side.Append(Shapes.Sheet(24, 6, (u, v) =>
            {
                float x = 11 + 32 * u;
                float y = -3.7f + 14f * u + (v - .5f) * 10f * V3.Sin(V3.Pi * u);
                return Plate(x, y, 2f);
            }, (u, v) => Paint.Lerp(ember.Shade(.82f), ember.Glow(4.6f),
                V3.Step(.36f, .06f, Math.Abs(u - .44f)))));
            for (int i = 0; i < 4; i++)
            {
                float x = 4 + 7.6f * i;
                float y = -79 + 4f * i;
                var rib = Shapes.Spline(new[] { Plate(x, -25 - i, 14), Plate(x * 1.11f, -42, 16),
                    Plate(x * .95f, y + 15, 9), Plate(x * .62f, y - 11, 3) }, 5);
                side.Append(Shapes.Tube(rib, t => .0026f - .001f * t, 9, false, i % 2 == 0 ? ivory : bone));
            }
            for (int i = 0; i < 6; i++)
            {
                float x = 12f + i * 6.5f, y = 33f + 8.1f * V3.Sin(i * .56f);
                side.Append(Shapes.Ball(.0021f, .0021f, .0021f, 7, edge), Xform.Move(Plate(x, y, 13)));
            }
            // Blackened, broken iron tines on the two outer folds of the hood.
            for (int i = 0; i < 5; i++)
            {
                float bend = 69 + i * 7, high = i * 21, tip = i == 2 ? .66f : 1f;
                Vec3f bottom = Mm(bend - 8, 56 - high, -59 + i * 10);
                Vec3f end = Mm(bend + (33 + 9 * i) * tip, 170 - 33 * i - (1 - tip) * 66, 18 + i * 4);
                var tine = Shapes.Spline(new[] { bottom, V3.Lerp(bottom, end, .34f),
                    V3.Add(V3.Lerp(bottom, end, .72f), Mm(6, -7, 6)), end }, 6);
                side.Append(Shapes.Tube(tine, t => (.0012f + .014f * (1 - t)) * (i == 2 ? 1f : 1 - .55f * t), 9, false,
                    soot, .53f, null, true, 43f, (t, a) => Paint.Lerp(soot, bone, .33f * V3.Sin(a + 3) + V3.Step(.75f, 1, t))));
            }
            // Inlaid rays terminate beneath the brow studs, like the
            // fan of the scale readout. Follow the curve of the mask.
            for (int i = 0; i < 3; ++i)
            {
                float x = 9f + 7f * i;
                var ray = Shapes.Spline(new[] { Plate(4, 80 - 9 * i, 10),
                    Plate(x, 57 - 5 * i, 12), Plate(15 + i * 8, 39, 12) }, 8);
                side.Append(Shapes.Tube(ray, t => .0006f + .00088f * V3.Sin(t * V3.Pi), 7, false, edge));
            }
            Both(mask, side);
            var ridge = Shapes.Spline(new[] { Plate(0, 91, 0), Plate(0, 42, 15), Plate(0, 8, 17),
                Plate(0, -19, 31), Plate(0, -45, 19) }, 5);
            mask.Append(Shapes.Tube(ridge, t => .001f + .0104f * V3.Sin(3f * t), 10, false, bone,
                1.39f, null, true, 48f, (t, a) => Paint.Lerp(soot, edge, .66f + .28f * V3.Cos(a))));
            var gem = Xform.Move(Plate(0, 48, 24)) * Xform.RotZ(45);
            mask.Append(Shapes.Box(.022f, .022f, .004f, .003f, edge), gem);
            var ruby = Paint.Of(.514f, .043f, .032f, .07f, .24f).Glow(.36f);
            var jewel = Shapes.Lathe(Shapes.Profile(.0107f, 0f, .0107f, .002f, .0065f, .006f, 0f, .006f),
                4, ruby, 18f, null, (a, y) => ruby.Shade(.87f + 52f * y));
            mask.Append(jewel, gem * Xform.Move(0, 0, -.0021f) * Xform.RotX(-90f) * Xform.RotY(45));
            m.Append(mask, Xform.Move(0, .501f, 0) * Xform.RotY(-6f) * Xform.RotX(-4f));
        }
    }
}
