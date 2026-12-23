using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 보상과 무대의 소리. 쇠붙이와 유리는 서로 안 맞는 배음 몇 개가 울리다 잦아드는 것으로, 화음은 느와르의 비브라폰으로 만든다.
    /// 금화처럼 수백 번 겹치는 소리도 시작할 때 한 번에 만들 수 있게 점화식으로 울린다.
    /// </summary>
    public static partial class FxSynth
    {
        public const float RiserSec = 2.5f, RainSec = 6f, RoomSec = 8f;

        /// <summary>끝이 처음으로 이어지는 배경 소리.</summary>
        public static bool IsLoop(FxSound sound) { return sound == FxSound.Rain || sound == FxSound.Room; }

        static float[] MakeReward(FxSound sound)
        {
            switch (sound)
            {
                case FxSound.Bell: return Bell();
                case FxSound.WeightDown: return WeightDown();
                case FxSound.Tick: return Tick();
                case FxSound.Win: return Win();
                case FxSound.Perfect: return Perfect();
                case FxSound.Fail: return Fail();
                case FxSound.Coin: return Coin();
                case FxSound.Gem: return Gem();
                case FxSound.Pour: return Pour();
                case FxSound.Buy: return Buy();
                case FxSound.LockOn: return LockOnClick();
                case FxSound.Loot: return Loot();
                case FxSound.Pick: return Pick();
                case FxSound.Discover: return Discover();
                case FxSound.LampOn: return LampOn();
                case FxSound.Whoosh: return Whoosh();
                case FxSound.Riser: return Riser();
                case FxSound.Rain: return Rain();
                default: return Room();
            }
        }

        // ───── 부품 ─────

        /// <summary>감쇠하는 사인파 하나를 점화식으로 더한다. 샘플마다 곱셈 두 번이라 수백 개를 겹쳐도 빠르다.</summary>
        static void Ring(float[] b, float atSec, float hz, float amp, float decaySec)
        {
            int s0 = (int)(atSec * SampleRate);
            double w = Tau * hz / SampleRate, r = Math.Exp(-1.0 / (decaySec * SampleRate));
            double k1 = 2.0 * r * Math.Cos(w), k2 = r * r, y1 = 0.0, y2 = -amp * Math.Sin(w) / r;
            int n = Math.Min(b.Length - s0, (int)(6.9f * decaySec * SampleRate));
            for (int i = 0; i < n; i++)
            {
                double y = k1 * y1 - k2 * y2;
                b[s0 + i] += (float)y;
                y2 = y1;
                y1 = y;
            }
        }

        /// <summary>비브라폰 한 음: 밑음, 네 배음, 열 배음. 채가 닿는 부드러운 소리가 앞에 붙는다.</summary>
        static void Vib(float[] b, float atSec, float hz, float amp, float decaySec)
        {
            Ring(b, atSec, hz, amp, decaySec);
            Ring(b, atSec, hz * 1.0021f, amp * 0.35f, decaySec * 0.9f);
            Ring(b, atSec, hz * 3.98f, amp * 0.22f, decaySec * 0.22f);
            if (hz * 9.6f < 15000f) Ring(b, atSec, hz * 9.6f, amp * 0.07f, decaySec * 0.07f);
        }

        /// <summary>가운데 높이가 hz0에서 hz1로 미끄러지는 잡음. 세기는 가운데가 가장 크다.</summary>
        static void SweepNoise(float[] b, uint seed, float atSec, float lenSec, float amp, float hz0, float hz1, float damp, float rise)
        {
            var rng = new XorShift32(seed);
            int s0 = (int)(atSec * SampleRate), n = (int)(lenSec * SampleRate);
            double low = 0.0, band = 0.0;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                double k = i / (double)n;
                double f = 2.0 * Math.Sin(Math.PI * Math.Min(7000.0, hz0 + (hz1 - hz0) * k) / SampleRate);
                double x = rng.NextFloat() * 2.0 - 1.0;
                low += f * band;
                band += f * (x - low - damp * band);
                double env = k < rise ? k / rise : (1.0 - k) / (1.0 - rise);
                b[s0 + i] += (float)(amp * env * env * band);
            }
        }

        /// <summary>작은 방의 잔향을 섞는다. sec는 1/1000로 줄어드는 시간.</summary>
        static float[] Reverb(float[] b, float wet, float sec)
        {
            int[] comb = { 1557, 1617, 1491, 1422 };
            var sum = new float[b.Length];
            for (int c = 0; c < comb.Length; c++)
            {
                var line = new double[comb[c]];
                double g = Math.Pow(10.0, -3.0 * comb[c] / (SampleRate * (double)sec)), dull = 0.0;
                int at = 0;
                for (int i = 0; i < b.Length; i++)
                {
                    double o = line[at];
                    dull += 0.55 * (o - dull);          // 되돌아올 때마다 높은 소리가 조금씩 죽는다
                    line[at] = b[i] + g * dull;
                    if (++at == line.Length) at = 0;
                    sum[i] += (float)(0.25 * o);
                }
            }
            int[] pass = { 225, 556 };
            for (int p = 0; p < pass.Length; p++)
            {
                var line = new double[pass[p]];
                int at = 0;
                for (int i = 0; i < b.Length; i++)
                {
                    double o = line[at], x = sum[i] + 0.5 * o;
                    line[at] = x;
                    sum[i] = (float)(o - 0.5 * x);
                    if (++at == line.Length) at = 0;
                }
            }
            for (int i = 0; i < b.Length; i++) b[i] += wet * sum[i];
            return FadeOut(b, 0.03f);
        }

        /// <summary>끝의 sec 동안 0으로 줄인다.</summary>
        static float[] FadeOut(float[] b, float sec)
        {
            int n = Math.Min((int)(sec * SampleRate), b.Length);
            for (int i = 0; i < n; i++) b[b.Length - 1 - i] *= i / (float)n;
            return b;
        }

        /// <summary>재생 속도를 바꾼 사본: 2면 한 옥타브 높고 절반 길이다. 게임에서는 엔진이 하고, 리플레이의 소리 한 줄은 이것으로 섞는다.</summary>
        public static float[] Pitched(float[] b, float pitch)
        {
            if (Math.Abs(pitch - 1f) < 1e-4f) return b;
            var r = new float[Math.Max(1, (int)(b.Length / pitch))];
            for (int i = 0; i < r.Length; i++)
            {
                double at = i * (double)pitch;
                int k = (int)at;
                double f = at - k;
                r[i] = (float)(b[Math.Min(k, b.Length - 1)] * (1.0 - f) + (k + 1 < b.Length ? b[k + 1] : 0f) * f);
            }
            return r;
        }

        /// <summary>한 번 거르고 남은 높은 쪽만 남긴다.</summary>
        static float[] HighPass(float[] b, float cutoffHz)
        {
            float[] low = LowPass(b, cutoffHz);
            for (int i = 0; i < b.Length; i++) b[i] -= low[i];
            return b;
        }

        /// <summary>뒤에 남긴 fadeSec만큼을 앞에 겹쳐서 끝과 처음이 이어지게 한다.</summary>
        static float[] MakeLoop(float[] longer, float fadeSec)
        {
            int f = (int)(fadeSec * SampleRate), n = longer.Length - f;
            var b = new float[n];
            Array.Copy(longer, b, n);
            for (int i = 0; i < f; i++)
            {
                double k = i / (double)f;       // 세기를 고르게 섞는다: 잡음은 서로 관계가 없어서 제곱의 합이 1이어야 한다
                b[i] = (float)(longer[i] * Math.Sqrt(k) + longer[n + i] * Math.Sqrt(1.0 - k));
            }
            return b;
        }

        // ───── 거래 ─────

        /// <summary>탁상 종: 누름쇠가 톡, 이어서 맑은 배음 여섯이 1초 넘게 남는다.</summary>
        static float[] Bell()
        {
            float[] b = Buf(1.5f);
            float[] ratio = { 1f, 2.003f, 3.01f, 4.17f, 5.43f, 6.79f };
            float[] amp = { 0.55f, 1f, 0.5f, 0.38f, 0.26f, 0.16f }, decay = { 0.42f, 0.34f, 0.2f, 0.13f, 0.08f, 0.05f };
            for (int k = 0; k < ratio.Length; k++)
            {
                Ring(b, 0.004f, 1245f * ratio[k], amp[k], decay[k]);
                Ring(b, 0.004f, 1245f * ratio[k] + 2.7f, amp[k] * 0.4f, decay[k]);      // 살짝 어긋난 짝이 천천히 일렁인다
            }
            Tone(b, 240f, 0f, 0.06f, 0.5f, 0.014f, 160f);
            Noise(b, 0xBE11u, 0f, 0.008f, 0.5f, 0.002f, 0f);
            return Normalize(FadeOut(b, 0.05f), 0.85f);
        }

        /// <summary>정품 추: 접시에 닿는 묵직한 쿵과 놋쇠 접시의 짧은 울림.</summary>
        static float[] WeightDown()
        {
            float[] b = Buf(0.5f);
            Tone(b, 92f, 0f, 0.3f, 1f, 0.055f, 58f);
            Tone(b, 184f, 0f, 0.14f, 0.5f, 0.022f, 116f);
            Ring(b, 0f, 641f, 0.22f, 0.07f);
            Ring(b, 0f, 1127f, 0.15f, 0.055f);
            Ring(b, 0f, 1987f, 0.09f, 0.03f);
            Noise(b, 0x3E16u, 0f, 0.014f, 0.35f, 0.004f, 2600f);
            return Normalize(FadeOut(b, 0.03f), 0.85f);
        }

        /// <summary>똑: 나무와 쇠 사이의 짧은 음. 높이는 부를 때 정한다.</summary>
        static float[] Tick()
        {
            float[] b = Buf(0.2f);
            Vib(b, 0f, 1046.5f, 1f, 0.032f);
            Noise(b, 0x71C4u, 0f, 0.004f, 0.35f, 0.0012f, 0f);
            return Normalize(FadeOut(b, 0.02f), 0.7f);
        }

        /// <summary>성사: C 6/9 화음을 아래에서 위로 쓸어 올린다.</summary>
        static float[] Win()
        {
            float[] b = Buf(1.7f);
            float[] hz = { 261.63f, 392f, 523.25f, 659.26f, 880f, 1174.66f }, amp = { 0.75f, 0.6f, 0.7f, 0.75f, 0.6f, 0.55f };
            Tone(b, 130.8f, 0f, 0.8f, 0.55f, 0.22f);
            for (int k = 0; k < hz.Length; k++) Vib(b, 0.028f * k, hz[k], amp[k], 0.46f - 0.03f * k);
            return Normalize(Reverb(b, 0.35f, 1.3f), 0.85f);
        }

        /// <summary>완벽한 사기: 여덟 음이 두 옥타브 가까이 뛰어오르고 끝에 가루가 반짝인다.</summary>
        static float[] Perfect()
        {
            float[] b = Buf(1.7f);
            float[] hz = { 783.99f, 880f, 1046.5f, 1174.66f, 1318.5f, 1568f, 1760f, 2093f };
            for (int k = 0; k < hz.Length; k++) Vib(b, 0.045f * k, hz[k], 0.5f + 0.06f * k, 0.16f + 0.03f * k);
            var rng = new XorShift32(0x9E4Fu);
            for (int k = 0; k < 34; k++)
                Ring(b, 0.30f + 0.7f * rng.NextFloat(), 5200f + 5200f * rng.NextFloat(), 0.06f + 0.05f * rng.NextFloat(), 0.03f);
            return Normalize(Reverb(b, 0.4f, 1.4f), 0.75f);
        }

        /// <summary>실패: 맞지 않는 화음 둘이 반음씩 내려앉는다.</summary>
        static float[] Fail()
        {
            float[] b = Buf(1.1f);
            float[,] hz = { { 311.13f, 261.63f, 220f }, { 293.66f, 246.94f, 207.65f } };
            for (int k = 0; k < 2; k++)
            {
                float at = 0.19f * k, len = k == 0 ? 0.24f : 0.75f, decay = k == 0 ? 0.10f : 0.26f;
                for (int n = 0; n < 3; n++)
                {
                    Tone(b, hz[k, n], at, len, 0.7f, decay, k == 0 ? hz[k, n] : hz[k, n] * 0.955f);
                    Tone(b, hz[k, n] * 2f, at, len, 0.22f, decay * 0.5f, k == 0 ? hz[k, n] * 2f : hz[k, n] * 1.91f);
                }
                Tone(b, k == 0 ? 82f : 73f, at, len, 0.6f, decay, 0f);
            }
            return Normalize(Reverb(b, 0.2f, 0.9f), 0.8f);
        }

        // ───── 돈 ─────

        /// <summary>금화 한 닢: 짧은 두 음이 거의 붙어서 난다. 높이는 돈이 오를수록 올라간다.</summary>
        static float[] Coin()
        {
            float[] b = Buf(0.35f);
            Ring(b, 0f, 2093f, 0.55f, 0.03f);
            Ring(b, 0.014f, 3136f, 1f, 0.065f);
            Ring(b, 0.014f, 5274f, 0.45f, 0.035f);
            Ring(b, 0.014f, 7902f, 0.25f, 0.018f);
            Noise(b, 0xC011u, 0f, 0.004f, 0.3f, 0.001f, 0f);
            return Normalize(FadeOut(b, 0.02f), 0.65f);
        }

        /// <summary>루비 한 알: 유리잔 같은 맑은 팅.</summary>
        static float[] Gem()
        {
            float[] b = Buf(0.7f);
            Ring(b, 0f, 3136f, 0.6f, 0.13f);
            Ring(b, 0f, 3143f, 0.4f, 0.12f);
            Ring(b, 0f, 4699f, 0.8f, 0.10f);
            Ring(b, 0f, 6890f, 0.45f, 0.07f);
            Ring(b, 0f, 9350f, 0.25f, 0.04f);
            return Normalize(Reverb(b, 0.3f, 0.9f), 0.65f);
        }

        /// <summary>금화가 쏟아진다: 1.5초 동안 백예순 닢이 접시와 서로에 부딪힌다. 에너지의 대부분이 4 kHz 위에 있다.</summary>
        static float[] Pour()
        {
            float[] b = Buf(1.5f);
            float[] ratio = { 1f, 1.47f, 2.09f, 2.56f }, amp = { 0.75f, 1f, 0.6f, 0.35f };
            var rng = new XorShift32(0x90E2u);
            const int hits = 160;
            for (int h = 0; h < hits; h++)
            {
                float u = (h + rng.NextFloat()) / hits;
                float at = 1.22f * (float)Math.Pow(u, 1.12);
                float swell = Math.Min(1f, at / 0.12f) * (1f - 0.75f * V3.Step(0.75f, 1.22f, at));
                float f = 4300f + 3000f * rng.NextFloat(), gain = swell * (0.25f + 0.75f * rng.NextFloat() * rng.NextFloat());
                float ring = 0.010f + 0.030f * rng.NextFloat();
                for (int k = 0; k < ratio.Length; k++)
                    if (f * ratio[k] < 17000f) Ring(b, at, f * ratio[k], gain * amp[k], ring / (1f + 0.5f * k));
                if (h % 5 == 0) Ring(b, at, 1500f + 900f * rng.NextFloat(), gain * 0.35f, 0.02f);    // 접시가 받아 울리는 소리
            }
            return Normalize(Reverb(b, 0.18f, 0.7f), 0.85f);
        }

        /// <summary>돈을 냈다: 서랍이 덜컥, 종 두 번.</summary>
        static float[] Buy()
        {
            float[] b = Buf(0.6f);
            SweepNoise(b, 0xCA5Eu, 0f, 0.06f, 0.5f, 1500f, 4200f, 0.5f, 0.7f);
            Tone(b, 130f, 0.055f, 0.12f, 0.7f, 0.028f, 85f);
            float[] hz = { 2637f, 3951f, 5920f };
            for (int k = 0; k < hz.Length; k++)
            {
                Ring(b, 0.060f, hz[k], 0.6f / (1f + 0.6f * k), 0.09f);
                Ring(b, 0.125f, hz[k] * 1.335f, 0.75f / (1f + 0.6f * k), 0.13f);
            }
            return Normalize(FadeOut(b, 0.03f), 0.7f);
        }

        // ───── 손맛 ─────

        /// <summary>맞아 간다: 톱니가 딸깍 물리고 음 하나가 뒤따른다. 높이는 얼마나 맞았는지로 정한다.</summary>
        static float[] LockOnClick()
        {
            float[] b = Buf(0.5f);
            Noise(b, 0x10C2u, 0f, 0.005f, 0.6f, 0.0014f, 0f);
            Ring(b, 0f, 1810f, 0.4f, 0.007f);
            Vib(b, 0.012f, 523.25f, 1f, 0.11f);
            Ring(b, 0.012f, 1046.5f, 0.35f, 0.08f);
            return Normalize(FadeOut(b, 0.03f), 0.65f);
        }

        /// <summary>카드 세 장이 차례로 펼쳐지고, 그 위로 하프처럼 쓸어 올린다.</summary>
        static float[] Loot()
        {
            float[] b = Buf(1.4f);
            for (int k = 0; k < 3; k++) SweepNoise(b, 0x10070u + (uint)k, 0.085f * k, 0.05f, 0.9f, 1800f, 4200f, 0.6f, 0.25f);
            float[] hz = { 523.25f, 587.33f, 659.26f, 783.99f, 880f, 1046.5f, 1174.66f, 1318.5f, 1568f };
            for (int k = 0; k < hz.Length; k++) Vib(b, 0.12f + 0.034f * k, hz[k], 0.35f + 0.05f * k, 0.20f);
            return Normalize(Reverb(b, 0.4f, 1.2f), 0.75f);
        }

        /// <summary>집었다: 낮은 턱과 올라가는 두 음.</summary>
        static float[] Pick()
        {
            float[] b = Buf(0.8f);
            Tone(b, 175f, 0f, 0.1f, 0.8f, 0.022f, 105f);
            Vib(b, 0.01f, 783.99f, 0.6f, 0.09f);
            Vib(b, 0.085f, 1174.66f, 1f, 0.2f);
            return Normalize(Reverb(b, 0.25f, 0.8f), 0.75f);
        }

        /// <summary>새 수법: 징이 낮게 깔리고, 수상한 화음이 천천히 떠오른다.</summary>
        static float[] Discover()
        {
            float[] b = Buf(1.9f);
            Ring(b, 0f, 98f, 0.9f, 0.40f);
            Ring(b, 0f, 151f, 0.45f, 0.30f);
            Ring(b, 0f, 233f, 0.35f, 0.26f);
            Ring(b, 0f, 371f, 0.2f, 0.18f);
            float[] hz = { 659.26f, 830.61f, 987.77f, 1244.51f, 1479.98f };
            for (int k = 0; k < hz.Length; k++) Vib(b, 0.10f + 0.085f * k, hz[k], 0.55f, 0.34f);
            return Normalize(Reverb(b, 0.45f, 1.6f), 0.8f);
        }

        // ───── 무대 ─────

        /// <summary>등이 켜진다: 스위치가 철컥, 100 Hz로 웅웅, 달아오르는 필라멘트가 가늘게 운다.</summary>
        static float[] LampOn()
        {
            float[] b = Buf(0.9f);
            Tone(b, 76f, 0f, 0.2f, 1f, 0.045f, 48f);
            Noise(b, 0x1A4Fu, 0f, 0.008f, 0.7f, 0.002f, 5000f);
            Noise(b, 0x1A50u, 0.042f, 0.008f, 0.5f, 0.002f, 5000f);
            Tone(b, 100f, 0.03f, 0.85f, 0.30f, 0.22f);
            Tone(b, 200f, 0.03f, 0.85f, 0.17f, 0.20f);
            Tone(b, 300f, 0.03f, 0.85f, 0.10f, 0.16f);
            float[] hz = { 3120f, 4710f, 6330f };
            for (int k = 0; k < hz.Length; k++) Ring(b, 0.06f + 0.03f * k, hz[k], 0.07f, 0.07f);
            return Normalize(FadeOut(b, 0.05f), 0.85f);
        }

        /// <summary>휙: 카메라가 옮겨 갈 때 공기가 스친다.</summary>
        static float[] Whoosh()
        {
            float[] b = Buf(0.45f);
            SweepNoise(b, 0x3005u, 0f, 0.45f, 1f, 320f, 1900f, 0.7f, 0.42f);
            return Normalize(FadeEdges(b, EdgeFadeSec), 0.55f);
        }

        /// <summary>
        /// 긴장: 반음으로 부딪치는 낮은 세 음과 바람이 2.5초 동안 차오르고, 떨림이 점점 빨라진다.
        /// 끝은 도장 구간이 시작되는 순간의 정적이다.
        /// </summary>
        static float[] Riser()
        {
            float[] b = Buf(RiserSec);
            double[] hz = { 110.0, 116.54, 164.81 };
            double shake = 0.0;
            for (int i = 0; i < b.Length; i++)
            {
                double t = i / (double)SampleRate, k = t / RiserSec;
                shake += Tau * (2.0 + 9.0 * k * k) / SampleRate;
                double v = 0.0;
                for (int n = 0; n < hz.Length; n++)
                {
                    double w = Tau * hz[n] * (1.0 + 0.030 * k) * t;
                    v += Math.Sin(w) + 0.42 * Math.Sin(2.0 * w) + 0.2 * Math.Sin(3.0 * w);
                }
                b[i] = (float)(0.22 * v * Math.Pow(k, 2.1) * (0.72 + 0.28 * Math.Sin(shake)));
            }
            var wind = new float[b.Length];
            SweepNoise(wind, 0x2154u, 0f, RiserSec, 1.1f, 260f, 3400f, 0.8f, 0.995f);
            for (int i = 0; i < b.Length; i++) b[i] += 0.5f * wind[i];
            return Normalize(FadeEdges(b, EdgeFadeSec), 0.7f);
        }

        /// <summary>창밖의 비: 고른 빗소리 위로 유리에 맞는 방울이 듬성듬성 튄다.</summary>
        static float[] Rain()
        {
            const float fade = 0.8f;
            float[] b = Buf(RainSec + fade);
            Noise(b, 0x4A19u, 0f, RainSec + fade, 0.5f, 1000f, 3200f);
            HighPass(b, 500f);
            var rng = new XorShift32(0xD209u);
            for (int k = 0; k < 220; k++)
                Ring(b, (RainSec + fade - 0.05f) * rng.NextFloat(), 1300f + 3600f * rng.NextFloat() * rng.NextFloat(), 0.05f + 0.30f * rng.NextFloat() * rng.NextFloat(), 0.003f + 0.006f * rng.NextFloat());
            return Normalize(MakeLoop(b, fade), 0.6f);
        }

        /// <summary>방: 전깃줄의 낮은 험, 먼 바람, 1초에 한 번 오가는 벽시계.</summary>
        static float[] Room()
        {
            const float fade = 0.8f;
            float[] air = Buf(RoomSec + fade);
            Noise(air, 0x2003u, 0f, RoomSec + fade, 1f, 1000f, 160f);
            float[] b = MakeLoop(air, fade);
            // 8초에 딱 떨어지는 높이라야 이어 붙여도 끊기지 않는다
            for (int i = 0; i < b.Length; i++)
            {
                double t = i / (double)SampleRate;
                b[i] = (float)(0.55 * b[i] + 0.022 * Math.Sin(Tau * 50.0 * t) + 0.014 * Math.Sin(Tau * 100.0 * t) * (0.7 + 0.3 * Math.Sin(Tau * 0.25 * t)));
            }
            for (int k = 0; k < 8; k++)
            {
                float hz = k % 2 == 0 ? 2350f : 1980f;
                Ring(b, 0.5f + k, hz, 0.045f, 0.006f);
                Ring(b, 0.5f + k, hz * 0.41f, 0.035f, 0.010f);
            }
            return Normalize(b, 0.5f);
        }
    }
}
