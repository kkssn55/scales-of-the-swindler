using System.Collections.Generic;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>
    /// 프로토타입 실행기. 빈 장면에서 Play를 누르면 전당포의 방, 천칭, 보스를 코드로 만들고
    /// RunController를 돌린다. 장면은 PrototypeGame.Stage.cs, 화면의 글과 버튼은 PrototypeGame.Hud.cs.
    /// 2단계부터는 보스 5명 20거래를 이어서 돌린다. 방은 하나고, 환경 기믹은 카메라와 조명만 바꾼다.
    /// 판정과 규칙은 전부 RiggedScale.Core에 있고, 이 클래스는 입력을 넘기고 상태를 그리기만 한다.
    /// </summary>
    public sealed partial class PrototypeGame : MonoBehaviour
    {
        /// <summary>장면에 PrototypeGame이 없으면 Play 때 자동으로 하나 만든다. 끄려면 false로.</summary>
        public static bool AutoStartEnabled = true;

        [Header("데이터 (비워 두면 PrototypeContent와 Stage2Content의 기본값)")]
        [SerializeField] ItemDataSO[] items;
        [Tooltip("액트 순서대로의 보스. 비워 두면 보스 5명 20거래")]
        [SerializeField] BossDataSO[] bosses;
        [SerializeField] RunRulesSO rulesData;

        [Header("실행")]
        [SerializeField] int seed = 20261220;
        [Tooltip("켜면 PhysX로, 끄면 해석 적분기로 3초를 계산한다")]
        [SerializeField] bool usePhysX;

        RunController rc;
        ScaleSimulator sim;
        DebrisPool debris;
        DragSession drag;
        readonly PauseState pause = new PauseState();
        bool collapseSpawned;

        /// <summary>지금 돌고 있는 런. 테스트와 디버그용.</summary>
        public RunController Run { get { return rc; } }
        public ScaleSimulator Simulator { get { return sim; } }

        /// <summary>드래그 배치. 화면의 마우스 입력이 이것을 부른다.</summary>
        public DragSession Drag { get { return drag; } }

        /// <summary>일시정지. 멈춘 동안에는 스텝과 모든 타이머, 붕괴 연출이 멈춘다.</summary>
        public PauseState Pause { get { return pause; } }

        /// <summary>붕괴 연출용 파편 풀.</summary>
        public DebrisPool Debris { get { return debris; } }

        /// <summary>켜면 시간이 멈춘다. 일시정지 메뉴는 뜨지 않는다. 스크린샷 모드와 테스트가 연출의 한순간을 붙잡으려고 쓴다.</summary>
        public bool HoldTime { get; set; }

        /// <summary>Full player campaign. Scripted legacy reels and embedded simulations opt in separately.</summary>
        public bool PlayerTable { get; set; }

        /// <summary>켜면 창 포커스를 잃어도 멈추지 않는다 (자동 테스트용).</summary>
        public bool IgnoreFocus { get; set; }

        /// <summary>마우스 대신 쓸 화면 좌표 (픽셀, 왼쪽 아래가 원점). 스크린샷 모드가 드래그 고스트를 보이려고 쓴다.</summary>
        public Vector3? PointerOverride { get; set; }

        /// <summary>플레이어 접시의 칸 (열, 행; 소수면 칸 사이)이 화면에서 어디인지 (픽셀).</summary>
        public Vector3 PanScreenPoint(float col, float row, float height = 0f)
        {
            // 흔들리지 않는 접시(빔 0°)의 자리로 센다: 놓을 때의 출렁임을 마우스가 따라다니지 않는다
            Vec3f p = StagePose.Pan(1, 0f).Point(new Vec3f(ScaleGeometry.PanCenterX + (col - 1f) * ScaleGeometry.CellSize,
                -ScaleGeometry.PanDrop + height, (row - 1f) * ScaleGeometry.CellSize));
            return WindowPoint(p);
        }

        /// <summary>3초 계산을 PhysX로 할지 해석 적분기로 할지. 다음 Countdown부터 적용된다.</summary>
        public bool UsePhysX
        {
            get { return usePhysX; }
            set
            {
                usePhysX = value;
                if (rc != null) rc.SetSolver(usePhysX ? sim : null);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (!AutoStartEnabled) return;
            if (FindFirstObjectByType<PrototypeGame>() != null) return;
            var game = new GameObject("RiggedScale Prototype").AddComponent<PrototypeGame>();
            game.fresh = !Application.isBatchMode && !CaptureDirector.Requested;
            game.PlayerTable = game.fresh || CaptureDirector.InspectionFilm;
        }

        void Start()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++) if (args[i] == "-rs-demo") demo = true;
#if UNITY_WEBGL && !UNITY_EDITOR
            RestoreBrowserSave();
#endif
            ScaleSimulator.ConfigureProject();
            BuildScene();
            BuildHud();
            LoadMeta();
            if (fresh) seed = PlayerPrefs.GetInt(Profile(SeedKey), seed);
            StartRun(true);
        }

        /// <summary>같은 시드로 런을 처음부터 다시 시작한다 (화면의 "같은 판으로"와 같다).</summary>
        public void NewRun() { StartRun(); }

        // 새 판은 시드를 한 걸음 옮긴다: 보스의 추와 상점, 사건이 달라진다. 처음 켠 게임의 첫 판만 언제나 같다
        const string SeedKey = "rigged-scale.seed";
        const string RushKey = "rigged-scale.rush.best";
        bool fresh;                     // 사람이 켠 게임이다: 지난번에 하던 판 다음의 시드로 시작한다 (테스트와 스크린샷은 언제나 같은 시드)

        static int NextSeed(int seed) { return unchecked(seed * 1664525 + 1013904223); }

        // ───── 2단계 묶음 4: 회차, 데모 ─────
        const string MetaKey = "rigged-scale.meta";

        /// <summary>새 판의 회차 (1~3). 열리지 않은 회차는 가장 높은 열린 회차로 내린다.</summary>
        public int cycle = 1;
        /// <summary>무료 데모의 경계로 돌린다 (액트 1, 소품 12종). 실행 인자 -rs-demo로도 켠다.</summary>
        public bool demo;
        /// <summary>회차 잠금을 무시한다 (디버그, 스크린샷, 테스트).</summary>
        public bool unlockAllCycles;
        /// <summary>새 판의 직군. 1회차를 깨야 고를 수 있다 (잠금을 무시하면 언제나).</summary>
        public JobKind job;

        MetaProgress meta = new MetaProgress();
        bool runRecorded;
        float endingReadTime;
        bool endingBlastDone;

        public MetaProgress Meta { get { return meta; } }
        public bool EndingBlastDone { get { return endingBlastDone; } }

        const string DealKey = "rigged-scale.deal";
        // A contest wager must not change the player's retail campaign or
        // unlocks. Browser revision and recovery keys pass through here as well.
        string Profile(string key)
        {
            if (demo) return key + ".demo";
#if RIGGEDSCALE_COMON && RIGGEDSCALE_COMON_REHEARSAL
            return key + ".comon.practice";
#elif RIGGEDSCALE_COMON
            return key + ".comon";
#else
            return key;
#endif
        }

        void LoadMeta()
        {
            // 현재 프로필은 설정을 읽기 전에 정한다.
            meta = MetaProgress.FromText(PlayerPrefs.GetString(Profile(MetaKey), ""));
            view.rushBest = PlayerPrefs.GetInt(Profile(RushKey), 0);
        }

        void SaveChanges(System.Action change)
        {
            try
            {
                change();
#if UNITY_WEBGL && !UNITY_EDITOR
                JournalBrowserSave();
#endif
                PlayerPrefs.Save();
            }
            catch (PlayerPrefsException)
            {
                view.Say("저장할 수 없습니다. 창을 닫으면 이번 진행을 잃습니다", true, 6f);
            }
        }

        bool resolvingDeal;
        string dealStart = "";
        void Checkpoint()
        {
            if (resolvingDeal || rc.Rush != null) return;
            dealStart = rc.SaveDeal();
            if (rc.Table == null || rc.DealNumber > 1) StoreEntry();
        }

        void RememberCounter()
        {
            dealStart = rc.RememberCounter(dealStart);
            StoreEntry();
        }

        void StoreEntry()
        {
            if (!fresh || unlockAllCycles || dealStart.Length == 0) return;
            string data = dealStart;
#if RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL
            if (!demo) data = talkCampaign.Save(data);
#endif
            SaveChanges(() =>
            {
                PlayerPrefs.SetString(Profile(DealKey), data);
                PlayerPrefs.SetString(Profile(MetaKey), meta.ToText());
            });
        }

        /// <summary>끝난 런을 회차 기록에 남긴다 (한 판에 한 번).</summary>
        void RecordRunIfOver()
        {
            if (rc.Rush != null)
            {
                if (runRecorded || !rc.Rush.Settled) return;
                runRecorded = true;
                if (!fresh || unlockAllCycles || rc.Rush.Lost) return;
                int coins = meta.bossCoins | (rc.BossCoins & BossCoin.FullMask);
                bool best = rc.Rush.Cleared && rc.Rush.Total > view.rushBest;
                if (!best && coins == meta.bossCoins) return;
                meta.bossCoins = coins;
                if (best) view.rushBest = rc.Rush.Total;
                SaveChanges(() =>
                {
                    PlayerPrefs.SetString(Profile(MetaKey), meta.ToText());
                    if (best) PlayerPrefs.SetInt(Profile(RushKey), view.rushBest);
                });
                return;
            }
            // 새 수법과 가장 긴 기세는 거래마다 적는다: 판을 끝내지 않고 꺼도 장부에 남는다
            if (!unlockAllCycles && meta.Note(rc) && fresh)
                SaveChanges(() => PlayerPrefs.SetString(Profile(MetaKey), meta.ToText()));
            if (runRecorded) return;
            bool over = rc.State == DealState.RunOver || rc.EndingReached
                || (rc.State == DealState.ActSettlement && rc.Settlement != null && (rc.Settlement.final || rc.Settlement.runOver));
            if (!over) return;
            runRecorded = true;
            if (unlockAllCycles) return;            // 잠금을 무시하고 도는 판(디버그, 스크린샷, 테스트)은 기록하지 않는다
            meta.NoteFate(rc.FinalFate);
            int before = meta.HighestCycle;
            meta.Record(rc);
            if (meta.HighestCycle > before) view.nextCycle = meta.HighestCycle;
            if (fresh) SaveChanges(() =>
            {
                PlayerPrefs.SetString(Profile(MetaKey), meta.ToText());
                PlayerPrefs.DeleteKey(Profile(DealKey));
            });
        }

        void StartRun(bool boot = false, bool retry = false, RushRun rush = null)
        {
            bool returning = boot && rc != null && rc.Rush != null;
            view.note = "";
            view.noteAt = -10f;
            ItemDef[] catalog;
            if (items != null && items.Length > 0)
            {
                catalog = new ItemDef[items.Length];
                for (int i = 0; i < items.Length; i++) catalog[i] = items[i].ToDef();
            }
            else
            {
                catalog = Stage2Items.All();
            }
            BossDef[] acts;
            if (bosses != null && bosses.Length > 0)
            {
                acts = new BossDef[bosses.Length];
                for (int i = 0; i < bosses.Length; i++) acts[i] = bosses[i].ToDef();
            }
            else
            {
                acts = Stage2Content.Campaign();
            }
            RunRules rules = rulesData != null ? rulesData.rules : PrototypeContent.Rules().Quicken();
            if (demo)
            {
                // 데모의 경계 (2단계 명세 4.2): 액트 1의 4거래, 소품 12종, 수색 예고와 현금 압축 없음
                catalog = DemoContent.Items();
                acts = DemoContent.Campaign();
                rules = DemoContent.Rules().Quicken();
            }

            rules.openInspection = PlayerTable && !demo && rush == null;
            string data = rush != null ? "" : retry ? dealStart : boot && fresh && !unlockAllCycles ? PlayerPrefs.GetString(Profile(DealKey), "") : "";
#if RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL
            string savedCampaign = null;
            if (boot && !demo && !retry) data = TalkCampaign.Unpack(data, out savedCampaign);
#endif
            var loaded = RunController.ResumeDeal(data, catalog, acts, rules, usePhysX ? sim : null,
                unlockAllCycles ? 3 : meta.HighestCycle, unlockAllCycles || meta.JobsUnlocked);
            // 첫 거래는 같은 시드로 재현한다. 그 뒤에는 이 거래의 기록을 읽을 수 있을 때만 교체한다.
            if (retry && (rc.DealNumber > 1 || rc.Table != null) && (loaded == null || loaded.DealNumber != rc.DealNumber))
            {
                view.Say("거래 기록을 읽을 수 없어 정비를 유지합니다", true);
                return;
            }

            ClearExpose();
            pressure.Reset();
            ClearStage();
            ClearSelection();
            pause.Clear();
            dealStart = data;
            if (loaded != null)
            {
                seed = unchecked((int)loaded.Seed);
                cycle = loaded.Cycle;
                job = loaded.Job;
            }
            rc = loaded ?? new RunController(catalog, acts, rules, (uint)seed, usePhysX ? sim : null);
#if RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL
            if (!demo && rush == null) talkCampaign.Start(retry, loaded != null ? savedCampaign : null);
#endif
            rc.DuelsEnabled = !demo;
            drag = new DragSession(rc);
            view.rc = rc;
            view.drag = drag;
            rc.StateChanged += OnStateChanged;
            rc.Log += Debug.Log;
            int highest = unlockAllCycles ? 3 : meta.HighestCycle;
            rc.SetCycle(demo || rush != null ? 1 : System.Math.Max(1, System.Math.Min(cycle, highest)));
            rc.SetJob(rush == null && !demo && (unlockAllCycles || meta.JobsUnlocked) ? job : JobKind.None);
            runRecorded = false;
            endingBlastDone = false;
            EndVoices();
            view.voicePanel = false;
            ResetFxSounds();
            view.atDoor = boot && (fresh || CaptureDirector.Film) && !unlockAllCycles;
            exposeNext = view.atDoor && !returning && !demo && loaded == null && rc.Rush == null &&
                CaptureDirector.ExposeFilm;
            if (view.atDoor && look.AutoStep && NoirLook.SoftwareRenderer) look.SetStep(2);
            view.route = view.routeSeen = view.coinBook = false;
            view.focusFate = Fate.None;
            endingReadTime = 0f;
            rc.KnownCombos |= (Combo)meta.combos;
            rc.BossCoins = meta.bossCoins;
            view.nextCycle = cycle;
            view.nextJob = job;
            view.throwUid = 0;
            view.throwT = 0f;
            HudIcons.Begin(StartItems(catalog, rules), catalog);
            if (rush != null) rc.StartRush(rush);
            else if (loaded == null) rc.StartRun();
            else
            {
                resolvingDeal = true;
                OnStateChanged(rc.State);
                resolvingDeal = false;
                view.Say(rc.DealNumber + "번째 거래부터 이어갑니다", false, rc.DealIntroSec + 1.2f);
            }
            if (fresh && !unlockAllCycles && rush == null && !returning) SaveChanges(() =>
            {
                PlayerPrefs.SetInt(Profile(SeedKey), NextSeed(seed));
                if (loaded == null) PlayerPrefs.DeleteKey(Profile(DealKey));
#if RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL
                // Upgrade a previous contest checkpoint once, before the first
                // request. Reopening it must not buy another turn on this deal.
                else if (boot && !demo && savedCampaign == null)
                    PlayerPrefs.SetString(Profile(DealKey), talkCampaign.Save(data));
#endif
            });
            if (data.Length > 0 && loaded == null)
                view.Say("이어할 기록을 읽지 못했습니다. 새 판을 시작합니다", true, 5f);
        }

        /// <summary>처음 가방에 든 소품: 그림을 먼저 그린다.</summary>
        static ItemDef[] StartItems(ItemDef[] catalog, RunRules rules)
        {
            var first = new List<ItemDef>();
            for (int i = 0; rules.startItemIds != null && i < rules.startItemIds.Length; i++)
                for (int k = 0; k < catalog.Length; k++)
                    if (catalog[k].id == rules.startItemIds[i]) first.Add(catalog[k]);
            return first.ToArray();
        }

        void OnStateChanged(DealState state)
        {
            // 판정용 물리가 도는 구간은 Countdown뿐이다. 판정 화면에서는 마지막 각도로 멈추고,
            // 그 밖에서는 빔을 0° 키네마틱으로 둔다.
            view.ResetPanView();
            view.editOffer = rc.Table != null && state == DealState.Placement && rc.DealNumber > 1;
            if (state == DealState.DealIntro)
            {
                if (rc.Table != null)
                {
                    rc.Table.CheckpointChanged -= RememberCounter;
                    rc.Table.CheckpointChanged += RememberCounter;
                }
                Checkpoint();
#if RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL
                ConfigureStory();
#endif
            }
            if (state == DealState.CollapseJudge) sim.Hold();
            else if (state != DealState.Countdown) sim.Park();
            if (state != DealState.Maintenance) ClearSelection();
            // 드래그 중에 종이나 시간 만료: 드래그를 취소한다. 소품은 원래 자리에 있다 (명세 2.2)
            if (drag.CancelIfNotPlacing()) EndGhost();
        }

        void Update()
        {
            // 일시정지: 스텝과 모든 타이머, 붕괴 연출을 멈춘다. timeScale은 건드리지 않는다.
            RunPending();
            SyncDetails();
            if (exposing && TickExpose()) return;
#if RIGGEDSCALE_COMON
            TickTalk();
#endif
            // A paused game or a static menu can reuse the most recent HDR
            // scene on a slow renderer. The HUD is always drawn live.
            // A fixed-rate film needs fresh rain and lighting even on a CPU renderer.
            look.Still = replaying || CaptureDirector.Film ? 0 : view.atDoor ? 1 : !fresh ? 0 : pause.IsPaused ? 2 : view.route ? 3
                : rc.State == DealState.Maintenance && rc.SinceVerdict > 3f && rc.MaintPhase == MaintenancePhase.Open ? 10 + rc.DealNumber : 0;
            look.PortraitStill = view.atDoor && look.Still != 0;
            // 리플레이를 보거나 내보내는 동안에는 게임이 멈춰 있고, 장면은 리플레이가 그린다
            if (replaying)
            {
                TickReplay();
                return;
            }
            float dt = pause.IsPaused || HoldTime || view.atDoor ? 0f : FrameSec();
#if RIGGEDSCALE_COMON
            if (AtBoss)
            {
                dt = 0f;
                look.PortraitStill = true;
                // Let slow renderers keep the graded 3D portrait behind the live text
                // editor. A different key forces a fresh frame for the boss reaction.
#if RIGGEDSCALE_COMON_REHEARSAL
                look.Still = talkAnswered > 0 && !talkAudio ? 52 : 51;
#else
                look.Still = RefreshTalkScene ? 52 : 51;
#endif
            }
#endif
            if (rc.Table?.Held==true) dt=0f;
            if (dt > 0f) rc.Tick(dt);
            if (rc.Table?.Asking==true)
            {
                if (drag.Active) CancelDrag();
                view.editOffer=false;
                view.ResetPanView();
            }
            SyncMaterialSound();
            FramePressure(dt);
            RecordRunIfOver();
            if (fresh && !demo && !view.routeSeen && !rc.InFall && rc.FinalFate != Fate.None && !view.mouseDown)
            {
                endingReadTime += dt;
                if (dt > 0f && VoiceDirector.AutoRouteDue(endingReadTime, Speaking || voicePaused))
                    HudCommands.Run(view, new HudHit { act = HudAct.Route, on = true });
            }
            stageClock += dt;
            SyncView(dt);
            RedKey(pressure.ImpactAge);
#if RIGGEDSCALE_COMON
            if (AtBoss)
            {
                SyncVoices(0f);
                return;
            }
#endif
            SyncPointer();
            SyncVoices(dt);
            SyncFx(dt);
            SyncFall();
            SyncPayoutArc();
            // 도장 직후: 0.08초 멈췄다가 0.5초 동안 0.3배속으로 무너진다 (2단계 명세 4.1)
            if (dt > 0f) debris.Step(dt * FxTimeScale);
        }

        int warmFrames = 2;

        /// <summary>
        /// 이번 프레임에 흐를 시간. 멈칫한 프레임(모델을 처음 만들 때, 창을 옮길 때)이 연출이나 제한 시간을 통째로 삼키지 않게 자른다.
        /// 장면을 만든 직후의 프레임은 만드는 데 걸린 시간을 들고 오므로 거의 흘리지 않는다.
        /// </summary>
        float FrameSec()
        {
            float dt = CaptureDirector.Film ? CaptureDirector.FilmStep : Mathf.Min(PlayerTime.Current.Delta, GameplayClock.LongestStep);
            if (warmFrames <= 0) return dt;
            warmFrames--;
            return Mathf.Min(dt, 0.02f);
        }

        /// <summary>3초 도중에 창 포커스를 잃으면 멈추고, 돌아오면 이어서 진행한다 (명세 2.2).</summary>
        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
#if RIGGEDSCALE_COMON
#if UNITY_WEBGL && !UNITY_EDITOR
                if (EditingBrowserClaim) return;
#endif
                StopBoss();
#endif
                // 창 밖에서 뗀 글쇠와 단추는 알려 오지 않는다
                hud.CancelConfirmations();
                keysDown.Clear();
                view.mouseDown = false;
                volumeHeld = false;
                if (drag != null) drag.Carry();     // 끌던 소품은 손에 붙여 둔다: 돌아와서 누르는 자리에 놓는다
            }
            if (rc == null || IgnoreFocus || Application.isBatchMode) return;
            pause.OnFocusChanged(hasFocus, rc.State);
        }

        static Vector3 V(Vec3f v) { return new Vector3(v.x, v.y, v.z); }
    }
}
