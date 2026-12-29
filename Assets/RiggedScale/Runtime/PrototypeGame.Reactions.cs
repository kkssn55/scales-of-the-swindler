#if (RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL) || RIGGEDSCALE_VOICE_QA
using System;
using System.IO;
using System.Text;
using RiggedScale.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        const string VoiceInstallKey = "RiggedScale.Voice.Install.1";
        readonly ReactionGate reactionGate = new ReactionGate();
        ReactionCache reactionCache;
        ReactionConfig live;
        VoiceLine awaitingConfirmation;
        VoicePost pendingReaction;
        string installation, cacheKey;
        byte[] cacheWrite;
        double reactionStart, retryAfter;
        bool late;

        static string VoicePlatform()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return "webgl";
#elif UNITY_STANDALONE_WIN
            return "windows";
#elif UNITY_STANDALONE_OSX
            return "macos";
#elif UNITY_STANDALONE_LINUX
            return "linux";
#elif UNITY_ANDROID
            return "android";
#elif UNITY_IOS
            return "ios";
#else
            return null;
#endif
        }

        void ConfigureReactions()
        {
            // Local metadata only. No probe, consent prompt, install id or connection on startup.
            view.liveAvailable = false;
            if (!fresh || view.bossAvailable || !view.voiceReady || string.IsNullOrEmpty(VoicePlatform())) return;
            try
            {
                var asset = Resources.Load<TextAsset>("VoiceLive");
                string json = asset == null ? null : asset.text;
#if UNITY_STANDALONE || UNITY_EDITOR
                if (json == null && localPack)
                {
                    string path = Path.Combine(Application.streamingAssetsPath, "VoiceLive.json");
                    var file = new FileInfo(path);
                    if (file.Exists && file.Length < 2048) json = File.ReadAllText(path);
                }
#endif
                if (string.IsNullOrEmpty(json) || json.Length > 2048) return;
                live = JsonUtility.FromJson<ReactionConfig>(json);
                if (live == null || !live.Matches(json, packCast)) return;
                reactionCache = new ReactionCache(Application.persistentDataPath);
                view.liveAvailable = true;
            }
            catch (Exception) { view.liveAvailable = false; }
        }

        string Installation()
        {
            if (installation != null) return installation;
            string value = PlayerPrefs.GetString(VoiceInstallKey, "");
            if (!ReactionCache.Hex(value, 32))
            {
                value = Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString(VoiceInstallKey, value);
                PlayerPrefs.Save();
            }
            installation = value;
            return value;
        }

        bool TryReaction(VoiceLine line, int serial)
        {
            if (!view.liveAvailable || !view.voice.Online || !VoicePermitted(serial) ||
                !Reaction.Eligible(rc, line)) return false;
            awaitingConfirmation = line;
            return true;
        }

        void StopReaction()
        {
            awaitingConfirmation = null;
            if (pendingReaction != null)
            {
                try { pendingReaction.Dispose(); }
                catch (Exception) { /* Closing a failed request never blocks a scene change. */ }
                pendingReaction = null;
            }
        }

        void LiveLog(string status, double started)
        {
            if (logVoice) Debug.Log("VOICE|live|" + Time.frameCount + "|" + rc.DealNumber + "|" +
                status + "|" + Math.Round((VoiceNow - started) * 1000) + "|" + voiceSerial);
        }

        void FileFallback(string reason, bool temporaryFailure)
        {
            StopReaction();
            LiveLog(reason, reactionStart);
            if (temporaryFailure) retryAfter = VoiceNow + 60;
            if (!VoicePermitted(voiceSerial) || !Reaction.OnTime(VoiceNow - reactionStart)) return;
            // File I/O is asynchronous too. Preserve the numeric caption unless the replacement
            // actually starts inside the original deadline. Ordinary offline cues have no deadline.
            if (view.voiceReady)
                StartCoroutine(PlayRecording(view.spoken, voiceSerial, view.spokenText == null ? -1 : reactionStart));
        }

        void TickReaction()
        {
            if (awaitingConfirmation == null && pendingReaction == null) return;
            if (!VoicePermitted(voiceSerial) || !view.liveAvailable || !view.voice.Online)
            {
                StopReaction();
                return;
            }
            try
            {
                if (awaitingConfirmation != null)
                {
                    var line = awaitingConfirmation;
                    if (rc.State == DealState.CollapseJudge && rc.Result != null && !rc.Result.committed) return;
                    awaitingConfirmation = null;
                    reactionStart = VoiceNow;
                    if (!reactionGate.TryClaim(rc, line, out Reaction choice))
                    {
                        // Quick confirm can already be on the loot screen. Never send from maintenance.
                        FileFallback("file", false);
                        return;
                    }
                    late = false;
                    view.spokenText = choice.Caption; // Before disk access, connectivity checks and SendWebRequest.
                    director.Extend(voiceSerial, Math.Max(3.8f, .12f * choice.Caption.Length + .8f));
                    LiveLog("caption-" + choice.Id, reactionStart);
                    cacheKey = ReactionCache.Key(live.revision, choice);
                    byte[] saved = reactionCache.Load(cacheKey);
                    if (saved != null)
                    {
                        DeliverPcm(saved, "local");
                        return;
                    }
                    if (VoiceNow < retryAfter || Application.internetReachability == NetworkReachability.NotReachable)
                    {
                        FileFallback("offline", false);
                        return;
                    }
                    if (!Reaction.OnTime(VoiceNow - reactionStart)) { LiveLog("late", reactionStart); return; }
                    pendingReaction = OpenPost(choice.Body, Installation());
                }
                if (pendingReaction == null) return;
                // A late response may only fill the cache. A previous scene is never allowed to speak.
                if (rc.State != DealState.CollapseJudge && rc.State != DealState.ActSettlement)
                {
                    StopReaction();
                    return;
                }
                if (!late && !Reaction.OnTime(VoiceNow - reactionStart))
                {
                    late = true;
                    LiveLog("late", reactionStart);
                }
                if (pendingReaction.TooLarge || (!pendingReaction.Done && VoiceNow - reactionStart > 8))
                {
                    FileFallback("discard", true);
                    return;
                }
                if (!pendingReaction.Done) return;
                string src = pendingReaction.Source;
                byte[] data = pendingReaction.Audio(live.revision);
                StopReaction();
                if (!Reaction.ValidPcm(data)) { FileFallback("unavailable", true); return; }
                if (!late) DeliverPcm(data, src);
                // Even a slow disk should never spend the remaining time before AudioSource.Play.
                cacheWrite = data;
            }
            catch (Exception)
            {
                // Provider failures and unavailable storage are presentation details, never game errors.
                FileFallback("unavailable", true);
            }
        }

        void SaveReaction()
        {
            if (cacheWrite == null) return;
            var data = cacheWrite;
            cacheWrite = null;
            if (reactionCache.Store(cacheKey, data)) LiveLog("cached", reactionStart);
        }

        void DeliverPcm(byte[] bytes, string source)
        {
            if (!Reaction.OnTime(VoiceNow - reactionStart)) { LiveLog("late", reactionStart); return; }
            var values = Reaction.Decode(bytes);
            if (values == null) { FileFallback("invalid", true); return; }
            AudioClip audio = AudioClip.Create("Numeric reaction", values.Length, 1, Reaction.SampleRate, false);
            if (audio == null || !audio.SetData(values, 0))
            {
                if (audio != null) Destroy(audio);
                FileFallback("decode", false);
                return;
            }
            QueueVoice(view.spoken, voiceSerial, audio, true, source, reactionStart);
        }

        interface VoicePost : IDisposable
        {
            bool Done { get; }
            bool TooLarge { get; }
            string Source { get; }
            byte[] Audio(string revision);
        }

        VoicePost OpenPost(string body, string device)
        {
#if RIGGEDSCALE_VOICE_QA
            VoicePost simulated = null;
            SimulatePost(body, ref simulated);
            if (simulated != null) return simulated;
#endif
            return new WebVoicePost(live, body, device);
        }

#if RIGGEDSCALE_VOICE_QA
        partial void SimulatePost(string body, ref VoicePost simulated);
#endif

        sealed class WebVoicePost : VoicePost
        {
            readonly UnityWebRequest request;

            public WebVoicePost(ReactionConfig config, string body, string device)
            {
                request = new UnityWebRequest(config.endpoint, "POST");
                try
                {
                    request.timeout = 8;
                    request.redirectLimit = 0;
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("X-RS-Language", "ko");
                    request.SetRequestHeader("X-RS-Device", device);
                    request.SetRequestHeader("X-RS-Platform", VoicePlatform());
                    request.SetRequestHeader("X-RS-Build", config.build);
                    request.SetRequestHeader("X-RS-Revision", config.revision);
                    request.SendWebRequest();
                }
                catch { request.Dispose(); throw; }
            }

            public bool Done => request.isDone;
            public bool TooLarge => request.downloadedBytes > Reaction.MaxBytes;
            public string Source => request.GetResponseHeader("X-RS-Cache") == "hit" ? "edge" : "origin";

            public byte[] Audio(string revision)
            {
                if (request.result != UnityWebRequest.Result.Success || request.responseCode != 200 || TooLarge ||
                    request.GetResponseHeader("X-RS-Revision") != revision ||
                    request.GetResponseHeader("Content-Type") != "application/octet-stream") return null;
                return request.downloadHandler.data;
            }

            public void Dispose()
            {
                if (!request.isDone) request.Abort();
                request.Dispose();
            }
        }
    }
}
#else
namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        // The standalone game and local rehearsal contain no live reaction transport.
        void ConfigureReactions() { view.liveAvailable = false; }
        bool TryReaction(Core.VoiceLine line, int serial) => false;
        void StopReaction() { }
        void TickReaction() { }
        void SaveReaction() { }
        void LiveLog(string status, double started) { }
    }
}
#endif
