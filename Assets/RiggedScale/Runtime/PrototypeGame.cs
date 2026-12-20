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
        Transform handL, handR;
        GameObject stamp, seal;
        DebrisPool debris;
        DragSession drag;
        readonly PauseState pause = new PauseState();
        bool collapseSpawned;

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
            pause.Clear();
            debris.Clear();
            debrisUids.Clear();
            collapseSpawned = false;

            rc = new RunController(catalog, boss, rules, (uint)seed, usePhysX ? sim : null);
            drag = new DragSession(rc);
            rc.StateChanged += OnStateChanged;
            rc.Log += Debug.Log;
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
            if (!pause.IsPaused) rc.Tick(Time.unscaledDeltaTime);
            SyncView();
            if (!pause.IsPaused) debris.Step(Time.unscaledDeltaTime);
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

            ghost = Box("Ghost", beamView, Vector3.zero, Vector3.one * 0.05f, Color.green);
            ghost.SetActive(false);

            sim = ScaleSimulator.Create(root);
            sim.transform.SetParent(transform, true);
            debris = DebrisPool.Create(transform, root.TransformPoint(TableCenter), TableSize);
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
            DealResult res = rc.Result;
            bool judge = rc.State == DealState.CollapseJudge && res != null;
            bool countdown = rc.State == DealState.Countdown;
            // 붕괴 연출: 3초가 진행된 거래의 판정 화면에서, 빔이 마지막 각도에서 리밋까지 넘어간다
            bool collapsing = judge && res.countdownRan;
            float theta = rc.CurrentThetaDeg;
            if (collapsing) theta = CollapsePlan.BeamAngle(theta, rc.StateTime);
            beamView.localRotation = Quaternion.Euler(0f, 0f, theta);
            heatLamp.enabled = rc.HeatLampOn;
            SyncBossWeights();
            SyncHands(judge && res.outcome == DealOutcome.Success);

            if (!judge && (collapseSpawned || debris.ActiveCount > 0))
            {
                // 판정 화면을 떠났거나 되감았다: 파편을 치우고 소품을 다시 보인다
                debris.Clear();
                debrisUids.Clear();
                collapseSpawned = false;
            }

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
                if (debrisUids.Contains(p.uid) || (def.IsCover && stripped))
                {
                    view.SetActive(false);      // 파편으로 바뀌었거나, 보스가 벗긴 천
                    continue;
                }
                Vector3 pos, size;
                PoseOf(def, p.cell, p.rotated, out pos, out size);
                view.transform.localPosition = pos;
                view.transform.localScale = size;
                Color color = ColorOf(p.uid, def);
                if (drag.Active && drag.Uid == p.uid) color *= 0.45f;       // 들고 있는 소품의 원래 자리
                view.GetComponent<Renderer>().material.color = color;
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
                    if (model.IsBossPoint(i)) continue;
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
                    if (!layout.IsVisibleBar(i, res.clothStripped)) continue;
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
            }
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
                Color color = view.GetComponent<Renderer>().material.color;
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
        }

        void SyncBossWeights()
        {
            if (rc.State == DealState.ActSettlement || rc.State == DealState.RunOver) return;
            BossWeight[] weights = rc.Round.weights;
            if (bossViewsRound != rc.RoundIndex)
            {
                bossViewsRound = rc.RoundIndex;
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
