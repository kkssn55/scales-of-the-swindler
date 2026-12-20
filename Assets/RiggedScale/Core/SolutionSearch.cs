using System;
using System.Collections.Generic;
using System.Text;

namespace RiggedScale.Core
{
    /// <summary>기준 해의 소품 하나: 무엇을, 무슨 속을 넣어, 어디에.</summary>
    public struct SolutionPiece
    {
        public string itemId;
        public string coreId;       // 없으면 null
        public int col, row, layer; // layer -1은 접시 밑 고리
        public bool rotated;
    }

    /// <summary>탐색 도구가 찾은 배치와, 그 배치를 모든 경우로 돌려 본 결과.</summary>
    public sealed class DealSolution
    {
        public readonly List<SolutionPiece> pieces = new List<SolutionPiece>();
        public float windowMinDeg, windowMaxDeg;    // 도장 구간(2.5~3.0초) 각도의 최소와 최대, 돌려 본 모든 경우에서
        public float maxSwingDeg;                   // 3초 동안의 최대 흔들림
        public int cases;                           // 돌려 본 경우의 수 (환경 × 카운터 × 폭주)
        public int contraband;                      // 밀수품 수
        public int extras;                          // 금괴 말고 올린 소품 수
        public int costG;                           // 정가로 다 살 때의 값
        public float bagKg;
        public int bagSlots;
        public float playerTorque, bossTorque;      // kg·m

        public float WorstAbsDeg { get { return Math.Max(Math.Abs(windowMinDeg), Math.Abs(windowMaxDeg)); } }

        /// <summary>사람이 읽는 한 줄: "금괴(납) C1 세로 1층, …".</summary>
        public string Describe(ItemDef[] catalog)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < pieces.Count; i++)
            {
                SolutionPiece p = pieces[i];
                if (i > 0) sb.Append(", ");
                sb.Append(NameOf(catalog, p.itemId));
                if (p.coreId != null) sb.Append('(').Append(NameOf(catalog, p.coreId)).Append(')');
                sb.Append(' ');
                if (p.layer < 0)
                {
                    sb.Append((char)('A' + p.col)).Append("열 고리");
                    continue;
                }
                sb.Append((char)('A' + p.col)).Append((char)('1' + p.row));
                ItemDef d = SolutionSearch.Find(catalog, p.itemId);
                if (d != null && d.countsAsBar) sb.Append(p.rotated ? " 가로" : " 세로").Append(p.layer == 0 ? " 1층" : " 2층");
            }
            return sb.ToString();
        }

        static string NameOf(ItemDef[] catalog, string id)
        {
            ItemDef d = SolutionSearch.Find(catalog, id);
            return d != null ? d.displayName : id;
        }
    }

    public sealed class SolutionSearchOptions
    {
        public int actNumber = 1;                   // 밀수품이 풀리는 액트를 따진다 (1부터)
        public bool allowContraband;
        public ItemTag sealedTags = ItemTag.None;   // 악마의 봉인
        public int keepPerClass = 64;               // 같은 등급에서 돌려 볼 후보 수
        public float torqueBand = 0.10f;            // 정적 토크 차가 이 안인 배치만 후보로 삼는다 (kg·m)
        public int maxExtras = 4;
        public int maxContraband = 2;
    }

    /// <summary>
    /// 거래별 기준 해 탐색 (2단계 명세 2.3의 "기준 해 확인"용 도구).
    /// 시간에 따라 변하지 않는 소품만 쓴다: 금괴 틀(빈 것, 납 심, 초중량 납탄 심), 속 빈 추(빈 것, 납, 납탄), 밑걸이 추.
    /// 금괴 배치를 전부 세고, 정적 토크가 맞는 후보를 실제 PanLayout과 ScaleModel, 해석 적분기로
    /// 환경(전차 4시각, 파도 8위상) × 카운터(꺼짐, 켜짐) × 폭주(없음, 전부)에 대해 돌려서 전부 통과하는 것을 고른다.
    /// 얼음·자석·생물 같은 움직이는 소품과 천은 넣지 않는다. 그래서 "해가 없다"는 "이 범위에는 없다"는 뜻이다.
    /// </summary>
    public static class SolutionSearch
    {
        const int DominoCount = 12;     // 세로 6 + 가로 6
        const int CellCount = ScaleGeometry.Columns * ScaleGeometry.Rows;

        struct Cand
        {
            public int mask0, mask1;        // 1층, 2층 금괴 자리 (도미노 번호 비트)
            public int cores;               // 금괴마다 3진수: 0 빈 것, 1 납, 2 납탄
            public int extra;               // 빈 칸마다 4진수: 0 없음, 1 속 빈 추, 2 속 빈 추+납, 3 속 빈 추+납탄
            public int hang;                // 0 없음, 1~3 A~C열 고리
            public float diff;              // 플레이어 토크 − 보스 토크
        }

        sealed class Ctx
        {
            public ItemDef gold, lead, shot, hollow, under;
            public BossDef boss;
            public RoundDef round;
            public RunRules rules;
            public SolutionSearchOptions opt;
            public float bossTorque;
            public bool coreOk, shotOk, hollowOk, underOk;
            public readonly Dictionary<int, List<Cand>> classes = new Dictionary<int, List<Cand>>();
            // 지금 보는 금괴 배치
            public int n, mask0, mask1, freeCount;
            public readonly float[] barArm = new float[8];
            public readonly float[] freeArm = new float[CellCount];
        }

        public static ItemDef Find(ItemDef[] catalog, string id)
        {
            if (catalog == null || id == null) return null;
            for (int i = 0; i < catalog.Length; i++) if (catalog[i] != null && catalog[i].id == id) return catalog[i];
            return null;
        }

        static void DominoCells(int d, out int col, out int row, out bool rotated, out int cellA, out int cellB)
        {
            if (d < 6) { col = d / 2; row = d % 2; rotated = false; cellA = col * 3 + row; cellB = col * 3 + row + 1; }
            else { int j = d - 6; col = j / 3; row = j % 3; rotated = true; cellA = col * 3 + row; cellB = (col + 1) * 3 + row; }
        }

        static float DominoArm(int d)
        {
            int col, row, a, b; bool rot;
            DominoCells(d, out col, out row, out rot, out a, out b);
            return ScaleGeometry.ArmOf(col, rot ? 2 : 1);
        }

        /// <summary>밀수품 없이 먼저 찾고, 없으면 밀수품을 허용해 다시 찾는다. 그래도 없으면 null.</summary>
        public static DealSolution FindBest(ItemDef[] catalog, BossDef boss, int actNumber, int roundIndex, RunRules rules,
            ItemTag sealedTags = ItemTag.None)
        {
            var opt = new SolutionSearchOptions { actNumber = actNumber, sealedTags = sealedTags };
            DealSolution s = Find(catalog, boss, roundIndex, rules, opt);
            if (s != null) return s;
            opt.allowContraband = true;
            return Find(catalog, boss, roundIndex, rules, opt);
        }

        public static DealSolution Find(ItemDef[] catalog, BossDef boss, int roundIndex, RunRules rules, SolutionSearchOptions opt)
        {
            var c = new Ctx
            {
                gold = Find(catalog, PrototypeContent.FakeGold), lead = Find(catalog, PrototypeContent.Lead),
                shot = Find(catalog, Stage2Items.LeadShot), hollow = Find(catalog, Stage2Items.HollowWeight),
                under = Find(catalog, Stage2Items.UnderWeight),
                boss = boss, round = boss.rounds[roundIndex], rules = rules, opt = opt
            };
            if (c.gold == null) return null;
            ItemTag seal = opt.sealedTags;
            if ((c.gold.tags & seal) != ItemTag.None) return null;
            c.coreOk = c.lead != null && (c.gold.tagsWhenFilled & seal) == ItemTag.None && (c.lead.tags & seal) == ItemTag.None;
            c.shotOk = c.shot != null && opt.allowContraband && opt.actNumber >= c.shot.firstAct && (c.shot.tags & seal) == ItemTag.None;
            c.hollowOk = c.hollow != null && (c.hollow.tags & seal) == ItemTag.None;
            c.underOk = c.under != null && (c.under.tags & seal) == ItemTag.None;
            for (int i = 0; i < c.round.weights.Length; i++)
                c.bossTorque += c.round.weights[i].massKg * ScaleGeometry.ArmOfColumn(c.round.weights[i].cell.x);

            c.n = c.round.requiredBars;
            if (c.n < 1 || c.n > 8) return null;
            Layer0(c, 0, 0, 0, 0);

            // 등급(밀수품 수, 금괴 말고 올린 수)이 낮은 것부터 실제로 돌려 본다
            var keys = new List<int>(c.classes.Keys);
            keys.Sort();
            for (int k = 0; k < keys.Count; k++)
            {
                List<Cand> list = c.classes[keys[k]];
                DealSolution best = null;
                for (int i = 0; i < list.Count; i++)
                {
                    DealSolution s = Evaluate(c, list[i]);
                    if (s != null && (best == null || s.WorstAbsDeg < best.WorstAbsDeg)) best = s;
                }
                if (best != null) return best;
            }
            return null;
        }

        // ───── 금괴 배치 세기 ─────

        static void Layer0(Ctx c, int from, int mask, int occ, int count)
        {
            if (count > 0 && count <= c.n && count * 2 >= c.n) Layer1(c, mask, occ, 0, 0, 0, c.n - count);
            if (count >= 4 || count >= c.n) return;
            for (int d = from; d < DominoCount; d++)
            {
                int col, row, a, b; bool rot;
                DominoCells(d, out col, out row, out rot, out a, out b);
                int bits = (1 << a) | (1 << b);
                if ((occ & bits) != 0) continue;
                Layer0(c, d + 1, mask | (1 << d), occ | bits, count + 1);
            }
        }

        static void Layer1(Ctx c, int mask0, int occ0, int from, int mask1, int occ1, int left)
        {
            if (left == 0) { Geometry(c, mask0, mask1, occ0); return; }
            for (int d = from; d < DominoCount; d++)
            {
                int col, row, a, b; bool rot;
                DominoCells(d, out col, out row, out rot, out a, out b);
                int bits = (1 << a) | (1 << b);
                if ((occ0 & bits) != bits || (occ1 & bits) != 0) continue;
                Layer1(c, mask0, occ0, d + 1, mask1 | (1 << d), occ1 | bits, left - 1);
            }
        }

        static void Geometry(Ctx c, int mask0, int mask1, int occ0)
        {
            c.mask0 = mask0;
            c.mask1 = mask1;
            int n = 0;
            for (int d = 0; d < DominoCount; d++) if ((mask0 & (1 << d)) != 0) c.barArm[n++] = DominoArm(d);
            for (int d = 0; d < DominoCount; d++) if ((mask1 & (1 << d)) != 0) c.barArm[n++] = DominoArm(d);
            c.freeCount = 0;
            for (int cell = 0; cell < CellCount; cell++)
                if ((occ0 & (1 << cell)) == 0) c.freeArm[c.freeCount++] = ScaleGeometry.ArmOfColumn(cell / 3);
            Cores(c, 0, 0, 1, 0f, 0f, 0);
        }

        static void Cores(Ctx c, int i, int code, int mul, float torque, float kg, int contraband)
        {
            if (i == c.n) { Extras(c, 0, code, 0, 1, torque, kg, contraband, 0); return; }
            float arm = c.barArm[i];
            float m = c.gold.massKg;
            Cores(c, i + 1, code, mul * 3, torque + m * arm, kg + m, contraband);
            if (c.coreOk)
            {
                m = c.gold.massKg + c.lead.massKg;
                Cores(c, i + 1, code + mul, mul * 3, torque + m * arm, kg + m, contraband);
            }
            if (c.shotOk && (c.gold.tagsWhenFilled & c.opt.sealedTags) == ItemTag.None && contraband < c.opt.maxContraband)
            {
                m = c.gold.massKg + c.shot.massKg;
                Cores(c, i + 1, code + 2 * mul, mul * 3, torque + m * arm, kg + m, contraband + 1);
            }
        }

        static void Extras(Ctx c, int i, int cores, int code, int mul, float torque, float kg, int contraband, int extras)
        {
            if (torque - c.bossTorque > c.opt.torqueBand) return;       // 더 올리면 더 무거워질 뿐이다
            if (i == c.freeCount) { Hang(c, cores, code, torque, kg, contraband, extras); return; }
            Extras(c, i + 1, cores, code, mul * 4, torque, kg, contraband, extras);
            if (!c.hollowOk || extras >= c.opt.maxExtras) return;
            float arm = c.freeArm[i];
            float m = c.hollow.massKg;
            Extras(c, i + 1, cores, code + mul, mul * 4, torque + m * arm, kg + m, contraband, extras + 1);
            if (c.lead != null && (c.lead.tags & c.opt.sealedTags) == ItemTag.None)
            {
                m = c.hollow.massKg + c.lead.massKg;
                Extras(c, i + 1, cores, code + 2 * mul, mul * 4, torque + m * arm, kg + m, contraband, extras + 1);
            }
            if (c.shotOk && contraband < c.opt.maxContraband)
            {
                m = c.hollow.massKg + c.shot.massKg;
                Extras(c, i + 1, cores, code + 3 * mul, mul * 4, torque + m * arm, kg + m, contraband + 1, extras + 1);
            }
        }

        static void Hang(Ctx c, int cores, int extra, float torque, float kg, int contraband, int extras)
        {
            Leaf(c, cores, extra, 0, torque, kg, contraband, extras);
            if (!c.underOk || extras >= c.opt.maxExtras) return;
            for (int col = 0; col < ScaleGeometry.Columns; col++)
                Leaf(c, cores, extra, col + 1, torque + c.under.massKg * ScaleGeometry.ArmOfColumn(col),
                    kg + c.under.massKg, contraband, extras + 1);
        }

        static void Leaf(Ctx c, int cores, int extra, int hang, float torque, float kg, int contraband, int extras)
        {
            float diff = torque - c.bossTorque;
            float abs = Math.Abs(diff);
            if (abs > c.opt.torqueBand) return;
            if (kg > c.rules.bagMaxKg + 1e-4f || c.n + extras > c.rules.bagSlots) return;

            int key = contraband * 100 + extras;
            List<Cand> list;
            if (!c.classes.TryGetValue(key, out list)) { list = new List<Cand>(); c.classes[key] = list; }
            int keep = c.opt.keepPerClass;
            if (list.Count >= keep && abs >= Math.Abs(list[list.Count - 1].diff)) return;
            var cand = new Cand { mask0 = c.mask0, mask1 = c.mask1, cores = cores, extra = extra, hang = hang, diff = diff };
            int at = list.Count;
            while (at > 0 && Math.Abs(list[at - 1].diff) > abs) at--;
            list.Insert(at, cand);
            if (list.Count > keep) list.RemoveAt(list.Count - 1);
        }

        // ───── 후보를 실제 규칙으로 돌려 보기 ─────

        static ItemInstance AddWithCore(Bag bag, ItemDef shell, ItemDef core)
        {
            ItemInstance inst = bag.Add(shell);
            if (core != null)
            {
                ItemInstance ci = bag.Add(core);
                if (!inst.TryInsertCore(ci)) return null;
                bag.Remove(ci.uid);
            }
            return inst;
        }

        static DealSolution Evaluate(Ctx c, Cand cand)
        {
            var bag = new Bag();
            var layout = new PanLayout(bag, c.rules);
            var sol = new DealSolution { bossTorque = c.bossTorque, playerTorque = c.bossTorque + cand.diff };
            string reason;

            int cores = cand.cores;
            for (int pass = 0; pass < 2; pass++)
            {
                int mask = pass == 0 ? cand.mask0 : cand.mask1;
                for (int d = 0; d < DominoCount; d++)
                {
                    if ((mask & (1 << d)) == 0) continue;
                    int kind = cores % 3;
                    cores /= 3;
                    ItemDef core = kind == 1 ? c.lead : (kind == 2 ? c.shot : null);
                    ItemInstance bar = AddWithCore(bag, c.gold, core);
                    int col, row, a, b; bool rot;
                    DominoCells(d, out col, out row, out rot, out a, out b);
                    if (bar == null || !layout.TryPlace(bar.uid, col, row, rot, 1, out reason)) return null;
                    if (layout.placed[layout.placed.Count - 1].cell.z != pass) return null;
                    sol.pieces.Add(new SolutionPiece { itemId = c.gold.id, coreId = core != null ? core.id : null, col = col, row = row, layer = pass, rotated = rot });
                    sol.costG += c.gold.priceG + (core != null ? core.priceG : 0);
                    if (kind == 2) sol.contraband++;
                }
            }

            int extra = cand.extra;
            for (int cell = 0; cell < CellCount; cell++)
            {
                if (layout.OccupantAt(cell / 3, cell % 3, 0) >= 0) continue;
                int kind = extra % 4;
                extra /= 4;
                if (kind == 0) continue;
                ItemDef core = kind == 2 ? c.lead : (kind == 3 ? c.shot : null);
                ItemInstance w = AddWithCore(bag, c.hollow, core);
                if (w == null || !layout.TryPlace(w.uid, cell / 3, cell % 3, false, 1, out reason)) return null;
                sol.pieces.Add(new SolutionPiece { itemId = c.hollow.id, coreId = core != null ? core.id : null, col = cell / 3, row = cell % 3, layer = 0 });
                sol.costG += c.hollow.priceG + (core != null ? core.priceG : 0);
                sol.extras++;
                if (kind == 3) sol.contraband++;
            }
            if (cand.hang > 0)
            {
                ItemInstance u = bag.Add(c.under);
                if (!layout.TryPlace(u.uid, cand.hang - 1, 1, false, 1, out reason)) return null;
                sol.pieces.Add(new SolutionPiece { itemId = c.under.id, col = cand.hang - 1, row = 1, layer = PlacedItem.HangLayer });
                sol.costG += c.under.priceG;
                sol.extras++;
            }
            if (layout.VisibleBarCount(false) < c.round.requiredBars) return null;
            sol.bagKg = bag.ItemWeightKg;
            sol.bagSlots = bag.ItemSlots;
            if (sol.bagSlots > c.rules.bagSlots || sol.bagKg > c.rules.bagMaxKg + 1e-4f) return null;

            // 폭주: 하나도 안 난 경우와 전부 난 경우
            var calm = new RampageRoll[bag.items.Count];
            var wild = new RampageRoll[bag.items.Count];
            for (int i = 0; i < calm.Length; i++)
            {
                calm[i] = new RampageRoll { uid = bag.items[i].uid, rolled = true, u0 = 1f, u1 = 1f, u2 = 1f };
                wild[i] = new RampageRoll { uid = bag.items[i].uid, rolled = true, flipped = true };
            }

            int envCases = c.boss.env == EnvKind.Basement ? 4 : (c.boss.env == EnvKind.Ship ? 8 : 1);
            bool hasCounter = c.boss.counter.kind != CounterKind.None;
            var model = new ScaleModel();
            var solver = new AnalyticScaleSolver();
            float limit = c.boss.toleranceDeg + 0.01f;
            sol.windowMinDeg = float.MaxValue;
            sol.windowMaxDeg = float.MinValue;
            for (int counter = 0; counter < (hasCounter ? 2 : 1); counter++)
            {
                for (int e = 0; e < envCases; e++)
                {
                    RoundMods m = RunController.CounterMods(c.boss, counter == 1);
                    m.sealedTags = c.opt.sealedTags;
                    m.env = c.boss.env;
                    if (c.boss.env == EnvKind.Basement) m.envT0 = 0.5f * (e + 1);
                    else if (c.boss.env == EnvKind.Ship) m.envPhase = (float)(Math.PI / 4.0) * e;
                    for (int r = 0; r < 2; r++)
                    {
                        model.Build(c.round, layout.placed, bag, c.rules, r == 0 ? calm : wild, m);
                        solver.Begin(model, 1f);
                        for (int s = 0; s < ScaleGeometry.Steps; s++)
                        {
                            float th = solver.Step(s);
                            float abs = Math.Abs(th);
                            if (abs >= c.boss.collapseDeg) return null;
                            if (abs > sol.maxSwingDeg) sol.maxSwingDeg = abs;
                            if (s < 250) continue;
                            if (abs > limit) return null;
                            if (th < sol.windowMinDeg) sol.windowMinDeg = th;
                            if (th > sol.windowMaxDeg) sol.windowMaxDeg = th;
                        }
                        sol.cases++;
                    }
                }
            }
            return sol;
        }
    }
}
