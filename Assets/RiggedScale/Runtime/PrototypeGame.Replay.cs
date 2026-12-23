using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    // 리플레이 내보내기 (2단계 명세 4.1). 가장 최근에 3초가 진행된 거래를 15초 컷으로 다시 그린다.
    // 무엇을 언제 보여 주는지는 Core의 ReplayCut이 정하고, 여기는 그 값을 장면에 옮기고 프레임을 파일로 쓴다.
    // 재생하는 동안 게임은 멈춰 있다: 런의 시간(정비 60초 포함)은 흐르지 않고, 저울 위의 실제 소품은 숨긴다.
    public sealed partial class PrototypeGame
    {
        ReplayClip replayClip;
        float replayTime;
        bool replaying, replayExporting;
        int replayStep;                 // 내보내기 전의 화질
        readonly List<GameObject> replayItemViews = new List<GameObject>();
        readonly List<GameObject> replayWeightViews = new List<GameObject>();
        AudioClip replayAudio;
        GUIStyle replayTitleStyle, replayTextStyle, replaySmallStyle;

        /// <summary>리플레이를 재생하거나 내보내는 중인가.</summary>
        public bool ReplayActive { get { return replaying; } }
        public bool ReplayExporting { get { return replayExporting; } }
        /// <summary>15초 컷에서 지금 보여 주는 시각 (초).</summary>
        public float ReplayTime { get { return replayTime; } }
        /// <summary>재생할 리플레이가 있는가: 3초가 진행된 거래가 커밋까지 끝났다.</summary>
        public bool CanReplay { get { return rc != null && rc.LastReplay.ready && !replaying; } }
        /// <summary>마지막으로 내보낸 폴더와 프레임 수.</summary>
        public string LastReplayDir { get; private set; }
        public int LastReplayFrames { get; private set; }
        /// <summary>리플레이에서 지금 보이는 소품 수 (테스트용).</summary>
        public int ReplayVisibleItems
        {
            get
            {
                int n = 0;
                for (int i = 0; i < replayItemViews.Count; i++) if (replayItemViews[i].activeSelf) n++;
                return n;
            }
        }

        /// <summary>리플레이를 화면에서 본다 (15초, Esc로 닫는다).</summary>
        public bool StartReplay()
        {
            if (!BeginReplay(false)) return false;
            // 소리 한 줄을 화면과 같이 튼다
            float[] mix = ReplayAudio.Mix(replayClip);
            if (replayAudio != null) Destroy(replayAudio);
            replayAudio = AudioClip.Create("replay-mix", mix.Length, 1, FxSynth.SampleRate, false);
            replayAudio.SetData(mix, 0);
            heartSource.mute = false;
            heartSource.PlayOneShot(replayAudio);
            return true;
        }

        public void StopReplay()
        {
            if (!replaying) return;
            replaying = false;
            if (replayExporting) { look.SetStep(replayStep); look.AutoStep = true; }
            replayExporting = false;
            for (int i = 0; i < replayItemViews.Count; i++) Destroy(replayItemViews[i]);
            replayItemViews.Clear();
            for (int i = 0; i < replayWeightViews.Count; i++) Destroy(replayWeightViews[i]);
            replayWeightViews.Clear();
            if (heartSource != null) heartSource.Stop();
            // 실제 장면을 되돌린다: 소품과 추, 카운터, 금화는 다음 SyncView가 다시 켜고 놓는다
            HideGold();
            SetDialShown(true);
            bossViewsRound = -1;
            camPlaced = false;
            FxVignette = 0f;
        }

        /// <summary>컷의 그 시각으로 옮긴다 (스크린샷과 테스트용). 재생 중이 아니면 재생을 시작한다.</summary>
        public bool SeekReplay(float t)
        {
            if (!replaying && !BeginReplay(false)) return false;
            replayTime = Mathf.Clamp(t, 0f, ReplayCut.TotalSec - 0.001f);
            SyncReplay();
            return true;
        }

        /// <summary>기본 내보내기 폴더: 저장 폴더 아래 replays/deal-번호-날짜시각.</summary>
        public string DefaultReplayDir()
        {
            int deal = rc != null ? rc.LastReplay.dealNumber : 0;
            return Path.Combine(Application.persistentDataPath, "replays", "deal-" + deal + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        }

        /// <summary>
        /// 15초 컷을 파일로 내보낸다: 30 fps 프레임 그림 450장(frame_0001.jpg…), 소리 audio.wav, 영상으로 묶는 방법을 적은 README.txt.
        /// 프레임마다 컷의 시각을 정해 놓고 한 장씩 찍으므로 컴퓨터가 느려도 결과는 같다.
        /// frameStep을 2 이상으로 주면 그만큼 건너뛰어 찍는다 (테스트용).
        /// </summary>
        public IEnumerator ExportReplay(string dir, int frameStep = 1)
        {
            if (frameStep < 1) frameStep = 1;
            if (!BeginReplay(true)) yield break;
            Directory.CreateDirectory(dir);
            int written = 0;
            // 한 장씩 찍으므로 느려도 된다: 가장 좋은 화질로. 그래픽 카드 없이 CPU로 그리는 장치에서는 450장이 너무 오래 걸려 한 단계만 올린다
            replayStep = look.Step;
            look.AutoStep = false;
            look.SetStep(NoirLook.SoftwareRenderer ? NoirLook.LowestStep - 1 : 0);
            for (int f = 0; f < ReplayCut.FrameCount; f += frameStep)
            {
                replayTime = ReplayCut.FrameTime(f);
                SyncReplay();
                yield return new WaitForEndOfFrame();
                if (!replaying) yield break;        // 도중에 닫았다
                Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(dir, ReplayExport.FrameFile(written + 1)), tex.EncodeToJPG(90));
                Destroy(tex);
                written++;
            }
            WriteReplaySound(replayClip, dir);
            File.WriteAllText(Path.Combine(dir, ReplayExport.NoteFile),
                "사기꾼의 저울 리플레이: 거래 " + replayClip.dealNumber + "\n"
                + "frame_0001.jpg부터 " + written + "장 (30 fps" + (frameStep > 1 ? ", " + frameStep + "장마다 한 장" : "") + "), audio.wav (모노 44.1 kHz, 15초)\n\n"
                + "영상으로 묶기 (ffmpeg):\n"
                + ReplayExport.FfmpegLine(frameStep) + "\n");
            LastReplayDir = dir;
            LastReplayFrames = written;
            StopReplay();
            message = "리플레이를 저장했다: " + dir + " (그림 " + written + "장과 audio.wav)";
            Debug.Log("[리플레이] " + message);
        }

        /// <summary>리플레이의 소리 15초를 audio.wav로 쓴다.</summary>
        public static void WriteReplaySound(ReplayClip clip, string dir)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, ReplayExport.SoundFile), ReplayAudio.ToWav(ReplayAudio.Mix(clip), FxSynth.SampleRate));
        }

        bool BeginReplay(bool exporting)
        {
            if (replaying || rc == null || !rc.LastReplay.ready) return false;
            replayClip = rc.LastReplay;
            replayTime = 0f;
            replaying = true;
            replayExporting = exporting;
            if (drag.Active) { drag.Cancel(); EndGhost(); }
            DropPendingCoins();
            debris.Clear();
            debrisUids.Clear();
            collapseSpawned = false;
            puffs.Clear();
            fxRewinding = false;
            heartSource.Stop();
            worldSource.Stop();
            HideLiveViews();

            for (int i = 0; i < replayClip.items.Count; i++)
            {
                ReplayItem item = replayClip.items[i];
                GameObject view = look.Make("Replay " + item.def.id, panR, MeshBank.Item(item.def), Skin.Painted);
                ItemMood mood = ItemMood.Of(rc, item.uid, item.def, 1f, false, 0f);
                mood.glow = Mathf.Min(mood.glow, 1f);
                BoxTint.Set(view.GetComponent<Renderer>(), mood, new Color(mood.color.x, mood.color.y, mood.color.z));
                view.transform.localScale = V(ItemModels.BoxOf(item.def));
                replayItemViews.Add(view);
            }
            for (int i = 0; i < replayClip.weights.Length; i++)
            {
                GameObject weight = MakeWeight("Replay Boss Weight", replayClip.weights[i].massKg);
                Vec3f at = BossChoreography.WeightCell(replayClip.weights[i]);
                weight.transform.localPosition = new Vector3(at.x, StagePose.PanLocalY(at.y), at.z);
                replayWeightViews.Add(weight);
            }
            ShowScale(true);
            HideGold();
            bool won = replayClip.outcome == DealOutcome.Success && replayClip.payoutG > 0;
            PlanGold(unchecked((uint)seed + (uint)replayClip.dealNumber * 977u), won ? replayClip.payoutG : 0, GemsFor(replayClip));
            SyncReplay();
            return true;
        }

        /// <summary>그 거래의 도장 구간에서 가장 멀리 간 각도로 센 루비 수 (실제 판정과 같은 기준).</summary>
        static int GemsFor(ReplayClip c)
        {
            float worst = 0f;
            for (int s = c.stampStartStep; s < c.steps; s++) worst = Mathf.Max(worst, Mathf.Abs(c.ThetaAt(s)));
            return GemsFor(worst);
        }

        /// <summary>실제 거래의 것을 전부 숨긴다: 소품, 보스 추, 카운터의 도구, 표시. 리플레이는 그 자리에 자기 것을 그린다.</summary>
        void HideLiveViews()
        {
            foreach (KeyValuePair<int, GameObject> kv in itemViews) kv.Value.SetActive(false);
            foreach (KeyValuePair<int, GameObject> kv in smokeViews) kv.Value.SetActive(false);
            for (int i = 0; i < bossViews.Count; i++) bossViews[i].SetActive(false);
            for (int i = 0; i < hangers.Length; i++) hangers[i].SetActive(false);
            if (throwView != null) throwView.SetActive(false);
            // 환경 기믹의 흔들림과 카운터의 도구는 리플레이에 넣지 않는다. 흔들림 표시와 무게중심 자는 실제 플레이의 것이다.
            // 바늘과 눈금판은 리플레이에서도 그대로 보인다
            foreach (GameObject go in new[] { snatchCloth, ghost, ghostCells, previewBeam.gameObject, rulerRoot.gameObject, peakMin.gameObject, peakMax.gameObject,
                seal, boardL, boardR, probe, heatLampStand, holyFireBowl, cabinLamp, basementBulb }) go.SetActive(false);
        }

        /// <summary>컷의 지금 시각을 장면에 옮긴다.</summary>
        void SyncReplay()
        {
            ReplayClip c = replayClip;
            float t = replayTime;
            bool money = t >= ReplayCut.CollapseEnd, pours = money && gold.Count > 0;

            // 카메라: 3초가 조여 오면 다가가고, 돈이 쏟아지면 접시로 내려간다
            float tension = ReplayCut.Tension(c, t);
            CameraPose pose = CameraPose.Mix(CameraPlan.Place, CameraPlan.Tense, tension);
            float close = pours ? Mathf.SmoothStep(0f, 1f, (t - ReplayCut.CollapseEnd) / 0.6f) : 0f;
            pose = CameraPose.Mix(pose, CameraPlan.Gold, close);
            AimCamera(pose, Vector3.zero, 0f);
            FxVignette = CountdownFx.Vignette(tension);
            cam.fieldOfView = CountdownFx.FovDeg(HudLayout.FovDeg(Screen.width, Screen.height), tension);
            Vec3f shake = ReplayCut.Shake(c, t);
            cam.transform.position += cam.transform.right * shake.x + cam.transform.up * shake.y;
            if (look.Supported)
            {
                LightPlan.ApplyReplay(c, t, look.rig, t);
                look.rig.Lens = CameraPlan.LensAt(pose, close);
            }
            Pose(lampView, Xform.Move(StagePlan.LampAt));
            BoxTint.Glow(lampRenderer, 1f - 0.2f * tension);

            float theta = ReplayCut.BeamDeg(c, t);
            if (pours) theta = gold.BeamDeg(theta, ReplayCut.PourTime(t));
            PoseScale(theta, 0f);
            // 눈금판은 그 거래의 허용 띠, 붕괴 각도, 흔들림 한도로 그린다
            SyncDialZones(c.toleranceDeg, c.collapseDeg, c.swingLimitDeg);
            // 붕괴 구간(6.5~9초)에는 실제 판정 화면처럼 구역을 흐리게 하고 판정이 본 마지막 각도에 흰 표시를 세운다.
            // 돈·로고 구간(9초부터)에는 눈금판과 바늘을 숨긴다: 저울을 읽는 자리가 아니고, 남겨 두면 흐린 구역과 판정 표시가 끝까지 남는다
            SetDialVerdict(ReplayCut.DialVerdict(t), c.finalDeg);
            SetDialShown(ReplayCut.DialShown(t));

            int step = ReplayCut.StepAt(c, t);
            bool collapsing = t >= ReplayCut.StampEnd;
            float tau = ReplayCut.CollapseTime(t);
            Xform fallen = StagePose.Pan(1, c.finalDeg);
            Quaternion fallenTilt = Quaternion.LookRotation(V(fallen.z), V(fallen.y));
            int debrisIndex = 0;
            for (int i = 0; i < c.items.Count && i < replayItemViews.Count; i++)
            {
                ReplayItem item = c.items[i];
                GameObject view = replayItemViews[i];
                int myDebris = item.collapses ? debrisIndex++ : -1;
                bool show = ReplayCut.Placed(c, item, t);
                Vec3f pos, size;
                float yaw;
                StagePose.Item(item.def, item.cell, item.rotated, out pos, out size, out yaw);
                if (show && step >= 0)
                {
                    // 3초 구간: 기록된 프레임으로 위치와 숨김을 덮어쓴다 (얼음, 쥐). 벗겨졌거나 탄 덮개는 보이지 않는다
                    if (step * ScaleGeometry.Dt >= item.goneAtSec - 1e-4f) show = false;
                    for (int p = 0; show && p < c.pointCount; p++)
                    {
                        if (!c.pointDrawn[p] || c.pointUid[p] != item.uid) continue;
                        ItemFrame f = c.FrameAt(step, p);
                        pos.x = f.localPos.x;
                        if ((f.flags & ItemFrame.Hidden) != 0) show = false;
                    }
                }
                // 성사: 보스가 가져간 금괴는 돈이 쏟아지는 접시에 없다
                if (money && !item.collapses) show = false;
                Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
                if (show && collapsing && item.collapses)
                {
                    // 붕괴: 마지막 각도의 자리에서 포물선으로 튀어 나가 테이블에 눕는다. 테이블 아래로 떨어지면 숨긴다
                    float turns;
                    Vec3f at = ReplayCut.DebrisAt(c, myDebris, fallen.Point(pos), size.y * 0.5f, tau, out turns);
                    if (CollapsePlan.ShouldRecycle(at.y)) show = false;
                    else
                    {
                        view.transform.position = root.TransformPoint(V(at));
                        view.transform.rotation = root.rotation * Quaternion.Slerp(fallenTilt, Quaternion.identity, turns)
                            * Quaternion.AngleAxis(360f * turns, new Vector3(0.3f, 0.2f, 1f)) * rotation;
                    }
                }
                else
                {
                    // 배치 구간: 놓이는 순간 살짝 위에서 내려앉는다
                    float since = t < ReplayCut.PlacementEnd ? t - item.placedAt / ReplayCut.PlacementRate(c) : 1f;
                    view.transform.localPosition = V(pos) + Vector3.up * (0.04f * Mathf.Clamp01(1f - since / 0.10f));
                    view.transform.localRotation = rotation;
                }
                if (view.activeSelf != show) view.SetActive(show);
            }

            DressBoss(c.bossId);
            StagePose.HandView left, right;
            Pose(bossBody.transform, StagePose.ReplayBoss(c, t, out left, out right));
            PoseHand(handL, armL, left, false);
            PoseHand(handR, armR, right, true);
            ShowProp(stamp, PropModels.Stamp, right.stamp);
            if (right.stamp) stamp.transform.localPosition = V(right.at);
            Pose(contract.transform, StagePose.Contract(StagePose.ReplayContract(t)));
            // 찍힌 자국은 성사 때만 남는다
            ShowProp(seal, PropModels.SealMark, c.stamped && c.outcome == DealOutcome.Success && t >= ReplayCut.CountdownEnd);
            PoseGold(theta, pours ? ReplayCut.PourTime(t) : -1f);
        }

        /// <summary>Update에서: 재생 중이면 시간을 흘리고 장면을 옮긴다. 내보내는 중에는 내보내기 쪽이 시각을 정한다.</summary>
        void TickReplay()
        {
            if (!replayExporting && !HoldTime) replayTime += Time.unscaledDeltaTime;
            if (replayTime >= ReplayCut.TotalSec)
            {
                StopReplay();
                return;
            }
            SyncReplay();
        }

        // ───── 리플레이 화면의 글 ─────

        void EnsureReplayStyles()
        {
            if (replayTitleStyle != null) return;
            replayTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 54, alignment = TextAnchor.MiddleCenter };
            replayTextStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
            replaySmallStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.UpperLeft };
        }

        /// <summary>리플레이 동안에는 게임의 패널 대신 이것만 그린다: 거래 이름, 판정, 돈과 빚, 로고.</summary>
        void DrawReplayOverlay(float w, float h)
        {
            EnsureReplayStyles();
            ReplayClip c = replayClip;
            float t = replayTime;
            ReplayPart part = ReplayCut.PartAt(t);
            Color before = GUI.color;

            if (part != ReplayPart.Logo)
                GUI.Label(new Rect(24f, 18f, w - 48f, 30f), "거래 " + c.dealNumber + " · " + c.bossName, replaySmallStyle);
            if (part == ReplayPart.Collapse)
                // 눈금판 오른쪽의 빈 어둠에 적는다. 전의 자리(가운데, 12%)는 눈금판과 바늘 끝에 겹쳤고,
                // 눈금판 바로 아래 가운데는 무너지며 기운 바늘 줄기가 지나간다
                GUI.Label(new Rect(w * 0.6f, h * 0.08f, w * 0.26f, 50f), OutcomeName(c.outcome), replayTextStyle);

            if (part == ReplayPart.Money)
            {
                // 9~12초: 돈이 들어오고 남은 빚이 줄어든다
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.DrawTexture(new Rect(w * 0.25f, h * 0.22f, w * 0.5f, h * 0.5f), Texture2D.whiteTexture);
                GUI.color = before;
                float y = h * 0.26f;
                GUI.Label(new Rect(0f, y, w, 50f), OutcomeName(c.outcome) + (c.payoutG > 0 ? "  +" + c.payoutG + "G" : ""), replayTextStyle);
                GUI.Label(new Rect(0f, y + 80f, w, 70f), "현금 " + ReplayCut.CashShown(c, t) + "G", replayTitleStyle);
                GUI.Label(new Rect(0f, y + 170f, w, 50f), "남은 빚 " + ReplayCut.DebtLeftShown(c, t) + "G", replayTextStyle);
                GUI.Label(new Rect(0f, y + 230f, w, 50f), "의심 " + c.suspicionBefore + "% → " + c.suspicionAfter + "%", replayTextStyle);
            }
            else if (part == ReplayPart.Logo)
            {
                // 12~15초: 로고
                float a = ReplayCut.LogoAlpha(t);
                GUI.color = new Color(0f, 0f, 0f, 0.85f * a);
                GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
                GUI.color = new Color(1f, 1f, 1f, a);
                GUI.Label(new Rect(0f, h * 0.36f, w, 80f), "사기꾼의 저울", replayTitleStyle);
                GUI.Label(new Rect(0f, h * 0.36f + 84f, w, 50f), "RIGGED SCALE", replayTextStyle);
                GUI.color = before;
            }

            if (!replayExporting)
            {
                // 화면에서 볼 때만: 닫는 방법. 내보내는 그림에는 넣지 않는다
                GUI.Label(new Rect(24f, h - 40f, w - 48f, 30f), "리플레이 " + t.ToString("0.0") + " / 15초 · Esc로 닫기", replaySmallStyle);
                Event e = Event.current;
                if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
                {
                    Defer(StopReplay);
                    e.Use();
                }
            }
            GUI.color = before;
        }

        /// <summary>판정 결과와 정비 화면에 넣는 리플레이 버튼 두 개.</summary>
        void DrawReplayButtons()
        {
            if (!CanReplay) return;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("리플레이 보기 (15초)", GUILayout.Height(26f))) Defer(() => StartReplay());
            if (GUILayout.Button("내보내기", GUILayout.Width(84f), GUILayout.Height(26f)))
                Defer(() => StartCoroutine(ExportReplay(DefaultReplayDir())));
            GUILayout.EndHorizontal();
        }
    }
}
