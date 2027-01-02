using System;
using System.Runtime.CompilerServices;
using RiggedScale.Core;

/// <summary>정비 화면의 순간들: 전리품, 진열, 장물아비, 고른 소품, 첩보.</summary>
static class ShopMoments
{
    [ModuleInitializer]
    internal static void Add()
    {
        GameView.Moments["loot"] = () => { RunController rc = Moments.Shop(); rc.Tick(1.2f); return rc; };
        GameView.Moments["loothot"] = () =>
        {
            RunController rc = Rich(1);
            rc.lootOffer.Clear();
            rc.lootOffer.Add(new LootOption { kind = LootKind.Rewind, tier = 1, amount = 1 });
            rc.lootOffer.Add(new LootOption { kind = LootKind.Item, itemId = Stage2Items.Ghost, tier = 2, amount = 1, contraband = true });
            rc.lootOffer.Add(new LootOption { kind = LootKind.Mend, tier = 0, amount = 1 });
            Over(0.5f, 0.45f);
            return rc;
        };
        GameView.Moments["store"] = () => { RunController rc = Moments.Shop(); Pick(rc); rc.Tick(1.2f); return rc; };
        GameView.Moments["fence"] = () =>
        {
            // 셋째 막의 장물아비: 밀수품과 팔린 칸
            RunController rc = Rich(2);
            Pick(rc);
            string why;
            for (int i = 0; i < rc.fenceSlots.Count; i++) if (rc.fenceSlots[i].discounted && rc.TryBuyFence(i, out why)) break;
            Over(0.66f, 0.55f);
            return rc;
        };
        GameView.Moments["chosen"] = () =>
        {
            // 전자석을 심은 금괴와 드릴
            RunController rc = Moments.Shop();
            Pick(rc);
            rc.bag.items.Clear();
            string why;
            ItemInstance shell = rc.bag.Add(rc.FindDef(Stage2Items.BigGold)), core = rc.bag.Add(rc.FindDef(Stage2Items.Electromagnet));
            rc.TryCombine(shell.uid, core.uid, out why);
            shell.durability = 1;
            rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
            rc.bag.Add(rc.FindDef(Stage2Items.Drill));
            rc.bag.Add(rc.FindDef(PrototypeContent.FakeGold));
            GameView.Touch = (v, hud) => v.selected = shell.uid;
            return rc;
        };
        GameView.Moments["intel"] = () =>
        {
            // 둘째 막: 전차 시각과 수색할 줄까지 알았다. 마지막 10초
            RunController rc = Rich(1, 1);
            Informed(rc);
            rc.Tick(52f);
            return rc;
        };
        GameView.Moments["ship"] = () =>
        {
            // 셋째 막의 첩보와 고른 소품
            RunController rc = Rich(2, 0);
            Informed(rc);
            ItemInstance it = rc.bag.items[0];
            rc.bag.Add(rc.FindDef(Stage2Items.Polish));
            it.trace = 2;
            GameView.Touch = (v, hud) => v.selected = it.uid;
            return rc;
        };
        GameView.Moments["jackpot"] = () =>
        {
            RunController rc = Rich(1);
            while (rc.bag.SlotsUsed(rc.rules) < rc.rules.bagSlots) rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
            rc.lootOffer.Clear();
            rc.lootOffer.Add(new LootOption { kind = LootKind.Coins, tier = 2, amount = 165 });
            rc.lootOffer.Add(new LootOption { kind = LootKind.Item, itemId = Stage2Items.FalseBase, tier = 1, amount = 1 });
            rc.lootOffer.Add(new LootOption { kind = LootKind.Ease, tier = 2, amount = 12 });
            return rc;
        };
        // 현금이 넘쳐 칸이 열세 개가 된 악마의 거래: 좁은 칸에서 눈금과 무게가 겹치지 않는가
        GameView.Moments["crowded"] = () =>
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), 7u, null);
            rc.StartRun();
            rc.DebugJumpToAct(4);
            for (int i = 0; i < 80 && rc.State != DealState.Placement; i++) rc.Tick(0.1f);
            rc.Tick(1f);
            foreach (string id in new[] { Stage2Items.HotIron, Stage2Items.DryIce }) rc.bag.Add(rc.FindDef(id));
            rc.bag.Add(rc.FindDef(PrototypeContent.Magnet)).durability = 1;       // 폭주 딱지도 본다
            rc.bag.cashG = 1700;
            string why;
            foreach (ItemInstance it in rc.bag.items) if (it.data.id == PrototypeContent.FakeGold && rc.TryPlace(it.uid, 2, 0, false, 1, out why)) break;
            return rc;
        };
        // 전리품을 고른 바로 뒤: 말이 상점 칸을 덮지 않는가
        GameView.Moments["taken"] = () =>
        {
            RunController rc = Moments.Shop();
            Pick(rc);
            GameView.Touch = (v, hud) => v.maintAt = v.clock - 0.3f;
            return rc;
        };
        GameView.Moments["bought"] = () =>
        {
            RunController rc = Moments.Shop();
            Pick(rc);
            string why;
            rc.TryBuy(PrototypeContent.CoinRoll, out why);
            GameView.Touch = (v, hud) => v.maintAt = v.clock - 0.12f;
            return rc;
        };
    }

    static void Informed(RunController rc)
    {
        Pick(rc);
        rc.DebugNoticeSearch(1, false);
        string why;
        rc.bag.cashG = 900;
        if (!rc.TryBuyIntel(out why)) Console.WriteLine("[game] 첩보를 못 샀다: " + why);
    }

    static void Over(float x, float y) { GameView.Touch = (v, hud) => { v.mouseX = v.w * x; v.mouseY = v.h * y; }; }

    static void Pick(RunController rc) { string why; if (rc.LootOpen) rc.TryPickLoot(0, out why); }

    /// <summary>그 막의 deal번째 거래 뒤 정비 (장물아비는 1, 첩보는 2). 거래는 포기로 넘긴다.</summary>
    static RunController Rich(int act, int deal = 1)
    {
        RunController rc = GameView.Fresh();
        rc.DebugJumpToAct(act);
        for (int i = 0; i < 40; i++)
        {
            GameView.RunUntil(rc, () => rc.State == DealState.Placement || rc.State == DealState.Maintenance);
            if (rc.State == DealState.Maintenance && rc.RoundIndex == deal && rc.MaintPhase == MaintenancePhase.Open) break;
            if (rc.State == DealState.Maintenance) { if (rc.MaintPhase == MaintenancePhase.Open) GameView.NextWithStock(rc); else rc.ConfirmSearch(); }
            else { rc.DebugSetSuspicion(0); rc.Forfeit(); rc.Tick(0.5f); rc.ConfirmResult(); }
        }
        rc.bag.cashG = 700;
        rc.Tick(1.2f);
        return rc;
    }
}
