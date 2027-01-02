using System;
using System.IO;
using System.Security.Cryptography;
using RiggedScale.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RiggedScale.EditorTools
{
    // Long recordings must not all occupy PCM memory at startup.
    sealed class VoiceImport : AssetPostprocessor
    {
        internal const string Folder = "Assets/RiggedScale/Resources/Voice/";

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Folder, StringComparison.Ordinal)) return;
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = true;
            var settings = importer.defaultSampleSettings;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = .78f;
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
        }
    }

    // Subtitle-only development builds are valid. An explicit jury build must have a complete real pack.
    sealed class VoiceBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        const string Pack = VoiceImport.Folder;
        const string Profile = "Assets/RiggedScale/Resources/VoiceLive.json";
        const string BossProfile = "Assets/RiggedScale/Resources/BossLive.json";
        const string TalkProfile = "Assets/RiggedScale/Resources/BossTalk.json";
        const string Content = "Assets/RiggedScale/Resources/";
        const string Opening = Content + "EnglishOpening";
        const string English = Content + "EnglishBoss";

        [Serializable]
        sealed class Entry
        {
            public string id = "", file = "", sha256 = "";
            public int ms = 0;
        }

        [Serializable]
        sealed class Manifest
        {
            public string lang = "", source = "", catalog = "", cast = "";
            public int schema = 0, count = 0, rate = 0;
            public Entry[] entries = null;
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            bool required = Environment.GetEnvironmentVariable("RIGGEDSCALE_VOICE_REQUIRED") == "1";
#if RIGGEDSCALE_VOICE_QA
            if (required) throw new BuildFailedException("Remove the QA voice define for a jury build.");
#endif
#if RIGGEDSCALE_BOSS_QA
            throw new BuildFailedException("Remove the private boss probe define before building.");
#endif
            bool contest = CaptureBuild.Building == CaptureBuild.Edition.Comon;
            if (CaptureBuild.Building == CaptureBuild.Edition.Rehearsal && required)
                throw new BuildFailedException("A local rehearsal cannot be used as a jury build.");
            if (File.Exists(BossProfile))
                throw new BuildFailedException("Remove the old automatic BossLive.json profile.");
            if (!contest && (File.Exists(TalkProfile) || File.Exists(Profile)))
                throw new BuildFailedException("Real-time profiles belong only in the COM:ON build.");
            if (contest && required && !File.Exists(TalkProfile))
                throw new BuildFailedException("A COM:ON jury build requires the English BossTalk.json profile.");
            if (File.Exists(TalkProfile))
            {
                if (new FileInfo(TalkProfile).Length > 1024 || File.Exists(Profile))
                    throw new BuildFailedException("Use only the public BossTalk.json profile for contest dialogue.");
                string text = File.ReadAllText(TalkProfile);
                var config = JsonUtility.FromJson<BossTalkConfig>(text);
                if (config == null || !config.Matches(text) || !config.English)
                    throw new BuildFailedException("Invalid or outdated English BossTalk.json. Regenerate the public profile.");
                if (required && !config.HasDeploymentAddress())
                    throw new BuildFailedException("The COM:ON jury build cannot use a local or example address.");
            }
            bool standard = CaptureBuild.Building == CaptureBuild.Edition.Standard;
            bool hasEnglish = ContainsTakes(Opening) || ContainsTakes(English);
            // An existing contest pack cannot spill into a default build by accident.
            if (!contest && hasEnglish && !(standard && required))
                throw new BuildFailedException("Remove private recordings or explicitly select a voiced standard build.");
            if (Directory.Exists("Assets/StreamingAssets/EnglishOpening") || Directory.Exists("Assets/StreamingAssets/EnglishBoss") ||
                Directory.Exists("Assets/StreamingAssets/Voice") || File.Exists("Assets/StreamingAssets/VoiceLive.json") ||
                File.Exists("Assets/StreamingAssets/BossLive.json") || File.Exists("Assets/StreamingAssets/BossTalk.json"))
                throw new BuildFailedException("Install desktop sidecars after building. Use the approved English Resources folders for builds.");
#if RIGGEDSCALE_VOICE_QA
            if (standard)
            {
                if (Directory.Exists(Pack)) Verify();
                return;
            }
#endif
            if (ContainsTakes(Pack) || File.Exists(Profile))
                throw new BuildFailedException("Remove Resources/Voice and VoiceLive.json. Only the private legacy voice test can load them.");
            if (contest || standard && required)
            {
                if (standard && !File.Exists(Content + EnglishBossPack.Index + ".json"))
                    throw new BuildFailedException("A voiced standard build requires the approved English recording index.");
                VerifyEnglish(required);
            }
        }

        static bool ContainsTakes(string folder)
        {
            if (!Directory.Exists(folder)) return false;
            return Array.Exists(Directory.GetFiles(folder,"*",SearchOption.AllDirectories),
                file => !file.EndsWith(".meta",StringComparison.Ordinal));
        }

        [MenuItem("Rigged Scale/Verify English boss takes")]
        public static void VerifyEnglishInstall() => VerifyEnglish(true);

        static void VerifyEnglish(bool required)
        {
            const string first = Opening + "/" + BossSpeech.OpeningId + ".bytes";
            const string manifest = Content + EnglishBossPack.Index + ".json";
            if (!File.Exists(first))
            {
                if (required || ContainsTakes(English) || ContainsTakes(Opening))
                    throw new BuildFailedException("Install the approved English opening before building the jury player.");
                Debug.LogWarning("COM:ON opening missing. Development build uses foley with Korean subtitles.");
                return;
            }

            var allowed = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal) { first };
            if (ContainsTakes(English))
            {
                if (!File.Exists(manifest) || new FileInfo(manifest).Length > EnglishBossPack.MaxIndex)
                    throw new BuildFailedException("Missing or oversized English recording index.");
                var pack = JsonUtility.FromJson<EnglishBossPack>(File.ReadAllText(manifest));
                if (pack == null || !pack.Validate())
                    throw new BuildFailedException("Unapproved or stale English cast, captions or script.");
                allowed.Add(manifest);
                foreach (var take in pack.entries)
                {
                    string path = Content + take.Path + ".bytes";
                    if (!File.Exists(path) || new FileInfo(path).Length != take.Bytes || take.Read(File.ReadAllBytes(path)) == null)
                        throw new BuildFailedException("Missing, mismatched or overlong English recording: " + take.id);
                    allowed.Add(path);
                }
                Debug.Log("Verified English takes: " + pack.entries.Length + "/" + EnglishBossPack.Total);
            }
            else if (new FileInfo(first).Length > Reaction.MaxBytes + BossSpeech.HeaderBytes ||
                EnglishBossPack.ApprovedPcm(File.ReadAllBytes(first)) == null)
                throw new BuildFailedException("Invalid or delayed English opening.");

            foreach (var folder in new[] { Opening, English })
            {
                if (!Directory.Exists(folder)) continue;
                foreach (var file in Directory.GetFiles(folder,"*",SearchOption.AllDirectories))
                    if (!file.EndsWith(".meta",StringComparison.Ordinal) && !allowed.Contains(file.Replace('\\','/')))
                        throw new BuildFailedException("Unexpected file in private English recording folder.");
            }
        }

        [MenuItem("Rigged Scale/Verify Korean voice pack")]
        public static void Verify()
        {
            if (!File.Exists(Pack + "manifest.json") || new FileInfo(Pack + "manifest.json").Length >= 512 * 1024)
                throw new BuildFailedException("Missing or invalid Korean voice manifest.");
            foreach (string file in Directory.GetFiles(Pack, "*", SearchOption.AllDirectories))
            {
                string rel = file.Replace('\\', '/');
                if (rel != Pack + "manifest.json" && !rel.EndsWith(".meta", StringComparison.Ordinal) &&
                    !rel.EndsWith(".ogg", StringComparison.Ordinal))
                    throw new BuildFailedException("Unexpected file in the Korean recording directory.");
            }
            var pack = JsonUtility.FromJson<Manifest>(File.ReadAllText(Pack + "manifest.json"));
            if (pack == null || pack.schema != 1 || pack.source != "navi" || pack.lang != "ko" ||
                pack.rate != 24000 || pack.catalog != Dialogue.CatalogHash || !Dialogue.HasAssignedCast(pack.cast) ||
                pack.count != Dialogue.Count || pack.entries == null || pack.entries.Length != pack.count ||
                Directory.GetFiles(Pack, "*.ogg", SearchOption.AllDirectories).Length != pack.count)
                throw new BuildFailedException("Missing, test-only or stale Korean voice pack.");
            if (File.Exists(TalkProfile))
                throw new BuildFailedException("Do not mix a Korean pack with the English COM:ON profile.");
            if (File.Exists(Profile))
            {
                if (new FileInfo(Profile).Length > 2048)
                    throw new BuildFailedException("Use the generated public VoiceLive.json only.");
                string config = File.ReadAllText(Profile);
                var live = JsonUtility.FromJson<ReactionConfig>(config);
                if (live == null || !live.Matches(config, pack.cast))
                    throw new BuildFailedException("Unexpected fields, stale template or wrong cast in VoiceLive.json.");
            }
            using (var hash = SHA256.Create())
            for (int i = 0; i < pack.count; i++)
            {
                var line = Dialogue.At(i);
                var entry = pack.entries[i];
                string file = "ko/" + line.Speaker + "/" + line.Id + ".ogg";
                string path = Pack + file;
                if (entry == null || entry.id != line.Id || entry.file != file || entry.ms < 70 ||
                    entry.ms > (line.LimitMs == 0 ? 20000 : line.LimitMs) || !File.Exists(path))
                    throw new BuildFailedException("Incorrect Korean recording: " + file);
                string sha;
                using (var stream = File.OpenRead(path))
                    sha = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (sha != entry.sha256 || !clip || clip.channels != 1 || !line.Fits(clip.samples, clip.frequency))
                    throw new BuildFailedException("Bad Korean audio import: " + file);
            }
            Debug.Log("Voice build check: " + pack.count + " Korean recordings, catalog " + pack.catalog);
        }
    }
}
