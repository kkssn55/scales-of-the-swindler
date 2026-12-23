using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 빛의 연출. 막마다 방의 색이 다르고(NoirMood), 런 상태에 따라 등이 켜지고 떨리고 꺼진다.
    /// 런 상태와 시각만 읽는 순수 함수다. clock은 멈추지 않는 시각으로, 비와 불꽃처럼 판정과 상관없는 것에만 쓴다.
    /// </summary>
    public static class LightPlan
    {
        // ───── 막의 색 ─────

        static readonly NoirMood Pawnshop = new NoirMood();

        /// <summary>지하실: 창밖은 막혔고, 알전구 아래 푸른 녹빛이 돈다.</summary>
        static readonly NoirMood Cellar = new NoirMood
        {
            key = V3.Of(0.98f, 0.74f, 0.40f), keyPower = 5.7f, sky = V3.Of(0.014f, 0.024f, 0.024f), neon = V3.Of(0.30f, 0.95f, 0.55f), neonPower = 0.34f,
            city = V3.Of(0.10f, 0.12f, 0.06f), ambUp = V3.Of(0.020f, 0.028f, 0.024f), ambDown = V3.Of(0.010f, 0.013f, 0.011f),
            table = V3.Of(0.082f, 0.045f, 0.030f), haze = V3.Of(0.011f, 0.014f, 0.011f), hazePerM = 0.08f, beam = 0.018f,
            fill = V3.Of(0.215f, 0.180f, 0.100f), lift = V3.Of(0.0014f, 0.0028f, 0.0020f), gain = V3.Of(0.97f, 1.01f, 0.88f), saturation = 0.92f, vignette = 0.80f,
        };

        /// <summary>밀수선: 창밖은 밤바다. 푸른 물빛과 번개, 등과 함께 방이 흔들린다.</summary>
        static readonly NoirMood Ship = new NoirMood
        {
            key = V3.Of(1.00f, 0.63f, 0.30f), keyPower = 5.8f, sky = V3.Of(0.030f, 0.066f, 0.108f), neon = V3.Of(0.18f, 0.62f, 1.00f), neonPower = 0.62f,
            city = V3.Of(0.20f, 0.34f, 0.44f), ambUp = V3.Of(0.018f, 0.030f, 0.044f), ambDown = V3.Of(0.010f, 0.014f, 0.022f),
            table = V3.Of(0.094f, 0.044f, 0.044f), haze = V3.Of(0.009f, 0.015f, 0.021f), hazePerM = 0.07f, beam = 0.016f,
            fill = V3.Of(0.225f, 0.170f, 0.120f), lift = V3.Of(0.0010f, 0.0024f, 0.0040f), gain = V3.Of(0.99f, 0.985f, 0.96f), saturation = 0.98f, vignette = 0.76f,
        };

        /// <summary>광신도: 촛불과 향 연기. 창에는 자줏빛 어둠만 있다.</summary>
        static readonly NoirMood Chapel = new NoirMood
        {
            key = V3.Of(1.00f, 0.60f, 0.24f), keyPower = 6.0f, sky = V3.Of(0.042f, 0.020f, 0.058f), neon = V3.Of(0.62f, 0.20f, 1.00f), neonPower = 0.50f,
            city = V3.Of(0.62f, 0.32f, 0.10f), ambUp = V3.Of(0.034f, 0.018f, 0.030f), ambDown = V3.Of(0.018f, 0.009f, 0.013f),
            table = V3.Of(0.120f, 0.044f, 0.030f), haze = V3.Of(0.022f, 0.011f, 0.012f), hazePerM = 0.10f, beam = 0.021f,
            fill = V3.Of(0.265f, 0.160f, 0.080f), lift = V3.Of(0.0036f, 0.0012f, 0.0024f), gain = V3.Of(1.06f, 0.97f, 0.86f), saturation = 1.04f, vignette = 0.78f,
        };

        /// <summary>악마: 창밖이 불탄다. 붉은빛이 아래에서 올라온다.</summary>
        static readonly NoirMood Pit = new NoirMood
        {
            key = V3.Of(1.00f, 0.56f, 0.26f), keyPower = 5.9f, sky = V3.Of(0.150f, 0.022f, 0.010f), neon = V3.Of(1.00f, 0.05f, 0.03f), neonPower = 1.55f,
            city = V3.Of(0.92f, 0.20f, 0.04f), ambUp = V3.Of(0.050f, 0.011f, 0.009f), ambDown = V3.Of(0.034f, 0.007f, 0.005f),
            table = V3.Of(0.160f, 0.028f, 0.018f), haze = V3.Of(0.027f, 0.007f, 0.005f), hazePerM = 0.08f, beam = 0.018f,
            fill = V3.Of(0.260f, 0.130f, 0.070f), lift = V3.Of(0.0060f, 0.0010f, 0.0008f), gain = V3.Of(1.10f, 0.93f, 0.84f), saturation = 1.10f, contrast = 0.28f, vignette = 0.84f,
        };

        public static NoirMood Mood(string boss)
        {
            switch (boss)
            {
                case "appraiser": return Cellar;
                case "captain": return Ship;
                case "zealot": return Chapel;
                case "devil": return Pit;
                default: return Pawnshop;
            }
        }

        // ───── 등 ─────

        public const float StrikeSec = 0.62f;       // 막의 첫 거래: 등이 몇 번 껌뻑이다 켜진다
        public const float BlinkSec = 0.16f;        // 그 밖의 거래: 한 번 껌뻑인다 (치워진 테이블로 넘어가는 틈)

        /// <summary>막이 오를 때 등이 켜지는 세기 (0~1.1). t는 소개가 시작된 뒤의 시간.</summary>
        public static float Strike(float t)
        {
            if (t < 0.12f) return 0f;
            if (t < 0.17f) return 0.85f;
            if (t < 0.29f) return 0.04f;
            if (t < 0.33f) return 0.55f;
            if (t < 0.40f) return 0.10f;
            return V3.Mix(0.45f, 1.10f, V3.Step(0.40f, 0.52f, t)) - 0.10f * V3.Step(0.52f, 0.90f, t);
        }

        static float Blink(float t) { return V3.Mix(0.06f, 1f, V3.Step(0.05f, BlinkSec, t)); }

        /// <summary>심박 한 번의 세기 (0~1). 뛰는 순간 1이고 곧 가라앉는다.</summary>
        public static float Beat(RunController rc)
        {
            if (rc.State != DealState.Countdown || rc.Phase != CountdownPhase.Running) return 0f;
            float beats = CountdownFx.Beats(rc.StepIndex * ScaleGeometry.Dt, rc.CountdownSteps * ScaleGeometry.Dt);
            return (float)Math.Exp(-5.5f * (beats - (float)Math.Floor(beats)));
        }

        /// <summary>판정의 빛이 남아 있는 정도. 결과를 다 보고 나면 0.6초에 보통 불빛으로 돌아온다. 일찍 넘겨도 정비에서 이어서 가라앉는다.</summary>
        static float Afterglow(float sinceVerdict) { return 1f - V3.Step(3.0f, 3.6f, sinceVerdict); }

        /// <summary>판정 뒤 t초의 등: 성사하면 환해지고, 3초 끝에 틀어지면 죽었다가 반쯤 돌아오고, 3초 없이 끝나면 조금 가라앉는다.</summary>
        static float Verdict(DealOutcome outcome, bool ran, float t)
        {
            if (outcome == DealOutcome.None) return 1f;
            float v = outcome == DealOutcome.Success ? 1f + 0.30f * V3.Step(0.25f, 0.80f, t) : ran ? Fail(t) : V3.Mix(1f, 0.70f, V3.Step(0f, 0.4f, t));
            return V3.Mix(1f, v, Afterglow(t));
        }

        /// <summary>등의 세기 (1이 보통).</summary>
        public static float Lamp(RunController rc, float clock)
        {
            float t = rc.StateTime, v = 1f + 0.018f * V3.Sin(clock * 7.3f) * V3.Sin(clock * 1.9f + 1f), verdict = DealClock.Verdict(rc);
            if (verdict >= 0f) v *= Verdict(rc.Result.outcome, rc.Result.countdownRan, verdict);
            switch (rc.State)
            {
                case DealState.DealIntro:
                    v *= rc.RoundIndex == 0 ? Strike(t) : Blink(t);
                    break;
                case DealState.Countdown:
                    float tense = 1f - 0.20f * CountdownFx.Level(rc) + 0.16f * Beat(rc) * CountdownFx.Level(rc);
                    // 판정 화면에서 되감으면 꺼져 가던 등에서 이어서 돌아온다
                    if (rc.StateTime < 0.25f && DealClock.RewindsVerdict(rc)) tense = V3.Mix(Verdict(DealOutcome.Unlevel, true, rc.SinceVerdict), tense, V3.Step(0f, 0.25f, rc.StateTime));
                    v *= tense;
                    break;
                case DealState.RunOver:
                    // 껌뻑이다 꺼진다. 완전히 어둡지는 않다: 끝난 판의 저울이 보인다
                    float sick = 0.5f + 0.5f * V3.Sin(clock * 23f) * V3.Sin(clock * 5.1f);
                    v *= V3.Mix(1f, 0.16f, V3.Step(0.1f, 1.3f, t)) * V3.Mix(1f, 0.55f + 0.45f * sick, V3.Step(0f, 0.2f, t) * (1f - V3.Step(1.3f, 2.4f, t)));
                    break;
                case DealState.TrueEnding:
                    v *= rc.Ending >= EndingPhase.Blast ? 0.35f : 1f;
                    break;
            }
            // 지하실: 전차가 지나가는 동안 전압이 떨어진다
            if (rc.Mods.env == EnvKind.Basement)
            {
                float shake = Math.Abs(EnvView.TramShakeNowDeg(rc)) / EnvView.TramShakeDeg;
                v *= 1f - 0.55f * shake;
            }
            return v < 0f ? 0f : v;
        }

        /// <summary>실패: 도장이 찍히는 순간 등이 죽었다가 반쯤 돌아온다.</summary>
        static float Fail(float t)
        {
            if (t < 0.06f) return 1f;
            if (t < 0.20f) return 0.10f;
            if (t < 0.26f) return 0.65f;
            if (t < 0.36f) return 0.16f;
            return V3.Mix(0.30f, 0.62f, V3.Step(0.36f, 0.75f, t));
        }

        /// <summary>창밖의 번개 (0~1). 밀수선에서만 친다. 몇 초에 한 번, 두 번 번쩍인다.</summary>
        public static float Lightning(EnvKind env, float clock)
        {
            if (env != EnvKind.Ship) return 0f;
            const float every = 6.5f;
            int n = (int)Math.Floor(clock / every);
            var rng = new XorShift32(unchecked((uint)(n + 11) * 2654435761u));
            rng.NextUInt();
            float t = clock - n * every - 1f - rng.NextFloat() * 4f;
            if (t < 0f || t > 0.9f) return 0f;
            return Math.Max((float)Math.Exp(-t * 16f), t > 0.13f ? 0.7f * (float)Math.Exp(-(t - 0.13f) * 7f) : 0f);
        }

        // ───── 한 프레임 ─────

        /// <summary>등이 배와 함께 기운 정도 (도). 밀수선이 아니면 0.</summary>
        public static float SwayDeg(RunController rc) { return -EnvView.FloorTiltDeg(rc); }

        /// <summary>
        /// 지금의 빛을 rig에 채운다. 카메라의 초점은 부르는 쪽이 CameraPlan.Lens로 채운다.
        /// </summary>
        public static void Apply(RunController rc, NoirRig rig, float clock)
        {
            NoirMood m = Mood(rc.boss.id);
            rig.Set(m, clock);
            float lamp = Lamp(rc, clock), rest = 0.30f + 0.70f * Math.Min(1.15f, lamp);
            Scale(ref rig.KeyColor, lamp);
            Scale(ref rig.Table, lamp);
            Scale(ref rig.Fill, rest);
            rig.Beam.x *= Math.Min(1f, lamp);

            Xform sway = StagePose.LampSway(SwayDeg(rc));
            Vec3f bulb = sway.Point(StagePlan.BulbAt), down = sway.Dir(V3.Of(0f, -1f, 0f));
            rig.KeyPos = new Vec4f(bulb, rig.KeyPos.w);
            rig.KeyDir = new Vec4f(down, rig.KeyDir.w);

            // 보스: 불빛 쪽으로 숙일수록 얼굴이 드러난다
            BossModels.Light(rig, rc.boss.id, V3.Mix(0.75f, 1.25f, StagePose.Lean(rc)) * (0.45f + 0.55f * Math.Min(1f, lamp)));
            Accent(rc, rig, clock, lamp);

            float flash = Lightning(rc.Mods.env, clock);
            rig.City.w = flash;
            if (flash > 0f) rig.PtCol[2] = new Vec4f(V3.Add(new Vec3f(rig.PtCol[2].x, rig.PtCol[2].y, rig.PtCol[2].z), V3.Mul(V3.Of(0.50f, 0.66f, 0.95f), flash)), 0f);

            // 렌즈와 필름
            float level = CountdownFx.Level(rc);
            rig.Fx.x = RewindFx.ChromaticNow(rc);
            rig.Fx.y = RewindFx.Saturation(rc);
            rig.Fx.w = Math.Min(1f, 0.60f * level + 0.25f * level * Beat(rc) + (rc.Suspicion >= BossFx.SnapSuspicion ? 0.22f : 0f));
            float t = DealClock.Verdict(rc);
            if (t >= 0f && rc.Result.countdownRan)
            {
                float after = Afterglow(t);
                bool won = rc.Result.outcome == DealOutcome.Success;
                rig.Fx.z = (won ? 0.42f : 0.22f) * (float)Math.Exp(-t / 0.045f);
                rig.Flash = won ? new Vec4f(1f, 0.90f, 0.66f, 1f) : new Vec4f(1f, 0.30f, 0.20f, 1f);
                if (won) { rig.Grade.x *= 1f + 0.06f * V3.Step(0.3f, 0.9f, t) * after; rig.Beam.x *= 1f - 0.55f * V3.Step(0.3f, 0.9f, t) * after; }
                else rig.Fx.w = Math.Max(rig.Fx.w, (0.75f * (1f - V3.Step(0.5f, 1.6f, t)) + 0.15f) * after);
            }
        }

        /// <summary>리플레이의 빛: 환경 기믹과 카운터는 빼고, 그 거래의 방과 3초의 긴장, 도장의 섬광만 옮긴다.</summary>
        public static void ApplyReplay(ReplayClip c, float t, NoirRig rig, float clock)
        {
            rig.Set(Mood(c.bossId), clock);
            float level = ReplayCut.Tension(c, t), lamp = 1f - 0.20f * level;
            bool won = c.outcome == DealOutcome.Success, money = t >= ReplayCut.CollapseEnd;
            if (won && money) lamp = 1f + 0.30f * V3.Step(ReplayCut.CollapseEnd, ReplayCut.CollapseEnd + 0.5f, t);
            else if (!won && t >= ReplayCut.CountdownEnd) lamp = 0.62f;
            Scale(ref rig.KeyColor, lamp);
            Scale(ref rig.Table, lamp);
            Scale(ref rig.Fill, 0.30f + 0.70f * Math.Min(1.15f, lamp));
            rig.Beam.x *= Math.Min(1f, lamp) * (won && money ? 0.45f : 1f);
            BossModels.Light(rig, c.bossId, V3.Mix(0.85f, 1.25f, level));
            rig.Fx.w = 0.60f * level;
            if (!c.stamped || t < ReplayCut.CountdownEnd) return;
            rig.Fx.z = (won ? 0.42f : 0.22f) * (float)Math.Exp(-(t - ReplayCut.CountdownEnd) / 0.045f);
            rig.Flash = won ? new Vec4f(1f, 0.90f, 0.66f, 1f) : new Vec4f(1f, 0.30f, 0.20f, 1f);
        }

        /// <summary>막마다 하나씩 있는 다섯째 빛: 백열등, 알전구, 선실 등불, 성화, 바닥에서 올라오는 불빛.</summary>
        static void Accent(RunController rc, NoirRig rig, float clock, float lamp)
        {
            float flame = 0.86f + 0.09f * V3.Sin(clock * 11.3f) + 0.05f * V3.Sin(clock * 27.1f + 2f);
            if (rc.HeatLampOn) rig.Point(5, PropPose.HeatLampGlow, V3.Mul(V3.Of(1.00f, 0.42f, 0.14f), 0.85f), 0.95f);
            else if (rc.Mods.coverBurnStep >= 0)
            {
                bool eating = EnvView.CoverBurnedNow(rc);
                rig.Point(5, PropPose.HolyFireGlow, V3.Mul(V3.Of(1.00f, 0.40f, 0.10f), (eating ? 1.6f : 0.95f) * flame), 1.05f);
            }
            else if (rc.Mods.env == EnvKind.Ship)
                rig.Point(5, PropPose.CabinGlow(SwayDeg(rc)), V3.Mul(V3.Of(1.00f, 0.55f, 0.20f), 0.42f * flame), 1.1f);
            else if (rc.Mods.env == EnvKind.Basement)
                rig.Point(5, PropPose.BulbGlow(EnvView.TramShakeNowDeg(rc)), V3.Mul(V3.Of(0.85f, 0.95f, 0.55f), 0.34f * lamp), 1.1f);
            else if (rc.boss.id == "devil")
                rig.Point(5, V3.Of(0f, StageGeometry.TableY + 0.02f, 0.62f), V3.Mul(V3.Of(1.00f, 0.11f, 0.03f), 0.60f * flame), 1.2f);
        }

        static void Scale(ref Vec4f v, float k) { v.x *= k; v.y *= k; v.z *= k; }
    }

    /// <summary>방에 놓이는 소품의 자리. 무엇이 보이는지는 거래의 보정값(RoundMods)이 정한다.</summary>
    public static class PropPose
    {
        // 백열등은 플레이어 접시의 오른쪽 뒤에 서서 접시를 내려다보고, 성화는 접시의 오른쪽 앞에서 탄다
        public static readonly Vec3f HeatLamp = new Vec3f(0.55f, StageGeometry.TableY, 0.20f);
        public const float HeatLampYawDeg = 0f;
        public static readonly Vec3f HeatLampGlow = new Vec3f(0.45f, -0.10f, 0.12f);
        public static readonly Vec3f HolyFire = new Vec3f(0.56f, StageGeometry.TableY, -0.06f);
        public static readonly Vec3f HolyFireGlow = new Vec3f(0.55f, StageGeometry.TableY + 0.15f, -0.07f);
        /// <summary>불꽃이 피어나는 자리: 화로의 숯 바로 위.</summary>
        public static readonly Vec3f HolyFireFlame = new Vec3f(HolyFire.x, StageGeometry.TableY + 0.052f, HolyFire.z);

        // 매달린 것: 천장의 한 점에서 줄로 내려온다. 배치 화면의 위쪽 가장자리 안에 들어야 흔들림을 읽을 수 있다
        public static readonly Vec3f CabinHook = new Vec3f(-0.66f, 0.98f, 0.42f);
        public const float CabinCord = 0.66f;           // 등불의 고리까지
        static readonly Vec3f CabinFlame = new Vec3f(0f, -0.095f, 0f);
        public static readonly Vec3f BulbHook = new Vec3f(0.60f, 0.86f, 0.42f);
        public const float BulbCord = 0.60f;            // 모델에 달린 줄의 길이 (PropModels.MakeBasementBulb)
        static readonly Vec3f BulbGlass = new Vec3f(0f, -0.035f, 0f);

        /// <summary>선실 등불: 바닥이 기울어도 곧게 매달려 있어서, 화면에서는 방이 기운 만큼 등이 흔들려 보인다.</summary>
        public static Xform CabinLampAt(float swayDeg) { return Xform.Move(CabinHook) * Xform.RotZ(swayDeg) * Xform.Move(0f, -CabinCord, 0f); }
        public static Vec3f CabinGlow(float swayDeg) { return CabinLampAt(swayDeg).Point(CabinFlame); }
        public static Xform BulbAt(float shakeDeg) { return Xform.Move(BulbHook) * Xform.RotZ(shakeDeg * 7f) * Xform.Move(0f, -BulbCord, 0f); }
        public static Vec3f BulbGlow(float shakeDeg) { return BulbAt(shakeDeg).Point(BulbGlass); }

        /// <summary>청진기: 접시 위에 떠 있다가 1.0~2.0초 동안 B열을 누른다 (접시 좌표).</summary>
        public static Vec3f Probe(bool pressing) { return new Vec3f(ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop + (pressing ? 0.05f : 0.11f), 0.085f); }

        /// <summary>무게중심 자: 테이블 위, 저울 바로 앞에 빔과 나란히 놓인다.</summary>
        public const float RulerZ = -0.165f;
    }
}
