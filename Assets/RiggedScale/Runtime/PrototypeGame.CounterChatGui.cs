#if RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL
using System;
using UnityEngine;
using RiggedScale.Core;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        // The optional post-verdict bargain uses the same local escape hatch.
        // Asking to see either receipt never modifies a completed transaction.
        void LocalTalkModal(Event e)
        {
            var t=rc.Table;
            int count=talk.LocalCount(rc), pick=-1;
            if (e.type==EventType.KeyDown)
            {
                if (e.keyCode==KeyCode.Escape || (count==0 && (e.keyCode==KeyCode.Return || e.keyCode==KeyCode.KeypadEnter)))
                {
                    FinishTalk();
                    e.Use();
                    return;
                }
                if (e.keyCode>=KeyCode.Alpha1 && e.keyCode<=KeyCode.Alpha3)
                {
                    pick=(int)e.keyCode-(int)KeyCode.Alpha1;
                    e.Use();
                }
            }
            Flood(Slip(6,7,SlipW,SlipH),new Color(0,0,0,.42f));
            Inset(Slip(0,0,SlipW,SlipH),BrassInk,NightInk);
            PrintTalk(Slip(24,15,486,38),rc.boss.displayName+"    /    담판",21,BrassInk);
            Flood(Slip(24,64,486,54),DeskInk);
            PrintTalk(Slip(36,68,462,46),"목표 "+Hud.Money(t.Goal)+"     저울 "+Hud.Money(t.Value)+"     의심 "+t.Now+" / "+t.Line,19,PaperInk);
            if (count>0)
            {
                PrintTalk(Slip(24,126,486,48),"이번 거래는 선택지로. 판정은 그대로다.",20,BrassInk);
                PrintTalk(Slip(24,170,486,42),"의심 +0    ·    끝난 거래에 값을 더 매기진 않지.",17,QuietInk);
                if (TalkButton(61,Slip(24,228,486,65),"1    방금 그 값, 어떻게 나온 겁니까?",false,18)) pick=0;
                if (TalkButton(62,Slip(24,309,486,65),"2    다음엔 금괴 몇 개를 가져오면 되죠?",false,18)) pick=1;
                if (count==3 && TalkButton(63,Slip(24,390,486,65),"3    다음 저울 0.3초 더    ·    보상 5% 삭감",false,18)) pick=2;
                if (pick>=0 && pick<count)
                {
                    int saved=pick;
                    Defer(()=>talk.ChooseLocal(rc,saved));
                }
                return;
            }
            bool past=talk.LocalChoice==0;
            string title=past ? "방금 찍힌 도장이다." :
                talk.LocalChoice==2 ? "좋다. 다음엔 3.3초. 값은 5% 뺀다." : "장부에 적힌 대로 가져와.";
            string main=past ? "지급 "+Hud.Money(rc.Result.payoutG)+"    ·    남은 빚 "+Hud.Money(rc.DebtG) :
                "금괴 "+rc.NextRound.requiredBars+"개    ·    다음 판돈 "+Hud.Money(rc.NextPromisedGold);
            PrintTalk(Slip(24,136,486,62),title,24,PaperInk,TextAnchor.MiddleLeft,true,true);
            PrintTalk(Slip(24,220,486,51),main,21,BrassInk);
            PrintTalk(Slip(24,280,486,48),past ? t.Claim.Breakdown : "의심 +0    ·    이번 도장은 그대로다.",18,QuietInk);
            if (TalkButton(64,Slip(24,439,486,52),"거래대로 돌아가기",true)) FinishTalk();
        }

        void StoryModal(Event e)
        {
            var t=storyOwner;
            bool writing=!storyAnswered && !t.Sending;
#if UNITY_WEBGL && !UNITY_EDITOR
            int native=writing ? BrowserClaim(e) : 0;
            if (native==4) { Defer(StoryLocal); return; }
#else
            int native=0;
#endif
            bool ime=native!=0 ? native==3 : talkIme && !string.IsNullOrEmpty(Input.compositionString);
            if (composing && !ime) suppressReturnUntil=VoiceNow+.12;
            composing=ime;
            bool enter=e.keyCode==KeyCode.Return || e.keyCode==KeyCode.KeypadEnter;
            if (e.type==EventType.KeyUp && enter) talkBusyKey=false;
            if (e.type==EventType.KeyDown && !ime && native<2)
            {
                if (e.keyCode==KeyCode.Escape)
                {
                    if (storyAnswered) Defer(FinishStory);
                    else Defer(StoryLocal);
                    e.Use();
                    return;
                }
                if (enter)
                {
                    if (native==0 && !talkBusyKey && VoiceNow>=suppressReturnUntil)
                    {
                        talkBusyKey=true;
                        if (writing) Defer(SubmitStory);
                        else if (storyAnswered && VoiceNow-talkAnswered>.28) Defer(FinishStory);
                    }
                    e.Use();
                    return;
                }
                if (e.character=='\r' || e.character=='\n') { e.Use(); return; }
            }
            bool accepted=storyLast ? storyScore.LastChance : storyScore.Persuaded;
            Color accent=storyAnswered ? (accepted ? JadeInk : RiskInk) : storyLast ? RiskInk : BrassInk;
            Flood(Slip(6,7,SlipW,SlipH),new Color(0,0,0,.42f));
            Inset(Slip(0,0,SlipW,SlipH),RuleInk,NightInk);
            Flood(Slip(0,0,SlipW,3),accent);
            string topic=storyLast ? "최후의 변명" : "거래 전 거짓말";
            PrintTalk(Slip(24,9,300,36),rc.boss.displayName+"    /    "+topic,20,accent);
            PrintTalk(Slip(316,9,194,36),"남은 변명 "+t.Left+" / 1",17,t.Spent ? QuietInk : JadeInk,TextAnchor.MiddleRight);
            Flood(Slip(24,49,486,42),DeskInk);
            string amounts="목표 "+Hud.Money(t.Goal)+"     저울 "+Hud.Money(t.Value)+"     의심 "+t.Now+" / 검사선 "+t.Line;
            PrintTalk(Slip(34,50,466,40),amounts,19,PaperInk);
            string title=storyAnswered ? storyReply.Caption : writing ? t.Question : "잠깐. 장부 좀 펴고.";
            PrintTalk(Slip(24,98,486,56),title,25,PaperInk,TextAnchor.MiddleLeft,true,true);
            if (storyAnswered)
            {
                PrintTalk(Slip(24,159,486,37),"나    "+talkQuote,17,QuietInk,TextAnchor.MiddleLeft,false,true);
                Flood(Slip(24,213,486,1),RuleInk);
                string stamp=storyLast ? (accepted ? "변명 수락" : "EXPOSE") : storyScore.Answer;
                PrintTalk(Slip(24,228,486,49),stamp+"    의심 "+storyRisk+" → "+t.Now,29,accent);
                PrintTalk(Slip(24,282,486,39),storyScore.Evidence,20,PaperInk);
                PrintTalk(Slip(24,324,486,35),storyLast ? (!accepted ? "변명이 들켰다. 거래는 끝이다." :
                    t.Checkup.Active ? t.Card.Name+"  "+t.WeightG+"g   ·   그 자리에서 계속." : "한 번뿐인 변명을 썼다.") :
                    storyScore.Breakdown,20,accent);
                string state=talkAudio ? "영어 음성 준비 중" : playedTalk && Speaking ? "영어 음성 재생 중" :
                    playedTalk ? "영어 음성 재생 끝" : "한국어 자막";
                PrintTalk(Slip(24,388,486,32),state,16,QuietInk);
                if (TalkButton(52,Slip(24,439,486,52),t.Rejected ? "판정 확인" :
                    t.Asking ? "최후의 변명 쓰기" : t.Resuming ? "계속하기" : "저울로 돌아가기",true))
                    Defer(FinishStory);
                if (e.type==EventType.Repaint) ReplyPainted(false);
                return;
            }

            PrintTalk(Slip(24,149,486,36),"약점 단서    "+CounterClaim.Hint(rc.boss.id),19,BrassInk);
            string held = t.Running ? "    ·    "+Hud.PausedClock(rc) : "";
            PrintTalk(Slip(24,186,486,32),"앞말  "+CounterClaim.Source(t.Before)+"    ·    보이는 금괴 "+t.Shown+"개"+held,18,PaperInk);
            PrintTalk(Slip(24,217,486,33),storyLast ?
                "약점 적중 + 모순 없음 + 수량 일치    90 → 50    실패 시 적발" :
                "약점 -20 / +20     출처·수량 일치 -5, 불일치 +30, 생략 0",17,QuietInk);
            if (t.Sending)
            {
                PrintTalk(Slip(24,264,486,90),talkQuote,21,PaperInk,TextAnchor.MiddleLeft,false,true);
                string waiting = t.Running && t.Checkup.Active ? t.Card.Name+"  "+t.WeightG+"g   ·   답을 기다리는 중" :
                    "확인 중. 저울은 멈춰 있습니다.";
                PrintTalk(Slip(24,380,486,43),waiting,18,QuietInk);
                if (TalkButton(54,Slip(24,439,486,52),"선택지로 계속하기")) Defer(StoryLocal);
                return;
            }
            var preview=CounterClaim.Read(rc.boss.id,t.Before,t.Shown,draft.Trim(' '));
            string note=talkError ?? (preview.Spoken ?
                (storyLast ? "예상   "+preview.Evidence : "예상   "+preview.Answer+"   "+preview.Breakdown) :
                "출처와 금괴 수를 넣어 한 문장으로.");
            PrintTalk(Slip(24,250,486,28),note,16,talkError==null ? BrassInk : RiskInk);
            Inset(Slip(24,280,486,91),BrassInk,DeskInk);
            if (native==0)
            {
                GUI.SetNextControlName(TalkFieldName);
                talkField.fontSize=Mathf.Max(11,Mathf.RoundToInt(18f*talkScale));
                string change=GUI.TextArea(Slip(36,291,462,75),draft,BossTalk.Limit,talkField);
                if (change!=draft) { draft=change; talkError=null; }
                if (talkFocus && e.type==EventType.Repaint)
                {
                    GUI.FocusControl(TalkFieldName);
                    talkFocus=false;
                }
                if (draft.Length==0 && !ime) PrintTalk(Slip(43,291,434,34),"뭐라고 둘러댈까?",17,QuietInk);
            }
            PrintTalk(Slip(24,374,430,28),"입력·거래 정보는 Gemini에, 영어 답은 Cartesia에 전송",14,QuietInk);
            PrintTalk(Slip(454,374,56,28),draft.Length+"/64",14,QuietInk,TextAnchor.MiddleRight);
            PrintTalk(Slip(24,398,486,27),"개인정보 금지  ·  서버에 임의 설치·회차 번호, 빌드, 기기 종류 전송",14,QuietInk);
            if (TalkButton(50,Slip(24,439,174,52),"선택지로",false,19)) Defer(StoryLocal);
            if (TalkButton(51,Slip(211,439,299,52),"동의하고 보내기",true) && !ime) Defer(SubmitStory);
        }
    }
}
#endif
