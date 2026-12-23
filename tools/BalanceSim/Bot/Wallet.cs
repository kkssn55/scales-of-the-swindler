using System;
using System.Collections.Generic;
using RiggedScale.Core;

namespace RiggedScale.Balance
{
    /// <summary>금괴에 넣지 않은 소품의 갈래. 접시에 올리면 닳는다.</summary>
    public enum Stock { Lead, HotIron, Ice, HollowLead, HollowHot, Hang, Cloth, Count }

    /// <summary>
    /// 봇이 머릿속으로 굴려 보는 지갑과 가방. 규칙(Bag, RunController.Commit)의 값, 칸, 무게, 의심을 그대로 옮겨 계산만 한다.
    /// 실제로 사고 놓는 일은 Player가 RunController로 한다.
    /// </summary>
    public sealed class Wallet
    {
        const int Grades = 4;                                   // 내구도 1~3
        static readonly double[] LooseKg = { 0.6, 0.8, 0.6, 0.8, 1.0, 0.5, 0.05 };

        public int cash, gold, suspicion, debt, spent, tab, tabLimit;
        public int slips, stash;                                // 이 판에서 들킨 횟수와 빼돌린 돈: 얕보임을 셈한다
        public RunRules rules;
        public int[] bars = new int[4];                         // 빈 틀, 납 심, 얼음 심, 쇳덩이 심
        byte[] loose = new byte[(int)Stock.Count * Grades];
        public int thin;                                        // 빈 틀 가운데 내구도 1인 것. 얼음을 심으면 얼음 금괴도 1이 되어 못 쓴다
        public int junkSlots;                                   // 봇이 쓸 줄 모르는 것들이 차지한 칸과 무게
        public double junkKg;
        public ItemTag lastTags, sealedTags, freedTags;
        public int usesHollow, usesIceHeat;                     // 이 막에서 쓴 수
        public float workSec;                                   // 장보기에 드는 손의 시간

        public int Funds { get { return cash + 1000 * gold; } }
        public int CashSlots { get { return cash <= 0 ? 0 : (cash + 499) / 500; } }
        public int LooseCount { get { int n = 0; foreach (byte b in loose) n += b; return n; } }
        public int Slots { get { return bars[0] + bars[1] + bars[2] + bars[3] + gold + LooseCount + junkSlots; } }

        double ItemKg
        {
            get
            {
                double kg = 0.4 * bars[0] + bars[1] + bars[2] + 1.2 * bars[3] + 3 * gold + junkKg;
                for (int i = 0; i < loose.Length; i++) kg += loose[i] * LooseKg[i / Grades];
                return kg;
            }
        }

        public int Of(Stock s, int durability) { return loose[(int)s * Grades + durability]; }
        public void Add(Stock s, int durability, int n = 1) { loose[(int)s * Grades + durability] = (byte)(Of(s, durability) + n); }

        /// <summary>한 번 쓰고도 남는 것의 수. 봇은 내구도 1인 것을 접시에 올리지 않는다.</summary>
        public int Fresh(Stock s) { return Of(s, 2) + Of(s, 3); }

        public Wallet Copy()
        {
            var w = (Wallet)MemberwiseClone();
            w.bars = (int[])bars.Clone();
            w.loose = (byte[])loose.Clone();
            return w;
        }

        /// <summary>지금의 거래장을 읽는다. without은 버릴까 생각해 보는 소품.</summary>
        public static Wallet Read(RunController rc, ICollection<int> without = null)
        {
            void Junk(Wallet of, ItemInstance it) { of.junkSlots += it.data.bagSlots; of.junkKg += it.BagMassKg; }
            var w = new Wallet { cash = rc.bag.cashG, suspicion = rc.Suspicion, lastTags = rc.memory.lastRoundTags, sealedTags = rc.memory.sealedTags, freedTags = rc.memory.freedTags, debt = rc.DebtG, tab = rc.TabG, slips = rc.Slips, stash = rc.StashG, rules = rc.rules };
            w.usesHollow = rc.memory.usesInAct[BossMemory.BitIndex(ItemTag.Hollow)];
            w.usesIceHeat = rc.memory.usesInAct[BossMemory.BitIndex(ItemTag.IceHeat)];
            foreach (ItemInstance it in rc.bag.items)
            {
                if (without != null && without.Contains(it.uid)) continue;
                string id = it.data.id, core = it.core == null ? null : it.core.data.id;
                int d = Math.Max(1, Math.Min(3, it.Durability));
                if (it.data.kind == ItemKind.Compressed) w.gold++;
                else if (id == PrototypeContent.FakeGold)
                {
                    int k = Array.IndexOf(RecipeBook.CoreIds, core);
                    if (k == 2 && d < 2 || k < 0) Junk(w, it);         // 얼음이 거의 녹은 금괴
                    else w.bars[k]++;
                    if (k == 0 && d < 2) w.thin++;
                }
                else if (id == PrototypeContent.Lead) w.Add(Stock.Lead, d);
                else if (id == Stage2Items.HotIron) w.Add(Stock.HotIron, d);
                else if (id == PrototypeContent.Ice) w.Add(Stock.Ice, d);
                else if (id == Stage2Items.UnderWeight) w.Add(Stock.Hang, d);
                else if (id == PrototypeContent.Cloth) w.Add(Stock.Cloth, d);
                else if (id == Stage2Items.HollowWeight && core == PrototypeContent.Lead) w.Add(Stock.HollowLead, d);
                else if (id == Stage2Items.HollowWeight && core == Stage2Items.HotIron) w.Add(Stock.HollowHot, d);
                else Junk(w, it);
            }
            return w;
        }

        // ───────────── 정비 ─────────────

        bool Pay(int price, double kg, int bagSlots)
        {
            while (cash < price && gold > 0) { gold--; cash += 1000; }
            int lack = Math.Max(0, price - cash);
            if (tab + lack > Math.Max(tab, tabLimit)) return false;
            tab += lack;
            cash -= price - lack;
            spent += price;
            return Slots + 1 + CashSlots <= bagSlots && ItemKg + kg + cash / 500.0 <= 15.0001;
        }

        int ShellsFor(int core) { return core == 2 ? bars[0] - thin : bars[0]; }

        /// <summary>빈 틀에 심는다. 얼음이 아니면 닳은 틀부터 쓴다.</summary>
        void UseShell(int core)
        {
            bars[0]--;
            bars[core]++;
            if (core != 2 && thin > 0) thin--;
        }

        bool Press()
        {
            if (cash < 1000 || ItemKg + cash / 500.0 + 1 > 15.0001) return false;
            cash -= 1000;
            gold++;
            return true;
        }

        /// <summary>금괴 속에 넣을 것을 가방에서 꺼낸다. 닳은 것부터. 납은 접시에 따로 올릴 만큼을 남긴다.</summary>
        bool TakeCore(int core, int keepLead)
        {
            Stock s = core == 1 ? Stock.Lead : core == 2 ? Stock.Ice : Stock.HotIron;
            for (int d = core == 2 ? 2 : 1; d <= 3; d++)
            {
                if (Of(s, d) == 0) continue;
                if (s == Stock.Lead && d >= 2 && Fresh(s) <= keepLead) return false;
                Add(s, d, -1);
                return true;
            }
            return false;
        }

        /// <summary>
        /// 조리법 하나를 위한 장보기. 돈이나 칸이나 무게가 모자라면 false.
        /// price는 상점 값, half는 장물아비에서 반값인 것(하나씩), press는 금으로 누를 횟수, pressLast면 다 산 뒤에 누른다.
        /// </summary>
        public bool Buy(Recipe r, int press, bool pressLast, Func<string, int> price, HashSet<string> half, int bagSlots)
        {
            HashSet<string> deals = half == null ? null : new HashSet<string>(half);
            var bought = new int[RecipeBook.Items.Length];
            var planted = new int[4];
            bool One(string id, double kg)
            {
                int g = price(id);
                bought[Array.FindIndex(RecipeBook.Items, x => x.id == id)]++;
                bool cut = deals != null && deals.Remove(id);
                return Pay(cut ? Money.CeilPercent(g, 50) : g, kg, bagSlots);
            }
            for (int k = 0; !pressLast && k < press; k++) if (!Press()) return false;
            foreach (int core in FillOrder)
            {
                int need = Math.Max(0, r.bars[core] - bars[core]);
                while (need > 0 && ShellsFor(core) > 0 && TakeCore(core, r.lead)) { UseShell(core); planted[core]++; need--; }
            }
            foreach (int core in FillOrder)
                for (int need = r.bars[core] - bars[core]; need > 0; need--)
                {
                    if (ShellsFor(core) == 0) { if (!One(PrototypeContent.FakeGold, 0.4)) return false; bars[0]++; }
                    // 틀을 먼저 사야 심는다: 심을 것이 가방에 있어도 그때까지는 칸을 차지한다
                    if (!TakeCore(core, r.lead) && !One(RecipeBook.CoreIds[core], core == 3 ? 0.8 : 0.6)) return false;
                    UseShell(core);
                    planted[core]++;
                }
            while (Fresh(Stock.HollowHot) < r.hollowHot) { if (!One(Stage2Items.HollowWeight, 0.2)) return false; Add(Stock.HollowHot, 3); if (!One(Stage2Items.HotIron, 0.8)) return false; }
            while (Fresh(Stock.HollowLead) < r.hollowLead) { if (!One(Stage2Items.HollowWeight, 0.2)) return false; Add(Stock.HollowLead, 3); if (!One(PrototypeContent.Lead, 0.6)) return false; }
            while (bars[0] < r.bars[0]) { if (!One(PrototypeContent.FakeGold, 0.4)) return false; bars[0]++; }
            while (Fresh(Stock.Lead) < r.lead) { if (!One(PrototypeContent.Lead, 0.6)) return false; Add(Stock.Lead, 3); }
            if (r.hang && Fresh(Stock.Hang) == 0) { if (!One(Stage2Items.UnderWeight, 0.5)) return false; Add(Stock.Hang, 3); }
            if (r.cloth && Fresh(Stock.Cloth) == 0) { if (!One(PrototypeContent.Cloth, 0.05)) return false; Add(Stock.Cloth, 3); }
            for (int k = 0; pressLast && k < press; k++) if (!Press()) return false;
            workSec = press * PlayerStyle.Click + (r.hollowHot + r.hollowLead) * PlayerStyle.Click;
            for (int i = 0; i < bought.Length; i++) if (bought[i] > 0) workSec += PlayerStyle.BuySec(RecipeBook.Items[i].id, bought[i]);
            for (int k = 1; k < 4; k++) workSec += PlayerStyle.PlantSec(RecipeBook.CoreIds[k], planted[k]);
            return true;
        }

        public static readonly int[] FillOrder = { 3, 1, 2 };

        // ───────────── 거래 ─────────────

        void Wear(Stock s, int n)
        {
            for (; n > 0; n--)
            {
                int d = Of(s, 2) > 0 ? 2 : 3;
                Add(s, d, -1);
                Add(s, d - 1);
            }
        }

        /// <summary>성사한 거래의 결과: 금괴를 넘기고, 소품이 닳고, 돈과 의심이 는다. 수리와 되감기와 전리품은 셈에 넣지 않는다.</summary>
        public void Deal(Recipe r, BossDef boss, RoundDef round, bool counter)
        {
            for (int k = 0; k < 4; k++) bars[k] -= r.bars[k];
            thin = Math.Max(0, thin - r.bars[0]);
            // 얕보임은 장을 다 본 뒤, 거래가 시작될 때의 돈으로 정해진다
            int repeatPercent = RunController.At(rules.slipTrickPercent, RunController.ContemptOf(slips, RunController.Rich(Funds + stash - tab, debt, rules), rules));
            Wear(Stock.Lead, r.lead);
            Wear(Stock.HollowLead, r.hollowLead);
            Wear(Stock.HollowHot, r.hollowHot);
            if (r.hang) Wear(Stock.Hang, 1);
            if (r.cloth) Wear(Stock.Cloth, 1);
            int pay = round.requiredBars * round.payoutPerBarG, back = Math.Min(tab, pay);
            cash += pay - back;
            tab -= back;
            int add = r.exposed * boss.exposedAddPerItem;
            if (r.swings) add += boss.swingAdd;
            if (counter) add += boss.counter.probeDetectAdd * r.bars[2];
            if ((r.tags & lastTags) != ItemTag.None) add += Money.CeilPercent(boss.lv1SuspicionAdd, repeatPercent);
            if (boss.suspicionMulPercent != 100) add = Money.CeilPercent(add, boss.suspicionMulPercent);
            if ((r.tags & ItemTag.Hollow) != ItemTag.None) usesHollow++;
            if ((r.tags & ItemTag.IceHeat) != ItemTag.None) usesIceHeat++;
            if (boss.counter.kind == CounterKind.SealTopTwoTags)
            {
                if (usesHollow >= boss.lv2UsesInAct && (freedTags & ItemTag.Hollow) == ItemTag.None && BossMemory.CountTags(sealedTags | ItemTag.Hollow) <= boss.counter.sealMax) sealedTags |= ItemTag.Hollow;
                if (usesIceHeat >= boss.lv2UsesInAct && (freedTags & ItemTag.IceHeat) == ItemTag.None && BossMemory.CountTags(sealedTags | ItemTag.IceHeat) <= boss.counter.sealMax) sealedTags |= ItemTag.IceHeat;
            }
            lastTags = r.tags;
            suspicion += add;
        }

        /// <summary>막의 정산: 이자가 붙은 빚의 일부를 낸다. 모자라면 false.</summary>
        public bool Settle(RunRules rules)
        {
            int due = debt + Money.CeilPercent(debt, rules.compoundPercent), pay = Money.CeilPercent(due, rules.mandatoryPercent) + tab;
            if (Funds < pay) return false;
            while (cash < pay) { gold--; cash += 1000; }
            cash -= pay;
            debt = due + tab - pay;
            tab = 0;
            if (rules.halveSuspicionBetweenActs) suspicion /= 2;
            return true;
        }
    }
}
