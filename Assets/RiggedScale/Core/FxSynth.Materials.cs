using System;

namespace RiggedScale.Core
{
    // Short impacts and friction, triggered only by sampled material events.
    // They do not feed back into the simulation or the inspection line.
    public static partial class FxSynth
    {
        static float[] MaterialFoley(FxSound kind)
        {
            float[] b=Buf(.43f);
            switch (kind)
            {
                case FxSound.IceCrack:
                    for (int i=0;i<3;i++)
                    {
                        float at=.012f+i*i*.034f;
                        Noise(b,(uint)(846+i),at,.052f,.52f,.012f,6400);
                        Tone(b,2840-i*488,at,.17f,.34f,.031f,2130-i*480);
                    }
                    break;
                case FxSound.Lens:
                    Noise(b,222,.014f,.125f,.25f,.062f,2800);
                    Tone(b,3900,.061f,.21f,.24f,.048f,3270);
                    Tone(b,1284,.052f,.35f,.58f,.064f,1274);
                    break;
                case FxSound.CoreTap:
                    Noise(b,842,.007f,.06f,.88f,.02f,1190);
                    Tone(b,172,.006f,.17f,.78f,.036f,110);
                    Tone(b,618,.018f,.079f,.2f,.015f,483);
                    break;
                case FxSound.ThinWall:
                    Noise(b,621,.009f,.111f,.53f,.046f,2100);
                    Tone(b,448,.013f,.35f,.55f,.12f,426);
                    Tone(b,1254,.02f,.28f,.34f,.085f,1242);
                    break;
                case FxSound.Pin:
                    Tone(b,2541,.0f,.087f,.37f,.024f,3484);
                    Noise(b,398,.059f,.065f,.92f,.016f,4700);
                    Tone(b,816,.067f,.23f,.73f,.047f,772);
                    break;
                case FxSound.Drip:
                    Noise(b,232,.017f,.083f,.29f,.026f,4200);
                    Tone(b,440,.012f,.156f,.72f,.045f,1970);
                    Tone(b,812,.019f,.108f,.28f,.018f,3040);
                    break;
                case FxSound.Wedge:
                    Noise(b,579,0,.072f,.78f,.038f,1880);
                    Tone(b,285,0,.122f,.68f,.037f,158);
                    Tone(b,1324,.057f,.192f,.44f,.025f,973);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
            return Normalize(FadeEdges(b,EdgeFadeSec),.80f);
        }
    }
}
