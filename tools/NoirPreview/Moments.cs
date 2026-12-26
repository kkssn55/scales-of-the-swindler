using System;
using System.Runtime.CompilerServices;
using RiggedScale.Core;

/// <summary>볼 순간들. 이름은 명령줄에서 game_이름으로 쓴다.</summary>
static class Moments
{
    static RunController Pocket(int taps)
    {
        var rc = GameView.Fresh();
        GameView.PlaceFirst(rc);
        if (!rc.RingBell(out string why)) throw new InvalidOperationException(why);
        GameView.RunUntil(rc, () => rc.StepIndex >= 95);
        if (taps == 0) return rc;
        rc.TrySleight();
        GameView.RunUntil(rc, () => rc.StepIndex >= 220);
        if (taps == 1)
        {
            GameView.Touch = (v, hud) => v.touch = true;
            return rc;
        }
        rc.TrySleight();
        GameView.RunUntil(rc, () => rc.State == DealState.CollapseJudge && rc.StateTime >= 2.2f);
        return rc;
    }

    [ModuleInitializer]
    internal static void Add()
    {
        GameView.Moments["sleight"] = () => Pocket(0);
        GameView.Moments["sleight_again"] = () => Pocket(1);
        GameView.Moments["sleight_receipt"] = () => Pocket(2);
        GameView.Moments["rear"] = () =>
        {
            var rc = GameView.Fresh();
            GameView.PlaceFirst(rc);
            rc.Tick(1f);
            return rc;
        };
        GameView.Moments["rear_grid"] = () =>
        {
            var rc = GameView.Moments["rear"]();
            GameView.Touch = (v, hud) =>
            {
                v.touch = true;
                v.drag.Begin(rc.layout.placed.Find(p => p.cell.y == 2).uid);
                v.drag.Carry();
            };
            return rc;
        };
        // 첫 거래를 성사시키고 정비가 막 열린 때
        GameView.Moments["shop"] = () => { RunController rc = Shop(); rc.Tick(1.2f); return rc; };
        GameView.Moments["miss"] = () =>
        {
            // 0.5도 안쪽으로 놓친 거래
            RunController rc = GameView.Fresh();
            GameView.Place(rc, PrototypeContent.FakeGold, 2, 0);
            GameView.Place(rc, PrototypeContent.FakeGold, 2, 0);
            GameView.Place(rc, PrototypeContent.Lead, 1, 1);
            GameView.Place(rc, PrototypeContent.Lead, 0, 1);
            string why;
            rc.RingBell(out why);
            GameView.RunUntil(rc, () => rc.State == DealState.CollapseJudge);
            for (int i = 0; i < 70; i++) rc.Tick(0.01f);
            return rc;
        };
    }

    /// <summary>첫 거래를 성사시키고 정비로 넘어간 런.</summary>
    public static RunController Shop()
    {
        RunController rc = GameView.Fresh();
        GameView.PlaceFirst(rc);
        string why;
        rc.RingBell(out why);
        GameView.RunUntil(rc, () => rc.State == DealState.CollapseJudge);
        GameView.RunUntil(rc, () => rc.State != DealState.CollapseJudge);
        return rc;
    }
}
