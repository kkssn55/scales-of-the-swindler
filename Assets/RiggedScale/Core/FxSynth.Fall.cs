using System;

namespace RiggedScale.Core
{
    public static partial class FxSynth
    {
        // Two short mono effects. All decays run on the sample clock. The
        // bounded output is mixed through the existing in-game volume control.
        public static float[] CollectionSound(bool chain)
        {
            var samples = new float[(int)(SampleRate * (chain ? 1.94 : 1.56))];
            uint state = 7823;
            double low = 0, middle = 0;
            int echo = (int)(SampleRate * .137);
            for (int i = 0; i < samples.Length; i++)
            {
                double t = i / (double)SampleRate;
                state = unchecked(state * 1664525u + 1013904223u);
                double white = (state >> 8) / 8388608.0 - 1;
                low += (white - low) * .044;
                middle += (white - middle) * .27;
                double wave;
                if (!chain)
                {
                    double kick = 58 * t + 1.7 * (1 - Math.Exp(-74 * t));
                    wave = Math.Sin(Tau * kick) * Math.Exp(-8 * t);
                    wave += 2.5 * white * Math.Exp(-80 * t) + 3.6 * middle * Math.Exp(-17 * t);
                    wave += 3.0 * low * Math.Exp(-4.6 * t);
                    if (i >= echo) wave += samples[i - echo] * .47;
                }
                else
                {
                    double roar = (1 - Math.Exp(-2.4 * t)) * Math.Exp(-.57 * t);
                    wave = (low * 4.7 + middle * .54 + Math.Sin(Tau * (33 - 2 * t) * t) * .36) * roar;
                    for (int j = 0; j < 7; j++)
                    {
                        double d = t - j * (.147 - j * .007) - .009 * (j % 3);
                        if (d < 0 || d > .28) continue;
                        double phase = Tau * d * (1307 + (j * 97 % 340));
                        wave += (Math.Sin(phase) * .34 + Math.Sin(phase * 2.52) * .17 +
                            middle * 1.1) * Math.Exp(-26 * d) * Math.Min(1, d * 1400);
                    }
                }
                double fade = Math.Min(1, Math.Min((samples.Length - 1 - i) / (.24 * SampleRate), i / (.002 * SampleRate)));
                samples[i] = (float)(.94 * Math.Tanh(wave) * fade);
            }
            return samples;
        }
    }
}
