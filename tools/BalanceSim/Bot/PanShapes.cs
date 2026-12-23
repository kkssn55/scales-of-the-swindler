using System;
using System.Collections.Generic;
using System.Linq;
using RiggedScale.Core;

namespace RiggedScale.Balance
{
    /// <summary>금괴 n개(1×2, 두 층)를 3×3 접시에 놓는 모양 하나. 토크가 같은 모양은 하나로 친다.</summary>
    public sealed class PanShape
    {
        public int[] col, row, layer;           // 금괴마다. 아래층이 먼저다
        public bool[] rotated;
        public float[] arm;
        public int[] freeCol, freeRow;          // 남은 아래층 칸
        public readonly List<int> clothHides = new List<int>();             // 금괴를 가리지 않고 천을 덮는 자리마다: 가려지는 빈칸들의 비트
        public readonly List<Cell2> clothAt = new List<Cell2>();
        string signature;

        static readonly Dictionary<int, List<PanShape>> cache = new Dictionary<int, List<PanShape>>();

        public static List<PanShape> Of(int bars)
        {
            lock (cache)
            {
                List<PanShape> list;
                if (cache.TryGetValue(bars, out list)) return list;
                var seen = new HashSet<string>();
                list = Build(bars).Where(s => seen.Add(s.signature)).ToList();
                cache[bars] = list;
                return list;
            }
        }

        // 금괴 하나가 놓이는 자리 12가지: 세로 6, 가로 6
        static int Cells(int spot, out int col, out int row, out bool rotated)
        {
            rotated = spot >= 6;
            if (!rotated) { col = spot / 2; row = spot % 2; return 0b11 << (col * 3 + row); }
            col = (spot - 6) / 3;
            row = (spot - 6) % 3;
            return 1 << (col * 3 + row) | 1 << ((col + 1) * 3 + row);
        }

        static List<PanShape> Build(int bars)
        {
            var found = new List<PanShape>();
            int c, r;
            bool rot;
            void Upper(int lower, int below, int from, int upper, int above, int left)
            {
                if (left == 0) { found.Add(Make(bars, lower, upper, below)); return; }
                for (int s = from; s < 12; s++)
                {
                    int bits = Cells(s, out c, out r, out rot);
                    if ((below & bits) == bits && (above & bits) == 0) Upper(lower, below, s + 1, upper | 1 << s, above | bits, left - 1);
                }
            }
            void Lower(int from, int lower, int taken, int count)
            {
                if (count > 0 && count <= bars && count * 2 >= bars) Upper(lower, taken, 0, 0, 0, bars - count);
                if (count >= 4 || count >= bars) return;
                for (int s = from; s < 12; s++)
                {
                    int bits = Cells(s, out c, out r, out rot);
                    if ((taken & bits) == 0) Lower(s + 1, lower | 1 << s, taken | bits, count + 1);
                }
            }
            Lower(0, 0, 0, 0);
            return found;
        }

        static PanShape Make(int bars, int lower, int upper, int taken)
        {
            var p = new PanShape { col = new int[bars], row = new int[bars], layer = new int[bars], rotated = new bool[bars], arm = new float[bars] };
            int n = 0;
            for (int z = 0; z < 2; z++)
                for (int s = 0; s < 12; s++)
                {
                    if (((z == 0 ? lower : upper) & 1 << s) == 0) continue;
                    Cells(s, out p.col[n], out p.row[n], out p.rotated[n]);
                    p.layer[n] = z;
                    p.arm[n] = ScaleGeometry.ArmOf(p.col[n], p.rotated[n] ? 2 : 1);
                    n++;
                }
            int[] free = Enumerable.Range(0, 9).Where(i => (taken & 1 << i) == 0).ToArray();
            p.freeCol = free.Select(i => i / 3).ToArray();
            p.freeRow = free.Select(i => i % 3).ToArray();
            for (int x = 0; x < 2; x++)
                for (int y = 0; y < 2; y++)
                {
                    int bits = 0b11011 << (x * 3 + y);
                    if ((bits & taken) != 0) continue;          // 금괴를 가리면 그 금괴는 수에 들지 않는다
                    int hides = 0;
                    for (int i = 0; i < free.Length; i++) if ((bits & 1 << free[i]) != 0) hides |= 1 << i;
                    p.clothHides.Add(hides);
                    p.clothAt.Add(new Cell2(x, y));
                }
            string Arms(int z) { return string.Join(",", Enumerable.Range(0, bars).Where(i => p.layer[i] == z).Select(i => p.arm[i].ToString("F2")).OrderBy(a => a, StringComparer.Ordinal)); }
            string PerColumn(int bits) { return string.Join("", Enumerable.Range(0, 3).Select(k => Enumerable.Range(0, free.Length).Count(i => (bits & 1 << i) != 0 && p.freeCol[i] == k))); }
            p.signature = Arms(0) + "|" + Arms(1) + "|" + PerColumn(-1) + "|" + string.Join(",", p.clothHides.Select(PerColumn).OrderBy(a => a, StringComparer.Ordinal));
            return p;
        }
    }
}
