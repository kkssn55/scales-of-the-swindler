using System;

namespace RiggedScale.Core
{
    public static partial class BossModels
    {
        static void Skipper(MeshData h)
        {
            Paint leather = Paint.Of(.091f, .068f, .057f, 0, .54f), trim = Paint.Of(.236f, .161f, .094f, .13f, .48f);
            Paint salt = Paint.Fuzzy(.591f, .54f, .474f), pitch = Paint.Fuzzy(.118f, .105f, .105f);
            // The two straps attach to opposite corners of the patch and pass
            // above the captain's ear, under the peak of his cap.
            var strap = Shapes.Spline(new[] { Mm(-71, 26, 41), Mm(-78, 30, -14), Mm(-70, 34, -47), Mm(-35, 28, -83), Mm(-9, 20, -94),
                Mm(19, 8, -98), Mm(47, 4, -93), Mm(65, 13, -59), Mm(77, 19, -29), Mm(72, 11, 22) }, 5);
            h.Append(Shapes.Tube(strap, t => .0062f, 9, false, leather, .36f, null, true, 80f));
            var patch = Xform.Move(Mm(34, -1, -94)) * Xform.RotY(-14) * Xform.RotZ(7);
            h.Append(Shapes.Ball(.0253f, .0221f, .0083f, 17, leather), patch);
            h.Append(Shapes.Torus(.022f, .00134f, 22, 5, trim), patch * Xform.Move(0, 0, -.0037f) *
                Xform.Scale(1.06f, .916f, 1) * Xform.RotX(-90));
            for (int i = 0; i < 14; ++i)
            {
                float t = V3.Tau * i / 14f;
                h.Append(Shapes.Ball(.00127f, .00127f, .00079f, 6, i % 7 == 0 ? Paint.Gold : trim.Shade(1.33f)),
                    patch * Xform.Move(Mm(21.85f * V3.Cos(t), 18.6f * V3.Sin(t), -5)));
            }
            for (int i = 0; i < 2; i++)
                h.Append(Shapes.Tube(Shapes.Spline(new[] { Mm(-8 + 6 * i, 12, -6.5f), Mm(-2 + 5 * i, 0, -8.4f),
                    Mm(7 + i * 4, -13, -6) }, 5), .00088f, 5, false, trim.Shade(1.63f)), patch);
            // Weathered locks follow the jaw, part around the mouth and gather
            // in two tarred braids with brass ferrules.
            var rng = new XorShift32(904u);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 8; ++i)
                {
                    float k = i / 7f;
                    Lock(h, Mm(s * 64, 42, -16 + i * 6), Mm(s * 80, 22, i * 6), Mm(s * (83 + 14 * k), -12, 19 + i * 4),
                        Mm(s * 94, -33 + 42 * k, 51), .0106f, pitch, salt);
                }
                for (int i = 0; i < 19; ++i)
                {
                    float k = i / 18f;
                    float y = -76 + k * k * 60f;
                    float z = -92 + k * k * 58;
                    Lock(h, Mm(s * 68 * k, y, z), Mm(s * 76 * k, y - 23, z - 12),
                        Mm(s * 62 * k, -131 + k * k * 25, z - 17), Mm(s * (13 + k * 37), -184 + k * k * 43 + 12 * rng.NextFloat(), z - 24),
                        .0094f, pitch, Paint.Lerp(pitch, salt, .41f + .5f * rng.NextFloat()));
                }
                for (int i = 0; i < 9; ++i)
                    Lock(h, Mm(s * 3, -45 + i, -93), Mm(s * 23, -48 + i * .86f, -103 - i),
                        Mm(s * 46, -65 + i, -94 - i), Mm(s * (44 + i * 4), -94 + i * 4, -93),
                        .0045f, pitch, salt);
                for (int i = 0; i < 2; i++)
                {
                    var braid = new Vec3f[27];
                    for (int j = 0; j < braid.Length; j++)
                    {
                        float t = j / 26f, a = V3.Tau * (3.5f * t + i * .5f);
                        braid[j] = Mm(s * (40 - 16f * t + V3.Cos(a) * 5f), -89 - 105f * t, -100 - 13f * t - 5f * V3.Sin(a));
                    }
                    h.Append(Shapes.Tube(braid, .0071f, 7, false, i == 0 ? pitch.Shade(1.65f) : salt.Shade(.62f)));
                }
                var clasp = Xform.Move(Mm(s * 25, -188, -112)) * Xform.RotZ(-s * 8);
                h.Append(Shapes.Lathe(Shapes.Profile(.011f, -.012f, .014f, -.010f, .014f, -.008f,
                    .0128f, -.0063f, .0128f, .006f, .014f, .008f, .014f, .010f, .010f, .012f), 14, Paint.OldBrass, 45f, null,
                    (a, y) => Math.Abs(y) > .007f ? Paint.Gold : Paint.OldBrass.Shade(.73f)), clasp);
                for (int i = -2; i <= 2; ++i)
                    Lock(h, Mm(s * 24 + i * 2, -196, -112), Mm(s * 23 + i * 4, -206, -112),
                        Mm(s * 22 + i * 5, -216, -110), Mm(s * 23 + i * 6, -231 + 4 * Math.Abs(i), -103), .0053f, pitch, salt);
            }
        }
    }
}
