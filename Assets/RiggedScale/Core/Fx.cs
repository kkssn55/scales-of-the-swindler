using System;

namespace RiggedScale.Core
{
    // 숏츠용 핵심 연출 5가지 (2단계 명세 4.1). 여기에는 "언제 얼마나"만 있다.
    // 모두 런 상태와 시각만 보는 순수 함수라서 판정에는 영향이 없고, 되감기나 일시정지에서도 따로 맞출 것이 없다.
    // 화면과 소리로 옮기는 일은 Unity 쪽 PrototypeGame.Fx가 한다.

    /// <summary>연출 1: 3초 카운트다운. 비네트 0→35%, 시야각 40°→36°, 심박 60→150 BPM, 도장 구간 시작에 0.1초 무음.</summary>
    public static class CountdownFx
    {
        public const float VignetteMax = 0.35f;
        public const float FovNarrowDeg = 4f;               // 40° → 36°
        public const float BpmStart = 60f;
        public const float BpmEnd = 150f;
        public const float RampFraction = 2.5f / 3f;        // 3초 중 2.5초에 150 BPM에 닿는다
        public const float SilenceSec = 0.1f;               // 스텝 250부터 0.1초
        public const float LowPassHz = 1000f;               // 심박 말고 다른 소리
        public const float OpenHz = 22000f;
        public const float RecoverSec = 0.3f;               // 판정 화면에서 비네트와 시야각이 풀리는 시간

        static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }

        /// <summary>조여 온 정도 (0~1). 3초 동안 스텝에 비례해 오르고, 되감기 재생에서는 거꾸로 풀리고, 판정 화면에서 0.3초에 풀린다.</summary>
        public static float Level(RunController rc)
        {
            int steps = rc.CountdownSteps;
            if (steps <= 0) return 0f;
            if (rc.State == DealState.Countdown)
            {
                if (rc.Phase == CountdownPhase.Running) return Clamp01(rc.StepIndex / (float)steps);
                if (rc.Phase == CountdownPhase.RewindPlayback)
                {
                    // 판정 화면에서 되감으면 풀려 있던 화면이 한 프레임에 다시 조여진다: 잠깐에 걸쳐 조인다
                    float ease = DealClock.RewindsVerdict(rc) ? V3.Step(0f, 0.12f, rc.StateTime) : 1f;
                    return Clamp01(rc.PlaybackStep / (float)steps) * ease;
                }
                return 0f;
            }
            if (rc.State == DealState.CollapseJudge && rc.Result != null && rc.Result.countdownRan)
                return Clamp01(rc.Result.stepsRun / (float)steps) * (1f - Clamp01(rc.StateTime / RecoverSec));
            return 0f;
        }

        public static float Vignette(float level) { return VignetteMax * Clamp01(level); }

        /// <summary>창 크기에 맞춘 시야각에서 최대 4°를 좁힌다.</summary>
        public static float FovDeg(float baseFovDeg, float level) { return baseFovDeg - FovNarrowDeg * Clamp01(level); }

        /// <summary>심박수 (BPM). 3초 기준 0초에 60, 2.5초에 150, 그 뒤로 150. 3초가 아닌 거래(시계공 1.5초)는 같은 비율로 줄인다.</summary>
        public static float Bpm(float tSec, float totalSec)
        {
            float ramp = totalSec * RampFraction;
            if (ramp <= 0f || tSec >= ramp) return BpmEnd;
            if (tSec <= 0f) return BpmStart;
            return BpmStart + (BpmEnd - BpmStart) * tSec / ramp;
        }

        /// <summary>0초부터 tSec까지 뛴 박동 수 (BPM을 시간으로 적분).</summary>
        public static float Beats(float tSec, float totalSec)
        {
            if (tSec <= 0f) return 0f;
            float ramp = totalSec * RampFraction;
            float start = BpmStart / 60f, end = BpmEnd / 60f;
            if (ramp <= 0f) return end * tSec;
            if (tSec <= ramp) return start * tSec + (end - start) * tSec * tSec / (2f * ramp);
            return start * ramp + (end - start) * ramp / 2f + end * (tSec - ramp);
        }

        /// <summary>이 스텝에서 심장이 한 번 뛰는가. 첫 박동은 스텝 0이다. 무음 구간에서는 뛰지 않는다.</summary>
        public static bool IsBeatStep(int step, int steps, int stampStartStep)
        {
            if (step < 0 || step >= steps) return false;
            if (IsSilentStep(step, stampStartStep)) return false;
            if (step == 0) return true;
            float total = steps * ScaleGeometry.Dt;
            int now = (int)Math.Floor(Beats(step * ScaleGeometry.Dt, total) + 1e-4f);
            int before = (int)Math.Floor(Beats((step - 1) * ScaleGeometry.Dt, total) + 1e-4f);
            return now > before;
        }

        /// <summary>도장 구간이 시작하는 스텝부터 0.1초 (10스텝) 동안은 모든 소리가 멎는다.</summary>
        public static bool IsSilentStep(int step, int stampStartStep)
        {
            int n = (int)Math.Round(SilenceSec / ScaleGeometry.Dt);
            return step >= stampStartStep && step < stampStartStep + n;
        }

        /// <summary>심박 말고 다른 소리에 거는 로우패스의 차단 주파수. 3초 동안만 1 kHz.</summary>
        public static float LowPassCutoffHz(RunController rc)
        {
            return rc.State == DealState.Countdown && rc.Phase == CountdownPhase.Running ? LowPassHz : OpenHz;
        }
    }

    /// <summary>
    /// 연출 2: 도장 쾅과 0.5초 붕괴. 판정 화면에 들어온 순간 0.08초 멈추고, 카메라가 0.04 m 진폭으로 0.3초 흔들리고,
    /// 이어서 0.5초 동안 0.3배속으로 소품이 무너진다. 성사여도 재생한다. 판정은 이미 끝난 뒤라 결과와 무관하다.
    /// </summary>
    public static class ImpactFx
    {
        public const float HitStopSec = 0.08f;
        public const float ShakeAmplitudeM = 0.04f;
        public const float ShakeSec = 0.3f;
        public const float SlowSec = 0.5f;
        public const float SlowScale = 0.3f;
        public const float SubBassHz = 50f;

        /// <summary>3초가 진행된 거래의 판정 화면인가. 3초 없이 끝난 거래(포기, 즉시 파기, 수량 미달)에는 충격이 없다.</summary>
        public static bool Applies(RunController rc)
        {
            return rc.State == DealState.CollapseJudge && rc.Result != null && rc.Result.countdownRan;
        }

        /// <summary>도장이 실제로 찍혔는가. 3초 도중에 무너졌으면 도장은 내려오지 않았다 (도장 소리 없이 붕괴음만 낸다).</summary>
        public static bool Stamped(RunController rc)
        {
            return Applies(rc) && rc.Result.stepsRun >= rc.CountdownSteps;
        }

        /// <summary>판정 화면에 들어온 지 t초일 때 붕괴 연출이 흐르는 속도 (0, 0.3, 1).</summary>
        public static float TimeScale(float t)
        {
            if (t < HitStopSec) return 0f;
            if (t < HitStopSec + SlowSec) return SlowScale;
            return 1f;
        }

        /// <summary>붕괴 연출 쪽에서 흐른 시간. 히트스톱 동안 0, 슬로모 동안 0.3배, 그 뒤로 제 속도.</summary>
        public static float FxTime(float t)
        {
            if (t <= HitStopSec) return 0f;
            if (t <= HitStopSec + SlowSec) return (t - HitStopSec) * SlowScale;
            return SlowSec * SlowScale + (t - HitStopSec - SlowSec);
        }

        /// <summary>셰이크 진폭 (m). 0초에 0.04, 0.3초에 0으로 선형 감쇠.</summary>
        public static float ShakeAmplitude(float t)
        {
            if (t < 0f || t >= ShakeSec) return 0f;
            return ShakeAmplitudeM * (1f - t / ShakeSec);
        }

        /// <summary>카메라를 옮길 양 (카메라의 오른쪽, 위). 시드로 위상이 정해져 같은 판은 같게 흔들린다.</summary>
        public static Vec3f ShakeOffset(float t, uint seed)
        {
            float a = ShakeAmplitude(t);
            if (a <= 0f) return new Vec3f(0f, 0f, 0f);
            var rng = new XorShift32(unchecked(seed * 747796405u + 2891336453u));
            float p1 = rng.NextFloat() * 6.2831853f, p2 = rng.NextFloat() * 6.2831853f;
            float x = (float)Math.Sin(2.0 * Math.PI * 27.0 * t + p1);
            float y = (float)Math.Cos(2.0 * Math.PI * 33.0 * t + p2);
            return new Vec3f(a * x * 0.7f, a * y * 0.7f, 0f);         // 두 축을 합쳐도 진폭을 넘지 않는다
        }
    }

    /// <summary>연출 3: 내구도 1 경고. 배치와 정비에서 소품이 2 Hz로 붉게 뛰고, 종 테두리에 폭주 소품 수만큼 붉은 점이 붙는다.</summary>
    public static class WearFx
    {
        public const float PulseHz = 2f;
        public const int MaxDots = 9;

        public static bool Active(DealState state) { return state == DealState.Placement || state == DealState.Maintenance; }

        /// <summary>이 소품에 경고를 붙이는가. 겉이나 속의 내구도가 1이고, 닳는 소품이어야 한다 (압축 금괴와 현금은 닳지 않는다).</summary>
        public static bool Warns(ItemInstance inst)
        {
            if (inst == null || inst.data == null || inst.data.noWear) return false;
            return inst.Durability == 1;
        }

        /// <summary>붉은 정도 (0~1). 2 Hz, 0에서 시작한다.</summary>
        public static float Pulse(float tSec)
        {
            return 0.5f - 0.5f * (float)Math.Cos(2.0 * Math.PI * PulseHz * tSec);
        }

        /// <summary>저울 위에 있는 폭주 소품 수. 종 테두리의 붉은 점 수이고, 0이 아니면 종을 칠 때 경고음을 한 번 낸다.</summary>
        public static int RampageOnPan(RunController rc)
        {
            int n = 0;
            PanLayout layout = rc.layout;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                ItemInstance inst = rc.bag.Find(layout.placed[i].uid);
                if (inst != null && inst.IsRampage) n++;
            }
            return n;
        }

        public static int Dots(int rampageCount) { return rampageCount > MaxDots ? MaxDots : (rampageCount < 0 ? 0 : rampageCount); }

        /// <summary>외곽선이 소품 상자 밖으로 나오는 폭 (m, 한쪽). 소품은 칸 폭 6 cm 안팎이라 4 mm면 가장자리 띠로 보인다.</summary>
        public const float OutlineMarginM = 0.004f;

        /// <summary>
        /// 외곽선 상자의 크기 배율 (소품 상자 크기 대비). 소품마다 크기가 달라도 띠의 폭은 같게, 축마다 따로 잰다.
        /// size가 0 이하인 축은 1을 돌려준다.
        /// </summary>
        public static float OutlineScale(float sizeM)
        {
            if (!(sizeM > 0f)) return 1f;
            return 1f + 2f * OutlineMarginM / sizeM;
        }

        /// <summary>외곽선의 색 (r, g, b): 어두운 붉은색에서 밝은 붉은색으로 2 Hz로 뛴다. 꺼진 순간에도 띠는 남아 어느 소품인지 보인다.</summary>
        public static Vec3f OutlineRgb(float tSec)
        {
            float k = Pulse(tSec);
            return new Vec3f(0.35f + 0.65f * k, 0.03f + 0.07f * k, 0.02f + 0.03f * k);
        }
    }

    /// <summary>연출 4: 되감기. 0.6초 동안 5배속 역재생, 색수차 0.6, 스캔라인, 채도 −40%, 끝의 0.1초에 화이트 플래시.</summary>
    public static class RewindFx
    {
        public const float Chromatic = 0.6f;
        public const float ChromaticUvPerUnit = 0.03f;      // 강도 1이면 화면 모서리에서 R과 B를 화면 폭의 1.5%씩 벌린다
        public const float SaturationDrop = 0.4f;
        public const float FlashSec = 0.1f;
        public const float ScanlineAlpha = 0.22f;
        public const int ScanlinePeriodPx = 4;              // 2픽셀 어둡게, 2픽셀 그대로

        public static bool Active(RunController rc)
        {
            return rc.State == DealState.Countdown && rc.Phase == CountdownPhase.RewindPlayback;
        }

        /// <summary>채도 배율. 되감는 동안 0.6, 아니면 1.</summary>
        public static float Saturation(RunController rc) { return Active(rc) ? 1f - SaturationDrop : 1f; }

        public static float ChromaticNow(RunController rc) { return Active(rc) ? Chromatic : 0f; }

        /// <summary>R과 B를 옆으로 미는 거리 (화면 폭의 비율). 셰이더에는 세기가 아니라 이 값을 넘긴다.</summary>
        public static float SplitUv(RunController rc) { return ChromaticNow(rc) * ChromaticUvPerUnit * 0.5f; }

        /// <summary>화이트 플래시의 불투명도. 재생의 마지막 0.1초에 올랐다가 내린다.</summary>
        public static float FlashAlpha(float tSec, float playbackSec)
        {
            float start = playbackSec - FlashSec;
            if (start < 0f) start = 0f;
            float span = playbackSec - start;
            if (span <= 0f || tSec < start || tSec > playbackSec) return 0f;
            return (float)Math.Sin(Math.PI * (tSec - start) / span);
        }

        public static float FlashAlpha(RunController rc)
        {
            return Active(rc) ? FlashAlpha(rc.StateTime, rc.RewindPlaybackSec) : 0f;
        }
    }

    /// <summary>연출 5: 보스 양손 리액션의 박자. 손 위치는 BossChoreography.Hands가 이 값으로 계산한다.</summary>
    public static class BossFx
    {
        public const int KnockCount = 3;                    // 두드림 3연타
        public const float KnockStartSec = 0.4f;
        public const float KnockEndSec = 0.8f;
        public const float SnatchSec = 0.25f;               // 천을 잡아채 물러나는 시간 (3초가 시작된 직후)
        public const int SnapSuspicion = 75;                // 의심 75% 이상이면 손가락을 튕긴다
        public const float SnapCycleSec = 1.2f;             // 1.2초마다 "탁탁"
        public const float SnapGapSec = 0.18f;
        public const float SnapDecaySec = 0.09f;
        public const float PresentReachSec = 0.3f;          // 카운터를 꺼내는 손: 0.3초에 닿고 0.8초까지 들고 있다가 1.1초에 돌아온다
        public const float PresentHoldSec = 0.8f;
        public const float PresentEndSec = 1.1f;

        /// <summary>검사 t초까지 두드린 횟수 (0~3).</summary>
        public static int KnocksBy(float t)
        {
            if (t < KnockStartSec) return 0;
            float per = (KnockEndSec - KnockStartSec) / KnockCount;
            int n = (int)Math.Floor((t - KnockStartSec) / per) + 1;
            return n > KnockCount ? KnockCount : n;
        }

        /// <summary>두드리는 손이 내려간 정도 (0~1). 한 번 두드릴 때마다 내려갔다 올라온다.</summary>
        public static float KnockDip(float t)
        {
            if (t < KnockStartSec || t >= KnockEndSec) return 0f;
            float per = (KnockEndSec - KnockStartSec) / KnockCount;
            return (float)Math.Abs(Math.Sin(Math.PI * (t - KnockStartSec) / per));
        }

        public static bool Snapping(RunController rc)
        {
            return rc.State == DealState.Placement && rc.Suspicion >= SnapSuspicion;
        }

        /// <summary>배치 t초까지 튕긴 횟수.</summary>
        public static int SnapsBy(float t)
        {
            if (t < 0f) return 0;
            int cycles = (int)Math.Floor(t / SnapCycleSec);
            float within = t - cycles * SnapCycleSec;
            return cycles * 2 + 1 + (within >= SnapGapSec ? 1 : 0);
        }

        /// <summary>튕기는 손가락이 움직인 정도 (0~1). 튕기는 순간 1이고 0.09초에 가라앉는다.</summary>
        public static float SnapPulse(float t)
        {
            if (t < 0f) return 0f;
            float within = t - (float)Math.Floor(t / SnapCycleSec) * SnapCycleSec;
            float since = within >= SnapGapSec ? within - SnapGapSec : within;
            float v = 1f - since / SnapDecaySec;
            return v < 0f ? 0f : v;
        }

        /// <summary>이번 거래 소개에서 왼손이 꺼내 보이는 카운터. 켜져 있는 Lv.2 카운터가 있을 때만.</summary>
        public static CounterKind Presenting(RunController rc)
        {
            if (rc.State != DealState.DealIntro) return CounterKind.None;
            return rc.StateTime < PresentEndSec ? rc.ActiveCounter : CounterKind.None;
        }

        /// <summary>카운터를 꺼내는 손이 나간 정도 (0~1).</summary>
        public static float PresentReach(float t)
        {
            if (t <= 0f || t >= PresentEndSec) return 0f;
            float k;
            if (t < PresentReachSec) k = t / PresentReachSec;
            else if (t < PresentHoldSec) k = 1f;
            else k = 1f - (t - PresentHoldSec) / (PresentEndSec - PresentHoldSec);
            return k * k * (3f - 2f * k);
        }

        /// <summary>카운터별로 손이 가는 자리 (저울 좌표). 백열등은 플레이어 접시 위의 등, 청진기는 접시 앞, 나무판은 보스 접시, 성화는 접시 옆의 불, 봉인은 테이블 가운데.</summary>
        public static Vec3f PresentSpot(CounterKind kind)
        {
            switch (kind)
            {
                case CounterKind.HeatLamp: return new Vec3f(0.26f, 0.16f, 0.08f);
                case CounterKind.Stethoscope: return new Vec3f(ScaleGeometry.PanCenterX, -0.05f, 0.11f);
                case CounterKind.WoodPlank: return new Vec3f(-ScaleGeometry.PanCenterX, -0.04f, 0.05f);
                case CounterKind.HolyFire: return new Vec3f(0.48f, -0.14f, 0.02f);
                case CounterKind.SealTopTwoTags: return new Vec3f(0.05f, -0.20f, 0.22f);
                default: return BossChoreography.LeftRest;
            }
        }
    }

    /// <summary>소리를 낼 시점을 프레임 사이에서 놓치지 않게 하는 도우미.</summary>
    public static class FxCue
    {
        /// <summary>이전 프레임의 시각 before와 지금 시각 now 사이에 at을 지났는가. 시각이 되돌아갔으면(상태가 바뀜) at이 now 이하일 때 지난 것으로 본다.</summary>
        public static bool Crossed(float before, float now, float at)
        {
            if (now < before) return at <= now;
            return before < at && at <= now;
        }
    }
}
