using System;
using System.Runtime.CompilerServices;
using RiggedScale.Core;

/// <summary>일시정지, 직군, 시한 장치, 리플레이 자막을 볼 순간들.</summary>
static class MenuMoments
{
    [ModuleInitializer]
    internal static void Add()
    {
        Menu("menu", 0x0AD3, null);
        Menu("coins", 0, (v, hud) => { v.touch = true; v.coinBook = true; v.coinFocus = 0; v.meta.bossCoins = 1; });
        Menu("coins_full", 0, (v, hud) => { v.coinBook = true; v.coinFocus = 4; v.meta.bossCoins = BossCoin.FullMask; });
        GameView.Moments["golden_hand"] = () =>
        {
            GameView.Touch = (v, hud) => { v.atDoor = true; v.meta.bossCoins = BossCoin.FullMask; };
            return Placed();
        };
        Menu("menu_empty", 0, null);
        Menu("menu_full", 0x3FFF, (v, hud) => { v.muted = true; v.volume = 0.4f; });
        GameView.Moments["menu_armed"] = () =>
        {
            GameView.Touch = (v, hud) =>
            {
                v.paused = true;
                v.meta.combos = 0x0AD3;
                foreach (HudHit hit in hud.g.hits) if (hit.id == "newrun") hud.Press(hit.x + 5f, hit.y + 5f);
                v.mouseDown = true;
            };
            return Placed();
        };
        GameView.Moments["menu_away"] = () => { GameView.Touch = (v, hud) => { v.paused = true; v.unfocused = true; }; return Placed(); };
        GameView.Moments["debug"] = () => { GameView.Touch = (v, hud) => { v.debug = true; v.debugText = "해석 적분기와의 차이 0.012°\n60 fps"; }; return Placed(); };

        GameView.Moments["job_watch"] = () => { RunController rc = With(JobKind.Watchmaker); GameView.PlaceFirst(rc); return rc; };
        GameView.Moments["job_watch_bad"] = () => { RunController rc = With(JobKind.Watchmaker); GameView.Place(rc, PrototypeContent.FakeGold, 2, 0); GameView.Place(rc, PrototypeContent.Lead, 1, 0); return rc; };
        GameView.Moments["job_throw"] = () =>
        {
            RunController rc = With(JobKind.GraveRobber);
            rc.bag.Add(rc.FindDef(Stage2Items.Gunpowder));
            GameView.Touch = (v, hud) =>
            {
                if (v.throwUid == 0) foreach (HudHit hit in hud.g.hits) if (hit.act == HudAct.ThrowItem) { v.throwUid = hit.a; break; }
                v.throwT = 1.5f;
            };
            return rc;
        };
        GameView.Moments["job_throw_set"] = () =>
        {
            RunController rc = With(JobKind.GraveRobber);
            string why = "";
            foreach (ItemInstance it in rc.bag.items)
                if (it.data.id == PrototypeContent.Lead) { for (int i = 8; i >= 0 && !rc.ThrowPlanned; i--) rc.TryPlanThrow(it.uid, i / 3, i % 3, 1.5f, out why); break; }
            return rc;
        };
        GameView.Moments["job_burn"] = () => { RunController rc = With(JobKind.Arsonist); GameView.PlaceFirst(rc); return rc; };
        GameView.Moments["job_burn_set"] = () =>
        {
            RunController rc = With(JobKind.Arsonist);
            GameView.PlaceFirst(rc);
            rc.bag.Add(rc.FindDef(Stage2Items.Gunpowder));
            rc.bag.Add(rc.FindDef(Stage2Items.Electromagnet));
            string why;
            foreach (PlacedItem p in rc.layout.placed) if (rc.layout.DefOf(p.uid).id == PrototypeContent.Lead) { rc.TryPlanBurn(p.uid, out why); break; }
            return rc;
        };
    }

    static void Menu(string name, int combos, Action<HudView, Hud> more)
    {
        GameView.Moments[name] = () =>
        {
            GameView.Touch = (v, hud) => { v.paused = true; v.volume = 0.7f; v.meta.combos = combos; if (more != null) more(v, hud); };
            return Placed();
        };
    }

    static RunController Placed()
    {
        RunController rc = GameView.Fresh();
        GameView.PlaceFirst(rc);
        return rc;
    }

    /// <summary>그 직군으로 시작한 런의 첫 배치.</summary>
    static RunController With(JobKind job)
    {
        var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), 20261220u, null);
        rc.SetJob(job);
        rc.StartRun();
        GameView.RunUntil(rc, () => rc.State == DealState.Placement);
        rc.Tick(0.6f);
        return rc;
    }
}
