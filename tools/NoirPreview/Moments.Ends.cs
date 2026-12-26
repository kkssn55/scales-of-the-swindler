using System;
using System.Runtime.CompilerServices;
using RiggedScale.Core;

/// <summary>수색, 정산, 판의 끝, 진엔딩의 볼 순간들.</summary>
static class EndMoments
{
    [ModuleInitializer]
    internal static void Add()
    {
        var m = GameView.Moments;
        // 수색: 모르는 줄, 아는 줄에 걸릴 것이 있고 하나를 고른 때, 감찰관
        m["tidy"] = () => { RunController rc = Search(4, false); rc.bag.items[1].trace = 1; rc.Tick(3f); return rc; };
        m["tidy_known"] = () =>
        {
            RunController rc = Search(1, true);
            rc.bag.Add(rc.FindDef(Stage2Items.C4));
            rc.bag.items[3].trace = 1;
            int uid = rc.bag.items[1].uid;
            GameView.Touch = (v, hud) => v.selected = uid;
            rc.Tick(11.3f);
            return rc;
        };
        m["inspector"] = () =>
        {
            RunController rc = Settled(1, 1200, 2);
            rc.ContinueAfterSettlement();
            rc.bag.Add(rc.FindDef(Stage2Items.C4));
            rc.bag.items[0].trace = 1;
            rc.Tick(2f);
            return rc;
        };
        m["search_clean"] = () => { RunController rc = Search(1, true); rc.ConfirmSearch(); rc.Tick(1.5f); return rc; };
        m["search_seized"] = () =>
        {
            RunController rc = Search(1, true);
            foreach (ItemInstance it in rc.bag.items) it.trace = 1;
            // 정리 화면을 한 번 보고 연다: 결과는 그때 본 자리에 도장을 찍는다
            int frame = 0;
            GameView.Touch = (v, hud) =>
            {
                if (++frame == 10) rc.ConfirmSearch();
                else if (frame > 10) rc.Tick(0.05f);
            };
            return rc;
        };

        // 정산
        m["settle_paid"] = () => Later(Settled(0, 900), 2.6f);
        m["settle_early"] = () => Later(Settled(0, 900), 1.50f);
        m["settle_unpaid"] = () => Later(Settled(1, 0, 2), 2.6f);
        m["settle_devil"] = () => Later(Settled(3, 4000), 2.6f);
        m["settle_clear"] = () => { RunController rc = Settled(4, 9000); Rich(rc); return Later(rc, 2.6f); };
        m["settle_lost"] = () => { RunController rc = Settled(4, 900); Rich(rc); return Later(rc, 2.6f); };
        m["settle_demo"] = () =>
        {
            var rc = new RunController(DemoContent.Items(), DemoContent.Campaign(), DemoContent.Rules(), 3, null);
            rc.StartRun();
            ToSettlement(rc, 900);
            GameView.Touch = (v, hud) => v.demo = true;
            return Later(rc, 2.6f);
        };

        // 판의 끝
        m["over"] = () => Later(Busted(false), 2.5f);
        m["over_rich"] = () =>
        {
            GameView.Touch = (v, hud) => { v.canReplay = true; v.meta.cycle1Cleared = true; v.nextCycle = 2; v.nextJob = JobKind.Watchmaker; v.meta.bestPoints = 412; v.meta.combos = 0x1ff; };
            return Later(Busted(true), 2.5f);
        };

        // 진엔딩
        m["end_drop"] = () => Later(Ending(), 0.5f);
        m["end_blast"] = () => Later(Ending(), 1.12f);
        m["end_retreat"] = () => Later(Ending(), 2.6f);
        m["end_card"] = () => Later(Ending(), 6.5f);
    }

    static RunController Later(RunController rc, float sec)
    {
        for (float t = 0f; t < sec; t += 0.01f) rc.Tick(0.01f);
        return rc;
    }

    static RunController Run(int cycle)
    {
        RunRules rules = PrototypeContent.Rules();
        rules.searchNoticePercent = rules.searchNoticePercentLater = 0;
        var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), rules, 20261220u, null);
        rc.SetCycle(cycle);
        rc.StartRun();
        return rc;
    }

    static void Forfeit(RunController rc)
    {
        GameView.RunUntil(rc, () => rc.State == DealState.Placement);
        rc.Forfeit();
    }

    static void ToSettlement(RunController rc, int cash)
    {
        while (true)
        {
            bool last = rc.IsLastRoundOfAct;
            Forfeit(rc);
            if (last) rc.bag.cashG = cash;
            rc.DebugSetSuspicion(40);
            rc.ConfirmResult();
            if (last) return;
            GameView.NextWithStock(rc);
        }
    }

    static RunController Settled(int act, int cash, int cycle = 1)
    {
        RunController rc = Run(cycle);
        if (act > 0) rc.DebugJumpToAct(act);
        ToSettlement(rc, cash);
        return rc;
    }

    static RunController Search(int line, bool known)
    {
        RunController rc = Run(1);
        GameView.RunUntil(rc, () => rc.State == DealState.Placement);
        rc.DebugNoticeSearch(line, known);
        Forfeit(rc);
        rc.ConfirmResult();
        rc.DebugSetSuspicion(54);
        return rc;
    }


    static void Rich(RunController rc)
    {
        RunSummary s = rc.Summary;
        s.grades[1] = 4; s.grades[2] = 5; s.grades[3] = 6; s.grades[4] = 3;
        s.wins = 18; s.deals = 20; s.points = 412; s.bestStreak = 12; s.bestPayoutG = 2640; s.totalPayoutG = 23750; s.combosFound = 3; s.swindledKg = 48.6f;
    }

    static RunController Busted(bool rich)
    {
        RunController rc = Run(1);
        GameView.RunUntil(rc, () => rc.State == DealState.Placement);
        if (rich) Rich(rc);
        rc.DebugSetSuspicion(95);
        rc.Forfeit();
        rc.ConfirmResult();
        return rc;
    }

    static RunController Ending()
    {
        RunController rc = Run(3);
        rc.bag.items.Clear();
        rc.DebugJumpToAct(4);
        for (int i = 0; i < 3; i++) { Forfeit(rc); rc.ConfirmResult(); rc.DebugSetSuspicion(10); GameView.NextWithStock(rc); }
        GameView.RunUntil(rc, () => rc.State == DealState.Placement);
        rc.bag.items.Clear();
        foreach (string id in new[] { Stage2Items.C4, Stage2Items.LeadShot, Stage2Items.LeadShot }) rc.bag.Add(rc.FindDef(id));
        GameView.Place(rc, Stage2Items.C4, 0, 2);
        GameView.Place(rc, Stage2Items.LeadShot, 1, 2);
        GameView.Place(rc, Stage2Items.LeadShot, 2, 2);
        rc.bag.cashG = 7420;
        string why;
        if (!rc.Detonate(out why)) Console.WriteLine("[game] 기폭: " + why);
        return rc;
    }
}
