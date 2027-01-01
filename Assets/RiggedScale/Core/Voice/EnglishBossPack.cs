#if RIGGEDSCALE_COMON || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace RiggedScale.Core
{
    // No paths, URLs or text come from the installed index. The same ids drive
    // Korean subtitles and the five assigned English actors. A take is always
    // subject to the local cue budget, even with a malformed or stale index.
    [Serializable]
    public sealed class EnglishBossPack
    {
        public const string ScriptHash = "ff3cbff52e5537f05c754f1905e42702eb230abe0df926a96e4bcffdff153eed";
#if RIGGEDSCALE_VOICE_QA
        public const string Source = "qa-signal";
#else
        public const string Source = "navi-approved";
#endif
        public const string Folder = "EnglishBoss/";
        public const string Index = Folder + "manifest";
        public const int MaxIndex = 32768, Total = 124;

        public int schema;
        public string lang, model, cast, catalog, script, source;
        public Take[] entries;
        [NonSerialized] Dictionary<string,Take> approved;

        [Serializable]
        public sealed class Take
        {
            public string id, sha256;
            public int samples;
            public string Path => (id == BossSpeech.OpeningId ? "EnglishOpening/" : Folder) + id;
            public int Bytes => BossSpeech.HeaderBytes + samples * 2;

            internal bool Allowed()
            {
                var cue = Dialogue.Find(id);
                return cue != null && BossSpeech.CastMember(cue.Speaker) &&
                    ReactionCache.Hex(sha256,64) && samples >= 1680 && samples <= Reaction.MaxBytes / 2 &&
                    cue.Fits(samples, Reaction.SampleRate);
            }

            public byte[] Read(byte[] wave)
            {
                if (!Allowed() || wave == null || wave.Length != Bytes) return null;
                using (var hash = SHA256.Create())
                {
                    var actual = BitConverter.ToString(hash.ComputeHash(wave)).Replace("-", "").ToLowerInvariant();
                    if (!string.Equals(actual,sha256,StringComparison.Ordinal)) return null;
                }
                return ApprovedPcm(wave);
            }
        }

        public bool Validate()
        {
            approved = null;
            if (schema != 1 || lang != "en" || model != "sonic-3.6" || source != Source ||
                catalog != Dialogue.CatalogHash || cast != BossTalkConfig.EnglishRevision || script != ScriptHash ||
                entries == null || entries.Length == 0 || entries.Length > Total) return false;
            var index = new Dictionary<string,Take>(StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                if (entry == null || !entry.Allowed() || index.ContainsKey(entry.id)) return false;
                index.Add(entry.id,entry);
            }
            if (!index.ContainsKey(BossSpeech.OpeningId)) return false;
            approved = index;
            return true;
        }

        public Take Find(VoiceLine line)
        {
            if (approved == null || line == null || !approved.TryGetValue(line.Id, out var take)) return null;
            return take.id == line.Id ? take : null;
        }

        // Mirror the production hand-off: canonical PCM, a real signal, and
        // no more than 100 ms of lead-in. Do not trim the accepted performance.
        public static byte[] ApprovedPcm(byte[] wave)
        {
            var pcm = BossSpeech.OpeningPcm(wave);
            if (pcm == null) return null;
            int end = Math.Min(pcm.Length, Reaction.SampleRate / 5 + 2);
            for (int i = 0; i < end; i += 2)
                if (Math.Abs((int)unchecked((short)(pcm[i] | pcm[i+1] << 8))) >= 80) return pcm;
            return null;
        }
    }
}
#endif
