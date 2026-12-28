using System;
using System.Collections.Generic;
using System.Linq;
using RiggedScale.Core;

namespace RiggedScale.Balance
{
    public enum DealEnd { NotReached, Success, Failed, BagFull, TooPoor, TooRisky, TooLate }

    /// <summary>한 판의 기록. 거래의 번호는 1부터다.</summary>
    public sealed class RunLog
    {
        public uint seed;
        public bool cleared;
        public string end;
        public int wins, lastDeal, stashG, unseals, tabs, lateShops, unplaced;      // unplaced: 계획한 배치가 게임에서 안 선 거래 (0이어야 한다)
        public DealEnd[] deals = new DealEnd[21];
        public int[] fundsBeforeShop = new int[21], suspicionBefore = new int[21];
        public int[] fundsAtSettlement = new int[6], suspicionAtSettlement = new int[6];    // 막마다 정산 직전. 못 갔으면 -1
        public bool[] unpaid = new bool[6];
        public float[] hands = new float[21], waits = new float[21];        // 거래마다: 사람이 쓴 시간, 연출을 기다린 시간

        public float TotalSec { get { return hands.Sum() + waits.Sum(); } }
        public float WaitSec { get { return waits.Sum(); } }
        public float ActSec(int act) { float s = 0f; for (int d = act * 4 - 3; d <= act * 4; d++) s += hands[d] + waits[d]; return s; }
    }

    /// <summary>진짜 RunController로 20거래를 끝까지 노는 봇. 시드가 같으면 판도 같다.</summary>
    public sealed class Player
    {
        const string Shell = PrototypeContent.FakeGold;
        const float Frame = 0.05f;

        readonly PlayerStyle style;
        readonly BossDef[] acts;
        readonly RunRules rules;
        readonly RunController rc;
        // Lets the standalone verification suite compare checkpoints to this playthrough.
        public RunController Controller { get { return rc; } }
        // The optional offline comparison tool can feed a decision into the normal game API.
        // The unmodified survey and bot planner do not need to know about a provider.
        public event Action<RunController> Committed;
        // Optional button input for the lab only. No provider is invoked while weighing.
        public event Action<RunController> CountdownInput;
        readonly Planner planner;
        readonly Random dice;
        readonly RunLog log = new RunLog();
        readonly Trial trial = new Trial();
        readonly Action<string> say;
        Plan plan;
        int rewound;                    // 이 거래에서 되감은 횟수

        /// <summary>acts와 rules를 넘기지 않으면 게임이 쓰는 값이다.</summary>
        public Player(PlayerStyle style, uint seed, BossDef[] acts = null, RunRules rules = null, Action<string> say = null)
        {
            this.style = style;
            this.acts = acts ?? Stage2Content.Campaign();
            this.rules = rules ?? PrototypeContent.Rules().Quicken();
            this.say = say;
            rc = new RunController(RecipeBook.Items, this.acts, this.rules, seed, null);
            planner = new Planner(style, this.acts, this.rules);
            dice = new Random((int)seed * 7919);
            log.seed = seed;
            for (int i = 0; i < 6; i++) log.fundsAtSettlement[i] = log.suspicionAtSettlement[i] = -1;
        }

        public RunLog Play()
        {
            rc.StartRun();
            log.fundsBeforeShop[1] = rc.FundsG;
            plan = planner.Choose(rc, 1, null, 0f);
            for (int guard = 0; guard < 100000; guard++)
                switch (rc.State)
                {
                    case DealState.DealIntro:
                    case DealState.Countdown: Wait(); break;
                    case DealState.Placement: Place(); break;
                    case DealState.CollapseJudge: Judge(); break;
                    case DealState.Maintenance: if (!Shop()) return Finish(); break;
                    case DealState.ActSettlement:
                        Settle();
                        if (rc.State == DealState.ActSettlement) return Finish();
                        break;
                    default: return Finish();
                }
            throw new InvalidOperationException("시드 " + log.seed + ": 판이 끝나지 않는다 (" + rc.State + ")");
        }

        RunLog Finish()
        {
            string why = rc.ShopOpen && rc.MissingNextBars > 0 ? "금괴 부족" : rc.RunCleared ? "완주" : rc.RunOverReason ?? rc.State.ToString();
            log.end = why.StartsWith("의심", StringComparison.Ordinal) ? "의심 100%" : why.StartsWith("빚", StringComparison.Ordinal) ? "마지막 빚을 못 갚음"
                : why.StartsWith("의무", StringComparison.Ordinal) ? "연체 세 번" : why;
            log.cleared = rc.RunCleared;
            log.wins = rc.Summary.wins;
            log.lastDeal = rc.DealNumber;
            log.stashG = rc.StashG;
            Say("끝: " + why);
            return log;
        }

        void Say(string line) { if (say != null) say(line); }

        // ───────────── 시간 ─────────────

        /// <summary>연출이 끝나기를 한 프레임 기다린다.</summary>
        void Wait()
        {
            if (rc.State == DealState.Countdown) CountdownInput?.Invoke(rc);
            log.waits[rc.DealNumber] += Frame;
            rc.Tick(Frame);
        }

        /// <summary>사람이 sec초를 쓴다. 그 사이에 시간이 다 되어 화면이 넘어가면 false.</summary>
        bool Spend(float sec)
        {
            DealState state = rc.State;
            int deal = rc.DealNumber + (state == DealState.Maintenance ? 1 : 0);        // 장보기는 다음 거래의 시간이다
            for (float left = sec; left > 0f; left -= Frame)
            {
                float dt = Math.Min(Frame, left);
                log.hands[Math.Min(20, deal)] += dt;
                rc.Tick(dt);
                if (rc.State != state) return false;
            }
            return true;
        }

        // ───────────── 배치 ─────────────

        void Place()
        {
            int d = rc.DealNumber;
            if (rewound == 0) log.suspicionBefore[d] = rc.Suspicion;
            if (plan == null || !Arrange(plan.recipe))
            {
                if (plan != null)
                {
                    Say("   셈과 다르다: " + plan.recipe + ", 현금 " + rc.bag.cashG + "G, 셈으로는 " + (plan.after.cash - rc.Round.requiredBars * rc.Round.payoutPerBarG) + "G");
                    log.deals[d] = DealEnd.Failed;
                    log.unplaced++;
                }
                if (Spend(PlayerStyle.Click)) rc.Forfeit();
                return;
            }
            bool miss = dice.NextDouble() < (rewound > 0 ? style.missAgain : style.missFirst) || Array.IndexOf(style.throws, rc.DealNumber) >= 0;
            if (!style.centred || miss) Slip(miss);
            // 되감았으면 놓은 것이 그대로 있다: 하나만 고쳐 놓는다. 시간은 다 놓은 뒤에 한꺼번에 흘려서, 제한 시간이 있는 배치에서도 놓은 데까지로 저울에 오른다
            int drags = rewound > 0 ? 1 : rc.layout.placed.Count + style.adjustments;
            if (Spend((rewound > 0 ? 0.5f : 1f) * style.readScale + drags * PlayerStyle.Drag + PlayerStyle.Click) && !rc.RingBell(out _)) rc.Forfeit();
        }

        /// <summary>조리법대로 놓는다. 환경의 경우에 맞는 자리부터 보고, 3초를 돌려 성사하는 것을 쓴다.</summary>
        bool Arrange(Recipe r)
        {
            RoundMods[] maybe = Believed();
            foreach (int c in RecipeBook.CaseOrder(maybe[0], r.setups.Length))
                if (Lay(r, r.setups[c]) && maybe.All(m => Works(null, m))) return true;
            // 두 시각에 다 서는 자리가 없으면 하나로 찍는다
            RoundMods guess = maybe[maybe.Length > 1 ? dice.Next(maybe.Length) : 0];
            foreach (int c in RecipeBook.CaseOrder(guess, r.setups.Length))
                if (Lay(r, r.setups[c]) && Works(null, guess)) return true;
            Clear();
            return false;
        }

        /// <summary>
        /// 사람이 아는 환경. 게임은 첩보를 사지 않으면 전차가 이른지(0.5초 아니면 1초) 늦은지(1.5초 아니면 2초)만 알려 주고,
        /// 배치 중의 예측 빔도 전차를 빼고 보여 준다. 한 번 보고 되감은 뒤에는 안다. 파도는 바닥의 기울기로 보인다.
        /// </summary>
        RoundMods[] Believed()
        {
            RoundMods m = rc.Mods;
            if (m.env != EnvKind.Basement || rewound > 0 || rc.EnvIntelKnown) return new[] { m };
            RoundMods early = m, late = m;
            early.envT0 = rc.TramIsEarly ? 0.5f : 1.5f;
            late.envT0 = early.envT0 + 0.5f;
            return new[] { early, late };
        }

        bool Works(RampageRoll[] rolls, RoundMods mods) { return trial.Run(rc.Round, rc.boss, rc.layout.placed, rc.bag, rules, mods, rolls); }

        void Clear() { foreach (PlacedItem p in rc.layout.Snapshot()) rc.RemoveFromPan(p.uid); }

        ItemInstance Worn(Func<ItemInstance, bool> fits)
        {
            return rc.bag.items.Where(fits).OrderBy(i => i.Durability).FirstOrDefault();
        }

        static bool Has(ItemInstance it, string id, string core) { return it.data.id == id && (it.core == null ? null : it.core.data.id) == core; }

        bool Lay(Recipe r, Setup s)
        {
            Clear();
            var used = new HashSet<int>();
            bool Put(ItemInstance it, int col, int row, bool rotated)
            {
                if (it == null) return false;
                used.Add(it.uid);
                return rc.TryPlace(it.uid, col, row, rotated, 1, out _);
            }
            for (int i = 0; i < s.cores.Length; i++)
            {
                string core = RecipeBook.CoreIds[s.cores[i]];
                // 녹다 만 얼음 금괴는 무게를 믿을 수 없어 쓰지 않는다 (Wallet도 세지 않는다)
                if (!Put(Worn(x => Has(x, Shell, core) && !used.Contains(x.uid) && (s.cores[i] != 2 || x.Durability >= 2)), s.shape.col[i], s.shape.row[i], s.shape.rotated[i])) return false;
            }
            int sacks = 0;
            for (int i = 0; i < s.extras.Length; i++)
            {
                int col = s.shape.freeCol[i], row = s.shape.freeRow[i];
                Extra e = s.extras[i];
                if (e == Extra.None) continue;
                if (e == Extra.Cash || e == Extra.PartCash)
                {
                    if (!rc.TryPlace(Bag.CashUid(e == Extra.Cash ? sacks++ : rc.bag.cashG / rules.cashPerSlotG), col, row, false, 1, out _)) return false;
                    continue;
                }
                ItemInstance it = e == Extra.Gold ? Worn(x => x.data.kind == ItemKind.Compressed && !used.Contains(x.uid))
                    : Worn(x => Has(x, e == Extra.Lead ? PrototypeContent.Lead : Stage2Items.HollowWeight, e == Extra.HollowLead ? PrototypeContent.Lead : e == Extra.HollowHot ? Stage2Items.HotIron : null)
                        && !used.Contains(x.uid) && x.Durability >= 2);
                if (!Put(it, col, row, false)) return false;
            }
            if (s.hang > 0 && !Put(Worn(x => Has(x, Stage2Items.UnderWeight, null) && x.Durability >= 2), s.hang - 1, 1, false)) return false;
            return s.cloth < 0 || Put(Worn(x => Has(x, PrototypeContent.Cloth, null) && x.Durability >= 2), s.shape.clothAt[s.cloth].x, s.shape.clothAt[s.cloth].y, false);
        }

        /// <summary>놓은 것 가운데 하나를 다른 칸으로 옮긴다. miss면 도장 띠를 벗어나는 자리, 아니면 띠 안의 아무 자리.</summary>
        void Slip(bool miss)
        {
            PlacedItem[] before = rc.layout.Snapshot();
            var moves = new List<(int uid, int col, int row, bool rotated)>();
            foreach (PlacedItem p in before)
                for (int i = 0; p.cell.z >= 0 && i < 18; i++)
                {
                    int col = i / 6, row = i / 2 % 3;
                    bool rotated = i % 2 == 1;
                    if (!rc.TryMove(p.uid, col, row, rotated, 1, out _)) continue;
                    if (rc.layout.placed.Count == before.Length && rc.VisibleBars >= rc.Round.requiredBars && Works(rc.Rolls, rc.Mods) != miss) moves.Add((p.uid, col, row, rotated));
                    Clear();
                    foreach (PlacedItem q in before.OrderBy(q => q.cell.z)) rc.TryPlace(q.uid, q.cell.x, q.cell.y, q.rotated, q.walkDir, out _);
                }
            if (moves.Count == 0) return;
            var m = moves[dice.Next(moves.Count)];
            rc.TryMove(m.uid, m.col, m.row, m.rotated, 1, out _);
        }

        // ───────────── 판정과 정산 ─────────────

        void Judge()
        {
            DealResult r = rc.Result;
            int d = rc.DealNumber;
            if (!r.committed)
            {
                bool lost = r.outcome != DealOutcome.Success && r.outcome != DealOutcome.Forfeit;
                // 마지막 막의 되감기는 의심을 올리므로 쓰지 않는다
                if (lost && rc.CanRewind && rc.boss.rewindAdd == 0)
                {
                    Spend(1.2f);                                // 놀라서 누르기까지
                    rc.RequestRewind();
                    rewound++;
                    while (rc.State != DealState.Placement) Wait();
                    return;
                }
                while (rc.State == DealState.CollapseJudge && !r.committed) Wait();
            }
            if (r.committed) Committed?.Invoke(rc);
            if (r.outcome == DealOutcome.Success) log.deals[d] = DealEnd.Success;
            else if (r.outcome != DealOutcome.Forfeit) log.deals[d] = DealEnd.Failed;
            Say("R" + d + " " + log.deals[d] + ", 의심 +" + r.suspicionAdded + " → " + rc.Suspicion + ", " + rc.FundsG + "G" + (plan == null ? "" : " · " + plan.recipe));
            rewound = 0;
            while (rc.State == DealState.CollapseJudge) Wait();
        }

        void Settle()
        {
            SettlementResult s = rc.Settlement;
            log.fundsAtSettlement[s.actNumber] = rc.FundsG + (s.paid ? s.mandatoryG - s.fromStashG : 0);
            log.suspicionAtSettlement[s.actNumber] = s.suspicionBefore;
            log.unpaid[s.actNumber] = !s.paid;
            Say("── " + s.actNumber + "막 정산: " + s.mandatoryG + "G를 " + (s.paid ? "냈다" : "못 냈다") + ", 의심 " + s.suspicionBefore + " → " + s.suspicionAfter);
            Spend(style.readSettlement + PlayerStyle.Click);
            rc.ContinueAfterSettlement();
        }

        // ───────────── 정비 ─────────────

        double Worth(LootOption o)
        {
            switch (o.kind)
            {
                case LootKind.Coins: return o.amount;
                case LootKind.Ease: return o.amount * (rc.Suspicion >= 60 ? 14 : rc.Suspicion >= 30 ? 7 : 3);
                case LootKind.Mend: return rc.bag.items.Sum(i => i.CanRepair ? Math.Min(o.amount, i.data.maxDurability - i.durability) * i.data.priceG * 0.25 : 0);
                case LootKind.Rewind: return style.missFirst * 260 + 10;
            }
            ItemDef d = rc.FindDef(o.itemId);
            if (rules.bagSlots - rc.bag.SlotsUsed(rules) < d.bagSlots + 1) return 0;
            return Array.IndexOf(Staples, d.id) >= 0 ? d.priceG * 0.9 : 0;      // 쓸 줄 모르는 소품은 칸만 막는다
        }

        static readonly string[] Staples = { Shell, PrototypeContent.Lead, PrototypeContent.Ice, Stage2Items.HotIron, Stage2Items.UnderWeight, PrototypeContent.Cloth };

        void PickLoot()
        {
            int best = -1;
            double top = -1;
            for (int i = 0; i < rc.lootOffer.Count; i++)
            {
                double v = Worth(rc.lootOffer[i]) * (1 + (1 - style.lootSense) * (dice.NextDouble() - 0.5) * 2);
                if (v <= top || !rc.CanPickLoot(i, out _)) continue;
                top = v;
                best = i;
            }
            if (best >= 0) rc.TryPickLoot(best, out _);
        }

        bool Shop()
        {
            if (rc.MaintPhase == MaintenancePhase.Tidy)
            {
                foreach (ItemInstance it in rc.bag.items.ToList())
                    if (!it.data.countsAsBar && it.data.kind != ItemKind.Compressed && (it.Durability <= 1 || it.TraceTotal > 0)) rc.TryDiscard(it.uid);
                Spend(style.readLoot + PlayerStyle.Click);
                if (rc.MaintPhase == MaintenancePhase.Tidy) rc.ConfirmSearch();
                return true;
            }
            if (rc.MaintPhase == MaintenancePhase.SearchResult) { Wait(); return true; }
            int deal = rc.DealNumber + 1;
            log.fundsBeforeShop[deal] = rc.FundsG;
            if (rc.lootOffer.Count > 0 && Spend(style.readLoot + PlayerStyle.Click)) PickLoot();
            HashSet<string> half = new HashSet<string>(rc.fenceSlots.Where(f => !f.sold && f.discounted).Select(f => f.def.id));
            bool inTime = Spend(style.readShop) && Mend() && Unseal(deal, half);
            plan = inTime ? planner.Choose(rc, deal, half, SecLeft) : null;
            if (inTime && plan == null) MakeRoom(deal, half);
            if (inTime && plan == null)
            {
                bool bag = planner.OnlyBagIsShort(rc, deal, half);
                log.deals[deal] = bag ? DealEnd.BagFull : planner.OnlySuspicionIsShort(rc, deal, half) ? DealEnd.TooRisky : DealEnd.TooPoor;
                while (rc.CompressOffered && Spend(PlayerStyle.Click) && rc.TryCompress(out _)) { }
            }
            else if (inTime && !Carry(plan))
            {
                Say("   셈과 다르다: " + plan.recipe);
                log.unplaced++;
                log.deals[deal] = DealEnd.BagFull;
                plan = null;
            }
            // 배치를 포기했어도 주문 수량은 필요하다. 살 수 없을 때 같은 정비를 영원히 되풀이하지 않는다.
            while (rc.ShopOpen && rc.MissingNextBars > 0)
            {
                if (!Spend(PlayerStyle.Click)) break;
                if (BuyOne(Shell) || rc.TryStash(out _) || rc.TryCompress(out _)) continue;
                var spare = rc.bag.items.FirstOrDefault(it => (!it.data.countsAsBar || rc.IsSealedNext(it)) && rc.CanDiscardItem(it.uid));
                if (spare == null || !rc.TryDiscard(spare.uid)) return false;
            }
            if (rc.TabG > 0) log.tabs++;
            if (rc.State == DealState.Maintenance && Spend(PlayerStyle.Click)) return rc.NextDeal();
            // 60초가 다 되어 끌려 나갔다: 가방에 있는 것만으로 할 수 있는 거래를 한다
            log.lateShops++;
            plan = planner.Choose(rc, deal, null, 0f);
            log.deals[deal] = plan == null ? DealEnd.TooLate : DealEnd.NotReached;
            return true;
        }

        bool Mend()
        {
            foreach (ItemInstance it in rc.bag.items.ToList())
            {
                if (it.TraceTotal > 0) continue;
                string id = it.data.id;
                bool tool = it.durability == 1 && (id == PrototypeContent.Lead || id == Stage2Items.UnderWeight || id == Stage2Items.HotIron) && dice.NextDouble() < style.repairs && rc.FundsG > 250;
                bool bar = it.data.countsAsBar && it.Durability == 1 && dice.NextDouble() < 0.5 + style.repairs / 2;
                if (!tool && !bar || !rc.CanRepair(it.uid, out _)) continue;
                if (!Spend(PlayerStyle.Click + PlayerStyle.Point)) return false;        // 소품을 누르고 수리를 누른다
                rc.TryRepair(it.uid, out _);
            }
            return true;
        }

        /// <summary>악마의 봉인: 넉넉하면 뜯고, 빠듯해도 뜯어야만 거래를 할 수 있으면 뜯는다. 마지막 거래에서는 남은 빚이 먼저다.</summary>
        bool Unseal(int deal, HashSet<string> half)
        {
            int needed = deal < 20 ? planner.SealsInTheWay(rc, deal, half, SecLeft) : 0;
            for (; rc.CanUnseal(out _) && (needed > 0 || rc.FundsG >= rules.unsealPriceG + 650); needed--)
            {
                if (!Spend(PlayerStyle.Click)) return false;
                if (!rc.TryUnseal(out _)) break;
                log.unseals++;
            }
            return true;
        }

        /// <summary>돈이 있는데 칸이 없으면 안 쓰는 소품을 버리고 현금을 빼돌린다.</summary>
        void MakeRoom(int deal, HashSet<string> half)
        {
            Room room = planner.OnlyBagIsShort(rc, deal, half) ? planner.FindRoom(rc, deal, half, SecLeft) : null;
            if (room == null) return;
            foreach (int uid in room.discard) if (!Spend(2 * PlayerStyle.Click) || !rc.TryDiscard(uid)) return;
            for (int i = 0; i < room.stashes; i++) if (!Spend(PlayerStyle.Click) || !rc.TryStash(out _)) return;
            plan = planner.Choose(rc, deal, half, SecLeft);
        }

        /// <summary>정비에서 손을 놀릴 수 있는 남은 시간. 다음 거래를 누를 몫은 뺀다.</summary>
        float SecLeft { get { return rules.maintenanceSec - rc.StateTime - PlayerStyle.Click - 0.5f; } }

        bool BuyOne(string id)
        {
            int slot = -1;
            for (int i = 0; i < rc.fenceSlots.Count; i++)
            {
                FenceSlot f = rc.fenceSlots[i];
                if (!f.sold && !f.contraband && f.def.id == id && (slot < 0 || f.priceG < rc.fenceSlots[slot].priceG)) slot = i;
            }
            return slot >= 0 && rc.TryBuyFence(slot, out _) || rc.TryBuy(id, out _);
        }

        int CountOf(string id, string core, int durability = 1) { return rc.bag.items.Count(i => Has(i, id, core) && i.Durability >= durability); }

        /// <summary>금괴 속에 넣을 것을 고른다. 닳은 것부터, 접시에 따로 올릴 납은 남긴다.</summary>
        ItemInstance OwnCore(string id, Recipe r)
        {
            ItemInstance it = Worn(x => Has(x, id, null) && x.durability >= (id == PrototypeContent.Ice ? 2 : 1));
            if (it != null && id == PrototypeContent.Lead && it.durability >= 2 && CountOf(id, null, 2) <= r.lead) return null;
            return it;
        }

        /// <summary>계획대로 사고, 심고, 누른다. 채우기와 심기는 단추 하나가 한꺼번에 하므로 종류마다 한 번 누른 것으로 친다.</summary>
        bool Carry(Plan p)
        {
            Recipe r = p.recipe;
            var clicked = new HashSet<string>();
            bool Take(string id) { return Spend(clicked.Add(id) ? PlayerStyle.BuySec(id, 1) : PlayerStyle.BuySec(id, 2) - PlayerStyle.BuySec(id, 1)) && BuyOne(id); }
            bool Press() { for (int k = 0; k < p.press; k++) if (!Spend(PlayerStyle.Click) || !rc.TryCompress(out _)) return false; return true; }
            if (!p.pressLast && !Press()) return false;
            foreach (int k in Wallet.FillOrder)
            {
                string id = RecipeBook.CoreIds[k];
                while (CountOf(Shell, id, k == 2 ? 2 : 1) < r.bars[k])
                {
                    ItemInstance shell = EmptyShell(k), core = OwnCore(id, r);
                    if (shell == null || core == null) break;
                    if (!Plant(shell, core, clicked)) return false;
                }
            }
            foreach (int k in Wallet.FillOrder)
            {
                string id = RecipeBook.CoreIds[k];
                while (CountOf(Shell, id, k == 2 ? 2 : 1) < r.bars[k])
                {
                    ItemInstance core = OwnCore(id, r);
                    if (EmptyShell(k) == null && !Take(Shell)) return false;
                    if (core == null)
                    {
                        if (!Take(id)) return false;
                        core = rc.bag.items[rc.bag.items.Count - 1];
                    }
                    if (!Plant(EmptyShell(k), core, clicked)) return false;
                }
            }
            foreach (string id in new[] { Stage2Items.HotIron, PrototypeContent.Lead })
                while (CountOf(Stage2Items.HollowWeight, id, 2) < (id == PrototypeContent.Lead ? r.hollowLead : r.hollowHot))
                {
                    if (!Take(Stage2Items.HollowWeight)) return false;
                    ItemInstance weight = rc.bag.items[rc.bag.items.Count - 1];
                    if (!Take(id) || !Spend(PlayerStyle.Click) || !rc.TryCombine(weight.uid, rc.bag.items[rc.bag.items.Count - 1].uid, out _)) return false;
                }
            while (CountOf(Shell, null) < r.bars[0]) if (!Take(Shell)) return false;
            while (CountOf(PrototypeContent.Lead, null, 2) < r.lead) if (!Take(PrototypeContent.Lead)) return false;
            if (r.hang && CountOf(Stage2Items.UnderWeight, null, 2) == 0 && !Take(Stage2Items.UnderWeight)) return false;
            if (r.cloth && CountOf(PrototypeContent.Cloth, null, 2) == 0 && !Take(PrototypeContent.Cloth)) return false;
            return !p.pressLast || Press();
        }

        /// <summary>심을 빈 틀. 거의 닳은 틀에 얼음을 심으면 얼음 금괴도 거의 닳은 것이 된다.</summary>
        ItemInstance EmptyShell(int core) { return Worn(x => Has(x, Shell, null) && (core != 2 || x.Durability >= 2)); }

        /// <summary>금괴 속에 심는다. 납은 "납 심기" 단추 하나로 다 되고, 나머지는 금괴와 소품을 하나씩 누른다.</summary>
        bool Plant(ItemInstance shell, ItemInstance core, HashSet<string> clicked)
        {
            string id = core.data.id;
            if (!Spend(clicked.Add("심기 " + id) ? PlayerStyle.PlantSec(id, 1) : PlayerStyle.PlantSec(id, 2) - PlayerStyle.PlantSec(id, 1))) return false;
            return rc.TryCombine(shell.uid, core.uid, out _);
        }
    }
}
