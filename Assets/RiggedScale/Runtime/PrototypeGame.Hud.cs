using System.Collections.Generic;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>
    /// 화면의 글과 단추, 마우스와 자판. 무엇을 어디에 그리는지는 Core의 Hud가 정하고, 여기는 그것을 그리고(HudPainter) 누른 것을 실행한다.
    /// 규칙만 건드리는 단추는 HudCommands가, 끌기와 소리, 새 판, 리플레이처럼 장치가 필요한 일은 여기서 한다.
    /// </summary>
    public sealed partial class PrototypeGame
    {
        readonly Hud hud = new Hud();
        readonly HudView view = new HudView();
        HudPainter painter;
        float hudScale = 1f;            // 화면 단위 하나가 몇 픽셀인가
        Vector2 pointer;                // 마우스의 자리 (픽셀, 왼쪽 위가 원점)

        // 단추와 마우스 입력은 GUI 패스 도중에 상태를 바꾸지 않고 다음 Update에서 순서대로 실행한다
        readonly List<System.Action> pending = new List<System.Action>();
        readonly List<System.Action> running = new List<System.Action>();
        readonly GridSnapper snapper = new GridSnapper();

        /// <summary>화면의 글과 단추를 그리는 것. 테스트와 스크린샷이 제대로 그려졌는지 보려고 쓴다.</summary>
        public int HudQuads { get { return painter == null ? 0 : painter.Quads; } }
        public int HudMissingGlyphs { get { return painter == null ? 0 : painter.Missing; } }
        public bool HudSupported { get { return painter != null && painter.Supported; } }
        /// <summary>아직 그리는 중인 소품 그림의 수.</summary>
        public int HudIconsWaiting { get { return HudIcons.Waiting; } }

        void BuildHud()
        {
            EnableObserver();
            look.ObserveSampling = observe;
            useGUILayout = false;       // GUILayout을 쓰지 않으므로 Layout 이벤트를 받지 않는다
            painter = new HudPainter();
            view.project = Project;
            view.touch = Application.isMobilePlatform || SystemInfo.deviceType == DeviceType.Handheld;
            view.fileExport = Application.platform != RuntimePlatform.WebGLPlayer;
        }

        // Normalised camera coordinates keep the two axes independent.
        // A rounded HDR target need not have exactly the window aspect.
        Vector3 WindowPoint(Vec3f p)
        {
            Vector3 point = cam.WorldToViewportPoint(root.TransformPoint(V(p)));
            return new Vector3(point.x * Screen.width, point.y * Screen.height, point.z);
        }

        /// <summary>저울 좌표가 화면의 어디인가 (화면 단위). 흔들리는 카메라까지 따라간다.</summary>
        Vec2f Project(Vec3f p)
        {
            Vector3 s = WindowPoint(p);
            return new Vec2f(s.x / hudScale, (Screen.height - s.y) / hudScale);
        }

        void Defer(System.Action action) { pending.Add(action); }

        void RunPending()
        {
            if (pending.Count == 0) return;
            // 먼저 비우고 실행한다: 실행 도중에 새로 들어온 것은 다음 프레임에 돌고, 예외가 나도 같은 것을 되풀이하지 않는다
            reportAt = 0f;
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

        // ───────────── 한 프레임 ─────────────

        void OnGUI()
        {
            if (rc == null || painter == null) return;
            Event e = Event.current;
            if (exposing) { ExposeGui(e); return; }
#if RIGGEDSCALE_COMON
            if (HandleTalkGui(e)) return;
#endif
            Vector2 at = PointerOverride.HasValue ? new Vector2(PointerOverride.Value.x, Screen.height - PointerOverride.Value.y) : e.mousePosition;
            // WebKit reports float.MaxValue when a touch leaves the canvas. Never raycast it.
            // A touch release can still use the last contact, a hover must be cleared.
            if (Mathf.Abs(at.x) < 1e6f && Mathf.Abs(at.y) < 1e6f) pointer = at;
            else if (!view.mouseDown) pointer = new Vector2(-1f, -1f);
            if (e.type == EventType.Repaint) { DrawScreen(); return; }
            // 창 밖에서 뗀 것도 받는다
            if (e.rawType == EventType.MouseUp) { if (e.button == 0) PointerUp(pointer); return; }
            switch (e.type)
            {
                case EventType.MouseDown: PointerDown(pointer, e.button); e.Use(); break;
                case EventType.MouseDrag: if (volumeHeld) SetVolumeAt(pointer.x / hudScale); break;
                case EventType.KeyDown: KeyDown(e.keyCode); e.Use(); break;
                case EventType.KeyUp: keysDown.Remove(e.keyCode); break;
            }
        }

        void DrawScreen()
        {
            // 연출: 3초의 비네트, 되감기의 스캔라인과 플래시. 글과 단추보다 먼저 그려 그 아래에 깔린다
            DrawFxOverlay(Screen.width, Screen.height);
            Compose();
            painter.Draw(hud.g, hudScale, Screen.width, Screen.height);
            ObservePaint();
        }

        void Compose()
        {
            float was = view.clock;
            FillView();
            float dt = view.clock - was;
            if (replaying) hud.BuildReplay(view, replayClip, replayTime, replayExporting, dt);
            else hud.Build(view, dt);
        }

        /// <summary>
        /// 글과 단추만 검은 바탕에 따로 그린 그림. 화면이 정말 그려지는지 테스트와 스크린샷이 픽셀로 확인하는 데 쓴다:
        /// 셰이더와 글꼴을 다 읽고 사각형을 만들어도, 메시의 설정이 틀리면 오류 하나 없이 아무것도 나오지 않는다.
        /// </summary>
        public Color32[] HudPicture()
        {
            int w = Screen.width, h = Screen.height;
            if (rc == null || painter == null) return new Color32[w * h];
            Compose();
            RenderTexture before = RenderTexture.active;
            RenderTexture into = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            RenderTexture.active = into;
            GL.Clear(true, true, Color.black);
            painter.Draw(hud.g, hudScale, w, h);
            var picture = new Texture2D(w, h, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, w, h), 0, 0, false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(into);
            Color32[] pixels = picture.GetPixels32();
            Destroy(picture);
            return pixels;
        }

        void FillView()
        {
            hudScale = HudLayout.Scale(Screen.width, Screen.height);
            view.rc = rc;
#if RIGGEDSCALE_COMON
            view.canTalk = TalkAllowed && rc.Table?.Switched!=true && (rc.ShopOpen || (rc.Table != null && rc.State == DealState.CollapseJudge)) &&
                talk.Eligible(rc);
            view.promisedTag = TalkAllowed ? talk.Reminder(rc) : ItemTag.None;
#endif
            view.meta = meta;
            view.drag = drag;
            if (!view.touch && Input.touchCount > 0) view.touch = true;
            view.w = Screen.width / hudScale;
            view.h = Screen.height / hudScale;
            view.mouseX = pointer.x / hudScale;
            view.mouseY = pointer.y / hudScale;
            view.clock = CaptureDirector.DisplayTime;
            // Time.time follows Unity's maximum frame step. The display clock is
            // unscaled and can jump several seconds between two button paints.
            view.buttonClock = CaptureDirector.Film ? view.clock : PlayerTime.Current.Presentation(Time.time);
            view.paused = pause.IsPaused;
            view.unfocused = pause.ByFocus && !pause.ByUser;
            view.demo = demo;
            view.openAll = unlockAllCycles;
            // 무대의 시각(멈추면 안 흐른다)으로 적어 둔 것을 화면의 시각으로 옮긴다
            float shift = view.clock - stageClock;
            view.lockLevel = lockLevel;
            view.lockAt = lockAt + shift;
            view.maintAt = maintAt + shift;
            view.landed = goldShown ? gold.Landed(rc.SinceVerdict) : 0f;
            view.volume = SoundVolume;
            view.muted = SoundMuted;
            view.canReplay = CanReplay;
            view.exporting = replayExporting;
            if (view.debug && Time.frameCount % 15 == 0) view.debugText = DebugText();
        }

        // ───────────── 마우스 ─────────────

        Vector2 pressAt;
        float pressTime;
        int pressFrame;
        bool volumeHeld;
        float volumeX, volumeW;

        void PointerDown(Vector2 at, int button)
        {
            if (replaying)
            {
                // Never pass a replay tap to the underlying shop or verdict.
                if (!replayExporting && button == 0 && hud.g.At(at.x / hudScale, at.y / hudScale).act == HudAct.CloseReplay)
                    Defer(StopReplay);
                return;
            }
            if (button == 1)
            {
                if (rc.Table?.Held==true) return;
                // 들고 있으면 취소하고, 접시 위 소품이면 가방으로 돌려보낸다
                if (drag.Active) Defer(CancelDrag);
                else if (rc.State == DealState.Placement && !pause.IsPaused) Defer(() => TakeBack(at));
                return;
            }
            if (button != 0) return;
            if (at.x >= 0f && at.y >= 0f && at.x < Screen.width && at.y < Screen.height)
            {
                view.pressX = at.x / hudScale;
                view.pressY = at.y / hudScale;
                view.pressClock = view.clock;
            }
            if (drag.Carried)       // 눌러서 집은 소품: 떼도 손에 붙어 있고, 다시 누르는 자리에 놓는다
            {
                HudHit tap = hud.g.At(at.x / hudScale, at.y / hudScale);
                if (tap.act == HudAct.PlaceCell || tap.act == HudAct.TurnItem || tap.act == HudAct.ReturnItem
                    || tap.act == HudAct.PutBack || tap.act == HudAct.Pause || tap.act == HudAct.PanView)
                {
                    if (tap.on) Defer(() =>
                    {
                        if (!drag.Carried) return;
                        Act(tap);
                        snapper.Reset();
                        if (!drag.Active) EndGhost();
                    });
                    else if (!string.IsNullOrEmpty(tap.why)) view.Say(tap.why, true);
                }
                else if (tap.act != HudAct.Block) Defer(() => EndDrag(at));
                return;
            }
            pressAt = at;
            pressTime = PlayerTime.Display;
            pressFrame = Time.frameCount;
            view.mouseDown = true;
            HudHit hit = hud.Press(at.x / hudScale, at.y / hudScale);
            if (observe && hit.act == HudAct.Grab && hit.on) Debug.Log("[입력] 집기 " + pressFrame);
            if (hit.act == HudAct.None)
            {
                if (rc.State == DealState.Placement && !pause.IsPaused) Defer(() => BeginDrag(PanItemAt(at)));
                return;
            }
            if (!hit.on)
            {
                if (!string.IsNullOrEmpty(hit.why)) view.Say(hit.why, true);
                return;
            }
            if (hit.act == HudAct.Volume)
            {
                volumeHeld = true;
                volumeX = hit.x;
                volumeW = hit.w;
                SetVolumeAt(at.x / hudScale);
            }
            else if (hit.press)
            {
                ObservePress("down", hit.act);
                Defer(() => Act(hit));
            }
        }

        void PointerUp(Vector2 at)
        {
            volumeHeld = false;
            if (!view.mouseDown) return;
            view.mouseDown = false;
            bool touch = view.touch || Input.touchSupported;
            bool click = DragSession.IsTap(touch, (at - pressAt).magnitude, Screen.height,
                PlayerTime.Display - pressTime, Time.frameCount - pressFrame);
            if (observe && drag.Active)
                Debug.Log("[입력] 놓기 " + pressFrame + " " + Time.frameCount + " " + (PlayerTime.Display - pressTime) + " " + click);
            HudHit hit = hud.Release(at.x / hudScale, at.y / hudScale);
            Defer(() =>
            {
                if (drag.Active)
                {
                    if (click) drag.Carry();
                    else EndDrag(at);
                }
                else if (hit.act != HudAct.None && !hit.press) Act(hit);
            });
        }

        void SetVolumeAt(float x) { SetSound(Mathf.Clamp01((x - volumeX) / Mathf.Max(1f, volumeW)), SoundMuted); }

        // ───────────── 자판 ─────────────

        readonly HashSet<KeyCode> keysDown = new HashSet<KeyCode>();

        void KeyDown(KeyCode key)
        {
            // 누르고 있으면 되풀이해서 온다. 처음 한 번만 받는다: Space를 오래 눌러도 화면이 줄줄이 넘어가지 않는다
            if (key == KeyCode.None || !keysDown.Add(key)) return;
            if (replaying)
            {
                if (!replayExporting && (key == KeyCode.Escape || key == KeyCode.Space)) Defer(StopReplay);
                return;
            }
            if (view.atDoor)
            {
                if (key == KeyCode.Space || key == KeyCode.Return || key == KeyCode.KeypadEnter) Defer(EnterDeal);
                else if (key == KeyCode.M) Defer(() => SetSound(SoundVolume, !SoundMuted));
                return;
            }
            if (view.voicePanel)
            {
                if (key == KeyCode.Escape || key == KeyCode.P) Defer(() => view.voicePanel = false);
                return;
            }
            if (view.coinBook)
            {
                if (key == KeyCode.Escape || key == KeyCode.Space || key == KeyCode.Return || key == KeyCode.KeypadEnter || key == KeyCode.P)
                    Defer(() => view.coinBook = false);
                else if (key == KeyCode.LeftArrow || key == KeyCode.RightArrow)
                    Defer(() => view.coinFocus = (view.coinFocus + (key == KeyCode.LeftArrow ? -1 : 1) + BossCoin.Count) % BossCoin.Count);
                return;
            }
            if (view.route && !pause.IsPaused)
            {
                if (key == KeyCode.Escape || key == KeyCode.Space || key == KeyCode.Return || key == KeyCode.KeypadEnter)
                    Defer(() => view.route = false);
                return;
            }
            if (key == KeyCode.Escape && drag.Active) { Defer(CancelDrag); return; }
            if (key == KeyCode.Escape || key == KeyCode.P) { Defer(TogglePause); return; }
            if (key == KeyCode.F1 && (Application.isEditor || Debug.isDebugBuild)) { view.debug = !view.debug; view.debugText = DebugText(); return; }
            if (pause.IsPaused) return;
            if (rc.Table != null && !drag.Active && CounterKey(key)) return;
            switch (key)
            {
                case KeyCode.R:
                    if (drag.Active) { drag.Rotate(); snapper.Reset(); }
                    else Defer(() => rc.RequestRewind());
                    break;
                case KeyCode.Z: Defer(view.TogglePanView); break;
                case KeyCode.E:
                    if (rc.CanSleight) Defer(() => Act(new HudHit { act = HudAct.Sleight, on = true }));
                    break;
                case KeyCode.Backspace: Defer(() => rc.RequestRewind()); break;
                case KeyCode.F:
                    if (!drag.Active && rc.CanDistract) Defer(() => Act(new HudHit { act = HudAct.Distract, on = true }));
                    break;
                case KeyCode.H:
                    if (!drag.Active && rc.Rush != null && rc.State == DealState.Placement)
                        Defer(() => Act(new HudHit { act = HudAct.Assist, on = true }));
                    break;
                case KeyCode.Space: Defer(() => Primary(false)); break;
                case KeyCode.Return:
                case KeyCode.KeypadEnter: Defer(() => Primary(true)); break;
                case KeyCode.Alpha1:
                case KeyCode.Alpha2:
                case KeyCode.Alpha3:
                    int pick = key - KeyCode.Alpha1;
                    if (rc.State == DealState.Maintenance && rc.LootOpen) Defer(() => Act(new HudHit { act = HudAct.Loot, a = pick, on = true }));
                    break;
            }
        }

        bool CounterKey(KeyCode key)
        {
            var table = rc.Table;
            if (table.Held || table.HasQuestion && !view.editOffer && !view.panZoom)
            {
                if (key>=KeyCode.Alpha1 && key<=KeyCode.Alpha3)
                {
                    int choice=(int)(key-KeyCode.Alpha1);
                    bool plea=table.Asking;
                    if (choice<table.OptionCount) Defer(() => {
                        if (rc.Table==table && table.Asking==plea)
                            Act(new HudHit {act=HudAct.Testimony,a=choice,on=true});
                    });
                    return true;
                }
                if (table.Held) return key!=KeyCode.Return && key!=KeyCode.KeypadEnter && key!=KeyCode.Space;
            }
            bool placing = rc.State == DealState.Placement;
            if (!placing && rc.State != DealState.Countdown) return false;
            if (placing && (view.editOffer || view.panZoom)) return false;
            HudAct act;
            int arg=0;
            int index=key>=KeyCode.Alpha1 && key<=KeyCode.Alpha6 ? key-KeyCode.Alpha1 :
                key>=KeyCode.Keypad1 && key<=KeyCode.Keypad6 ? key-KeyCode.Keypad1 : -1;
            if (index>=0)
            {
                bool say = placing && rc.Table.Choice == -1;
                if (say && index>=rc.Table.OptionCount) return true;
                act = say ? HudAct.Testimony : HudAct.TrickCard;
                arg = index + (say ? 0 : 1);
            }
            else if (!placing && key==KeyCode.C) act = HudAct.Protect;
            else return false;
            Defer(() => Act(new HudHit { act = act, on = true, a = arg }));
            return true;
        }

        void Primary(bool enter)
        {
            HudAct act = HudCommands.Primary(view, enter);
            if (act != HudAct.None) Act(new HudHit { act = act, on = true });
        }

        // ───────────── 단추 ─────────────

        /// <summary>단추 하나를 실행한다.</summary>
        void Act(HudHit hit)
        {
            if (VoiceControl(hit) || view.voicePanel) return;
#if RIGGEDSCALE_COMON
#if !RIGGEDSCALE_COMON_REHEARSAL
            if (hit.act == HudAct.WriteStory) { if (hit.on) BeginStory(); return; }
#endif
            if (hit.act == HudAct.Parley)
            {
                if (hit.on && (rc.ShopOpen || (rc.Table != null && rc.State == DealState.CollapseJudge))) BeginTalk();
                return;
            }
#endif
            if ((hit.act == HudAct.Sleight || hit.act == HudAct.Distract) && (replaying || pause.IsPaused)) return;
            if (rc.InFall && !pause.IsPaused && hit.act != HudAct.SkipFall && hit.act != HudAct.Pause) return;
            ObservePress("apply", hit.act);
            int choice = rc.Table?.Choice ?? -1;
            TrickKind card = rc.Table?.Card.Kind ?? TrickKind.None;
            bool defended = rc.Table?.Checkup.Protected ?? false;
            if (HudCommands.Run(view, hit))
            {
                CounterInputFx(hit.act, choice, card, defended);
                director.Action(hit.act);
                if (Clicks(hit.act)) PlayFx(FxSound.Remove);
                return;
            }
            switch (hit.act)
            {
                case HudAct.Enter: EnterDeal(); break;
                case HudAct.Rush:
                    if (demo || rc.acts.Length != 5 || (!view.atDoor && (rc.Rush == null || !rc.Rush.Cleared))) break;
                    if (view.atDoor) EnterCounter();
                    StartRun(rush: new RushRun());
                    break;
                case HudAct.Raise:
                case HudAct.Bank:
                case HudAct.Again:
                    if (rc.Rush == null || !rc.Rush.Settled || rc.Rush.Lost != (hit.act == HudAct.Again)) break;
                    var table = rc.Rush.Next(hit.act == HudAct.Raise);
                    if (table != null)
                    {
                        StartRun(rush: table);
                        Foley(hit.act == HudAct.Bank ? "cash_count" : hit.act == HudAct.Raise ? "coin_drop" : "paper_slide", .66f);
                    }
                    break;
                case HudAct.Door:
                    if (rc.Rush != null) StartRun(boot: true);
                    break;
                case HudAct.Picture: SetPicture((view.picture + 1) % 3, true); break;
                case HudAct.Motion: view.reduceMotion = !view.reduceMotion; SaveAccessibility(); break;
                case HudAct.Captions: view.captions = !view.captions; SaveAccessibility(); break;
                case HudAct.Grab: BeginDrag(hit.a); break;
                case HudAct.NewRun:
                    cycle = view.nextCycle;
                    job = view.nextJob;
                    seed = NextSeed(seed);
                    StartRun();
                    break;
                case HudAct.RetryDeal:
                    if (HudCommands.NeedsRetry(rc)) StartRun(retry: true);
                    break;
                case HudAct.SameSeed: StartRun(); break;
                case HudAct.Pause:
                case HudAct.Resume: TogglePause(); PlayFx(FxSound.Remove); break;
                case HudAct.Mute: SetSound(SoundVolume, !SoundMuted); break;
                case HudAct.Replay: StartReplay(); break;
                case HudAct.Export: if (view.fileExport) StartCoroutine(ExportReplay(DefaultReplayDir())); break;
                case HudAct.Debug: RunDebug(hit.a); break;
            }
        }

        /// <summary>제 소리가 따로 없는 단추: 가벼운 딸깍 소리를 낸다.</summary>
        static bool Clicks(HudAct act)
        {
            switch (act)
            {
                case HudAct.PanView:
                case HudAct.CoinBook:
                case HudAct.PickCoin:
                case HudAct.CloseCoins:
                case HudAct.InspectFate:
                case HudAct.Route:
                case HudAct.CloseRoute:
                case HudAct.Select:
                case HudAct.Tab:
                case HudAct.Timer:
                case HudAct.MoveSlot:
                case HudAct.Cycle:
                case HudAct.Job:
                case HudAct.ThrowItem:
                case HudAct.ThrowCell:
                case HudAct.ThrowTime:
                case HudAct.CancelThrow:
                case HudAct.CancelBurn:
                case HudAct.Search:
                case HudAct.NextDeal:
                case HudAct.Continue: return true;
                default: return false;
            }
        }

        void RunDebug(int what)
        {
            switch (what)
            {
                case 0: UsePhysX = !usePhysX; break;
                case 1: sim.manualDamping = !sim.manualDamping; break;
                case 2: rc.debugRustyAxis = !rc.debugRustyAxis; break;
                case 3: rc.debugShakyHand = !rc.debugShakyHand; break;
                case 4: rc.DebugJumpToAct((rc.ActIndex + 1) % rc.acts.Length); view.Say(rc.boss.displayName + "로 건너뛰었다", false); break;
                case 5: rc.DebugForceCounter(); break;
            }
            view.debugText = DebugText();
        }

        string DebugText()
        {
            return (usePhysX ? "PhysX로 계산, 최대 차이 " + sim.MaxDiffDeg.ToString("0.000") + "°\n감쇠를 직접 넣기 " + (sim.manualDamping ? "켬" : "끔") : "해석 적분기로 계산")
                + "\n시드 " + seed + " · 화질 " + look.Step + "단계 · 사각형 " + painter.Quads;
        }

        void TogglePause()
        {
            // 메뉴를 열 때 드래그 중이면 취소한다 (명세 2.2)
            if (drag.Active) CancelDrag();
            view.voicePanel = false;
            pause.ToggleUser();
            SaveSoundIfChanged();
        }

        // ───────────── 고른 소품 ─────────────

        void ClearSelection() { view.selected = 0; }

        /// <summary>정비 화면에서 가방의 소품을 고른다 (눌러서 고르는 것과 같다). 스크린샷 모드가 쓴다.</summary>
        public void SelectInBag(int uid) { view.selected = uid; }

        // ───────────── 접시 위 마우스 ─────────────

        bool SceneRay(Vector2 at, out Ray ray)
        {
            ray = default;
            if (!(at.x >= 0f && at.y >= 0f && at.x < Screen.width && at.y < Screen.height)) return false;
            ray = cam.ViewportPointToRay(new Vector3(at.x / Screen.width, 1f - at.y / Screen.height, 0f));
            return true;
        }

        bool TryGetPanCell(Vector2 at, int cols, int rows, out int col, out int row)
        {
            col = row = 0;
            if (!SceneRay(at, out Ray ray)) return false;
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

        // 솟은 물건의 윗면을 눌렀을 때 바닥까지 연장하면 다음 줄이나 접시 밖을 고르게 된다.
        // 화면에서 가장 앞에 있는 실제 모델의 회전된 경계부터 검사한다. 빈틈은 기존 칸 판정이 받는다.
        int VisibleItemAt(Ray ray)
        {
            int found = 0;
            float nearest = float.PositiveInfinity;
            foreach (var p in rc.layout.placed)
            {
                if (p.cell.z == PlacedItem.HangLayer || !itemViews.TryGetValue(p.uid, out var item) || !item.activeSelf) continue;
                Transform basis = item.transform;
                Ray local = new Ray(basis.InverseTransformPoint(ray.origin), basis.InverseTransformVector(ray.direction));
                Bounds bounds = item.GetComponent<Renderer>().localBounds;
                ItemDef def = rc.layout.DefOf(p.uid);
                if (def.IsCover)
                {
                    // 늘어진 자락의 폭을 윗면까지 적용하면 이웃 칸의 물건을 잘못 집는다.
                    // 덮개 윗면은 실제로 덮는 칸의 폭만 받고, 접시 바닥은 아래에서 따로 판정한다.
                    Vec3f box = ItemModels.BoxOf(def);
                    bounds.center = new Vector3(0f, bounds.center.y, 0f);
                    bounds.size = new Vector3(def.coverSize.x * ScaleGeometry.CellSize / box.x, bounds.size.y,
                        def.coverSize.y * ScaleGeometry.CellSize / box.z);
                }
                if (!bounds.IntersectRay(local, out float distance)) continue;
                float world = (basis.TransformPoint(local.GetPoint(distance)) - ray.origin).sqrMagnitude;
                if (world >= nearest) continue;
                nearest = world;
                found = p.uid;
            }
            return found;
        }

        /// <summary>그 자리의 접시 위 소품. 위에 있는 것부터: 천, 2층, 1층, 접시 밑에 건 것. 없으면 0.</summary>
        int PanItemAt(Vector2 at)
        {
            if (!SceneRay(at, out Ray ray)) return 0;
            int visible = VisibleItemAt(ray);
            if (visible != 0) return visible;
            int col, row;
            snapper.Reset();
            bool on = TryGetPanCell(at, 1, 1, out col, out row);
            snapper.Reset();
            if (!on) return 0;
            PanLayout layout = rc.layout;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                PlacedItem p = layout.placed[i];
                ItemDef d = layout.DefOf(p.uid);
                if (d != null && d.IsCover && col >= p.cell.x && col < p.cell.x + d.coverSize.x && row >= p.cell.y && row < p.cell.y + d.coverSize.y) return p.uid;
            }
            for (int layer = 1; layer >= 0; layer--)
            {
                int index = layout.OccupantAt(col, row, layer);
                if (index >= 0) return layout.placed[index].uid;
            }
            for (int i = 0; i < layout.placed.Count; i++)
                if (layout.placed[i].cell.z == PlacedItem.HangLayer && layout.placed[i].cell.x == col) return layout.placed[i].uid;
            return 0;
        }

        // ───────────── 드래그 ─────────────

        /// <summary>오른쪽 접시의 편집 시점. 가방에서 집을 때와 저울에서 다시 집을 때 모두 같은 경로다.</summary>
        public bool PanZoomed { get { return view.panZoom; } }

        public int PickAtScreenPoint(Vector3 screen)
        {
            return rc.State == DealState.Placement ? PanItemAt(new Vector2(screen.x, Screen.height - screen.y)) : 0;
        }

        public void BeginDrag(int uid)
        {
            if (uid == 0 || !drag.Begin(uid)) return;
            view.FocusHeldItem();
            snapper.Reset();
            if (CaptureDirector.DisplayTime >= nextFoley && !rc.layout.IsPlaced(uid))
            {
                Foley("bag_search", 0.36f);
                nextFoley = CaptureDirector.DisplayTime + 0.72f;
            }
        }

        void EndDrag(Vector2 at)
        {
            if (!drag.Active) return;
            float x = at.x / hudScale, y = at.y / hudScale;
            int cols, rows, col, row;
            drag.Footprint(out cols, out rows);
            if (hud.OverShelf(x, y)) drag.DropOnBag();          // 접시에서 집은 소품이면 가방으로 돌아간다
            else if (hud.g.At(x, y).act == HudAct.None && TryGetPanCell(at, cols, rows, out col, out row))
            {
                string reason;
                if (!drag.DropAt(col, row, out reason)) view.Say(reason, true);
            }
            CancelDrag();                                        // 격자 밖, 보스 접시, 다른 판: 원래 자리 그대로
        }

        void CancelDrag()
        {
            drag.Cancel();
            EndGhost();
        }

        /// <summary>접시 위 소품을 바로 가방으로.</summary>
        void TakeBack(Vector2 at)
        {
            if (hud.g.At(at.x / hudScale, at.y / hudScale).act != HudAct.None) return;
            int uid = PanItemAt(at);
            if (uid != 0 && drag.Begin(uid)) drag.DropOnBag();
        }

        void EndGhost()
        {
            snapper.Reset();
            view.dragNote = "";
            view.dropPreview = null;
            HideGhost();
        }

        void HideGhost()
        {
            if (ghost == null) return;
            ghost.SetActive(false);
            ghostCells.SetActive(false);
        }

        /// <summary>들고 있는 소품이 놓일 자리를 비춰 보인다. 들고 있지 않으면 마우스 밑의 소품을 찾아 둔다 (설명을 띄운다).</summary>
        void SyncPointer()
        {
            view.hoverUid = 0;
            view.dropPreview = null;
            if (rc.State != DealState.Placement || pause.IsPaused)
            {
                if (ghost != null && ghost.activeSelf) HideGhost();
                return;
            }
            float x = pointer.x / hudScale, y = pointer.y / hudScale;
            bool overScene = hud.g.At(x, y).act == HudAct.None && !hud.OverShelf(x, y);
            view.dragNote = "";
            if (!drag.Active)
            {
                HideGhost();
                if (overScene) view.hoverUid = PanItemAt(pointer);
                return;
            }
            ItemDef def = drag.Def;
            int cols, rows, col, row;
            drag.Footprint(out cols, out rows);
            if (def == null || !overScene || !TryGetPanCell(pointer, cols, rows, out col, out row))
            {
                HideGhost();
                return;
            }
            bool ok = rc.TryPreviewMove(drag.Uid, col, row, drag.Rotated, drag.WalkDir, out var move, out var reason);
            Cell3 cell = ok ? move.Cell : new Cell3(col, row, 0);
            if (!ok) view.dragNote = reason ?? "";
            else if (!drag.Carried && rc.Rush == null) view.dropPreview = move;
            Vec3f pos, size;
            float yaw;
            StagePose.Item(def, cell, drag.Rotated, out pos, out size, out yaw);
            // 놓을 소품이 유리처럼 비친다. 밑에는 차지할 칸이 깔린다. 놓을 수 있으면 초록, 없으면 붉은빛
            ghostMaterial.color = ok ? new Color(0.25f, 1f, 0.40f, 0.55f) : new Color(1f, 0.16f, 0.12f, 0.55f);
            ghost.GetComponent<MeshFilter>().sharedMesh = MeshBank.Item(def);
            ghost.transform.localPosition = V(pos) + Vector3.up * (0.004f + 0.002f * Mathf.Sin(CaptureDirector.DisplayTime * 6f));
            ghost.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            ghost.transform.localScale = new Vector3(size.x * 1.02f, def.IsCover ? size.y : size.y * 1.02f, size.z * 1.02f);
            bool turned = yaw != 0f, flat = cell.z != PlacedItem.HangLayer;
            ghostCells.transform.localPosition = new Vector3(pos.x, -ScaleGeometry.PanDrop + 0.0015f, pos.z);
            ghostCells.transform.localScale = new Vector3((turned ? size.z : size.x) + 0.006f, 0.0012f, (turned ? size.x : size.z) + 0.006f);
            ghostCells.SetActive(flat);
            ghost.SetActive(true);
        }
    }
}
