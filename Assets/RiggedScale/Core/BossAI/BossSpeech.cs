#if RIGGEDSCALE_COMON
using System;

namespace RiggedScale.Core
{
    // Envelope of the decoded reply, sampled on the audio source's clock. Retain
    // only 50 levels per second. No FFT, microphone or frame-by-frame allocation.
    public static class BossSpeech
    {
        public const int Window = Reaction.SampleRate / 50;

        public static float[] Measure(float[] samples)
        {
            if (samples == null || samples.Length == 0) return null;
            var levels = new float[(samples.Length+Window-1) / Window];
            float level = 0f;
            for (int n = 0; n < levels.Length; n++)
            {
                int start = n * Window, end = Math.Min(samples.Length, start + Window);
                double energy = 0;
                for (int j = start; j < end; j++) energy += samples[j] * samples[j];
                double rms = Math.Sqrt(energy / (end-start));
                float loudness = rms > .003 ? (float)Math.Min(1, Math.Sqrt(6 * (rms - .003))) : 0f;
                // Let consonants register without making the head twitch.
                level += (loudness - level) * (loudness > level ? .55f : .22f);
                levels[n] = level;
            }
            return levels;
        }

        public static float At(float[] levels, int sample)
        {
            if (levels == null || sample < 0 || sample / Window >= levels.Length) return 0;
            return levels[sample / Window];
        }
    }
}
#endif
