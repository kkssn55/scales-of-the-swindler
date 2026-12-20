using System.Collections.Generic;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>
    /// 1단계 프로토타입 실행기. 빈 장면에서 Play를 누르면 테이블, 천칭, 보스 실루엣을 코드로 만들고
    /// RunController를 돌린다. 화면은 임시 IMGUI다 (PrototypeGame.Hud.cs).
    /// 판정과 규칙은 전부 RiggedScale.Core에 있고, 이 클래스는 입력을 넘기고 상태를 그리기만 한다.
    /// </summary>
    public sealed partial class PrototypeGame : MonoBehaviour
    {
        /// <summary>장면에 PrototypeGame이 없으면 Play 때 자동으로 하나 만든다. 끄려면 false로.</summary>
        public static bool AutoStartEnabled = true;

        [Header("데이터 (비워 두면 PrototypeContent의 기본값)")]
        [SerializeField] ItemDataSO[] items;
        [SerializeField] BossDataSO bossData;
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
        GameObject ghost;
        bool paused;

        /// <summary>지금 돌고 있는 런. 테스트와 디버그용.</summary>
        public RunController Run { get { return rc; } }
        public ScaleSimulator Simulator { get { return sim; } }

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
            StartRun();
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
                catalog = PrototypeContent.Items();
            }
            BossDef boss = bossData != null ? bossData.ToDef() : PrototypeContent.Moneylender();
            RunRules rules = rulesData != null ? rulesData.rules : PrototypeContent.Rules();

            foreach (GameObject view in itemViews.Values) Destroy(view);
            itemViews.Clear();
            bossViewsRound = -1;
            ClearSelection();

            rc = new RunController(catalog, boss, rules, (uint)seed, usePhysX ? sim : null);
            rc.StateChanged += OnStateChanged;
            rc.Log += Debug.Log;
            rc.StartRun();
        }

        void OnStateChanged(DealState state)
        {
            // 물리가 도는 구간은 Countdown뿐이다. 그 밖에서는 빔을 0° 키네마틱으로 둔다.
            if (state != DealState.Countdown && state != DealState.CollapseJudge) sim.Park();
            if (state != DealState.Placement && state != DealState.Maintenance) ClearSelection();
        }

        void Update()
        {
            // 일시정지: 스텝과 모든 타이머를 멈춘다. timeScale은 건드리지 않는다.
            RunPending();
            if (!paused) rc.Tick(Time.unscaledDeltaTime);
            SyncView();
        }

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
            cam.transform.position = new Vector3(0f, 0.55f, -1.05f);
            cam.transform.LookAt(new Vector3(0f, -0.08f, 0f));
            cam.fieldOfView = 40f;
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

            Box("Table", root, new Vector3(0f, -0.33f, 0.05f), new Vector3(1.5f, 0.05f, 0.9f), new Color(0.16f, 0.1f, 0.07f));
            Box("Stand", root, new Vector3(0f, -0.155f, 0.03f), new Vector3(0.03f, 0.31f, 0.03f), new Color(0.3f, 0.26f, 0.2f));
            // 보스 실루엣과 양손 (임시 도형)
            Box("Boss Silhouette", root, new Vector3(0f, 0.15f, 0.75f), new Vector3(0.55f, 0.9f, 0.2f), new Color(0.01f, 0.01f, 0.012f));
            Box("Boss Hand L", root, new Vector3(-0.45f, -0.29f, 0.3f), new Vector3(0.09f, 0.03f, 0.12f), new Color(0.2f, 0.16f, 0.14f));
            Box("Boss Hand R", root, new Vector3(-0.15f, -0.29f, 0.3f), new Vector3(0.09f, 0.03f, 0.12f), new Color(0.2f, 0.16f, 0.14f));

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

            ghost = Box("Ghost", beamView, Vector3.zero, Vector3.one * 0.05f, Color.green);
            ghost.SetActive(false);

            sim = ScaleSimulator.Create(root);
            sim.transform.SetParent(transform, true);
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
            go.GetComponent<Renderer>().material.color = color;
            return go;
        }

        // ───────────── 상태 → 화면 ─────────────

        void SyncView()
        {
            beamView.localRotation = Quaternion.Euler(0f, 0f, rc.CurrentThetaDeg);
            heatLamp.enabled = rc.HeatLampOn;
            SyncBossWeights();

            liveUids.Clear();
            PanLayout layout = rc.layout;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                PlacedItem p = layout.placed[i];
                ItemDef def = layout.DefOf(p.uid);
                if (def == null) continue;
                GameObject view = ViewOf(p.uid, def);
                liveUids.Add(p.uid);
                Vector3 pos, size;
                PoseOf(def, p.cell, p.rotated, out pos, out size);
                view.transform.localPosition = pos;
                view.transform.localScale = size;
                view.GetComponent<Renderer>().material.color = ColorOf(p.uid, def);
                view.SetActive(true);
            }

            // 3초 동안과 그 뒤 판정 화면에서는 기록된 프레임으로 위치와 숨김을 덮어쓴다 (얼음, 쥐)
            bool playback = rc.State == DealState.Countdown && rc.Phase == CountdownPhase.RewindPlayback;
            bool recorded = rc.recorder.Count > 0
                && (rc.State == DealState.CollapseJudge || (rc.State == DealState.Countdown && rc.Phase != CountdownPhase.Inspection));
            if (recorded)
            {
                int step = playback ? rc.PlaybackStep : rc.recorder.Count - 1;
                ScaleModel model = rc.CountdownModel;
                for (int i = 0; i < model.PointCount && i < rc.recorder.ItemCount; i++)
                {
                    if (model.IsBossPoint(i)) continue;
                    GameObject view;
                    if (!itemViews.TryGetValue(model.UidOf(i), out view) || !liveUids.Contains(model.UidOf(i))) continue;
                    ItemFrame f = rc.recorder.FrameAt(step, i);
                    Vector3 pos = view.transform.localPosition;
                    pos.x = f.localPos.x;
                    view.transform.localPosition = pos;
                    if ((f.flags & ItemFrame.Hidden) != 0) view.SetActive(false);
                }
            }

            deadUids.Clear();
            foreach (KeyValuePair<int, GameObject> kv in itemViews)
                if (!liveUids.Contains(kv.Key)) deadUids.Add(kv.Key);
            for (int i = 0; i < deadUids.Count; i++)
            {
                Destroy(itemViews[deadUids[i]]);
                itemViews.Remove(deadUids[i]);
            }
        }

        void SyncBossWeights()
        {
            if (rc.State == DealState.ActSettlement || rc.State == DealState.RunOver || bossViewsRound == rc.RoundIndex) return;
            bossViewsRound = rc.RoundIndex;
            for (int i = 0; i < bossViews.Count; i++) Destroy(bossViews[i]);
            bossViews.Clear();
            BossWeight[] weights = rc.Round.weights;
            for (int i = 0; i < weights.Length; i++)
            {
                float s = 0.035f + 0.01f * weights[i].massKg;      // 정품 추: 무거울수록 크다
                var pos = new Vector3(-ScaleGeometry.ArmOfColumn(weights[i].cell.x),
                    -ScaleGeometry.PanDrop + s * 0.5f, (weights[i].cell.y - 1) * ScaleGeometry.CellSize);
                bossViews.Add(Box("Boss Weight", beamView, pos, new Vector3(s, s, s), new Color(0.75f, 0.6f, 0.25f)));
            }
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
        static void PoseOf(ItemDef def, Cell3 cell, bool rotated, out Vector3 pos, out Vector3 size)
        {
            const float c = ScaleGeometry.CellSize;
            if (def.IsCover)
            {
                pos = new Vector3(ScaleGeometry.PanCenterX + (cell.x - 1 + (def.coverSize.x - 1) * 0.5f) * c,
                    -ScaleGeometry.PanDrop + 0.047f, (cell.y - 1 + (def.coverSize.y - 1) * 0.5f) * c);
                size = new Vector3(def.coverSize.x * c + 0.004f, 0.003f, def.coverSize.y * c + 0.004f);
                return;
            }
            int cols, rows;
            PanLayout.Footprint(def, rotated, out cols, out rows);
            Vec3f center = ScaleGeometry.PanLocalCenter(cell, cols, rows);
            pos = new Vector3(ScaleGeometry.PanCenterX + center.x, -ScaleGeometry.PanDrop + center.y, center.z);
            size = new Vector3(cols * c - 0.008f, 0.036f, rows * c - 0.008f);
        }

        Color ColorOf(int uid, ItemDef def)
        {
            if (Bag.IsCashUid(uid)) return new Color(0.25f, 0.55f, 0.3f);
            switch (def.id)
            {
                case PrototypeContent.FakeGold: return new Color(0.95f, 0.78f, 0.2f);
                case PrototypeContent.Ice: return new Color(0.6f, 0.85f, 1f);
                case PrototypeContent.Magnet: return new Color(0.8f, 0.12f, 0.12f);
                case PrototypeContent.Rat: return new Color(0.45f, 0.38f, 0.33f);
                case PrototypeContent.Lead: return new Color(0.32f, 0.33f, 0.38f);
                case PrototypeContent.Cloth: return new Color(0.35f, 0.08f, 0.12f);
                default: return Color.gray;
            }
        }
    }
}
