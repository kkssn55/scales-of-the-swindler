using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>정비에서 한 일. 화면이 소리와 번쩍임을 고른다.</summary>
    public enum MaintAction { None, Buy, Intel, Repair, Compress, Combine, Hollow, Polish, PolishWasted, Discard, Loot, Stash, Unseal }

    /// <summary>
    /// 보상: 등급, 재주, 기세(연속 성사), 전리품, 수법 장부, 한 판의 성적.
    /// 판정과 지급, 의심은 바꾸지 않는다. 등급과 재주는 도장이 찍히는 순간에 정해지고(성사는 되감을 수 없다),
    /// 기세와 전리품은 커밋에서 확정한다.
    /// </summary>
    public sealed partial class RunController
    {
        /// <summary>연달아 성사한 거래 수. 포기로는 끊기지 않고, 들키거나 무너지면 0이 된다.</summary>
        public int Streak { get; private set; }
        public readonly RunSummary Summary = new RunSummary();

        /// <summary>장부에 적힌 수법. 런을 시작하기 전에 저장된 진행(MetaProgress)에서 채워 준다.</summary>
        public Combo KnownCombos { get; set; }

        /// <summary>이 거래의 배치에 쓴 시간. 되감아도 돌려받지 않는다.</summary>
        public float PlacementSec { get { return State == DealState.Placement ? placementBase + stateTimer : placementBase; } }
        /// <summary>빠른 손의 남은 정도: 배치를 시작할 때 1, 20초가 지나면 0.</summary>
        public float SwiftLeft { get { return Math.Max(0f, 1f - PlacementSec / Rewards.SwiftSec); } }

        /// <summary>이 막의 빚을 받아 갈 보스. 정산 뒤의 정비에서는 이미 다음 보스다.</summary>
        BossDef Collector { get { return actAdvancePending ? NextBoss : boss; } }

        /// <summary>이 막이 끝날 때 빚을 전부 갚아야 하는가.</summary>
        public bool DueIsAll { get { return Collector.fullRepay; } }

        /// <summary>이 막에서 앞으로 돈을 벌 수 있는 거래 수. 값을 받기 전이면 지금 거래도 센다.</summary>
        public int DealsLeftInAct
        {
            get
            {
                if (actAdvancePending) return Collector.rounds.Length;
                bool done = State == DealState.Maintenance || State == DealState.ActSettlement
                    || (State == DealState.CollapseJudge && Result != null && Result.committed);
                return boss.rounds.Length - RoundIndex - (done ? 1 : 0);
            }
        }

        /// <summary>
        /// 이 막이 끝날 때 내야 할 돈: 이자가 붙은 빚의 25%, 마지막 보스는 전액. 정산 뒤의 정비에서는 다음 막의 것이다.
        /// </summary>
        public int DueG
        {
            get
            {
                int grown = DebtG + Money.CeilPercent(DebtG, rules.compoundPercent);
                return (DueIsAll ? grown : Money.CeilPercent(grown, rules.mandatoryPercent)) + TabG;
            }
        }
        float placementBase;

        /// <summary>성사한 뒤 정비에서 고르는 전리품 (세 장 가운데 하나). 다음 거래가 시작되면 사라진다.</summary>
        public readonly List<LootOption> lootOffer = new List<LootOption>(3);
        public bool LootOpen { get { return ShopOpen && lootOffer.Count > 0; } }

        /// <summary>이 거래에 처음 받은 되감기 횟수 (전리품으로 하나 늘 수 있다).</summary>
        public int RewindsThisDeal { get; private set; }
        int bonusRewinds;

        /// <summary>정비에서 한 일의 수와 마지막 것.</summary>
        public int MaintActions { get; private set; }
        public MaintAction LastMaintAction { get; private set; }

        void Did(MaintAction action)
        {
            MaintActions++;
            LastMaintAction = action;
        }

        /// <summary>이 거래 뒤에 거래가 더 있는가. 마지막 보스의 마지막 거래 뒤에는 없다.</summary>
        public bool HasNextDeal { get { return NextBoss != null; } }

        /// <summary>다음 거래. 액트의 끝이면 다음 보스의 첫 거래다. HasNextDeal이 false면 빈 값이다.</summary>
        public RoundDef NextRound
        {
            get
            {
                BossDef next = NextBoss;
                if (next == null) return default(RoundDef);
                return next.rounds[next == boss && !actAdvancePending ? RoundIndex + 1 : 0];
            }
        }

        /// <summary>다음 거래의 보스. 없으면 null.</summary>
        public BossDef NextBoss
        {
            get
            {
                if (!actAdvancePending && RoundIndex + 1 < boss.rounds.Length) return boss;
                return ActIndex + 1 < acts.Length ? acts[ActIndex + 1] : null;
            }
        }

        /// <summary>다음 거래에서 봉인될 태그: 악마의 막 안이면 지금의 봉인, 악마를 만나기 직전이면 시작 봉인.</summary>
        public ItemTag NextSealedTags
        {
            get
            {
                BossDef next = NextBoss;
                if (next == null) return ItemTag.None;
                if (!actAdvancePending && RoundIndex + 1 < boss.rounds.Length) return memory.sealedTags;
                return next.counter.kind == CounterKind.SealTopTwoTags ? memory.TopTags(next.counter.sealCount) : ItemTag.None;
            }
        }

        /// <summary>올릴 수 있는 금괴의 수 (대형 틀은 2개). 거래 뒤에는 다음 거래를, 그 밖에는 지금 거래를 본다. 봉인된 금괴는 뺀다.</summary>
        public int BarsReady { get { return BarsWithout(State == DealState.Maintenance ? NextSealedTags : Mods.sealedTags); } }

        /// <summary>정비 중 다음 주문에 실제로 쓸 수 있는 금괴만 센다. 봉인, 조합, 수색 뒤에도 다시 계산한다.</summary>
        public int MissingNextBars
        {
            get { return State == DealState.Maintenance && HasNextDeal ? Math.Max(0, NextRound.requiredBars - BarsReady) : 0; }
        }

        int BarsWithout(ItemTag seals)
        {
            int n = 0;
            for (int i = 0; i < bag.items.Count; i++)
                if ((bag.items[i].Tags & seals) == ItemTag.None) n += bag.items[i].data.Bars;
            return n;
        }

        void ResetRewards()
        {
            Streak = 0;
            bonusRewinds = 0;
            MaintActions = 0;
            LastMaintAction = MaintAction.None;
            Summary.Reset();
            lootOffer.Clear();
            StashG = 0;
        }

        // ───────────── 빼돌리기와 봉인 뜯기: 뒷막에서 돈을 쓸 곳 ─────────────

        /// <summary>빼돌린 돈. 가게에서는 못 쓰고, 정산에서 모자란 만큼만 메운다. 압수되지 않고 끝까지 남은 것이 진짜 벌이다.</summary>
        public int StashG { get; private set; }

        /// <summary>
        /// 현금 한 자루를 빼돌릴 수 있는가. 돈은 가방 칸을 먹어서, 뒷막의 부자는 금괴를 살 칸이 없다.
        /// </summary>
        public bool CanStash(out string reason)
        {
            if (!ShopOpen || StockActNumber < rules.stashFromAct) { reason = "아직 빼돌릴 길이 없다"; return false; }
            if (TabG > 0) { reason = "외상부터 갚아야 한다"; return false; }
            return CanPay(rules.stashUnitG, null, out reason);
        }

        /// <summary>현금 한 자루(500G)를 빼돌린다. 가방이 한 칸 비고 점수가 오른다.</summary>
        public bool TryStash(out string reason)
        {
            if (!CanStash(out reason)) return false;
            Pay(rules.stashUnitG);
            StashG += rules.stashUnitG;
            Summary.points += rules.stashPoints;
            Did(MaintAction.Stash);
            return true;
        }

        /// <summary>돈으로 뜯을 봉인: 가장 많이 쓴 태그부터. 없으면 None.</summary>
        public ItemTag SealToBreak { get { return MostUsed(NextSealedTags); } }

        /// <summary>tags 가운데 이 판에서 가장 많이 쓴 태그 하나. 비었으면 None.</summary>
        public ItemTag MostUsed(ItemTag tags)
        {
            ItemTag best = ItemTag.None;
            for (int bit = 0, most = -1; bit < memory.dealsInRun.Length; bit++)
            {
                if ((tags & (ItemTag)(1 << bit)) == ItemTag.None || memory.dealsInRun[bit] <= most) continue;
                most = memory.dealsInRun[bit];
                best = (ItemTag)(1 << bit);
            }
            return best;
        }

        public bool CanUnseal(out string reason)
        {
            if (!ShopOpen || SealToBreak == ItemTag.None) { reason = "뜯을 봉인이 없다"; return false; }
            return CanPay(rules.unsealPriceG, null, out reason, true);
        }

        /// <summary>악마에게 값을 치르고 봉인 하나를 뜯는다. 뜯은 태그는 이 막에서 다시 봉인되지 않는다.</summary>
        public bool TryUnseal(out string reason)
        {
            if (!CanUnseal(out reason)) return false;
            ItemTag tag = SealToBreak;
            Pay(rules.unsealPriceG);
            memory.freedTags |= tag;
            memory.sealedTags &= ~tag;
            if (Intel != null) Intel.sealedTags = NextSealedTags;      // 먼저 산 첩보도 새로 적는다
            Did(MaintAction.Unseal);
            return true;
        }

        /// <summary>도장이 찍힌 순간에 보여 줄 것. 실패에는 아깝게 모자란 정도만 남는다.</summary>
        void JudgeRewards(DealResult r)
        {
            r.worstDeg = recorder.Count > 0 ? Rewards.WorstDeg(r) : 0f;
            r.grade = Rewards.Grade(r.outcome, r.worstDeg, ToleranceDeg, Mods.env);
            if (r.outcome == DealOutcome.Unlevel)
            {
                r.missDeg = Math.Max(0f, r.worstDeg - ToleranceDeg);
                r.nearMiss = r.missDeg <= Rewards.NearMissDeg;
            }
            if (r.outcome != DealOutcome.Success) return;
            r.sleightG = PocketG;
            r.newBossCoin = r.sleightG == DoubleG && (BossCoin.Mask(boss.id) & ~BossCoins) != 0;
            r.payoutDueG = Table != null ? Table.Value : PromisedGold + r.sleightG;
            r.combos = Combos.Find(layout, bag);
            r.newCombos = r.combos & ~KnownCombos;
            if (r.newCombos != Combo.None) r.feats |= DealFeat.NewCombo;

            // 보스가 가져갈 금괴의 겉무게와 진짜 무게
            float owed = 0f, given = 0f;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                ItemInstance it = bag.Find(layout.placed[i].uid);
                if (it == null || !model.IsBarVisible(it.uid, ClothStripped)) continue;
                owed += it.data.declaredMassKg;
                given += it.BagMassKg;
            }
            r.swindledKg = Math.Max(0f, owed - given);
            if (owed > 0f && r.swindledKg * 100f >= owed * Rewards.BigSwindlePercent) r.feats |= DealFeat.BigSwindle;
            if (r.maxAbsDeg >= boss.collapseDeg * Rewards.NearCollapseRatio) r.feats |= DealFeat.NearCollapse;
            if (r.worstDeg > ToleranceDeg * Rewards.HairlineRatio) r.feats |= DealFeat.Hairline;
            if (RewindLeft < RewindsThisDeal) r.feats |= DealFeat.RewindSave;
            if (placementBase <= Rewards.SwiftSec) r.feats |= DealFeat.Swift;
            for (int s = Math.Max(0, StampStartStep - Rewards.LateReturnSteps); s < StampStartStep && s < recorder.Count; s++)
                if (Math.Abs(recorder.ThetaAt(s)) > ToleranceDeg) { r.feats |= DealFeat.LateReturn; break; }
        }

        void CommitRewards(DealResult r)
        {
            lootOffer.Clear();
            Summary.deals++;
            if (r.outcome != DealOutcome.Success)
            {
                if (r.outcome != DealOutcome.Forfeit) Streak = 0;
                r.streak = Streak;
                return;
            }
            if (r.suspicionAdded == 0) r.feats |= DealFeat.Clean;
            KnownCombos |= r.combos;
            if (r.newBossCoin) BossCoins |= BossCoin.Mask(boss.id);
            Streak++;
            r.streak = Streak;
            r.lootScore = Rewards.LootScore(r.grade, r.feats, Streak);

            Summary.wins++;
            Summary.grades[(int)r.grade]++;
            Summary.points += Rewards.Points(r.grade, r.feats);
            Summary.combosFound += Combos.CountOf(r.newCombos);
            Summary.swindledKg += r.swindledKg;
            Summary.totalPayoutG += r.payoutG;
            Summary.bestPayoutG = Math.Max(Summary.bestPayoutG, r.payoutG);
            Summary.bestStreak = Math.Max(Summary.bestStreak, Streak);
            if (HasNextDeal && !r.busted) RollLoot(r);
        }

        // ───────────── 전리품 ─────────────

        static readonly int[] LootCoinPercent = { 10, 15, 25 }, LootEase = { 8, 14, 24 }, LootItemCapG = { 90, 150, 260 };

        /// <summary>의심이 이만큼 찼으면 셋째 장은 언제나 의심을 던다: 성사한 사람이 돈과 목숨 사이에서 고르게 한다.</summary>
        const int EaseSureAt = 40;

        /// <summary>
        /// 전리품 세 장: 덤으로 받는 돈, 공짜 소품, 그리고 의심이나 손질이나 되감기 가운데 지금 쓸모 있는 것.
        /// 가방이나 다른 난수와 따로 굴려서, 전리품을 고르든 말든 뒤의 진열과 폭주는 같다.
        /// </summary>
        void RollLoot(DealResult r)
        {
            var g = new XorShift32(unchecked(runSeed * 0x9E3779B1u ^ ((uint)DealNumber * 0x85EBCA6Bu) ^ 0x10075EEDu));
            g.NextUInt();
            int tier = RollTier(ref g, r.lootScore);
            lootOffer.Add(new LootOption { kind = LootKind.Coins, tier = tier, amount = Math.Max(10, (r.payoutG - r.sleightG) * LootCoinPercent[tier] / 100) });
            tier = RollTier(ref g, r.lootScore);
            AddItemLoot(ref g, tier, null);

            tier = RollTier(ref g, r.lootScore);
            float pick = g.NextFloat();
            bool worn = AnyWorn();
            bool ease = Suspicion >= 5;
            if (Suspicion >= EaseSureAt) lootOffer.Add(new LootOption { kind = LootKind.Ease, tier = tier, amount = Math.Min(LootEase[tier], Suspicion) });
            else if (tier >= 1 && (pick < 0.34f || !ease && !worn)) lootOffer.Add(new LootOption { kind = LootKind.Rewind, tier = tier, amount = 1 });
            else if (ease && (pick < 0.75f || !worn)) lootOffer.Add(new LootOption { kind = LootKind.Ease, tier = tier, amount = Math.Min(LootEase[tier], Suspicion) });
            else if (worn) lootOffer.Add(new LootOption { kind = LootKind.Mend, tier = tier, amount = tier >= 2 ? 2 : 1 });
            else AddItemLoot(ref g, tier, lootOffer[lootOffer.Count - 1].itemId);
        }

        static int RollTier(ref XorShift32 g, int score)
        {
            int jackpot, rare;
            Rewards.LootOdds(score, out jackpot, out rare);
            float roll = g.NextFloat() * 100f;
            return roll < jackpot ? 2 : (roll < jackpot + rare ? 1 : 0);
        }

        /// <summary>등급에 맞는 값의 소품 한 장. 대박이면 넷에 하나는 그 막에 풀린 밀수품이다.</summary>
        void AddItemLoot(ref XorShift32 g, int tier, string except)
        {
            bool smuggled = tier >= 2 && ActIndex >= 1 && g.NextUInt() % 4u == 0;
            for (int pass = smuggled ? 0 : 1; pass < 2; pass++)
            {
                ItemDef best = null, dearest = null;
                int seen = 0, cap = LootItemCapG[tier];
                for (int i = 0; i < catalog.Length; i++)
                {
                    ItemDef d = catalog[i];
                    if (!d.sold || d.id == except || d.contraband != (pass == 0)) continue;
                    if (pass == 1 && d.priceG <= cap && (dearest == null || d.priceG > dearest.priceG)) dearest = d;
                    if (pass == 0 ? d.firstAct > ActIndex + 1 : d.priceG > cap || d.priceG * 3 < cap) continue;
                    seen++;
                    if (g.NextFloat() * seen < 1f) best = d;
                }
                if (best == null) best = dearest;       // 소품이 적은 판(1단계, 데모)에는 등급에 맞는 값이 없을 수 있다
                if (best == null) continue;
                lootOffer.Add(new LootOption { kind = LootKind.Item, itemId = best.id, tier = tier, amount = 1, contraband = best.contraband });
                return;
            }
        }

        /// <summary>
        /// 전리품을 펼치기 직전: 정산이나 수색을 지나며 헛것이 된 카드를 되감기 +1로 바꾼다
        /// (의심이 0이 됐거나, 닳은 소품을 압수당했을 때). 남은 의심보다 많이 덜어 준다고 적지도 않는다.
        /// </summary>
        void RefreshLoot()
        {
            for (int i = 0; i < lootOffer.Count; i++)
            {
                LootOption o = lootOffer[i];
                bool idle = o.kind == LootKind.Ease ? Suspicion <= 0 : o.kind == LootKind.Mend && !AnyWorn();
                if (idle) { o.kind = LootKind.Rewind; o.amount = 1; }
                else if (o.kind == LootKind.Ease) o.amount = Math.Min(o.amount, Suspicion);
                lootOffer[i] = o;
            }
        }

        bool AnyWorn()
        {
            for (int i = 0; i < bag.items.Count; i++) if (CanMend(bag.items[i])) return true;
            return false;
        }

        /// <summary>겉과 속을 따로 손질한다: 성한 쪽은 최대를 넘지 않는다.</summary>
        static void Mend(ItemInstance part, int amount)
        {
            if (part != null) part.durability = Math.Max(part.durability, Math.Min(part.data.maxDurability, part.durability + amount));
        }

        static bool CanMend(ItemInstance it) { return !it.IsContraband && !it.data.noWear && it.CanRepair; }

        public bool CanPickLoot(int index, out string reason)
        {
            reason = null;
            if (!LootOpen || index < 0 || index >= lootOffer.Count) { reason = "고를 전리품이 없다"; return false; }
            LootOption o = lootOffer[index];
            if (o.kind != LootKind.Item) return true;
            ItemDef d = FindDef(o.itemId);
            if (d == null) { reason = "없는 소품이다"; return false; }
            return CanPay(0, d, out reason);        // 값은 0이지만 가방의 칸과 무게는 본다
        }

        /// <summary>고르지 않은 채 정비 시간이 다 됐다: 전리품을 통째로 잃지 않게 덤으로 받는 돈을 챙긴다.</summary>
        void TakeCoinsLoot()
        {
            if (bag.Overflowing(rules)) return;     // 받아도 그대로 버려질 돈이다
            string why;
            for (int i = 0; LootOpen && i < lootOffer.Count; i++)
                if (lootOffer[i].kind == LootKind.Coins) TryPickLoot(i, out why);
        }

        /// <summary>전리품 하나를 고른다. 나머지는 사라진다.</summary>
        public bool TryPickLoot(int index, out string reason)
        {
            if (!CanPickLoot(index, out reason)) return false;
            LootOption o = lootOffer[index];
            switch (o.kind)
            {
                case LootKind.Coins: bag.cashG += o.amount; break;
                case LootKind.Item: bag.Add(FindDef(o.itemId)); break;
                case LootKind.Ease: Suspicion = Math.Max(0, Suspicion - o.amount); break;
                case LootKind.Rewind: bonusRewinds += o.amount; break;
                case LootKind.Mend:
                    for (int i = 0; i < bag.items.Count; i++)
                    {
                        ItemInstance it = bag.items[i];
                        if (!CanMend(it)) continue;
                        Mend(it, o.amount);
                        Mend(it.core, o.amount);
                        Mend(it.core2, o.amount);
                    }
                    break;
            }
            lootOffer.Clear();
            Did(MaintAction.Loot);
            return true;
        }
    }
}
