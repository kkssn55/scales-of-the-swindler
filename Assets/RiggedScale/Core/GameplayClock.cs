namespace RiggedScale.Core
{
    /// <summary>
    /// 아주 느린 소프트웨어 렌더러에서 화면 번호는 늘어도 Unity가 프레임 시간을
    /// 연속으로 1ms 미만으로 보고하는 경우에만 복구한다. 일회성 지연은 제외한다.
    /// </summary>
    public sealed class GameplayClock
    {
        public const float LongestStep = 1f / 3f;
        int lastFrame = -1;
        double lastRead;
        bool missed;

        public float Delta { get; private set; }
        public float ForQuality { get; private set; }
        public float Correction { get; private set; }

        public void Read(int frame, double realtime, float reported)
        {
            // 화면, 입력, 게임이 같은 프레임을 여러 번 읽어도 한 번만 센다.
            if (frame == lastFrame) return;
            double wall = realtime - lastRead;
            bool adjacent = lastFrame >= 0 && frame == lastFrame + 1;
            bool gap = adjacent && reported < .001f && wall > PicturePace.Hitch;
            Delta = ForQuality = reported;
            if (gap && missed)
            {
                ForQuality = (float)wall;
                Delta = LongestStep;
                Correction += LongestStep - System.Math.Max(0f, reported);
            }
            missed = gap;
            lastFrame = frame;
            lastRead = realtime;
        }
    }
}
