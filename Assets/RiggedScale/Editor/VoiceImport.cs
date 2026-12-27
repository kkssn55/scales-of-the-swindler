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
            if (Directory.Exists("Assets/StreamingAssets/Voice"))
                throw new BuildFailedException("Install desktop sidecars after building. Use Resources/Voice for builds.");
            if (!Directory.Exists(Pack) && !required)
            {
                Debug.Log("Voice build check: no recordings installed. Korean subtitles remain available.");
                return;
            }
            Verify();
        }

        [MenuItem("Rigged Scale/Verify Korean voice pack")]
        public static void Verify()
        {
            if (!File.Exists(Pack + "manifest.json")) throw new BuildFailedException("Missing Korean voice manifest.");
            var pack = JsonUtility.FromJson<Manifest>(File.ReadAllText(Pack + "manifest.json"));
            if (pack == null || pack.schema != 1 || pack.source != "navi" || pack.lang != "ko" ||
                pack.rate != 24000 || pack.catalog != Dialogue.CatalogHash || string.IsNullOrEmpty(pack.cast) ||
                pack.count != Dialogue.Count || pack.entries == null || pack.entries.Length != pack.count ||
                Directory.GetFiles(Pack, "*.ogg", SearchOption.AllDirectories).Length != pack.count)
                throw new BuildFailedException("Missing, test-only or stale Korean voice pack.");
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
