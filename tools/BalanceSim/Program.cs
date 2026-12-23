using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using RiggedScale.Balance;

namespace RiggedScale.Tools
{
    static class Program
    {
        static int Main(string[] args)
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var clock = Stopwatch.StartNew();
            if (args.Length == 3 && args[0] == "one")
            {
                // 한 판을 줄마다 본다: one 보통 27
                new Player(args[1] == "신중" ? PlayerStyle.Careful() : PlayerStyle.Ordinary(), uint.Parse(args[2]), null, null, Console.WriteLine).Play();
                return 0;
            }
            int count = args.Length > 0 ? int.Parse(args[0]) : 200;
            // from 1000: 천 번째 판부터. 수치를 고를 때 보지 않은 시드로 다시 확인할 때 쓴다
            int from = Array.IndexOf(args, "from"), first = from < 0 ? 0 : int.Parse(args[from + 1]);
            foreach (PlayerStyle style in new[] { PlayerStyle.Careful(), PlayerStyle.Ordinary() }) Console.WriteLine(Survey.Of(style, count, null, null, first).Report());
            if (Array.IndexOf(args, "miss") >= 0)
            {
                // 빗나갈 확률은 가정이므로, 그 값을 바꿔도 결론이 서는지 본다
                Console.WriteLine("### 보통의 빗나갈 확률을 바꾸면");
                Console.WriteLine("| 첫 시도 / 되감은 뒤 | 완주 | 1~5막 성사 | R17~R20 성사 | 끝낸 판의 시간 (중앙값) |");
                Console.WriteLine("|---|---|---|---|---|");
                foreach (double miss in new[] { 0.1, 0.2, 0.3, 0.42, 0.5, 0.6 })
                {
                    PlayerStyle s = PlayerStyle.Ordinary();
                    s.missAgain = miss * s.missAgain / s.missFirst;
                    s.missFirst = miss;
                    Survey v = Survey.Of(s, count, null, null, first);
                    double[] full = v.FullRunMinutes;
                    Console.WriteLine("| " + (miss * 100).ToString("0") + "% / " + (s.missAgain * 100).ToString("0") + "% | " + v.ClearPercent.ToString("0.0") + "% | "
                        + string.Join(" / ", Enumerable.Range(1, 5).Select(a => v.ActSuccessPercent(a).ToString("0"))) + "% | "
                        + string.Join(" / ", Enumerable.Range(17, 4).Select(d => v.SuccessPercent(d).ToString("0"))) + "% | " + (full.Length == 0 ? "-" : full[(full.Length - 1) / 2].ToString("0.0") + "분") + " |");
                }
            }
            Console.WriteLine("(" + clock.Elapsed.TotalSeconds.ToString("0") + "초)");
            return 0;
        }
    }
}
