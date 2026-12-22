using System;

namespace RiggedScale.Core
{
    /// <summary>셰이더가 읽는 무늬 두 장. 파일 대신 식으로 만들고, 한 번 만들면 다시 쓴다. 값은 RGBA 바이트, 줄은 아래에서 위로.</summary>
    public static class NoirTextures
    {
        public const int NoiseSize = 256, ReliefSize = 256;

        /// <summary>r: 구름, g: 고운 알갱이, b: 결(가로로 긴 흠집), a: 얼룩. 네 변이 이어진다.</summary>
        public static byte[] NoiseTile()
        {
            const int n = NoiseSize;
            var o = new byte[n * n * 4];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float cloud = Noise.Fbm(u * 6f, v * 6f, 1.7f, 5, 6);
                    float fine = Noise.Fbm(u * 64f, v * 64f, 5.1f, 2, 64);
                    float line = Noise.At(u * 4f, v * 128f, 9.3f, 0) * 0.55f + Noise.At(u * 16f, v * 128f, 3.3f, 0) * 0.45f;
                    float blot = Noise.Fbm(u * 10f, v * 10f, 31.7f, 4, 10);
                    int i = (y * n + x) * 4;
                    o[i] = Byte(Stretch(cloud));
                    o[i + 1] = Byte(Stretch(fine));
                    o[i + 2] = Byte(line);
                    o[i + 3] = Byte(Stretch(blot));
                }
            // 결은 가로로 길어서 네 변을 잇는 잡음을 쓰지 않았다: 왼쪽 끝을 오른쪽 끝과 섞어 잇는다
            for (int y = 0; y < n; y++)
                for (int x = 0; x < 32; x++)
                {
                    int i = (y * n + n - 32 + x) * 4 + 2, j = (y * n) * 4 + 2;
                    o[i] = Byte(V3.Mix(o[i] / 255f, o[j] / 255f, (x + 1) / 32f));
                }
            return o;
        }

        static float Stretch(float v) { return V3.Clamp01((v - 0.5f) * 1.9f + 0.5f); }
        static byte Byte(float v) { return (byte)(V3.Clamp01(v) * 255f + 0.5f); }

        /// <summary>금화의 새김. rg: 기울기 (0.5가 평평), b: 높이, a: 트임.</summary>
        public static byte[] CoinRelief()
        {
            const int n = ReliefSize;
            var h = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++) h[y * n + x] = CoinHeight((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
            float[] soft = Blur(h, n, 2), wide = Blur(h, n, 9);
            var o = new byte[n * n * 4];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    float gx = soft[y * n + Math.Min(n - 1, x + 1)] - soft[y * n + Math.Max(0, x - 1)];
                    float gy = soft[Math.Min(n - 1, y + 1) * n + x] - soft[Math.Max(0, y - 1) * n + x];
                    o[i * 4] = Byte(0.5f + gx * 2.6f);
                    o[i * 4 + 1] = Byte(0.5f + gy * 2.6f);
                    o[i * 4 + 2] = Byte(h[i]);
                    o[i * 4 + 3] = Byte(1f - V3.Clamp01((wide[i] - soft[i]) * 2.4f));
                }
            return o;
        }

        // 금화 한 면의 높이 (0~1): 테두리 고리, 구슬 띠, 가운데의 왕관과 그 아래 월계수
        static float CoinHeight(float x, float y)
        {
            float r = (float)Math.Sqrt(x * x + y * y), a = (float)Math.Atan2(y, x);
            float h = 0f;
            h = Math.Max(h, Soft(0.022f - Math.Abs(r - 0.80f), 0.016f) * 0.75f);
            float t = a / V3.Tau * 56f, k = (t - (float)Math.Floor(t) - 0.5f) / 56f * V3.Tau * 0.885f;
            h = Math.Max(h, Soft(0.026f - (float)Math.Sqrt(k * k + (r - 0.885f) * (r - 0.885f)), 0.02f) * 0.85f);

            // 왕관
            float cx = Math.Abs(x), cy = y - 0.02f;
            h = Math.Max(h, Soft(Box(cx, cy + 0.235f, 0.335f, 0.050f), 0.02f) * 0.95f);
            h = Math.Max(h, Soft(Box(cx, cy + 0.140f, 0.315f, 0.018f), 0.015f) * 0.70f);
            float body = -1f;
            body = Math.Max(body, Tri(x, cy, 0f, 0.36f, 0.135f));
            body = Math.Max(body, Tri(cx, cy, 0.235f, 0.27f, 0.120f));
            body = Math.Max(body, Tri(cx, cy, 0.395f, 0.16f, 0.090f));
            h = Math.Max(h, Soft(body, 0.03f) * 0.85f);
            h = Math.Max(h, Soft(0.050f - Dist(x, cy, 0f, 0.405f), 0.03f));
            h = Math.Max(h, Soft(0.040f - Dist(cx, cy, 0.250f, 0.305f), 0.03f));
            h = Math.Max(h, Soft(0.034f - Dist(cx, cy, 0.425f, 0.185f), 0.03f));
            h = Math.Max(h, Soft(0.030f - Dist(x, cy, 0f, -0.235f), 0.02f) * 1.0f);

            // 월계수: 아래에서 양옆으로 올라가는 잎
            for (int i = 0; i < 6; i++)
            {
                float la = (-90f + 16f + i * 15f) * V3.Deg, lx = V3.Cos(la) * 0.60f, ly = V3.Sin(la) * 0.60f;
                float dx = cx - lx, dy = y - ly, c = V3.Cos(la + 1.25f), s = V3.Sin(la + 1.25f);
                float u = dx * c + dy * s, v = -dx * s + dy * c;
                float leaf = 0.030f * (1f - (u / 0.085f) * (u / 0.085f)) - Math.Abs(v);
                h = Math.Max(h, Soft(leaf, 0.02f) * (0.65f - 0.3f * Soft(0.004f - Math.Abs(v), 0.004f)));
            }
            return h;
        }

        static float Soft(float inside, float width) { return V3.Clamp01(inside / width + 0.35f); }
        static float Box(float x, float y, float hx, float hy) { return Math.Min(hx - x, hy - Math.Abs(y)); }
        static float Dist(float x, float y, float ax, float ay) { return (float)Math.Sqrt((x - ax) * (x - ax) + (y - ay) * (y - ay)); }

        // 밑변이 왕관 띠에 닿는 뾰족한 산
        static float Tri(float x, float y, float cx, float top, float half)
        {
            const float foot = -0.125f;
            float k = (y - foot) / (top - foot);
            return Math.Min(Math.Min(k, 1f - k) * (top - foot), (half * (1f - k) - Math.Abs(x - cx)) * 0.9f);
        }

        static float[] Blur(float[] src, int n, int radius)
        {
            var a = new float[n * n];
            var b = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float s = 0f;
                    for (int k = -radius; k <= radius; k++) s += src[y * n + Math.Max(0, Math.Min(n - 1, x + k))];
                    a[y * n + x] = s / (radius * 2 + 1);
                }
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float s = 0f;
                    for (int k = -radius; k <= radius; k++) s += a[Math.Max(0, Math.Min(n - 1, y + k)) * n + x];
                    b[y * n + x] = s / (radius * 2 + 1);
                }
            return b;
        }
    }
}
