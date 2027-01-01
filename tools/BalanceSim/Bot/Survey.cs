using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RiggedScale.Core;

namespace RiggedScale.Balance
{
    /// <summary>같은 시드들로 여러 판을 놀아 모은 결과.</summary>
    public sealed class Survey
    {
        public PlayerStyle style;
        public RunLog[] runs;

        /// <summary>i번째 판의 시드. 전후를 비교할 때도 회귀 검사에서도 같은 시드를 쓴다.</summary>
        public static uint Seed(int i) { return (uint)(1 + i * 13); }

        public static Survey Of(PlayerStyle style, int count, Func<BossDef[]> acts = null, Func<RunRules> rules = null, int first = 0)
        {
            BossDef[] table = acts == null ? Stage2Content.Campaign() : acts();
            for (int d = 1; d <= 20; d++) { RecipeBook.For(table, d, false); RecipeBook.For(table, d, true); }
            var s = new Survey { style = style, runs = new RunLog[count] };
            // Long CPU-only runs can make the thread pool keep injecting
            // workers on a quota-limited host. Keep every seed and its slot.
            var workers = new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount };
            Parallel.For(0, count, workers, i => s.runs[i] = new Player(style, Seed(first + i),
                acts == null ? null : acts(), rules == null ? null : rules()).Play());
            return s;
        }

        static double Percent(double part, double all) { return all <= 0 ? 0 : 100.0 * part / all; }

        public double ClearPercent { get { return Percent(runs.Count(r => r.cleared), runs.Length); } }
        public double Wins { get { return runs.Average(r => r.wins); } }
        public double EndPercent(string end) { return Percent(runs.Count(r => r.end == end), runs.Length); }

        /// <summary>그 거래까지 간 판 가운데 성사한 비율.</summary>
        public double SuccessPercent(int deal)
        {
            RunLog[] there = runs.Where(r => r.lastDeal >= deal).ToArray();
            return Percent(there.Count(r => r.deals[deal] == DealEnd.Success), there.Length);
        }

        public double ActSuccessPercent(int act)
        {
            int tried = 0, won = 0;
            foreach (RunLog r in runs)
                for (int d = act * 4 - 3; d <= Math.Min(act * 4, r.lastDeal); d++) { tried++; if (r.deals[d] == DealEnd.Success) won++; }
            return Percent(won, tried);
        }

        /// <summary>그 막에 들어간 판 가운데 다음으로 넘어간 비율. 마지막 막은 완주다.</summary>
        public double PassPercent(int act)
        {
            RunLog[] there = runs.Where(r => r.lastDeal > (act - 1) * 4).ToArray();
            return Percent(there.Count(r => act < 5 ? r.lastDeal > act * 4 : r.cleared), there.Length);
        }

        /// <summary>끝까지 간 거래 하나에 드는 평균 시간 (초).</summary>
        public double DealSec(int act, bool waits)
        {
            double sum = 0;
            int n = 0;
            foreach (RunLog r in runs)
                for (int d = act * 4 - 3; d <= act * 4 && d < r.lastDeal; d++) { sum += waits ? r.waits[d] : r.hands[d]; n++; }
            return n == 0 ? 0 : sum / n;
        }

        /// <summary>저울에 올려 3초를 본 거래 하나에 드는 평균 시간 (초). 돈이나 칸이 없어 바로 포기한 거래는 뺀다.</summary>
        public double PlayedDealSec
        {
            get
            {
                double sum = 0;
                int n = 0;
                foreach (RunLog r in runs)
                    for (int d = 1; d < r.lastDeal; d++) if (r.deals[d] == DealEnd.Success || r.deals[d] == DealEnd.Failed) { sum += r.hands[d] + r.waits[d]; n++; }
                return n == 0 ? 0 : sum / n;
            }
        }

        /// <summary>끝까지 간 판(완주했거나 마지막 정산까지 간 판)의 시간 (분).</summary>
        public double[] FullRunMinutes { get { return runs.Where(r => r.lastDeal == 20).Select(r => r.TotalSec / 60.0).OrderBy(x => x).ToArray(); } }
        public double[] RunMinutes { get { return runs.Select(r => r.TotalSec / 60.0).OrderBy(x => x).ToArray(); } }

        static double At(double[] sorted, double part) { return sorted.Length == 0 ? 0 : sorted[(int)(part * (sorted.Length - 1))]; }

        public string Report()
        {
            var b = new StringBuilder();
            b.AppendLine("### " + style.name + ": " + runs.Length + "판, 완주 " + ClearPercent.ToString("0.0") + "%, 성사 " + Wins.ToString("0.0") + "/20");
            b.AppendLine("끝: " + string.Join(", ", runs.GroupBy(r => r.end).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count())));
            b.AppendLine();
            b.AppendLine("| 막 | 들어감 | 넘어감 | 성사율 | 빗나감 | 칸이 없음 | 돈이 없음 | 의심이 넘침 | 늦음 | 정산 전 돈 | 정산 전 의심 | 못 갚음 |");
            b.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            for (int a = 1; a <= 5; a++)
            {
                RunLog[] there = runs.Where(r => r.lastDeal > (a - 1) * 4).ToArray(), paid = there.Where(r => r.fundsAtSettlement[a] >= 0).ToArray();
                DealEnd[] deals = there.SelectMany(r => Enumerable.Range(a * 4 - 3, 4).Where(d => d <= r.lastDeal).Select(d => r.deals[d])).ToArray();
                string Share(DealEnd e) { return Percent(deals.Count(x => x == e), deals.Length).ToString("0") + "%"; }
                b.AppendLine("| " + a + " | " + there.Length + " | " + PassPercent(a).ToString("0") + "% | " + Share(DealEnd.Success) + " | " + Share(DealEnd.Failed) + " | " + Share(DealEnd.BagFull) + " | " + Share(DealEnd.TooPoor) + " | " + Share(DealEnd.TooRisky) + " | " + Share(DealEnd.TooLate)
                    + " | " + (paid.Length == 0 ? "-" : paid.Average(r => r.fundsAtSettlement[a]).ToString("0") + "G") + " | " + (paid.Length == 0 ? "-" : paid.Average(r => r.suspicionAtSettlement[a]).ToString("0") + "%")
                    + " | " + Percent(paid.Count(r => r.unpaid[a]), there.Length).ToString("0") + "% |");
            }
            b.AppendLine();
            b.AppendLine("거래별 성사율: " + string.Join(" ", Enumerable.Range(1, 20).Select(d => "R" + d + " " + SuccessPercent(d).ToString("0"))));
            b.AppendLine("거래 하나의 시간(사람 + 연출, 초): " + string.Join(", ", Enumerable.Range(1, 5).Select(a => a + "막 " + DealSec(a, false).ToString("0") + "+" + DealSec(a, true).ToString("0"))) + "; 저울에 올린 거래만 " + PlayedDealSec.ToString("0") + "초");
            double[] full = FullRunMinutes, all = RunMinutes;
            b.AppendLine("20거래를 다 치른 판의 시간(분): " + full.Length + "판, 10% " + At(full, 0.1).ToString("0.0") + " · 가운데 " + At(full, 0.5).ToString("0.0") + " · 90% " + At(full, 0.9).ToString("0.0")
                + "; 모든 판의 가운데 " + At(all, 0.5).ToString("0.0") + "; 연출의 몫 " + Percent(runs.Sum(r => r.WaitSec), runs.Sum(r => r.TotalSec)).ToString("0") + "%");
            b.AppendLine("정비 60초를 다 쓴 판: " + runs.Count(r => r.lateShops > 0) + "/" + runs.Length + ", 계획대로 못 놓은 거래 " + runs.Sum(r => r.unplaced) + ", 봉인 뜯기 " + runs.Average(r => r.unseals).ToString("0.00") + "번/판, 빼돌린 돈 " + runs.Average(r => r.stashG).ToString("0") + "G/판");
            return b.ToString();
        }
    }
}
