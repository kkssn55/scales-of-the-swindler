using System;

namespace RiggedScale.Core
{
    // Envelope of the decoded reply, sampled on the audio source's clock. Retain
    // only 50 levels per second. No FFT, microphone or frame-by-frame allocation.
    public static class BossSpeech
    {
        public const int Window = Reaction.SampleRate / 50;
        public const int MaxPcmBytes = Reaction.SampleRate * 4 * 2;
        public const int HeaderBytes = 44;
        static readonly string[] Cast = { "lender", "appraiser", "captain", "zealot", "devil" };

        public static bool CastMember(string speaker) => Array.IndexOf(Cast, speaker) >= 0;

#if RIGGEDSCALE_COMON || UNITY_EDITOR
        // Echo only the approved, short spoken reply. Never send a player claim or
        // a Korean subtitle for synthesis. The server checks both fields against the cue.
        public static string Body(int act, string line)
        {
            if (act < 1 || act > Cast.Length || string.IsNullOrEmpty(line) ||
                line.Length > 60 || line[0] == ' ' || line[line.Length-1] == ' ') return null;
            int words = 1;
            bool alpha = false, space = false;
            foreach (char c in line)
            {
                if (c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z') alpha = true;
                else if (!(c >= '0' && c <= '9') && " ,.!?'%-".IndexOf(c) < 0) return null;
                if (c == ' ' && !space && ++words > 9) return null;
                space = c == ' ';
            }
            return alpha ? "{\"boss\":\"" + Cast[act-1] + "\",\"text\":\"" + line + "\"}" : null;
        }

        // The proxy flattens optional RIFF chunks. Fail closed on any other layout
        // so a WAV header, compressed bytes or a different sample rate can never play.
        public static byte[] Pcm(byte[] wav) => ReadWave(wav, MaxPcmBytes);

#endif
        // The pre-recorded introduction precedes the deal. Its longer limit must
        // never affect the four-second ceiling for live decisions.
        public const string OpeningId = "lender_intro_first";
        public static byte[] OpeningPcm(byte[] wav) => ReadWave(wav, Reaction.MaxBytes);

        static byte[] ReadWave(byte[] wav, int maxBytes)
        {
            if (wav == null || wav.Length <= HeaderBytes || wav.Length > HeaderBytes + maxBytes) return null;
            int n = wav.Length - HeaderBytes;
            int At32(int p) => wav[p] | wav[p+1]<<8 | wav[p+2]<<16 | wav[p+3]<<24;
            if (At32(0) != 0x46464952 || At32(4) != wav.Length - 8 || At32(8) != 0x45564157 ||
                At32(12) != 0x20746d66 || At32(16) != 16 || At32(20) != 0x00010001 ||
                At32(24) != Reaction.SampleRate || At32(28) != Reaction.SampleRate*2 ||
                At32(32) != 0x00100002 || At32(36) != 0x61746164 || At32(40) != n) return null;
            var pcm = new byte[n];
            Buffer.BlockCopy(wav, HeaderBytes, pcm, 0, n);
            return Reaction.ValidPcm(pcm) ? pcm : null;
        }

#if RIGGEDSCALE_COMON || UNITY_EDITOR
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
#endif
    }
}
