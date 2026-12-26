using System;

namespace RiggedScale.Core
{
    // Close-up props for the two debt collection shots. The barrel points
    // down -Z. The furnace uses its own local origin under the playing room.
    public static class Downfall
    {
        static Paint Blue { get { return Paint.Of(.19f, .23f, .28f, .91f, .26f); } }
        static Paint Fire { get { return Paint.Of(1f, .30f, .045f, .2f, .52f).Glow(4.6f); } }

        public static MeshData Pistol()
        {
            var m = new MeshData();
            Paint ink = Blue, edge = Paint.Brass;
            m.Append(Shapes.Box(.043f, .072f, .099f, .011f, ink, 3), Xform.Move(0, .052f, -.019f));
            m.Append(Shapes.Box(.049f, .123f, .054f, .012f, Paint.Wood, 3),
                Xform.Move(0, -.016f, .009f) * Xform.RotX(-19));
            var scroll = Shapes.Link(.063f, .034f, .0035f, 24, 8, edge);
            m.Append(scroll, Xform.Move(0, .013f, -.043f) * Xform.RotY(90) * Xform.RotZ(76));
            m.Append(Shapes.Box(.006f, .027f, .008f, .002f, Paint.Gold),
                Xform.Move(0, .018f, -.051f) * Xform.RotX(-22));
            // Fluted cylinder and six brass studs encircling the black steel.
            m.Append(Shapes.Rod(V3.Of(0, .060f, -.082f), V3.Of(0, .060f, -.009f), .039f, 32, ink), Xform.Identity);
            for (int k = 0; k < 6; k++)
            {
                float a = k * V3.Tau / 6f;
                float x = .024f * V3.Sin(a), y = .06f + .024f * V3.Cos(a);
                m.Append(Shapes.Rod(V3.Of(x, y, -.084f), V3.Of(x, y, -.012f), .014f, 16, Paint.Iron), Xform.Identity);
                m.Append(Shapes.Rod(V3.Of(x, y, -.088f), V3.Of(x, y, -.083f), .010f, 16, edge), Xform.Identity);
                m.Append(Shapes.Ball(.007f, .007f, .004f, 10, Paint.Black), Xform.Move(x, y, -.087f));
            }
            var ring = Shapes.Torus(.037f, .002f, 32, 8, edge);
            for (int i = 0; i < 2; i++) m.Append(ring, Xform.Move(0, .060f, -.069f + i * .049f) * Xform.RotX(90));
            m.Append(Shapes.Box(.026f, .026f, .136f, .006f, ink), Xform.Move(0, .064f, -.139f));
            m.Append(Shapes.Box(.012f, .014f, .19f, .003f, edge), Xform.Move(0, .097f, -.103f));
            m.Append(Shapes.Box(.006f, .014f, .016f, .002f, Paint.Gold), Xform.Move(0, .11f, -.194f));
            m.Append(Shapes.Rod(V3.Of(0, .085f, -.215f), V3.Of(0, .085f, -.076f), .0215f, 36, ink), Xform.Identity);
            var band = Shapes.Torus(.021f, .0023f, 36, 8, Paint.Gold);
            for (int k = 0; k < 3; k++) m.Append(band, Xform.Move(0, .085f, -.207f + k * .009f) * Xform.RotX(90));
            m.Append(Shapes.Rod(V3.Of(0, .085f, -.217f), V3.Of(0, .085f, -.212f), .015f, 32, Paint.Black), Xform.Identity);
            m.Append(Shapes.Torus(.015f, .0017f, 36, 8, Paint.Steel), Xform.Move(0, .085f, -.216f) * Xform.RotX(90));
            // Inlaid studs on both sides.
            for (int s = -1; s <= 1; s += 2)
            {
                m.Append(Shapes.Ball(.003f, .012f, .012f, 14, edge), Xform.Move(s * .023f, .062f, .009f));
                m.Append(Shapes.Ball(.003f, .006f, .006f, 14, Paint.Black), Xform.Move(s * .025f, .062f, .009f));
                m.Append(Shapes.Tube(new[] { V3.Of(.014f * s, .07f, -.10f), V3.Of(.014f * s, .058f, -.13f),
                    V3.Of(.014f * s, .07f, -.16f), V3.Of(.014f * s, .058f, -.19f) }, .0016f, 6, false, edge), Xform.Identity);
            }
            return m;
        }

        public static MeshData Flash()
        {
            var m = Shapes.Ball(.041f, .041f, .068f, 12, Fire.Glow(12f));
            for (int i = 0; i < 11; i++)
            {
                float a = V3.Tau * i / 11f, r = .055f + .029f * (i % 4);
                var ray = new[] { V3.Zero, V3.Of(.034f, 0, -.015f), V3.Of(r, 0, -.068f) };
                m.Append(Shapes.Tube(ray, u => .001f + .022f * (1f - u), 7, false, Fire.Glow(7f)), Xform.RotZ(a / V3.Deg));
            }
            return m;
        }

        public static MeshData Chain()
        {
            var link = Shapes.Link(.115f, .069f, .011f, 16, 7, Paint.Of(.37f, .24f, .17f, .78f, .34f));
            var m = new MeshData();
            for (int i = 0; i < 26; i++)
                m.Append(link, Xform.Move(.045f * V3.Sin(.25f * i), -.088f * i, 0) * Xform.RotY(i * 99));
            return m;
        }

        public static MeshData Furnace()
        {
            var m = new MeshData();
            var basalt = Paint.Of(.16f, .072f, .066f, .14f, .82f);
            var stone = Shapes.Box(.55f, 1.3f, .65f, .072f, basalt);
            var hot = Shapes.Box(.17f, 1.2f, .094f, .035f, Fire);
            for (int i = 0; i < 5; i++)
                for (int k = 0; k < 21; k++)
                {
                    int n = 21 * i + k;
                    Xform ring = Xform.RotY(360f * k / 21f + i * 13f) *
                        Xform.Move(0, .55f + i * .98f + .14f * V3.Sin(n * 53f), 1.52f + .16f * V3.Cos(n * 3f));
                    m.Append(stone, ring * Xform.RotY(n * 79) * Xform.RotX(12f * V3.Cos(n * 29f)));
                    if (k % 3 == 0) m.Append(hot, ring * Xform.Move(.22f, 0, -.25f) * Xform.RotZ(17));
                }
            return m;
        }

        public static MeshData Lake()
        {
            var lava = Shapes.Sheet(36, 36, (u, v) =>
                V3.Of((u - .5f) * 3.8f, .038f * V3.Sin(45f * u + 23f * v) + .028f * V3.Sin(54f * v), (v - .5f) * 3.8f),
                (u, v) => Fire.Glow(2.1f + 1.25f * V3.Sin(38f * u - 19f * v) + .7f * V3.Cos(65f * v)), 32f, true);
            var crust = Shapes.Box(.28f, .092f, .33f, .037f, Paint.Of(.17f, .033f, .017f, .14f, .74f));
            for (int i = 0; i < 55; i++)
            {
                float r = .19f * (float)Math.Sqrt(i);
                lava.Append(crust, Xform.RotY(i * 137.51f) * Xform.Move(0, -.003f, r) * Xform.RotY(i * 97f) *
                    Xform.Scale(.45f + .57f * (1f + V3.Sin(i * 4f))));
            }
            return lava;
        }

        // Glowing shards share one renderer. Two staggered spirals drift
        // against the camera to convey depth without individual particle GOs.
        public static MeshData Ash()
        {
            var m = new MeshData();
            var shard = Shapes.Ball(.006f, .023f, .008f, 6, Fire);
            for (int i = 0; i < 174; i++)
                m.Append(shard, Xform.RotY(i * 137.51f) * Xform.Move(0, i * .032f, .30f + (i * 73 % 117) * .007f) *
                    Xform.RotX(26f * V3.Sin(i * 17f)));
            return m;
        }
    }
}
