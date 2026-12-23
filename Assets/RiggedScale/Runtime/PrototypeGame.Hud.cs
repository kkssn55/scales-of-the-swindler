using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>임시 화면 (IMGUI). 2D 가방, 프리뷰, 상점·수리·합성, 결과와 정산을 글자와 버튼으로 보여 준다.</summary>
    public sealed partial class PrototypeGame
    {
        // 정비 단계의 합성에서만 쓰는 선택 (눌러서 고른다). 배치 단계는 드래그다.
        bool hasSelection;
        int selectedUid;
        string message = "";
        Vector2 bagScroll;
        // 버튼과 마우스 입력은 GUI 패스 도중에 상태를 바꾸지 않고 다음 Update에서 순서대로 실행한다
        readonly System.Collections.Generic.List<System.Action> pending = new System.Collections.Generic.List<System.Action>();
        readonly System.Collections.Generic.List<System.Action> running = new System.Collections.Generic.List<System.Action>();
        readonly GridSnapper snapper = new GridSnapper();
        readonly GUIContent rowContent = new GUIContent();

        const int ZoneScene = 0, ZoneBag = 1, ZonePanel = 2;
        Vector2 panelScroll;

        void ClearSelection()
        {
            hasSelection = false;
        }

        void Select(int uid)
        {
            if (hasSelection && selectedUid == uid) { ClearSelection(); return; }
            hasSelection = true;
            selectedUid = uid;
        }

        /// <summary>정비 화면에서 가방의 소품을 고른다 (눌러서 고르는 것과 같다). 스크린샷 모드가 쓴다.</summary>
        public void SelectInBag(int uid)
        {
            hasSelection = true;
            selectedUid = uid;
        }

        void EndGhost()
        {
            snapper.Reset();
            HideGhost();
        }

        void HideGhost()
        {
            if (ghost == null) return;
            ghost.SetActive(false);
            ghostCells.SetActive(false);
        }

        void Defer(System.Action action) { pending.Add(action); }

        void RunPending()
        {
            if (pending.Count == 0) return;
            // 먼저 비우고 실행한다: 실행 도중에 새로 들어온 것은 다음 프레임에 돌고, 예외가 나도 같은 것을 되풀이하지 않는다
            running.AddRange(pending);
            pending.Clear();
            try
            {
                for (int i = 0; i < running.Count; i++) running[i]();
            }
            finally
            {
                running.Clear();
            }
        }

        static Font hudFont;
        static bool hudFontTried;

        /// <summary>
        /// Linux에서는 기본 글꼴이 한글을 못 그리는 일이 있어, 설치된 한글 글꼴이 있으면 그것을 쓴다.
        /// Windows와 macOS는 기본 글꼴이 시스템 한글 글꼴로 넘어가므로 건드리지 않는다.
        /// </summary>
        static void UseKoreanFontOnLinux()
        {
            if (!hudFontTried)
            {
                hudFontTried = true;
                if (Application.platform == RuntimePlatform.LinuxPlayer || Application.platform == RuntimePlatform.LinuxEditor)
                {
                    string[] wanted = { "NanumGothic", "Noto Sans CJK KR", "NanumBarunGothic", "UnDotum" };
                    string[] installed = Font.GetOSInstalledFontNames();
                    for (int i = 0; i < wanted.Length && hudFont == null; i++)
                        if (System.Array.IndexOf(installed, wanted[i]) >= 0) hudFont = Font.CreateDynamicFontFromOSFont(wanted[i], 13);
                }
            }
            if (hudFont != null) GUI.skin.font = hudFont;
        }

        GUIStyle mutedTextStyle;         // 일시정지 메뉴의 "소리 꺼짐" (굵은 주황 글자)

        void TogglePause()
        {
            // 메뉴를 열 때 드래그 중이면 취소한다 (명세 2.2)
            if (drag.Active) CancelDrag();
            pause.ToggleUser();
            SaveSoundIfChanged();
        }

        void OnGUI()
        {
            if (rc == null) return;
            // 패널 크기는 화면 높이에 비례하고, 글자를 읽을 수 있게 0.6배에서 멈춘다.
            // 그래도 패널 사이가 좁은 창에서는 카메라 시야각을 넓혀 천칭을 그 사이에 넣는다 (HudLayout, SyncEnvironment).
            float scale = HudLayout.Scale(Screen.height);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            Event e = Event.current;
            UseKoreanFontOnLinux();
            Vector2 pointer = e.mousePosition;
            if (PointerOverride.HasValue)
                pointer = new Vector2(PointerOverride.Value.x / scale, (Screen.height - PointerOverride.Value.y) / scale);

            // 연출: 3초의 비네트, 되감기의 스캔라인과 플래시. 패널보다 먼저 그려 그 아래에 깔린다
            DrawFxOverlay(w, h);

            // 리플레이: 게임의 패널은 그리지 않고 리플레이의 글만 그린다
            if (replaying)
            {
                DrawReplayOverlay(w, h);
                return;
            }

            // 진엔딩: 기폭 순간 화면이 0.2초 동안 하얗게 날아간다
            if (rc.State == DealState.TrueEnding)
            {
                float flash = EndingPlan.FlashAlpha(rc.EndingTime, rc.rules.endingBlastSec);
                if (flash > 0f)
                {
                    Color before = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, flash);
                    GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
                    GUI.color = before;
                }
            }

            if (pause.ByUser)
            {
                // 일시정지 메뉴가 열려 있는 동안에는 다른 패널을 그리지 않는다: 메뉴 밖 입력은 없다
                DrawPauseMenu(w, h);
                if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Escape || e.keyCode == KeyCode.P))
                {
                    Defer(TogglePause);
                    e.Use();
                }
                return;
            }

            const float m = HudLayout.Margin;
            var left = new Rect(m, m, HudLayout.LeftWidth, h - 2f * m);
            var right = new Rect(w - m - HudLayout.RightWidth, m, HudLayout.RightWidth, h - 2f * m);

            GUILayout.BeginArea(left, GUI.skin.box);
            DrawStatus();
            DrawBag();
            GUILayout.EndArea();

            GUILayout.BeginArea(right, GUI.skin.box);
            // 소품이 30종이라 상점과 정비 도구가 길다. 패널 안에서 스크롤한다
            panelScroll = GUILayout.BeginScrollView(panelScroll);
            DrawStatePanel();
            GUILayout.EndScrollView();
            DrawDebug();
            GUILayout.EndArea();

            DrawGauge(new Rect(w * 0.5f - 200f, h - 70f, 400f, 50f));

            int zone = left.Contains(pointer) ? ZoneBag : right.Contains(pointer) ? ZonePanel : ZoneScene;
            if (e.type == EventType.KeyDown) HandleKey(e);
            if (rc.State == DealState.Placement)
            {
                Vector2 mouse = pointer;
                if (e.rawType == EventType.MouseUp && e.button == 0)
                {
                    // 놓기: 접시 칸이면 배치, 가방 위면 가방으로, 그 밖이면 취소
                    Defer(() => EndDrag(mouse, scale, zone));
                }
                else if (e.type == EventType.MouseDown && e.button == 1)
                {
                    Defer(CancelDrag);
                    e.Use();
                }
                else if (e.type == EventType.MouseDown && e.button == 0 && zone == ZoneScene)
                {
                    Defer(() => BeginDragFromPan(mouse, scale));
                    e.Use();
                }
                else if (e.type == EventType.Repaint)
                {
                    UpdateGhost(mouse, scale, zone);
                    DrawDragLabel(mouse);
                }
            }
            else if (ghost.activeSelf && e.type == EventType.Repaint)
            {
                HideGhost();
            }
        }

        void HandleKey(Event e)
        {
            switch (e.keyCode)
            {
                case KeyCode.R: if (drag.Active) { drag.Rotate(); snapper.Reset(); } e.Use(); break;
                case KeyCode.F: if (drag.Active) drag.FlipWalkDir(); e.Use(); break;
                case KeyCode.Escape:
                    if (drag.Active) Defer(CancelDrag);
                    else Defer(TogglePause);
                    e.Use();
                    break;
                case KeyCode.P: Defer(TogglePause); e.Use(); break;
                case KeyCode.Backspace: rc.RequestRewind(); e.Use(); break;
                case KeyCode.Space: Defer(PrimaryAction); e.Use(); break;
            }
        }

        // ───────────── 일시정지 메뉴 ─────────────

        void DrawPauseMenu(float w, float h)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = old;

            GUILayout.BeginArea(new Rect(w * 0.5f - 170f, h * 0.5f - 185f, 340f, 370f), GUI.skin.box);
            GUILayout.Label("일시정지");
            GUILayout.Label(DealLine() + " · " + StateName());
            GUILayout.Label("현금 " + rc.bag.cashG + "G · 빚 " + rc.DebtG + "G · 의심 " + rc.Suspicion + "%");
            GUILayout.Label("멈춘 동안에는 3초도, 정비 60초도 흐르지 않는다.");
            GUILayout.Space(8f);
            if (GUILayout.Button("계속 (Esc)", GUILayout.Height(36f))) Defer(TogglePause);
            DrawNewRunButtons();
            GUILayout.Space(8f);
            // 소리: 전체 크기와 음소거. 바꾸면 바로 적용하고 저장한다
            GUILayout.BeginHorizontal();
            // 음소거는 체크 상자 대신: 왼쪽 글이 지금 상태("소리 꺼짐"은 밝은 주황 글자), 오른쪽 버튼이 누르면 할 일("소리 끄기"/"소리 켜기")을 적는다.
            // 어두운 패널 위에서 기본 체크 상자의 윤곽이 잘 안 보였고, 버튼 바탕색은 어두운 스킨에 곱해져 거의 달라 보이지 않아서 글자색으로 알린다
            // 음소거면 굵은 주황 글자. 기본 스킨의 회색 글자색에 곱하면 어두워져서(대비 약 3.4:1) 글자색을 직접 준다(대비 4.5:1 이상)
            if (mutedTextStyle == null)
            {
                mutedTextStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
                Vec3f orange = SoundSettings.MutedTextRgb;
                mutedTextStyle.normal.textColor = new Color(orange.x, orange.y, orange.z);
            }
            if (SoundMuted) GUILayout.Label(SoundSettings.VolumeText(SoundVolume, true), mutedTextStyle, GUILayout.Width(90f));
            else GUILayout.Label(SoundSettings.VolumeText(SoundVolume, false), GUILayout.Width(90f));
            float volume = GUILayout.HorizontalSlider(SoundVolume, 0f, 1f, GUILayout.Width(120f));
            bool muted = SoundMuted;
            if (GUILayout.Button(SoundSettings.MuteButtonText(SoundMuted), GUILayout.Width(94f))) muted = !SoundMuted;
            GUILayout.EndHorizontal();
            if (!Mathf.Approximately(volume, SoundVolume) || muted != SoundMuted) SetSound(volume, muted);
            GUILayout.Space(8f);
            GUILayout.Label("끌어서 놓기 · R 회전 (금괴, 뱀) · F 생물 방향 · 우클릭 취소");
            GUILayout.Label("Space 종/확인 · Backspace 되감기 · Esc/P 일시정지");
            GUILayout.EndArea();
        }

        /// <summary>Space: 소개 건너뛰기, 거래 종, 결과 확인.</summary>
        void PrimaryAction()
        {
            string reason;
            if (rc.State == DealState.DealIntro) rc.SkipIntro();
            else if (rc.State == DealState.Placement) { if (!rc.RingBell(out reason)) message = reason; }
            else if (rc.State == DealState.CollapseJudge) rc.ConfirmResult();
        }

        // ───────────── 왼쪽: 상태와 가방 ─────────────

        void DrawStatus()
        {
            RoundDef round = rc.Round;
            GUILayout.Label((demo ? "사기꾼의 저울 · 데모 (액트 1, 소품 12종)" : "사기꾼의 저울 · 2단계 · " + rc.Cycle + "회차"
                    + (rc.Job != JobKind.None ? " · " + JobName(rc.Job) : ""))
                + (pause.ByFocus ? "  [창이 비활성이라 멈춤]" : ""));
            GUILayout.Label(DealLine() + "  상태 " + StateName());
            GUILayout.Label("요구 금괴 " + round.requiredBars + "개 · 지급 " + round.requiredBars * round.payoutPerBarG + "G"
                + (rc.ActiveCounter != CounterKind.None ? " · " + CounterName(rc.ActiveCounter) + " 켜짐" : ""));
            string env = EnvLine();
            if (env != null) GUILayout.Label(env);
            if (BossFx.Snapping(rc)) GUILayout.Label("보스가 손가락을 탁탁 튕긴다 (의심 " + BossFx.SnapSuspicion + "% 이상)");
            else if (BossFx.Presenting(rc) != CounterKind.None) GUILayout.Label("보스가 " + WithObjectParticle(CounterName(rc.ActiveCounter)) + " 꺼낸다");
            if (rc.Mods.sealedTags != ItemTag.None) GUILayout.Label("봉인된 태그: " + TagNames(rc.Mods.sealedTags) + " (접시에 올릴 수 없다)");
            if (rc.memory.inspectTags != ItemTag.None) GUILayout.Label("검사 강화: " + TagNames(rc.memory.inspectTags) + " 소품이 있으면 흔적 +1");
            if (rc.CashDiscardedG > 0 && (rc.State == DealState.DealIntro || rc.State == DealState.Placement))
                GUILayout.Label("! 가방이 넘쳐 현금 " + rc.CashDiscardedG + "G를 버렸다");
            GUILayout.Label("의심 " + rc.Suspicion + "% · 빚 " + rc.DebtG + "G · 되감기 " + rc.RewindLeft + "회"
                + (rc.CurseRustyAxis ? " · [녹슨 축]" : "") + (rc.CurseShakyHand ? " · [떨리는 손]" : ""));
            GUILayout.Label("현금 " + rc.bag.cashG + "G · 가방 " + rc.bag.SlotsUsed(rc.rules) + "/" + rc.rules.bagSlots + "칸 · "
                + rc.bag.WeightKg(rc.rules).ToString("0.00") + "/" + rc.rules.bagMaxKg.ToString("0") + " kg");
            if (rc.BarShortageWarning && (rc.State == DealState.DealIntro || rc.State == DealState.Placement))
                GUILayout.Label("! 가방의 금괴가 요구 수량보다 적다. 거래 포기만 가능하다.");
            if (!string.IsNullOrEmpty(message)) GUILayout.Label("→ " + message);
        }

        /// <summary>"액트 2/5 맹인 감정사 · 거래 6/20". 보스가 한 명뿐이면 액트는 적지 않는다.</summary>
        string DealLine()
        {
            string act = rc.acts.Length > 1 ? "액트 " + (rc.ActIndex + 1) + "/" + rc.acts.Length + " " : "";
            return act + rc.boss.displayName + " · 거래 " + rc.DealNumber + "/" + rc.TotalDeals;
        }

        static string CounterName(CounterKind kind)
        {
            switch (kind)
            {
                case CounterKind.HeatLamp: return "백열등";
                case CounterKind.Stethoscope: return "청진기";
                case CounterKind.WoodPlank: return "나무판";
                case CounterKind.HolyFire: return "성화";
                case CounterKind.SealTopTwoTags: return "봉인";
                default: return "없음";
            }
        }

        static string TagNames(ItemTag tags)
        {
            if (tags == ItemTag.None) return "없음";
            string s = "";
            if ((tags & ItemTag.IceHeat) != 0) s += "[얼음/열] ";
            if ((tags & ItemTag.Magnetic) != 0) s += "[자성] ";
            if ((tags & ItemTag.Living) != 0) s += "[생물] ";
            if ((tags & ItemTag.Hollow) != 0) s += "[속 파내기] ";
            if ((tags & ItemTag.Conceal) != 0) s += "[은폐/천] ";
            return s.TrimEnd();
        }

        /// <summary>환경 기믹이 있으면 플레이어가 아는 만큼만 적는다 (2단계 명세 2.5). 없으면 null.</summary>
        string EnvLine()
        {
            RoundMods mods = rc.Mods;
            if (mods.env == EnvKind.Basement)
            {
                if (rc.EnvIntelKnown) return "지하실: 전차가 " + mods.envT0.ToString("0.0") + "초에 지나간다 (첩보)";
                return "지하실: 전차가 " + (rc.TramIsEarly ? "일찍 (0.5초나 1.0초)" : "늦게 (1.5초나 2.0초)") + " 지나간다";
            }
            if (mods.env == EnvKind.Ship)
            {
                float tilt = EnvView.FloorTiltDeg(rc);
                int dir = EnvView.FloorTiltDirection(rc);
                return "밀수선: 바닥 " + tilt.ToString("+0.0;-0.0") + "° " + (dir > 0 ? "↗ 더 기우는 중" : "↘ 돌아오는 중")
                    + " · 위상 " + Mathf.RoundToInt(mods.envPhase * Mathf.Rad2Deg) + "°";
            }
            return null;
        }

        string StateName()
        {
            switch (rc.State)
            {
                case DealState.DealIntro: return "거래 소개";
                case DealState.Placement: return "배치";
                case DealState.Countdown:
                    if (rc.Phase == CountdownPhase.Inspection) return "보스 검사";
                    if (rc.Phase == CountdownPhase.RewindPlayback) return "되감는 중";
                    return "3초 (" + (rc.StepIndex * ScaleGeometry.Dt).ToString("0.00") + ")";
                case DealState.CollapseJudge: return "판정";
                case DealState.Maintenance: return "정비 " + rc.MaintenanceTimeLeft.ToString("0") + "초";
                case DealState.ActSettlement: return "액트 정산";
                case DealState.TrueEnding: return "진엔딩";
                default: return "런 종료";
            }
        }

        void DrawBag()
        {
            GUILayout.Space(6f);
            bool placing = rc.State == DealState.Placement;
            bool maintenance = rc.State == DealState.Maintenance;
            bool tidy = maintenance && rc.MaintPhase == MaintenancePhase.Tidy;
            bool reorder = tidy || (maintenance && rc.MaintPhase == MaintenancePhase.Open && (rc.SearchNoticed || rc.InspectorKnownMask != 0));
            GUILayout.Label(reorder ? "가방 (▲▼로 자리 바꾸기 · 3칸씩 한 줄 · ◀ 열리는 칸)"
                : maintenance ? "가방 (눌러서 고르기)" : "가방 (끌어서 접시에 놓기 · R 회전 · F 생물 방향 · 우클릭 취소)");
            bagScroll = GUILayout.BeginScrollView(bagScroll);
            string reason;

            for (int i = 0; i < rc.bag.items.Count; i++)
            {
                ItemInstance it = rc.bag.items[i];
                bool onPan = rc.layout.IsPlaced(it.uid);
                GUILayout.BeginHorizontal();
                int itemUid = it.uid;
                bool marked = (drag.Active && drag.Uid == itemUid) || (maintenance && hasSelection && selectedUid == itemUid);
                string label = (marked ? "▶ " : "") + ItemLabel(it) + (onPan ? "  [저울]" : "");
                if (reorder)
                {
                    // 수색에 대비한 정리: ▲▼를 앞에 두고(긴 이름에 밀려 나가지 않게) 칸 번호, 이름, 수색 점수만 적는다
                    int index = i;
                    if (GUILayout.Button("▲", GUILayout.Width(24f), GUILayout.Height(24f))) Defer(() => rc.TryMoveInBag(itemUid, index - 1));
                    if (GUILayout.Button("▼", GUILayout.Width(24f), GUILayout.Height(24f))) Defer(() => rc.TryMoveInBag(itemUid, index + 1));
                    int slot = rc.BagSlotOf(itemUid);
                    int score = rc.SearchScoreOf(it);
                    int knownMask = tidy ? rc.TidyKnownMask
                        : (rc.SearchNoticeLine != RunController.NoLine ? 1 << rc.SearchNoticeLine : 0) | rc.InspectorKnownMask;
                    label = (slot + 1) + (it.data.bagSlots > 1 ? "~" + (slot + it.data.bagSlots) : "") + "칸 " + it.DisplayName
                        + " " + it.Durability + "/" + it.data.maxDurability + (it.IsContraband ? " 밀수" : "")
                        + (score > 0 ? " · " + score + "점" : "") + (knownMask != 0 && rc.ItemInMask(itemUid, knownMask) ? " ◀" : "");
                }
                // 내구도 1 경고: 가방의 줄도 2 Hz로 붉게 뛴다
                Color rowColor = GUI.color;
                if (WearFx.Active(rc.State) && WearFx.Warns(it))
                    GUI.color = Color.Lerp(Color.white, new Color(1f, 0.25f, 0.2f), 0.7f * WearFx.Pulse(Time.unscaledTime));
                bool rowClicked = BagRow(label, itemUid, placing, maintenance);
                GUI.color = rowColor;
                if (rowClicked) Defer(() => Select(itemUid));
                if (tidy && GUILayout.Button("버림", GUILayout.Width(40f), GUILayout.Height(24f))) Defer(() => rc.TryDiscard(itemUid));
                if (maintenance && rc.MaintPhase == MaintenancePhase.Open)
                {
                    // 수색을 받는 동안(정리, 결과)에는 수리 버튼을 그리지 않는다
                    GUI.enabled = rc.CanRepair(it.uid, out reason);
                    if (GUILayout.Button("수리 " + it.RepairCostG + "G", GUILayout.Width(reorder ? 62f : 82f), GUILayout.Height(24f)))
                        Defer(() => { string why; if (!rc.TryRepair(itemUid, out why)) message = why; });
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            int sacks = Bag.CashSlots(rc.bag.cashG, rc.rules);
            for (int s = 0; s < sacks; s++)
            {
                int uid = Bag.CashUid(s);
                bool onPan = rc.layout.IsPlaced(uid);
                string label = (drag.Active && drag.Uid == uid ? "▶ " : "") + "현금 자루 " + rc.bag.CashSackG(s, rc.rules) + "G ("
                    + rc.bag.CashSackKg(s, rc.rules).ToString("0.00") + " kg)" + (onPan ? "  [저울]" : "");
                BagRow(label, uid, placing, false);
                GUI.enabled = true;
            }
            GUILayout.EndScrollView();

            if (drag.Active)
            {
                ItemDef def = drag.Def;
                if (def != null)
                    GUILayout.Label("들고 있는 소품: " + def.displayName + (def.CanRotate ? (drag.Rotated ? " (가로)" : " (세로)") : "")
                        + (def.HasDirection ? (drag.WalkDir > 0 ? " (바깥으로)" : " (안쪽으로)") : "")
                        + (def.kind == ItemKind.UnderWeight ? " (접시 밑 고리: 열만 고른다)" : ""));
            }
        }

        /// <summary>
        /// 가방의 한 줄. 배치 단계에서는 드래그의 출발점이다 (누르는 순간 집는다).
        /// 정비 단계에서는 버튼이고, 눌렸으면 true. 그 밖의 상태에서는 꺼져 있다.
        /// </summary>
        bool BagRow(string label, int uid, bool placing, bool clickable)
        {
            if (!placing)
            {
                GUI.enabled = clickable;
                return GUILayout.Button(label, GUILayout.Height(24f));
            }
            rowContent.text = label;
            Rect r = GUILayoutUtility.GetRect(rowContent, GUI.skin.button, GUILayout.Height(24f));
            GUI.Label(r, rowContent, GUI.skin.button);
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
            {
                Defer(() => BeginDrag(uid));
                e.Use();
            }
            return false;
        }

        /// <summary>이름 뒤에 목적격 조사를 붙인다: 받침이 있으면 "을", 없으면 "를".</summary>
        static string WithObjectParticle(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            char last = name[name.Length - 1];
            bool hangul = last >= 0xAC00 && last <= 0xD7A3;
            bool batchim = hangul && (last - 0xAC00) % 28 != 0;
            return name + (hangul && !batchim ? "를" : "을");
        }

        static string ItemLabel(ItemInstance it)
        {
            // 내구도 1 경고: 임시 화면에는 가방 아이콘이 없어서 균열 대신 글자로 표시한다
            string s = (WearFx.Warns(it) ? "[금 감] " : "") + it.DisplayName + "  내구 " + it.Durability + "/" + it.data.maxDurability;
            if (it.TraceTotal > 0) s += " · 흔적 " + it.TraceTotal;
            if (it.IsRampage) s += " · 폭주!";
            if (it.IsContraband) s += " · 밀수품";
            for (int part = 0; part <= 2; part++)
            {
                ItemInstance p = part == 0 ? it : it.CoreAt(part - 1);
                if (p == null || !p.data.hasTimer) continue;
                s += p.data.hasTimer2 ? " · " + p.Timer.ToString("0.0") + "~" + p.Timer2.ToString("0.0") + "초" : " · T " + p.Timer.ToString("0.0") + "초";
            }
            return s;
        }

        // ───────────── 오른쪽: 상태별 패널 ─────────────

        void DrawStatePanel()
        {
            string reason;
            switch (rc.State)
            {
                case DealState.DealIntro:
                    GUILayout.Label(rc.boss.displayName + "가 정품 추를 올린다.");
                    DrawWeights(rc.Round);
                    DrawCounterNotes();
                    if (GUILayout.Button("건너뛰기 (Space)")) Defer(PrimaryAction);
                    break;

                case DealState.Placement:
                    DrawWeights(rc.Round);
                    DrawCounterNotes();
                    DrawPreview();
                    DrawTimers();
                    DrawJobPanel();
                    float limit = rc.PlacementLimitSec;
                    if (limit > 0f) GUILayout.Label("남은 시간 " + Mathf.Max(0f, limit - rc.StateTime).ToString("0.0") + "초");
                    bool canRing = rc.CanRingBell(out reason);
                    if (!canRing) GUILayout.Label(reason);
                    GUI.enabled = canRing;
                    int rampage = WearFx.RampageOnPan(rc);
                    if (GUILayout.Button("거래 종 (Space)" + (rampage > 0 ? "  · 폭주 " + rampage : ""), GUILayout.Height(34f))) Defer(PrimaryAction);
                    GUI.enabled = true;
                    DrawBellDots(GUILayoutUtility.GetLastRect());      // 종 테두리의 붉은 점: 저울 위 폭주 소품 수
                    if (rc.TrueEndingOn && rc.IsLastAct && rc.IsLastRoundOfAct)
                    {
                        // 3회차의 마지막 거래: 종 옆의 [기폭] (2단계 명세 3.3)
                        bool canBlow = rc.CanDetonate(out reason);
                        GUI.enabled = canBlow;
                        if (GUILayout.Button("기폭" + (canBlow ? "" : "  (" + reason + ")"), GUILayout.Height(30f)))
                            Defer(() => { string why; if (!rc.Detonate(out why)) message = why; });
                        GUI.enabled = true;
                    }
                    if (GUILayout.Button("거래 포기 (의심 +" + rc.boss.forfeitAdd + ")")) Defer(() => rc.Forfeit());
                    break;

                case DealState.Countdown:
                    GUILayout.Label(rc.Phase == CountdownPhase.Inspection ? "보스가 저울을 살핀다…" : "각도 " + rc.CurrentThetaDeg.ToString("+0.00;-0.00") + "°");
                    if (rc.Knocked) GUILayout.Label("보스가 소품을 두드린다 (의심 +" + rc.boss.traceKnockAdd + ")");
                    if (rc.ClothStripped) GUILayout.Label("보스가 천을 벗겼다");
                    if (EnvView.CoverBurnedNow(rc)) GUILayout.Label("성화에 천이 탔다");
                    if (EnvView.ProbePressing(rc)) GUILayout.Label("청진기가 접시를 누르고 있다");
                    if (rc.Phase == CountdownPhase.Running && rc.CountdownModel.InTram(rc.StepIndex * ScaleGeometry.Dt))
                        GUILayout.Label("전차가 지나간다");
                    GUI.enabled = rc.CanRewind;
                    if (GUILayout.Button("되감기 (Backspace)", GUILayout.Height(30f))) rc.RequestRewind();
                    GUI.enabled = true;
                    break;

                case DealState.CollapseJudge:
                    DrawResult();
                    break;

                case DealState.Maintenance:
                    DrawMaintenance();
                    break;

                case DealState.ActSettlement:
                    SettlementResult s = rc.Settlement;
                    GUILayout.Label("액트 " + s.actNumber + " 정산 · " + rc.boss.displayName);
                    GUILayout.Label("빚 " + s.debtBeforeG + "G × 1.35 = " + s.debtWithInterestG + "G");
                    GUILayout.Label((s.fullRepay ? "전액 상환 " : "의무 상환 ") + s.mandatoryG + "G: " + (s.paid ? "냈다" : "못 냈다"));
                    GUILayout.Label("잔여 빚 " + s.remainingDebtG + "G · 남은 현금 " + s.cashAfterG + "G");
                    if (!s.paid && s.curse != null) GUILayout.Label("연체 " + s.overdueCount + "회: " + s.curse + " 저주가 런 끝까지 남는다");
                    if (s.runOver) GUILayout.Label("런 종료: " + rc.RunOverReason);
                    else if (s.demoEnd)
                    {
                        GUILayout.Label("데모는 여기까지다.");
                        GUILayout.Label("풀버전: 5액트 20거래, 보스 5명, 소품 30종, 드릴 속 파내기, 지하실과 밀수선, 직군 3종과 감찰관, 진엔딩.");
                        GUILayout.Label("데모는 시드를 바꿔 몇 번이든 다시 할 수 있다.");
                    }
                    else if (s.cleared) GUILayout.Label(rc.acts.Length > 1 ? "빚을 다 갚았다. " + rc.Cycle + "회차 클리어" + NextCycleNote() : "프로토타입 클리어");
                    if (rc.CanContinueAfterSettlement)
                    {
                        GUILayout.Label("의심 " + s.suspicionBefore + "% → " + s.suspicionAfter + "% (절반만 이월)");
                        GUILayout.Label("다음 보스: " + rc.acts[rc.ActIndex + 1].displayName);
                        if (rc.InspectorDueThisAct)
                            GUILayout.Label("! 감찰관이 온다: 넘어가면 정리 15초 뒤에 가방 두 줄을 연다" + KnownLinesNote(rc.InspectorKnownMask));
                        if (GUILayout.Button("장물아비를 거쳐 다음 액트로", GUILayout.Height(34f))) Defer(() => rc.ContinueAfterSettlement());
                    }
                    DrawNewRunButtons();
                    break;

                case DealState.RunOver:
                    GUILayout.Label(rc.RunOverReason);
                    DrawNewRunButtons();
                    break;

                case DealState.TrueEnding:
                    switch (rc.Ending)
                    {
                        case EndingPhase.Drop: GUILayout.Label("접시가 떨어진다."); break;
                        case EndingPhase.Blast: GUILayout.Label("기폭."); break;
                        case EndingPhase.Retreat: GUILayout.Label("악마의 손이 물러난다."); break;
                        default:
                            GUILayout.Label("진엔딩");
                            GUILayout.Label("빚 장부는 재가 됐다.");
                            GUILayout.Label("최종 점수: " + rc.EndingScoreG + "G (가방의 현금과 압축 금괴)");
                            DrawNewRunButtons();
                            break;
                    }
                    break;
            }
        }

        /// <summary>이 거래에 걸린 카운터를 한 줄씩 적는다.</summary>
        void DrawCounterNotes()
        {
            RoundMods mods = rc.Mods;
            switch (rc.ActiveCounter)
            {
                case CounterKind.HeatLamp: GUILayout.Label("백열등: 얼음이 " + mods.meltRateMul.ToString("0.#") + "배 빨리 녹는다"); break;
                case CounterKind.Stethoscope: GUILayout.Label("청진기: 1.0~2.0초에 B열을 " + (mods.probeMassKg * 1000f).ToString("0") + " g으로 누르고 녹는 속을 듣는다"); break;
                case CounterKind.WoodPlank: GUILayout.Label("나무판: 자석 힘 " + mods.magnetForceMul.ToString("0.#") + "배, 양쪽에 판 " + mods.boardMassKg.ToString("0.00") + " kg"); break;
                case CounterKind.HolyFire: GUILayout.Label("성화: 천이 1.5초에 탄다. 얼음은 " + mods.meltRateMul.ToString("0.#") + "배"); break;
            }
            if (rc.boss.noExposure) GUILayout.Label("이 보스는 보지 못한다: 노출 없음, 생물 이동마다 +" + rc.boss.livingMoveAdd);
            if (rc.boss.swingAdd > 0) GUILayout.Label(rc.boss.swingLimitDeg.ToString("0") + "° 넘게 흔들리면 성사여도 +" + rc.boss.swingAdd);
            if (rc.boss.exposedLivingAdd > 0) GUILayout.Label("노출된 생물은 개당 +" + rc.boss.exposedLivingAdd);
            if (rc.boss.voidOnExposedContraband) GUILayout.Label("밀수품이 보이면 그 자리에서 파기한다");
            if (rc.boss.suspicionMulPercent != 100) GUILayout.Label("의심 증가 " + (rc.boss.suspicionMulPercent / 100f).ToString("0.#") + "배 · 되감기 +" + rc.boss.rewindAdd);
        }

        void DrawWeights(RoundDef round)
        {
            string s = "보스 추:";
            for (int i = 0; i < round.weights.Length; i++)
                s += " " + round.weights[i].massKg.ToString("0.#") + "kg@" + ScaleGeometry.CellName(round.weights[i].cell.x, round.weights[i].cell.y);
            GUILayout.Label(s);
        }

        void DrawPreview()
        {
            PreviewResult p = rc.PreviewNow;
            GUILayout.Label("프리뷰 (정적 평형각)");
            GUILayout.Label("0초 " + p.theta0.ToString("+0.0;-0.0") + "° · 1.5초 " + p.theta15.ToString("+0.0;-0.0")
                + "° · 3초 " + p.theta30.ToString("+0.0;-0.0") + "°" + (p.magnetUncertain ? " ?" : ""));
            GUILayout.Label("토크 보스 " + p.bossTorque.ToString("0.000") + " · 나 " + p.playerTorque0.ToString("0.000")
                + " → " + p.playerTorque30.ToString("0.000") + " kg·m");
            GUILayout.Label("무게중심 x " + (p.xCom * 100f).ToString("+0.0;-0.0") + " cm · 허용 ±" + (p.toleranceSx / 0.30f * 1000f).ToString("0") + " g (B열 기준)");
            if (p.unstable) GUILayout.Label("! 자석 때문에 불안정하다");
            if (p.magnetUncertain) GUILayout.Label("? 폭주 자석: 정상 극성으로 계산했다");
            GUILayout.Label("보이는 금괴 " + rc.VisibleBars + "/" + rc.Round.requiredBars + " · 흔적 합 " + rc.TraceSumNow
                + (rc.InspectBonusNow > 0 ? " (검사 강화 +1)" : ""));
        }

        void DrawResult()
        {
            DealResult r = rc.Result;
            if (r == null) return;
            GUILayout.Label("판정: " + OutcomeName(r.outcome));
            if (r.stepsRun > 0)
                GUILayout.Label("도장 구간 " + r.windowMinDeg.ToString("+0.00;-0.00") + "° ~ " + r.windowMaxDeg.ToString("+0.00;-0.00")
                    + "° (" + r.stepsRun + "스텝" + (r.usedFallbackSolver ? ", 해석 적분기로 재계산" : "") + ")");
            if (r.committed)
            {
                GUILayout.Label("지급 " + r.payoutG + "G · 가져간 금괴 " + r.barsTaken + "개");
                GUILayout.Label("의심 +" + r.suspicionAdded + " → " + r.suspicionAfter + "%");
                if (r.brokenCount > 0) GUILayout.Label("파손: " + string.Join(", ", r.brokenNames.ToArray()));
                if (r.exposedCount > 0) GUILayout.Label("노출 " + r.exposedCount + "개" + (r.exposedContraband > 0 ? " (밀수품 " + r.exposedContraband + "개는 +" + rc.boss.exposedContrabandAdd + "씩)" : ""));
                if (r.contrabandVoid) GUILayout.Label("밀수품이 보여서 그 자리에서 파기됐다");
                if (r.thrown) GUILayout.Label("도굴꾼: 던진 소품은 돌아오지 않는다 (의심 +" + rc.ThrowSuspicionAdd + ")");
                if (r.burned) GUILayout.Label(r.suspicionReset ? "방화범: 태운 소품은 사라졌고, 의심을 0으로 되돌린 뒤 이번 증가분만 더했다"
                    : "방화범: 태운 소품은 사라졌다. 3초를 끝까지 가지 못해 의심은 그대로다");
                if (r.acidCorroded > 0) GUILayout.Label("폭주한 염산이 가방의 옆 소품 " + r.acidCorroded + "개를 삭였다 (내구도 −1)");
                if (r.knocked) GUILayout.Label("두드림");
                if (r.lv1) GUILayout.Label("같은 태그 2거래 연속 (Lv.1)");
                if (r.counterNewlyActive) GUILayout.Label("보스가 대응을 준비한다: 다음 거래부터 " + CounterName(rc.boss.counter.kind));
                if (r.coverBurned) GUILayout.Label("성화에 천이 탔다");
                if (r.livingMoves > 0) GUILayout.Label("생물 이동 소리 " + r.livingMoves + "번");
                if (r.probeDetected > 0) GUILayout.Label("청진기가 녹는 속 " + r.probeDetected + "개를 찾았다");
                if (r.swung) GUILayout.Label("최대 " + r.maxAbsDeg.ToString("0.0") + "°까지 흔들렸다");
                if (r.rewindPenalty) GUILayout.Label("되감기를 썼다");
                if (r.inspectBonus > 0) GUILayout.Label("검사 강화로 흔적 +1");
                if (r.newInspectTags != ItemTag.None) GUILayout.Label("다음 거래부터 검사 강화: " + TagNames(r.newInspectTags));
                if (r.newSealedTags != ItemTag.None) GUILayout.Label("다음 거래부터 추가 봉인: " + TagNames(r.newSealedTags));
            }
            else
            {
                GUILayout.Label("아직 확정 전이다.");
            }
            GUI.enabled = rc.CanRewind;
            if (GUILayout.Button("되감기 (Backspace)", GUILayout.Height(30f))) rc.RequestRewind();
            GUI.enabled = true;
            if (GUILayout.Button("확인 (Space)", GUILayout.Height(30f))) Defer(PrimaryAction);
            DrawReplayButtons();        // 3초가 진행된 거래가 커밋됐으면: 리플레이 보기, 내보내기
        }

        static string OutcomeName(DealOutcome outcome)
        {
            switch (outcome)
            {
                case DealOutcome.Success: return "성사";
                case DealOutcome.Unlevel: return "수평 실패";
                case DealOutcome.Collapse: return "붕괴";
                case DealOutcome.BarShortage: return "금괴 수량 미달";
                case DealOutcome.Voided: return "즉시 파기";
                case DealOutcome.Forfeit: return "거래 포기";
                default: return "";
            }
        }

        static string JobName(JobKind job)
        {
            switch (job)
            {
                case JobKind.Watchmaker: return "시계공";
                case JobKind.GraveRobber: return "도굴꾼";
                case JobKind.Arsonist: return "방화범";
                default: return "직군 없음";
            }
        }

        readonly float[] trajectory = new float[ScaleGeometry.Steps];
        int throwPickUid, throwPickCol, throwPickRow;
        float throwPickT;

        /// <summary>배치 단계의 직군 패널 (2단계 명세 3.2).</summary>
        void DrawJobPanel()
        {
            string reason;
            switch (rc.Job)
            {
                case JobKind.Watchmaker:
                {
                    GUILayout.Label("시계공: 1.5초만 돈다. 도장 구간 1.0~1.5초, 허용 ±" + rc.ToleranceDeg.ToString("0.0") + "°");
                    // 1.5초 궤적 곡선: 세로 ±5°, 가운데 띠가 허용 범위, 오른쪽 3분의 1이 도장 구간
                    int n = rc.PreviewTrajectory(trajectory);
                    Rect r = GUILayoutUtility.GetRect(200f, 46f);
                    if (Event.current.type == EventType.Repaint && n > 1)
                    {
                        Color old = GUI.color;
                        GUI.color = new Color(0f, 0f, 0f, 0.6f);
                        GUI.DrawTexture(r, Texture2D.whiteTexture);
                        const float range = 5f;
                        float band = rc.ToleranceDeg / range * r.height * 0.5f;
                        float x0 = r.x + r.width * rc.StampStartStep / n;
                        GUI.color = new Color(0.2f, 0.6f, 0.25f, 0.6f);
                        GUI.DrawTexture(new Rect(x0, r.center.y - band, r.xMax - x0, band * 2f), Texture2D.whiteTexture);
                        GUI.color = Color.white;
                        for (int i = 0; i < n; i += 2)
                        {
                            float y = r.center.y - Mathf.Clamp(trajectory[i], -range, range) / range * r.height * 0.5f;
                            GUI.DrawTexture(new Rect(r.x + r.width * i / n, y - 1f, 2f, 2f), Texture2D.whiteTexture);
                        }
                        GUI.color = old;
                    }
                    break;
                }

                case JobKind.GraveRobber:
                {
                    GUILayout.Label("도굴꾼: 한 칸짜리 소품 하나를 보스 접시 빈칸에 던진다 (의심 +" + rc.ThrowSuspicionAdd + ", 소품은 돌아오지 않는다)");
                    if (rc.ThrowPlanned)
                    {
                        ItemInstance planned = rc.bag.Find(rc.ThrowUid);
                        GUILayout.Label("예약: " + (planned != null ? planned.DisplayName : "?") + " → 보스 접시 "
                            + (char)('A' + rc.ThrowCol) + (rc.ThrowRow + 1) + ", " + rc.ThrowT.ToString("0.0") + "초");
                        if (GUILayout.Button("던지기 취소")) Defer(() => rc.CancelThrow());
                        break;
                    }
                    // 고르기: 소품, 칸, 시각
                    ItemInstance pick = rc.bag.Find(throwPickUid);
                    if (pick == null || rc.layout.IsPlaced(throwPickUid)) throwPickUid = 0;
                    for (int i = 0; i < rc.bag.items.Count; i++)
                    {
                        ItemInstance it = rc.bag.items[i];
                        if (!rc.CanPlanThrow(it.uid, FirstFreeBossCol(), FirstFreeBossRow(), 0f, out reason)) continue;
                        int uid = it.uid;
                        if (GUILayout.Toggle(throwPickUid == uid, "던질 소품: " + it.DisplayName, GUI.skin.button) && throwPickUid != uid) throwPickUid = uid;
                    }
                    if (rc.BossCellTaken(throwPickCol, throwPickRow)) { throwPickCol = FirstFreeBossCol(); throwPickRow = FirstFreeBossRow(); }
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("칸 " + (char)('A' + throwPickCol) + (throwPickRow + 1) + " (다음 빈칸)")) NextFreeBossCell();
                    if (GUILayout.Button("−", GUILayout.Width(26f))) throwPickT = Mathf.Max(0f, throwPickT - rc.rules.throwTimeUnitSec);
                    GUILayout.Label(throwPickT.ToString("0.0") + "초", GUILayout.Width(44f));
                    if (GUILayout.Button("+", GUILayout.Width(26f))) throwPickT = Mathf.Min(rc.rules.throwTimeMaxSec, throwPickT + rc.rules.throwTimeUnitSec);
                    GUILayout.EndHorizontal();
                    bool can = throwPickUid != 0 && rc.CanPlanThrow(throwPickUid, throwPickCol, throwPickRow, throwPickT, out reason);
                    GUI.enabled = can;
                    if (GUILayout.Button("던지기 예약"))
                    {
                        int uid = throwPickUid, col = throwPickCol, row = throwPickRow;
                        float t = throwPickT;
                        Defer(() => { string why; if (!rc.TryPlanThrow(uid, col, row, t, out why)) message = why; });
                    }
                    GUI.enabled = true;
                    break;
                }

                case JobKind.Arsonist:
                {
                    GUILayout.Label("방화범: 저울 위 자기 소품 하나를 태운다 (2.0초에 0 kg). 3초를 끝까지 가면 의심이 0에서 다시 시작한다");
                    if (rc.BurnPlanned)
                    {
                        ItemInstance burning = rc.bag.Find(rc.BurnUid);
                        GUILayout.Label("태울 소품: " + (burning != null ? burning.DisplayName : "?"));
                        if (GUILayout.Button("불 끄기")) Defer(() => rc.CancelBurn());
                        break;
                    }
                    for (int i = 0; i < rc.layout.placed.Count; i++)
                    {
                        int uid = rc.layout.placed[i].uid;
                        if (!rc.CanPlanBurn(uid, out reason)) continue;
                        ItemInstance it = rc.bag.Find(uid);
                        if (GUILayout.Button("태우기: " + it.DisplayName))
                            Defer(() => { string why; if (!rc.TryPlanBurn(uid, out why)) message = why; });
                    }
                    break;
                }
            }
        }

        int FirstFreeBossCol()
        {
            for (int i = 0; i < 9; i++) if (!rc.BossCellTaken(i / 3, i % 3)) return i / 3;
            return 0;
        }

        int FirstFreeBossRow()
        {
            for (int i = 0; i < 9; i++) if (!rc.BossCellTaken(i / 3, i % 3)) return i % 3;
            return 0;
        }

        void NextFreeBossCell()
        {
            int start = throwPickCol * 3 + throwPickRow;
            for (int k = 1; k <= 9; k++)
            {
                int i = (start + k) % 9;
                if (rc.BossCellTaken(i / 3, i % 3)) continue;
                throwPickCol = i / 3;
                throwPickRow = i % 3;
                return;
            }
        }

        /// <summary>새 판 버튼: 열린 회차만큼. 데모에서는 하나뿐이다.</summary>
        void DrawNewRunButtons()
        {
            if (demo) { if (GUILayout.Button("새 판 (데모)", GUILayout.Height(28f))) Defer(StartRun); return; }
            int highest = unlockAllCycles ? 3 : meta.HighestCycle;
            GUILayout.BeginHorizontal();
            for (int c = 1; c <= 3; c++)
            {
                int pick = c;
                GUI.enabled = c <= highest;
                if (GUILayout.Button(c == 1 ? "새 판" : c + "회차", GUILayout.Height(28f))) Defer(() => { cycle = pick; StartRun(); });
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            // 직군: 1회차를 깨면 열린다. 다음 새 판부터 적용되고 런 중에는 바꿀 수 없다
            bool jobsOpen = unlockAllCycles || meta.JobsUnlocked;
            GUILayout.BeginHorizontal();
            for (int k = 0; k < 4; k++)
            {
                JobKind pick = (JobKind)k;
                GUI.enabled = jobsOpen || pick == JobKind.None;
                bool on = job == pick;
                if (GUILayout.Toggle(on, JobName(pick), GUI.skin.button, GUILayout.Height(24f)) && !on) job = pick;
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (!jobsOpen) GUILayout.Label("직군 3종은 1회차에서 빚을 다 갚으면 열린다.");
            if (highest < 2) GUILayout.Label("2회차(감찰관)는 1회차에서 빚을 다 갚으면 열린다.");
            else if (highest < 3) GUILayout.Label("3회차(진엔딩)는 2회차에서 감찰관을 두 번 통과하고 빚을 다 갚으면 열린다.");
        }

        string NextCycleNote()
        {
            if (rc.Cycle == 1) return ". 2회차가 열렸다";
            if (rc.Cycle == 2) return rc.InspectorPasses >= rc.rules.inspectorActs.Length ? ". 3회차가 열렸다" : ". 감찰관을 두 번 통과해야 3회차가 열린다";
            return "";
        }

        static string LinesName(int mask)
        {
            string text = "";
            for (int line = 0; line < 6; line++)
                if ((mask & (1 << line)) != 0) text += (text.Length > 0 ? ", " : "") + (line < 3 ? (line + 1) + "번째 가로줄" : (line - 2) + "번째 세로줄");
            return text;
        }

        static string KnownLinesNote(int knownMask)
        {
            if (knownMask == 0) return "";
            return " (아는 줄: " + LinesName(knownMask) + (RunController.CountLines(knownMask) < 2 ? ", 한 줄은 모른다" : "") + ")";
        }

        static string LineName(int line)
        {
            return line < 3 ? "가방 " + (line + 1) + "번째 가로줄" : "가방 " + (line - 2) + "번째 세로줄";
        }

        /// <summary>가방 수색 (2단계 명세 3.3의 1회차 약식): 정리 15초, 그리고 결과.</summary>
        void DrawSearch()
        {
            if (rc.MaintPhase == MaintenancePhase.Tidy && rc.InspectorSearch)
            {
                int known = rc.TidyKnownMask;
                GUILayout.Label("감찰관이 가방을 뒤진다! 정리할 시간 " + rc.MaintenanceTimeLeft.ToString("0") + "초");
                GUILayout.Label("두 줄을 연다" + KnownLinesNote(known) + ". 아는 줄을 지금 열면 " + rc.SearchScoreOfMask(known) + "점");
                GUILayout.Label("흔적 1당 1점, 밀수품 1개당 2점(틀 속에 숨겨도 같다), 현금 4칸 이상이면 +1점.");
                GUILayout.Label("0점이면 통과(의심 −20), 1점이면 그 소품 압수와 의심 +25, 2점 이상이면 체포로 판이 끝난다.");
                GUILayout.Label("왼쪽 목록에서 ▲▼로 자리를 바꾸거나 버린다. 가방은 3칸씩 세 줄이다.");
                if (GUILayout.Button("수색 받기", GUILayout.Height(34f))) Defer(() => rc.ConfirmSearch());
                return;
            }
            if (rc.MaintPhase == MaintenancePhase.Tidy)
            {
                GUILayout.Label("가방 수색! 정리할 시간 " + rc.MaintenanceTimeLeft.ToString("0") + "초");
                int line = rc.TidyLine;
                if (line != RunController.NoLine)
                    GUILayout.Label("첩보로 안 것: " + LineName(line) + "을 연다. 지금 열면 " + rc.SearchScoreOfLine(line) + "점");
                else
                    GUILayout.Label("어느 줄을 열지 모른다 (가로 3줄, 세로 3줄 중 하나)");
                GUILayout.Label("흔적 1당 1점, 밀수품 1개당 2점. 0점이면 의심 −20, 1점 이상이면 그 소품을 압수하고 의심 +25.");
                GUILayout.Label("가방은 3칸씩 세 줄이다. 왼쪽 목록에서 ▲▼로 자리를 바꾸거나 버린다.");
                if (GUILayout.Button("수색 받기", GUILayout.Height(34f))) Defer(() => rc.ConfirmSearch());
                return;
            }
            SearchReport rep = rc.LastSearch;
            if (rep != null)
            {
                GUILayout.Label(rep.inspector ? "감찰관의 수색: 가방 " + LinesName(rep.mask) + "을 열었다"
                    : "수색 결과: " + LineName(rep.line) + "을 열었다" + (rep.lineWasKnown ? " (첩보대로)" : ""));
                GUILayout.Label(rep.passed ? "깨끗하다. 의심 " + rep.suspicionChange.ToString("+0;-0") + " → " + rep.suspicionAfter + "%"
                    : rep.score + "점. 의심 " + rep.suspicionChange.ToString("+0;-0") + " → " + rep.suspicionAfter + "%");
                for (int i = 0; i < rep.seizedNames.Count; i++) GUILayout.Label("압수: " + rep.seizedNames[i]);
                if (rep.seizedCashG > 0) GUILayout.Label("압수: 현금 " + rep.seizedCashG + "G");
            }
            if (GUILayout.Button("확인", GUILayout.Height(34f))) Defer(() => rc.ConfirmSearch());
        }

        void DrawMaintenance()
        {
            string reason;
            if (rc.MaintPhase != MaintenancePhase.Open) { DrawSearch(); return; }
            DrawReplayButtons();        // 앞 거래의 리플레이. 보는 동안 정비 시간은 흐르지 않는다
            switch (rc.CurrentEvent)
            {
                case MaintenanceEvent.FenceHalfPrice: GUILayout.Label("장물아비: 진열 6칸 (3칸 반값, 칸마다 하나씩)"); break;
                case MaintenanceEvent.Intel: GUILayout.Label("첩보"); break;
                default: GUILayout.Label("기본 상점"); break;
            }
            if (rc.SearchNoticed)
                GUILayout.Label("! 수색 예고: 다음 정비가 시작되면 가방 한 줄을 연다"
                    + (rc.SearchNoticeLine != RunController.NoLine ? " (" + LineName(rc.SearchNoticeLine) + ")" : ". 어느 줄인지는 첩보를 사면 안다"));
            if (rc.InspectorKnownMask != 0)
                GUILayout.Label("! 감찰관 예고: 이 액트의 정산 뒤에 가방 두 줄을 연다" + KnownLinesNote(rc.InspectorKnownMask)
                    + (RunController.CountLines(rc.InspectorKnownMask) < 2 && rc.IntelOffered && !rc.IntelBought ? ". 첩보를 사면 두 줄을 다 안다" : ""));
            if (rc.IntelOffered && !rc.IntelBought)
            {
                GUI.enabled = rc.CanBuyIntel(out reason);
                if (GUILayout.Button("첩보 사기  " + rc.IntelPriceG + "G" + (GUI.enabled ? "" : "  (" + reason + ")")))
                    Defer(() => { string why; if (!rc.TryBuyIntel(out why)) message = why; });
                GUI.enabled = true;
            }
            if (rc.Intel != null)
            {
                IntelInfo intel = rc.Intel;
                GUILayout.Label("첩보: 다음 거래 (" + intel.nextBossName + ")");
                DrawWeights(intel.nextRound);
                GUILayout.Label("요구 금괴 " + intel.nextRound.requiredBars + "개 · 카운터 " + CounterName(intel.counter));
                if (intel.env == EnvKind.Basement) GUILayout.Label("전차는 " + intel.envT0.ToString("0.0") + "초에 지나간다");
                else if (intel.env == EnvKind.Ship) GUILayout.Label("파도 위상 " + Mathf.RoundToInt(intel.envPhase * Mathf.Rad2Deg) + "°");
                if (intel.sealedTags != ItemTag.None) GUILayout.Label("봉인될 태그: " + TagNames(intel.sealedTags));
                if (intel.searchLine != RunController.NoLine) GUILayout.Label("수색은 " + LineName(intel.searchLine) + "을 연다");
                if (intel.inspectorMask != 0) GUILayout.Label("감찰관은 가방 " + LinesName(intel.inspectorMask) + "을 연다");
            }

            if (rc.fenceSlots.Count > 0)
            {
                GUILayout.Label("장물아비 진열 (밀수품은 할인하지 않고, 수리할 수 없다)");
                for (int i = 0; i < rc.fenceSlots.Count; i++)
                {
                    FenceSlot slot = rc.fenceSlots[i];
                    int index = i;
                    bool can = rc.CanBuyFence(i, out reason);
                    GUI.enabled = can;
                    string text = (slot.contraband ? "[밀수품] " : "") + slot.def.displayName + "  " + slot.priceG + "G" + (slot.discounted ? " (반값)" : "");
                    if (slot.sold) text += "  (팔림)";
                    else if (!can) text += "  (" + reason + ")";
                    if (GUILayout.Button(text)) Defer(() => { string why; if (!rc.TryBuyFence(index, out why)) message = why; });
                    GUI.enabled = true;
                }
            }
            if (rc.CompressOffered)
            {
                GUI.enabled = rc.CanCompress(out reason);
                if (GUILayout.Button("현금 압축: " + Bag.CompressedGoldDef.cashValueG + "G → 압축 금괴 1칸 3 kg" + (GUI.enabled ? "" : "  (" + reason + ")")))
                    Defer(() => { string why; if (!rc.TryCompress(out why)) message = why; });
                GUI.enabled = true;
            }

            DrawSelectedTools();
            DrawTimers();

            GUILayout.Label("상점 (정가)");
            for (int i = 0; i < rc.catalog.Length; i++)
            {
                ItemDef def = rc.catalog[i];
                if (!rc.IsOnSale(def)) continue;        // 밀수품은 장물아비의 진열 칸에만 나온다
                bool can = rc.CanBuy(def.id, out reason);
                GUI.enabled = can;
                string itemId = def.id;
                if (GUILayout.Button((def.contraband ? "[밀수품] " : "") + def.displayName + "  " + rc.PriceOf(def) + "G" + (can ? "" : "  (" + reason + ")")))
                    Defer(() => { string why; if (!rc.TryBuy(itemId, out why)) message = why; });
                GUI.enabled = true;
            }

            GUILayout.Label("합성: 가방에서 속칸이 빈 틀을 고른 뒤 속을 누른다");
            ItemInstance shell = hasSelection ? rc.bag.Find(selectedUid) : null;
            if (shell != null && shell.Slots > shell.CoreCount)
            {
                for (int i = 0; i < rc.bag.items.Count; i++)
                {
                    ItemInstance core = rc.bag.items[i];
                    if (!shell.CanInsertCore(core)) continue;
                    int shellUid = shell.uid, coreUid = core.uid;
                    if (GUILayout.Button("속 채우기: " + ItemLabel(core)))
                    {
                        Defer(() =>
                        {
                            string why;
                            if (rc.TryCombine(shellUid, coreUid, out why)) ClearSelection();
                            else message = why;
                        });
                    }
                }
            }
            if (rc.bag.Overflowing(rc.rules)) GUILayout.Label("! 가방이 넘쳤다. 정리하지 못하면 넘친 만큼 현금을 버린다.");
            if (GUILayout.Button("다음 거래", GUILayout.Height(34f))) Defer(() => rc.NextDeal());
        }

        /// <summary>정비: 고른 소품에 드릴과 광택제를 쓴다 (2단계 명세 1.3).</summary>
        void DrawSelectedTools()
        {
            ItemInstance target = hasSelection ? rc.bag.Find(selectedUid) : null;
            if (target == null) return;
            string reason;
            int uid = target.uid;
            bool hasDrill = rc.FindTool(ItemKind.Drill) != null, hasPolish = rc.FindTool(ItemKind.Polish) != null;
            if (!hasDrill && !hasPolish) return;
            GUILayout.Label("고른 소품: " + target.DisplayName);
            GUILayout.BeginHorizontal();
            if (hasDrill)
            {
                bool can = rc.CanHollow(uid, out reason);
                GUI.enabled = can;
                if (GUILayout.Button(can ? "속 파내기 (무게 ×0.6, 흔적 +" + (rc.FindTool(ItemKind.Drill).PartRampage ? 2 : 1) + ")" : "속 파내기: " + reason))
                    Defer(() => { string why; if (!rc.TryHollow(uid, out why)) message = why; else message = "속을 팠다. 되돌릴 수 없다"; });
                GUI.enabled = true;
            }
            if (hasPolish)
            {
                bool can = rc.CanPolish(uid, out reason);
                GUI.enabled = can;
                if (GUILayout.Button(can ? "광택제 (흔적 −1)" : "광택제: " + reason))
                {
                    Defer(() =>
                    {
                        string why;
                        bool worked;
                        if (!rc.TryPolish(uid, out worked, out why)) message = why;
                        else message = worked ? "흔적을 하나 지웠다" : "광택제가 듣지 않았다. 이 소품에는 다시 못 쓴다";
                    });
                }
                GUI.enabled = true;
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>화약의 T, 전자석의 켜고 끄는 시각 (0.5초 단위). 배치와 정비에서 바꾼다. 틀 속에 든 것도 나온다.</summary>
        void DrawTimers()
        {
            bool any = false;
            for (int i = 0; i < rc.bag.items.Count; i++)
            {
                ItemInstance it = rc.bag.items[i];
                for (int part = 0; part <= 2; part++)
                {
                    ItemInstance p = part == 0 ? it : it.CoreAt(part - 1);
                    if (p == null || !p.data.hasTimer) continue;
                    if (!any) GUILayout.Label("시각 설정 (" + rc.TimerUnitSec.ToString("0.0") + "초 단위)");
                    any = true;
                    int uid = it.uid, partIndex = part;
                    float t = p.Timer, t2 = p.Timer2, unit = rc.TimerUnitSec;
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(p.data.displayName + (part > 0 ? " (" + it.data.displayName + " 속)" : "")
                        + (p.data.hasTimer2 ? " 켬 " : " T ") + t.ToString("0.0"), GUILayout.Width(150f));
                    if (GUILayout.Button("−", GUILayout.Width(26f))) Defer(() => SetTimer(uid, partIndex, t - unit, t2));
                    if (GUILayout.Button("+", GUILayout.Width(26f))) Defer(() => SetTimer(uid, partIndex, t + unit, t2));
                    if (p.data.hasTimer2)
                    {
                        GUILayout.Label("끔 " + t2.ToString("0.0"), GUILayout.Width(50f));
                        if (GUILayout.Button("−", GUILayout.Width(26f))) Defer(() => SetTimer(uid, partIndex, t, t2 - unit));
                        if (GUILayout.Button("+", GUILayout.Width(26f))) Defer(() => SetTimer(uid, partIndex, t, t2 + unit));
                    }
                    GUILayout.EndHorizontal();
                }
            }
        }

        void SetTimer(int uid, int part, float t, float t2)
        {
            string why;
            if (!rc.TrySetTimer(uid, part, t, t2, out why)) message = why;
        }

        void DrawDebug()
        {
            GUILayout.Label("디버그");
            bool physx = GUILayout.Toggle(usePhysX, " PhysX로 계산 (끄면 해석 적분기)");
            if (physx != usePhysX) Defer(() => UsePhysX = physx);
            if (usePhysX)
            {
                sim.manualDamping = GUILayout.Toggle(sim.manualDamping, " 감쇠 토크 직접 넣기 (명세 3.7)");
                GUILayout.Label("PhysX와 해석 적분기의 최대 차이 " + sim.MaxDiffDeg.ToString("0.000") + "°");
            }
            rc.debugRustyAxis = GUILayout.Toggle(rc.debugRustyAxis, " [녹슨 축] 관성 1.5배");
            rc.debugShakyHand = GUILayout.Toggle(rc.debugShakyHand, " [떨리는 손] 배치 5초");
            GUILayout.BeginHorizontal();
            if (rc.acts.Length > 1 && GUILayout.Button("다음 보스"))
                Defer(() => { rc.DebugJumpToAct((rc.ActIndex + 1) % rc.acts.Length); message = "디버그: " + rc.boss.displayName + "로 건너뛰었다"; });
            if (rc.boss.counter.kind != CounterKind.None && rc.ActiveCounter == CounterKind.None && GUILayout.Button("카운터 켜기"))
                Defer(() => { rc.DebugForceCounter(); message = "디버그: " + CounterName(rc.boss.counter.kind) + "을 켰다"; });
            GUILayout.EndHorizontal();
            if (GUILayout.Button("일시정지 메뉴 (Esc)")) Defer(TogglePause);
        }

        // ───────────── 각도 게이지 ─────────────

        void DrawGauge(Rect r)
        {
            const float range = GaugeText.RangeDeg;
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            float tol = rc.ToleranceDeg;                            // 시계공은 ±1.2°
            GUI.color = new Color(0.2f, 0.6f, 0.25f, 0.6f);        // ±3° 띠
            GUI.DrawTexture(new Rect(r.center.x - tol / range * r.width * 0.5f, r.y, tol / range * r.width, r.height), Texture2D.whiteTexture);
            string now;
            if (rc.State == DealState.Placement)
            {
                Tick(r, rc.PreviewNow.theta0, range, new Color(1f, 1f, 1f, 0.35f));
                Tick(r, rc.PreviewNow.theta15, range, new Color(1f, 1f, 1f, 0.6f));
                Tick(r, rc.PreviewNow.theta30, range, Color.white);
                now = "3초 뒤 " + GaugeText.Readout(rc.PreviewNow.theta30);
            }
            else
            {
                // 판정 화면에서는 빔이 연출로 끝까지 넘어가도, 게이지는 판정이 본 마지막 각도에 머문다
                Tick(r, GaugeDeg, range, Color.yellow);
                now = GaugeText.Readout(GaugeDeg);
            }
            GUI.color = old;
            // 눈금판과 같은 방향: 왼쪽이 보스 쪽이 내려가는 쪽이다. 가운데 줄에는 지금 각도를 글로 적는다 (작은 창에서도 방향과 정도가 읽히게)
            TextAnchor was = GUI.skin.label.alignment;
            GUI.skin.label.alignment = TextAnchor.UpperLeft;
            GUI.Label(new Rect(r.x, r.y - 20f, r.width, 20f), GaugeText.LeftEnd);
            GUI.skin.label.alignment = TextAnchor.UpperRight;
            GUI.Label(new Rect(r.x, r.y - 20f, r.width, 20f), GaugeText.RightEnd);
            GUI.skin.label.alignment = TextAnchor.UpperCenter;
            GUI.Label(new Rect(r.x, r.y - 20f, r.width, 20f), now);
            GUI.skin.label.alignment = was;
        }

        /// <summary>게이지 위의 눈금 하나. 눈금판과 같이 양수(보스 쪽이 내려감)가 왼쪽이다.</summary>
        static void Tick(Rect r, float deg, float range, Color color)
        {
            float x = r.center.x + GaugeText.Position(deg) * r.width * 0.5f;
            GUI.color = color;
            GUI.DrawTexture(new Rect(x - 1.5f, r.y, 3f, r.height), Texture2D.whiteTexture);
        }

        // ───────────── 접시 위 마우스 ─────────────

        bool TryGetPanCell(Vector2 guiMouse, float scale, int cols, int rows, out int col, out int row)
        {
            col = row = 0;
            // 장면은 화면보다 작은 그림에 그릴 수도 있다: 마우스의 픽셀을 그 그림의 픽셀로 바꾼다
            Ray ray = cam.ScreenPointToRay(new Vector3(guiMouse.x * scale, Screen.height - guiMouse.y * scale, 0f) * look.ScreenToScene);
            // Placement에서는 빔이 0°라 접시 면이 수평이다
            var plane = new Plane(Vector3.up, root.TransformPoint(new Vector3(0f, -ScaleGeometry.PanDrop - StageGeometry.PanSink, 0f)));
            float enter;
            if (!plane.Raycast(ray, out enter)) return false;
            Vector3 hit = root.InverseTransformPoint(ray.GetPoint(enter));
            float lx = hit.x - ScaleGeometry.PanCenterX, lz = hit.z;
            if (Mathf.Abs(lx) > 0.1f || Mathf.Abs(lz) > 0.1f) return false;
            snapper.Snap(lx, lz, cols, rows, out col, out row);
            return true;
        }

        // ───────────── 드래그 ─────────────

        void BeginDrag(int uid)
        {
            if (!drag.Begin(uid)) return;
            snapper.Reset();
            message = "";
        }

        /// <summary>접시 위 소품을 눌러서 집는다. 위에 있는 것부터: 천, 2층, 1층.</summary>
        void BeginDragFromPan(Vector2 guiMouse, float scale)
        {
            int col, row;
            snapper.Reset();
            if (!TryGetPanCell(guiMouse, scale, 1, 1, out col, out row)) return;
            snapper.Reset();
            PanLayout layout = rc.layout;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                PlacedItem p = layout.placed[i];
                ItemDef d = layout.DefOf(p.uid);
                if (d == null || !d.IsCover) continue;
                if (col >= p.cell.x && col < p.cell.x + d.coverSize.x && row >= p.cell.y && row < p.cell.y + d.coverSize.y)
                {
                    BeginDrag(p.uid);
                    return;
                }
            }
            for (int layer = 1; layer >= 0; layer--)
            {
                int index = layout.OccupantAt(col, row, layer);
                if (index < 0) continue;
                BeginDrag(layout.placed[index].uid);
                return;
            }
            // 빈 칸을 눌렀으면 그 열의 접시 밑에 건 추를 집는다
            for (int i = 0; i < layout.placed.Count; i++)
            {
                if (layout.placed[i].cell.z != PlacedItem.HangLayer || layout.placed[i].cell.x != col) continue;
                BeginDrag(layout.placed[i].uid);
                return;
            }
        }

        void EndDrag(Vector2 guiMouse, float scale, int zone)
        {
            if (!drag.Active) return;
            int cols, rows, col, row;
            drag.Footprint(out cols, out rows);
            if (zone == ZoneBag)
            {
                drag.DropOnBag();       // 접시에서 집은 소품이면 가방으로 돌아간다
                message = "";
            }
            else if (zone == ZoneScene && TryGetPanCell(guiMouse, scale, cols, rows, out col, out row))
            {
                string reason;
                if (drag.DropAt(col, row, out reason)) message = "";
                else message = reason + " · 원래 자리로 돌렸다";
            }
            drag.Cancel();              // 격자 밖, 보스 접시, 다른 패널: 원래 자리 그대로
            EndGhost();
        }

        void CancelDrag()
        {
            drag.Cancel();
            EndGhost();
        }

        void UpdateGhost(Vector2 guiMouse, float scale, int zone)
        {
            ItemDef def = drag.Def;
            int cols, rows, col, row;
            drag.Footprint(out cols, out rows);
            if (def == null || zone != ZoneScene || !TryGetPanCell(guiMouse, scale, cols, rows, out col, out row))
            {
                HideGhost();
                return;
            }
            Cell3 cell;
            string reason;
            bool ok = drag.CanDropAt(col, row, out cell, out reason);
            Vec3f pos, size;
            float yaw;
            StagePose.Item(def, cell, drag.Rotated, out pos, out size, out yaw);
            // 놓을 소품이 유리처럼 비친다. 밑에는 차지할 칸이 깔린다. 놓을 수 있으면 초록, 없으면 붉은빛
            ghostMaterial.color = ok ? new Color(0.25f, 1f, 0.40f, 0.55f) : new Color(1f, 0.16f, 0.12f, 0.55f);
            ghost.GetComponent<MeshFilter>().sharedMesh = MeshBank.Item(def);
            ghost.transform.localPosition = V(pos) + Vector3.up * (0.004f + 0.002f * Mathf.Sin(Time.unscaledTime * 6f));
            ghost.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            ghost.transform.localScale = new Vector3(size.x * 1.02f, def.IsCover ? size.y : size.y * 1.02f, size.z * 1.02f);
            bool turned = yaw != 0f, flat = cell.z != PlacedItem.HangLayer;
            ghostCells.transform.localPosition = new Vector3(pos.x, -ScaleGeometry.PanDrop + 0.0015f, pos.z);
            ghostCells.transform.localScale = new Vector3((turned ? size.z : size.x) + 0.006f, 0.0012f, (turned ? size.x : size.z) + 0.006f);
            ghostCells.SetActive(flat);
            ghost.SetActive(true);
        }

        /// <summary>들고 있는 소품의 이름을 마우스 옆에 그린다.</summary>
        void DrawDragLabel(Vector2 guiMouse)
        {
            ItemDef def = drag.Def;
            if (def == null) return;
            GUI.Label(new Rect(guiMouse.x + 14f, guiMouse.y + 10f, 220f, 22f), def.displayName, GUI.skin.box);
        }
    }
}
