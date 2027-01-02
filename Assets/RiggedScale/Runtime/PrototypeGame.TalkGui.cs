#if RIGGEDSCALE_COMON
using System;
using UnityEngine;
using RiggedScale.Core;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        // Screen-space ledger is deliberately separate from the scale hit list: while it
        // owns input no pointer, character or shortcut can also act on the deal underneath.
        static readonly Color PaperInk = new Color32(251, 237, 208, 255);
        static readonly Color BrassInk = new Color32(243, 193, 106, 255);
        static readonly Color QuietInk = new Color32(204, 186, 164, 255);
        static readonly Color NightInk = new Color32(29, 17, 15, 251);
        static readonly Color RiskInk = new Color32(255, 141, 113, 255);
        static readonly Color JadeInk = new Color32(128, 225, 180, 255);
        static readonly Color RuleInk = new Color32(125, 83, 52, 239);
        static readonly Color DeskInk = new Color32(52, 33, 26, 255);
        Font talkSans, talkSerif;
        GUIStyle talkLabel, talkField;
#if UNITY_STANDALONE_WIN
        GUISkin talkSkin;
#endif
        float talkX, talkY, talkScale;
        bool talkBusyKey, composing;
        double suppressReturnUntil;
        int talkButton;
        const string TalkFieldName = "SwindlerClaim";
        const float SlipW = 534f, SlipH = 510f;

        void LayoutTalk()
        {
            talkScale = Mathf.Min(Screen.width / 864f, Screen.height / 540f);
            talkX = Screen.width - (SlipW + 17f) * talkScale;
            talkY = (Screen.height - SlipH * talkScale) * .5f;
        }

        void FrameTalk()
        {
            LayoutTalk();
            // Shift the projection instead of panning the lens. The near
            // horn and hat brim no longer stretch into the edge of the frame.
            float height = Mathf.Max(1f, Screen.height);
            cam.fieldOfView = pressure.Fov(DealerGaze.ParleyFov(rc.boss.id, talkX / height), true, view.reduceMotion);
            var projection = Matrix4x4.Perspective(cam.fieldOfView, Screen.width / height, cam.nearClipPlane, cam.farClipPlane);
            projection.m02 = 1f - talkX / Mathf.Max(1, Screen.width);
            cam.projectionMatrix = projection;
        }

        void TalkStyles()
        {
            if (talkLabel != null) return;
            talkSans = Resources.Load<Font>("Fonts/IBMPlexSansKR-Bold");
            talkSerif = Resources.Load<Font>("Fonts/SongMyung-Regular");
#if UNITY_STANDALONE_WIN
            // The IMGUI text editor can measure the caret with the skin font
            // even when the field has its own face. Use the bundled Korean
            // typeface on machines without the system fallback.
            if (talkSans != null)
            {
                talkSkin = Instantiate(GUI.skin);
                talkSkin.font = talkSans;
            }
#endif
            talkLabel = new GUIStyle { richText = false, clipping = TextClipping.Clip };
            talkField = new GUIStyle(GUI.skin.textArea) {
                richText = false, wordWrap = true, alignment = TextAnchor.UpperLeft, font = talkSans,
                padding = new RectOffset(0,0,0,0), margin = new RectOffset(0,0,0,0),
                border = new RectOffset(0,0,0,0), clipping = TextClipping.Clip };
            foreach (var state in new[] {talkField.normal, talkField.hover, talkField.active, talkField.focused})
            {
                state.background = null;
                state.textColor = PaperInk;
            }
        }

        Rect Slip(float x, float y, float w, float h) => new Rect(talkX + x * talkScale, talkY + y * talkScale,
            w * talkScale, h * talkScale);

        static void Flood(Rect r, Color ink)
        {
            if (Event.current.type != EventType.Repaint) return;
            // At 360p one design unit can be less than a pixel. Snap opposite
            // edges together so a thin rule never disappears down one side.
            float x = Mathf.Round(r.xMin), y = Mathf.Round(r.yMin);
            r = Rect.MinMaxRect(x,y,Mathf.Max(x+1f,Mathf.Round(r.xMax)),Mathf.Max(y+1f,Mathf.Round(r.yMax)));
            Color saved = GUI.color;
            GUI.color = ink;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = saved;
        }

        void Inset(Rect r, Color edge, Color inside)
        {
            float d = Mathf.Max(1f,Mathf.Round(talkScale));
            Flood(r,edge);
            Flood(new Rect(r.x+d,r.y+d,r.width-2*d,r.height-2*d),inside);
        }

        void PrintTalk(Rect r, string value, float size, Color ink, TextAnchor align = TextAnchor.MiddleLeft,
            bool headline = false, bool wrap = false)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(value)) return;
            talkLabel.font = headline && talkSerif != null ? talkSerif : talkSans;
            talkLabel.alignment = align;
            talkLabel.normal.textColor = ink;
            talkLabel.wordWrap = wrap;
            int px = Mathf.Max(10, Mathf.RoundToInt(size * talkScale));
            int floor = Mathf.Max(9,Mathf.RoundToInt(13 * talkScale));
            talkLabel.fontSize = px;
            if (wrap && value.Length >= 16 && value.IndexOf('\n') < 0)
            {
                // Break at the end of a sentence before resorting to a word break.
                // Avoid leaving one or two Korean syllables on a line by themselves.
                int best = -1, cost = int.MaxValue;
                for (int i = 6; i <= value.Length - 6; i++)
                {
                    if (value[i] != ' ') continue;
                    int score = Math.Abs(2 * i - value.Length);
                    if (".!?…".IndexOf(value[i-1]) >= 0) score -= 9;
                    if (score < cost) { best = i; cost = score; }
                }
                if (best > 0 && value.Length <= (headline ? 38 : 70) && (headline && cost < 0 ||
                    talkLabel.CalcSize(new GUIContent(value)).x > r.width - px * .65f))
                    value = value.Substring(0,best) + "\n" + value.Substring(best+1);
            }
            var text = new GUIContent(value);
            while (px > floor && (wrap ? talkLabel.CalcHeight(text, r.width) > r.height :
                talkLabel.CalcSize(text).x > r.width)) talkLabel.fontSize = --px;
            GUI.Label(r, text, talkLabel);
        }

        bool TalkButton(int id, Rect rect, string label, bool gold = false, float size = 20)
        {
            Event e = Event.current;
            bool over = rect.Contains(e.mousePosition);
            if (e.type == EventType.MouseDown && e.button == 0 && over)
            {
                talkButton = id;
                e.Use();
            }
            if (e.rawType == EventType.MouseUp && e.button == 0 && talkButton == id)
            {
                talkButton = 0;
                if (e.type != EventType.Used) e.Use();
                return over;
            }
            Inset(rect, gold || over ? BrassInk : RuleInk,
                gold ? over ? PaperInk : BrassInk : over ? DeskInk : NightInk);
            PrintTalk(rect,label,size,gold ? NightInk : PaperInk,TextAnchor.MiddleCenter);
            return false;
        }

        string LedgerEntry(BossState s)
        {
            if (talk.Phase == TalkPhase.Answered && talk.DeniedTag != ItemTag.None)
                return "장부와 모순   ·   " + BossPledge.Name(talk.DeniedTag) + " " + s.Uses(talk.DeniedTag) + "회";
            if (talk.Proof != PledgeProof.None)
                return (talk.Proof == PledgeProof.Kept ? "약속 이행" : "약속 위반") + "   ·   " + BossPledge.Name(talk.PriorTag);
            if (s.DominantTag != ItemTag.None)
                return "이번 막   " + BossPledge.Name(s.DominantTag) + " 사용 " + s.Uses(s.DominantTag) + "회";
            if (s.StreakCollapse >= 2) return "연속 붕괴   " + s.StreakCollapse + "회";
            if (s.RewindUsesRun > 0) return "되감기   " + s.RewindUsesRun + "회";
            if (s.StreakSuccess > 0) return "연속 성사   " + s.StreakSuccess + "회";
            return "남은 빚   " + s.DebtG.ToString("N0") + "G";
        }

        static string Attitude(string mood)
        {
            switch (mood)
            {
                case "threatening": return "압박";
                case "furious": return "격노";
                case "suspicious": return "의심";
                case "mocking": return "비웃음";
                case "pleased": return "흥미";
                case "calm": return "수긍";
                default: return "침묵";
            }
        }

        void ContractSlip(bool waiting, Color accent)
        {
            Flood(Slip(24,326,486,99),DeskInk);
            Flood(Slip(24,326,3,99),accent);
            if (waiting)
            {
                PrintTalk(Slip(40,332,454,30),"대답을 기다린다",16,accent);
                PrintTalk(Slip(40,362,454,57),"답이 없으면 원래 조건으로 거래한다.",20,PaperInk);
                return;
            }
            Color stamp = talk.Promised != ItemTag.None ? BrassInk :
                talkReceipt.Difference > 0 ? JadeInk : talkReceipt.Difference < 0 ? RiskInk : QuietInk;
            PrintTalk(Slip(40,330,194,29),"다음 거래   /   " + (talk.Snapshot.DealIndex+1),16,BrassInk);
            PrintTalk(Slip(235,330,259,29),talkReceipt.Stamp,17,stamp,TextAnchor.MiddleRight);
            bool detail = !string.IsNullOrEmpty(talkReceipt.Detail);
            PrintTalk(Slip(40,358,454,detail ? 32 : 55),talkReceipt.Main,22,PaperInk);
            if (detail)
                PrintTalk(Slip(40,389,454,30),talkReceipt.Detail,18,talkReceipt.Warning ? RiskInk : QuietInk);
        }

        void ReplyControls(bool waiting)
        {
            Rect advance = Slip(24,439,486,52);
#if !RIGGEDSCALE_COMON_REHEARSAL
            if (!waiting && heardReply != null && dialogueSource != null && dialogueSource.clip == heardReply)
            {
                // Keep both targets stable as the playhead reaches the end.
                advance = Slip(211,439,299,52);
                var again = Slip(24,439,174,52);
                if (CanRepeatReply)
                {
                    if (TalkButton(5,again,view.touch ? "다시 듣기" : "다시 듣기    R",false,18)) Defer(RepeatReply);
                }
                else
                {
                    Inset(again,RuleInk,NightInk);
                    PrintTalk(again,Speaking ? repeatedReply ? "다시 듣는 중" : "듣는 중" : "음소거",
                        17,QuietInk,TextAnchor.MiddleCenter);
                    if (Speaking && !view.reduceMotion && Event.current.type == EventType.Repaint)
                    {
                        float portion = Mathf.Clamp01((float)dialogueSource.timeSamples / Mathf.Max(1,heardReply.samples));
                        if (portion > 0) Flood(Slip(24,488,174 * portion,3),BrassInk);
                    }
                }
            }
#endif
            if (TalkButton(3,advance,waiting ? "응답 취소" : "계속하기",!waiting)) FinishTalk();
        }

        bool HandleTalkGui(Event e)
        {
            if (!view.bossAvailable) return false;
            if (AtBoss)
            {
                LayoutTalk();
                TalkStyles();
#if UNITY_STANDALONE_WIN
                GUISkin previous = GUI.skin;
                try
                {
                    if (talkSkin != null) GUI.skin = talkSkin;
                    ActiveModal(e);
                }
                finally { GUI.skin = previous; }
#else
                ActiveModal(e);
#endif
                return true;
            }
            if (!TalkAllowed || !talk.Eligible(rc)) return false;
            bool verdict = rc.State == DealState.CollapseJudge && rc.SinceVerdict >= .45f;
            if (!verdict && !rc.ShopOpen) return false;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.T && !view.mouseDown)
            {
                e.Use();
                Defer(BeginTalk);
                return true;
            }
            // A press on the verdict can end a frame later over the reward
            // screen. Finish it at its original bounds, never on a loot card.
            if (rc.Table != null) return false; // Use the receipt's own hit target.
            bool held = talkButton == 4;
            if (view.mouseDown || (!verdict && !(held && e.rawType == EventType.MouseUp && e.button == 0))) return false;
            LayoutTalk();
            var r = new Rect((Screen.width-186*talkScale)*.5f, Screen.height-61*talkScale,
                186*talkScale, 48*talkScale);
            if (e.type == EventType.Repaint) DrawScreen();
            TalkStyles();
            bool inside = r.Contains(e.mousePosition);
            if (TalkButton(4,r,view.touch ? "담판하기" : "담판하기    T",false,18)) Defer(BeginTalk);
            return e.type == EventType.Repaint || held || (inside && (e.isMouse || e.type == EventType.Used));
        }

        void FinishTalk()
        {
            GUI.FocusControl(null);
            GUIUtility.keyboardControl = 0;
            talkButton = 0;
            Defer(StopBoss);
        }

#if !RIGGEDSCALE_COMON_REHEARSAL
        bool questionHeld;

        void ToggleQuestions()
        {
            if (talk.ToggleInvites()) BossLog(talk.ManualOnly ? "questions-manual" : "questions-auto");
        }

        void FailedQuestions()
        {
            // Use the quote row so the continue and replay buttons never move.
            string action = talk.ManualOnly ? "자동 질문 켜기" : "자동 질문 끄기";
            if (TalkButton(6,Slip(24,256,200,53),view.touch ? action : action + "   Q",false,17))
                ToggleQuestions();
            PrintTalk(Slip(237,250,273,65), talk.ManualOnly ?
                "다음엔 ‘담판하기’를 누르세요.\n답이 오면 자동 질문이 켜집니다." :
                "답이 없어 조건을 그대로 둡니다.\n다음 거래 뒤 다시 시도하세요.",16,QuietInk);
        }
#endif

        void ActiveModal(Event e)
        {
#if !RIGGEDSCALE_COMON_REHEARSAL
            if (storyOpen) { StoryModal(e); return; }
            if (rc.Table != null && talk.Phase == TalkPhase.Unavailable)
            {
                LocalTalkModal(e);
                return;
            }
#endif
            TalkModal(e);
        }

        void TalkModal(Event e)
        {
            bool writing = talk.Phase == TalkPhase.Writing;
            bool waiting = talk.Phase == TalkPhase.Sent;
            bool failed = talk.Phase == TalkPhase.Unavailable;
            bool ready = !writing && !waiting;
#if UNITY_WEBGL && !UNITY_EDITOR
            int native = writing ? BrowserClaim(e) : 0;
            if (native == 4) { FinishTalk(); return; }
#else
            int native = 0;
#endif
            bool ime = native != 0 ? native == 3 : talkIme && !string.IsNullOrEmpty(Input.compositionString);
            if (composing && !ime) suppressReturnUntil = VoiceNow+.12;
            composing = ime;
            bool enter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter;
            if (e.type == EventType.KeyUp && enter) talkBusyKey = false;
#if !RIGGEDSCALE_COMON_REHEARSAL
            if (!failed || (e.type == EventType.KeyUp && e.keyCode == KeyCode.Q)) questionHeld = false;
#endif
            if (e.type == EventType.KeyDown && !ime && native < 2)
            {
                if (e.keyCode == KeyCode.Escape) { FinishTalk(); e.Use(); return; }
#if !RIGGEDSCALE_COMON_REHEARSAL
                if (e.keyCode == KeyCode.Q && talk.CanPauseInvites)
                {
                    if (!questionHeld) ToggleQuestions();
                    questionHeld = true;
                    e.Use();
                    return;
                }
                if (ready && e.keyCode == KeyCode.R && CanRepeatReply)
                {
                    Defer(RepeatReply);
                    e.Use();
                    return;
                }
#endif
                if (enter)
                {
                    if (native == 0 && !talkBusyKey && VoiceNow >= suppressReturnUntil)
                    {
                        talkBusyKey = true;
                        if (writing) Defer(SubmitTalk);
                        else if (ready && !talkAudio) FinishTalk();
                    }
                    e.Use();
                    return;
                }
                if (e.character == '\r' || e.character == '\n') { e.Use(); return; }
            }

            var state = talk.Snapshot;
            Color accent = ready && !failed ? talk.Mood == "pleased" || talk.Mood == "calm" ? JadeInk : RiskInk : BrassInk;
            Flood(new Rect(0,0,Screen.width,Screen.height),new Color(0.015f,0f,0f,.09f));
            Flood(Slip(6,7,SlipW,SlipH),new Color(0f,0f,0f,.42f));
            Inset(Slip(0,0,SlipW,SlipH),RuleInk,NightInk);
            Flood(Slip(0,0,SlipW,3),accent);
            Flood(Slip(0,3,3,19),accent);
            Flood(Slip(SlipW-3,3,3,19),accent);
            Flood(Slip(24,56,486,1),RuleInk);
            string mode = Rehearsing ? "담판 연습  ·  자막" : failed ? "기본 판정 자막" :
                talkAudio ? "영어 음성 준비 중" :
                playedTalk && Speaking ? "영어 음성 재생 중" : playedTalk ? "영어 음성 재생 끝" :
                ready ? "한국어 자막" : "컴온  ·  영어 음성";
            PrintTalk(Slip(24,10,274,40),"제" + state.Act + "막    /    거래 " + state.DealIndex + "    /    담판",18,BrassInk);
            PrintTalk(Slip(293,11,217,38),mode,16,QuietInk,TextAnchor.MiddleRight);
            if (playedTalk && Speaking && !view.reduceMotion && talkScale >= .63f && e.type == EventType.Repaint)
            {
                float level = TalkLevel;
                for (int i = 0; i < 5; i++)
                {
                    float bar = 6f + i*4f;
                    Flood(Slip(353+i*8,30-bar*.5f,5,bar),level > i*.18f ? accent : RuleInk);
                }
            }
            PrintTalk(Slip(24,67,300,35),rc.boss.displayName,25,accent,TextAnchor.MiddleLeft,true);
            PrintTalk(Slip(311,68,199,33),ready ? failed ? "기존 계약" : talk.Capped ? "한도 적용" :
                Attitude(talk.Mood) : waiting ? "장부 대조 중" : "심문",17,accent,TextAnchor.MiddleRight);

            string question = waiting ? "잠깐. 장부 좀 펴고." :
                failed ? fallbackJudge?.Text ?? "대답이 없다. 처음 정한 대로 간다." :
                talk.Capped ? "받아들일 수 있는 조건만 장부에 적었다." :
                writing ? BossQuestions.For(state,talk.Proof) : talk.Caption;
            PrintTalk(Slip(24,102,486,86),question,27,PaperInk,TextAnchor.MiddleLeft,true,true);
            Flood(Slip(24,199,486,42),DeskInk);
            bool contradiction = talk.Phase == TalkPhase.Answered && talk.DeniedTag != ItemTag.None;
            Color proof = contradiction || talk.Proof == PledgeProof.Broken ? RiskInk :
                talk.Proof == PledgeProof.Kept ? JadeInk : PaperInk;
            PrintTalk(Slip(37,199,282,42),LedgerEntry(state),17,proof);
            var table = rc.Table;
            string meter = "의심  " + state.Suspicion + (table == null ? "%" : " / " + table.Line);
            PrintTalk(Slip(324,199,172,42),meter,17,
                state.Suspicion >= 60 ? RiskInk : BrassInk,TextAnchor.MiddleRight);
            if (writing)
            {
                PrintTalk(Slip(24,246,486,35),talkError ?? draftTip,16,
                    talkError != null || draftRisk ? RiskInk : QuietInk);
                Inset(Slip(24,286,486,86),talkError == null ? BrassInk : RiskInk,new Color32(18,11,10,255));
                if (native == 0)
                {
                    GUI.SetNextControlName(TalkFieldName);
                    talkField.fontSize = Mathf.Max(11,Mathf.RoundToInt(18f*talkScale));
                    string change = GUI.TextArea(Slip(36,291,462,75),draft,BossTalk.Limit,talkField);
                    if (change != draft) ChangeDraft(change);
                    if (talkFocus && e.type == EventType.Repaint)
                    {
                        GUI.FocusControl(TalkFieldName);
                        talkFocus = false;
                    }
                    if (draft.Length == 0 && !ime)
                        PrintTalk(Slip(43,291,434,34),"뭐라고 둘러댈까?",17,QuietInk);
                }
                string disclosure = Rehearsing ? "이 기기에서만 연습합니다. 입력은 전송하지 않습니다." :
                    "입력·장부는 Gemini에, 영어 답은 Cartesia에 전송";
                PrintTalk(Slip(24,374,430,28),disclosure,14,QuietInk);
                PrintTalk(Slip(454,374,56,28),draft.Length+"/64",14,QuietInk,TextAnchor.MiddleRight);
                PrintTalk(Slip(24,398,486,27),Rehearsing ? "거래마다 한 번  ·  답을 쓰는 동안 저울은 멈춥니다." :
                    "개인정보 금지  ·  서버에 임의 설치·회차 번호, 빌드, 기기 종류 전송",14,QuietInk);
                if (TalkButton(1,Slip(24,439,174,52),"침묵하기",false,19)) FinishTalk();
                if (TalkButton(2,Slip(211,439,299,52),Rehearsing ? "대꾸하기" : "동의하고 보내기",true) && !ime)
                    Defer(SubmitTalk);
            }
            else
            {
#if !RIGGEDSCALE_COMON_REHEARSAL
                if (talk.CanPauseInvites) FailedQuestions();
                else
#endif
                    PrintTalk(Slip(24,250,486,65),"나    “" + talkQuote + "”",17,QuietInk,TextAnchor.MiddleLeft,false,true);
                ContractSlip(waiting,accent);
                ReplyControls(waiting);
#if !RIGGEDSCALE_COMON_REHEARSAL
                if (ready && e.type == EventType.Repaint) ReplyPainted(failed);
#endif
            }
        }
    }
}
#endif
