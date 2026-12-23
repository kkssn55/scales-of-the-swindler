using System.Diagnostics;
using System.Text;

namespace RiggedScale
{
    /// <summary>
    /// 느린 프레임이 어디서 걸렸는지 적는다. 화면 없이 도는 테스트와 스크린샷에서만 켜고, 1초를 넘긴 프레임만 로그에 남긴다.
    /// </summary>
    public static class FrameProbe
    {
        const double SlowSec = 1.0;
        const int MaxLines = 120;

        static readonly StringBuilder Text = new StringBuilder(256);
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static double start = -1.0, last;
        static int lines;

        public static bool On { get; set; }

        /// <summary>한 프레임이 시작했다. 앞 프레임이 느렸으면 단계마다 걸린 시간을 적는다.</summary>
        public static void Begin(string state)
        {
            if (!On) return;
            double now = Clock.Elapsed.TotalSeconds;
            if (start >= 0.0)
            {
                Add("밖", now - last);
                if (now - start > SlowSec && lines++ < MaxLines)
                    UnityEngine.Debug.Log("[느린 프레임] " + (now - start).ToString("0.00") + "초 " + state + ":" + Text);
            }
            Text.Length = 0;
            start = last = now;
        }

        /// <summary>앞 표시부터 여기까지가 name이다.</summary>
        public static void Mark(string name)
        {
            if (!On || start < 0.0) return;
            double now = Clock.Elapsed.TotalSeconds;
            Add(name, now - last);
            last = now;
        }

        static void Add(string name, double sec)
        {
            if (sec >= 0.05) Text.Append(' ').Append(name).Append(' ').Append(sec.ToString("0.00"));
        }
    }
}
