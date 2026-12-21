using System.Collections.Generic;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>
    /// 프로토타입 실행기. 빈 장면에서 Play를 누르면 테이블, 천칭, 보스 실루엣을 코드로 만들고
    /// RunController를 돌린다. 화면은 임시 IMGUI다 (PrototypeGame.Hud.cs).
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
        Camera cam;
        Transform root;
        Transform beamView;
        Light heatLamp;
        Light holyFire;                 // 성화 (광신도의 Lv.2 카운터)
        GameObject holyFireBowl;
        Transform cabinLamp;            // 밀수선의 선실 등불: 파도 위상을 보여 준다
        GameObject tramLamp;            // 지하실의 알전구: 전차가 지나갈 때 떤다
        GameObject probe;               // 청진기
        GameObject boardL, boardR;      // 나무판
        Quaternion camBaseRotation;
        GameObject ghost;
        Transform previewBeam;          // θ*(3.0) 자세의 반투명 빔 (배치 중에만)
        Material previewMaterial;
        // 바늘과 눈금판, 무게중심 자 (Core/ScaleDial.cs)
        Transform dialRoot, peakMin, peakMax, swingTickL, swingTickR, comDot;
        readonly Transform[] dialSegs = new Transform[5];
        readonly Color[] dialSegColors = new Color[5];
        Transform dialVerdict;          // 판정 화면에서 판정이 본 마지막 각도에 서는 흰 표시
        GameObject needle, needleTip;   // 빔에 붙은 바늘 (리플레이의 돈·로고 구간에서는 눈금판과 같이 숨긴다)
        bool dialDimmed;
        float dialTolDeg = -1f, dialCollapseDeg = -1f;
        SwingTrack swing;
        Transform handL, handR;
        GameObject stamp, seal;
        DebrisPool debris;
        DragSession drag;
        readonly PauseState pause = new PauseState();
        bool collapseSpawned;
        readonly Dictionary<int, GameObject> smokeViews = new Dictionary<int, GameObject>();   // 연막 향의 연기

        static readonly Vector3 TableCenter = new Vector3(0f, -0.33f, 0.05f);
        static readonly Vector3 TableSize = new Vector3(1.5f, 0.05f, 0.9f);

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

        /// <summary>켜면 창 포커스를 잃어도 멈추지 않는다 (자동 테스트용).</summary>
        public bool IgnoreFocus { get; set; }

        /// <summary>마우스 대신 쓸 화면 좌표 (픽셀, 왼쪽 아래가 원점). 스크린샷 모드가 드래그 고스트를 보이려고 쓴다.</summary>
        public Vector3? PointerOverride { get; set; }

        /// <summary>플레이어 접시의 칸 (열, 행; 소수면 칸 사이)이 화면에서 어디인지.</summary>
        public Vector3 PanScreenPoint(float col, float row)
        {
            Vector3 world = root.TransformPoint(new Vector3(ScaleGeometry.PanCenterX + (col - 1f) * ScaleGeometry.CellSize,
                -ScaleGeometry.PanDrop, (row - 1f) * ScaleGeometry.CellSize));
            return cam.WorldToScreenPoint(world);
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

        readonly Dictionary<int, GameObject> itemViews = new Dictionary<int, GameObject>();
        readonly List<GameObject> bossViews = new List<GameObject>();
        readonly HashSet<int> liveUids = new HashSet<int>();
        readonly List<int> deadUids = new List<int>();
        readonly List<int> collapseUids = new List<int>();
        readonly HashSet<int> debrisUids = new HashSet<int>();
        int bossViewsRound = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (!AutoStartEnabled) return;
            if (FindFirstObjectByType<PrototypeGame>() != null) return;
            new GameObject("RiggedScale Prototype").AddComponent<PrototypeGame>();
        }

        void Start()
        {
            ScaleSimulator.ConfigureProject();
            BuildScene();
            LoadMeta();
            StartRun();
        }

        /// <summary>런을 처음부터 다시 시작한다 (임시 화면의 새 판 버튼과 같다).</summary>
        public void NewRun() { StartRun(); }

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
        GameObject throwView;

        MetaProgress meta = new MetaProgress();
        bool runRecorded;
        bool endingBlastDone;

        public MetaProgress Meta { get { return meta; } }
        public bool EndingBlastDone { get { return endingBlastDone; } }

        void LoadMeta()
        {
            meta = MetaProgress.FromText(PlayerPrefs.GetString(MetaKey, ""));
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++) if (args[i] == "-rs-demo") demo = true;
        }

        /// <summary>끝난 런을 회차 기록에 남긴다 (한 판에 한 번).</summary>
        void RecordRunIfOver()
        {
            if (runRecorded) return;
            bool over = rc.State == DealState.RunOver || rc.EndingReached
                || (rc.State == DealState.ActSettlement && rc.Settlement != null && (rc.Settlement.final || rc.Settlement.runOver));
            if (!over) return;
            runRecorded = true;
            if (unlockAllCycles) return;            // 잠금을 무시하고 도는 판(디버그, 스크린샷, 테스트)은 기록하지 않는다
            if (!meta.Record(rc)) return;
            PlayerPrefs.SetString(MetaKey, meta.ToText());
            PlayerPrefs.Save();
        }

        /// <summary>진엔딩: 기폭 순간에 빔 세 조각과 접시 위 소품을 파편으로 날리고, 빔과 접시를 숨긴다.</summary>
        void SyncEnding()
        {
            if (rc.State != DealState.TrueEnding)
            {
                if (endingBlastDone) { endingBlastDone = false; beamView.gameObject.SetActive(true); }
                return;
            }
            if (endingBlastDone || rc.Ending < EndingPhase.Blast) return;
            endingBlastDone = true;

            // 폭심: 접시 위 C4. 없으면 플레이어 접시 가운데
            Vector3 centerLocal = new Vector3(ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop, 0f);
            Vector3 center = beamView.TransformPoint(centerLocal);
            foreach (KeyValuePair<int, GameObject> kv in itemViews)
            {
                ItemInstance it = rc.bag.Find(kv.Key);
                if (it != null && it.data.id == Stage2Items.C4 && kv.Value.activeSelf) center = kv.Value.transform.position;
            }
            // 미리 잘라 둔 빔 세 조각
            float piece = ScaleGeometry.BeamLength / EndingPlan.BeamPieces;
            for (int i = 0; i < EndingPlan.BeamPieces; i++)
            {
                Vector3 pos = beamView.TransformPoint(new Vector3((i - (EndingPlan.BeamPieces - 1) * 0.5f) * piece, 0f, 0f));
                SpawnBlastPiece(pos, beamView.rotation, new Vector3(piece, 0.02f, 0.03f), new Color(0.72f, 0.60f, 0.30f), center, 1.5f);
            }
            foreach (KeyValuePair<int, GameObject> kv in itemViews)
            {
                GameObject view = kv.Value;
                if (!view.activeSelf) continue;
                ItemInstance it = rc.bag.Find(kv.Key);
                SpawnBlastPiece(view.transform.position, view.transform.rotation, view.transform.lossyScale,
                    BoxTint.Get(view.GetComponent<Renderer>()), center, it != null ? it.data.massKg : 0.5f);
                debrisUids.Add(kv.Key);
                view.SetActive(false);
            }
            beamView.gameObject.SetActive(false);
        }

        void SpawnBlastPiece(Vector3 pos, Quaternion rot, Vector3 size, Color color, Vector3 center, float massKg)
        {
            Vec3f v = EndingPlan.BlastVelocity(new Vec3f(pos.x, pos.y, pos.z), new Vec3f(center.x, center.y, center.z), massKg);
            var velocity = new Vector3(v.x, v.y, v.z);
            debris.Spawn(pos, rot, size, color, velocity, new Vector3(velocity.z * 4f, velocity.x * 2f, -velocity.x * 4f));
        }

        void StartRun()
        {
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
            RunRules rules = rulesData != null ? rulesData.rules : PrototypeContent.Rules();
            if (demo)
            {
                // 데모의 경계 (2단계 명세 4.2): 액트 1의 4거래, 소품 12종, 수색 예고와 현금 압축 없음
                catalog = DemoContent.Items();
                acts = DemoContent.Campaign();
                rules = DemoContent.Rules();
            }

            foreach (GameObject view in itemViews.Values) Destroy(view);
            itemViews.Clear();
            wearOutlines.Clear();
            foreach (GameObject cloud in smokeViews.Values) Destroy(cloud);
            smokeViews.Clear();
            bossViewsRound = -1;
            ClearSelection();
            pause.Clear();
            debris.Clear();
            debrisUids.Clear();
            collapseSpawned = false;

            rc = new RunController(catalog, acts, rules, (uint)seed, usePhysX ? sim : null);
            drag = new DragSession(rc);
            rc.StateChanged += OnStateChanged;
            rc.Log += Debug.Log;
            int highest = unlockAllCycles ? 3 : meta.HighestCycle;
            rc.SetCycle(demo ? 1 : System.Math.Max(1, System.Math.Min(cycle, highest)));
            rc.SetJob(!demo && (unlockAllCycles || meta.JobsUnlocked) ? job : JobKind.None);
            runRecorded = false;
            endingBlastDone = false;
            if (beamView != null) beamView.gameObject.SetActive(true);
            ResetFxSounds();
            rc.StartRun();
        }

        void OnStateChanged(DealState state)
        {
            // 판정용 물리가 도는 구간은 Countdown뿐이다. 판정 화면에서는 마지막 각도로 멈추고,
            // 그 밖에서는 빔을 0° 키네마틱으로 둔다.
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
            // 리플레이를 보거나 내보내는 동안에는 게임이 멈춰 있고, 장면은 리플레이가 그린다
            if (replaying)
            {
                TickReplay();
                return;
            }
            bool running = !pause.IsPaused && !HoldTime;
            if (running) rc.Tick(Time.unscaledDeltaTime);
            RecordRunIfOver();
            SyncView();
            SyncFx();
            // 도장 직후: 0.08초 멈췄다가 0.5초 동안 0.3배속으로 무너진다 (2단계 명세 4.1)
            if (running) debris.Step(Time.unscaledDeltaTime * FxTimeScale);
        }

        /// <summary>3초 도중에 창 포커스를 잃으면 멈추고, 돌아오면 이어서 진행한다 (명세 2.2).</summary>
        void OnApplicationFocus(bool hasFocus)
        {
            if (rc == null || IgnoreFocus || Application.isBatchMode) return;
            pause.OnFocusChanged(hasFocus, rc.State);
        }

        static Vector3 V(Vec3f v) { return new Vector3(v.x, v.y, v.z); }

        // ───────────── 장면 ─────────────

        void BuildScene()
        {
            root = new GameObject("ScaleRoot").transform;          // 피벗이 원점, 힌지 축은 월드 Z (보스 방향)
            root.SetParent(transform, false);

            cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.transform.SetParent(transform, false);
            }
            cam.transform.position = V(HudLayout.CameraPos);
            cam.transform.LookAt(V(HudLayout.CameraTarget));
            camBaseRotation = cam.transform.rotation;
            cam.fieldOfView = HudLayout.BaseFovDeg;
            cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.04f);     // 어두운 방

            // 만든 것은 전부 이 오브젝트 아래에 둔다. 이 오브젝트를 지우면 함께 사라진다.
            var key = new GameObject("Key Light").AddComponent<Light>();
            key.transform.SetParent(transform, false);
            key.type = LightType.Spot;
            key.transform.position = new Vector3(0f, 1.2f, -0.2f);
            key.transform.LookAt(Vector3.zero);
            key.spotAngle = 70f;
            key.range = 4f;
            key.intensity = 2.2f;
            key.color = new Color(1f, 0.93f, 0.8f);

            heatLamp = new GameObject("Heat Lamp").AddComponent<Light>();       // 백열등 (Lv.2 카운터)
            heatLamp.transform.SetParent(transform, false);
            heatLamp.type = LightType.Point;
            heatLamp.transform.position = new Vector3(0.3f, 0.35f, 0f);
            heatLamp.range = 1.2f;
            heatLamp.intensity = 3f;
            heatLamp.color = new Color(1f, 0.55f, 0.15f);
            heatLamp.enabled = false;

            holyFire = new GameObject("Holy Fire").AddComponent<Light>();        // 성화: 플레이어 접시 옆의 불
            holyFire.transform.SetParent(transform, false);
            holyFire.type = LightType.Point;
            holyFire.transform.position = new Vector3(0.52f, -0.2f, -0.05f);
            holyFire.range = 0.9f;
            holyFire.intensity = 2.5f;
            holyFire.color = new Color(1f, 0.35f, 0.08f);
            holyFire.enabled = false;
            holyFireBowl = Box("Holy Fire Bowl", holyFire.transform, new Vector3(0f, -0.07f, 0f), new Vector3(0.07f, 0.05f, 0.07f), new Color(0.9f, 0.3f, 0.05f));

            Box("Table", root, TableCenter, TableSize, new Color(0.16f, 0.1f, 0.07f));
            Box("Stand", root, new Vector3(0f, -0.155f, 0.03f), new Vector3(0.03f, 0.31f, 0.03f), new Color(0.3f, 0.26f, 0.2f));
            // 보스 실루엣과 양손 (임시 도형)
            Box("Boss Silhouette", root, new Vector3(0f, 0.15f, 0.75f), new Vector3(0.55f, 0.9f, 0.2f), new Color(0.01f, 0.01f, 0.012f));
            var skin = new Color(0.2f, 0.16f, 0.14f);
            handL = Box("Boss Hand L", root, V(BossChoreography.LeftRest), new Vector3(0.09f, 0.03f, 0.12f), skin).transform;
            handR = Box("Boss Hand R", root, V(BossChoreography.RightRest), new Vector3(0.09f, 0.03f, 0.12f), skin).transform;
            // 도장은 오른손 아래에 붙어 다니고, 성사하면 테이블에 인주 자국이 남는다
            stamp = Box("Stamp", root, Vector3.zero, new Vector3(0.035f, 0.02f, 0.035f), new Color(0.5f, 0.05f, 0.05f));
            stamp.SetActive(false);
            seal = Box("Seal Mark", root, new Vector3(BossChoreography.StampSpot.x, BossChoreography.TableTopY + 0.001f, BossChoreography.StampSpot.z),
                new Vector3(0.04f, 0.001f, 0.04f), new Color(0.75f, 0.08f, 0.08f));
            seal.SetActive(false);

            beamView = new GameObject("BeamView").transform;       // 판정용 강체와 분리된 보이는 빔
            beamView.SetParent(root, false);
            var brass = new Color(0.55f, 0.45f, 0.2f);
            Box("Beam", beamView, Vector3.zero, new Vector3(ScaleGeometry.BeamLength, 0.014f, 0.02f), brass);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * ScaleGeometry.PanCenterX;
                Box("Rod", beamView, new Vector3(x, -ScaleGeometry.PanDrop * 0.5f, 0.1f), new Vector3(0.006f, ScaleGeometry.PanDrop, 0.006f), brass);
                Box("Rod", beamView, new Vector3(x, -ScaleGeometry.PanDrop * 0.5f, -0.1f), new Vector3(0.006f, ScaleGeometry.PanDrop, 0.006f), brass);
                Box("Pan", beamView, new Vector3(x, -ScaleGeometry.PanDrop - 0.004f, 0f), new Vector3(0.2f, 0.008f, 0.2f),
                    side > 0 ? new Color(0.5f, 0.42f, 0.22f) : new Color(0.4f, 0.34f, 0.2f));
                // 칸 경계선
                for (int i = -1; i <= 1; i += 2)
                {
                    Box("Line", beamView, new Vector3(x + i * 0.03f, -ScaleGeometry.PanDrop + 0.0005f, 0f), new Vector3(0.002f, 0.001f, 0.18f), new Color(0.2f, 0.17f, 0.1f));
                    Box("Line", beamView, new Vector3(x, -ScaleGeometry.PanDrop + 0.0005f, i * 0.03f), new Vector3(0.18f, 0.001f, 0.002f), new Color(0.2f, 0.17f, 0.1f));
                }
            }

            // 플레이어 접시 바닥(-108 mm)부터 밑걸이 추 상단(-115 mm)까지. 빔과 함께 움직인다.
            for (int col = 0; col < ScaleGeometry.Columns; col++)
                Box("Hanger " + col, beamView,
                    new Vector3(ScaleGeometry.ArmOfColumn(col), -ScaleGeometry.PanDrop - 0.0115f, 0f),
                    new Vector3(0.008f, 0.007f, 0.008f), brass);

            ghost = Box("Ghost", beamView, Vector3.zero, Vector3.one * 0.05f, Color.green);
            ghost.SetActive(false);
            BuildPreviewBeam(root);
            BuildScaleDial(root);

            // 2단계 카운터와 환경 (임시 도형). 필요할 때만 보인다.
            var wood = new Color(0.42f, 0.28f, 0.14f);
            boardL = Box("Wood Board L", beamView, new Vector3(-ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop + 0.003f, 0f), new Vector3(0.196f, 0.006f, 0.196f), wood);
            boardR = Box("Wood Board R", beamView, new Vector3(ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop + 0.003f, 0f), new Vector3(0.196f, 0.006f, 0.196f), wood);
            boardL.SetActive(false);
            boardR.SetActive(false);
            probe = Box("Stethoscope", beamView, Vector3.zero, new Vector3(0.03f, 0.012f, 0.03f), new Color(0.75f, 0.75f, 0.8f));
            probe.SetActive(false);

            cabinLamp = new GameObject("Cabin Lamp").transform;                  // 천장의 한 점에 매달린 등불
            cabinLamp.SetParent(root, false);
            cabinLamp.localPosition = new Vector3(0f, 0.42f, 0.2f);
            Box("Lamp Cord", cabinLamp, new Vector3(0f, -0.09f, 0f), new Vector3(0.004f, 0.18f, 0.004f), new Color(0.2f, 0.2f, 0.2f));
            Box("Lamp Body", cabinLamp, new Vector3(0f, -0.2f, 0f), new Vector3(0.05f, 0.06f, 0.05f), new Color(1f, 0.8f, 0.35f));
            cabinLamp.gameObject.SetActive(false);
            tramLamp = Box("Basement Bulb", root, new Vector3(0f, 0.3f, 0.2f), new Vector3(0.03f, 0.045f, 0.03f), new Color(0.95f, 0.9f, 0.6f));
            tramLamp.SetActive(false);

            sim = ScaleSimulator.Create(root);
            sim.transform.SetParent(transform, true);
            debris = DebrisPool.Create(transform, root.TransformPoint(TableCenter), TableSize);
            BuildFx();
        }

        /// <summary>반투명 예측 빔: 빔 막대와 두 접시 판만. 실제 빔과 같은 축(원점)에서 돈다.</summary>
        void BuildPreviewBeam(Transform root)
        {
            previewBeam = new GameObject("PreviewBeam").transform;
            previewBeam.SetParent(root, false);
            Shader shader = Resources.Load<Shader>("RiggedScaleGhost");
            PreviewBeamTranslucent = shader != null && shader.isSupported;
            if (!PreviewBeamTranslucent)
            {
                // 셰이더가 안 되는 환경: 기본으로 들어 있는 스프라이트 셰이더(알파 섞기)로 대신한다
                shader = Shader.Find("Sprites/Default");
                PreviewBeamTranslucent = shader != null && shader.isSupported;
                Debug.Log("[프리뷰] 예측 빔 셰이더를 쓸 수 없어 " + (PreviewBeamTranslucent ? "스프라이트 셰이더로 그린다" : "불투명한 얇은 막대로 그린다"));
            }
            if (PreviewBeamTranslucent) previewMaterial = new Material(shader);
            float thin = PreviewBeamTranslucent ? 1f : 0.3f;       // 불투명하게밖에 못 그리면 가늘게 해서 실제 빔과 구별한다
            var parts = new List<GameObject>();
            parts.Add(Box("Preview Beam", previewBeam, Vector3.zero, new Vector3(ScaleGeometry.BeamLength, 0.014f * thin, 0.02f * thin), Color.white));
            // 바늘도 같이: 3초 뒤 바늘이 눈금판의 어디를 가리킬지 보인다
            parts.Add(Box("Preview Needle", previewBeam, new Vector3(0f, ScaleDial.NeedleLength * 0.5f, -0.012f),
                new Vector3(0.008f * thin, ScaleDial.NeedleLength, 0.004f), Color.white));
            for (int side = -1; side <= 1; side += 2)
                parts.Add(Box("Preview Pan", previewBeam, new Vector3(side * ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop - 0.004f, 0f),
                    new Vector3(0.2f, 0.008f * thin, 0.2f * thin), Color.white));
            for (int i = 0; i < parts.Count; i++)
            {
                Renderer r = parts[i].GetComponent<Renderer>();
                if (previewMaterial == null) previewMaterial = new Material(r.sharedMaterial);
                r.SetPropertyBlock(null);
                r.sharedMaterial = previewMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            previewBeam.gameObject.SetActive(false);
        }

        /// <summary>예측 빔이 지금 보이는가, 몇 도로 그렸는가, 반투명으로 그리는가 (테스트와 스크린샷 확인용).</summary>
        public bool PreviewBeamVisible { get { return previewBeam != null && previewBeam.gameObject.activeSelf; } }
        public float PreviewBeamDeg { get; private set; }
        public bool PreviewBeamTranslucent { get; private set; }

        void SyncPreviewBeam()
        {
            bool show = PreviewBeam.Visible(rc.State);
            if (previewBeam.gameObject.activeSelf != show) previewBeam.gameObject.SetActive(show);
            if (!show) return;
            PreviewResult p = rc.PreviewNow;
            PreviewBeamDeg = PreviewBeam.AngleDeg(p);
            previewBeam.localRotation = Quaternion.Euler(0f, 0f, PreviewBeamDeg);
            bool inBand = PreviewBeam.InBand(p, rc.ToleranceDeg);
            previewMaterial.color = inBand ? new Color(0.55f, 1f, 0.6f, PreviewBeam.Alpha) : new Color(1f, 0.4f, 0.35f, PreviewBeam.Alpha);
        }

        /// <summary>
        /// 바늘, 눈금판, 무게중심 자. 바늘은 빔에 붙어 같이 돌고(기운 쪽이 무거운 쪽), 눈금판은 기둥 뒤에 서 있다.
        /// 눈금판의 구역은 판정 값 그대로다: 허용 띠(초록), 붕괴 각도 밖(빨강), 그 사이. 자는 테이블 위에 빔과 나란히 누워 있다.
        /// </summary>
        void BuildScaleDial(Transform root)
        {
            var ivory = new Color(0.95f, 0.9f, 0.72f);
            needle = Box("Needle", beamView, new Vector3(0f, ScaleDial.NeedleLength * 0.5f, -0.012f), new Vector3(0.006f, ScaleDial.NeedleLength, 0.004f), ivory);
            needleTip = Box("Needle Tip", beamView, new Vector3(0f, ScaleDial.NeedleLength - 0.009f, -0.013f), new Vector3(0.016f, 0.018f, 0.004f), new Color(1f, 0.75f, 0.2f));

            dialRoot = new GameObject("ScaleDial").transform;
            dialRoot.SetParent(root, false);
            float top = ScaleDial.DialRadius + ScaleDial.BandThickness;
            Box("Dial Post", dialRoot, new Vector3(0f, top * 0.5f, ScaleDial.DialZ + 0.012f), new Vector3(0.012f, top, 0.006f), new Color(0.3f, 0.26f, 0.2f));
            // 눈금 뒤의 어두운 판: 뒤에 무엇이 있든(배의 등불, 보스의 윤곽) 바늘 끝과 띠가 같은 바탕 위에서 읽힌다
            float plateBottom = ScaleDial.DialRadius * Mathf.Cos(ScaleDial.RangeDeg * Mathf.Deg2Rad) - 0.03f;
            float plateTop = ScaleDial.OuterRadius + ScaleDial.PlateMargin;
            float plateWidth = 2f * (ScaleDial.OuterRadius * Mathf.Sin(ScaleDial.RangeDeg * Mathf.Deg2Rad) + ScaleDial.PlateMargin);
            Box("Dial Plate", dialRoot, new Vector3(0f, (plateBottom + plateTop) * 0.5f, ScaleDial.DialZ + 0.006f),
                new Vector3(plateWidth, plateTop - plateBottom, 0.004f), new Color(0.07f, 0.065f, 0.06f));
            string[] names = { "Dial Collapse L", "Dial Between L", "Dial Band", "Dial Between R", "Dial Collapse R" };
            Color[] colors = { new Color(0.8f, 0.14f, 0.1f), new Color(0.34f, 0.32f, 0.27f), new Color(0.22f, 0.8f, 0.3f),
                new Color(0.34f, 0.32f, 0.27f), new Color(0.8f, 0.14f, 0.1f) };
            for (int i = 0; i < dialSegs.Length; i++)
            {
                dialSegColors[i] = colors[i];
                dialSegs[i] = Box(names[i], dialRoot, Vector3.zero, Vector3.one * 0.01f, colors[i]).transform;
            }
            for (int i = 0; i < ScaleDial.TickCount; i++)
            {
                float deg = ScaleDial.TickDeg(i);
                bool major = Mathf.Abs(deg) < 0.01f;
                float length = major ? ScaleDial.MajorTickLength : ScaleDial.MinorTickLength;
                Vec3f at = ScaleDial.Point(deg, top + length * 0.5f);
                Transform tick = Box("Dial Tick", dialRoot, new Vector3(at.x, at.y, ScaleDial.DialZ), new Vector3(0.003f, length, 0.004f), ivory).transform;
                tick.localRotation = Quaternion.Euler(0f, 0f, deg);
            }
            // 3초 동안 가장 멀리 간 양쪽 각도 (흔들린 정도)
            var mark = new Color(1f, 0.9f, 0.15f);
            peakMin = Box("Dial Peak", dialRoot, Vector3.zero, new Vector3(0.004f, ScaleDial.BandThickness + 0.012f, 0.006f), mark).transform;
            peakMax = Box("Dial Peak", dialRoot, Vector3.zero, new Vector3(0.004f, ScaleDial.BandThickness + 0.012f, 0.006f), mark).transform;
            // 흔들림 한도가 있는 보스(밀수선장 6°)의 한도 눈금
            var amber = new Color(1f, 0.5f, 0.1f);
            swingTickL = Box("Dial Swing Limit", dialRoot, Vector3.zero, new Vector3(0.004f, ScaleDial.BandThickness, 0.005f), amber).transform;
            swingTickR = Box("Dial Swing Limit", dialRoot, Vector3.zero, new Vector3(0.004f, ScaleDial.BandThickness, 0.005f), amber).transform;
            peakMin.gameObject.SetActive(false);
            peakMax.gameObject.SetActive(false);
            // 판정 표시: 흔들림 표시보다 길고 굵은 흰 막대. 띠 안쪽에서 바깥쪽 눈금 끝까지 선다
            dialVerdict = Box("Dial Verdict", dialRoot, Vector3.zero, new Vector3(0.006f, ScaleDial.BandThickness + 0.02f, 0.007f), Color.white).transform;
            dialVerdict.gameObject.SetActive(false);

            // 무게중심 자 (1단계 명세 3.5): 테이블 위, 빔 바로 앞에 빔과 나란히 놓인 자와 그 위의 점
            const float rulerZ = -0.17f;
            float y = BossChoreography.TableTopY + 0.002f;
            Box("Com Ruler", root, new Vector3(0f, y, rulerZ), new Vector3(ComRuler.HalfLength * 2f, 0.003f, 0.03f), new Color(0.5f, 0.42f, 0.25f));
            for (int i = 0; i < ComRuler.TickCount; i++)
            {
                float x = ComRuler.TickX(i);
                bool center = Mathf.Abs(x) < 0.001f;
                Box("Com Ruler Tick", root, new Vector3(x, y + 0.002f, rulerZ + (center ? 0f : 0.006f)), new Vector3(center ? 0.004f : 0.002f, 0.002f, center ? 0.03f : 0.016f),
                    center ? ivory : new Color(0.15f, 0.12f, 0.08f));
            }
            comDot = Box("Com Dot", root, new Vector3(0f, y + 0.009f, rulerZ), new Vector3(0.018f, 0.014f, 0.034f), new Color(1f, 0.85f, 0.2f)).transform;
            comDot.gameObject.SetActive(false);
        }

        /// <summary>지금 바늘이 가리키는 각도, 3초 동안 양쪽으로 가장 멀리 간 각도, 무게중심 점이 보이는가와 그 x (테스트와 스크린샷 확인용).</summary>
        public float NeedleDeg { get; private set; }
        /// <summary>
        /// 화면 아래 게이지가 가리키는 각도. 3초 도중에는 바늘과 같고, 판정 화면에서는 판정이 본 마지막 각도다
        /// (바늘은 붕괴 연출을 따라 끝까지 넘어가지만 게이지는 넘어가지 않는다).
        /// </summary>
        public float GaugeDeg { get { return rc != null ? rc.CurrentThetaDeg : 0f; } }
        public SwingTrack Swing { get { return swing; } }
        public bool SwingMarksVisible { get { return peakMin != null && peakMin.gameObject.activeSelf; } }
        public bool ComDotVisible { get { return comDot != null && comDot.gameObject.activeSelf; } }
        public float ComDotX { get { return comDot != null ? comDot.localPosition.x : 0f; } }

        void PlaceDialSegment(Transform seg, float fromDeg, float toDeg)
        {
            bool show = toDeg - fromDeg > 0.01f;
            if (seg.gameObject.activeSelf != show) seg.gameObject.SetActive(show);
            if (!show) return;
            Vec3f c = ScaleDial.SegmentCenter(fromDeg, toDeg);
            seg.localPosition = new Vector3(c.x, c.y, ScaleDial.DialZ);
            seg.localRotation = Quaternion.Euler(0f, 0f, (fromDeg + toDeg) * 0.5f);
            seg.localScale = new Vector3(ScaleDial.SegmentLength(fromDeg, toDeg), ScaleDial.BandThickness, 0.004f);
        }

        static void PlaceDialMark(Transform mark, float deg)
        {
            deg = ScaleDial.Clamp(deg);
            Vec3f c = ScaleDial.Point(deg, ScaleDial.DialRadius + ScaleDial.BandThickness * 0.5f);
            mark.localPosition = new Vector3(c.x, c.y, ScaleDial.DialZ - 0.004f);
            mark.localRotation = Quaternion.Euler(0f, 0f, deg);
        }

        /// <summary>
        /// 눈금판의 구역과 흔들림 한도 눈금. 실제 플레이는 지금 거래의 값으로, 리플레이는 그 거래를 기록한 값으로 부른다
        /// (액트가 바뀐 뒤에 앞 액트의 거래를 다시 봐도 그 거래의 띠가 보인다).
        /// </summary>
        void SyncDialZones(float tol, float collapseDeg, float swingLimitDeg)
        {
            // 구역: 허용 띠와 붕괴 각도가 바뀔 때만 다시 놓는다
            float collapse = Mathf.Min(collapseDeg, ScaleDial.RangeDeg);
            if (tol != dialTolDeg || collapse != dialCollapseDeg)
            {
                dialTolDeg = tol;
                dialCollapseDeg = collapse;
                // 빔과 같은 방향이라 양수 각도가 왼쪽이다
                PlaceDialSegment(dialSegs[0], collapse, ScaleDial.RangeDeg);
                PlaceDialSegment(dialSegs[1], tol, collapse);
                PlaceDialSegment(dialSegs[2], -tol, tol);
                PlaceDialSegment(dialSegs[3], -collapse, -tol);
                PlaceDialSegment(dialSegs[4], -ScaleDial.RangeDeg, -collapse);
            }

            bool limit = swingLimitDeg > 0f;
            if (swingTickL.gameObject.activeSelf != limit)
            {
                swingTickL.gameObject.SetActive(limit);
                swingTickR.gameObject.SetActive(limit);
            }
            if (limit)
            {
                PlaceDialMark(swingTickL, swingLimitDeg);
                PlaceDialMark(swingTickR, -swingLimitDeg);
            }
        }

        /// <summary>판정 표시를 켜고 끈다. 켤 때는 구역 색을 흐리게 하고 verdictDeg 자리에 흰 표시를 세운다.</summary>
        void SetDialVerdict(bool on, float verdictDeg)
        {
            if (dialVerdict.gameObject.activeSelf != on) dialVerdict.gameObject.SetActive(on);
            if (on)
            {
                PlaceDialMark(dialVerdict, verdictDeg);
                Vector3 at = dialVerdict.localPosition;
                at.z = ScaleDial.DialZ - 0.006f;        // 흔들림 표시보다 앞
                dialVerdict.localPosition = at;
            }
            if (dialDimmed == on) return;
            dialDimmed = on;
            var grey = new Color(0.16f, 0.15f, 0.14f);
            for (int i = 0; i < dialSegs.Length; i++)
                BoxTint.Set(dialSegs[i].GetComponent<Renderer>(), on ? Color.Lerp(dialSegColors[i], grey, ScaleDial.VerdictDim) : dialSegColors[i]);
        }

        /// <summary>눈금판과 바늘을 보이거나 숨긴다. 실제 플레이에서는 늘 보이고, 리플레이의 돈·로고 구간에서만 숨긴다.</summary>
        void SetDialShown(bool on)
        {
            if (dialRoot == null || dialRoot.gameObject.activeSelf == on) return;
            dialRoot.gameObject.SetActive(on);
            needle.SetActive(on);
            needleTip.SetActive(on);
        }

        /// <summary>눈금판이 보이는가 (테스트와 스크린샷 확인용).</summary>
        public bool DialShown { get { return dialRoot != null && dialRoot.gameObject.activeSelf; } }

        /// <summary>판정 표시가 보이는가와 그 각도 (테스트와 스크린샷 확인용).</summary>
        public bool DialVerdictVisible { get { return dialVerdict != null && dialVerdict.gameObject.activeSelf; } }
        public bool DialZonesDimmed { get { return dialDimmed; } }

        /// <summary>프레임마다: 눈금판의 구역(보스와 직군에 따라 달라진다), 흔들림 표시, 무게중심 점. theta는 지금 빔을 그린 각도.</summary>
        void SyncScaleDial(float theta)
        {
            NeedleDeg = theta;
            SyncDialZones(rc.ToleranceDeg, rc.boss.collapseDeg, rc.boss.swingAdd > 0 ? rc.boss.swingLimitDeg : 0f);

            // 흔들림: 3초의 기록에서 양쪽 끝을 다시 센다 (많아야 300스텝). 3초 도중과 그 판정 화면에서만 보인다
            bool ran = (rc.State == DealState.Countdown && rc.Phase != CountdownPhase.Inspection)
                || (rc.State == DealState.CollapseJudge && rc.Result != null && rc.Result.countdownRan);
            swing.Reset();
            if (ran)
                for (int s = 0; s < rc.recorder.Count; s++) swing.Add(rc.recorder.ThetaAt(s));
            bool marks = ran && swing.any;
            if (peakMin.gameObject.activeSelf != marks)
            {
                peakMin.gameObject.SetActive(marks);
                peakMax.gameObject.SetActive(marks);
            }
            if (marks)
            {
                PlaceDialMark(peakMin, swing.minDeg);
                PlaceDialMark(peakMax, swing.maxDeg);
            }

            // 판정 화면: 붕괴 연출로 넘어가는 바늘이 판정처럼 읽히지 않게 구역을 흐리게 하고, 판정이 본 각도에 흰 표시를 세운다
            bool verdict = ScaleDial.ShowsVerdict(rc.State, rc.Result != null && rc.Result.countdownRan);
            SetDialVerdict(verdict, GaugeDeg);

            // 무게중심 점: 프리뷰가 있는 배치 중에만
            bool dot = PreviewBeam.Visible(rc.State);
            if (comDot.gameObject.activeSelf != dot) comDot.gameObject.SetActive(dot);
            if (dot)
            {
                Vector3 at = comDot.localPosition;
                at.x = ComRuler.DotX(rc.PreviewNow);
                comDot.localPosition = at;
            }
        }

        static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Color color)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);                           // 보이는 것일 뿐, 충돌은 쓰지 않는다
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            BoxTint.Set(go.GetComponent<Renderer>(), color);
            return go;
        }

        // ───────────── 상태 → 화면 ─────────────

        void SyncView()
        {
            DealResult res = rc.Result;
            bool judge = rc.State == DealState.CollapseJudge && res != null;
            bool countdown = rc.State == DealState.Countdown;
            // 붕괴 연출: 3초가 진행된 거래의 판정 화면에서, 빔이 마지막 각도에서 리밋까지 넘어간다
            bool collapsing = judge && res.countdownRan;
            float theta = rc.CurrentThetaDeg;
            if (collapsing) theta = CollapsePlan.BeamAngle(theta, ImpactFx.FxTime(rc.StateTime));
            bool ending = rc.State == DealState.TrueEnding;
            if (ending) theta = EndingPlan.BeamAngle(rc.EndingTime);
            beamView.localRotation = Quaternion.Euler(0f, 0f, theta);
            SyncPreviewBeam();
            SyncScaleDial(theta);
            heatLamp.enabled = rc.HeatLampOn;
            SyncEnvironment(countdown || judge);
            SyncBossWeights();
            SyncHands(judge && res.outcome == DealOutcome.Success);
            if (ending)
            {
                // 2.0초: 악마의 양손이 테이블 밖(보스 쪽, +z)으로 물러난다
                Vector3 back = new Vector3(0f, 0f, EndingPlan.RetreatDistance * EndingPlan.HandRetreat(rc.EndingTime, rc.rules.endingRetreatSec));
                handL.localPosition += back;
                handR.localPosition += back;
            }

            if (!judge && !ending && (collapseSpawned || debris.ActiveCount > 0))
            {
                // 판정 화면을 떠났거나 되감았다: 파편을 치우고 소품을 다시 보인다
                debris.Clear();
                debrisUids.Clear();
                collapseSpawned = false;
            }

            // 보스가 벗겼거나 탄 덮개는 보이지 않는다 (성화, 옆에서 폭주한 달군 쇳덩이)
            bool stripped = rc.ClothStripped && (countdown || judge);
            liveUids.Clear();
            PanLayout layout = rc.layout;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                PlacedItem p = layout.placed[i];
                ItemDef def = layout.DefOf(p.uid);
                if (def == null) continue;
                GameObject view = ViewOf(p.uid, def);
                liveUids.Add(p.uid);
                if (def.smokeRadius > 0) SyncSmoke(p, def, !debrisUids.Contains(p.uid));
                if (debrisUids.Contains(p.uid) || (def.IsCover && (stripped || EnvView.CoverGoneNow(rc, p.uid))))
                {
                    view.SetActive(false);      // 파편으로 바뀌었거나, 보스가 벗겼거나 타 버린 덮개
                    continue;
                }
                Vector3 pos, size;
                PoseOf(def, p.cell, p.rotated, out pos, out size, out Quaternion rotation);
                view.transform.localRotation = rotation;
                view.transform.localPosition = pos;
                view.transform.localScale = size;
                Color color = ColorOf(p.uid, def);
                // 내구도 1 경고: 외곽선이 2 Hz로 붉게 뛴다. 외곽선 셰이더를 못 쓰는 환경이면 전처럼 소품 색 전체를 물들인다
                if (!WearOutlineSupported) color = WearTint(color, p.uid);
                SyncWearOutline(view, p.uid, size);
                if (drag.Active && drag.Uid == p.uid) color *= 0.45f;       // 들고 있는 소품의 원래 자리
                BoxTint.Set(view.GetComponent<Renderer>(), color);
                view.SetActive(true);
            }

            // 3초 동안과 그 뒤 판정 화면에서는 기록된 프레임으로 위치와 숨김을 덮어쓴다 (얼음, 쥐)
            bool playback = countdown && rc.Phase == CountdownPhase.RewindPlayback;
            bool recorded = rc.recorder.Count > 0
                && (rc.State == DealState.CollapseJudge || (countdown && rc.Phase != CountdownPhase.Inspection));
            if (recorded)
            {
                int step = playback ? rc.PlaybackStep : rc.recorder.Count - 1;
                ScaleModel model = rc.CountdownModel;
                for (int i = 0; i < model.PointCount && i < rc.recorder.ItemCount; i++)
                {
                    // 속 아이템은 겉 소품과 같은 자리에 있고 따로 그리지 않는다
                    if (model.IsBossPoint(i) || model.IsBoardPoint(i) || model.IsCorePoint(i)) continue;
                    GameObject view;
                    if (!itemViews.TryGetValue(model.UidOf(i), out view) || !liveUids.Contains(model.UidOf(i))) continue;
                    if (!view.activeSelf) continue;
                    ItemFrame f = rc.recorder.FrameAt(step, i);
                    Vector3 pos = view.transform.localPosition;
                    pos.x = f.localPos.x;
                    view.transform.localPosition = pos;
                    if ((f.flags & ItemFrame.Hidden) != 0) view.SetActive(false);
                }
            }

            if (collapsing && !collapseSpawned) SpawnCollapse();

            // 성사: 보스의 오른손이 천 밖의 금괴를 가져간다. 커밋되면 금괴는 저울에서 사라진다.
            float taking = BossChoreography.TakeProgress(rc);
            if (taking > 0f && !res.committed)
            {
                Vector3 target = root.TransformPoint(V(BossChoreography.TakeTarget));
                int taken = 0;
                for (int i = 0; i < layout.placed.Count; i++)
                {
                    if (!rc.IsBarVisibleNow(layout.placed[i].uid)) continue;
                    GameObject view;
                    if (!itemViews.TryGetValue(layout.placed[i].uid, out view)) continue;
                    view.transform.position = Vector3.Lerp(view.transform.position, target + Vector3.up * (0.04f * taken), taking);
                    taken++;
                }
            }

            deadUids.Clear();
            foreach (KeyValuePair<int, GameObject> kv in itemViews)
                if (!liveUids.Contains(kv.Key)) deadUids.Add(kv.Key);
            for (int i = 0; i < deadUids.Count; i++)
            {
                Destroy(itemViews[deadUids[i]]);
                itemViews.Remove(deadUids[i]);
                wearOutlines.Remove(deadUids[i]);      // 외곽선은 그 상자의 자식이라 같이 없어진다
            }

            deadUids.Clear();
            foreach (KeyValuePair<int, GameObject> kv in smokeViews)
                if (!liveUids.Contains(kv.Key)) deadUids.Add(kv.Key);
            for (int i = 0; i < deadUids.Count; i++)
            {
                Destroy(smokeViews[deadUids[i]]);
                smokeViews.Remove(deadUids[i]);
            }
            SyncEnding();
            SyncThrow();
        }

        /// <summary>도굴꾼이 던지는 소품: 예약하면 손 위치에, 착지 뒤에는 보스 접시 칸에 보인다.</summary>
        void SyncThrow()
        {
            bool show = ThrowView.Visible(rc);
            if (!show)
            {
                if (throwView != null) throwView.SetActive(false);
                return;
            }
            ItemInstance it = rc.bag.Find(rc.ThrowUid);
            if (it == null) return;
            if (throwView == null) throwView = Box("Thrown Item", beamView, Vector3.zero, new Vector3(0.04f, 0.04f, 0.04f), Color.white);
            throwView.SetActive(true);
            BoxTint.Set(throwView.GetComponent<Renderer>(), ColorOf(it.uid, it.data));
            throwView.transform.localPosition = V(ThrowView.Position(rc));
        }

        /// <summary>연막 향의 연기: 향과 주변 8칸 위에 낮게 깔린다. 성화 앞에서는 없고, 폭주한 향은 1.5초에 걷힌다.</summary>
        void SyncSmoke(PlacedItem p, ItemDef def, bool alive)
        {
            GameObject cloud;
            if (!smokeViews.TryGetValue(p.uid, out cloud))
            {
                cloud = Box("Smoke " + p.uid, beamView, Vector3.zero, Vector3.one * 0.05f, new Color(0.62f, 0.58f, 0.66f));
                smokeViews[p.uid] = cloud;
            }
            bool shown = alive && p.cell.z == 0 && EnvView.SmokeShownNow(rc, p.uid);
            if (cloud.activeSelf != shown) cloud.SetActive(shown);
            if (!shown) return;
            const float c = ScaleGeometry.CellSize;
            int c0 = System.Math.Max(0, p.cell.x - def.smokeRadius), c1 = System.Math.Min(ScaleGeometry.Columns - 1, p.cell.x + def.smokeRadius);
            int r0 = System.Math.Max(0, p.cell.y - def.smokeRadius), r1 = System.Math.Min(ScaleGeometry.Rows - 1, p.cell.y + def.smokeRadius);
            cloud.transform.localPosition = new Vector3(ScaleGeometry.PanCenterX + ((c0 + c1) * 0.5f - 1f) * c,
                -ScaleGeometry.PanDrop + 0.058f, ((r0 + r1) * 0.5f - 1f) * c);
            cloud.transform.localScale = new Vector3((c1 - c0 + 1) * c + 0.006f, 0.014f, (r1 - r0 + 1) * c + 0.006f);
        }

        /// <summary>
        /// 판정 화면에 들어온 첫 프레임: 떨어질 소품의 모양을 파편 강체로 옮기고 원래 모습은 숨긴다.
        /// 무엇이 떨어지는지는 CollapsePlan이 정한다. 판정은 이미 끝났으므로 결과와 무관하다.
        /// </summary>
        void SpawnCollapse()
        {
            collapseSpawned = true;
            if (rc.Result.committed) return;
            int count = CollapsePlan.Collect(rc, collapseUids);
            uint launchSeed = unchecked((uint)seed + (uint)rc.RoundIndex * 7919u);
            for (int i = 0; i < count; i++)
            {
                GameObject view;
                if (!itemViews.TryGetValue(collapseUids[i], out view) || !view.activeSelf) continue;     // 다 녹은 얼음, 벗겨진 천
                Vector3 v = V(CollapsePlan.LaunchVelocity(launchSeed, i));
                var spin = new Vector3(v.z * 8f, v.x * 2f, -v.x * 6f);
                Color color = BoxTint.Get(view.GetComponent<Renderer>());
                if (!debris.Spawn(view.transform.position, view.transform.rotation, view.transform.localScale, color,
                    root.TransformDirection(v), root.TransformDirection(spin)))
                    Debug.Log("[붕괴 연출] 파편 풀이 비어서 " + view.name + "은 떨어지지 않는다");
                debrisUids.Add(collapseUids[i]);
                view.SetActive(false);
            }
        }

        void SyncHands(bool sealVisible)
        {
            HandPose left, right;
            BossChoreography.Hands(rc, out left, out right);
            handL.localPosition = V(left.pos);
            handR.localPosition = V(right.pos);
            stamp.SetActive(right.holdingStamp);
            if (right.holdingStamp) stamp.transform.localPosition = V(right.pos) + Vector3.down * 0.008f;
            seal.SetActive(sealVisible);
            SyncFxHands(left);
        }

        /// <summary>
        /// 환경 기믹과 카운터를 보이는 것으로 옮긴다 (2단계 명세 2.4, 2.5). 판정에는 영향이 없다.
        /// 창 크기에 맞춘 시야각도 여기서 정한다: 좁은 창에서는 시야각을 넓혀 천칭을 패널 사이에 넣는다.
        /// </summary>
        void SyncEnvironment(bool simulated)
        {
            cam.fieldOfView = HudLayout.FovDeg(Screen.width, Screen.height);
            RoundMods mods = rc.Mods;

            // 밀수선: 바닥이 φ만큼 기운다. 카메라와 등불이 −φ만큼 돌아서 화면에서는 등불이 곧게 서고 방이 기운다.
            float tilt = EnvView.FloorTiltDeg(rc);
            float shake = EnvView.TramShakeNowDeg(rc);
            cam.transform.rotation = camBaseRotation * Quaternion.Euler(0f, 0f, -tilt + shake);
            bool ship = mods.env == EnvKind.Ship;
            if (cabinLamp.gameObject.activeSelf != ship) cabinLamp.gameObject.SetActive(ship);
            if (ship) cabinLamp.localRotation = Quaternion.Euler(0f, 0f, -tilt);

            // 지하실: 알전구가 전차 구간에 떤다
            bool basement = mods.env == EnvKind.Basement;
            if (tramLamp.activeSelf != basement) tramLamp.SetActive(basement);
            if (basement) tramLamp.transform.localPosition = new Vector3(shake * 0.02f, 0.3f, 0.2f);

            // 나무판: 양쪽 접시에 깔려 있다
            bool boards = mods.boardMassKg > 0f;
            if (boardL.activeSelf != boards) { boardL.SetActive(boards); boardR.SetActive(boards); }

            // 청진기: 켜져 있으면 접시 위에 떠 있다가 1.0~2.0초 동안 B열을 누른다
            bool hasProbe = mods.probeMassKg > 0f;
            if (probe.activeSelf != hasProbe) probe.SetActive(hasProbe);
            if (hasProbe)
            {
                float y = EnvView.ProbePressing(rc) ? -ScaleGeometry.PanDrop + 0.05f : -ScaleGeometry.PanDrop + 0.11f;
                probe.transform.localPosition = new Vector3(ScaleGeometry.PanCenterX, y, 0.085f);
            }

            // 성화: 켜져 있으면 접시 옆에서 탄다. 천이 타는 순간부터 더 밝다
            bool fire = mods.coverBurnStep >= 0;
            if (holyFire.enabled != fire) holyFire.enabled = fire;
            if (holyFireBowl.activeSelf != fire) holyFireBowl.SetActive(fire);
            if (fire) holyFire.intensity = simulated && EnvView.CoverBurnedNow(rc) ? 4f : 2.5f;
        }

        void SyncBossWeights()
        {
            if (rc.State == DealState.ActSettlement || rc.State == DealState.RunOver) return;
            BossWeight[] weights = rc.Round.weights;
            if (bossViewsRound != rc.DealNumber)
            {
                bossViewsRound = rc.DealNumber;
                for (int i = 0; i < bossViews.Count; i++) Destroy(bossViews[i]);
                bossViews.Clear();
                for (int i = 0; i < weights.Length; i++)
                {
                    float s = BossChoreography.WeightSize(weights[i].massKg);       // 정품 추: 무거울수록 크다
                    bossViews.Add(Box("Boss Weight", beamView, Vector3.zero, new Vector3(s, s, s), new Color(0.75f, 0.6f, 0.25f)));
                }
            }
            // 거래 소개 동안에는 보스의 오른손이 추를 하나씩 접시로 옮긴다. 그 뒤에는 접시 칸에 있다.
            for (int i = 0; i < bossViews.Count && i < weights.Length; i++)
                bossViews[i].transform.localPosition = V(BossChoreography.WeightPosition(rc, i));
        }

        GameObject ViewOf(int uid, ItemDef def)
        {
            GameObject view;
            if (itemViews.TryGetValue(uid, out view)) return view;
            view = Box(def.id + " " + uid, beamView, Vector3.zero, Vector3.one * 0.05f, Color.white);
            itemViews[uid] = view;
            return view;
        }

        /// <summary>빔 로컬 좌표에서 소품의 위치와 크기 (명세 3.4).</summary>
        static void PoseOf(ItemDef def, Cell3 cell, bool rotated, out Vector3 pos, out Vector3 size, out Quaternion rotation)
        {
            rotation = Quaternion.identity;
            const float c = ScaleGeometry.CellSize;
            if (def.IsCover)
            {
                pos = new Vector3(ScaleGeometry.PanCenterX + (cell.x - 1 + (def.coverSize.x - 1) * 0.5f) * c,
                    -ScaleGeometry.PanDrop + 0.047f, (cell.y - 1 + (def.coverSize.y - 1) * 0.5f) * c);
                size = new Vector3(def.coverSize.x * c + 0.004f, 0.003f, def.coverSize.y * c + 0.004f);
                return;
            }
            if (cell.z == PlacedItem.HangLayer)
            {
                // 밑걸이 추: 접시 밑 고리에 매달려 있다. 고른 열의 가운데
                pos = new Vector3(ScaleGeometry.PanCenterX + (cell.x - 1) * c, -ScaleGeometry.PanDrop - 0.045f, 0f);
                size = new Vector3(0.034f, 0.06f, 0.034f);
                return;
            }
            int cols, rows;
            PanLayout.Footprint(def, rotated, out cols, out rows);
            Vec3f center = ScaleGeometry.PanLocalCenter(cell, cols, rows);
            pos = new Vector3(ScaleGeometry.PanCenterX + center.x, -ScaleGeometry.PanDrop + center.y, center.z);
            // 점유 칸은 배치 중심만 정한다. 메시의 로컬 크기는 회전 전 치수로 유지한다.
            size = new Vector3(def.panSize.x * c - 0.008f, 0.036f, def.panSize.y * c - 0.008f);
            if (rotated) rotation = Quaternion.Euler(0f, 90f, 0f);
            if (def.tall)
            {
                // 대형 틀: 두 층 높이
                pos.y += ScaleGeometry.LayerHeight * 0.5f;
                size.y = 0.036f + ScaleGeometry.LayerHeight;
            }
        }

        Color ColorOf(int uid, ItemDef def)
        {
            if (Bag.IsCashUid(uid)) return new Color(0.25f, 0.55f, 0.3f);
            Vec3f rgb = ItemLook.Rgb(def);
            return new Color(rgb.x, rgb.y, rgb.z);
        }
    }
}
