using System.Collections.Generic;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    // 숏츠용 핵심 연출 5가지 (2단계 명세 4.1)를 화면과 소리로 옮긴다.
    // 언제 얼마나인지는 Core의 CountdownFx, ImpactFx, WearFx, RewindFx, BossFx가 정하고, 여기는 그 값을 읽어 그리기만 한다.
    // 판정과 규칙에는 손대지 않는다. 녹음된 소리가 없는 경우 FxSynth가 파형을 만든다.
    public sealed partial class PrototypeGame
    {
        AudioSource heartSource;        // 심박과 되감기 소리: 필터를 걸지 않는다
        AudioSource worldSource;        // 그 밖의 소리: 3초 동안 1 kHz 로우패스
        AudioSource riserSource;        // 3초의 긴장: 도장 구간이 시작되는 순간 끝나게 시각을 맞춘다
        AudioSource rainSource, roomSource;     // 배경: 창밖의 비, 방의 울림
        readonly AudioSource[] tuned = new AudioSource[8];      // 높이를 바꿔 내는 소리. 재생 속도는 소스마다 하나라서 돌려 쓴다
        int tunedNext;
        AudioLowPassFilter lowPass;
        AudioClip[] fxClips;
        readonly int[] fxPlayed = new int[FxSynth.SoundCount];
        bool fxRewinding;
        float fxGoldAt, fxGlitterAt = -10f;     // 금화가 어디까지 내려앉은 것을 셌는가, 마지막으로 반짝인 시각
        Texture2D vignetteTex, scanlineTex;
        Vector3 camBasePosition;
        GameObject snatchCloth;         // 보스가 잡아챈 천

        // 소리를 낼 시점을 놓치지 않으려고 직전 프레임의 상태를 들고 있는다
        DealState fxState;
        CountdownPhase fxPhase;
        Sleight fxHand;
        Parry fxGuard;
        bool fxTell;
        int fxRound = -1;
        float fxTime = -1f;
        int fxStep;
        bool fxSeen;

        // 소리 통합: 겹쳐 나지 않게 막는 문, 올리고 내린 소품을 알아보는 지난 프레임의 배치, 삐걱과 돈 소리의 진행
        readonly SoundGate fxGate = new SoundGate();
        readonly Dictionary<int, int> fxPlaced = new Dictionary<int, int>(32);
        readonly List<int> fxGone = new List<int>(32);
        int fxCreakStep = -1;
        float fxVerdictAt = -1f;        // 판정 뒤의 소리를 어디까지 냈는가 (rc.SinceVerdict)
        int fxCoins, fxStreak;          // 이 판정에서 낸 금화 소리의 수, 화음의 높이를 정하는 기세
        int fxMaintActions, fxSwift, fxShopTick;
        bool fxLootSeen;
        // 화면(HUD)이 같이 번쩍일 때를 알려고 들고 있는 것들. 시각은 stageClock이다
        int lockLevel = -1, tickCount;
        float lockAt = -10f, tickAt = -10f, maintAt = -10f;
        SoundSettings sound = new SoundSettings();
        bool soundDirty;
        /// <summary>소리 설정을 저장하는 PlayerPrefs 키.</summary>
        public const string SoundKey = "RiggedScale.Sound";
        const string AccessibilityKey = "RiggedScale.Accessibility";

        void SaveAccessibility()
        {
            int flags = (view.reduceMotion ? 1 : 0) | (view.captions ? 2 : 0);
            SaveChanges(() => PlayerPrefs.SetInt(AccessibilityKey, flags));
        }

        /// <summary>지금 화면에 걸린 비네트의 세기 (0~0.35).</summary>
        public float FxVignette { get; private set; }
        /// <summary>지금 카메라 시야각 (도).</summary>
        public float FxFovDeg { get { return cam != null ? cam.fieldOfView : 0f; } }
        /// <summary>지금 카메라가 흔들린 거리 (m).</summary>
        public float FxShakeM { get; private set; }
        /// <summary>붕괴 연출이 흐르는 속도 (0: 히트스톱, 0.3: 슬로모, 1).</summary>
        public float FxTimeScale { get; private set; }
        /// <summary>되감기 화면 효과(색수차, 채도)를 쓸 수 있는가. 셰이더를 못 쓰는 환경이면 false.</summary>
        public bool FxPostSupported { get { return look != null && look.Supported; } }
        /// <summary>되감기 화면 효과가 지금 켜져 있는가.</summary>
        public bool FxPostOn { get { return fxRewinding && FxPostSupported; } }
        /// <summary>되감기 화면 효과가 실제로 걸린 프레임 수.</summary>
        public int FxPostFrames { get; private set; }
        /// <summary>이 소리를 지금까지 몇 번 냈는가 (테스트용).</summary>
        public int FxPlayed(FxSound sound) { return fxPlayed[(int)sound]; }
        /// <summary>소리 크기(0~1)와 음소거. 일시정지 메뉴에서 바꾸고 저장한다.</summary>
        public float SoundVolume { get { return sound.volume; } }
        public bool SoundMuted { get { return sound.muted; } }

        public void SetSound(float volume, bool muted)
        {
            sound.SetVolume(volume);
            sound.muted = muted;
            AudioListener.volume = sound.Effective;
            soundDirty = true;
            if (view.atDoor) SaveSoundIfChanged();
        }

        /// <summary>바뀐 소리 설정을 디스크에 쓴다. 슬라이더를 끄는 동안 프레임마다 쓰지 않게, 일시정지 메뉴를 닫을 때와 게임이 치워질 때 한 번 쓴다.</summary>
        void SaveSoundIfChanged()
        {
            if (!soundDirty) return;
            soundDirty = false;
            SaveChanges(() => PlayerPrefs.SetString(SoundKey, sound.ToText()));
        }

        /// <summary>새 런: 앞 런의 남은 돈 소리와 기억해 둔 배치를 버린다 (새 런의 첫 프레임에 내리는 소리가 나지 않게).</summary>
        void ResetFxSounds()
        {
            DropPendingCoins();
            fxPlaced.Clear();
            fxSeen = false;
            nextFoley = 0f;
            audioEnding = EndingPhase.None;
            if (worldSource != null) worldSource.Stop();
            SaveSoundIfChanged();       // 일시정지 메뉴에서 소리를 바꾸고 바로 새 판을 누르면 메뉴가 닫히는 길을 거치지 않는다
        }

        /// <summary>남은 돈 소리를 버린다 (리플레이를 열거나 새 런을 시작할 때: 끝난 거래의 소리가 뒤늦게 이어지지 않게).</summary>
        void DropPendingCoins()
        {
            fxCoins = SoundMix.CoinCount;
            if (rc != null && fxVerdictAt >= 0f) fxVerdictAt = 1000f;
            if (riserSource != null) riserSource.Stop();
        }

        /// <summary>
        /// 3초의 스텝 소리: fxStep부터 upTo 앞까지의 스텝에서 박동 스텝마다 심박, 빔이 허용 띠의 경계를 넘는 스텝에 삐걱,
        /// 도장 구간을 띠 안에서 버티는 0.1초마다 한 음씩 올라가는 똑 (리플레이의 소리와 같은 규칙).
        /// 3초가 끝난 프레임에 처리한 마지막 스텝들도 판정 화면의 첫 프레임에서 마저 센다.
        /// </summary>
        void SyncStepSounds(int upTo)
        {
            int steps = rc.CountdownSteps, stampStart = rc.StampStartStep;
            float tol = rc.ToleranceDeg;
            if (upTo > rc.recorder.Count) upTo = rc.recorder.Count;
            for (int s = fxStep; s < upTo; s++)
            {
                if (CountdownFx.IsBeatStep(s, steps, stampStart)) PlayFx(FxSound.Heartbeat, heart: true);
                float was = s == 0 ? 0f : rc.recorder.ThetaAt(s - 1);
                if (TiltCue.IsCreakStep(was, rc.recorder.ThetaAt(s), tol, s, fxCreakStep))
                {
                    PlayFx(FxSound.BeamCreak);
                    fxCreakStep = s;
                }
                if (StampTicks.IsTickStep(s, steps, stampStart) && Mathf.Abs(rc.recorder.ThetaAt(s)) <= tol)
                {
                    PlayFx(FxSound.Tick, true, SoundMix.TickPitch(StampTicks.Index(s, stampStart)));
                    tickCount = StampTicks.Index(s, stampStart);
                    tickAt = stageClock;
                }
            }
            if (upTo > fxStep) fxStep = upTo;
        }

        /// <summary>내구도 1 경고의 붉은 정도 (0~1). 배치와 정비에서만 뛴다.</summary>
        public float FxWearPulse { get { return rc != null && WearFx.Active(rc.State) ? WearFx.Pulse(PlayerTime.Display) : 0f; } }

        void BuildFx()
        {
            if (cam.GetComponent<AudioListener>() == null && FindFirstObjectByType<AudioListener>() == null)
                cam.gameObject.AddComponent<AudioListener>();

            int flags = fresh ? PlayerPrefs.GetInt(AccessibilityKey, 0) : 0;
            view.reduceMotion = (flags & 1) != 0;
            view.captions = (flags & 2) != 0;
            sound = SoundSettings.FromText(PlayerPrefs.GetString(SoundKey, ""));
            AudioListener.volume = sound.Effective;

            fxClips = new AudioClip[FxSynth.SoundCount];
            for (int i = 0; i < fxClips.Length; i++)
            {
                fxClips[i] = CounterAudio.Clip((FxSound)i);
                if (fxClips[i] != null) continue;
                float[] samples = FxSynth.Make((FxSound)i);
                fxClips[i] = AudioClip.Create("fx-" + (FxSound)i, samples.Length, 1, FxSynth.SampleRate, false);
                fxClips[i].SetData(samples, 0);
            }

            heartSource = Source("Fx Heartbeat");
            worldSource = Source("Fx Sounds");
            lowPass = worldSource.gameObject.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = CountdownFx.OpenHz;
            for (int i = 0; i < tuned.Length; i++) tuned[i] = Source("Fx Tuned " + i);
            riserSource = Source("Fx Riser");
            riserSource.clip = fxClips[(int)FxSound.Riser];
            riserSource.volume = SoundMix.Gain(FxSound.Riser);
            rainSource = Background("Fx Rain", FxSound.Rain);
            roomSource = Background("Fx Room", FxSound.Room);
            BeginCounterAudio();
            BuildVoices();

            // 비네트: 느와르 셰이더를 못 쓰는 장치에서만 그린다 (쓰면 RsPost가 렌즈에 입힌다). 가운데는 투명하고 모서리로 갈수록 검다
            const int n = 64;
            vignetteTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            vignetteTex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.41421356f;        // 모서리에서 1
                    float a = Mathf.Clamp01((r - 0.3f) / 0.7f);
                    px[y * n + x] = new Color(0f, 0f, 0f, a * a * (3f - 2f * a));
                }
            vignetteTex.SetPixels(px);
            vignetteTex.Apply();

            // 스캔라인: 4픽셀마다 2픽셀을 어둡게
            scanlineTex = new Texture2D(1, RewindFx.ScanlinePeriodPx, TextureFormat.RGBA32, false);
            scanlineTex.wrapMode = TextureWrapMode.Repeat;
            scanlineTex.filterMode = FilterMode.Point;
            for (int y = 0; y < RewindFx.ScanlinePeriodPx; y++)
                scanlineTex.SetPixel(0, y, new Color(0f, 0f, 0f, y < RewindFx.ScanlinePeriodPx / 2 ? 1f : 0f));
            scanlineTex.Apply();

            snatchCloth = look.Make("Snatched Cloth", root, null, Skin.Painted);
            snatchCloth.SetActive(false);
            BuildWearOutline();
        }

        AudioSource Source(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        /// <summary>끊이지 않고 도는 배경 소리.</summary>
        AudioSource Background(string name, FxSound kind)
        {
            AudioSource source = Source(name);
            source.clip = fxClips[(int)kind];
            source.volume = SoundMix.Gain(kind);
            source.loop = true;
            source.Play();
            return source;
        }

        void OnDestroy()
        {
            EndVoices();
#if RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL
            if (englishOpening != null) Destroy(englishOpening);
#endif
#if RIGGEDSCALE_COMON && UNITY_STANDALONE_WIN
            if (talkSkin != null) Destroy(talkSkin);
#endif
            // 식으로 만든 텍스처와 소리는 장면에 속하지 않으므로 직접 치운다. 빌려 쓴 카메라는 제자리로 돌린다
            if (gunSound != null) Destroy(gunSound);
            if (chainSound != null) Destroy(chainSound);
            if (vignetteTex != null) Destroy(vignetteTex);
            if (scanlineTex != null) Destroy(scanlineTex);
            if (fxClips != null)
                for (int i = 0; i < fxClips.Length; i++)
                    if (fxClips[i] != null && fxClips[i].name.StartsWith("fx-", System.StringComparison.Ordinal)) Destroy(fxClips[i]);
            if (replayAudio != null) Destroy(replayAudio);
            if (wearOutlineMaterial != null) Destroy(wearOutlineMaterial);
            if (previewMaterial != null) Destroy(previewMaterial);
            if (ghostMaterial != null) Destroy(ghostMaterial);
            if (painter != null) painter.Dispose();
            SaveSoundIfChanged();
            if (cam != null) cam.transform.position = camBasePosition;
        }

        /// <summary>
        /// 소리 하나를 낸다. 크기는 SoundMix의 표를 따르고, 같은 소리가 정해진 간격보다 촘촘하면 내지 않는다
        /// (한 프레임에 소품 둘을 놓거나 놓기와 옮기기가 겹쳐도 한 번).
        /// </summary>
        void PlayFx(FxSound kind, bool heart = false, float pitch = 1f, string take = null)
        {
            if (!fxGate.TryPlay(kind, CaptureDirector.DisplayTime)) return;
            fxPlayed[(int)kind]++;
            string heard = kind == FxSound.Heartbeat ? "심장이 뛴다" : kind == FxSound.BeamCreak ? "저울이 삐걱인다"
                : kind == FxSound.Tick ? "도장 초침 소리" : null;
            if (heard != null)
            {
                view.heard = heard;
                view.heardAt = CaptureDirector.DisplayTime;
            }
            AudioSource source = heart ? heartSource : worldSource;
            if (pitch != 1f)
            {
                source = tuned[tunedNext];
                tunedNext = (tunedNext + 1) % tuned.Length;
                if (source != null) source.pitch = pitch;
            }
            if (source == null || fxClips == null) return;
            AudioClip clip = take == null ? null : CounterAudio.Named(take);
            AudioClip active = clip != null ? clip : fxClips[(int)kind];
            source.PlayOneShot(active, SoundMix.Gain(kind));
            CaptureDirector.FilmCue(active, SoundMix.Gain(kind), pitch);
        }

        static int PlacedKey(PlacedItem p)
        {
            return (p.onBossPan ? 1 : 0) | (p.rotated ? 2 : 0) | ((p.cell.x & 15) << 2) | ((p.cell.y & 15) << 6) | (((p.cell.z + 1) & 15) << 10);
        }

        /// <summary>
        /// 저울 위 배치를 지난 프레임과 견준다. 새로 놓였거나 자리가 바뀐 소품이 있으면 올리는 소리, 없어진 소품만 있으면 내리는 소리.
        /// silent면 소리 없이 지금 배치만 기억한다 (배치 단계에 막 들어왔거나 되감아 돌아온 직후).
        /// </summary>
        void SyncPlaceSounds(bool silent)
        {
            PanLayout layout = rc.layout;
            bool placed = false;
            string take = null;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                PlacedItem p = layout.placed[i];
                int key = PlacedKey(p), had;
                if (!fxPlaced.TryGetValue(p.uid, out had) || had != key)
                {
                    placed = true;
                    ItemDef def = layout.DefOf(p.uid);
                    if (def != null) take = ItemSound(def.id);
                }
                fxPlaced[p.uid] = key;
            }
            bool removed = false;
            if (fxPlaced.Count > layout.placed.Count)
            {
                fxGone.Clear();
                foreach (KeyValuePair<int, int> kv in fxPlaced)
                    if (!layout.IsPlaced(kv.Key)) fxGone.Add(kv.Key);
                for (int i = 0; i < fxGone.Count; i++) fxPlaced.Remove(fxGone[i]);
                removed = fxGone.Count > 0;
            }
            if (silent) return;
            if (placed) PlayFx(FxSound.Place, take: take);
            else if (removed) PlayFx(FxSound.Remove);
        }

        /// <summary>프레임마다: 카메라(시야각, 셰이크), 되감기 화면 효과, 소리. SyncView 뒤에 부른다.</summary>
        void SyncFx(float dt)
        {
            // 1. 3초 카운트다운: 비네트와 시야각
            float level = CountdownFx.Level(rc);
            FxVignette = CountdownFx.Vignette(level);
            if (!view.reduceMotion) cam.fieldOfView = CountdownFx.FovDeg(cam.fieldOfView, level);
            if (view.reduceMotion && look.Supported)
            {
                look.rig.Fx.x = 0f;
                look.rig.Fx.z = 0f;
            }

            // 2. 도장 쾅: 카메라 셰이크. 붕괴의 히트스톱과 슬로모는 Update와 SyncView가 FxTimeScale로 건다.
            bool impact = ImpactFx.Applies(rc);
            FxTimeScale = impact ? ImpactFx.TimeScale(rc.StateTime) : 1f;
            Vec3f shake = impact && !view.reduceMotion ? ImpactFx.ShakeOffset(rc.StateTime, unchecked((uint)seed + (uint)rc.RoundIndex)) : new Vec3f(0f, 0f, 0f);
            cam.transform.position += cam.transform.right * shake.x + cam.transform.up * shake.y;
            FxShakeM = Mathf.Sqrt(shake.x * shake.x + shake.y * shake.y);

            // 4. 되감기: 색수차와 채도는 LightPlan이 렌즈의 값(NoirRig.Fx)에 넣고 RsPost가 그린다
            fxRewinding = RewindFx.Active(rc);
            if (FxPostOn) FxPostFrames++;

            puffs.Step(dt);
            SyncGlitter();
            SyncFxSounds();
            SyncVerdictSounds();
            SyncShopSounds();
            SyncRiser(dt > 0f);
        }

        /// <summary>3초의 긴장이 차오르는 소리. 끝이 늘 도장 구간이 시작되는 스텝에 맞고, 멈추거나 일찍 끝나면 같이 멎는다.</summary>
        void SyncRiser(bool running)
        {
            bool want = running && rc.State == DealState.Countdown && rc.Phase == CountdownPhase.Running && rc.StepIndex < rc.StampStartStep;
            if (!want)
            {
                if (riserSource.isPlaying) riserSource.Stop();
                return;
            }
            if (riserSource.isPlaying) return;
            float left = (rc.StampStartStep - rc.StepIndex) * ScaleGeometry.Dt;
            riserSource.time = Mathf.Clamp(FxSynth.RiserSec - left, 0f, FxSynth.RiserSec - 0.01f);
            riserSource.Play();
            CaptureDirector.FilmCue(riserSource.clip, riserSource.volume, 1f);
        }

        /// <summary>
        /// 판정이 난 순간부터의 소리. 성사는 되감을 수 없으니 도장이 찍히자마자 화음, 쏟아지는 금화, 한 음씩 올라가는 동전, 재주 딱지가 이어진다.
        /// 화면을 넘겨도 정비까지 이어서 난다 (rc.SinceVerdict).
        /// </summary>
        void SyncVerdictSounds()
        {
            DealResult r = rc.Result;
            bool live = r != null && r.countdownRan && (rc.State == DealState.CollapseJudge || rc.State == DealState.Maintenance || rc.State == DealState.ActSettlement);
            if (!live) { fxVerdictAt = -1f; return; }
            float was = fxVerdictAt, now = rc.SinceVerdict;
            if (was < 0f)
            {
                fxCoins = 0;
                fxStreak = r.committed ? r.streak : rc.Streak + 1;
            }
            if (now < was) return;          // 끝난 거래의 남은 소리를 버린 뒤다
            fxVerdictAt = now;
            if (r.outcome != DealOutcome.Success)
            {
                if (FxCue.Crossed(was, now, RewardShow.FailToneAt)) PlayFx(FxSound.Fail);
                return;
            }
            float key = SoundMix.StreakPitch(fxStreak);
            if (FxCue.Crossed(was, now, RewardShow.ChordAt)) PlayFx(FxSound.Win, false, key);
            if (r.grade == DealGrade.Perfect && FxCue.Crossed(was, now, RewardShow.PerfectAt)) PlayFx(FxSound.Perfect, false, key);
            if (FxCue.Crossed(was, now, RewardShow.PourAt)) PlayFx(FxSound.Pour);
            if (fxCoins < RewardShow.CoinsBy(now)) PlayFx(FxSound.Coin, false, SoundMix.CoinPitch(fxCoins++));      // 프레임이 길었어도 한 프레임에 하나만
            int feats = Rewards.Count(r.feats);
            for (int i = 0; i < feats; i++)
                if (FxCue.Crossed(was, now, RewardShow.FeatAt(i))) PlayFx(FxSound.Tick, false, SoundMix.TickPitch(1 + i % 4));
            if (r.newCombos != Combo.None && FxCue.Crossed(was, now, RewardShow.FeatAt(feats) + 0.1f)) PlayFx(FxSound.Discover);
        }

        /// <summary>정비에서 산 것, 고친 것, 고른 것마다 소리를 낸다.</summary>
        void SyncShopSounds()
        {
            bool loot = rc.LootOpen;
            if (loot && !fxLootSeen) PlayFx(FxSound.Loot);
            fxLootSeen = loot;
            if (rc.MaintActions == fxMaintActions) return;
            bool more = rc.MaintActions > fxMaintActions;
            fxMaintActions = rc.MaintActions;
            if (!more) return;
            maintAt = stageClock;
            switch (rc.LastMaintAction)
            {
                case MaintAction.Buy:
                case MaintAction.Intel:
                case MaintAction.Repair: PlayFx(FxSound.Buy); break;
                case MaintAction.Compress: PlayFx(FxSound.WeightDown); PlayFx(FxSound.Buy); break;
                case MaintAction.Stash: PlayFx(FxSound.Buy); PlayFx(FxSound.Pick); break;
                case MaintAction.Unseal: PlayFx(FxSound.Knock); PlayFx(FxSound.Gem); break;
                case MaintAction.Combine: PlayFx(FxSound.LockOn, false, SoundMix.LockPitch(LockOn.Locked)); break;
                case MaintAction.Hollow: PlayFx(FxSound.Knock, take: "drill_whir"); break;
                case MaintAction.Polish: PlayFx(FxSound.Gem, take: "polish_rub"); break;
                case MaintAction.PolishWasted:
                case MaintAction.Discard: PlayFx(FxSound.Remove); break;
                case MaintAction.Loot: PlayFx(FxSound.Pick); break;
            }
        }

        /// <summary>금화가 내려앉을 때마다 접시에서 금가루가 튄다. 촘촘하면 0.09초에 한 번만.</summary>
        void SyncGlitter()
        {
            if (!goldShown) { fxGoldAt = 0f; return; }
            bool gem;
            int landed = gold.LandedBetween(fxGoldAt, rc.SinceVerdict, out gem);
            fxGoldAt = rc.SinceVerdict;
            if (landed == 0 || stageClock - fxGlitterAt < 0.09f) return;
            fxGlitterAt = stageClock;
            if (gem) PlayFx(FxSound.Gem, false, 0.94f + 0.03f * (landed % 5));
            puffs.Play(PuffKind.Glitter, panR.TransformPoint(new Vector3(ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop + 0.018f, 0f)), Vector3.one * 0.12f, 0f, gem ? 1.5f : 1f);
        }

        // 금빛은 왼쪽 접시에만 남겨 저울 바늘과 오른쪽 배치를 가리지 않는다.
        void SyncSleight()
        {
            if (fxHand == rc.Hand) return;
            fxHand = rc.Hand;
            if (rc.PocketG == 0) { PlayFx(FxSound.Remove); return; }
            bool twice = fxHand == Sleight.Double;
            PlayFx(twice ? FxSound.Gem : FxSound.Coin);
            if (view.reduceMotion) return;
            Vector3 at = panL.TransformPoint(new Vector3(-ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop + 0.045f, 0f));
            puffs.Play(PuffKind.Glitter, at, Vector3.one * 0.08f, 0f, twice ? 1.6f : 1f);
        }

        void SyncFxSounds()
        {
            DealState state = rc.State;
            CountdownPhase phase = rc.Phase;
            float t = rc.StateTime;
            bool entered = !fxSeen || state != fxState || rc.RoundIndex != fxRound || (state == DealState.Countdown && phase != fxPhase);
            float before = entered ? -1f : fxTime;

            lowPass.cutoffFrequency = CountdownFx.LowPassCutoffHz(rc);
            bool silent = false;

            switch (state)
            {
                case DealState.DealIntro:
                    // 막이 오르고 등이 켜지는 순간, 갓에서 먼지가 떨어진다. 같은 막의 다음 거래는 카메라가 돌아오는 소리로 시작한다
                    if (rc.RoundIndex == 0)
                    {
                        if (FxCue.Crossed(before, t, 0.13f))
                        {
                            PlayFx(FxSound.LampOn);
                            puffs.Play(PuffKind.LampDust, V(StagePlan.LampAt), new Vector3(0.10f, 1f, 0.10f));
                        }
                    }
                    else if (entered) PlayFx(FxSound.Whoosh);
                    // 보스가 정품 추를 하나씩 내려놓는다. 무거울수록 낮게 울린다
                    BossWeight[] weights = rc.Round.weights;
                    for (int i = 0; i < weights.Length; i++)
                        if (FxCue.Crossed(before, t, BossChoreography.WeightLandSec(rc, i))) PlayFx(FxSound.WeightDown, false, SoundMix.WeightPitch(weights[i].massKg));
                    // 5. 카운터를 꺼내는 손이 닿는 순간 그 카운터의 효과음
                    if (rc.ActiveCounter != CounterKind.None && FxCue.Crossed(before, t, BossFx.PresentReachSec))
                        PlayFx(FxSynth.CounterSound(rc.ActiveCounter));
                    break;

                case DealState.Placement:
                    // 소품을 올리고 내리는 소리. 배치 단계에 들어온 프레임에는 이미 놓인 것(되감기로 돌아온 배치)을 기억만 한다
                    SyncPlaceSounds(entered);
                    // 소개를 건너뛰었으면 남은 추가 한꺼번에 내려앉는다
                    if (entered && fxSeen && fxState == DealState.DealIntro && fxTime < BossChoreography.WeightLandSec(rc, rc.Round.weights.Length - 1)) PlayFx(FxSound.WeightDown);
                    SyncLockOn(entered);
                    // 5. 의심 75% 이상: 손가락 튕김
                    if (BossFx.Snapping(rc))
                    {
                        int had = before < 0f ? 0 : BossFx.SnapsBy(before);
                        int now = BossFx.SnapsBy(t);
                        if (now > had) PlayFx(FxSound.Snap);
                    }
                    // 망설이는 동안의 똑딱임: 빠른 손이 끝나 갈수록 잦고 높아진다
                    int ticks = SwiftTicks.By(rc.PlacementSec);
                    if (!entered && ticks > fxSwift) PlayFx(FxSound.Tick, false, SoundMix.TickPitch(ticks - 3));
                    fxSwift = ticks;
                    break;

                case DealState.Countdown:
                    if (phase != CountdownPhase.RewindPlayback && rc.HasRaid)
                    {
                        if (entered && phase == CountdownPhase.Inspection)
                        {
                            fxGuard = Parry.Waiting;
                            fxTell = false;
                        }
                        if (rc.Returning && rc.Guard == Parry.Waiting && fxGuard == Parry.Safe)
                        {
                            fxTell = false;
                            PlayFx(FxSound.Warning);
                        }
                        if (rc.CounterNow && !fxTell) { PlayFx(FxSound.Snap); fxTell = true; }
                        if (rc.Guard != fxGuard)
                        {
                            fxGuard = rc.Guard;
                            if (rc.Defended)
                            {
                                PlayFx(rc.Guard == Parry.Counter ? FxSound.Gem : FxSound.Pick);
                                if (!view.reduceMotion && rc.Guard == Parry.Counter)
                                    puffs.Play(PuffKind.Glitter, panR.TransformPoint(new Vector3(ScaleGeometry.PanCenterX,
                                        -ScaleGeometry.PanDrop + .055f, 0f)), Vector3.one * .1f, 0f, 1.5f);
                            }
                            else if (rc.Guard == Parry.Beaten)
                            {
                                PlayFx(FxSound.Knock);
                                if (rc.LiftStep > 0) PlayFx(FxSound.ClothSwish);
                            }
                        }
                    }
                    if (phase == CountdownPhase.Inspection)
                    {
                        if (entered) PlayFx(FxSound.Bell);
                        // 3. 종을 누른 순간: 저울 위에 폭주 소품이 있으면 낮은 경고음 한 번
                        if (entered && WearFx.RampageOnPan(rc) > 0) PlayFx(FxSound.Warning);
                        // 5. 흔적 2~3: 접시를 세 번 두드린다
                        int trace = rc.TraceSumAtBell;
                        if (trace >= rc.boss.traceKnockAt && trace < rc.boss.traceUncoverAt && FxCue.Crossed(before, t, BossFx.KnockStartSec))
                            PlayFx(FxSound.Knock);
                    }
                    else if (phase == CountdownPhase.Running)
                    {
                        if (entered)
                        {
                            fxStep = 0;
                            fxCreakStep = -1;
                            if (rc.ClothStripped) PlayFx(FxSound.ClothSwish);      // 5. 천을 잡아챈다
                        }
                        // 1. 심박과 기울기 변화의 삐걱: 지난 프레임 뒤로 진행한 스텝마다
                        SyncStepSounds(rc.StepIndex);
                        if (entered) fxHand = Sleight.Waiting;
                        SyncSleight();
                        // 도장 구간이 시작하는 스텝부터 0.1초는 모든 소리가 멎는다
                        silent = rc.StepIndex > 0 && CountdownFx.IsSilentStep(rc.StepIndex - 1, rc.StampStartStep);
                    }
                    else if (entered)
                    {
                        // 4. 되감기: 테이프 스크럽음과 역재생 심박
                        heartSource.Stop();
                        worldSource.Stop();
                        PlayFx(FxSound.TapeScrub, heart: true);
                    }
                    break;

                case DealState.Maintenance:
                    // 정비 시간이 다 되어 간다: 마지막 10초는 1초마다 똑딱이고, 끝으로 갈수록 높아진다
                    int closing = rc.MaintPhase == MaintenancePhase.SearchResult ? 0 : ShopTicks.By(rc.MaintenanceTimeLeft);
                    if (!entered && closing > fxShopTick) PlayFx(FxSound.Tick, false, SoundMix.TickPitch(1 + closing / 3));
                    fxShopTick = closing;
                    break;

                case DealState.CollapseJudge:
                    // 3초가 이번 프레임에 끝났으면, 끝나기 직전에 처리한 스텝의 심박과 삐걱을 마저 낸다 (리플레이에는 그 스텝의 소리가 있다)
                    if (entered && fxSeen && fxState == DealState.Countdown && fxPhase != CountdownPhase.RewindPlayback && fxRound == rc.RoundIndex
                        && rc.Result != null && rc.Result.countdownRan)
                    {
                        if (fxPhase != CountdownPhase.Running)
                        {
                            // 검사에서 판정까지 한 프레임에 넘어왔다 (프레임이 아주 길었다): 3초의 소리를 처음부터 센다
                            fxStep = 0;
                            fxCreakStep = -1;
                            if (rc.ClothStripped) PlayFx(FxSound.ClothSwish);
                        }
                        SyncStepSounds(rc.recorder.Count);
                    }
                    if (ImpactFx.Applies(rc))
                    {
                        // 2. 도장 임팩트(50 Hz 서브 베이스)는 도장이 찍혔을 때만, 금속 붕괴음은 히트스톱이 끝나는 순간
                        if (entered && ImpactFx.Stamped(rc))
                        {
                            PlayFx(FxSound.StampImpact);
                            puffs.Play(PuffKind.StampDust, V(new Vec3f(BossChoreography.StampSpot.x, StageGeometry.TableY + 0.004f, BossChoreography.StampSpot.z)), new Vector3(0.036f, 1f, 0.036f));
                        }
                        if (FxCue.Crossed(before, t, ImpactFx.HitStopSec)) PlayFx(FxSound.MetalCollapse);
                        // 넘어간 빔이 경첩 끝에 부딪히는 순간 불티가 튄다
                        if (FxCue.Crossed(before < 0f ? -1f : ImpactFx.FxTime(before), ImpactFx.FxTime(t), CollapsePlan.BeamTiltSec * 0.88f))
                            puffs.Play(PuffKind.Sparks, beamView.TransformPoint(new Vector3(0f, -0.012f, -0.03f)), Vector3.one * 0.05f);
                    }
                    else if (entered && rc.Result != null)
                    {
                        // 3초 없이 끝난 거래(포기, 즉시 파기, 수량 미달): 무너질 것이 없으니 낮은 경고음 한 번으로 실패를 알린다
                        PlayFx(FxSound.Warning);
                    }
                    break;
            }

            if (entered && fxSeen)
            {
                if (state == DealState.ActSettlement) PlayFx(rc.Settlement != null && rc.Settlement.paid ? FxSound.Buy : FxSound.Fail);
                else if (state == DealState.RunOver) { PlayFx(FxSound.Fail); PlayFx(FxSound.CounterSeal); }
            }

            if (heartSource.mute != silent) heartSource.mute = silent;
            if (worldSource.mute != silent) worldSource.mute = silent;
            for (int i = 0; i < tuned.Length; i++) if (tuned[i].mute != silent) tuned[i].mute = silent;
            // 배경 소리는 3초 동안 물러나고, 도장 구간의 정적에서는 완전히 멎는다
            float hush = silent ? 0f : 1f - 0.75f * CountdownFx.Level(rc);
            rainSource.volume = SoundMix.Gain(FxSound.Rain) * hush * voiceDip;
            roomSource.volume = SoundMix.Gain(FxSound.Room) * hush * voiceDip;

            RoomSounds(entered, hush);
            fxSeen = true;
            fxState = state;
            fxPhase = phase;
            fxRound = rc.RoundIndex;
            fxTime = t;
        }

        /// <summary>소품을 올리거나 내릴 때마다 평형에 얼마나 가까워졌는지 본다. 가까워지면 한 단계마다 더 높은 음으로 물린다.</summary>
        void SyncLockOn(bool silent)
        {
            int level = LockOn.Level(rc.PreviewNow, rc.ToleranceDeg, rc.VisibleBars, rc.Round.requiredBars);
            if (level == lockLevel) return;
            if (!silent && level > lockLevel)
            {
                PlayFx(FxSound.LockOn, false, SoundMix.LockPitch(level));
                lockAt = stageClock;
            }
            lockLevel = level;
        }

        /// <summary>보스의 왼손이 잡아챈 천: 접시에 덮여 있던 그 천이 손에 끌려간다.</summary>
        void SyncSnatchedCloth(StagePose.HandView left)
        {
            if (snatchCloth == null) return;
            if (left.snatching && !snatchCloth.activeSelf)
            {
                ItemDef cover = null;
                for (int i = 0; i < rc.layout.placed.Count && cover == null; i++)
                {
                    ItemDef def = rc.layout.DefOf(rc.layout.placed[i].uid);
                    if (def != null && def.IsCover) cover = def;
                }
                if (cover == null) return;
                ItemMood mood = ItemMood.Of(rc, 0, cover, 1f, false, stageClock);
                snatchCloth.GetComponent<MeshFilter>().sharedMesh = MeshBank.Item(cover);
                BoxTint.Set(snatchCloth.GetComponent<Renderer>(), mood, new Color(mood.color.x, mood.color.y, mood.color.z));
                snatchCloth.transform.localScale = V(ItemModels.BoxOf(cover));
                snatchCloth.transform.localRotation = Quaternion.Euler(0f, 24f, 8f);
            }
            if (snatchCloth.activeSelf != left.snatching) snatchCloth.SetActive(left.snatching);
            if (left.snatching)
            {
                float lift = rc.LiftStep <= 0 ? 0 : V3.Step(0f, .21f, (rc.StepIndex - rc.LiftStep) * ScaleGeometry.Dt);
                snatchCloth.transform.localPosition = V(left.at) + new Vector3(0f, .045f - .075f * lift, -.045f);
                snatchCloth.transform.localRotation = Quaternion.Euler(-29f * lift, 24f + lift * 30f, 8f + lift * 18f);
            }
        }

        // 내구도 1 경고의 외곽선: 소품마다 같은 모양의 자식 하나, 색은 모두 같아서 재질 하나를 같이 쓴다
        Material wearOutlineMaterial;
        readonly Dictionary<int, GameObject> wearOutlines = new Dictionary<int, GameObject>(16);
        const string WearOutlineName = "Wear Outline";

        /// <summary>외곽선 셰이더를 쓸 수 있는가. false면 전처럼 소품 색 전체를 물들인다.</summary>
        public bool WearOutlineSupported { get; private set; }
        /// <summary>지금 켜져 있는 외곽선 수 (테스트와 스크린샷 확인용).</summary>
        public int WearOutlinesShown
        {
            get
            {
                int n = 0;
                foreach (KeyValuePair<int, GameObject> kv in wearOutlines)
                    if (kv.Value != null && kv.Value.activeInHierarchy) n++;
                return n;
            }
        }

        void BuildWearOutline()
        {
            Shader shader = Resources.Load<Shader>("Noir/RsOutline");
            WearOutlineSupported = shader != null && shader.isSupported;
            if (WearOutlineSupported) wearOutlineMaterial = new Material(shader);
            else Debug.Log("[연출] 외곽선 셰이더를 쓸 수 없어 내구도 1 경고를 소품 색으로 그린다");
        }

        /// <summary>
        /// 내구도 1 경고의 외곽선 (2단계 명세 4.1): 배치와 정비에서 겉이나 속의 내구도가 1인 소품에 붉은 띠를 두른다.
        /// view는 그 소품, size는 그 소품의 실제 크기다 (천은 늘어진 자락까지).
        /// </summary>
        void SyncWearOutline(GameObject view, int uid, Vector3 size)
        {
            if (!WearOutlineSupported) return;
            bool show = WearFx.Active(rc.State) && !Bag.IsCashUid(uid) && WearFx.Warns(rc.bag.Find(uid));
            GameObject outline;
            wearOutlines.TryGetValue(uid, out outline);
            if (outline == null)
            {
                if (!show) return;
                outline = look.Make(WearOutlineName, view.transform, view.GetComponent<MeshFilter>().sharedMesh, wearOutlineMaterial, false);
                wearOutlines[uid] = outline;
            }
            if (outline.activeSelf != show) outline.SetActive(show);
            if (!show) return;
            outline.transform.localScale = new Vector3(WearFx.OutlineScale(size.x), WearFx.OutlineScale(size.y), WearFx.OutlineScale(size.z));
            Vec3f rgb = WearFx.OutlineRgb(PlayerTime.Display);
            wearOutlineMaterial.color = new Color(rgb.x, rgb.y, rgb.z);
        }

        /// <summary>외곽선 셰이더를 못 쓰는 환경의 내구도 1 경고: 배치와 정비에서 소품 색을 2 Hz로 붉게 물들인다.</summary>
        Color WearTint(Color color, int uid)
        {
            if (!WearFx.Active(rc.State) || Bag.IsCashUid(uid)) return color;
            if (!WearFx.Warns(rc.bag.Find(uid))) return color;
            return Color.Lerp(color, new Color(1f, 0.08f, 0.05f), 0.8f * WearFx.Pulse(PlayerTime.Display));
        }

        /// <summary>화면 전체에 덮는 것: 비네트, 되감기의 스캔라인과 화이트 플래시. HUD보다 먼저 그려서 패널 아래에 깔린다.</summary>
        void DrawFxOverlay(float w, float h)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color before = GUI.color;
            var full = new Rect(0f, 0f, w, h);
            if (FxVignette > 0f && vignetteTex != null && !look.Supported)
            {
                GUI.color = new Color(1f, 1f, 1f, FxVignette);
                GUI.DrawTexture(full, vignetteTex);
            }
            if (!view.reduceMotion && RewindFx.Active(rc))
            {
                if (scanlineTex != null)
                {
                    GUI.color = new Color(1f, 1f, 1f, RewindFx.ScanlineAlpha);
                    GUI.DrawTextureWithTexCoords(full, scanlineTex, new Rect(0f, 0f, 1f, Screen.height / (float)RewindFx.ScanlinePeriodPx));
                }
                float flash = RewindFx.FlashAlpha(rc);
                if (flash > 0f)
                {
                    GUI.color = new Color(1f, 1f, 1f, flash);
                    GUI.DrawTexture(full, Texture2D.whiteTexture);
                }
            }
            GUI.color = before;
        }
    }
}
