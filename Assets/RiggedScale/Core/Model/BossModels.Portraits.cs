using System;

namespace RiggedScale.Core
{
    public static partial class BossModels
    {
        // Work in millimetres relative to the bridge of the nose. All the
        // fitted details (lids, wound, beard, etc.) share the face surface.
        enum Portrait { Don, Listener, Skipper, Fiend }

        sealed partial class Bust
        {
            readonly Portrait role;
            readonly bool don, old, sea, fiend;
            readonly Paint skin, hair, shadow, silver;
            readonly MeshData m = new MeshData();

            internal Bust(Portrait who)
            {
                role = who;
                don = role == Portrait.Don;
                old = role == Portrait.Listener;
                sea = role == Portrait.Skipper;
                fiend = role == Portrait.Fiend;
                skin = don ? Paint.Of(.54f, .338f, .251f, 0, .68f)
                    : old ? Paint.Of(.565f, .464f, .402f, 0, .69f)
                    : sea ? Paint.Of(.516f, .299f, .218f, 0, .66f)
                    : Paint.Of(.307f, .043f, .041f, .10f, .42f);
                hair = old ? Paint.Fuzzy(.415f, .402f, .397f) : sea ? Paint.Fuzzy(.204f, .163f, .132f)
                    : Paint.Fuzzy(.081f, .063f, .059f);
                silver = old ? Paint.Fuzzy(.755f, .747f, .712f) : sea ? Paint.Fuzzy(.58f, .533f, .446f)
                    : Paint.Fuzzy(.335f, .309f, .287f);
                shadow = Paint.Of(.086f, .036f, .027f, 0, .83f);
            }

            // Jaw hinge, zygoma and temples. The cut at the back and top
            // lands inside the hair and hat. The lower rows turn under the jaw.
            static readonly float[,] Sections = {
                // y     width    profile
                {-122,     22,      23},
                {-117,     42,      56},
                {-110,     55,      71},
                {-100,     62,      78},
                { -87,     68,      78},
                { -72,     70,      77},
                { -55,     70,      81},
                { -40,     70,      79},
                { -27,     72,      74},
                { -15,     74,      75},
                {  -3,     72,      75},
                {   9,     72,      76},
                {  21,     74,      78},
                {  39,     76,      78},
                {  56,     76,      75},
                {  69,     72,      69},
                {  83,     65,      60},
                {  95,     55,      49},
                { 108,     39,      31},
                { 116,     24,      15},
                { 121,      7,       3}
            };

            static float Section(float y, int col)
            {
                int last = Sections.GetLength(0) - 1;
                int i = 0;
                while (i + 1 < last && Sections[i + 1, 0] < y) i++;
                float a = Sections[Math.Max(0, i - 1), col], b = Sections[i, col];
                float c = Sections[i + 1, col], d = Sections[Math.Min(last, i + 2), col];
                float t = V3.Clamp01((y - Sections[i, 0]) / (Sections[i + 1, 0] - Sections[i, 0]));
                return b + .5f * t * (c - a + t * (2f * a - 5f * b + 4f * c - d + t * (3f * (b - c) + d - a)));
            }

            float Width(float y)
            {
                float jaw = V3.Step(-10, -81, y);
                return Section(y, 1) * (don ? 1.068f + .041f * jaw : old ? .924f - .189f * jaw :
                    sea ? 1.017f + .032f * jaw : .96f - .42f * jaw);
            }

            static float Bulge(float x, float radius)
            {
                float k = x / radius;
                if (k < -1 || k > 1) return 0;
                k = 1f - k * k;
                return k * k;
            }

            static float Plane(float x, float y, float cx, float cy, float rx, float ry)
            {
                return Bulge(x - cx, rx) * Bulge(y - cy, ry);
            }

            float Brow(float x)
            {
                float k = V3.Clamp01((x - 7) / 51);
                return (don || sea ? 6.5f : 10f) + (old ? 5 : fiend ? 22 : 13) * k + (fiend ? 1 : 4) * V3.Sin(V3.Pi * k);
            }

            float Mouth(float sx)
            {
                float v = Math.Abs(sx) / 36;
                return -55 - (don ? 8.5f : sea ? 5 : 4) * v * v + (don ? .11f : -.04f) * sx + 1.3f * Bulge(sx, 8);
            }

            float Depth(float sx, float y)
            {
                float x = Math.Abs(sx), u = Math.Min(1, x / Width(y));
                float sq = u * u;
                float d = Section(y, 2) * (float)Math.Sqrt(Math.Max(0, 1 - sq * (don ? .58f + .42f * sq : .80f + .20f * sq)));
                d -= 8f * sq * sq;
                // Orbital rims, asymmetric scowl, deep socket and bags.
                float brow = Brow(x) + (sx < 0 ? 1.3f : 0);
                d += (fiend ? 23 : don ? 17 : 12) * Plane(x, y, 30, brow, 37, 14);
                d -= (old ? 14 : 9) * Plane(x, y, 33, 2, 26, 14);
                d += 6f * Plane(x, y, 34, -8f + .08f * (x - 30), 23, 7);
                d += 8f * Plane(x, y, 0, 15, 13, 24);
                d -= 3f * Plane(x, y, 4f + (y - 21f) * .18f, 25, 3.2f, 14);
                d -= 4f * Plane(x, y, 61, 3, 12, 21);
                // Cheekbones, hollow and powerful masseter below the ear.
                d += (fiend ? 25 : sea ? 17 : 13) * Plane(x, y, 49, -21f + .37f * (x - 46), 31, 19);
                d -= (don ? 6 : 13) * Plane(x, y, 53, -42f + .5f * (x - 44), 18, 24);
                d += (don ? 15 : 8) * Plane(x, y, 58, -72, 28, 42);
                d += (don ? 10 : 4) * Plane(x, y, 38, -57, 17, 32);
                // Muzzle, nasolabial fold, chin and cleft.
                d += 6f * Plane(x, y, 16, -52, 32, 28);
                d -= (old ? 6.4f : 4.2f) * Plane(x, y, 18 + (-y - 30) * .48f, -49, 4.8f, 25);
                d += 3f * Plane(x, y, 4, -44, 4, 9);
                d -= 3.5f * Plane(x, y, 0, -71, 22, 6);
                d += (fiend ? 18 : 14) * Plane(x, y, 1, -91, don ? 39 : 29, 21);
                d -= (don ? 4.5f : 2.3f) * Plane(x, y, 0, -94, 7, 12);
                // A broken bridge bends to the left before reaching the tip.
                float r = Math.Abs(sx + (sea ? 3.5f : don ? 1.7f : 0f) * Bulge(y + 8, 19));
                float tip = old ? -34 : fiend ? -24 : -27;
                d += (old ? 40 : fiend ? 29 : 31) * Plane(r, y, 0, -14, old ? 12 : 14, 42);
                d += (old ? 27 : fiend ? 19 : 22) * Plane(x, y, 0, tip, sea ? 15 : 13, 13);
                d += (don ? 18 : 15) * Plane(x, y, 12, tip - 3, 10, 9);
                d -= 4f * Plane(x, y, 10, tip - 7, 5, 4);
                return d;
            }

            Vec3f Skin(float x, float y, float lift = 0)
            {
                return Mm(x, y, -Depth(x, y) - lift);
            }

            Paint Pigment(float sx, float y)
            {
                float x = Math.Abs(sx);
                float light = .958f + .076f * Noise.At(sx * .118f, y * .145f, 3f);
                float cheek = .7f * Plane(x, y, 44, -21, 26, 24) + Plane(x, y, 0, -28, 20, 16);
                float shade = Plane(x, y, 32, 0, 33, 22) + .36f * Plane(x, y, 55, -47, 18, 27);
                Paint c = skin.Shade(light);
                if (fiend) return c.Shade(1.04f - shade * .64f);
                c = Paint.Lerp(c, Paint.Of(.62f, .25f, .186f, 0, .51f), cheek * .61f);
                c = Paint.Lerp(c, Paint.Of(.155f, .075f, .08f, 0, .72f), shade * .87f);
                float stubble = V3.Step(-46f + x * .34f, -66f, y) + Plane(x, y, 2, -47, 32, 12);
                c = Paint.Lerp(c, Paint.Of(.158f, .143f, .15f, 0, .67f), stubble * (don ? .684f : sea ? .73f : .36f));
                c = c.Shade(1 - .33f * V3.Step(25f, 56f, y) - .32f * V3.Step(-98f, -117f, y));
                return c;
            }

            // More cross sections through the features, fewer under the brim.
            void Shape()
            {
                const int nx = 72, ny = 74;
                float top = fiend ? 121 : 68;
                for (int i = 0; i <= ny; i++)
                {
                    float y = i <= 64 ? V3.Mix(-122, 32, i / 64f) : V3.Mix(32, top, (i - 64) / 10f);
                    float w = Width(y);
                    for (int j = 0; j <= nx; j++)
                    {
                        float u = j / (float)nx * 2 - 1;
                        float x = w * u * (1.26f - .26f * u * u);
                        int v = m.Add(Skin(x, y), Pigment(x, y));
                        if (i > 0 && j > 0) m.Quad(v - nx - 2, v - 1, v, v - nx - 1);
                    }
                }
                m.Smooth(107);
                // Back of the skull and neck carry the profile around to the ears.
                m.Append(Shapes.Ball(.001f * Width(35), fiend ? .095f : .063f, .081f, 22, fiend ? skin : hair),
                    Xform.Move(0, fiend ? .019f : .004f, .015f));
                m.Append(Shapes.Ball(.001f * Width(-75) * .84f, .081f, .069f, 16, skin.Shade(.67f)),
                    Xform.Move(0, -.074f, .012f));
            }

            void Ears(int s)
            {
                float x = s * (Width(-8) + 1f);
                var at = Xform.Move(Mm(x, -13, -1)) * Xform.RotZ(s * -14f) * Xform.RotY(-s * 22f);
                m.Append(Shapes.Ball(.014f, .034f, .011f, 14, skin.Shade(.84f)), at);
                m.Append(Shapes.Ball(.008f, .022f, .004f, 12, skin.Shade(.41f)), at * Xform.Move(0, .002f, -.0085f));
                m.Append(Shapes.Torus(.0107f, .0028f, 18, 6, skin.Shade(.96f)),
                    at * Xform.Move(0, .005f, -.009f) * Xform.Scale(1f, 1.95f, 1f) * Xform.RotX(90));
                if (sea)
                    m.Append(Shapes.Torus(.012f, .0022f, 18, 7, Paint.Gold), at * Xform.Move(.0025f, -.038f, -.004f) * Xform.RotY(44f) * Xform.RotX(90f));
            }

            // Cut the eye to the actual opening of the lids. No spherical
            // eyeballs showing through the face or the upper eyelid.
            void Eye(int s)
            {
                float u0 = s * (fiend ? 34 : 32.5f);
                float radius = fiend ? 20f : 16f;
                float slit = fiend ? 7f : sea ? 4.6f : s > 0 ? 3.4f : 4.3f;
                float Pitch(float k) => (s > 0 ? -.6f : .1f) + (fiend ? 6.8f : 3.9f) * k;
                float Lid(float k, bool top) => Pitch(k) + (top ? .86f : -.97f) * slit * (1 - k * k);
                Vec3f Surface(float u, float v)
                {
                    float k = (2 * u - 1) * s, x = u0 + k * radius * s;
                    float y = V3.Mix(Lid(k, false), Lid(k, true), v);
                    float d = 78f + 2.9f * (1 - k * k) - 5.9f * k - .043f * (y * y);
                    return Mm(x, y, -Math.Max(d, Depth(x, y) + 1));
                }
                // Blend at both edges of the limbal ring. A binary colour
                // choice on the lid grid made the pupil look like a staircase.
                Paint Iris(float u, float v)
                {
                    float k = (2 * u - 1) * s;
                    float x = k * radius + 1.4f, y = V3.Mix(Lid(k, false), Lid(k, true), v) - .45f;
                    float r = (float)Math.Sqrt(x * x + y * y);
                    if (fiend)
                    {
                        float edge = Math.Abs(x) + .027f * y * y;
                        float fire = Bulge(k, 1.1f) * (.67f + .33f * V3.Sin(v * V3.Pi));
                        var molten = Paint.Of(1f, .29f + .54f * fire, .08f, 0, .42f).Glow(.86f + fire);
                        return Paint.Lerp(shadow, molten, V3.Step(1f, 2.2f, edge));
                    }
                    var pupil = Paint.Of(.036f, .021f, .015f, 0, .34f);
                    var iris = sea ? Paint.Of(.204f, .471f, .514f, 0, .32f) : Paint.Of(.434f, .251f, .101f, 0, .37f);
                    float spoke = V3.Sin(12f * (float)Math.Atan2(y, x)) * .11f;
                    iris = iris.Shade(1.30f - .79f * v + spoke).Glow(.08f);
                    var ring = Paint.Lerp(pupil, iris, V3.Step(2.05f, 3.48f, r) * V3.Step(5.96f, 4.91f, r));
                    float rim = Bulge(k, 1.12f) * (.74f - .54f * v);
                    var white = Paint.Of(.742f, .687f, .576f, 0, .43f).Shade(.32f + rim).Glow(.065f);
                    return Paint.Lerp(ring, white, V3.Step(5.98f, 6.98f, r));
                }
                m.Append(Shapes.Sheet(52, 12, Surface, Iris, 108f));
                for (int i = 0; i <= 1; i++)
                {
                    bool top = i == 1;
                    Vec3f Fold(float u, float v)
                    {
                        float k = s * (u * 2 - 1);
                        float edge = Lid(k, top), x = u0 + k * s * radius;
                        float y = edge + (top ? 6 : -5) * v * (1f - .72f * k * k);
                        Vec3f inner = Surface(u, i);
                        var a = V3.Lerp(inner, Skin(x, y, .5f), v);
                        a.y = .001f * y;
                        a.z = Math.Min(a.z, Skin(x, y, .5f).z) - (.0013f + .0016f * V3.Sin(v * V3.Pi)) * (1 - v * v);
                        return a;
                    }
                    m.Append(Shapes.Sheet(32, 6, (u, v) => Fold(u, top ? v : 1 - v),
                        (u, v) => Paint.Lerp(shadow, skin.Shade(top ? .69f : .79f), V3.Step(.05f, .59f, top ? v : 1 - v)), 120f));
                    // A raised dark upper rim casts a shadow over the
                    // sclera. Leave the lower lid warm and softly reflected.
                    Seam(t => Fold(t, .055f), top ? shadow.Shade(.64f) :
                        Paint.Lerp(skin, shadow, .35f), top ? .76f : .46f, 22, 5);
                }
                if (fiend) return;
                Vec3f glint = Surface(.446f, .65f);
                m.Append(Shapes.Ball(.00114f, .00107f, .00065f, 9, Paint.Of(1f, .92f, .74f, 0f, .4f).Glow(1.18f)),
                    Xform.Move(V3.Add(glint, Mm(0, 0, -.48f))));
            }

            internal MeshData Build()
            {
                Shape();
                for (int s = -1; s <= 1; s += 2)
                {
                    if (!fiend) Ears(s);
                    if (!old) Eye(s);
                    if (!fiend) HumanDetails(s);
                }
                if (!fiend) Lips();
                if (don) { KnifeScar(); Stubble(); }
                if (fiend)
                {
                    Crown();
                    Scales(-1);
                    Scales(1);
                    Grin();
                }
                return m;
            }
        }

        static Vec3f Mm(float x, float y, float z) { return V3.Of(x * .001f, y * .001f, z * .001f); }
    }
}
