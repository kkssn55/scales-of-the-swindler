#if RIGGEDSCALE_COMON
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
        readonly BossTalk talk = new BossTalk();
#if RIGGEDSCALE_COMON_REHEARSAL
        bool AtBoss => talk.Visible;
        string ActiveMood => talk.Mood;
        bool ReadyMood => talk.Phase==TalkPhase.Answered && !talkAudio && !talk.Capped;
#else
        bool AtBoss => talk.Visible || storyOpen;
        string ActiveMood => storyOpen ? storyReply.Mood : talk.Mood;
        bool ReadyMood => !talkAudio && (storyOpen ? storyAnswered : talk.Phase==TalkPhase.Answered && !talk.Capped);
#endif
        TalkReceipt talkReceipt;
        bool logBoss, talkUndecided, talkAudio, playedTalk;
        bool interruptedJudge;
        VoiceLine fallbackJudge;
#if RIGGEDSCALE_COMON_REHEARSAL
        static float TalkLevel => 0f;
#else
        readonly TalkCampaign talkCampaign = new TalkCampaign();
        float[] talkLevels;
        bool notedPlayhead, paintedAnswer;
        AudioClip heardReply;
        bool repeatedReply;
        bool CanRepeatReply => heardReply != null && dialogueSource != null && !Speaking &&
            heardReply == dialogueSource.clip && view.voice.Gain > 0f && sound.Effective > 0f &&
            talk.BelongsTo(rc) && (playedTalk || fallbackJudge != null);

        // Only replay a sound that actually started on this slip. No second
        // request, no new answer, and no copy of the audio goes to disk.
        void RepeatReply()
        {
            if (!CanRepeatReply) return;
            dialogueSource.Stop();
            dialogueSource.Play();
            if (!Speaking) return;
            repeatedReply = true;
            pressure.BeginReply();
            notedPlayhead = false;
            if (playedTalk) BossLog("audio-replay");
        }
        // TickTalk runs before the scene cache chooses its key. The caption
        // may already have been painted with the audio request still pending.
        // Present the final status and controls on the cached frame first.
        // Keep the reaction on replay. Fast GPUs ignore still keys entirely.
        bool RefreshTalkScene { get; set; }

        void ReplyPainted(bool failed)
        {
            if (!paintedAnswer)
            {
                paintedAnswer = true;
                BossLog(failed ? "fallback-drawn" : "caption-drawn");
            }
            if (!talkAudio && (repeatedReply || !(Speaking && (playedTalk || fallbackJudge != null))))
                RefreshTalkScene = true;
        }
        float TalkLevel => playedTalk && Speaking && !view.reduceMotion ?
            BossSpeech.At(talkLevels, dialogueSource.timeSamples) : 0f;
#endif
        double talkStart, talkOpened, talkAnswered;
        string draft = "", talkError, talkQuote, draftTip;
        bool draftRisk;

        // IMGUI calls the panel several times per frame. Parse a preview only
        // on edits, and always check again against the frozen ledger on send.
        void ChangeDraft(string value)
        {
            draft = value;
            talkError = null;
            draftTip = talk.Coaching(value,out draftRisk);
        }
        bool talkFocus, talkIme;
        IMECompositionMode previousIme;
#if RIGGEDSCALE_COMON_REHEARSAL
        const string BossPreference = "RiggedScale.Rehearsal.Enabled.1";
        static bool Rehearsing => true;
#else
        const string BossPreference = "RiggedScale.Boss.Talk.Consent.English.2";
        static bool Rehearsing => false;
        BossTalkConfig bossConfig;
        BossPost bossPost;
        bool TalkAudible => bossConfig != null && bossConfig.English && dialogueSource != null && view.voice.Gain > 0f && sound.Effective > 0f;
        string BossRevision => TalkAudible ? bossConfig.revision : null;
#endif
        bool TalkAllowed => view.bossAvailable && (talkUndecided || view.voice.Online) &&
            !replaying && !demo && !view.atDoor && !view.route && !view.coinBook && !view.voicePanel &&
            !pause.IsPaused && !HoldTime && !CaptureDirector.Film && rc != null && rc.Rush == null;

        void ConfigureBoss()
        {
            view.bossAvailable = false;
            logBoss = Array.IndexOf(Environment.GetCommandLineArgs(), "-rs-boss-log") >= 0;
#if !RIGGEDSCALE_COMON_REHEARSAL && UNITY_STANDALONE
            recordReplies = logBoss && Array.IndexOf(Environment.GetCommandLineArgs(), "-rs-voice-log") >= 0 &&
                Array.IndexOf(Environment.GetCommandLineArgs(), "-rs-record-replies") >= 0;
#endif
            if (logBoss)
            {
#if RIGGEDSCALE_BOSS_QA || RIGGEDSCALE_VOICE_QA
                Debug.Log("TALK-RUN|1|fixture");
#elif RIGGEDSCALE_COMON_REHEARSAL
                Debug.Log("TALK-RUN|1|practice");
#else
                Debug.Log("TALK-RUN|1|contest");
#endif
            }
            if (!fresh || demo) return;
            try
            {
#if !RIGGEDSCALE_COMON_REHEARSAL
                if (string.IsNullOrEmpty(VoicePlatform())) return;
                var asset = Resources.Load<TextAsset>("BossTalk");
                string json = asset == null ? null : asset.text;
#if UNITY_STANDALONE || UNITY_EDITOR
                if (json == null)
                {
                    var file = new FileInfo(Path.Combine(Application.streamingAssetsPath, "BossTalk.json"));
                    if (file.Exists && file.Length <= 1024) json = File.ReadAllText(file.FullName);
                }
#endif
                if (string.IsNullOrEmpty(json) || json.Length > 1024) return;
                bossConfig = JsonUtility.FromJson<BossTalkConfig>(json);
                if (bossConfig == null || !bossConfig.Matches(json)) return;
                // An old voice profile can still receive Korean text. No audio is requested.
                if (logBoss && bossConfig.English) Debug.Log("VOICE|speech|en|" + bossConfig.revision);
#endif
                int enabled = PlayerPrefs.GetInt(BossPreference, Rehearsing ? 1 : -1);
                talkUndecided = enabled == -1;
                if (view.voice.Online != (enabled == 1)) view.voice.ToggleOnline();
                view.bossAvailable = true;
            }
            catch (Exception) { view.bossAvailable = false; }
        }

        void BossLog(string message)
        {
            // Deliberately omit raw text, headers, identifiers, host names and provider errors.
            if (!logBoss) return;
            Debug.Log("TALK|" + Time.frameCount + "|" + talk.Snapshot.DealIndex + "|" + message + "|" +
                (talkStart > 0 ? Math.Round((VoiceNow - talkStart) * 1000) : 0));
        }

        void BeginTalk()
        {
            if (AtBoss || !TalkAllowed || rc.Table?.Switched==true || (drag != null && drag.Active) || !talk.Begin(rc)) return;
            interruptedJudge = Speaking && director.Current?.Category == "judge";
            fallbackJudge = null;
            StopReaction();
            ReleaseDialogue();
            director.Cancel();
            voiceSerial = -1;
            view.spoken = null;
            view.spokenText = null;
            keysDown.Clear();
            view.mouseDown = volumeHeld = false;
            hud.CancelConfirmations();
            ChangeDraft("");
            talkQuote = null;
            playedTalk = talkAudio = false;
#if !RIGGEDSCALE_COMON_REHEARSAL
            talkLevels = null;
            heardReply = null;
            repeatedReply = notedPlayhead = paintedAnswer = RefreshTalkScene = false;
#endif
            pressure.BeginReply();
            talkStart = talkAnswered = 0;
            talkOpened = VoiceNow;
            talkFocus = true;
            suppressReturnUntil = 0;
            try
            {
                previousIme = Input.imeCompositionMode;
                Input.imeCompositionMode = IMECompositionMode.On;
                talkIme = true;
            }
            catch (Exception) { talkIme = false; }
            var tag = talk.Snapshot.DominantTag;
            if (logBoss) TraceContract(); // A manual T can run just before TickTalk.
            BossLog("open|" + talk.Snapshot.BossId + "|" + (Rehearsing ? "practice" : "contest") +
                "|" + BossVocabulary.Tag(tag) + "|uses=" + talk.Snapshot.Uses(tag) + "|prior=" + talk.Proof);
            PlayFx(FxSound.ClothSwish, false, .84f);
        }

        void DisposeTalkPost()
        {
#if !RIGGEDSCALE_COMON_REHEARSAL
            if (bossPost == null) return;
            try { bossPost.Dispose(); } catch (Exception) { }
            bossPost = null;
#endif
        }

        void StopBoss()
        {
            DisposeTalkPost();
            if (!AtBoss) return;
#if !RIGGEDSCALE_COMON_REHEARSAL
            EndStory();
#endif
#if UNITY_WEBGL && !UNITY_EDITOR
            RiggedScale_ClearClaim();
#endif
            BossLog("close|" + talk.Phase);
            if (fallbackJudge != null) director.Cancel();
            fallbackJudge = null;
#if !RIGGEDSCALE_COMON_REHEARSAL
            talkLevels = null;
            heardReply = null;
#if UNITY_STANDALONE
            ClearReview();
#endif
#endif
            talkReceipt = default;
            talk.Close();
            if (cam != null) cam.ResetProjectionMatrix();
            talkQuote = null;
            ChangeDraft("");
            talkFocus = talkBusyKey = composing = false;
            talkButton = 0;
            if (talkIme)
            {
                try { Input.imeCompositionMode = previousIme; } catch (Exception) { }
                talkIme = false;
            }
            keysDown.Clear();
            view.mouseDown = volumeHeld = false;
            ReleaseDialogue();
        }

        void RememberTalk(bool enabled)
        {
            talkUndecided = false;
            if (view.voice.Online != enabled) view.voice.ToggleOnline();
            if (fresh) SaveChanges(() => PlayerPrefs.SetInt(BossPreference, enabled ? 1 : 0));
        }

        void SubmitTalk()
        {
            string claim = draft.Trim(' ');
            switch (BossTalk.Check(claim))
            {
                case TalkInput.Short: talkError = "두 글자부터 보낼 수 있어요."; return;
                case TalkInput.Long: talkError = "64자 안으로 줄여 주세요."; return;
                case TalkInput.Contact: talkError = "연락처, 주소, 긴 숫자는 빼 주세요."; return;
                case TalkInput.Characters: talkError = "한글, 영문, 숫자, 기본 문장부호만 써 주세요."; return;
            }
            double start = VoiceNow;
            if (!talk.Send(rc, start, claim, out var body)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            RiggedScale_ClearClaim();
#endif
            if (talkUndecided) RememberTalk(true);
            talkQuote = claim;
            ChangeDraft("");
            talkStart = start;
            BossLog("sent");
            PlayFx(FxSound.Tick);
#if RIGGEDSCALE_COMON_REHEARSAL
            TakeAnswer(BossRehearsal.Answer(talk.Snapshot, claim, talk.Proof,talk.Outlook));
#else
            try
            {
                if (!talk.Pending(rc, VoiceNow) ||
                    Application.internetReachability == NetworkReachability.NotReachable)
                {
                    TalkFailed();
                    return;
                }
                bossPost = BeginBossPost(body, null);
            }
            catch (Exception) { TalkFailed(); }
#endif
        }

        void TalkFailed()
        {
            DisposeTalkPost();
            talk.Fail();
            if (!talkAudio)
            {
                talkAnswered = VoiceNow;
                talkReceipt = new TalkReceipt(rc,talk);
                // Reuse the judgement we already authored. A recording that the
                // player heard before the modal must not play twice. If only TTS
                // failed, the validated new caption and its contract stay intact.
                if (rc.Table != null)
                {
                    // No repeated judgement, no automatic change to the price.
                    talkQuote = null;
                    BossLog("contract-choices");
                    return;
                }
                fallbackJudge = director.VerdictFor(rc);
                if (fallbackJudge != null)
                {
                    bool replay = HasRecording(fallbackJudge) && view.voice.Gain > 0f && sound.Effective > 0f &&
                        director.RecallVerdict(rc,interruptedJudge);
                    BossLog("fallback|" + fallbackJudge.Id + (replay ? "|recording" : "|caption"));
                    if (replay)
                    {
                        voiceSerial = director.Serial;
                        StartCoroutine(PlayRecording(fallbackJudge,voiceSerial));
                    }
                }
            }
            BossLog(talkAudio ? "audio-unavailable" : "unavailable");
#if !RIGGEDSCALE_COMON_REHEARSAL && UNITY_STANDALONE
            ClearReview();
#endif
            talkAudio = false;
        }

        bool TakeAnswer(string json)
        {
            if (!talk.Receive(rc, VoiceNow, json))
            {
                TalkFailed();
                return false;
            }
            talkAnswered = VoiceNow;
            talkReceipt = new TalkReceipt(rc,talk);
            var terms = rc.NextTerms;
            if (terms.Action.Kind != BossActionKind.None)
                PlayFx(terms.Action.Kind == BossActionKind.RaiseStake ? FxSound.Coin : FxSound.Snap);
            BossLog("accepted|" + terms.Action.Type + "|" + terms.Action.Magnitude + "|" +
                BossVocabulary.Tag(terms.WatchedTag) + "|" + (talk.Capped ? "capped" : talk.Mood) +
                "|nextG=" + rc.NextPromisedGold + "|pledge=" + BossVocabulary.Tag(talk.Promised));
            return !talk.Capped;
        }

        int tracedDeal;
        void TraceContract()
        {
            // One opt-in line after the real judge commits. Read the active
            // contract, including inherited watch, not a recomputed offer.
            if (!fresh || demo || replaying || rc == null || rc.Rush != null) return;
            var result = rc.Result;
            if (result == null) { tracedDeal = 0; return; }
            if (!result.committed || tracedDeal == rc.DealNumber) return;
            tracedDeal = rc.DealNumber;
            var t = rc.Terms;
            int triggered = t.SuspicionAdded(0,100,result.tags);
            Debug.Log("TALK-RECEIPT|" + Time.frameCount + "|" + rc.DealNumber + "|" + result.outcome +
                "|" + t.Action.Type + "|" + t.Action.Magnitude + "|" + BossVocabulary.Tag(t.WatchedTag) +
                "|watch=" + triggered + "|steps=" + rc.CountdownSteps + "|baseG=" + rc.PromisedGold +
                "|sleightG=" + result.sleightG + "|paidG=" + result.payoutG +
                "|risk=" + result.suspicionAfter);
        }

        void TickTalk()
        {
            if (logBoss) TraceContract();
#if !RIGGEDSCALE_COMON_REHEARSAL
            if (TickStory()) return;
#endif
            if (!talk.Visible)
            {
                // Don't cut a local verdict recording in half for an automatic invitation.
                bool speakingVerdict = Speaking && view.spoken?.Category == "judge";
                if (rc.Table == null && TalkAllowed && !view.mouseDown && !speakingVerdict && talk.Invite(rc)) BeginTalk();
                return;
            }
            if (!TalkAllowed || !talk.BelongsTo(rc))
            {
                StopBoss();
                return;
            }
#if !RIGGEDSCALE_COMON_REHEARSAL
            if (logBoss && playedTalk && !notedPlayhead && Speaking && dialogueSource.timeSamples >= BossSpeech.Window)
            {
                // Play() alone is not proof that the mixer advanced.
                BossLog((repeatedReply ? "audio-replay-progress|" : "audio-progress|") + dialogueSource.timeSamples);
                notedPlayhead = true;
#if UNITY_STANDALONE
                if (!repeatedReply) WriteReview();
#endif
            }
            if (bossPost == null) return;
            try
            {
                // One clock covers the model, ledger and the optional audio pull. No retries.
                if (!Reaction.OnTime(VoiceNow - talkStart) || bossPost.TooLarge ||
                    (talkAudio ? !TalkAudible : !talk.Pending(rc, VoiceNow))) { TalkFailed(); return; }
                if (!bossPost.Done) return;
                if (talkAudio)
                {
                    byte[] bytes = bossPost.Sound(BossRevision);
                    DisposeTalkPost();
                    if (!PlayTalkPcm(bytes)) TalkFailed();
                    talkAudio = false;
                    return;
                }
                string json = bossPost.Result(out bool file, out string cue);
                DisposeTalkPost();
                if (file) { TalkFailed(); return; }
                if (!TakeAnswer(json)) return;
                string speech = BossSpeech.Body(talk.Snapshot.Act, talk.Spoken);
                if (speech != null && ReactionCache.Hex(cue, 32) && TalkAudible && Reaction.OnTime(VoiceNow - talkStart))
                {
                    talkAudio = true;
#if UNITY_STANDALONE
                    if (recordReplies) reviewTicket = cue;
#endif
                    bossPost = BeginBossPost(speech, cue);
                }
            }
            catch (Exception) { TalkFailed(); }
#endif
        }

#if !RIGGEDSCALE_COMON_REHEARSAL
        bool PlayTalkPcm(byte[] data)
        {
            if (!TalkAudible || data == null || data.Length > BossSpeech.MaxPcmBytes || !(storyOpen ? storyAnswered : talk.Phase==TalkPhase.Answered) ||
                !Reaction.OnTime(VoiceNow - talkStart)) return false;
            var samples = Reaction.Decode(data);
            if (samples == null) return false;
            var clip = AudioClip.Create("Boss reply", samples.Length, 1, Reaction.SampleRate, false);
            if (clip == null) return false;
            try
            {
                if (!clip.SetData(samples, 0) || !Reaction.OnTime(VoiceNow - talkStart)) return false;
                ReleaseDialogue();
                ownsVoiceClip = true;
                dialogueSource.volume = view.voice.Gain;
                dialogueSource.clip = clip;
                dialogueSource.Play();
                playedTalk = dialogueSource.isPlaying;
                if (!playedTalk) { ReleaseDialogue(); return false; }
                heardReply = clip;
#if UNITY_STANDALONE
                if (recordReplies) reviewPcm = data;
#endif
                BossLog("audio-start|" + samples.Length + "|" + clip.frequency);
                talkLevels = BossSpeech.Measure(samples);
                return true;
            }
            finally { if (dialogueSource.clip != clip && clip != null) Destroy(clip); }
        }
        interface BossPost : IDisposable
        {
            bool Done { get; }
            bool TooLarge { get; }
            string Result(out bool file, out string cue);
            byte[] Sound(string revision);
        }

        BossPost BeginBossPost(string body, string cue, bool story = false)
        {
#if RIGGEDSCALE_BOSS_QA
            BossPost local = null;
            LocalBossProbe(body, cue, ref local);
            if (local != null) return local;
#endif
            return new WebBossPost(bossConfig, body, Installation(), BossRevision, cue, talkCampaign.Id,
                cue == null && !story ? talk.PledgeReceipt : null, story);
        }

#if RIGGEDSCALE_BOSS_QA
        partial void LocalBossProbe(string body, string cue, ref BossPost post);
#endif

        sealed class WebBossPost : BossPost
        {
            readonly UnityWebRequest request;
            readonly bool audio;

            public WebBossPost(BossTalkConfig config, string body, string device, string revision, string cue,
                string campaign, string receipt, bool story)
            {
                audio = cue != null;
                request = new UnityWebRequest(config.endpoint + (audio ? "/voice" : story ? "/claim" : "/talk"), "POST");
                try
                {
                    request.timeout = 3;
                    request.redirectLimit = 0;
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("X-RS-Language", "en");
                    request.SetRequestHeader("X-RS-Device", device);
                    request.SetRequestHeader("X-RS-Platform", VoicePlatform());
                    request.SetRequestHeader("X-RS-Build", config.build);
                    if (revision != null) request.SetRequestHeader("X-RS-Revision", revision);
                    if (audio) request.SetRequestHeader("X-RS-Cue", cue);
                    else
                    {
                        if (!story) request.SetRequestHeader("X-RS-Pledge", receipt);
                        request.SetRequestHeader("X-RS-Run", campaign);
                    }
                    request.SendWebRequest();
                }
                catch { request.Dispose(); throw; }
            }

            public bool Done => request.isDone;
            public bool TooLarge => request.downloadedBytes > (ulong)(audio ? BossSpeech.MaxPcmBytes + BossSpeech.HeaderBytes : BossDecision.MaxBytes);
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
                    request.GetResponseHeader("Content-Type") != "audio/wav") return null;
                return BossSpeech.Pcm(request.downloadHandler.data);
            }

            public void Dispose()
            {
                if (!request.isDone) request.Abort();
                request.Dispose();
            }
        }
#endif
    }
}
#endif
