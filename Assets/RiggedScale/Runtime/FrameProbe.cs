using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine.LowLevel;

namespace RiggedScale
{
    /// <summary>
    /// 느린 프레임이 어디서 걸렸는지 적는다. 화면 없이 도는 테스트와 스크린샷에서만 켜고, 1초를 넘긴 프레임만 로그에 남긴다.
    /// WatchLoop를 부르면 유니티가 프레임마다 돌리는 일(소리, 물리, 그리기 …)까지 하나씩 잰다.
    /// </summary>
    public static class FrameProbe
    {
        const double SlowSec = 1.0;
        const int MaxLines = 120;

        static readonly StringBuilder Text = new StringBuilder(256);
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static readonly Dictionary<string, double> sums = new Dictionary<string, double>();
        static double start = -1.0, last, longest, sumFrom;
        static int lines, frames;
        static bool watching;

        public static bool On { get; set; }

        /// <summary>한 프레임이 시작했다. 앞 프레임이 느렸으면 단계마다 걸린 시간을 적는다.</summary>
        public static void Begin(string state)
        {
            if (!On) return;
            double now = Clock.Elapsed.TotalSeconds;
            if (start >= 0.0)
            {
                Add("밖", now - last);
                double took = now - start;
                frames++;
                if (took > longest) longest = took;
                if (took > SlowSec && lines++ < MaxLines)
                    UnityEngine.Debug.Log("[느린 프레임] " + took.ToString("0.00") + "초 " + state + ":" + Text);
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
            double had;
            sums.TryGetValue(name, out had);
            sums[name] = had + sec;
        }

        /// <summary>합계를 비운다. Report는 여기서부터의 평균이다.</summary>
        public static void Clear()
        {
            sums.Clear();
            longest = 0.0;
            frames = 0;
            sumFrom = Clock.Elapsed.TotalSeconds;
        }

        /// <summary>Clear 뒤의 프레임 수와 평균, 가장 긴 프레임, 시간을 많이 쓴 일 top개 (프레임당 밀리초).</summary>
        public static string Report(int top)
        {
            var order = new List<KeyValuePair<string, double>>(sums);
            order.Sort((a, b) => b.Value.CompareTo(a.Value));
            int n = frames > 0 ? frames : 1;
            var text = new StringBuilder();
            text.Append(frames).Append("프레임, 평균 ").Append(((Clock.Elapsed.TotalSeconds - sumFrom) / n * 1000.0).ToString("0.0")).Append("ms, 최대 ")
                .Append((longest * 1000.0).ToString("0")).Append("ms |");
            for (int i = 0; i < order.Count && i < top; i++) text.Append(' ').Append(order[i].Key).Append(' ').Append((order[i].Value / n * 1000.0).ToString("0.0"));
            return text.ToString();
        }

        /// <summary>유니티의 일 하나하나 뒤에 표시를 끼운다. "밖"이라고만 나오던 시간이 그 일의 이름으로 나온다.</summary>
        public static void WatchLoop()
        {
            if (watching) return;
            watching = true;
            PlayerLoopSystem loop = Watched(PlayerLoop.GetCurrentPlayerLoop());
            var list = new List<PlayerLoopSystem> { Marker("프레임 사이") };
            if (loop.subSystemList != null) list.AddRange(loop.subSystemList);
            loop.subSystemList = list.ToArray();
            PlayerLoop.SetPlayerLoop(loop);
        }

        static PlayerLoopSystem Marker(string name) { return new PlayerLoopSystem { type = typeof(FrameProbe), updateDelegate = () => Mark(name) }; }

        static PlayerLoopSystem Watched(PlayerLoopSystem system)
        {
            PlayerLoopSystem[] parts = system.subSystemList;
            if (parts == null || parts.Length == 0) return system;
            var list = new List<PlayerLoopSystem>(parts.Length * 2);
            for (int i = 0; i < parts.Length; i++)
            {
                list.Add(Watched(parts[i]));
                if (parts[i].subSystemList == null || parts[i].subSystemList.Length == 0) list.Add(Marker(parts[i].type != null ? parts[i].type.Name : "?"));
            }
            system.subSystemList = list.ToArray();
            return system;
        }
    }
}
