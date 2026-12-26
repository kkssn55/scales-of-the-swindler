using System;
using System.Collections.Generic;
using System.Linq;
using RiggedScale.Core;

namespace RiggedScale.Balance
{
    /// <summary>다음 거래를 어떻게 치를지: 조리법과 금으로 누를 횟수.</summary>
    public sealed class Plan
    {
        public Recipe recipe;
        public int press;
        public bool pressLast;
        public bool stethoscope;    // 청진기가 켜진 거래의 표에서 골랐는가
        public int partG;           // 덜 찬 자루를 올릴 때 그 금액
        public Wallet after;        // 성사했을 때의 지갑
        public double score;
    }

    /// <summary>가방을 비우는 길.</summary>
    public sealed class Room
    {
        public readonly List<int> discard = new List<int>();
        public int stashes, lossG;
    }

    /// <summary>
    /// 조리법을 고르는 머리. 표에서 지금 돈과 칸으로 할 수 있는 것을 전부 셈해 보고, 남는 돈이 많고 의심이 적은 것을 고른다.
    /// </summary>
    public sealed class Planner
    {
        const double LooseCost = 15, SlotCost = 15;     // 가방의 한 칸을 막는 값

        readonly PlayerStyle style;
        readonly BossDef[] acts;
        readonly RunRules rules;

        public Planner(PlayerStyle style, BossDef[] acts, RunRules rules)
        {
            this.style = style;
            this.acts = acts;
            this.rules = rules;
        }

        static int Price(string id) { return RecipeBook.Def(id).priceG; }

        IEnumerable<Plan> Options(RunController rc, Wallet now, int deal, HashSet<string> half, bool canPress, int bagSlots, float secLeft, int suspicionCap = 100, bool onTab = true)
        {
            BossDef boss = acts[(deal - 1) / 4];
            int k = (deal - 1) % 4;
            Wallet start = now.Copy();
            start.spent = 0;
            start.tabLimit = boss.rounds[k].requiredBars * boss.rounds[k].payoutPerBarG * (onTab ? rules.tabPercent : 0) / 100;
            if (k == 0)
            {
                start.usesHollow = start.usesIceHeat = 0;
                start.lastTags = ItemTag.None;
                start.sealedTags = boss.counter.kind == CounterKind.SealTopTwoTags ? rc.memory.TopTags(boss.counter.sealCount) : ItemTag.None;
            }
            start.sealedTags &= ~start.freedTags;       // 값을 치르고 뜯은 봉인은 그 막에서 다시 찍히지 않는다
            bool counter = boss.counter.kind == CounterKind.Stethoscope && start.usesHollow >= boss.lv2UsesInAct;
            int maxPress = canPress ? Math.Min(3, start.cash / 1000) : 0;
            foreach (Recipe r in RecipeBook.For(acts, deal, counter))
            {
                if (r.exposed > style.maxExposed || !style.weighsMoney && r.UsesMoney || (r.tags & start.sealedTags) != ItemTag.None) continue;
                // 첫 거래에는 정비가 없다: 시작 가방에 있는 것만
                if (deal == 1 && (r.bars[1] + r.bars[2] + r.bars[3] > 0 || r.lead > 2 || r.hollowLead + r.hollowHot > 0 || r.hang)) continue;
                int sacks = 500 * r.cash + (r.part > 0 ? 50 * r.part - 40 : 0);
                if (start.gold + maxPress < r.gold || start.cash + 1000 * Math.Max(0, start.gold - r.gold) < sacks) continue;
                for (int press = Math.Max(0, r.gold - start.gold); press <= maxPress; press++)
                    for (int last = 0; last < (press > 0 ? 2 : 1); last++)
                    {
                        Wallet w = start.Copy();
                        if (deal > 1 && (!w.Buy(r, press, last == 1, Price, half, bagSlots) || w.workSec > secLeft)) continue;
                        if (w.Slots + w.CashSlots > bagSlots || w.gold < r.gold || w.cash < sacks) continue;
                        if (r.part > 0 && (w.cash / 500 != r.cash || Math.Abs(w.cash % 500 - 50 * r.part) > 35)) continue;
                        var plan = new Plan { recipe = r, press = press, pressLast = last == 1, stethoscope = counter, partG = r.part > 0 ? w.cash % 500 : 0, after = w };
                        w.Deal(r, boss, boss.rounds[k], counter);
                        if (w.suspicion < suspicionCap) yield return plan;
                    }
            }
        }

        double Score(Wallet w)
        {
            return w.Funds - w.tab + 30 * w.bars[0] + 60 * (w.bars[1] + w.bars[2] + w.bars[3]) + 20 * (w.Fresh(Stock.Lead) + w.Fresh(Stock.Hang))
                - style.fear * w.suspicion - LooseCost * w.LooseCount - SlotCost * (w.CashSlots + w.gold);
        }

        /// <summary>
        /// deal을 치를 계획. 남은 시간(secLeft초)에 손으로 다 할 수 있는 것만 본다. 0이면 가방에 있는 것만으로 치른다.
        /// 할 수 있는 것이 없으면 null.
        /// </summary>
        public Plan Choose(RunController rc, int deal, HashSet<string> half, float secLeft)
        {
            List<Plan> all = Options(rc, Wallet.Read(rc), deal, half, deal > 1 && rc.CompressOffered, rules.bagSlots, secLeft).ToList();
            foreach (Plan p in all) p.score = Score(p.after);
            all = all.OrderByDescending(p => p.score).ToList();
            Plan ahead = style.looksAhead && deal < 20 ? LookAhead(rc, all, deal) : null;
            return ahead ?? all.FirstOrDefault(p => Stands(p, deal));
        }

        /// <summary>덜 찬 자루는 표의 금액과 조금 다르므로, 그 금액 그대로 성사하는지 확인한다.</summary>
        bool Stands(Plan p, int deal) { return p.partG == 0 || RecipeBook.Holds(acts, deal, p.stethoscope, p.recipe, p.partG); }

        /// <summary>한 거래 더 내다본다: 서로 다른 후보 서른 개쯤에서 다음 거래까지 마친 지갑이 가장 좋은 것.</summary>
        Plan LookAhead(RunController rc, List<Plan> all, int deal)
        {
            List<Plan> some = all.Take(10).Concat(all.GroupBy(p => (p.after.gold, p.after.CashSlots, p.after.LooseCount, p.after.lastTags)).Select(g => g.First())).Distinct().Take(30).Where(p => Stands(p, deal)).ToList();
            Plan chosen = null;
            double best = double.MinValue;
            foreach (Plan p in some)
            {
                Wallet w = p.after.Copy();
                if (deal % 4 == 0 && !w.Settle(rules)) continue;
                double value = Score(w) - 300;          // 다음 거래를 못 하게 되는 길
                foreach (Plan next in Options(rc, w, deal + 1, null, deal % 4 == 2, rules.bagSlots, rules.maintenanceSec)) value = Math.Max(value, Score(next.after));
                if (value <= best) continue;
                best = value;
                chosen = p;
            }
            return chosen;
        }

        /// <summary>지금은 할 수 있는 것이 없는데, 봉인을 몇 개 뜯으면 할 수 있는가. 뜯어도 안 되면 0.</summary>
        public int SealsInTheWay(RunController rc, int deal, HashSet<string> half, float secLeft)
        {
            Wallet w = Wallet.Read(rc);
            if (Options(rc, w, deal, half, rc.CompressOffered, rules.bagSlots, secLeft).Any()) return 0;
            ItemTag seals = rc.NextSealedTags;
            for (int n = 1; seals != ItemTag.None; n++)
            {
                ItemTag tag = rc.MostUsed(seals);
                seals &= ~tag;
                int price = rules.unsealPriceG, lack = Math.Max(0, price - w.Funds);
                while (w.cash < price && w.gold > 0) { w.gold--; w.cash += 1000; }
                w.tab += lack;
                w.cash -= price - lack;
                w.freedTags |= tag;
                secLeft -= PlayerStyle.Click;
                if (Options(rc, w, deal, half, rc.CompressOffered, rules.bagSlots, secLeft).Any()) return n;
            }
            return 0;
        }

        /// <summary>
        /// 칸이 모자랄 때 무엇을 비우면 거래를 할 수 있는가: 소품을 둘까지 버리고 현금을 몇 번 빼돌리는 길 가운데 잃는 것이 가장 적은 것.
        /// 어떻게 해도 안 되면 null: 장사 밑천만 줄이지 않는다.
        /// </summary>
        public Room FindRoom(RunController rc, int deal, HashSet<string> half, float secLeft)
        {
            List<ItemInstance> loose = rc.bag.items.Where(i => !Bag.IsUnpackable(i)).GroupBy(i => (i.data.id, i.core == null ? null : i.core.data.id, i.Durability)).Select(g => g.First()).OrderBy(i => i.data.priceG).ToList();
            var ways = new List<Room> { new Room() };
            for (int a = 0; a < loose.Count; a++)
            {
                ways.Add(new Room { discard = { loose[a].uid }, lossG = loose[a].data.priceG });
                for (int b = a + 1; b < loose.Count; b++) ways.Add(new Room { discard = { loose[a].uid, loose[b].uid }, lossG = loose[a].data.priceG + loose[b].data.priceG });
            }
            // 외상 없이 비우는 길이 먼저다: 밑천을 빼돌리고 외상으로 사면 다음이 없다
            foreach (bool onTab in rules.tabPercent > 0 ? new[] { false, true } : new[] { false })
            foreach (Room way in ways.OrderBy(x => x.lossG))
            {
                Wallet w = Wallet.Read(rc, way.discard);
                float sec = secLeft - way.discard.Count * 2 * PlayerStyle.Click;
                for (way.stashes = 0; ; way.stashes++, sec -= PlayerStyle.Click)
                {
                    if (Options(rc, w, deal, half, rc.CompressOffered, rules.bagSlots, sec, 100, onTab).Any()) return way;
                    if (rc.StockActNumber < rules.stashFromAct || w.Funds < rules.stashUnitG) break;
                    if (w.cash < rules.stashUnitG) { w.gold--; w.cash += 1000; }
                    w.cash -= rules.stashUnitG;
                    w.stash += rules.stashUnitG;
                }
            }
            return null;
        }

        /// <summary>돈은 되는데 가방의 칸이 모자라서 못 하는가.</summary>
        public bool OnlyBagIsShort(RunController rc, int deal, HashSet<string> half)
        {
            return Options(rc, Wallet.Read(rc), deal, half, rc.CompressOffered, 99, rules.maintenanceSec).Any();
        }

        /// <summary>돈은 되는데, 성사해도 의심이 100%에 닿아서 못 하는가. 칸은 비우면 되므로 따지지 않는다.</summary>
        public bool OnlySuspicionIsShort(RunController rc, int deal, HashSet<string> half)
        {
            return Options(rc, Wallet.Read(rc), deal, half, rc.CompressOffered, 99, rules.maintenanceSec, int.MaxValue).Any();
        }
    }
}
