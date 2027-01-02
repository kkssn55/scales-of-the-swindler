#if !RIGGEDSCALE_COMON_REHEARSAL && (RIGGEDSCALE_COMON || !RIGGEDSCALE_VOICE_QA)
#define RS_FIXED_ENGLISH
#elif RIGGEDSCALE_VOICE_QA && !RIGGEDSCALE_COMON
#define RS_LEGACY_VOICE_TEST
#endif
using System;
using System.Collections;
using System.IO;
using RiggedScale.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        public const string VoiceKey = "RiggedScale.Voice.ko.1";
        static double VoiceNow => Time.realtimeSinceStartupAsDouble;
        readonly VoiceDirector director = new VoiceDirector();
        AudioSource dialogueSource;
        bool voicePaused, logVoice, ownsVoiceClip;
#if RIGGEDSCALE_VOICE_QA || (RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL)
#if RS_LEGACY_VOICE_TEST || UNITY_STANDALONE || UNITY_EDITOR
        bool localPack = false;
#endif
        string packCast = null;
#endif
        int voiceSerial = -1;
        float voiceDip = 1f;
        UnityWebRequest pendingFile;
        VoiceLine queuedLine;
        AudioClip queuedClip;
        string queuedSource;
        int queuedSerial;
        bool queuedTemporary;
        double queuedStart = -1;

        public VoiceLine CurrentLine => director.Current;
        public bool Speaking => dialogueSource != null && dialogueSource.isPlaying;
        public float VoiceMix => voiceDip;

#if RS_LEGACY_VOICE_TEST
        [Serializable]
        sealed class PackHeader
        {
            public int schema = 0, count = 0, rate = 0;
            public string source = "", lang = "", catalog = "", cast = "";
            public bool Matches()
            {
                bool valid = source == "navi" && Dialogue.HasAssignedCast(cast);
                valid |= source == "qa";
                return valid && schema == 1 && rate == 24000 && count == Dialogue.Count && lang == "ko" && catalog == Dialogue.CatalogHash;
            }
        }

#endif
#if RS_FIXED_ENGLISH
        AudioClip englishOpening;

        // No HTTP, disk access, decoding or clip creation in the click callback.
        // This fixed English recording is supplied privately with the jury build.
        void PreloadEnglishOpening()
        {
            AudioClip clip = null;
            try
            {
                const string path = "EnglishOpening/" + BossSpeech.OpeningId;
                var resource = Resources.Load<TextAsset>(path);
                var index = Resources.Load<TextAsset>(EnglishBossPack.Index);
                byte[] wav = resource != null ? resource.bytes : null;
                string json = index != null ? index.text : null;
#if UNITY_STANDALONE && !UNITY_EDITOR
                // Never combine the opening of one cast with entries from another build.
                if (resource == null && index == null)
                {
                    var file = new FileInfo(Path.Combine(Application.streamingAssetsPath, path + ".bytes"));
                    if (file.Exists && file.Length <= BossSpeech.HeaderBytes + Reaction.MaxBytes)
                        wav = File.ReadAllBytes(file.FullName);
                    var manifest = new FileInfo(Path.Combine(Application.streamingAssetsPath, EnglishBossPack.Index + ".json"));
                    if (manifest.Exists)
                    {
                        if (manifest.Length > EnglishBossPack.MaxIndex) return;
                        json = File.ReadAllText(manifest.FullName);
                        desktopEnglish = true;
                    }
                }
#endif
                var pack = json == null ? null : ReadEnglishIndex(json);
#if RIGGEDSCALE_COMON
                if (json != null && pack == null) return;
#else
                // Public play accepts only an indexed take matching this script.
                // An unlabelled opening is for private contest review only.
                if (pack == null) return;
#endif
                var opening = pack?.Find(Dialogue.Find(BossSpeech.OpeningId));
                var samples = Reaction.Decode(opening == null ? EnglishBossPack.ApprovedPcm(wav) : opening.Read(wav));
                if (samples == null) return;
                clip = AudioClip.Create(BossSpeech.OpeningId, samples.Length, 1, Reaction.SampleRate, false);
                if (clip == null || !clip.SetData(samples, 0)) return;
                englishOpening = clip;
                director.EnglishRecordings = pack;
                view.englishTakes = pack?.entries.Length ?? 1;
                if (logVoice) Debug.Log("VOICE|english-index|" + view.englishTakes + "|" + (pack?.source ?? "opening-only"));
            }
            catch (Exception e)
            {
                if (logVoice) Debug.Log("VOICE|opening-error|" + e.GetType().Name);
            }
            finally
            {
                if (clip != null && clip != englishOpening) Destroy(clip);
                if (logVoice) Debug.Log("VOICE|opening|" + (englishOpening != null ? "ready" : "caption-only"));
            }
        }
#endif

        void BuildVoices()
        {
            dialogueSource = Source("Boss dialogue");
            dialogueSource.priority = 32;
            view.voice = VoiceSettings.Read(fresh ? PlayerPrefs.GetInt(VoiceKey, 0) : 0);
            logVoice = Array.IndexOf(Environment.GetCommandLineArgs(), "-rs-voice-log") >= 0;
#if RS_LEGACY_VOICE_TEST
            LoadRecordings();
#else
            // Korean captions stay available even without a compatible English pack.
            view.voiceReady = false;
            if (logVoice) Debug.Log("VOICE|pack|subtitles|resources|" + Dialogue.CatalogHash);
#if RS_FIXED_ENGLISH
            PreloadEnglishOpening();
#endif
#endif
#if RIGGEDSCALE_COMON
            ConfigureBoss();
#else
            view.bossAvailable = false;
#endif
            ConfigureReactions();
        }

#if RS_LEGACY_VOICE_TEST
        void LoadRecordings()
        {
            localPack = false;
            try
            {
                var manifest = Resources.Load<TextAsset>("Voice/manifest");
                string json = manifest != null ? manifest.text : null;
#if UNITY_STANDALONE || UNITY_EDITOR
                // A private desktop installation may receive recordings after the executable is built.
                // Never use an HTTP fallback or a filename supplied by a server.
                if (manifest == null)
                {
                    string path = Path.Combine(Application.streamingAssetsPath, "Voice", "manifest.json");
                    var file = new FileInfo(path);
                    if (file.Exists && file.Length < 512 * 1024)
                    {
                        json = File.ReadAllText(path);
                        localPack = true;
                    }
                }
#endif
                var pack = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<PackHeader>(json);
                view.voiceReady = pack != null && pack.Matches();
                packCast = view.voiceReady ? pack.cast : null;
                if (logVoice) Debug.Log("VOICE|pack|" + (view.voiceReady ? pack.source : "subtitles") +
                    "|" + (localPack ? "installed" : "resources") + "|" + Dialogue.CatalogHash);
            }
            catch (Exception e)
            {
                view.voiceReady = false;
                if (logVoice) Debug.Log("VOICE|pack|subtitles|" + e.GetType().Name);
            }
        }

#endif
        bool VoiceControl(HudHit hit)
        {
            if (!pause.IsPaused || !hit.on) return false;
            switch (hit.act)
            {
                case HudAct.VoicePanel:
                    view.voicePanel = !view.voicePanel;
                    return true;
                case HudAct.VoiceLevel:
                    if (!view.voicePanel) return false;
                    view.voice.SetLevel(hit.a);
                    break;
                case HudAct.VoiceMute:
                    if (!view.voicePanel) return false;
                    view.voice.ToggleMute();
                    break;
                case HudAct.VoiceOnline:
                    if (!view.voicePanel || !(view.liveAvailable || view.bossAvailable)) return false;
                    view.voice.ToggleOnline();
#if RIGGEDSCALE_COMON
                    if (view.bossAvailable)
                    {
                        talkUndecided = false;
                        if (!view.voice.Online)
                        {
                            StopBoss();
                            rc?.Table?.SwitchToChoices();
                        }
                    }
#endif
                    break;
                default: return false;
            }
            if (fresh) SaveChanges(() =>
            {
                PlayerPrefs.SetInt(VoiceKey, view.voice.Packed);
#if RIGGEDSCALE_COMON
                if (view.bossAvailable) PlayerPrefs.SetInt(BossPreference, view.voice.Online ? 1 : 0);
#endif
            });
            if (!view.voice.Online || view.voice.Gain == 0f) StopReaction();
            if (logVoice) Debug.Log("VOICE|options|" + view.voice.Packed);
            return true;
        }

        bool VoicePermitted(int serial)
        {
            return this != null && isActiveAndEnabled && voiceSerial == serial && director.Serial == serial
                && director.Current != null && !view.atDoor && !replaying && !pause.IsPaused && !view.route &&
                !view.coinBook && !rc.InFall && view.voice.Gain > 0f && sound.Effective > 0f &&
                director.Current.Allowed(rc.State, rc.Phase);
        }

        void ReleaseDialogue()
        {
            ClearQueue();
            if (pendingFile != null)
            {
                pendingFile.Abort();
                pendingFile = null;
            }
            if (dialogueSource == null) return;
            dialogueSource.Stop();
            var clip = dialogueSource.clip;
            dialogueSource.clip = null;
            if (ownsVoiceClip && clip != null) Destroy(clip);
            ownsVoiceClip = voicePaused = false;
        }

        void EndVoices()
        {
            director.Cancel();
#if RIGGEDSCALE_COMON
            StopBoss();
#endif
            StopReaction();
            ReleaseDialogue();
            view.spoken = null;
            view.spokenText = null;
            voiceSerial = -1;
            voiceDip = 1f;
            if (worldSource != null) worldSource.volume = 1f;
            foreach (var src in tuned) if (src != null) src.volume = 1f;
        }

        void SyncVoices(float dt)
        {
            if (dialogueSource == null) return;
#if RIGGEDSCALE_COMON
            if (AtBoss) { MixDialogue(); return; }
#endif
            if (pause.IsPaused)
            {
                if (!voicePaused && Speaking)
                {
                    dialogueSource.Pause();
                    voicePaused = true;
                }
                StopReaction();
                return;
            }
            if (voicePaused)
            {
                voicePaused = false;
                if (VoicePermitted(voiceSerial)) dialogueSource.UnPause();
                else ReleaseDialogue();
            }
#if RS_FIXED_ENGLISH
            PrepareEnglishClips();
#endif
            director.Tick(view, dt);
            if (director.Serial != voiceSerial)
            {
                StopReaction();
                ReleaseDialogue();
                voiceSerial = director.Serial;
                view.spoken = director.Current;
                view.spokenText = null;
                if (view.spoken != null)
                {
                    if (logVoice) Debug.Log("VOICE|caption|" + Time.frameCount + "|" + rc.DealNumber + "|" +
                        rc.State + "|" + rc.Phase + "|" + voiceSerial + "|" + view.spoken.Id);
                    if (VoicePermitted(voiceSerial))
                    {
#if RS_FIXED_ENGLISH
                        if (englishOpening != null && view.spoken.Id == BossSpeech.OpeningId)
                            PlayVoice(view.spoken, voiceSerial, englishOpening, false, "english-intro");
                        else if (view.spoken.LimitMs > 0)
                            PlayShortEnglish(view.spoken,voiceSerial);
                        else
#endif
                        if (!TryReaction(view.spoken, voiceSerial) && HasRecording(view.spoken))
                            StartCoroutine(PlayRecording(view.spoken, voiceSerial));
                    }
                }
            }
            TickReaction();
            MixDialogue();
        }

        void MixDialogue()
        {
            dialogueSource.volume = view.voice.Gain;
            // Preserve the dedicated heartbeat/rewind bus, 1 kHz filter and the stamp's silence.
            float target = Speaking && view.voice.Gain > 0f ? .68f : 1f;
            voiceDip = Mathf.MoveTowards(voiceDip, target, Mathf.Min(.1f, Time.unscaledDeltaTime) * (target < 1f ? 4f : 1.6f));
            worldSource.volume = voiceDip;
            foreach (var src in tuned) if (src != null) src.volume = voiceDip;
        }

        bool HasRecording(VoiceLine line)
        {
#if RS_FIXED_ENGLISH
            return englishFiles?.Find(line) != null;
#else
            return view.voiceReady;
#endif
        }

        IEnumerator PlayRecording(VoiceLine line, int serial, double started = -1)
        {
#if RS_FIXED_ENGLISH
            yield return PlayEnglishFile(line, serial);
#elif RS_LEGACY_VOICE_TEST
            if (!localPack)
            {
                ResourceRequest task = Resources.LoadAsync<AudioClip>(line.Resource);
                yield return task;
                if (!VoicePermitted(serial)) yield break;
                QueueVoice(line, serial, task.asset as AudioClip, false, "resources", started);
                yield break;
            }
#if UNITY_STANDALONE || UNITY_EDITOR
            string file = Path.Combine(Application.streamingAssetsPath, line.Resource + ".ogg");
            if (!File.Exists(file) || !VoicePermitted(serial)) yield break;
            using (var task = UnityWebRequestMultimedia.GetAudioClip(new Uri(file).AbsoluteUri, AudioType.OGGVORBIS))
            {
                pendingFile = task;
                yield return task.SendWebRequest();
                if (pendingFile == task) pendingFile = null;
                if (!VoicePermitted(serial) || task.result != UnityWebRequest.Result.Success) yield break;
                var clip = DownloadHandlerAudioClip.GetContent(task);
                QueueVoice(line, serial, clip, true, "installed", started);
            }
#endif
#else
            yield break;
#endif
        }

        // Unity may resume a file/web coroutine before Update processes the bell, a rewind or a pause.
        // Do not let even a single mixer buffer of stale dialogue enter the countdown.
        void QueueVoice(VoiceLine line, int serial, AudioClip clip, bool temporary, string source, double started = -1)
        {
            if (clip == null) return;
            if (!VoicePermitted(serial))
            {
                if (temporary) Destroy(clip);
                return;
            }
            ClearQueue();
            queuedClip = clip;
            queuedLine = line;
            queuedSerial = serial;
            queuedSource = source;
            queuedTemporary = temporary;
            queuedStart = started;
        }

        void ClearQueue()
        {
            if (queuedTemporary && queuedClip != null) Destroy(queuedClip);
            queuedClip = null;
            queuedLine = null;
            queuedSource = null;
            queuedTemporary = false;
            queuedStart = -1;
        }

        void LateUpdate()
        {
            PlayQueuedVoice();
            SaveReaction();
        }

        void PlayQueuedVoice()
        {
            if (queuedClip == null) return;
            if (queuedStart >= 0 && !Reaction.OnTime(VoiceNow - queuedStart))
            {
                LiveLog("late", queuedStart);
                ClearQueue();
                return;
            }
            var clip = queuedClip;
            queuedClip = null;
            PlayVoice(queuedLine, queuedSerial, clip, queuedTemporary, queuedSource);
            ClearQueue();
        }

        void PlayVoice(VoiceLine line, int serial, AudioClip clip, bool temporary, string source)
        {
            if (clip == null) return;
            if (!VoicePermitted(serial) || !line.Fits(clip.samples, clip.frequency))
            {
                if (temporary) Destroy(clip);
                return;
            }
            if (queuedStart >= 0 && (source == "installed" || source == "resources"))
                view.spokenText = null; // Match the audible recording, not the unavailable numeric response.
            ownsVoiceClip = temporary;
            dialogueSource.volume = view.voice.Gain;
            dialogueSource.clip = clip;
            director.Extend(serial, clip.length + .10f);
            dialogueSource.Play();
#if RIGGEDSCALE_COMON
            if (dialogueSource.isPlaying) director.StartedVerdict(serial);
#if !RIGGEDSCALE_COMON_REHEARSAL
            if (dialogueSource.isPlaying && talk.Visible && line == fallbackJudge) heardReply = clip;
#endif
#endif
            if (queuedStart >= 0) LiveLog("start-" + source, queuedStart);
            if (logVoice) Debug.Log("VOICE|play|" + Time.frameCount + "|" + rc.DealNumber + "|" + rc.State +
                "|" + rc.Phase + "|" + serial + "|" + line.Id + "|" + source + "|" + clip.samples + "|" +
                clip.frequency + "|" + dialogueSource.isPlaying);
        }

    }
}
