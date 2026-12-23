using System;
using System.Runtime.CompilerServices;
using RiggedScale.Core;

/// <summary>무대의 움직임을 보는 순간들: 보스의 손과 몸, 도장, 계약서가 구간 사이를 잇는 때.</summary>
static class StageMoments
{
    [ModuleInitializer]
    internal static void Add()
    {
        // 거래 소개: 첫 추를 놓은 빈손이 다음 추를 가지러 간다
        GameView.Moments["stage_reach"] = () => { RunController rc = NewRun(); Tick(rc, BossChoreography.WeightLandSec(rc, 0) + 0.16f); return rc; };
        GameView.Moments["stage_leave"] = () => After(CountdownPhase.Running, 0.12f);        // 살피던 왼손이 접시에서 물러난다
        GameView.Moments["stage_grab"] = () => Won(0.27f);
        GameView.Moments["stage_take"] = () => Won(0.70f);
        GameView.Moments["stage_back"] = () => Won(1.12f);
        GameView.Moments["stage_rewind"] = () => Rewound(0.10f);
        GameView.Moments["stage_rewind2"] = () => Rewound(0.30f);
        GameView.Moments["stage_putaway"] = () => { RunController rc = Missed(); Tick(rc, 2.25f); return rc; };
        GameView.Moments["stage_probe"] = () => Blind(0.30f);
        GameView.Moments["stage_probe_press"] = () => Blind(2.2f);
        GameView.Moments["stage_probe_take"] = () => { RunController rc = Blind(0f); GameView.RunUntil(rc, () => rc.State == DealState.CollapseJudge); Tick(rc, 0.70f); return rc; };
    }

    /// <summary>1.2초에 걸쳐 정한 각도로 기우는 저울: 무엇을 올렸든 바라는 끝을 본다.</summary>
    sealed class Leaning : IScaleSolver
    {
        readonly float deg;
        public Leaning(float deg) { this.deg = deg; }
        public float ThetaDeg { get; private set; }
        public void Begin(ScaleModel model, float rustyInertiaMul) { ThetaDeg = 0f; }
        public float Step(int step) { return ThetaDeg = deg * V3.Step(0f, 120f, step); }
    }

    static RunController NewRun(IScaleSolver solver = null)
    {
        var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), 20261220u, solver);
        rc.StartRun();
        return rc;
    }

    static void Tick(RunController rc, float sec) { for (float t = 0f; t < sec - 1e-4f; t += 0.01f) rc.Tick(0.01f); }

    static RunController After(CountdownPhase phase, float sec)
    {
        RunController rc = GameView.Fresh();
        GameView.PlaceFirst(rc);
        string why;
        rc.RingBell(out why);
        GameView.RunUntil(rc, () => rc.Phase == phase);
        Tick(rc, sec);
        return rc;
    }

    static RunController Won(float sec)
    {
        RunController rc = After(CountdownPhase.Running, 0f);
        GameView.RunUntil(rc, () => rc.State == DealState.CollapseJudge);
        Tick(rc, sec);
        return rc;
    }

    static RunController Missed()
    {
        RunController rc = NewRun(new Leaning(-5f));
        GameView.RunUntil(rc, () => rc.State == DealState.Placement);
        GameView.PlaceFirst(rc);
        string why;
        rc.RingBell(out why);
        GameView.RunUntil(rc, () => rc.State == DealState.CollapseJudge);
        return rc;
    }

    static RunController Rewound(float sec)
    {
        RunController rc = Missed();
        Tick(rc, 0.7f);
        rc.RequestRewind();
        rc.Tick(0f);
        Tick(rc, sec);
        return rc;
    }

    /// <summary>맹인 감정사가 청진기를 든 거래.</summary>
    static RunController Blind(float sec)
    {
        RunController rc = NewRun(new Leaning(0.4f));
        rc.DebugJumpToAct(1);
        rc.DebugForceCounter();
        GameView.RunUntil(rc, () => rc.State == DealState.Placement);
        for (int i = 0; i < rc.Round.requiredBars; i++)
        {
            rc.bag.Add(rc.FindDef(PrototypeContent.FakeGold));
            GameView.Place(rc, PrototypeContent.FakeGold, i % 3, i / 3);
        }
        string why;
        rc.RingBell(out why);
        Tick(rc, sec);
        return rc;
    }
}
