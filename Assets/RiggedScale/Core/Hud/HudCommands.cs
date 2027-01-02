using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>
    /// 화면의 단추가 하는 일 가운데 규칙만 건드리는 것. 끌기, 소리, 새 판, 리플레이처럼 장치가 필요한 일은 화면을 띄운 쪽(PrototypeGame)이 한다.
    /// 거절당하면 까닭을 화면에 띄운다 (HudView.Say).
    /// </summary>
    public static class HudCommands
    {
        /// <summary>HudAct.Timer의 b: part * 4 + 아래의 하나. part는 0이면 겉 소품, 1과 2는 속.</summary>
        public const int EarlierOn = 0, LaterOn = 1, EarlierOff = 2, LaterOff = 3;

        /// <summary>단추 하나를 실행한다. 규칙으로 할 수 있는 일이면 true (거절당했어도).</summary>
        public static bool Run(HudView v, HudHit hit)
        {
            RunController rc = v.rc;
            string why = null;
            if (rc?.Table?.Held==true && !v.paused && hit.act!=HudAct.Pause && hit.act!=HudAct.Resume &&
                hit.act!=HudAct.Testimony && hit.act!=HudAct.WriteStory && hit.act!=HudAct.ResumeDeal) return true;
            if (v.coinBook && hit.act != HudAct.CloseCoins && hit.act != HudAct.PickCoin) return true;
            switch (hit.act)
            {
                case HudAct.CoinBook:
                    if (!v.demo && !v.unfocused && (v.paused || (v.route && rc.FinalFate != Fate.None)))
                    {
                        v.coinFocus = System.Math.Max(0, BossCoin.Index(rc.boss.id));
                        v.coinBook = true;
                    }
                    return true;
                case HudAct.PickCoin:
                    if (v.coinBook && hit.a >= 0 && hit.a < BossCoin.Count) v.coinFocus = hit.a;
                    return true;
                case HudAct.CloseCoins: v.coinBook = false; return true;
                case HudAct.Route:
                    if (rc.FinalFate == Fate.None || v.demo) return true;
                    v.route = v.routeSeen = true;
                    v.focusFate = rc.FinalFate;
                    return true;
                case HudAct.InspectFate:
                    if (v.route && hit.a >= 1 && hit.a <= 4) v.focusFate = (Fate)hit.a;
                    return true;
                case HudAct.CloseRoute: v.route = false; return true;
                case HudAct.PanView: v.TogglePanView(); return true;
                case HudAct.PlaceCell:
                    if (v.drag == null || !v.drag.Carried) return true;
                    if (!v.drag.CanDropAt(hit.a, hit.b, out _, out why) || !v.drag.DropAt(hit.a, hit.b, out why))
                        v.Say(why, true);
                    return true;
                case HudAct.TurnItem:
                    if (v.drag != null && v.drag.Carried && v.drag.Def != null)
                    {
                        if (v.drag.Def.CanRotate) v.drag.Rotate();
                        else if (v.drag.Def.HasDirection) v.drag.FlipWalkDir();
                    }
                    return true;
                case HudAct.ReturnItem: if (v.drag != null) v.drag.DropOnBag(); return true;
                case HudAct.PutBack: if (v.drag != null) v.drag.Cancel(); return true;
                case HudAct.ResumeDeal:
                    if (hit.on && !v.paused && !v.unfocused && !v.atDoor && !v.voicePanel) rc.Table?.ContinueDeal();
                    return true;
                case HudAct.Testimony:
                case HudAct.TrickCard:
                case HudAct.Muffle:
                case HudAct.StopScale:
                case HudAct.EditOffer:
                    if (!hit.on || rc.Table == null || v.paused || v.unfocused || v.atDoor || v.voicePanel ||
                        (v.drag != null && v.drag.Active)) return true;
                    if (hit.act == HudAct.Testimony) rc.Table.Say(hit.a);
                    else if (hit.act == HudAct.TrickCard) rc.Table.Play((Animal)hit.a);
                    else if (hit.act == HudAct.Muffle) rc.Table.Respond((Mask)hit.a);
                    else if (hit.act == HudAct.StopScale) rc.Table.Stop();
                    else if (rc.State == DealState.Placement)
                    {
                        v.editOffer = !(v.editOffer || v.panZoom);
                        v.ResetPanView();
                    }
                    return true;
                case HudAct.Skip: rc.SkipIntro(); return true;
                case HudAct.Bell: v.Refused(rc.RingBell(out why), why); return true;
                case HudAct.Forfeit: rc.Forfeit(); return true;
                case HudAct.Detonate: v.Refused(rc.Detonate(out why), why); return true;
                case HudAct.Rewind: rc.RequestRewind(); return true;
                case HudAct.Distract:
                    if (hit.on && !v.paused && !v.unfocused && !v.atDoor) rc.TryDistract();
                    return true;
                case HudAct.SkipFall: rc.SkipFall(); return true;
                case HudAct.ResetRush:
                case HudAct.Assist:
                    if (v.drag != null && v.drag.Active) v.drag.Cancel();
                    if (hit.act == HudAct.ResetRush) rc.ResetRushLayout();
                    else if (rc.AssistRush()) v.panZoom = true;
                    return true;
                case HudAct.Sleight:
                    if (hit.on && !v.paused && !v.unfocused && !v.atDoor) rc.TrySleight();
                    return true;
                case HudAct.Confirm: rc.ConfirmResult(); return true;

                // 직군
                case HudAct.ThrowItem: v.throwUid = v.throwUid == hit.a ? 0 : hit.a; return true;
                case HudAct.ThrowCell: v.throwCol = hit.a; v.throwRow = hit.b; return true;
                case HudAct.ThrowTime: v.throwT = V3.Clamp(v.throwT + hit.a * rc.rules.throwTimeUnitSec, 0f, rc.rules.throwTimeMaxSec); return true;
                case HudAct.PlanThrow:
                    if (rc.TryPlanThrow(v.throwUid, v.throwCol, v.throwRow, v.throwT, out why)) v.throwUid = 0;
                    else v.Say(why, true);
                    return true;
                case HudAct.CancelThrow: rc.CancelThrow(); return true;
                case HudAct.PlanBurn: v.Refused(rc.TryPlanBurn(hit.a, out why), why); return true;
                case HudAct.CancelBurn: rc.CancelBurn(); return true;

                // 정비
                case HudAct.Select: v.selected = v.selected == hit.a ? 0 : hit.a; return true;
                case HudAct.Repair: v.Refused(rc.TryRepair(hit.a, out why), why); return true;
                case HudAct.RepairAll: RepairAll(v); return true;
                case HudAct.Hollow:
                    if (rc.TryHollow(hit.a, out why)) v.Say("속을 팠다. 되돌릴 수 없다", false);
                    else v.Say(why, true);
                    return true;
                case HudAct.Polish:
                {
                    bool worked;
                    if (!rc.TryPolish(hit.a, out worked, out why)) v.Say(why, true);
                    else v.Say(worked ? "흔적을 하나 지웠다" : "광택제가 듣지 않았다. 이 소품에는 다시 못 쓴다", !worked);
                    return true;
                }
                case HudAct.Combine:
                    if (!rc.TryCombine(hit.a, hit.b, out why)) v.Say(why, true);
                    else if (rc.bag.Find(hit.a) != null && rc.bag.Find(hit.a).CoreCount >= rc.bag.Find(hit.a).Slots) v.selected = 0;
                    return true;
                case HudAct.FillAll: FillAll(rc, hit.id); return true;
                case HudAct.Discard: rc.TryDiscard(hit.a); if (v.selected == hit.a) v.selected = 0; return true;
                case HudAct.MoveSlot: rc.TryMoveInBag(hit.a, hit.b); return true;
                case HudAct.Timer: SetTimer(v, hit.a, hit.b); return true;
                case HudAct.Buy: v.Refused(rc.TryBuy(hit.id, out why), why); return true;
                case HudAct.BuyFence: v.Refused(rc.TryBuyFence(hit.a, out why), why); return true;
                case HudAct.Restock: Restock(v, hit.id); return true;
                case HudAct.Intel: v.Refused(rc.TryBuyIntel(out why), why); return true;
                case HudAct.Compress: v.Refused(rc.TryCompress(out why), why); return true;
                case HudAct.Stash: v.Refused(rc.TryStash(out why), why); return true;
                case HudAct.Unseal: v.Refused(rc.TryUnseal(out why), why); return true;
                case HudAct.Loot: v.Refused(rc.TryPickLoot(hit.a, out why), why); return true;
                case HudAct.Tab: v.tab = hit.a; v.page = hit.b; return true;
                case HudAct.Search: rc.ConfirmSearch(); v.selected = 0; return true;
                case HudAct.NextDeal:
                    if (rc.NextDeal()) v.selected = 0;
                    else if (rc.MissingNextBars > 0) v.Say(StockHint(rc), true);
                    return true;
                case HudAct.Continue: rc.ContinueAfterSettlement(); return true;
                case HudAct.Cycle: v.nextCycle = hit.a; return true;
                case HudAct.Job: v.nextJob = (JobKind)hit.a; return true;
                default: return false;
            }
        }

        /// <summary>
        /// Space가 지금 하는 일. 판정이 막 나왔거나 되감을 수 있는 동안에는 넘기지 않는다 (되감기를 놓치지 않게): 그때는 Enter가 넘긴다.
        /// 전리품이 놓여 있으면 고르기 전에는 다음 거래로 가지 않는다.
        /// </summary>
        public static HudAct Primary(HudView v, bool enter = false)
        {
            RunController rc = v.rc;
            if (v.atDoor) return HudAct.Enter;
            var t=rc.Table;
            if (t!=null)
            {
                if (t.Resuming) return enter ? HudAct.ResumeDeal : HudAct.None;
                if (t.HasQuestion && !t.Sending && (t.Asking || !v.editOffer && !v.panZoom))
                    return t.Typed ? HudAct.WriteStory : HudAct.None;
                if (t.Held) return HudAct.None;
            }
            if (rc.InFall) return HudAct.SkipFall;
            if (rc.Rush != null && rc.Rush.Settled)
                return rc.StateTime < .5f ? HudAct.None : rc.Rush.Lost ? HudAct.Again : rc.Rush.Cleared ? HudAct.Door : HudAct.Bank;
            if (v.coinBook) return HudAct.CloseCoins;
            if (v.route) return HudAct.CloseRoute;
            switch (rc.State)
            {
                case DealState.DealIntro: return HudAct.Skip;
                case DealState.Placement:
                    return rc.Table != null && (v.editOffer || v.panZoom) ? HudAct.EditOffer : HudAct.Bell;
                case DealState.Countdown: return rc.Table != null && rc.Table.CanStop ? HudAct.StopScale : HudAct.None;
                case DealState.CollapseJudge:
                    if (rc.Table != null && rc.StateTime < VerdictGuardSec) return HudAct.None;
                    if (enter) return HudAct.Confirm;
                    if (rc.StateTime < VerdictGuardSec) return HudAct.None;
                    if (!rc.CanRewind) return HudAct.Confirm;
                    v.Say("R 되감기 · Enter 넘기기", false);
                    return HudAct.None;
                case DealState.Maintenance:
                    if (rc.MaintPhase != MaintenancePhase.Open) return enter || rc.StateTime > VerdictGuardSec ? HudAct.Search : HudAct.None;
                    if (rc.StateTime < VerdictGuardSec) return HudAct.None;
                    // 전리품은 넘어가면 사라진다. 어느 글쇠로도 모르고 버릴 수 없다
                    if (rc.LootOpen) { v.Say("전리품부터 고른다. 1 · 2 · 3", false); return HudAct.None; }
                    if (rc.MissingNextBars > 0) { v.Say(StockHint(rc), true); return HudAct.None; }
                    return HudAct.NextDeal;
                case DealState.ActSettlement:
                    if (rc.StateTime < SettlementGuardSec) return HudAct.None;
                    return rc.CanContinueAfterSettlement ? HudAct.Continue : HudAct.NewRun;
                case DealState.RunOver: return rc.StateTime < SettlementGuardSec ? HudAct.None : HudAct.NewRun;
                case DealState.TrueEnding: return rc.EndingReached && rc.StateTime > SettlementGuardSec ? HudAct.NewRun : HudAct.None;
                default: return HudAct.None;
            }
        }

        public const float VerdictGuardSec = 0.35f;     // 화면이 바뀐 직후의 연타는 받지 않는다
        public const float SettlementGuardSec = 0.8f;

        // ───── 한 번에 하는 정비 ─────

        /// <summary>고칠 수 있는 소품의 수와 다 고치는 값. 닳은 순서로 고친다.</summary>
        public static int RepairCost(RunController rc, out int costG)
        {
            int n = 0;
            costG = 0;
            for (int i = 0; i < rc.bag.items.Count; i++)
            {
                ItemInstance it = rc.bag.items[i];
                if (it.IsContraband || it.data.noWear || !it.CanRepair) continue;
                n++;
                costG += it.RepairCostG;
            }
            return n;
        }

        static readonly List<ItemInstance> worn = new List<ItemInstance>();

        /// <summary>한 칸씩 고친다: 곧 부서질 것부터. 돈이 모자라면 거기까지.</summary>
        public static void RepairAll(HudView v)
        {
            RunController rc = v.rc;
            string why = null;
            worn.Clear();
            for (int i = 0; i < rc.bag.items.Count; i++)
            {
                ItemInstance it = rc.bag.items[i];
                if (!it.IsContraband && !it.data.noWear && it.CanRepair) worn.Add(it);
            }
            worn.Sort((a, b) => a.Durability != b.Durability ? a.Durability.CompareTo(b.Durability) : a.uid.CompareTo(b.uid));
            int done = 0;
            for (int i = 0; i < worn.Count; i++) if (rc.TryRepair(worn[i].uid, out why)) done++;
            worn.Clear();
            if (done == 0 && why != null) v.Say(why, true);
        }

        /// <summary>다음 거래에 올릴 수 있는 금괴(큰 것은 2개, 봉인된 것은 뺀다)와 그 속의 빈칸. 심으면 봉인될 속은 세지 않는다.</summary>
        public static void CountBars(RunController rc, out int bars, out int hollows)
        {
            bars = rc.BarsReady;
            hollows = 0;
            if ((rc.NextSealedTags & ItemTag.Hollow) != ItemTag.None) return;
            for (int i = 0; i < rc.bag.items.Count; i++)
            {
                ItemInstance it = rc.bag.items[i];
                if (it.data.countsAsBar) hollows += Math.Max(0, it.Slots - it.CoreCount);
            }
        }

        // 외상까지 다 쓴 경우 빈칸을 만들어도 살 수 없다. 같은 거래의 시작점으로 돌아갈 길을 둔다.
        public static bool NeedsRetry(RunController rc)
        {
            if (!rc.ShopOpen || rc.LootOpen || rc.MissingNextBars == 0) return false;
            ItemDef gold = rc.FindDef(PrototypeContent.FakeGold);
            return gold != null && rc.FundsG + rc.TabLeftG < rc.PriceOf(gold);
        }

        public static string StockHelp(RunController rc)
        {
            if (rc.CanBuy(PrototypeContent.FakeGold, out _)) return "금괴 채우기";
            if (NeedsRetry(rc)) return "구입 자금 부족";
            if (rc.CanStash(out _)) return "현금 빼돌리기";
            if (rc.CanCompress(out _)) return "금 압축";
            return "가방 자리 비우기";
        }

        internal static string StockHint(RunController rc) { return "금괴 " + rc.MissingNextBars + "개 부족 · " + StockHelp(rc); }

        static int CountLoose(RunController rc, string id)
        {
            int n = 0;
            for (int i = 0; i < rc.bag.items.Count; i++) if (rc.bag.items[i].data.id == id && rc.bag.items[i].CoreCount == 0 && !rc.bag.items[i].hollowed) n++;
            return n;
        }

        /// <summary>
        /// 다음 거래에 모자란 수: 금괴는 요구 수량까지, 납은 비어 있는 금괴 속을 다 채울 만큼. 다음 거래가 없으면 0.
        /// </summary>
        public static int Missing(RunController rc, string id)
        {
            if (!rc.HasNextDeal) return 0;
            if (id == PrototypeContent.FakeGold) return rc.MissingNextBars;
            CountBars(rc, out _, out int hollows);
            if (id == PrototypeContent.Lead) return Math.Max(0, hollows - CountLoose(rc, id));
            return 0;
        }

        /// <summary>모자란 만큼 한 번에 산다. 돈이나 가방이 모자라면 거기까지.</summary>
        public static void Restock(HudView v, string id)
        {
            RunController rc = v.rc;
            string why = null;
            int want = Missing(rc, id), got = 0;
            while (got < want && rc.TryBuy(id, out why)) got++;
            if (got < want && why != null) v.Say(why, true);
        }

        /// <summary>빈 금괴 속에 그 소품(납)을 하나씩 심는다.</summary>
        public static int FillAll(RunController rc, string id)
        {
            int done = 0;
            if (CanFill(rc, id) <= 0) return 0;         // 심으면 봉인되는 때에는 심지 않는다
            for (int guard = 0; guard < 32; guard++)
            {
                ItemInstance shell = null, core = null;
                for (int i = 0; i < rc.bag.items.Count && shell == null; i++)
                {
                    ItemInstance it = rc.bag.items[i];
                    if (!it.data.countsAsBar || it.Slots <= it.CoreCount) continue;
                    for (int k = 0; k < rc.bag.items.Count; k++)
                    {
                        if (rc.bag.items[k].data.id != id || !it.CanInsertCore(rc.bag.items[k])) continue;
                        shell = it;
                        core = rc.bag.items[k];
                        break;
                    }
                }
                string why;
                if (shell == null || !rc.TryCombine(shell.uid, core.uid, out why)) return done;
                done++;
            }
            return done;
        }

        /// <summary>지금 심을 수 있는 수 (빈 속과 남은 소품 가운데 적은 쪽).</summary>
        public static int CanFill(RunController rc, string id)
        {
            int bars, hollows;
            CountBars(rc, out bars, out hollows);
            return Math.Min(hollows, CountLoose(rc, id));
        }

        static void SetTimer(HudView v, int uid, int code)
        {
            ItemInstance it = v.rc.bag.Find(uid), part = it == null ? null : code / 4 == 0 ? it : it.CoreAt(code / 4 - 1);
            if (part == null) return;
            float t = part.Timer, t2 = part.Timer2, unit = v.rc.TimerUnitSec;
            switch (code % 4)
            {
                case EarlierOn: t -= unit; break;
                case LaterOn: t += unit; break;
                case EarlierOff: t2 -= unit; break;
                default: t2 += unit; break;
            }
            string why;
            v.Refused(v.rc.TrySetTimer(uid, code / 4, t, t2, out why), why);
        }
    }
}
