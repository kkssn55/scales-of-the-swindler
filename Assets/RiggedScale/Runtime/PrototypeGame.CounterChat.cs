#if RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL
using System;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        bool storyOpen, storyAnswered, storyLast;
        int storyTicket, storyRisk;
        CounterTable storyOwner;
        BossDecision storyReply;
        ClaimScore storyScore;

        void ConfigureStory()
        {
            // Allow a fresh connection only when the player enters a new deal.
            rc.Table?.EnableTyping(!demo && !CaptureDirector.Film && view.bossAvailable &&
                bossConfig!=null && bossConfig.English && (talkUndecided || view.voice.Online));
        }

        void BeginStory()
        {
            var t=rc.Table;
            if (AtBoss || t==null || !t.HasQuestion || !t.Typed || t.Sending ||
                !TalkAllowed || drag.Active || view.panZoom || view.editOffer) return;
            storyOwner=t;
            storyLast=t.Asking;
            storyRisk=t.Now;
            storyOpen=true;
            storyAnswered=false;
            storyTicket=0;
            storyReply=default;
            storyScore=default;
            StopReaction();
            ReleaseDialogue();
            director.Cancel();
            voiceSerial=-1;
            view.spoken=null;
            view.spokenText=null;
            keysDown.Clear();
            view.mouseDown=volumeHeld=false;
            hud.CancelConfirmations();
            draft="";
            talkError=talkQuote=null;
            playedTalk=talkAudio=false;
            talkLevels=null;
            heardReply=null;
            repeatedReply=notedPlayhead=paintedAnswer=RefreshTalkScene=false;
            pressure.BeginReply();
            talkStart=talkAnswered=0;
            talkOpened=VoiceNow;
            talkFocus=true;
            suppressReturnUntil=0;
            try
            {
                previousIme=Input.imeCompositionMode;
                Input.imeCompositionMode=IMECompositionMode.On;
                talkIme=true;
            }
            catch (Exception) { talkIme=false; }
            LogStory("open");
            PlayFx(FxSound.ClothSwish,false,.84f);
        }

        // Logs include only a public phase and the numerical receipt.
        void LogStory(string change)
        {
            if (!logBoss || storyOwner==null) return;
            var t=storyOwner;
            if (storyTicket>0 && (change=="choices" || change=="answer"))
            {
                int elapsed=(int)Math.Max(0,(VoiceNow-talkStart)*1000);
                Debug.Log("CLAIM-TIME|"+Time.frameCount+"|"+rc.DealNumber+"|"+(storyLast?"last":"offer")+
                    "|"+change+"|ms="+elapsed);
            }
            Debug.Log("CLAIM|"+Time.frameCount+"|"+rc.DealNumber+"|"+(storyLast?"last":"offer")+"|"+change+
                "|step="+rc.StepIndex+"|gold="+t.Value+"|risk="+t.Now+"|trick="+t.Card.Kind+"|grams="+t.WeightG+"|hits="+t.Checkup.Strikes+"|left="+t.Left);
        }

        void EndStory()
        {
            if (!storyOpen) return;
            if (storyOwner!=null && storyOwner.Sending) storyOwner.Abandon(storyTicket);
            LogStory("close");
            storyOwner=null;
            storyOpen=storyAnswered=storyLast=false;
            storyTicket=0;
            storyReply=default;
            storyScore=default;
        }

        void StoryLocal()
        {
            if (!storyOpen || storyAnswered) return;
            var t=storyOwner;
            if (t!=null && t.Typed) t.Abandon(storyTicket);
            LogStory("choices");
            StopBoss();
            view.Say("이번 거래는 선택지로.",false,2.2f);
        }

        void FinishStory()
        {
            if (!storyOpen || !storyAnswered) return;
            bool resume=storyLast && rc.Table==storyOwner;
            StopBoss();
            if (resume) rc.Table.ContinueDeal();
        }

        void SubmitStory()
        {
            if (!storyOpen || storyOwner!=rc.Table || storyOwner.Sending || storyAnswered) return;
            string text=draft.Trim(' ');
            switch (CounterWire.Check(text))
            {
                case TalkInput.Short: talkError="두 글자부터 보낼 수 있어요."; return;
                case TalkInput.Long: talkError="64자 안으로 줄여 주세요."; return;
                case TalkInput.Contact: talkError="주소, 연락처, 긴 숫자는 빼 주세요."; return;
                case TalkInput.Characters: talkError="한글, 영문, 숫자와 기본 문장부호만 쓸 수 있어요."; return;
            }
            string body=CounterWire.Body(rc,text);
            if (body==null) { StoryLocal(); return; }
            if (talkUndecided) RememberTalk(true);
#if UNITY_WEBGL && !UNITY_EDITOR
            RiggedScale_ClearClaim();
#endif
            talkQuote=text;
            draft="";
            talkStart=VoiceNow;
            storyTicket=storyOwner.Send(talkStart);
            try
            {
                if (storyTicket<=0 || Application.internetReachability==NetworkReachability.NotReachable)
                {
                    StoryLocal();
                    return;
                }
                LogStory("sent");
                bossPost=BeginBossPost(body,null,true);
                PlayFx(FxSound.Tick);
            }
            catch (Exception) { StoryLocal(); }
        }

        bool TickStory()
        {
            if (talk.Visible) return false;
            var t=rc.Table;
            if (!storyOpen)
            {
                if (t?.Typed==true && (!view.bossAvailable || !talkUndecided && !view.voice.Online))
                {
                    t.SwitchToChoices();
                    return false;
                }
                // Let a fleeing animal clear the rim before cutting to the boss.
                // The counter itself is already stopped at the exact crossing tick.
                if (t==null || !t.Typed || !t.Asking)
                    return false;
                BeginStory();
                return storyOpen;
            }
            if (storyOwner!=t || !TalkAllowed)
            {
                if (storyAnswered) StopBoss();
                else StoryLocal();
                return true;
            }
            if (logBoss && playedTalk && !notedPlayhead && Speaking && dialogueSource.timeSamples>=BossSpeech.Window)
            {
                LogStory("audio-playing");
                notedPlayhead=true;
#if UNITY_STANDALONE
                if (!repeatedReply) WriteReview();
#endif
            }
            if (bossPost==null)
            {
                if (t.Sending) StoryLocal();
                return true;
            }
            try
            {
                if (!Reaction.OnTime(VoiceNow-talkStart) || bossPost.TooLarge || (talkAudio && !TalkAudible))
                {
                    StoryFailure();
                    return true;
                }
                if (!bossPost.Done) return true;
                if (talkAudio)
                {
                    var bytes=bossPost.Sound(BossRevision);
                    DisposeTalkPost();
                    talkAudio=false;
                    if (!PlayTalkPcm(bytes)) LogStory("captions");
                    return true;
                }
                string raw=bossPost.Result(out bool file,out string cue);
                DisposeTalkPost();
                if (file || !CounterWire.Read(rc,raw,out var facts,out var answer) ||
                    !t.Answer(storyTicket,facts,VoiceNow))
                {
                    StoryLocal();
                    return true;
                }
                storyReply=answer;
                storyAnswered=true;
                storyScore=storyLast?t.Plea:t.Claim;
                talkAnswered=VoiceNow;
                LogStory("answer");
                bool believed=storyLast ? storyScore.LastChance : storyScore.Persuaded;
                PlayFx(believed ? FxSound.Coin : FxSound.Knock);
                string echo=BossSpeech.Body(rc.ActIndex+1,answer.Spoken);
                if (echo!=null && ReactionCache.Hex(cue,32) && TalkAudible && Reaction.OnTime(VoiceNow-talkStart))
                {
                    talkAudio=true;
#if UNITY_STANDALONE
                    if (recordReplies) reviewTicket=cue;
#endif
                    bossPost=BeginBossPost(echo,cue);
                }
            }
            catch (Exception) { StoryFailure(); }
            return true;
        }

        void StoryFailure()
        {
            if (!storyAnswered) { StoryLocal(); return; }
            // An audio failure cannot erase or replay a verdict already on screen.
            DisposeTalkPost();
            talkAudio=false;
            LogStory("captions");
        }
    }
}
#endif
