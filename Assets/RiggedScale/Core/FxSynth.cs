using System;

namespace RiggedScale.Core
{
    /// <summary>연출에 쓰는 소리의 이름 (2단계 명세 4.1의 '소리' 열).</summary>
    public enum FxSound
    {
        Heartbeat,          // 심박 한 번 (쿵-쿵)
        StampImpact,        // 도장 임팩트 + 50 Hz 서브 베이스
        MetalCollapse,      // 금속 붕괴음
        Warning,            // 내구도 1 경고: 종을 누를 때 낮은 경고음 1회
        TapeScrub,          // 되감기: 테이프 스크럽음 + 역재생 심박
        Knock,              // 두드림 3연타
        ClothSwish,         // 천 스치는 소리
        Snap,               // 손가락 튕김
        CounterHeatLamp,    // 카운터별 효과음
        CounterStethoscope,
        CounterWoodPlank,
        CounterHolyFire,
        CounterSeal,
        // 아래 셋은 명세 4.1의 '소리' 열에 없다. 소품을 올리고 내릴 때와 기울기가 바뀔 때의 소리를 요청받아 넣은 임시 소리다.
        Place,              // 소품을 접시에 올린다: 낮은 툭
        Remove,             // 소품을 접시에서 내린다: 짧고 가벼운 틱
        BeamCreak,          // 빔이 허용 띠의 경계를 넘는다: 짧게 삐걱
        // 보상과 무대의 소리 (FxSynth.Rewards.cs)
        Bell,               // 종을 친다: 카운터의 탁상 종
        WeightDown,         // 보스가 정품 추를 접시에 내려놓는다
        Tick,               // 도장 구간을 버티는 0.1초마다 한 음씩 올라가는 똑
        Win,                // 성사: 비브라폰의 밝은 화음
        Perfect,            // 완벽한 사기: 그 위로 뛰어오르는 음
        Fail,               // 실패: 내려앉는 두 화음
        Coin,               // 돈이 오르는 동안의 금화 한 닢
        Gem,                // 루비 한 알
        Pour,               // 금화가 쏟아진다
        Buy,                // 정비에서 돈을 냈다
        LockOn,             // 무게가 맞아 간다: 가까울수록 높은 음
        Loot,               // 전리품 세 장이 펼쳐진다
        Pick,               // 전리품을 집었다
        Discover,           // 새 수법을 찾았다
        LampOn,             // 막이 오르고 등이 켜진다
        Whoosh,             // 카메라가 자리를 옮긴다
        Riser,              // 3초의 긴장: 도장 구간이 시작되는 순간 끊긴다
        Rain,               // 창밖의 비 (이어 붙는 6초)
        Room,               // 방의 낮은 울림과 시계 (이어 붙는 8초)
        IceCrack, Lens, CoreTap, ThinWall, Pin, Drip, Wedge
    }

    /// <summary>
    /// 소리 에셋 없이 파형을 식으로 만든다. 모노, 44.1 kHz, 값은 −1~1.
    /// 같은 이름은 언제나 같은 파형이다 (잡음도 고정 시드). 임시 소리이고, 정식 사운드가 들어오면 바꿔 끼운다.
    /// </summary>
    public static partial class FxSynth
    {
        public const int SampleRate = 44100;
        public const int SoundCount = (int)FxSound.Wedge + 1;
        public const float HeartbeatOvertone = 0.8f;    // 심박 2배음의 크기 (밑음 1에 대해). 3, 4, 5배음은 1/2, 1/3, 1/4
        public const float EdgeFadeSec = 0.005f;        // 잘린 끝이 딸깍거리지 않게 줄이는 길이
        const double Tau = 2.0 * Math.PI;

        public static float[] Make(FxSound sound)
        {
            switch (sound)
            {
                case FxSound.Heartbeat: return Heartbeat();
                case FxSound.StampImpact: return StampImpact();
                case FxSound.MetalCollapse: return MetalCollapse();
                case FxSound.Warning: return Warning();
                case FxSound.TapeScrub: return TapeScrub();
                case FxSound.Knock: return Knock();
                case FxSound.ClothSwish: return ClothSwish();
                case FxSound.Snap: return Snap();
                case FxSound.CounterHeatLamp: return CounterHeatLamp();
                case FxSound.CounterStethoscope: return CounterStethoscope();
                case FxSound.CounterWoodPlank: return CounterWoodPlank();
                case FxSound.CounterHolyFire: return CounterHolyFire();
                case FxSound.Place: return Place();
                case FxSound.Remove: return Remove();
                case FxSound.BeamCreak: return BeamCreak();
                case FxSound.CounterSeal: return CounterSeal();
                case FxSound.IceCrack:
                case FxSound.Lens:
                case FxSound.CoreTap:
                case FxSound.ThinWall:
                case FxSound.Pin:
                case FxSound.Drip:
                case FxSound.Wedge: return MaterialFoley(sound);
                default: return MakeReward(sound);
            }
        }

        /// <summary>카운터에 맞는 효과음.</summary>
        public static FxSound CounterSound(CounterKind kind)
        {
            switch (kind)
            {
                case CounterKind.HeatLamp: return FxSound.CounterHeatLamp;
                case CounterKind.Stethoscope: return FxSound.CounterStethoscope;
                case CounterKind.WoodPlank: return FxSound.CounterWoodPlank;
                case CounterKind.HolyFire: return FxSound.CounterHolyFire;
                default: return FxSound.CounterSeal;
            }
        }

        // ───── 부품 ─────

        static float[] Buf(float sec) { return new float[(int)(sec * SampleRate)]; }

        /// <summary>감쇠하는 사인파를 더한다. decaySec는 진폭이 1/e로 줄어드는 시간.</summary>
        static void Tone(float[] b, float hz, float startSec, float lenSec, float amp, float decaySec, float hzEnd = 0f)
        {
            int s0 = (int)(startSec * SampleRate), n = (int)(lenSec * SampleRate);
            double phase = 0.0;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                double t = i / (double)SampleRate;
                double f = hzEnd > 0f ? hz + (hzEnd - hz) * i / n : hz;
                phase += Tau * f / SampleRate;
                double env = Math.Exp(-t / decaySec);
                double attack = Math.Min(1.0, i / (0.002 * SampleRate));     // 2 ms 어택: 딸깍거리는 시작을 막는다
                b[s0 + i] += (float)(amp * env * attack * Math.Sin(phase));
            }
        }

        /// <summary>감쇠하는 잡음을 더한다. cutoffHz로 한 번 걸러 색을 정한다 (0이면 거르지 않는다).</summary>
        static void Noise(float[] b, uint seed, float startSec, float lenSec, float amp, float decaySec, float cutoffHz)
        {
            var rng = new XorShift32(seed);
            int s0 = (int)(startSec * SampleRate), n = (int)(lenSec * SampleRate);
            double a = cutoffHz > 0f ? 1.0 - Math.Exp(-Tau * cutoffHz / SampleRate) : 1.0;
            double y = 0.0;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                double t = i / (double)SampleRate;
                double x = rng.NextFloat() * 2.0 - 1.0;
                y += a * (x - y);
                double tail = Math.Min(1.0, (n - i) / (0.005 * SampleRate));  // 끝 5 ms는 줄여서 끊는다
                b[s0 + i] += (float)(amp * Math.Exp(-t / decaySec) * tail * y);
            }
        }

        /// <summary>처음과 끝의 sec 동안 0에서 올라오고 0으로 내려가게 한다.</summary>
        static float[] FadeEdges(float[] b, float sec)
        {
            int n = Math.Min((int)(sec * SampleRate), b.Length / 2);
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                b[i] *= k;
                b[b.Length - 1 - i] *= k;
            }
            return b;
        }

        /// <summary>
        /// fromHz 이상 toHz 미만의 성분이 20 Hz~4 kHz 전체에서 차지하는 에너지 비율 (0~1). 5 Hz 간격으로 훑는다.
        /// 작은 스피커에서 들리는 몫이 얼마인지 테스트로 남기려고 둔다.
        /// </summary>
        public static float BandShare(float[] b, float fromHz, float toHz)
        {
            double all = 0.0, band = 0.0;
            for (float hz = 20f; hz < 4000f; hz += 5f)
            {
                double m = Magnitude(b, hz);
                all += m * m;
                if (hz >= fromHz && hz < toHz) band += m * m;
            }
            return all > 0.0 ? (float)(band / all) : 0f;
        }

        /// <summary>가장 큰 값이 peak가 되게 맞춘다.</summary>
        static float[] Normalize(float[] b, float peak)
        {
            float max = Peak(b);
            if (max <= 0f) return b;
            float k = peak / max;
            for (int i = 0; i < b.Length; i++) b[i] *= k;
            return b;
        }

        public static float Peak(float[] b)
        {
            float max = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float v = Math.Abs(b[i]);
                if (v > max) max = v;
            }
            return max;
        }

        /// <summary>거꾸로 뒤집은 사본.</summary>
        public static float[] Reverse(float[] b)
        {
            var r = new float[b.Length];
            for (int i = 0; i < b.Length; i++) r[i] = b[b.Length - 1 - i];
            return r;
        }

        /// <summary>1차 로우패스를 건 사본. 게임에서는 엔진의 필터를 쓰고, 이것은 1 kHz 기준을 테스트로 남기려고 둔다.</summary>
        public static float[] LowPass(float[] b, float cutoffHz)
        {
            var r = new float[b.Length];
            double a = 1.0 - Math.Exp(-Tau * cutoffHz / SampleRate);
            double y = 0.0;
            for (int i = 0; i < b.Length; i++)
            {
                y += a * (b[i] - y);
                r[i] = (float)y;
            }
            return r;
        }

        /// <summary>주파수 hz 성분의 크기 (Goertzel). 길이로 나눈 값이라 길이가 다른 소리끼리도 비교할 수 있다.</summary>
        public static float Magnitude(float[] b, float hz)
        {
            if (b.Length == 0) return 0f;
            double w = Tau * hz / SampleRate, c = 2.0 * Math.Cos(w);
            double s1 = 0.0, s2 = 0.0;
            for (int i = 0; i < b.Length; i++)
            {
                double s0 = b[i] + c * s1 - s2;
                s2 = s1;
                s1 = s0;
            }
            double power = s1 * s1 + s2 * s2 - c * s1 * s2;
            return (float)(Math.Sqrt(Math.Max(0.0, power)) / b.Length);
        }

        // ───── 소리 ─────

        /// <summary>심박 한 번: 낮은 "쿵"(58 Hz)과 0.13초 뒤의 조금 높은 "쿵"(72 Hz).</summary>
        static float[] Heartbeat()
        {
            float[] b = Buf(0.32f);
            Tone(b, 58f, 0f, 0.16f, 1f, 0.045f, 44f);
            Tone(b, 72f, 0.13f, 0.16f, 0.7f, 0.035f, 52f);
            // 작은 스피커(휴대폰, 노트북)는 100 Hz 아래를 거의 내지 못한다. 같은 박자에 배음을 얹어 거기서도 들리게 한다.
            // 밑음보다 작게 얹어서 큰 스피커에서는 여전히 낮은 쿵 소리다.
            for (int k = 2; k <= 5; k++)
            {
                float amp = HeartbeatOvertone / (k - 1);
                Tone(b, 58f * k, 0f, 0.16f, amp, 0.03f, 44f * k);
                Tone(b, 72f * k, 0.13f, 0.16f, 0.7f * amp, 0.025f, 52f * k);
            }
            return Normalize(b, 0.9f);
        }

        /// <summary>도장: 30 ms 타격 잡음 위에 50 Hz 서브 베이스가 0.6초 울린다.</summary>
        static float[] StampImpact()
        {
            float[] b = Buf(0.7f);
            Tone(b, ImpactFx.SubBassHz, 0f, 0.7f, 1f, 0.22f);
            Tone(b, 140f, 0f, 0.12f, 0.45f, 0.03f, 80f);
            Noise(b, 0xA53Cu, 0f, 0.03f, 0.5f, 0.008f, 3500f);
            return Normalize(b, 0.95f);
        }

        /// <summary>금속 붕괴: 맞지 않는 배음 다섯 개가 서로 다르게 울리고, 잘그락거리는 조각 소리가 섞인다.</summary>
        static float[] MetalCollapse()
        {
            float[] b = Buf(1.1f);
            float[] hz = { 523f, 811f, 1243f, 1877f, 2731f };
            var rng = new XorShift32(0x51EDu);
            for (int hit = 0; hit < 7; hit++)
            {
                float at = hit == 0 ? 0f : 0.05f + 0.6f * rng.NextFloat();
                float gain = hit == 0 ? 1f : 0.25f + 0.45f * rng.NextFloat();
                for (int k = 0; k < hz.Length; k++)
                    Tone(b, hz[k] * (0.92f + 0.16f * rng.NextFloat()), at, 0.45f, gain * (0.5f - 0.07f * k), 0.06f + 0.05f * rng.NextFloat());
                Noise(b, 0x7000u + (uint)hit, at, 0.04f, gain * 0.35f, 0.01f, 6000f);
            }
            return Normalize(b, 0.85f);
        }

        /// <summary>낮은 경고음: 110 Hz와 그 5도 아래가 0.35초 울린다.</summary>
        static float[] Warning()
        {
            float[] b = Buf(0.4f);
            Tone(b, 110f, 0f, 0.4f, 1f, 0.16f);
            Tone(b, 73.4f, 0f, 0.4f, 0.6f, 0.18f);
            Tone(b, 220f, 0f, 0.2f, 0.25f, 0.05f);
            return Normalize(b, 0.8f);
        }

        /// <summary>테이프 스크럽: 음높이가 출렁이며 올라가는 잡음 0.6초에, 뒤집은 심박을 두 번 겹친다.</summary>
        static float[] TapeScrub()
        {
            float[] b = Buf(0.6f);
            Noise(b, 0x7A9Eu, 0f, 0.6f, 0.5f, 2f, 1800f);
            Tone(b, 180f, 0f, 0.6f, 0.35f, 2f, 900f);
            // 11 Hz 워블: 테이프가 감기는 속도가 고르지 않다
            for (int i = 0; i < b.Length; i++)
                b[i] *= 0.65f + 0.35f * (float)Math.Sin(Tau * 11.0 * i / SampleRate);
            float[] beat = Reverse(Heartbeat());
            for (int k = 0; k < 2; k++)
            {
                int at = (int)((0.02f + 0.28f * k) * SampleRate);
                for (int i = 0; i < beat.Length && at + i < b.Length; i++) b[at + i] += 0.8f * beat[i];
            }
            // 잡음과 올라가는 음이 0.6초에서 그대로 잘리면 끝에서 딸깍 소리가 난다. 되감기는 이 소리를 한 번만 내므로 양 끝을 줄인다
            return Normalize(FadeEdges(b, EdgeFadeSec), 0.85f);
        }

        /// <summary>두드림 3연타: 0.4초 검사 구간의 박자(0.133초 간격)에 맞춘 나무 두드림 셋.</summary>
        static float[] Knock()
        {
            float per = (BossFx.KnockEndSec - BossFx.KnockStartSec) / BossFx.KnockCount;
            float[] b = Buf(per * BossFx.KnockCount + 0.08f);
            for (int k = 0; k < BossFx.KnockCount; k++)
            {
                Tone(b, 190f, k * per, 0.09f, 1f, 0.018f, 150f);
                Tone(b, 410f, k * per, 0.05f, 0.4f, 0.01f);
                Noise(b, 0x4B00u + (uint)k, k * per, 0.012f, 0.3f, 0.004f, 2500f);
            }
            return Normalize(b, 0.8f);
        }

        /// <summary>천 스치는 소리: 0.25초 동안 부풀었다 가라앉는 고운 잡음.</summary>
        static float[] ClothSwish()
        {
            float[] b = Buf(BossFx.SnatchSec + 0.05f);
            Noise(b, 0xC107u, 0f, b.Length / (float)SampleRate, 1f, 5f, 5000f);
            for (int i = 0; i < b.Length; i++)
                b[i] *= (float)Math.Sin(Math.PI * i / b.Length);
            return Normalize(b, 0.5f);
        }

        /// <summary>손가락 튕김: 15 ms짜리 날카로운 딱 소리.</summary>
        static float[] Snap()
        {
            float[] b = Buf(0.05f);
            Tone(b, 2400f, 0f, 0.04f, 1f, 0.006f);
            Noise(b, 0x5A4Bu, 0f, 0.015f, 0.6f, 0.004f, 0f);
            return Normalize(b, 0.6f);
        }

        /// <summary>백열등: 스위치 딸깍, 이어서 100 Hz 전기 험.</summary>
        static float[] CounterHeatLamp()
        {
            float[] b = Buf(0.5f);
            Noise(b, 0x1A3Bu, 0f, 0.01f, 0.8f, 0.003f, 0f);
            Tone(b, 100f, 0.02f, 0.48f, 0.5f, 0.2f);
            Tone(b, 200f, 0.02f, 0.48f, 0.25f, 0.2f);
            return Normalize(b, 0.7f);
        }

        /// <summary>청진기: 부드러운 톡톡 두 번.</summary>
        static float[] CounterStethoscope()
        {
            float[] b = Buf(0.35f);
            Tone(b, 95f, 0f, 0.12f, 1f, 0.03f, 70f);
            Tone(b, 95f, 0.16f, 0.12f, 0.8f, 0.03f, 70f);
            return Normalize(b, 0.7f);
        }

        /// <summary>나무판: 딱, 딱 두 번 (양쪽 접시에 한 장씩).</summary>
        static float[] CounterWoodPlank()
        {
            float[] b = Buf(0.4f);
            for (int k = 0; k < 2; k++)
            {
                Tone(b, 320f, 0.18f * k, 0.1f, 1f, 0.02f, 240f);
                Tone(b, 760f, 0.18f * k, 0.05f, 0.5f, 0.01f);
                Noise(b, 0x3D00u + (uint)k, 0.18f * k, 0.01f, 0.4f, 0.003f, 4000f);
            }
            return Normalize(b, 0.75f);
        }

        /// <summary>성화: 불이 붙는 "화르륵". 낮은 잡음이 0.5초 동안 부푼다.</summary>
        static float[] CounterHolyFire()
        {
            float[] b = Buf(0.6f);
            Noise(b, 0xF12Eu, 0f, 0.6f, 1f, 5f, 700f);
            for (int i = 0; i < b.Length; i++)
            {
                float k = i / (float)b.Length;
                b[i] *= k < 0.6f ? k / 0.6f : (1f - k) / 0.4f;
            }
            Tone(b, 60f, 0f, 0.5f, 0.3f, 0.3f);
            return Normalize(b, 0.7f);
        }

        /// <summary>봉인: 살짝 어긋난 두 음의 낮은 종.</summary>
        static float[] CounterSeal()
        {
            float[] b = Buf(0.8f);
            Tone(b, 220f, 0f, 0.8f, 1f, 0.3f);
            Tone(b, 277f, 0f, 0.8f, 0.6f, 0.25f);
            Tone(b, 223f, 0f, 0.8f, 0.5f, 0.3f);
            return Normalize(b, 0.7f);
        }

        /// <summary>올리기: 접시에 닿는 낮은 툭(150 → 95 Hz) 하나와 닿는 순간의 짧은 잡음. 두드림(190 Hz 셋)보다 낮고 한 번이다.</summary>
        static float[] Place()
        {
            float[] b = Buf(0.14f);
            Tone(b, 150f, 0f, 0.14f, 1f, 0.03f, 95f);
            Tone(b, 300f, 0f, 0.06f, 0.35f, 0.012f, 190f);
            Noise(b, 0x91ACu, 0f, 0.012f, 0.35f, 0.004f, 3000f);
            return Normalize(b, 0.7f);
        }

        /// <summary>내리기: 올리기보다 높고 짧은 틱(520 → 700 Hz로 올라간다).</summary>
        static float[] Remove()
        {
            float[] b = Buf(0.08f);
            Tone(b, 520f, 0f, 0.08f, 1f, 0.016f, 700f);
            Noise(b, 0x52E7u, 0f, 0.008f, 0.3f, 0.003f, 4000f);
            return Normalize(b, 0.5f);
        }

        /// <summary>삐걱: 240 → 330 Hz로 미끄러지는 음에 거친 잡음을 얹은 0.18초. 1 kHz 로우패스를 거쳐도 남는 높이로 잡았다.</summary>
        static float[] BeamCreak()
        {
            float[] b = Buf(0.18f);
            Tone(b, 240f, 0f, 0.18f, 1f, 0.07f, 330f);
            Tone(b, 480f, 0f, 0.18f, 0.4f, 0.05f, 660f);
            Noise(b, 0xC4EAu, 0f, 0.18f, 0.25f, 0.06f, 900f);
            // 28 Hz로 떨리게: 매끈한 음이 아니라 마찰음으로 들리게 한다
            for (int i = 0; i < b.Length; i++)
                b[i] *= 0.6f + 0.4f * (float)Math.Sin(Tau * 28.0 * i / SampleRate);
            return Normalize(FadeEdges(b, EdgeFadeSec), 0.6f);
        }
    }
}
