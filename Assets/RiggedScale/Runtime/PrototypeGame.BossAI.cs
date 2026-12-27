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
        const string BossPreference = "RiggedScale.Boss.OptIn.1";
        const int BossAudioBytes = Reaction.SampleRate * 4 * 2;
        readonly BossExchange exchange = new BossExchange();
        BossConfig bossConfig;
        BossPost bossPost;
        int bossFileSerial = -1, bossSerial, bossDeal;
        bool bossAudio, logBoss;
        double bossStart;

        bool BossEnabled => view.bossAvailable && view.voice.Online && rc != null && rc.Rush == null &&
            !replaying && !view.atDoor && !view.route;

        void ConfigureBoss()
        {
            view.bossAvailable = false;
            logBoss = Array.IndexOf(Environment.GetCommandLineArgs(), "-rs-boss-log") >= 0;
            if (!fresh || string.IsNullOrEmpty(VoicePlatform())) return;
            try
            {
                var asset = Resources.Load<TextAsset>("BossLive");
                string json = asset == null ? null : asset.text;
#if UNITY_STANDALONE || UNITY_EDITOR
                if (json == null)
                {
                    var file = new FileInfo(Path.Combine(Application.streamingAssetsPath, "BossLive.json"));
                    if (file.Exists && file.Length <= 1024) json = File.ReadAllText(file.FullName);
                }
#endif
                if (string.IsNullOrEmpty(json) || json.Length > 1024) return;
                var c = JsonUtility.FromJson<BossConfig>(json);
                if (c == null || !c.Matches(json)) return;
                // Consent to the old numeric-only reaction feature never opts a player into AI.
                if (view.voice.Online && PlayerPrefs.GetInt(BossPreference, 0) != 1) view.voice.ToggleOnline();
                bossConfig = c;
                view.bossAvailable = true;
            }
            catch (Exception) { view.bossAvailable = false; }
        }

        void BossLog(string message)
        {
            if (logBoss) Debug.Log("BOSS|" + Time.frameCount + "|" + bossDeal + "|" + message + "|" +
                Math.Round((VoiceNow - bossStart) * 1000));
        }

        void StopBoss()
        {
            exchange.Cancel();
            if (bossPost == null) return;
            try { bossPost.Dispose(); }
            catch (Exception) { /* No failed transfer can hold the player on the result screen. */ }
            bossPost = null;
        }

        void BossFallback()
        {
            int serial = bossFileSerial;
            bossFileSerial = -1;
            if (serial < 0 || serial != voiceSerial || view.spoken?.Category != "judge") return;
            view.spokenText = null;
            if (view.voiceReady && VoicePermitted(serial))
                StartCoroutine(PlayRecording(view.spoken, serial));
        }

        string BossRevision => view.liveAvailable && live != null && bossConfig.build == live.build &&
            live.endpoint == bossConfig.endpoint.Substring(0, bossConfig.endpoint.Length - 4) + "voice" &&
            VoicePermitted(bossSerial) ? live.revision : null;

        void TickBoss()
        {
            if (!view.bossAvailable || rc == null) return;
            bool online = BossEnabled && !view.unfocused && !view.coinBook && !rc.InFall;
            try
            {
                if (bossPost != null && (!online || rc.DealNumber != bossDeal ||
                    rc.State == DealState.Countdown || rc.State == DealState.DealIntro ||
                    rc.State == DealState.Placement || (bossAudio && !VoicePermitted(bossSerial))))
                    StopBoss();

                // Visit even if opted out. Turning the option on after committing a deal must
                // never send a past verdict, and a muted player can still see a new offer.
                if (exchange.TryOpen(rc, online, VoiceNow, out var snapshot))
                {
                    bossStart = VoiceNow;
                    bossSerial = bossFileSerial;
                    bossDeal = snapshot.DealIndex;
                    bossAudio = false;
                    if (Application.internetReachability == NetworkReachability.NotReachable)
                    {
                        StopBoss();
                        BossFallback();
                        return;
                    }
                    bossPost = BeginBossPost(snapshot.ToJson(), null);
                    if (logBoss) BossLog("request|" + snapshot.BossId + "|" + snapshot.LastOutcome);
                }

                if (bossPost == null)
                {
                    if (bossFileSerial >= 0 && (!online || rc.Result == null || rc.Result.committed))
                        BossFallback();
                    return;
                }
                if (!Reaction.OnTime(VoiceNow - bossStart) || (!bossAudio && !exchange.Current(rc, VoiceNow)) ||
                    bossPost.TooLarge)
                {
                    BossLog("discard");
                    StopBoss();
                    BossFallback();
                    return;
                }
                if (!bossPost.Done) return;
                if (bossAudio)
                {
                    var bytes = bossPost.Sound(BossRevision);
                    StopBoss();
                    if (bytes == null || bytes.Length > BossAudioBytes || !Reaction.OnTime(VoiceNow - bossStart)) return;
                    var samples = Reaction.Decode(bytes);
                    if (samples == null) return;
                    var clip = AudioClip.Create("Boss response", samples.Length, 1, Reaction.SampleRate, false);
                    if (clip == null) return;
                    if (!clip.SetData(samples, 0)) { Destroy(clip); return; }
                    QueueVoice(view.spoken, bossSerial, clip, true, "boss", bossStart);
                    return;
                }

                string json = bossPost.Result(out bool file, out string cue);
                bool accepted = exchange.TryAccept(rc, VoiceNow, json, file, out var terms, out var caption);
                StopBoss();
                if (logBoss) BossLog(!accepted ? "fallback" : "accepted|" + terms.Action.Type + "|" +
                    terms.Action.Magnitude + "|" + (rc.HasNextDeal ? rc.NextPromisedGold : 0) + "|" +
                    (caption == null ? "file" : "caption"));
                if (!accepted || caption == null) { BossFallback(); return; }
                bossFileSerial = -1;
                if (bossSerial < 0 || bossSerial != voiceSerial || view.spoken?.Category != "judge") return;
                view.spokenText = caption;
                director.Extend(bossSerial, Math.Max(4.1f, .12f * caption.Length + .8f));
                // Verdict + subtitle have already succeeded. Missing or invalid audio is silent.
                if (ReactionCache.Hex(cue, 32) && BossRevision != null && Reaction.OnTime(VoiceNow - bossStart))
                {
                    bossAudio = true;
                    bossPost = BeginBossPost(null, cue);
                }
            }
            catch (Exception)
            {
                BossLog("unavailable");
                StopBoss();
                BossFallback();
            }
        }

        interface BossPost : IDisposable
        {
            bool Done { get; }
            bool TooLarge { get; }
            string Result(out bool file, out string cue);
            byte[] Sound(string revision);
        }

        BossPost BeginBossPost(string body, string cue)
        {
#if RIGGEDSCALE_BOSS_QA
            BossPost local = null;
            LocalBossProbe(body, cue, ref local);
            if (local != null) return local;
#endif
            return new WebBossPost(bossConfig, body, Installation(), BossRevision, cue);
        }

#if RIGGEDSCALE_BOSS_QA
        partial void LocalBossProbe(string body, string cue, ref BossPost post);
#endif

        sealed class WebBossPost : BossPost
        {
            readonly UnityWebRequest request;
            readonly bool audio;

            public WebBossPost(BossConfig config, string body, string device, string revision, string cue)
            {
                audio = cue != null;
                request = new UnityWebRequest(config.endpoint + (audio ? "/voice" : ""), "POST");
                try
                {
                    request.timeout = 3;
                    request.redirectLimit = 0;
                    if (!audio) request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("X-RS-Language", "ko");
                    request.SetRequestHeader("X-RS-Device", device);
                    request.SetRequestHeader("X-RS-Platform", VoicePlatform());
                    request.SetRequestHeader("X-RS-Build", config.build);
                    if (revision != null) request.SetRequestHeader("X-RS-Revision", revision);
                    if (audio) request.SetRequestHeader("X-RS-Cue", cue);
                    request.SendWebRequest();
                }
                catch { request.Dispose(); throw; }
            }

            public bool Done => request.isDone;
            public bool TooLarge => request.downloadedBytes > (ulong)(audio ? BossAudioBytes : BossDecision.MaxBytes);
            bool Ok => request.result == UnityWebRequest.Result.Success && request.responseCode == 200 && !TooLarge;

            public string Result(out bool file, out string cue)
            {
                file = request.GetResponseHeader("X-RS-Fallback") == "file";
                cue = request.GetResponseHeader("X-RS-Cue");
                if (audio || !Ok) return null;
                string mime = request.GetResponseHeader("Content-Type");
                if (mime == null || !string.Equals(mime.Split(';')[0].Trim(), "application/json",
                    StringComparison.OrdinalIgnoreCase)) return null;
                byte[] data = request.downloadHandler.data;
                if (data == null || data.Length > BossDecision.MaxBytes) return null;
                return new UTF8Encoding(false, true).GetString(data);
            }

            public byte[] Sound(string revision)
            {
                if (!audio || !Ok || string.IsNullOrEmpty(revision) ||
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
