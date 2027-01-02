using System.Collections.Generic;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    // 장면. 무엇이 어디에 어떤 모습으로 있는지는 Core의 무대 계산(StagePlan, StagePose, CameraPlan, LightPlan, ItemMood, Cascade)이 정하고,
    // 여기는 그 값을 유니티 물건에 옮기기만 한다. 같은 식으로 그리는 미리보기가 tools/NoirPreview에 있다.
    public sealed partial class PrototypeGame
    {
        NoirLook look;
        PuffPool puffs;
        Camera cam;
        float stageClock;               // 멈춘 동안에는 흐르지 않는 시각: 비, 불꽃, 숨
        CameraPose camPose, normalPose;
        float editBlend;
        bool camPlaced;

        Transform root;                 // 피벗이 원점, 힌지 축은 월드 Z (보스 방향)
        Transform beamView;             // 판정용 강체와 분리된 보이는 빔
        Transform panL, panR;           // 사슬에 매달린 접시. 접시에 딸린 것은 전부 이 밑에 접시 좌표로 놓는다
        Transform lampView;
        Renderer lampRenderer;
        GameObject ghost, ghostCells;   // 놓기 전의 소품과 차지할 칸
        Material ghostMaterial;

        // 보스
        string bossShown;
        GameObject bossBody, bossHead, stamp, seal, contract;
        Transform handL, handR, armL, armR;
        readonly Mesh[] handMeshes = new Mesh[3];

        // 환경과 카운터
        Light heatLamp, holyFire;       // 켜고 끄는 상태를 들고 있는다. 빛은 셰이더가 LightPlan의 값으로 그린다
        GameObject heatLampStand, holyFireBowl, cabinLamp, basementBulb, probe, boardL, boardR;

        // 저울 위의 것
        readonly Dictionary<int, GameObject> itemViews = new Dictionary<int, GameObject>();
        readonly Dictionary<int, GameObject> smokeViews = new Dictionary<int, GameObject>();   // 연막 향의 연기, 드라이아이스의 김
        readonly Dictionary<int, int> placedKeys = new Dictionary<int, int>(32);
        readonly Dictionary<int, float> droppedAt = new Dictionary<int, float>(32);
        readonly List<GameObject> bossViews = new List<GameObject>();
        readonly GameObject[] hangers = new GameObject[ScaleGeometry.Columns];
        readonly HashSet<int> liveUids = new HashSet<int>();
        readonly List<int> deadUids = new List<int>();
        readonly List<int> collapseUids = new List<int>();
        readonly HashSet<int> debrisUids = new HashSet<int>();
        int bossViewsRound = -1;
        GameObject throwView;
        float panKickDeg, panKickAt = -10f;     // 소품을 놓을 때 접시가 출렁이는 정도와 그 시각
        float restDeg;                          // 거래 사이에 수평으로 돌아오는 빔의 각도

        // 쏟아지는 금화
        readonly Cascade gold = new Cascade();
        readonly Transform[] goldViews = new Transform[Cascade.MaxCoins + Cascade.MaxGems];
        readonly bool[] goldViewIsGem = new bool[Cascade.MaxCoins + Cascade.MaxGems];
        bool goldShown, goldStill;

        static readonly Vector3 TableCenter = new Vector3(0f, StageGeometry.TableY - 0.025f, (RoomParts.TableFrontZ + RoomParts.TableBackZ) * 0.5f);
        static readonly Vector3 TableSize = new Vector3(RoomParts.TableHalfX * 2f, 0.05f, RoomParts.TableBackZ - RoomParts.TableFrontZ);

        // ───────────── 만들기 ─────────────

        static readonly int[] FirstPuffs = { (int)PuffKind.PlaceDust, (int)PuffKind.StampDust, (int)PuffKind.LampDust, (int)PuffKind.Glitter };

        /// <summary>쓸 모양을 다른 스레드에서 미리 만든다. 먼저 보이는 것부터: 방, 첫 보스, 처음 가방에 든 것, 그다음에 나머지 전부.</summary>
        static void BakeModels()
        {
            foreach (StagePiece p in StagePlan.Pieces) MeshBank.Bake(p.mesh, p.build);
            MeshBank.Bake("needle", BalanceParts.Needle);
            BakeBoss(HandModels.Bosses[0]);
            BakeProp(PropModels.Contract);
            BakeProp(PropModels.Stamp);
            ItemDef[] catalog = Stage2Items.All();
            foreach (string id in new[] { PrototypeContent.FakeGold, PrototypeContent.Lead, PrototypeContent.Cloth, PrototypeContent.Ice })
                foreach (ItemDef def in catalog) if (def.id == id) MeshBank.BakeItem(def);
            MeshBank.Bake("weight", WeightMesh);
            MeshBank.Bake("coin", TreasureParts.Coin);
            MeshBank.Bake("gem", GemMesh);
#if RIGGEDSCALE_COMON
            BakeAnimals();
#endif
            foreach (int kind in FirstPuffs) MeshBank.Bake(Puffs.Of((PuffKind)kind).mesh, Puffs.Of((PuffKind)kind).build);
            foreach (ItemDef def in catalog) MeshBank.BakeItem(def);
            foreach (string id in new[] { PropModels.SealMark, PropModels.HeatLamp, PropModels.Stethoscope, PropModels.BasementBulb, PropModels.Board, PropModels.CabinLamp, PropModels.HolyFire })
                BakeProp(id);
            for (int i = 1; i < HandModels.Bosses.Length; i++) BakeBoss(HandModels.Bosses[i]);
        }

        static MeshData WeightMesh() { return ItemModels.Unit(ItemModels.BossWeight, new Vec3f(0.05f, 0.05f, 0.05f)); }
        static MeshData GemMesh() { return TreasureParts.Gem(1f, 8, Paint.White); }
        static void BakeProp(string id) { MeshBank.Bake(id, () => PropModels.Build(id)); }
        static Mesh PropMesh(string id) { return MeshBank.Get(id, () => PropModels.Build(id)); }

        static void BakeBoss(string boss)
        {
            MeshBank.Bake(BossModels.Name(boss) + "_coat", () => BossModels.Coat(boss));
            MeshBank.Bake(BossModels.Name(boss) + "_head", () => BossModels.Head(boss));
            BakeProp(HandModels.ArmName(boss));
            foreach (HandShape shape in new[] { HandShape.Rest, HandShape.Grip, HandShape.Snap }) BakeProp(HandModels.Name(boss, shape));
        }

        static Transform Group(string name, Transform parent)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        /// <summary>
        /// 크기만 다른 상자 (눈금, 자, 표시). lit이면 그만큼 스스로 빛난다. 등의 그림자는 드리우지 않는다.
        /// </summary>
        GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Color color, float lit = 0f)
        {
            GameObject go = look.Make(name, parent, MeshBank.Cube(lit, 0f, 0.55f), Skin.Painted, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            BoxTint.Set(go.GetComponent<Renderer>(), color);
            return go;
        }

        /// <summary>그 막이나 그 순간에만 나오는 도구. 처음 보일 때 모델을 입힌다.</summary>
        GameObject Prop(string name, Transform parent, bool casts = true)
        {
            GameObject go = look.Make(name, parent, null, Skin.Painted, casts);
            BoxTint.Glow(go.GetComponent<Renderer>(), 1f);
            go.SetActive(false);
            return go;
        }

        static void ShowProp(GameObject go, string id, bool on)
        {
            if (on)
            {
                var filter = go.GetComponent<MeshFilter>();
                if (filter.sharedMesh == null) filter.sharedMesh = PropMesh(id);
            }
            if (go.activeSelf != on) go.SetActive(on);
        }

        /// <summary>Core의 자세(세 축과 원점)를 유니티의 자리, 회전, 크기로.</summary>
        static void Pose(Transform t, Xform m)
        {
            t.localPosition = V(m.t);
            t.localRotation = Quaternion.LookRotation(V(m.z), V(m.y));
            t.localScale = new Vector3(m.Det < 0f ? -V3.Len(m.x) : V3.Len(m.x), V3.Len(m.y), V3.Len(m.z));
        }

        Light Lamp(string name, Vec3f at, float range, Color color)
        {
            Light light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.position = V(at);
            light.type = LightType.Point;
            light.range = range;
            light.intensity = 2.5f;
            light.color = color;
            light.enabled = false;
            return light;
        }

        void BuildScene()
        {
            BakeModels();
            root = Group("ScaleRoot", transform);

            cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.transform.SetParent(transform, false);
            }
            camBasePosition = cam.transform.position;
            cam.fieldOfView = HudLayout.BaseFovDeg;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.04f);     // 어두운 방
            // 만든 것은 전부 이 오브젝트 아래에 둔다. 이 오브젝트를 지우면 함께 사라진다.
            look = NoirLook.Create(transform, cam);
            puffs = new PuffPool(look, transform);
            if (!look.Supported)
            {
                // 느와르 셰이더를 못 쓰는 장치: 기본 재질과 스포트라이트 하나로 그린다
                Light key = fallbackKey = Lamp("Key Light", new Vec3f(0f, 1.2f, -0.4f), 4f, WarmKey);
                key.type = LightType.Spot;
                key.transform.LookAt(new Vector3(0f, -0.2f, 0f));
                key.spotAngle = 80f;
                key.enabled = true;
            }

            beamView = Group("BeamView", root);
            panL = Group("PanView L", root);
            panR = Group("PanView R", root);
            foreach (StagePiece p in StagePlan.Pieces)
            {
                Transform parent = p.group == StageGroup.Beam ? beamView : p.group == StageGroup.BossPan ? panL : p.group == StageGroup.PlayerPan ? panR : root;
                GameObject go = look.Make(p.name, parent, MeshBank.Get(p.mesh, p.build), p.skin, p.casts);
                Vector3 at = V(p.at);
                if (parent == panL || parent == panR) at += new Vector3((parent == panL ? -1f : 1f) * ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop, 0f);
                go.transform.localPosition = at;
                BoxTint.Glow(go.GetComponent<Renderer>(), p.name == "Neon" ? 5f : 1f);
                if (p.name != "Lamp") continue;
                lampView = go.transform;
                lampRenderer = go.GetComponent<Renderer>();
            }

            DressCounter();

            // 보스: 몸과 양손과 팔. 모델은 막이 바뀔 때 갈아입힌다
            bossBody = Prop("Boss Silhouette", root, false);
            bossHead = Prop("Dealer Head", bossBody.transform, false);
            bossHead.SetActive(true);
            handL = Prop("Boss Hand L", root).transform;
            handR = Prop("Boss Hand R", root).transform;
            armL = Prop("Boss Arm L", root, false).transform;
            armR = Prop("Boss Arm R", root, false).transform;
            foreach (GameObject part in new[] { bossBody, handL.gameObject, handR.gameObject, armL.gameObject, armR.gameObject }) part.SetActive(true);
            // 도장은 오른손에 붙어 다니고, 성사하면 계약서에 인주 자국이 남는다
            contract = Prop("Contract", root);
            ShowProp(contract, PropModels.Contract, true);
            stamp = Prop("Stamp", root);
            seal = Prop("Seal Mark", root, false);
            seal.transform.localPosition = new Vector3(BossChoreography.StampSpot.x, StageGeometry.TableY + StagePose.PaperThick, BossChoreography.StampSpot.z);

            // 접시 밑의 고리: 밑걸이 추를 건 열에만 보인다. 접시 바닥(-108 mm)부터 추의 윗면(-115 mm)까지
            for (int col = 0; col < hangers.Length; col++)
            {
                hangers[col] = Prop("Hanger " + col, panR);
                hangers[col].transform.localPosition = new Vector3(ScaleGeometry.ArmOfColumn(col), -ScaleGeometry.PanDrop - 0.0115f, 0f);
                hangers[col].transform.localScale = new Vector3(0.008f, 0.007f, 0.008f);
            }

            ghostMaterial = new Material(look.Ghost != null ? look.Ghost : look.Of(Skin.Painted));
            ghost = look.Make("Ghost", panR, null, ghostMaterial, false);
            ghostCells = look.Make("Ghost Cells", panR, MeshBank.Cube(0f, 0f, 0.55f), ghostMaterial, false);
            ghost.SetActive(false);
            ghostCells.SetActive(false);
            BuildPreviewBeam();
            BuildScaleDial();

            // 2단계 카운터와 환경. 필요할 때만 보인다
            boardL = Prop("Wood Board L", panL);
            boardR = Prop("Wood Board R", panR);
            boardL.transform.localPosition = new Vector3(-ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop, 0f);
            boardR.transform.localPosition = new Vector3(ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop, 0f);
            probe = Prop("Stethoscope", root);
            heatLamp = Lamp("Heat Lamp", PropPose.HeatLampGlow, 1.2f, new Color(1f, 0.55f, 0.15f));       // 백열등 (Lv.2 카운터)
            heatLampStand = Prop("Heat Lamp Stand", root);
            heatLampStand.transform.localPosition = V(PropPose.HeatLamp);
            heatLampStand.transform.localRotation = Quaternion.Euler(0f, PropPose.HeatLampYawDeg, 0f);
            holyFire = Lamp("Holy Fire", PropPose.HolyFireGlow, 0.9f, new Color(1f, 0.35f, 0.08f));        // 성화: 플레이어 접시 옆의 불
            holyFireBowl = Prop("Holy Fire Bowl", root);
            holyFireBowl.transform.localPosition = V(PropPose.HolyFire);
            GameObject flame = puffs.Loop("Holy Flame", PuffKind.Flame, holyFireBowl.transform), embers = puffs.Loop("Holy Embers", PuffKind.Embers, holyFireBowl.transform);
            flame.transform.position = embers.transform.position = V(PropPose.HolyFireFlame);
            flame.transform.localScale = Vector3.one * 0.024f;
            cabinLamp = Prop("Cabin Lamp", root, false);                                                   // 천장의 한 점에 매달린 등불
            Box("Lamp Cord", cabinLamp.transform, new Vector3(0f, PropPose.CabinCord * 0.5f, 0f), new Vector3(0.0035f, PropPose.CabinCord, 0.0035f), new Color(0.10f, 0.08f, 0.06f));
            basementBulb = Prop("Basement Bulb", root, false);

            for (int i = 0; i < goldViews.Length; i++)
            {
                GameObject coin = look.Make("Payout Coin " + i, root, MeshBank.Get("coin", TreasureParts.Coin), Skin.Coin);
                BoxTint.Set(coin.GetComponent<Renderer>(), Color.white);
                coin.SetActive(false);
                goldViews[i] = coin.transform;
            }

            sim = ScaleSimulator.Create(root);
            sim.transform.SetParent(transform, true);
            debris = DebrisPool.Create(transform, look, root.TransformPoint(TableCenter), TableSize);
            BuildFx();
        }

        /// <summary>새 판: 앞 판의 소품과 연출을 치운다.</summary>
        void ClearStage()
        {
            foreach (GameObject view in itemViews.Values) Destroy(view);
            itemViews.Clear();
            wearOutlines.Clear();
            foreach (GameObject cloud in smokeViews.Values) Destroy(cloud);
            smokeViews.Clear();
            placedKeys.Clear();
            droppedAt.Clear();
            bossViewsRound = -1;
            debris.Clear();
            debrisUids.Clear();
            puffs.Clear();
            collapseSpawned = false;
            panKickAt = -10f;
            restDeg = 0f;
            HideGold();
            HideAnimal();
            ShowScale(true);
        }

        /// <summary>빔과 두 접시. 진엔딩의 폭발에서만 사라진다.</summary>
        void ShowScale(bool on)
        {
            beamView.gameObject.SetActive(on);
            panL.gameObject.SetActive(on);
            panR.gameObject.SetActive(on);
        }

        // ───────────── 상태 → 화면 ─────────────

        void SyncView(float dt)
        {
            if (deskEntrance > 0f) deskEntrance = Mathf.Max(0f, deskEntrance - dt);
            DealResult res = rc.Result;
            bool judge = rc.State == DealState.CollapseJudge && res != null;
            bool countdown = rc.State == DealState.Countdown;
            // 붕괴 연출: 3초가 진행된 거래의 판정 화면에서, 빔이 마지막 각도에서 리밋까지 넘어간다
            bool collapsing = judge && res.countdownRan;
            bool ending = rc.State == DealState.TrueEnding;
            SyncGoldPlan();

            float theta = DealClock.Rewinding(rc) ? CollapsePlan.RewindAngle(rc) : rc.CurrentThetaDeg;
            if (collapsing || goldShown) theta = CollapsePlan.BeamAngle(res.finalDeg, ImpactFx.FxTime(rc.SinceVerdict));
            if (goldShown) theta = gold.BeamDeg(theta, rc.SinceVerdict);        // 금화가 쌓이면서 플레이어의 접시가 내려간다
            if (ending) theta = EndingPlan.BeamAngle(rc.EndingTime);
            // 거래가 끝난 저울은 툭 튀어 돌아오지 않고, 기운 자리에서 천천히 수평으로 선다
            bool resting = !goldShown && (rc.State == DealState.Maintenance || rc.State == DealState.ActSettlement || rc.State == DealState.RunOver || rc.State == DealState.DealIntro);
            restDeg = resting ? restDeg * Mathf.Exp(-5f * dt) : theta;
            if (resting) theta = restDeg;
            if (rc.State == DealState.Placement) SyncDrops();
            else if (!countdown) panKickAt = -10f;
            PoseScale(theta, view.panZoom ? 0f : PanSwingDeg());
            SyncPreviewBeam();
            SyncScaleDial(theta);
            if (HoldTime) glue.Reset();
            glue.Begin(rc, dt);
            SyncEnvironment(countdown || judge, theta);
            SyncBossWeights();
            SyncBoss(judge && res.outcome == DealOutcome.Success, ending);

            if (!judge && !ending && (collapseSpawned || debris.ActiveCount > 0))
            {
                // 판정 화면을 떠났거나 되감았다: 파편을 치우고 소품을 다시 보인다
                debris.Clear();
                debrisUids.Clear();
                collapseSpawned = false;
            }

            SyncAnimal(judge, dt);
            SyncItems(countdown, judge);
            if (collapsing && !collapseSpawned) SpawnCollapse();
            SyncTakenBars();
            DropDeadViews();
            SyncEnding();
            SyncThrow();
            SyncGold(theta);
            SyncCamera(dt);
            if (look.Supported)
            {
                if (view.atDoor) { DoorwayLighting(); return; }
                LightPlan.Apply(rc, look.rig, stageClock);
                look.rig.Lens = editBlend > 0f ? CameraPlan.LensAt(camPose, editBlend) : CameraPlan.Lens(rc, camPose);
                if (rc.State == DealState.DealIntro || rc.State == DealState.Placement)
                {
                    look.rig.Beam.x *= 0.58f;
                    look.rig.Lens.y = 0.33f;
                    look.rig.Lens.z = 0.011f;
                    look.rig.Lens.w = 0.027f;
                    // The brass chains are very close to the lamp when
                    // looking into the pan. Narrow their dithered penumbra
                    // during the zoom without changing the inspection light.
                    look.rig.KeyPos.w *= 1f - .32f * editBlend;
                    look.rig.ShadowInfo.w *= 1f - .20f * editBlend;
                }
                FocusDealer(look.rig);
            }
        }

        void PoseScale(float theta, float swingDeg)
        {
            beamView.localRotation = Quaternion.Euler(0f, 0f, theta);
            Pose(panL, StagePose.Pan(-1, theta));
            Pose(panR, StagePose.Pan(1, theta, swingDeg));
        }

        // ───── 카메라 ─────

        /// <summary>화질의 단계 (0이 가장 좋다). 스크린샷과 내보내기는 찍는 동안만 올린다.</summary>
        public int LookStep { get { return look.Step; } set { look.SetStep(value); } }
        internal int LookSamples { get { return look.SceneSamples; } }

        void SyncCamera(float dt)
        {
            CameraPose want = view.atDoor ? Doorway : CameraPlan.At(rc);
            // 시간을 붙잡아 둔 동안(스크린샷, 테스트)에는 따라가는 도중이 아니라 도착한 자리를 보인다
            normalPose = camPlaced && !HoldTime ? CameraPose.Mix(normalPose, want, CameraPlan.Follow(rc.State, dt)) : want;
            float goal = view.panZoom && rc.State == DealState.Placement && !view.atDoor ? 1f : 0f;
            editBlend = !camPlaced || HoldTime || view.reduceMotion ? goal
                : Mathf.MoveTowards(editBlend, goal, dt / (goal > 0f ? 0.22f : 0.18f));
            float close = V3.Step(0f, 1f, editBlend);
            camPose = close == 0f ? normalPose : CameraPose.Mix(normalPose, CameraPlan.EditPan(Screen.width, Screen.height), close);
            // For the portrait only, leave the near beam and suspension chains
            // behind the image plane. Restore the editing lens on the cut or skip.
            float near = FacingDealer ? DealerGaze.Near : .05f;
            if (Mathf.Abs(cam.nearClipPlane - near) > .0001f) cam.nearClipPlane = near;
            if (FacingDealer) camPose = FaceFrame();
            camPlaced = true;
            bool calm = FacingDealer || close > 0f || rc.State == DealState.Countdown || rc.State == DealState.CollapseJudge;
            Vec3f drift = HoldTime || calm || view.reduceMotion ? V3.Zero : CameraPlan.Drift(stageClock, 1f);
            // 밀수선: 바닥이 φ만큼 기운다. 카메라가 −φ만큼 돌아서 화면에서는 방이 기울고 등불만 곧게 선다. 지하실은 전차에 떤다
            float roll = -EnvView.FloorTiltDeg(rc) + (view.reduceMotion ? 0f : EnvView.TramShakeNowDeg(rc));
            AimCamera(camPose, V(drift), roll * (1f - close));
            float fov = HudLayout.FovDeg(Screen.width, Screen.height);
            cam.fieldOfView = close > 0f ? Mathf.Lerp(fov, CameraPlan.EditFov(Screen.width, Screen.height), close) : fov;
#if RIGGEDSCALE_COMON
            if (AtBoss)
            {
                FrameTalk();
                KickLens(pressure.ImpactAge, .31f);
                return;
            }
#endif
            cam.fieldOfView = pressure.Fov(cam.fieldOfView, FacingDealer, view.reduceMotion);
        }

        void AimCamera(CameraPose pose, Vector3 offset, float rollDeg)
        {
            Vector3 at = root.TransformPoint(V(pose.pos)) + offset;
            cam.transform.SetPositionAndRotation(at,
                Quaternion.LookRotation(root.TransformPoint(V(pose.target)) + offset * 0.4f - at, Vector3.up) * Quaternion.Euler(0f, 0f, rollDeg));
        }

        // ───── 소품 ─────

        const float DropSec = 0.10f, DropHeight = 0.045f, SettleSec = 0.09f;

        /// <summary>
        /// 새로 놓였거나 자리가 바뀐 소품을 알아본다. 위에서 떨어져 내려앉고, 먼지가 밀려나고, 무거울수록 접시가 크게 출렁인다.
        /// 배치 단계에 막 들어온 프레임에는 이미 놓인 것(되감기로 돌아온 배치)을 기억만 한다.
        /// </summary>
        void SyncDrops()
        {
            bool live = fxSeen && fxState == DealState.Placement && fxRound == rc.RoundIndex;
            PanLayout layout = rc.layout;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                PlacedItem p = layout.placed[i];
                int key = PlacedKey(p), had;
                if (placedKeys.TryGetValue(p.uid, out had) && had == key) continue;
                placedKeys[p.uid] = key;
                ItemDef def = layout.DefOf(p.uid);
                if (!live || def == null) continue;
                Kick(def.massKg);
                if (p.cell.z == PlacedItem.HangLayer) continue;
                droppedAt[p.uid] = stageClock;
                if (def.IsCover) continue;
                Vec3f pos, size;
                float yaw;
                StagePose.Item(def, p.cell, p.rotated, out pos, out size, out yaw);
                bool turned = yaw != 0f;
                puffs.Play(PuffKind.PlaceDust, panR.TransformPoint(new Vector3(pos.x, pos.y - size.y * 0.5f + 0.002f, pos.z)),
                    new Vector3((turned ? size.z : size.x) * 0.55f, 1f, (turned ? size.x : size.z) * 0.55f), DropSec);
            }
            if (placedKeys.Count <= layout.placed.Count) return;
            deadUids.Clear();
            foreach (KeyValuePair<int, int> kv in placedKeys) if (!layout.IsPlaced(kv.Key)) deadUids.Add(kv.Key);
            for (int i = 0; i < deadUids.Count; i++) placedKeys.Remove(deadUids[i]);
            if (live) Kick(-0.6f);
        }

        void Kick(float massKg)
        {
            panKickDeg = Mathf.Sign(massKg) * Mathf.Min(3.2f, 0.9f + 1.3f * Mathf.Sqrt(Mathf.Abs(massKg)));
            panKickAt = stageClock + (massKg > 0f ? DropSec : 0f);
        }

        /// <summary>접시가 고리에 매달려 흔들리는 각도. 0.9초쯤에 가라앉는다.</summary>
        float PanSwingDeg()
        {
            float t = stageClock - panKickAt;
            return t < 0f || t > 1.6f ? 0f : panKickDeg * Mathf.Exp(-4.2f * t) * Mathf.Sin(15f * t);
        }

        /// <summary>놓인 뒤의 시각 t에 소품이 떠 있는 높이와 세로로 눌린 정도. 쇠와 돌은 톡 튀고, 말랑한 것과 산 것은 눌렸다 펴진다.</summary>
        static void DropPose(ItemDef def, float t, out float lift, out float squash)
        {
            float k = Mathf.Clamp01(t / DropSec), after = t <= DropSec || t >= DropSec + SettleSec ? 0f : Mathf.Sin(Mathf.PI * (t - DropSec) / SettleSec);
            bool soft = def.kind == ItemKind.Sponge || def.walkIntervalSec > 0f || def.kind == ItemKind.Toad || def.kind == ItemKind.Snail || def.kind == ItemKind.Snake;
            lift = DropHeight * (1f - k * k) + (soft ? 0f : 0.004f * after);
            squash = soft ? 1f - 0.20f * after : 1f;
        }

        GameObject ViewOf(int uid, ItemDef def)
        {
            GameObject view;
            if (itemViews.TryGetValue(uid, out view)) return view;
            view = look.Make(def.id + " " + uid, panR, MeshBank.Item(def), Skin.Painted);
            itemViews[uid] = view;
            return view;
        }

        void SyncItems(bool countdown, bool judge)
        {
            // 보스가 벗겼거나 탄 덮개는 보이지 않는다 (성화, 옆에서 폭주한 달군 쇳덩이)
            bool stripped = rc.ClothStripped && (countdown || judge) &&
                (!countdown || rc.Phase != CountdownPhase.RewindPlayback || rc.PlaybackStep >= rc.LiftStep);
            // 3초 동안과 그 뒤 판정 화면에서는 기록된 프레임으로 위치와 숨김, 녹은 정도를 정한다 (얼음, 쥐)
            bool recorded = rc.recorder.Count > 0 && (rc.State == DealState.CollapseJudge || (countdown && rc.Phase != CountdownPhase.Inspection));
            int step = !recorded ? 0 : countdown && rc.Phase == CountdownPhase.RewindPlayback ? rc.PlaybackStep : rc.recorder.Count - 1;

            liveUids.Clear();
            for (int col = 0; col < hangers.Length; col++) hangCols[col] = false;
            PanLayout layout = rc.layout;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                PlacedItem p = layout.placed[i];
                ItemDef def = layout.DefOf(p.uid);
                if (def == null) continue;
                GameObject view = ViewOf(p.uid, def);
                liveUids.Add(p.uid);
                bool gone = debrisUids.Contains(p.uid);
                if (def.smokeRadius > 0 || def.id == Stage2Items.DryIce) SyncHaze(p, def, !gone);
                bool burned = def.IsCover && EnvView.CoverGoneNow(rc, p.uid);
                if (gone || def.IsCover && (stripped || burned))
                {
                    if (burned && view.activeSelf && !gone) BurnCover(view);
                    view.SetActive(false);      // 파편으로 바뀌었거나, 보스가 벗겼거나 타 버린 덮개
                    continue;
                }

                var leaving = escapeAge >= 0f && recorded ? Trick.Species(def) : Animal.None;
                AnimalPose flight = default;
                if (leaving != Animal.None)
                {
                    flight = new AnimalPose(leaving, rc.Table.Noise, rc.StepIndex, stageClock, escapeAge, this.view.reduceMotion);
                    if (!flight.Visible) { view.SetActive(false); continue; }
                }
                ItemFrame frame = default(ItemFrame);
                float massRatio = 1f;
                int point = recorded ? PointOf(p.uid) : -1;
                if (point >= 0)
                {
                    // Start at the last position the player saw. Physics can
                    // resume while this mesh is still clearing the table.
                    int sample = leaving == Animal.None ? step : Mathf.Clamp(rc.Table.PleaAt - 1, 0, step);
                    frame = rc.recorder.FrameAt(sample, point);
                    if ((frame.flags & ItemFrame.Hidden) != 0) { view.SetActive(false); continue; }
                    float whole = rc.recorder.FrameAt(0, point).mass;
                    if (whole > 0f) massRatio = frame.mass / whole;
                }

                Vec3f pos, size;
                float yaw;
                StagePose.Item(def, p.cell, p.rotated, out pos, out size, out yaw);
                if (point >= 0) pos.x = frame.localPos.x;
                if (p.cell.z == PlacedItem.HangLayer && p.cell.x >= 0 && p.cell.x < hangers.Length) hangCols[p.cell.x] = true;
                float cover = 1f;
                if (def.IsCover)
                {
                    float high = StagePose.CoverHeight(layout, p);
                    cover = high / StagePose.CoverRest;
                    pos.y += high - StagePose.CoverRest;
                }
                ItemMood mood = ItemMood.Of(rc, p.uid, def, massRatio, drag.Active && drag.Uid == p.uid, stageClock);
                float dropped, lift = 0f, squash = 1f;
                if (droppedAt.TryGetValue(p.uid, out dropped) && stageClock < dropped + DropSec + SettleSec) DropPose(def, stageClock - dropped, out lift, out squash);
                float high_ = size.y * mood.scale.y * squash;
                Transform t = view.transform;
                t.localScale = new Vector3(size.x * mood.scale.x, high_ * cover, size.z * mood.scale.z);
                t.localPosition = new Vector3(pos.x, pos.y + lift - (def.IsCover ? 0f : (size.y - high_) * 0.5f), pos.z);
                t.localRotation = Quaternion.Euler(0f, yaw + StagePose.FacingDeg(def, p.walkDir), 0f);
                if (leaving != Animal.None)
                {
                    t.localPosition += V(flight.Foot);
                    t.localScale = Vector3.Scale(t.localScale, new Vector3(1,flight.Height,1));
                    t.localRotation *= Quaternion.Euler(flight.Pitch,flight.Yaw,flight.Roll);
                }

                Color color = new Color(mood.color.x, mood.color.y, mood.color.z);
                // 내구도 1 경고: 외곽선이 2 Hz로 붉게 뛴다. 외곽선 셰이더를 못 쓰는 환경이면 전처럼 소품 색 전체를 물들인다
                if (!WearOutlineSupported) color = WearTint(color, p.uid);
                SyncWearOutline(view, p.uid, new Vector3(size.x, def.IsCover ? StagePose.CoverRest * cover : size.y, size.z));
                BoxTint.Set(view.GetComponent<Renderer>(), mood, color);
                view.SetActive(true);
            }
            for (int col = 0; col < hangers.Length; col++) ShowProp(hangers[col], PropModels.Hanger, hangCols[col]);
        }

        readonly bool[] hangCols = new bool[ScaleGeometry.Columns];

        /// <summary>기록에서 이 소품의 점. 보스 추, 나무판, 속 아이템은 따로 그리지 않는다. 없으면 −1.</summary>
        int PointOf(int uid)
        {
            ScaleModel model = rc.CountdownModel;
            for (int i = 0; i < model.PointCount && i < rc.recorder.ItemCount; i++)
                if (model.UidOf(i) == uid && !model.IsBossPoint(i) && !model.IsBoardPoint(i) && !model.IsCorePoint(i)) return i;
            return -1;
        }

        void BurnCover(GameObject view)
        {
            Vector3 size = view.transform.localScale;
            puffs.Play(PuffKind.Burn, view.transform.position + Vector3.down * 0.01f, new Vector3(size.x, 1f, size.z));
        }

        /// <summary>
        /// 연막 향의 연기는 향과 주변 8칸 위에 낮게 깔린다: 성화 앞에서는 없고, 폭주한 향은 1.5초에 걷힌다. 드라이아이스의 김은 제 둘레로 흘러내린다.
        /// </summary>
        void SyncHaze(PlacedItem p, ItemDef def, bool alive)
        {
            bool smokes = def.smokeRadius > 0;
            GameObject cloud;
            if (!smokeViews.TryGetValue(p.uid, out cloud))
            {
                cloud = puffs.Loop((smokes ? "Smoke " : "Fog ") + p.uid, smokes ? PuffKind.Smoke : PuffKind.Fog, panR);
                smokeViews[p.uid] = cloud;
            }
            bool shown = alive && (smokes ? p.cell.z == 0 && EnvView.SmokeShownNow(rc, p.uid) : p.cell.z >= 0);
            if (cloud.activeSelf != shown) cloud.SetActive(shown);
            if (!shown) return;
            if (!smokes)
            {
                Vec3f pos, size;
                float yaw;
                StagePose.Item(def, p.cell, p.rotated, out pos, out size, out yaw);
                cloud.transform.localPosition = new Vector3(pos.x, pos.y - size.y * 0.5f + 0.010f, pos.z);
                cloud.transform.localScale = Vector3.one * 0.028f;
                return;
            }
            const float c = ScaleGeometry.CellSize;
            int c0 = System.Math.Max(0, p.cell.x - def.smokeRadius), c1 = System.Math.Min(ScaleGeometry.Columns - 1, p.cell.x + def.smokeRadius);
            int r0 = System.Math.Max(0, p.cell.y - def.smokeRadius), r1 = System.Math.Min(ScaleGeometry.Rows - 1, p.cell.y + def.smokeRadius);
            cloud.transform.localPosition = new Vector3(ScaleGeometry.PanCenterX + ((c0 + c1) * 0.5f - 1f) * c,
                -ScaleGeometry.PanDrop + 0.040f, ((r0 + r1) * 0.5f - 1f) * c);
            cloud.transform.localScale = new Vector3((c1 - c0 + 1) * c, 1f, (r1 - r0 + 1) * c);
        }

        void DropDeadViews()
        {
            deadUids.Clear();
            foreach (KeyValuePair<int, GameObject> kv in itemViews) if (!liveUids.Contains(kv.Key)) deadUids.Add(kv.Key);
            for (int i = 0; i < deadUids.Count; i++)
            {
                Destroy(itemViews[deadUids[i]]);
                itemViews.Remove(deadUids[i]);
                wearOutlines.Remove(deadUids[i]);      // 외곽선은 그 소품의 자식이라 같이 없어진다
                droppedAt.Remove(deadUids[i]);
            }
            deadUids.Clear();
            foreach (KeyValuePair<int, GameObject> kv in smokeViews) if (!liveUids.Contains(kv.Key)) deadUids.Add(kv.Key);
            for (int i = 0; i < deadUids.Count; i++)
            {
                Destroy(smokeViews[deadUids[i]]);
                smokeViews.Remove(deadUids[i]);
            }
        }

        /// <summary>성사: 보스의 왼손이 천 밖의 금괴를 제 앞으로 가져간다. 커밋되면 금괴는 저울에서 사라진다.</summary>
        void SyncTakenBars()
        {
            float taking = BossChoreography.TakeProgress(rc);
            if (taking <= 0f || rc.Result.committed) return;
            PanLayout layout = rc.layout;
            int taken = 0;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                if (!rc.IsBarVisibleNow(layout.placed[i].uid)) continue;
                GameObject view;
                if (!itemViews.TryGetValue(layout.placed[i].uid, out view)) continue;
                Vector3 to = root.TransformPoint(V(StagePose.TakenBar(taken)));
                view.transform.position = Vector3.Lerp(view.transform.position, to, taking) + Vector3.up * BossChoreography.TakeArc(taking);
                view.transform.rotation = Quaternion.Slerp(view.transform.rotation, root.rotation, taking);
                taken++;
            }
        }

        /// <summary>날아가는 소품의 자세: 윗면을 보는 사람 쪽으로 숙이고 그 면의 둘레로 돈다.</summary>
        static Quaternion Flying(float turn) { return Quaternion.Euler(ThrowView.Lean(turn), 0f, 0f) * Quaternion.Euler(0f, turn, 0f); }

        /// <summary>도굴꾼이 던지는 소품: 예약하면 손 위치에, 착지 뒤에는 보스 접시 칸에 보인다.</summary>
        void SyncThrow()
        {
            ItemInstance it = ThrowView.Visible(rc) ? rc.bag.Find(rc.ThrowUid) : null;
            if (it == null)
            {
                if (throwView != null) throwView.SetActive(false);
                return;
            }
            if (throwView == null) throwView = look.Make("Thrown Item", panL, null, Skin.Painted);
            throwView.GetComponent<MeshFilter>().sharedMesh = MeshBank.Item(it.data);
            ItemMood mood = ItemMood.Of(rc, it.uid, it.data, 1f, false, stageClock);
            BoxTint.Set(throwView.GetComponent<Renderer>(), mood, new Color(mood.color.x, mood.color.y, mood.color.z));
            float turn;
            throwView.transform.localPosition = V(ThrowView.Position(rc, it.data, out turn));
            throwView.transform.localScale = V(ItemModels.BoxOf(it.data));
            throwView.transform.localRotation = Flying(turn);
            throwView.SetActive(true);
        }

        // ───── 붕괴와 폭발 ─────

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
                if (!debris.Spawn(view, root.TransformDirection(v), root.TransformDirection(spin)))
                    Debug.Log("[붕괴 연출] 파편 풀이 비어서 " + view.name + "은 떨어지지 않는다");
                debrisUids.Add(collapseUids[i]);
                view.SetActive(false);
            }
        }

        /// <summary>진엔딩: 기폭 순간에 빔 세 조각과 접시 위 소품을 파편으로 날리고, 빔과 접시를 숨긴다.</summary>
        void SyncEnding()
        {
            if (rc.State != DealState.TrueEnding)
            {
                if (endingBlastDone) { endingBlastDone = false; ShowScale(true); }
                return;
            }
            if (endingBlastDone || rc.Ending < EndingPhase.Blast) return;
            endingBlastDone = true;

            // 폭심: 접시 위 C4. 없으면 플레이어 접시 가운데
            Vector3 center = panR.TransformPoint(new Vector3(ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop, 0f));
            foreach (KeyValuePair<int, GameObject> kv in itemViews)
            {
                ItemInstance it = rc.bag.Find(kv.Key);
                if (it != null && it.data.id == Stage2Items.C4 && kv.Value.activeSelf) center = kv.Value.transform.position;
            }
            // 빔 세 조각: 보이는 빔을 그대로 자른 것
            for (int i = 0; i < EndingPlan.BeamPieces; i++)
            {
                Vector3 at, size;
                Mesh mesh = BeamSlice(i, out at, out size);
                Vector3 pos = beamView.TransformPoint(at);
                Vector3 v = BlastVelocity(pos, center, 1.5f);
                debris.Spawn(pos, beamView.rotation, size, mesh, look.Of(Skin.Painted), null, v, BlastSpin(v));
            }
            foreach (KeyValuePair<int, GameObject> kv in itemViews)
            {
                GameObject view = kv.Value;
                if (!view.activeSelf) continue;
                ItemInstance it = rc.bag.Find(kv.Key);
                Vector3 v = BlastVelocity(view.transform.position, center, it != null ? it.data.massKg : 0.5f);
                debris.Spawn(view, v, BlastSpin(v));
                debrisUids.Add(kv.Key);
                view.SetActive(false);
            }
            puffs.Play(PuffKind.Blast, center, Vector3.one);
            PlayFx(FxSound.StampImpact);
            PlayFx(FxSound.MetalCollapse);
            PlayFx(FxSound.Pour);
            ShowScale(false);
        }

        static Vector3 BlastSpin(Vector3 v) { return new Vector3(v.z * 4f, v.x * 2f, -v.x * 4f); }

        static Vector3 BlastVelocity(Vector3 pos, Vector3 center, float massKg)
        {
            return V(EndingPlan.BlastVelocity(new Vec3f(pos.x, pos.y, pos.z), new Vec3f(center.x, center.y, center.z), massKg));
        }

        static readonly Vec3f[] SliceAt = new Vec3f[EndingPlan.BeamPieces], SliceSize = new Vec3f[EndingPlan.BeamPieces];

        static Mesh BeamSlice(int i, out Vector3 at, out Vector3 size)
        {
            Mesh mesh = MeshBank.Get("beam slice " + i, () => BalanceParts.BeamSlice(i, EndingPlan.BeamPieces, out SliceAt[i], out SliceSize[i]));
            at = V(SliceAt[i]);
            size = V(SliceSize[i]);
            return mesh;
        }

        // ───── 금화 ─────

        /// <summary>
        /// 성사한 거래의 금화: 판정 화면에서 쏟아지고, 정비가 끝나 다음 거래가 시작될 때까지 접시에 쌓여 있다.
        /// </summary>
        void SyncGoldPlan()
        {
            DealResult r = rc.Result;
            bool show = r != null && r.countdownRan && r.outcome == DealOutcome.Success
                && (rc.State == DealState.CollapseJudge || rc.State == DealState.Maintenance || rc.State == DealState.ActSettlement);
            if (!show)
            {
                if (goldShown) HideGold();
                return;
            }
            if (!goldShown) PlanGold(unchecked((uint)seed + (uint)rc.DealNumber * 977u), r.payoutDueG, Rewards.Gems(r.grade));
            goldShown = true;
        }

        void PlanGold(uint seedNow, int payoutG, int gems)
        {
            gold.Plan(seedNow, payoutG, gems);
            goldStill = false;
            for (int i = 0; i < goldViews.Length; i++)
            {
                bool gem = i < gold.Count && gold.pieces[i].gem;
                goldViews[i].gameObject.SetActive(false);
                if (gem == goldViewIsGem[i]) continue;
                goldViewIsGem[i] = gem;
                goldViews[i].GetComponent<MeshFilter>().sharedMesh = gem ? MeshBank.Get("gem", GemMesh) : MeshBank.Get("coin", TreasureParts.Coin);
                var renderer = goldViews[i].GetComponent<MeshRenderer>();
                renderer.sharedMaterial = look.Of(gem ? Skin.Gem : Skin.Coin);
                BoxTint.Set(renderer, gem ? new Color(0.88f, 0.045f, 0.10f) : Color.white);
            }
        }

        void HideGold()
        {
            goldShown = false;
            goldStill = false;
            for (int i = 0; i < goldViews.Length; i++) if (goldViews[i].gameObject.activeSelf) goldViews[i].gameObject.SetActive(false);
        }

        void SyncGold(float theta)
        {
            if (goldShown) PoseGold(theta, rc.SinceVerdict);
        }

        void PoseGold(float theta, float t)
        {
            // 다 쌓이고 저울이 멎은 뒤에는 옮길 것이 없다
            bool settled = t > gold.EndSec + 2.2f;
            if (settled && goldStill) return;
            goldStill = settled;
            Vec3f floor = StagePlan.PanFloor(1, theta);
            Xform pan = StagePose.Pan(1, theta) * Xform.Move(ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop, 0f);
            for (int i = 0; i < goldViews.Length; i++)
            {
                Xform at = Xform.Identity;
                bool inPan = false, on = i < gold.Count && gold.At(i, t, floor, out at, out inPan);
                GameObject go = goldViews[i].gameObject;
                if (go.activeSelf != on) go.SetActive(on);
                if (on) Pose(goldViews[i], inPan ? pan * at : at);
            }
        }

        // ───── 보스 ─────

        void DressBoss(string boss)
        {
            if (!PropModels.Has(BossModels.Name(boss))) boss = HandModels.Bosses[0];        // 데이터로 넣은 새 보스: 첫 보스의 몸을 빌린다
            if (bossShown == boss) return;
            bossShown = boss;
            string name = BossModels.Name(boss);
            bossBody.GetComponent<MeshFilter>().sharedMesh = MeshBank.Get(name + "_coat", () => BossModels.Coat(boss));
            bossHead.GetComponent<MeshFilter>().sharedMesh = MeshBank.Get(name + "_head", () => BossModels.Head(boss));
            armL.GetComponent<MeshFilter>().sharedMesh = armR.GetComponent<MeshFilter>().sharedMesh = PropMesh(HandModels.ArmName(boss));
            for (int i = 0; i < handMeshes.Length; i++) handMeshes[i] = PropMesh(HandModels.Name(boss, (HandShape)i));
        }

        void PoseHand(Transform hand, Transform arm, StagePose.HandView view, bool mirrored)
        {
            Pose(hand, view.hand);
            Pose(arm, view.arm);
            if (mirrored) hand.localScale = new Vector3(-1f, 1f, 1f);         // 모델은 화면 왼쪽 손 하나뿐이다
            hand.GetComponent<MeshFilter>().sharedMesh = handMeshes[(int)view.shape];
        }

        readonly StageGlue glue = new StageGlue();      // 소개를 건너뛰거나 검사 중에 되감은 순간의 이음매

        void SyncBoss(bool sealVisible, bool ending)
        {
            DressBoss(rc.boss.id);
            Xform body = StagePose.Boss(glue.Lean(StagePose.Lean(rc)), V3.Sin(stageClock * 1.3f));
            // Lift the keeper of the debt above the beam for the opening
            // portrait. Hands stay on the counter. Sleeves follow the shoulders
            // back to the original pose as the camera approaches the table.
            if (view.atDoor || (deskEntrance > 0f && !FacingDealer))
                body.t.y += 0.104f * (view.atDoor ? 1f : V3.Step(0f, .42f, deskEntrance));
            Pose(bossBody.transform, body);
#if RIGGEDSCALE_COMON
            if (AtBoss)
                Pose(bossHead.transform, DealerGaze.Parley(rc.boss.id, ActiveMood, (float)(VoiceNow - talkOpened),
                    talkAnswered == 0 ? -1f : (float)(VoiceNow - talkAnswered), view.reduceMotion || look.CachesStills, TalkLevel));
            else
#endif
                Pose(bossHead.transform, DealerGaze.Live(rc, view.atDoor, view.reduceMotion, stageClock));
            // 진엔딩 2.0초: 악마의 양손이 테이블 밖(보스 쪽, +z)으로 물러난다
            float back = ending ? EndingPlan.RetreatDistance * EndingPlan.HandRetreat(rc.EndingTime, rc.rules.endingRetreatSec) : 0f;
            StagePose.HandView left, right;
            StagePose.Hands(rc, body, back, out left, out right);
            glue.Hands(body, ref left, ref right);
            PoseHand(handL, armL, left, false);
            PoseHand(handR, armR, right, true);
            ShowProp(stamp, PropModels.Stamp, right.stamp);
            if (right.stamp) stamp.transform.localPosition = V(right.at);
            ShowProp(seal, PropModels.SealMark, sealVisible);
            Pose(contract.transform, StagePose.Contract(glue.Contract(StagePose.ContractOut(rc))));
            SyncSnatchedCloth(left);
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
                for (int i = 0; i < weights.Length; i++) bossViews.Add(MakeWeight("Boss Weight", weights[i].massKg));
            }
            // 거래 소개 동안에는 보스의 오른손이 추를 하나씩 접시로 옮긴다. 그 뒤에는 접시 칸에 있다
            for (int i = 0; i < bossViews.Count && i < weights.Length; i++)
            {
                Vec3f at = BossChoreography.WeightPosition(rc, i);
                bossViews[i].transform.localPosition = new Vector3(at.x, StagePose.PanLocalY(at.y), at.z);
            }
        }

        GameObject MakeWeight(string name, float massKg)
        {
            GameObject weight = look.Make(name, panL, MeshBank.Get("weight", WeightMesh), Skin.Painted);
            weight.transform.localScale = Vector3.one * BossChoreography.WeightSize(massKg);       // 정품 추: 무거울수록 크다
            BoxTint.Glow(weight.GetComponent<Renderer>(), 1f);
            return weight;
        }

        // ───── 환경과 카운터 ─────

        /// <summary>환경 기믹과 카운터를 보이는 것으로 옮긴다 (2단계 명세 2.4, 2.5). 판정에는 영향이 없다.</summary>
        void SyncEnvironment(bool simulated, float theta)
        {
            RoundMods mods = rc.Mods;
            float sway = LightPlan.SwayDeg(rc);
            Pose(lampView, StagePose.LampSway(sway) * Xform.Move(StagePlan.LampAt));
            LampGlow(LightPlan.Lamp(rc, stageClock));

            // 밀수선: 천장에 매달린 등불이 파도의 위상을 보여 준다. 지하실: 알전구가 전차 구간에 떤다
            bool ship = mods.env == EnvKind.Ship, basement = mods.env == EnvKind.Basement;
            ShowProp(cabinLamp, PropModels.CabinLamp, ship);
            if (ship) Pose(cabinLamp.transform, PropPose.CabinLampAt(sway));
            ShowProp(basementBulb, PropModels.BasementBulb, basement);
            if (basement) Pose(basementBulb.transform, PropPose.BulbAt(EnvView.TramShakeNowDeg(rc)));

            bool boards = mods.boardMassKg > 0f;        // 나무판: 양쪽 접시에 깔려 있다
            ShowProp(boardL, PropModels.Board, boards);
            ShowProp(boardR, PropModels.Board, boards);

            bool hasProbe = mods.probeMassKg > 0f;
            ShowProp(probe, PropModels.Stethoscope, hasProbe);
            float held;
            if (hasProbe) probe.transform.localPosition = V(glue.Probe(StagePose.Probe(rc, theta, out held)));

            if (heatLamp.enabled != rc.HeatLampOn) heatLamp.enabled = rc.HeatLampOn;
            ShowProp(heatLampStand, PropModels.HeatLamp, rc.HeatLampOn);

            // 성화: 켜져 있으면 접시 옆에서 탄다. 천이 타는 순간부터 더 밝다
            bool fire = mods.coverBurnStep >= 0;
            if (holyFire.enabled != fire) holyFire.enabled = fire;
            ShowProp(holyFireBowl, PropModels.HolyFire, fire);
            if (fire) holyFire.intensity = simulated && EnvView.CoverBurnedNow(rc) ? 4f : 2.5f;
        }
    }
}
