using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RiggedScale.Core;

namespace RiggedScale.Balance
{
    /// <summary>금괴 말고 접시에 올리는 것.</summary>
    public enum Extra : sbyte { None = -1, Cash, Gold, Lead, HollowLead, HollowHot, PartCash }

    /// <summary>조리법을 접시에 놓는 법 하나.</summary>
    public struct Setup
    {
        public PanShape shape;
        public byte[] cores;            // 금괴마다 속: 0 빈 틀, 1 납, 2 얼음, 3 달군 쇳덩이
        public Extra[] extras;          // 빈칸마다
        public int hang;                // 밑걸이 추의 열 (1~3), 없으면 0
        public int cloth;               // PanShape.clothAt의 번호, 없으면 -1
    }

    /// <summary>한 거래를 성사시키는 재료의 묶음과, 환경의 경우마다 그것을 놓는 법.</summary>
    public sealed class Recipe
    {
        public int[] bars = new int[4];                     // 빈 틀, 납 심, 얼음 심, 달군 쇳덩이 심
        public int cash, gold, lead, hollowLead, hollowHot, part;   // part: 다 차지 않은 마지막 현금 자루 (0.1 kg 단위)
        public bool hang, cloth, swings;                    // swings: 밀수선장의 6°를 넘는다
        public ItemTag tags;
        public int exposed;
        public Setup[] setups;

        public bool UsesMoney { get { return cash + gold + part > 0; } }

        public override string ToString()
        {
            string[] core = { "빈 틀", "납 심", "얼음 심", "쇳덩이 심" };
            var parts = new List<string>();
            for (int i = 0; i < 4; i++) if (bars[i] > 0) parts.Add(core[i] + " " + bars[i]);
            void Add(string name, int n) { if (n > 0) parts.Add(name + " " + n); }
            Add("현금 자루", cash + (part > 0 ? 1 : 0)); Add("압축 금괴", gold); Add("납", lead); Add("납 든 빈 추", hollowLead); Add("쇳덩이 든 빈 추", hollowHot);
            if (hang) parts.Add("밑걸이 추");
            if (cloth) parts.Add("천");
            return string.Join(" + ", parts);
        }
    }

    /// <summary>
    /// 거래마다 성사하는 조리법을 전부 찾아 둔 표. 후보를 토크로 추린 뒤 게임의 풀이기(AnalyticScaleSolver)로 3초를 돌려 확인하므로
    /// 표에 있는 것은 폭주만 없으면 반드시 성사한다. 지하실과 밀수선은 환경의 경우마다 놓는 법을 따로 갖는다.
    /// </summary>
    public static class RecipeBook
    {
        public static readonly ItemDef[] Items = Stage2Items.All();
        public static readonly string[] CoreIds = { null, PrototypeContent.Lead, PrototypeContent.Ice, Stage2Items.HotIron };

        static readonly double[] CoreKg = { 0.4, 1.0, 1.0, 1.2 };
        static readonly double[] ExtraKg = { 1, 3, 0.6, 0.8, 1.0, 0 };
        static readonly Dictionary<string, Recipe[]> cache = new Dictionary<string, Recipe[]>();
        static readonly object gate = new object();

        public static ItemDef Def(string id) { return SolutionSearch.Find(Items, id); }

        /// <summary>deal(1~20)을 성사시키는 조리법. stethoscope는 맹인 감정사의 청진기가 켜졌는가.</summary>
        public static Recipe[] For(BossDef[] acts, int deal, bool stethoscope)
        {
            BossDef boss = acts[(deal - 1) / 4];
            int round = (deal - 1) % 4;
            bool counter = CounterOn(boss, deal, stethoscope);
            string key = boss.id + round + counter;
            lock (gate)
            {
                Recipe[] list;
                if (!cache.TryGetValue(key, out list)) cache[key] = list = Build(boss, boss.rounds[round], counter);
                return list;
            }
        }

        /// <summary>청진기는 세 번 쓴 뒤이므로 막의 마지막 거래에서만 켜진다.</summary>
        static bool CounterOn(BossDef boss, int deal, bool stethoscope)
        {
            return boss.counter.kind == CounterKind.Stethoscope && stethoscope && deal % 4 == 0 || boss.counter.kind == CounterKind.SealTopTwoTags;
        }

        /// <summary>환경의 경우: 전차가 지나가는 네 시각, 파도의 여덟 위상.</summary>
        static RoundMods[] Cases(BossDef boss, bool counter)
        {
            var list = new RoundMods[boss.env == EnvKind.Basement ? 4 : boss.env == EnvKind.Ship ? 8 : 1];
            for (int i = 0; i < list.Length; i++)
            {
                list[i] = RunController.CounterMods(boss, counter);
                list[i].env = boss.env;
                if (boss.env == EnvKind.Basement) list[i].envT0 = 0.5f * (i + 1);
                if (boss.env == EnvKind.Ship) list[i].envPhase = (float)(Math.PI / 4 * i);
            }
            return list;
        }

        /// <summary>지금 거래의 환경에 맞는 놓는 법부터 차례로 볼 순서.</summary>
        public static IEnumerable<int> CaseOrder(RoundMods m, int count)
        {
            int first = m.env == EnvKind.Basement ? (int)Math.Round(m.envT0 / 0.5f) - 1 : m.env == EnvKind.Ship ? (int)Math.Round(m.envPhase / (Math.PI / 4)) % 8 : 0;
            yield return first;
            for (int i = 0; i < count; i++) if (i != first) yield return i;
        }

        static Recipe[] Build(BossDef boss, RoundDef round, bool counter)
        {
            int n = round.requiredBars, room = n >= 7 ? 1 : 3;
            double bossTorque = round.weights.Sum(w => w.massKg * (double)ScaleGeometry.ArmOfColumn(w.cell.x));
            RoundMods[] cases = Cases(boss, counter);
            RunRules rules = PrototypeContent.Rules();
            var list = new List<Recipe>();
            for (int lead = 0; lead <= n; lead++) for (int ice = 0; lead + ice <= n; ice++) for (int hot = 0; lead + ice + hot <= n; hot++)
                for (int cash = 0; cash <= room; cash++) for (int gold = 0; cash + gold <= room && gold <= 2; gold++) for (int loose = 0; cash + gold + loose <= room && loose <= 2; loose++)
                    for (int hl = 0; cash + gold + loose + hl <= room && hl <= 2; hl++) for (int hh = 0; cash + gold + loose + hl + hh <= room && hl + hh <= 2; hh++)
                        for (int part = 0; part <= 8; part += 2)
                        {
                            int extras = cash + gold + loose + hl + hh + (part > 0 ? 1 : 0);
                            if (extras > room) continue;
                            for (int flags = 0; flags < 4; flags++)
                            {
                                bool hang = (flags & 1) != 0, cloth = (flags & 2) != 0;
                                if (cloth && (n > 4 || boss.noExposure || loose == 0) || n + extras + (hang ? 1 : 0) + (cloth ? 1 : 0) > rules.bagSlots) continue;
                                double kg = 0.4 * (n - lead - ice - hot) + lead + ice * 0.892 + 1.2 * hot + cash + 3 * gold + 0.6 * loose + 0.8 * hl + hh + part * 0.1 + (hang ? 0.5 : 0);
                                if (kg * 0.36 < bossTorque * 0.93 || kg * 0.24 > bossTorque * 1.15) continue;       // 어떻게 놓아도 못 맞춘다
                                var r = new Recipe { cash = cash, gold = gold, lead = loose, hollowLead = hl, hollowHot = hh, part = part, hang = hang, cloth = cloth };
                                r.bars[0] = n - lead - ice - hot; r.bars[1] = lead; r.bars[2] = ice; r.bars[3] = hot;
                                if (lead + ice + hot + hl + hh > 0) r.tags |= ItemTag.Hollow;
                                if (ice + hot + hh > 0) r.tags |= ItemTag.IceHeat;
                                if (cloth) r.tags |= ItemTag.Conceal;
                                r.exposed = boss.noExposure || cloth ? 0 : loose;
                                list.Add(r);
                            }
                        }
            var workers = new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount };
            Parallel.ForEach(list, workers, r => Solve(r, boss, round, cases, rules));
            return list.Where(r => r.setups != null).ToArray();
        }

        /// <summary>토크로 추린 놓는 법들을 실제로 돌려, 환경의 경우마다 성사하는 것을 하나씩 고른다. 하나라도 없으면 조리법이 아니다.</summary>
        static void Solve(Recipe r, BossDef boss, RoundDef round, RoundMods[] cases, RunRules rules)
        {
            List<Setup>[] byTilt = Candidates(r, round, cases[0]);
            int[] order = Enumerable.Range(0, byTilt.Length).OrderBy(b => Math.Abs(b - 6)).ToArray();
            var chosen = new Setup[cases.Length];
            float widest = 0f;
            var bag = new Bag();
            var sim = new Trial();
            for (int c = 0; c < cases.Length; c++)
            {
                float best = float.MaxValue;
                foreach (int b in order)
                {
                    if (byTilt[b] == null) continue;
                    foreach (Setup s in byTilt[b])
                    {
                        if (!sim.Run(round, boss, Lay(r, s, bag, 50 * r.part), bag, rules, cases[c]) || sim.maxAbsDeg >= best) continue;
                        chosen[c] = s;
                        best = sim.maxAbsDeg;
                        if (boss.swingAdd <= 0 || best <= boss.swingLimitDeg) break;
                    }
                    if (best < float.MaxValue && (boss.swingAdd <= 0 || best <= boss.swingLimitDeg)) break;
                }
                if (best == float.MaxValue) return;
                widest = Math.Max(widest, best);
            }
            r.swings = boss.swingAdd > 0 && widest > boss.swingLimitDeg;
            r.setups = chosen;
        }

        /// <summary>덜 찬 자루가 표에서 셈한 금액이 아니라 partG일 때도 어느 환경에서나 성사하는가.</summary>
        public static bool Holds(BossDef[] acts, int deal, bool stethoscope, Recipe r, int partG)
        {
            BossDef boss = acts[(deal - 1) / 4];
            RoundMods[] cases = Cases(boss, CounterOn(boss, deal, stethoscope));
            RunRules rules = PrototypeContent.Rules();
            var sim = new Trial();
            var bag = new Bag();
            for (int c = 0; c < cases.Length; c++)
                if (!sim.Run(boss.rounds[(deal - 1) % 4], boss, Lay(r, r.setups[c], bag, partG), bag, rules, cases[c])) return false;
            return true;
        }

        /// <summary>평형각이 ±4.4° 안인 놓는 법을 각도의 칸(13개)마다 넷까지.</summary>
        static List<Setup>[] Candidates(Recipe r, RoundDef round, RoundMods m)
        {
            int n = round.requiredBars;
            double bossKg = round.weights.Sum(w => (double)w.massKg), bossTorque = round.weights.Sum(w => w.massKg * (double)ScaleGeometry.ArmOfColumn(w.cell.x));
            ItemDef ice = Def(PrototypeContent.Ice);
            double iceKg = Math.Max(0, 0.6 - (0.6 - 0.6 * ice.massMultiplier.Evaluate(2.75f)) * (m.meltRateMul <= 0f ? 1f : m.meltRateMul));      // 도장 구간의 무게
            var extras = new List<Extra>();
            void Put(Extra e, int count) { for (int i = 0; i < count; i++) extras.Add(e); }
            Put(Extra.Gold, r.gold); Put(Extra.Cash, r.cash); Put(Extra.HollowHot, r.hollowHot); Put(Extra.HollowLead, r.hollowLead); Put(Extra.Lead, r.lead); Put(Extra.PartCash, r.part > 0 ? 1 : 0);
            var bins = new List<Setup>[13];
            var left = new int[4];
            var cores = new byte[n];
            foreach (PanShape shape in PanShape.Of(n))
            {
                int free = shape.freeCol.Length;
                if (free < extras.Count || r.cloth && shape.clothAt.Count == 0) continue;
                var loads = new List<(double torque, double sag, Extra[] cells, int cloth)>();
                var seen = new HashSet<long>();
                var cells = Enumerable.Repeat(Extra.None, free).ToArray();
                void Fill(int k, double torque, double sag)
                {
                    if (k == extras.Count)
                    {
                        int cloth = r.cloth ? shape.clothHides.FindIndex(hides => Enumerable.Range(0, free).All(i => cells[i] != Extra.Lead || (hides & 1 << i) != 0)) : -1;
                        if ((!r.cloth || cloth >= 0) && seen.Add((long)Math.Round(torque * 1e6))) loads.Add((torque, sag, (Extra[])cells.Clone(), cloth));
                        return;
                    }
                    double kg = extras[k] == Extra.PartCash ? r.part * 0.1 : ExtraKg[(int)extras[k]];
                    int from = k > 0 && extras[k] == extras[k - 1] ? Array.LastIndexOf(cells, extras[k]) + 1 : 0;
                    for (int i = from; i < free; i++)
                    {
                        if (cells[i] != Extra.None) continue;
                        cells[i] = extras[k];
                        Fill(k + 1, torque + kg * ScaleGeometry.ArmOfColumn(shape.freeCol[i]), sag + kg * 0.08);
                        cells[i] = Extra.None;
                    }
                }
                Fill(0, 0, 0);
                r.bars.CopyTo(left, 0);
                void Bars(int i, double torque, double sag)
                {
                    if (i == n)
                    {
                        foreach (var load in loads)
                            for (int hang = r.hang ? 1 : 0; hang <= (r.hang ? 3 : 0); hang++)
                            {
                                double t = torque + load.torque + (hang > 0 ? 0.5 * ScaleGeometry.ArmOfColumn(hang - 1) : 0), s = sag + load.sag + (hang > 0 ? 0.125 : 0);
                                double deg = Math.Atan((bossTorque - t) / (0.10 + 0.08 * bossKg + s + 0.2 * m.boardMassKg)) * 57.2958;
                                if (Math.Abs(deg) > 4.4) continue;
                                int b = (int)Math.Round(deg * 1.35) + 6;
                                if (b < 0 || b >= bins.Length || bins[b] != null && bins[b].Count >= 4) continue;
                                if (bins[b] == null) bins[b] = new List<Setup>();
                                bins[b].Add(new Setup { shape = shape, cores = (byte[])cores.Clone(), extras = load.cells, hang = hang, cloth = load.cloth });
                            }
                        return;
                    }
                    for (byte k = 0; k < 4; k++)
                    {
                        if (left[k] == 0) continue;
                        bool twin = false;          // 같은 팔 길이, 같은 층의 금괴끼리는 순서만 다른 것을 다시 보지 않는다
                        for (int j = 0; j < i && !twin; j++) twin = shape.arm[j] == shape.arm[i] && shape.layer[j] == shape.layer[i] && cores[j] > k;
                        if (twin) continue;
                        left[k]--;
                        cores[i] = k;
                        double kg = k == 2 ? 0.4 + iceKg : CoreKg[k];
                        Bars(i + 1, torque + kg * shape.arm[i], sag + kg * (shape.layer[i] == 0 ? 0.08 : 0.04));
                        left[k]++;
                    }
                }
                Bars(0, 0, 0);
            }
            return bins;
        }

        /// <summary>확인용 가방과 배치를 만든다.</summary>
        static List<PlacedItem> Lay(Recipe r, Setup s, Bag bag, int partG)
        {
            bag.items.Clear();
            bag.cashG = 500 * r.cash + partG;
            var placed = new List<PlacedItem>();
            ItemInstance Filled(string shell, string core)
            {
                ItemInstance it = bag.Add(Def(shell));
                if (core == null) return it;
                ItemInstance inner = bag.Add(Def(core));
                it.TryInsertCore(inner);
                bag.Remove(inner.uid);
                return it;
            }
            for (int i = 0; i < s.cores.Length; i++)
                placed.Add(new PlacedItem { uid = Filled(PrototypeContent.FakeGold, CoreIds[s.cores[i]]).uid, cell = new Cell3(s.shape.col[i], s.shape.row[i], s.shape.layer[i]), rotated = s.shape.rotated[i], walkDir = 1 });
            int sacks = 0;
            for (int i = 0; i < s.extras.Length; i++)
            {
                int uid;
                switch (s.extras[i])
                {
                    case Extra.None: continue;
                    case Extra.Cash: uid = Bag.CashUid(sacks++); break;
                    case Extra.PartCash: uid = Bag.CashUid(r.cash); break;
                    case Extra.Gold: uid = bag.Add(Bag.CompressedGoldDef).uid; break;
                    case Extra.Lead: uid = bag.Add(Def(PrototypeContent.Lead)).uid; break;
                    default: uid = Filled(Stage2Items.HollowWeight, s.extras[i] == Extra.HollowLead ? PrototypeContent.Lead : Stage2Items.HotIron).uid; break;
                }
                placed.Add(new PlacedItem { uid = uid, cell = new Cell3(s.shape.freeCol[i], s.shape.freeRow[i], 0), walkDir = 1 });
            }
            if (s.hang > 0) placed.Add(new PlacedItem { uid = bag.Add(Def(Stage2Items.UnderWeight)).uid, cell = new Cell3(s.hang - 1, 1, PlacedItem.HangLayer), walkDir = 1 });
            if (s.cloth >= 0) placed.Add(new PlacedItem { uid = bag.Add(Def(PrototypeContent.Cloth)).uid, cell = new Cell3(s.shape.clothAt[s.cloth].x, s.shape.clothAt[s.cloth].y, 0), walkDir = 1 });
            return placed;
        }
    }

    /// <summary>한 배치의 3초를 규칙과 같은 풀이기로 돌려 본다.</summary>
    public sealed class Trial
    {
        readonly ScaleModel model = new ScaleModel();
        readonly AnalyticScaleSolver solver = new AnalyticScaleSolver();
        public float maxAbsDeg;

        /// <summary>도장 구간 내내 허용 각도 안이고 무너지지 않는가.</summary>
        public bool Run(RoundDef round, BossDef boss, IList<PlacedItem> placed, Bag bag, RunRules rules, RoundMods mods, RampageRoll[] rolls = null)
        {
            model.Build(round, placed, bag, rules, rolls, mods);
            solver.Begin(model, 1f);
            maxAbsDeg = 0f;
            bool level = true;
            for (int s = 0; s < ScaleGeometry.Steps; s++)
            {
                float a = Math.Abs(solver.Step(s));
                maxAbsDeg = Math.Max(maxAbsDeg, a);
                if (a >= boss.collapseDeg) return false;
                if (s >= boss.stampWindowStartStep && a > boss.toleranceDeg + 0.01f) level = false;
            }
            return level;
        }
    }
}
