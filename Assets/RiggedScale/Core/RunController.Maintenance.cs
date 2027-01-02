using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>장물아비 진열의 한 칸 (2단계 명세 3.4).</summary>
    public sealed class FenceSlot
    {
        public ItemDef def;
        public int priceG;
        public bool discounted;     // 6칸 중 무작위 3칸이 50% 할인 (올림)
        public bool contraband;     // 밀수품 칸: 할인하지 않는다
        public bool sold;
    }

    /// <summary>가방 수색의 결과 (2단계 명세 2.6의 1회차 약식 수색).</summary>
    public sealed class SearchReport
    {
        public int line;                    // 0~2 행, 3~5 열
        public bool lineWasKnown;           // 첩보로 미리 알았다
        public int score;                   // 열린 칸의 점수 합
        public bool passed;                 // 0점: 의심 −20
        public int suspicionChange;
        public int suspicionAfter;
        public int seizedCashG;
        public bool busted;
        public bool inspector;              // 감찰관의 전체 수색 (두 줄)
        public int mask;                    // 감찰관이 연 줄 (비트)
        public int knownMask;               // 그중 미리 안 줄
        public bool arrested;               // 2점 이상: 체포
        public readonly List<string> seizedNames = new List<string>();
    }

    /// <summary>정비 안의 순서: 예고된 수색이 있으면 정리 15초 → 수색 결과 → 60초 정비.</summary>
    public enum MaintenancePhase { Open, Tidy, SearchResult }

    /// <summary>
    /// 정비 사건 3종의 본래 규칙 (2단계 명세 3.4): 장물아비 진열, 첩보 상인과 수색 예고, 현금 압축.
    /// 가방 수색은 1회차의 약식 규칙이다 (한 줄 3칸, 체포 없음).
    /// </summary>
    public sealed partial class RunController
    {
        public const int NoLine = -1;

        public MaintenancePhase MaintPhase { get; private set; }
        public readonly List<FenceSlot> fenceSlots = new List<FenceSlot>();
        public bool IntelOffered { get; private set; }
        public bool IntelBought { get; private set; }
        public int IntelPriceG { get; private set; }
        public bool CompressOffered { get; private set; }

        /// <summary>수색 예고가 걸려 있다: 다음 정비가 시작될 때 가방을 뒤진다.</summary>
        public bool SearchNoticed { get { return pendingLine != NoLine; } }

        /// <summary>예고된 수색이 열 줄. 첩보를 사지 않았으면 모른다 (NoLine).</summary>
        public int SearchNoticeLine { get { return pendingKnown ? pendingLine : NoLine; } }

        /// <summary>지금 정리 중인 수색이 열 줄. 첩보로 알았을 때만.</summary>
        public int TidyLine { get { return MaintPhase == MaintenancePhase.Tidy && tidyKnown ? tidyLine : NoLine; } }

        public SearchReport LastSearch { get; private set; }

        int pendingLine = NoLine;       // 예고만 된 수색
        bool pendingKnown;
        int tidyLine = NoLine;          // 이번 정비 시작에 실행하는 수색
        bool tidyKnown;

        /// <summary>정비의 상점과 도구를 쓸 수 있는가. 수색 정리 중에는 자리 바꾸기와 버리기만 된다.</summary>
        public bool ShopOpen { get { return State == DealState.Maintenance && MaintPhase == MaintenancePhase.Open; } }

        /// <summary>이 정비의 진열이 속한 액트 (1부터). 정산 뒤의 정비는 다음 액트다.</summary>
        public int StockActNumber { get { return ActIndex + 1 + (actAdvancePending ? 1 : 0); } }

        /// <summary>현금과 압축 금괴를 합친, 지금 낼 수 있는 돈.</summary>
        public int FundsG { get { return bag.cashG + bag.CompressedValueG; } }

        void ResetMaintenanceState()
        {
            fenceSlots.Clear();
            IntelOffered = IntelBought = CompressOffered = false;
            IntelPriceG = 0;
            pendingLine = tidyLine = NoLine;
            pendingKnown = tidyKnown = false;
            LastSearch = null;
            MaintPhase = MaintenancePhase.Open;
        }

        void EnterMaintenance(MaintenanceEvent ev, bool alsoIntel)
        {
            CurrentEvent = ev;
            CashDiscardedG = 0;
            Intel = null;
            LastSearch = null;

            // 지난 정비에서 예고된 수색은 이번 정비가 시작될 때 실행한다
            tidyLine = pendingLine;
            tidyKnown = pendingKnown;
            pendingLine = NoLine;
            pendingKnown = false;

            bool hasNextDeal = actAdvancePending || !IsLastRoundOfAct || !IsLastAct;
            IntelOffered = (ev == MaintenanceEvent.Intel || alsoIntel) && hasNextDeal;
            IntelBought = false;
            IntelPriceG = rules.intelPricePerActG * StockActNumber;
            // 현금 압축: 각 액트의 두 번째 거래 직후
            CompressOffered = rules.cashCompression && RoundIndex == 1 && !actAdvancePending;

            var rng = new XorShift32(unchecked(runSeed * 0x9E3779B1u ^ ((uint)(DealNumber * 2 + (actAdvancePending ? 1 : 0)) * 0x85EBCA77u)));
            BuildFenceStock(ev == MaintenanceEvent.FenceHalfPrice, ref rng);

            // 수색 예고: 첩보 상인이 온 정비에서 확률로 걸린다 (1회차 40%)
            // 2회차부터는 25%이고, 다음 정비에 감찰관이 오는 자리에서는 걸리지 않는다
            float noticeRoll = rng.NextFloat() * 100f;
            int noticeLine = (int)(rng.NextUInt() % 6u);
            bool inspectorNext = InspectorDueThisAct && !actAdvancePending && RoundIndex == boss.rounds.Length - 2;
            int noticePercent = Cycle >= 2 ? rules.searchNoticePercentLater : rules.searchNoticePercent;
            if (IntelOffered && !inspectorNext && noticeRoll < noticePercent) pendingLine = noticeLine;
            NoticeInspectorIfDue();

            MaintPhase = tidyLine != NoLine ? MaintenancePhase.Tidy : MaintenancePhase.Open;
            if (MaintPhase == MaintenancePhase.Open) RefreshLoot();
            SetState(DealState.Maintenance);
        }

        /// <summary>
        /// 장물아비 진열: 파는 소품 중 6칸을 뽑고 그중 3칸을 반값(올림)으로 한다.
        /// 밀수품 칸은 액트별 확률로 하나 붙는다 (액트 1은 0%, 2는 30%, 3은 40%, 4는 50%, 5는 60%).
        /// </summary>
        void BuildFenceStock(bool fence, ref XorShift32 rng)
        {
            fenceSlots.Clear();
            if (!fence) return;
            var pool = new List<ItemDef>();
            var smuggled = new List<ItemDef>();
            int act = StockActNumber;
            for (int i = 0; i < catalog.Length; i++)
            {
                ItemDef d = catalog[i];
                if (!d.sold) continue;
                if (!d.contraband) pool.Add(d);
                else if (d.firstAct <= act) smuggled.Add(d);
            }
            int n = Math.Min(rules.fenceSlotCount, pool.Count);
            for (int i = 0; i < n; i++)
            {
                int j = i + (int)(rng.NextUInt() % (uint)(pool.Count - i));
                ItemDef t = pool[i]; pool[i] = pool[j]; pool[j] = t;
                fenceSlots.Add(new FenceSlot { def = pool[i], priceG = pool[i].priceG });
            }
            // 할인 칸: n칸 중 3칸
            int discounts = Math.Min(rules.fenceDiscountSlots, n);
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            for (int i = 0; i < discounts; i++)
            {
                int j = i + (int)(rng.NextUInt() % (uint)(n - i));
                int t = order[i]; order[i] = order[j]; order[j] = t;
                FenceSlot s = fenceSlots[order[i]];
                s.discounted = true;
                s.priceG = Money.CeilPercent(s.def.priceG, 100 - rules.fenceDiscountPercent);
            }
            // 밀수품 칸. 주사위는 늘 굴려서 뒤의 난수가 가방과 무관하게 한다
            int[] chance = rules.fenceContrabandPercent;
            int percent = chance == null || chance.Length == 0 ? 0 : chance[Math.Min(act, chance.Length) - 1];
            float roll = rng.NextFloat();
            uint pick = rng.NextUInt();
            if (smuggled.Count > 0 && roll * 100f < percent)
            {
                ItemDef d = smuggled[(int)(pick % (uint)smuggled.Count)];
                fenceSlots.Add(new FenceSlot { def = d, priceG = d.priceG, contraband = true });
            }
            // 3회차: 액트 5의 R18 뒤 장물아비에 C4가 확정으로 나온다 (2단계 명세 3.3)
            if (TrueEndingOn && IsLastAct && !actAdvancePending && RoundIndex == rules.c4FenceRoundIndex)
            {
                ItemDef c4 = FindDef(Stage2Items.C4);
                if (c4 == null) return;
                fenceSlots.Add(new FenceSlot { def = c4, priceG = c4.priceG, contraband = true });
                // Buying the last two pieces must be a decision, even when the
                // previous four random draws contained no shot. Keep every draw,
                // discount, price, bag constraint and contraband check intact.
                ItemDef shot = FindDef(Stage2Items.LeadShot);
                if (shot == null) return;
                int left = Math.Min(rules.endingLeadShots, 2);
                foreach (FenceSlot slot in fenceSlots) if (slot.def.id == shot.id) left--;
                for (int i = 0; i < left; i++)
                    fenceSlots.Add(new FenceSlot { def = shot, priceG = shot.priceG, contraband = true });
            }
        }

        // ───────────── 돈 내기 ─────────────

        /// <summary>
        /// price를 내고 def를 가방에 넣을 수 있는가. 현금이 모자라면 압축 금괴를 1,000G 단위로 풀어 낸다고 보고,
        /// 그 뒤의 가방 칸과 무게를 본다. def가 null이면 물건이 늘지 않는 지불(수리, 첩보)이다.
        /// </summary>
        bool CanPay(int price, ItemDef def, out string reason, bool onTab = false)
        {
            int cash = bag.cashG;
            int slots = bag.ItemSlots;
            float weight = bag.ItemWeightKg;
            for (int i = 0; i < bag.items.Count && cash < price; i++)
            {
                ItemInstance it = bag.items[i];
                if (!Bag.IsUnpackable(it)) continue;
                cash += it.CashValueG;
                slots -= it.data.bagSlots;
                weight -= it.BagMassKg;
            }
            if (cash < price)
            {
                // 모자란 값은 외상으로 단다: 가진 돈을 다 낸 뒤에만
                if (!onTab || price - cash > TabLeftG) { reason = !onTab || TabG == 0 ? "현금 부족" : TabLeftG > 0 ? "외상은 " + TabLeftG + "G까지 남았다" : "외상도 한도까지 찼다"; return false; }
                cash = price;
            }
            bool unpacked = slots != bag.ItemSlots;
            if (def != null)
            {
                int cashAfter = cash - price;
                if (slots + def.bagSlots + Bag.CashSlots(cashAfter, rules) > rules.bagSlots) { reason = "빈칸 없음"; return false; }
                if (weight + def.massKg + cashAfter / (float)rules.cashPerSlotG > rules.bagMaxKg + 1e-4f) { reason = rules.bagMaxKg + " kg 초과"; return false; }
            }
            else if (unpacked)
            {
                // 물건이 늘지 않는 지불(수리, 첩보)이라도 압축 금괴를 풀면 거스름이 생긴다. 넣을 칸이 없으면 거부한다
                int change = cash - price;
                if (slots + Bag.CashSlots(change, rules) > rules.bagSlots || weight + change / (float)rules.cashPerSlotG > rules.bagMaxKg + 1e-4f)
                { reason = "압축 금괴를 풀면 거스름 " + change + "G를 넣을 칸이 없다"; return false; }
            }
            reason = null;
            return true;
        }

        /// <summary>돈을 낸다. 현금이 모자라면 압축 금괴를 풀어 거스름을 현금으로 받는다.</summary>
        void Pay(int price)
        {
            while (bag.cashG < price && bag.UnpackOneGold()) { }
            int lack = Math.Max(0, price - bag.cashG);
            TabG += lack;
            bag.cashG -= price - lack;
        }

        // ───────────── 장물아비 ─────────────

        public bool CanBuyFence(int slot, out string reason)
        {
            if (!ShopOpen || !FenceOpen) { reason = "장물아비가 없다"; return false; }
            if (slot < 0 || slot >= fenceSlots.Count) { reason = "없는 칸"; return false; }
            FenceSlot s = fenceSlots[slot];
            if (s.sold) { reason = "이미 팔렸다"; return false; }
            return CanPay(s.priceG, s.def, out reason, true);
        }

        public bool TryBuyFence(int slot, out string reason)
        {
            if (!CanBuyFence(slot, out reason)) return false;
            FenceSlot s = fenceSlots[slot];
            Pay(s.priceG);
            bag.Add(s.def);
            s.sold = true;
            Did(MaintAction.Buy);
            return true;
        }

        // ───────────── 첩보 ─────────────

        public bool CanBuyIntel(out string reason)
        {
            if (!ShopOpen || !IntelOffered) { reason = "첩보 상인이 없다"; return false; }
            if (IntelBought) { reason = "이미 샀다"; return false; }
            return CanPay(IntelPriceG, null, out reason);
        }

        /// <summary>
        /// 첩보를 산다 (60G × 액트 번호). 다음 거래의 보스 추, 카운터, 전차 시각과 파도 위상,
        /// 예고된 수색이 있으면 열 줄까지 알려 준다.
        /// </summary>
        public bool TryBuyIntel(out string reason)
        {
            if (!CanBuyIntel(out reason)) return false;
            IntelInfo info = BuildIntel();
            if (info == null) { reason = "다음 거래가 없다"; return false; }
            Pay(IntelPriceG);
            IntelBought = true;
            if (pendingLine != NoLine)
            {
                info.searchLine = pendingLine;
                pendingKnown = true;
            }
            if (inspectorMask != 0 && !actAdvancePending)
            {
                inspectorKnownMask = inspectorMask;     // 감찰관의 두 줄을 다 안다
                info.inspectorMask = inspectorMask;
            }
            Intel = info;
            Did(MaintAction.Intel);
            return true;
        }

        // ───────────── 현금 압축 ─────────────

        public bool CanCompress(out string reason)
        {
            if (!ShopOpen || !CompressOffered) { reason = "압축기가 없다"; return false; }
            int unit = Bag.CompressedGoldDef.cashValueG;
            if (bag.cashG < unit) { reason = "현금 " + unit + "G가 필요하다"; return false; }
            float after = bag.WeightKg(rules) - unit / (float)rules.cashPerSlotG + Bag.CompressedGoldDef.massKg;
            if (after > rules.bagMaxKg + 1e-4f) { reason = rules.bagMaxKg + " kg 초과"; return false; }
            reason = null;
            return true;
        }

        /// <summary>현금 1,000G(2칸, 2 kg)를 압축 금괴 1칸 3 kg으로 바꾼다. 수수료 없음, 한 정비에 여러 번.</summary>
        public bool TryCompress(out string reason)
        {
            if (!CanCompress(out reason)) return false;
            bag.cashG -= Bag.CompressedGoldDef.cashValueG;
            bag.Add(Bag.CompressedGoldDef);
            Did(MaintAction.Compress);
            return true;
        }

        // ───────────── 가방 정리 ─────────────

        bool CanTidy { get { return State == DealState.Maintenance && MaintPhase != MaintenancePhase.SearchResult; } }

        /// <summary>수색 전 정리 15초인가. 이때는 자리 바꾸기와 버리기만 된다 (2단계 명세 2.6).</summary>
        public bool CanDiscard { get { return State == DealState.Maintenance && MaintPhase == MaintenancePhase.Tidy; } }

        /// <summary>가방 안에서 자리를 바꾼다. 정비 중에는 언제나 되고, 수색 정리 15초 동안에도 된다. 수색 결과 화면에서는 안 된다.</summary>
        public bool TryMoveInBag(int uid, int newIndex)
        {
            if (!CanTidy) return false;
            ItemInstance it = bag.Find(uid);
            if (it == null) return false;
            if (newIndex < 0) newIndex = 0;
            if (newIndex >= bag.items.Count) newIndex = bag.items.Count - 1;
            bag.items.Remove(it);
            bag.items.Insert(newIndex, it);
            return true;
        }

        /// <summary>
        /// 이 소품을 버릴 수 있는가: 수색 전 정리에서는 무엇이든, 정비에서는 돈인 압축 금괴만 빼고.
        /// 소품을 파는 길이 없어서, 버리지 못하면 쓸데없어진 소품과 봉인된 금괴가 칸을 끝까지 막고 새 금괴를 살 자리가 없어진다.
        /// </summary>
        public bool CanDiscardItem(int uid)
        {
            if (CanDiscard) return true;
            ItemInstance it = ShopOpen ? bag.Find(uid) : null;
            return it != null && !Bag.IsUnpackable(it);
        }

        /// <summary>악마가 봉인해 남은 거래 내내 쓸 수 없는 소품인가. 봉인은 접시에 올리는 것만 막으므로, 정비에서 쓰는 도구는 봉인돼도 쓸 수 있다.</summary>
        public bool IsSealedNext(ItemInstance it) { return it != null && it.data.placeable && (it.Tags & NextSealedTags) != ItemTag.None; }

        /// <summary>소품을 버린다. 되돌릴 수 없다.</summary>
        public bool TryDiscard(int uid)
        {
            if (!CanDiscardItem(uid) || !bag.Remove(uid)) return false;
            Did(MaintAction.Discard);
            return true;
        }

        // ───────────── 가방 수색 ─────────────

        /// <summary>그 가방 칸(0~8)이 줄에 들어가는가. 줄 0~2는 행, 3~5는 열.</summary>
        public static bool SlotInLine(int line, int slot)
        {
            if (slot < 0 || slot >= 9 || line < 0 || line > 5) return false;
            return line < 3 ? slot / 3 == line : slot % 3 == line - 3;
        }

        /// <summary>소품이 차지한 첫 가방 칸. 목록 순서대로 채우고 현금 자루는 그 뒤에 온다. 없으면 -1.</summary>
        public int BagSlotOf(int uid)
        {
            int slot = 0;
            for (int i = 0; i < bag.items.Count; i++)
            {
                if (bag.items[i].uid == uid) return slot;
                slot += bag.items[i].data.bagSlots;
            }
            return -1;
        }

        /// <summary>소품(2칸짜리는 두 칸 중 하나라도)이 그 줄에 걸쳐 있는가.</summary>
        public bool ItemInLine(int uid, int line)
        {
            int start = BagSlotOf(uid);
            ItemInstance it = bag.Find(uid);
            if (start < 0 || it == null) return false;
            for (int k = 0; k < it.data.bagSlots; k++)
                if (SlotInLine(line, start + k)) return true;
            return false;
        }

        /// <summary>수색 점수: 흔적(속 아이템 포함) + 밀수품 1개당 2. 틀 속에 숨겨도 그대로다.</summary>
        public int SearchScoreOf(ItemInstance it)
        {
            int score = it.TraceTotal;
            if (it.data.contraband) score += rules.searchContrabandScore;
            if (it.core != null && it.core.data.contraband) score += rules.searchContrabandScore;
            if (it.core2 != null && it.core2.data.contraband) score += rules.searchContrabandScore;
            return score;
        }

        /// <summary>그 줄을 지금 열면 나올 점수. 정리하는 동안 화면이 보여 준다.</summary>
        public int SearchScoreOfLine(int line)
        {
            bool cashScored;
            return ScoreLine(line, null, out cashScored);
        }

        int ScoreLine(int line, List<ItemInstance> scoring, out bool cashScored)
        {
            return ScoreMask(1 << line, scoring, out cashScored);
        }

        /// <summary>mask의 줄들을 열었을 때의 점수. 두 줄이 겹치는 칸은 한 번만 센다.</summary>
        int ScoreMask(int mask, List<ItemInstance> scoring, out bool cashScored)
        {
            int score = 0, slot = 0;
            for (int i = 0; i < bag.items.Count; i++)
            {
                ItemInstance it = bag.items[i];
                bool inLine = false;
                for (int k = 0; k < it.data.bagSlots; k++)
                    if (SlotInMask(mask, slot + k)) inLine = true;
                slot += it.data.bagSlots;
                if (!inLine) continue;
                int s = SearchScoreOf(it);
                score += s;
                if (s > 0 && scoring != null) scoring.Add(it);
            }
            // 현금이 4칸 이상이고 열린 칸에 현금 칸이 있으면 +1
            int cashSlots = Bag.CashSlots(bag.cashG, rules);
            cashScored = false;
            if (cashSlots >= rules.searchCashSlots)
                for (int k = 0; k < cashSlots; k++)
                    if (SlotInMask(mask, slot + k)) cashScored = true;
            if (cashScored) score++;
            return score;
        }

        /// <summary>정리를 끝내고 수색을 받거나, 수색 결과를 확인하고 정비를 연다.</summary>
        public bool ConfirmSearch()
        {
            if (State != DealState.Maintenance) return false;
            if (MaintPhase == MaintenancePhase.Tidy) { RunSearch(); return true; }
            if (MaintPhase == MaintenancePhase.SearchResult) { OpenMaintenance(); return true; }
            return false;
        }

        /// <summary>디버그: 다음 정비의 수색을 예고한다. known이면 줄을 아는 것으로 친다. 테스트와 스크린샷 모드가 쓴다.</summary>
        public void DebugNoticeSearch(int line, bool known)
        {
            if (line < 0 || line > 5) return;
            pendingLine = line;
            pendingKnown = known;
        }

        void OpenMaintenance()
        {
            MaintPhase = MaintenancePhase.Open;
            stateTimer = 0f;        // 60초는 수색이 끝난 뒤에 시작한다
            RefreshLoot();
        }

        /// <summary>
        /// 1회차의 약식 수색: 한 줄(3칸)을 연다. 0점이면 의심 −20, 1점 이상이면 점수가 나온 소품을 압수하고
        /// (현금이면 500G) 의심 +25. 체포는 없다.
        /// </summary>
        void RunSearch()
        {
            if (tidyInspector) { RunInspectorSearch(); return; }
            var rep = new SearchReport { line = tidyLine, lineWasKnown = tidyKnown };
            var scoring = new List<ItemInstance>();
            bool cashScored;
            rep.score = ScoreLine(tidyLine, scoring, out cashScored);
            if (rep.score == 0)
            {
                rep.passed = true;
                rep.suspicionChange = -Math.Min(rules.searchPassRelief, Suspicion);
            }
            else
            {
                for (int i = 0; i < scoring.Count; i++)
                {
                    rep.seizedNames.Add(scoring[i].DisplayName);
                    bag.Remove(scoring[i].uid);
                }
                if (cashScored)
                {
                    rep.seizedCashG = Math.Min(rules.cashPerSlotG, bag.cashG);
                    bag.cashG -= rep.seizedCashG;
                }
                rep.suspicionChange = Math.Min(rules.searchFailAdd, 100 - Suspicion);
            }
            // Bag inspection can still confiscate goods. A random search
            // never convicts a player or secretly adds to the next bill.
            if (Table != null && rep.suspicionChange > 0) rep.suspicionChange = 0;
            Suspicion += rep.suspicionChange;
            rep.suspicionAfter = Suspicion;
            rep.busted = Table == null && Suspicion >= 100;
            LastSearch = rep;
            tidyLine = NoLine;
            tidyKnown = false;
            Emit("가방 수색: 줄 " + rep.line + ", 점수 " + rep.score + ", 의심 " + rep.suspicionChange.ToString("+0;-0") + " → " + Suspicion + "%");
            if (rep.busted)
            {
                RunOverReason = "의심 100%: 가방 수색에서 적발";
                SetState(DealState.RunOver);
                return;
            }
            MaintPhase = MaintenancePhase.SearchResult;
            stateTimer = 0f;
        }

        /// <summary>시간이 끝났을 때 필수 금괴가 모자랐다. 보충한 뒤에는 직접 출발한다.</summary>
        public bool WaitingForStock { get { return ShopOpen && stateTimer >= rules.maintenanceSec; } }

        void TickMaintenance(float dt)
        {
            if (WaitingForStock) return;
            stateTimer += dt;
            switch (MaintPhase)
            {
                case MaintenancePhase.Tidy:
                    if (stateTimer >= rules.searchTidySec) RunSearch();
                    break;
                case MaintenancePhase.SearchResult:
                    if (stateTimer >= rules.searchResultSec) OpenMaintenance();
                    break;
                default:
                    if (stateTimer >= rules.maintenanceSec)
                    {
                        stateTimer = rules.maintenanceSec;
                        TakeCoinsLoot();
                        EndMaintenance();
                    }
                    break;
            }
        }
    }
}
