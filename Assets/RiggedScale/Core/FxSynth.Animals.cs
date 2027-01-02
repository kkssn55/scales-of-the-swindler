using System;

namespace RiggedScale.Core
{
    public static partial class FxSynth
    {
        // Short, nonverbal diegetic cues. Fixed noise seeds colour the
        // waveform only. Neither sound settings nor playback affect suspicion.
        static float[] AnimalFoley(FxSound kind)
        {
            float[] b = Buf(.44f);
            switch (kind)
            {
                case FxSound.Croak:
                    for (int i = 0; i < b.Length; i++)
                    {
                        double t = i / (double)SampleRate;
                        double flutter = .59 + .41 * Math.Sin(Tau * (27 * t - 9 * t * t));
                        double air = Math.Min(1, t * 40) * Math.Max(0, 1 - t * 2.7) * flutter;
                        double p = Tau * (218 * t - 111 * t * t + .07 * Math.Sin(Tau * 28 * t));
                        b[i] = (float)(air * (.45 * Math.Sin(p) + .8 * Math.Sin(2*p) + .54 * Math.Sin(4*p) +
                            .25 * Math.Sin(5*p) + .23 * Math.Sin(8*p)));
                    }
                    Noise(b,921,.013f,.33f,.4f,.13f,1150);
                    break;
                case FxSound.Gnaw:
                    for (int j = 0; j < 5; j++)
                    {
                        float at = .016f + j*.053f + .002f*j*j;
                        Noise(b,9181u+(uint)j,at,.047f,.88f,.013f,7800f);
                        Tone(b,840+j*51,at,.057f,.27f,.013f,513);
                        Tone(b,2180,at+.005f,.046f,.20f,.016f,1885);
                    }
                    break;
                case FxSound.Wings:
                    for (int j = 0; j < 4; j++)
                    {
                        float at = .003f + j*.098f;
                        Noise(b,611u+(uint)j,at,.099f,.92f,.032f,690f);
                        Noise(b,733u+(uint)j,at+.015f,.082f,.26f,.029f,5200);
                        Tone(b,132,at,.082f,.12f,.026f,78);
                    }
                    break;
                case FxSound.Cough:
                    Noise(b,862,.01f,.24f,1.1f,.08f,2300);
                    Noise(b,815,.19f,.2f,.7f,.072f,1150);
                    Tone(b,206,.026f,.19f,.16f,.089f,108);
                    Tone(b,310,.053f,.1f,.1f,.056f,119);
                    break;
                case FxSound.Latch:
                    Tone(b,298,.0f,.16f,.64f,.038f,165);
                    Noise(b,789,0,.095f,.8f,.043f,2300);
                    Tone(b,1427,.063f,.21f,.57f,.022f,880);
                    Tone(b,810,.071f,.14f,.23f,.044f,600);
                    break;
            }
            return Normalize(FadeEdges(b,EdgeFadeSec),.81f);
        }
    }
}
