namespace RiggedScale.Core
{
    /// <summary>
    /// 화면과 게임이 같은 시간을 읽게 한다. 연속된 시간 누락과 초 단위 덧셈이
    /// 불가능한 비정상 시각을 복구한다. 정상 시계의 일회성 지연은 제외한다.
    /// </summary>
    public sealed class GameplayClock
    {
        public const float LongestStep = 1f / 3f;
        int lastFrame = -1;
        double lastRead;
        bool missed;
        // At 2^23 seconds, adjacent floats are a whole second apart.
        const float CoarseClock = 1 << 23;
        public bool UsingRelativeTime { get; private set; }
        double elapsed;

        public float Delta { get; private set; }
        public float ForQuality { get; private set; }
        public float Correction { get; private set; }

        public float Presentation(float seconds)
        {
            return UsingRelativeTime ? (float)elapsed : seconds + Correction;
        }

        public void Read(int frame, double realtime, float reported, float unscaledTime = 0f)
        {
            // 화면, 입력, 게임이 같은 프레임을 여러 번 읽어도 한 번만 센다.
            if (frame == lastFrame) return;
            double wall = realtime - lastRead;
            bool adjacent = lastFrame >= 0 && frame == lastFrame + 1;
            lastFrame = frame;
            lastRead = realtime;

            // D3D may start with an unscaled timestamp so large that adding even
            // a full recovery step leaves the float unchanged. A moving solver
            // would then time out the shop while the loot cards were invisible.
            // Keep all reads in this session on one relative, monotonic clock.
            if (UsingRelativeTime || !(unscaledTime >= 0f && unscaledTime < CoarseClock))
            {
                UsingRelativeTime = true;
                ForQuality = adjacent && wall > 0 && wall < float.MaxValue ? (float)wall : 0f;
                Delta = System.Math.Min(LongestStep, ForQuality);
                elapsed += Delta;
                return;
            }

            bool gap = adjacent && reported < .001f && wall > PicturePace.Hitch;
            Delta = ForQuality = reported;
            if (gap && missed)
            {
                ForQuality = (float)wall;
                Delta = LongestStep;
                Correction += LongestStep - System.Math.Max(0f, reported);
            }
            missed = gap;
            elapsed = unscaledTime + Correction;
        }
    }
}
