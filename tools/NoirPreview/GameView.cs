using System;
using RiggedScale.Core;

/// <summary>
/// 실제 거래(RunController)의 한순간을 게임과 같은 식으로 그린다. 자리, 카메라, 빛은 전부 Core의 StagePose, CameraPlan, LightPlan이 정하므로
/// 여기서 보이는 그림이 곧 유니티의 그림이다 (화면의 글과 버튼만 없다).
/// </summary>
static class GameView
{
    static readonly Vec3f White = V3.One;

    // These shot setups skip intervening deals. Supply the order as part of the setup.
    public static void NextWithStock(RunController rc)
    {
        int missing = rc.MissingNextBars;
        for (int i = 0; i < missing; i++) rc.bag.Add(rc.FindDef(PrototypeContent.FakeGold));
        if (!rc.NextDeal()) throw new InvalidOperationException("금괴 부족");
    }

    public static float BeamDeg(RunController rc, Cascade gold, float sinceVerdict)
    {
        float theta = rc.CurrentThetaDeg;
        if (rc.State == DealState.CollapseJudge && rc.Result != null && rc.Result.countdownRan)
        {
            theta = CollapsePlan.BeamAngle(theta, ImpactFx.FxTime(rc.StateTime));
            if (rc.Result.outcome == DealOutcome.Success) theta = gold.BeamDeg(theta, sinceVerdict);
        }
        else if (rc.State == DealState.Countdown && rc.Phase == CountdownPhase.RewindPlayback) theta = CollapsePlan.RewindAngle(rc);
        return theta;
    }

    static Xform Unit(Vec3f pos, float yaw, Vec3f size) { return Xform.Move(pos) * Xform.RotY(yaw) * Xform.Scale(size.x, size.y, size.z); }

    public static void Draw(SceneDump s, RunController rc, float clock, float sinceVerdict = 0f)
    {
        var gold = new Cascade();
        bool won = rc.State == DealState.CollapseJudge && rc.Result != null && rc.Result.outcome == DealOutcome.Success;
        if (won) gold.Plan(1234u + (uint)rc.DealNumber, rc.Result.payoutDueG, Rewards.Gems(rc.Result.grade));
        float theta = BeamDeg(rc, gold, sinceVerdict), sway = LightPlan.SwayDeg(rc);
        Xform panL = StagePose.Pan(-1, theta), panR = StagePose.Pan(1, theta);

        foreach (StagePiece p in StagePlan.Pieces)
        {
            Xform at = Xform.Move(p.at);
            if (p.group == StageGroup.Beam) at = Xform.RotZ(theta) * at;
            else if (p.group != StageGroup.Room)
            {
                int side = p.group == StageGroup.BossPan ? -1 : 1;
                at = Xform.Move(StagePlan.PanFloor(side, theta)) * Xform.RotZ(StageGeometry.PanTiltDeg(theta)) * at;
            }
            if (p.name == "Lamp") at = StagePose.LampSway(sway) * at;
            s.Draw(p.mesh, p.build, at, p.skin, White, p.casts, 1f, p.name == "Neon" ? 5f : p.name == "Lamp" ? LightPlan.Lamp(rc, clock) : 1f);
        }
        s.Draw("needle", BalanceParts.Needle, Xform.RotZ(theta) * Xform.Move(0f, 0f, -0.0165f), Skin.Painted, White);
        Dial(s, rc);
        if (PreviewBeam.Visible(rc.State)) Preview(s, rc);
        if (StagePose.RulerShown(rc)) Ruler(s, rc);
        Boss(s, rc, clock);
        Props(s, rc, clock);

        // 정품 추
        for (int i = 0; i < rc.Round.weights.Length; i++)
        {
            float size = BossChoreography.WeightSize(rc.Round.weights[i].massKg);
            Vec3f at = BossChoreography.WeightPosition(rc, i);
            at.y = StagePose.PanLocalY(at.y);
            s.Draw("weight", () => ItemModels.Unit(ItemModels.BossWeight, V3.Of(0.05f, 0.05f, 0.05f)), panL * Unit(at, 0f, V3.Of(size, size, size)), Skin.Painted, White);
        }
        // 소품
        bool hung = false;
        for (int i = 0; i < rc.layout.placed.Count; i++)
        {
            PlacedItem p = rc.layout.placed[i];
            ItemDef def = rc.layout.DefOf(p.uid);
            if (won && !rc.IsBarVisibleNow(p.uid)) continue;
            if (won && sinceVerdict > 1f) continue;
            Vec3f pos, size;
            float yaw;
            StagePose.Item(def, p.cell, p.rotated, out pos, out size, out yaw);
            if (def.IsCover)
            {
                float h = StagePose.CoverHeight(rc.layout, p);
                pos.y += h - StagePose.CoverRest;
                size.y *= h / StagePose.CoverRest;
            }
            ItemMood m = ItemMood.Of(rc, p.uid, def, 1f, false, clock);
            Vec3f box = ItemModels.BoxOf(def);
            s.Draw("item " + def.id, () => ItemModels.Unit(def.id, box), panR * Unit(pos, yaw + StagePose.FacingDeg(def, p.walkDir), V3.Of(size.x * m.scale.x, size.y * m.scale.y, size.z * m.scale.z)),
                Skin.Painted, m.color, true, m.dim, m.glow, m.heat);
            if (p.cell.z == PlacedItem.HangLayer) hung = true;
            if (def.smokeRadius > 0) s.Puff(PuffKind.Smoke, panR * Xform.Move(pos.x, -ScaleGeometry.PanDrop + 0.040f, pos.z) * Xform.Scale(0.17f, 1f, 0.17f), 0f);
            if (def.id == Stage2Items.DryIce) s.Puff(PuffKind.Fog, panR * Xform.Move(pos.x, -ScaleGeometry.PanDrop + 0.012f, pos.z) * Xform.Scale(0.028f), 0f);
        }
        if (hung)
            for (int c = 0; c < ScaleGeometry.Columns; c++)
                s.Draw("hanger", BalanceParts.Hanger, panR * Unit(V3.Of(ScaleGeometry.ArmOfColumn(c), -ScaleGeometry.PanDrop - 0.0115f, 0f), 0f, V3.Of(0.008f, 0.007f, 0.008f)), Skin.Painted, White);

        // 쏟아지는 금화
        Vec3f floor = StagePlan.PanFloor(1, theta);
        for (int i = 0; i < gold.Count; i++)
        {
            Xform at;
            bool inPan;
            if (!gold.At(i, sinceVerdict, floor, out at, out inPan)) continue;
            if (inPan) at = panR * Xform.Move(ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop, 0f) * at;
            if (gold.pieces[i].gem) s.Draw("gem", () => TreasureParts.Gem(1f, 8, Paint.White), at, Skin.Gem, V3.Of(0.88f, 0.045f, 0.10f));
            else s.Draw("coin", TreasureParts.Coin, at, Skin.Coin, White);
        }
        if (won && sinceVerdict > 0.8f) s.Puff(PuffKind.Glitter, panR * Xform.Move(ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop + 0.02f, 0f), 0.16f);
    }

    static void Dial(SceneDump s, RunController rc)
    {
        float tol = rc.ToleranceDeg, collapse = Math.Min(rc.boss.collapseDeg, ScaleDial.RangeDeg);
        var zones = new[] { collapse, ScaleDial.RangeDeg, tol, collapse, -tol, tol, -collapse, -tol, -ScaleDial.RangeDeg, -collapse };
        var colors = new[] { V3.Of(0.8f, 0.14f, 0.1f), V3.Of(0.34f, 0.32f, 0.27f), V3.Of(0.22f, 0.8f, 0.3f), V3.Of(0.34f, 0.32f, 0.27f), V3.Of(0.8f, 0.14f, 0.1f) };
        for (int i = 0; i < 5; i++)
        {
            float from = zones[i * 2], to = zones[i * 2 + 1];
            if (to - from < 0.01f) continue;
            Vec3f c = ScaleDial.SegmentCenter(from, to);
            s.Draw("cube 0.5", () => Shapes.Box(1f, 1f, 1f, 0f, Paint.Of(1f, 1f, 1f, 0f, 0.5f).Tinted(1f).Glow(0.55f)),
                Xform.Move(c.x, c.y, ScaleDial.DialZ) * Xform.RotZ((from + to) * 0.5f) * Xform.Scale(ScaleDial.SegmentLength(from, to), ScaleDial.BandThickness, 0.004f), Skin.Painted, colors[i], false);
        }
        for (int i = 0; i < ScaleDial.TickCount; i++)
        {
            float deg = ScaleDial.TickDeg(i), length = Math.Abs(deg) < 0.01f ? ScaleDial.MajorTickLength : ScaleDial.MinorTickLength;
            Vec3f at = ScaleDial.Point(deg, ScaleDial.DialRadius + ScaleDial.BandThickness + length * 0.5f);
            s.Draw("cube 0.5", () => Shapes.Box(1f, 1f, 1f, 0f, Paint.Of(1f, 1f, 1f, 0f, 0.5f).Tinted(1f).Glow(0.55f)),
                Xform.Move(at.x, at.y, ScaleDial.DialZ) * Xform.RotZ(deg) * Xform.Scale(0.0022f, length, 0.003f), Skin.Painted, V3.Of(0.95f, 0.90f, 0.72f), false);
        }
    }

    /// <summary>3초 뒤의 저울: 비치는 빔, 바늘, 두 접시.</summary>
    static void Preview(SceneDump s, RunController rc)
    {
        PreviewResult p = rc.PreviewNow;
        float deg = PreviewBeam.AngleDeg(p);
        Vec3f color = PreviewBeam.InBand(p, rc.ToleranceDeg) ? V3.Of(0.55f, 1f, 0.6f) : V3.Of(1f, 0.4f, 0.35f);
        s.Ghost("beam", BalanceParts.Beam, Xform.RotZ(deg), new Vec4f(color, PreviewBeam.Alpha));
        s.Ghost("needle", BalanceParts.Needle, Xform.RotZ(deg) * Xform.Move(0f, 0f, -0.0175f), new Vec4f(color, PreviewBeam.Alpha));
        for (int side = -1; side <= 1; side += 2)
            s.Ghost("pan", BalanceParts.Pan, StagePose.PreviewPan(side, deg), new Vec4f(color, PreviewBeam.Alpha));
    }

    static void Ruler(SceneDump s, RunController rc)
    {
        float y = StageGeometry.TableY + 0.003f;
        s.Draw("cube 0", () => Shapes.Box(1f, 1f, 1f, 0f, Paint.Of(1f, 1f, 1f, 0.9f, 0.4f).Tinted(1f)), Xform.Move(0f, y, PropPose.RulerZ) * Xform.Scale(ComRuler.HalfLength * 2f, 0.003f, 0.022f), Skin.Painted, V3.Of(0.72f, 0.52f, 0.22f));
    }

    static void Boss(SceneDump s, RunController rc, float clock)
    {
        string boss = rc.boss.id;
        Xform body = StagePose.Boss(StagePose.Lean(rc), V3.Sin(clock * 1.3f));
        s.Draw(BossModels.Name(boss), () => PropModels.Build(BossModels.Name(boss)), body, Skin.Painted, White, false);
        StagePose.HandView left, right;
        StagePose.Hands(rc, body, 0f, out left, out right);
        for (int side = -1; side <= 1; side += 2)
        {
            StagePose.HandView h = side < 0 ? left : right;
            string name = HandModels.Name(boss, h.shape);
            s.Draw(name + side, () => side < 0 ? PropModels.Build(name) : Setups.Mirror(PropModels.Build(name)), h.hand, Skin.Painted, White);
            s.Draw(HandModels.ArmName(boss), () => PropModels.Build(HandModels.ArmName(boss)), h.arm, Skin.Painted, White, false);
            if (h.stamp) s.Draw("stamp", () => PropModels.Build("stamp"), Xform.Move(h.at), Skin.Painted, White);
        }
        s.Draw("contract", () => PropModels.Build("contract"), StagePose.Contract(StagePose.ContractOut(rc)), Skin.Painted, White);
        if (rc.State == DealState.CollapseJudge && rc.Result.outcome == DealOutcome.Success)
            s.Draw("seal_mark", () => PropModels.Build("seal_mark"), Xform.Move(BossChoreography.StampSpot.x, StageGeometry.TableY + StagePose.PaperThick, BossChoreography.StampSpot.z), Skin.Painted, White, false);
    }

    static void Props(SceneDump s, RunController rc, float clock)
    {
        if (rc.HeatLampOn) s.Draw("heat_lamp", () => PropModels.Build("heat_lamp"), Xform.Move(PropPose.HeatLamp) * Xform.RotY(PropPose.HeatLampYawDeg), Skin.Painted, White);
        if (rc.Mods.coverBurnStep >= 0)
        {
            s.Draw("holy_fire", () => PropModels.Build("holy_fire"), Xform.Move(PropPose.HolyFire), Skin.Painted, White);
            s.Puff(PuffKind.Flame, Xform.Move(PropPose.HolyFireFlame) * Xform.Scale(0.024f), 0f);
            s.Puff(PuffKind.Embers, Xform.Move(PropPose.HolyFireFlame), 0f);
        }
        if (rc.Mods.env == EnvKind.Ship) s.Draw("cabin_lamp", () => PropModels.Build("cabin_lamp"), PropPose.CabinLampAt(LightPlan.SwayDeg(rc)), Skin.Painted, White, false);
        if (rc.Mods.env == EnvKind.Ship) s.Draw("cube 0", () => Shapes.Box(1f, 1f, 1f, 0f, Paint.Of(1f, 1f, 1f, 0f, 0.8f).Tinted(1f)), PropPose.CabinLampAt(LightPlan.SwayDeg(rc)) * Xform.Move(0f, PropPose.CabinCord * 0.5f, 0f) * Xform.Scale(0.0035f, PropPose.CabinCord, 0.0035f), Skin.Painted, V3.Of(0.10f, 0.08f, 0.06f), false);
        if (rc.Mods.env == EnvKind.Basement) s.Draw("basement_bulb", () => PropModels.Build("basement_bulb"), PropPose.BulbAt(EnvView.TramShakeNowDeg(rc)), Skin.Painted, White, false);
        if (rc.Mods.boardMassKg > 0f)
            for (int side = -1; side <= 1; side += 2)
                s.Draw("board", () => PropModels.Build("board"), StagePose.Pan(side, rc.CurrentThetaDeg) * Xform.Move(side * ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop, 0f), Skin.Painted, White);
        if (rc.Mods.probeMassKg > 0f)
        {
            float held;
            s.Draw("stethoscope", () => PropModels.Build("stethoscope"), Xform.Move(StagePose.Probe(rc, rc.CurrentThetaDeg, out held)), Skin.Painted, White);
        }
    }

    /// <summary>게임의 카메라로 한 장.</summary>
    public static void Shot(SceneDump s, RunController rc, string name, float clock, int w = 1280, int h = 720, bool edit = false)
    {
        var rig = new NoirRig();
        LightPlan.Apply(rc, rig, clock);
        CameraPose pose = CameraPlan.At(rc);
        rig.Lens = CameraPlan.Lens(rc, pose);
        float fov = CountdownFx.FovDeg(HudLayout.FovDeg(w, h), CountdownFx.Level(rc));
        if (edit)
        {
            pose = CameraPlan.EditPan(w, h);
            rig.Lens = CameraPlan.LensAt(pose, 1f);
            rig.Lens.y = 0.33f;
            rig.Lens.z = 0.011f;
            rig.Lens.w = 0.027f;
            rig.Beam.x *= 0.58f;
            fov = CameraPlan.EditFov(w, h);
        }
        s.Shot(name, w, h, pose.pos, pose.target, fov, rig, HudOff ? null : Screen(rc, clock, pose, fov, w, h, edit));
    }

    /// <summary>화면의 글과 단추를 빼고 장면만 그린다 (환경 변수 HUD=0).</summary>
    static readonly bool HudOff = Environment.GetEnvironmentVariable("HUD") == "0";

    /// <summary>그 순간의 화면을 만들기 전에 손볼 것 (마우스 자리, 고른 소품 등).</summary>
    public static Action<HudView, Hud> Touch;

    static HudList Screen(RunController rc, float clock, CameraPose pose, float fov, int w, int h, bool edit)
    {
        float k = HudLayout.Scale(w, h);
        var v = new HudView
        {
            rc = rc, panZoom = edit, meta = new MetaProgress(), drag = new DragSession(rc), w = w / k, h = h / k, clock = clock, project = p => pose.Screen(p, fov, w / k, h / k),
            lockLevel = LockOn.Level(rc.PreviewNow, rc.ToleranceDeg, rc.VisibleBars, rc.Round.requiredBars), lockAt = clock - 0.6f,
            canReplay = rc.State == DealState.Maintenance, maintAt = clock - 5f,
        };
        if (rc.State == DealState.Countdown && rc.StepIndex >= rc.StampStartStep)
        {
            v.tickCount = StampTicks.Index(rc.StepIndex, rc.StampStartStep);
            v.tickAt = clock - 0.02f;
        }
        if (rc.Result != null && rc.Result.outcome == DealOutcome.Success && rc.State != DealState.Placement)
        {
            var gold = new Cascade();
            gold.Plan(1234u + (uint)rc.DealNumber, rc.Result.payoutDueG, Rewards.Gems(rc.Result.grade));
            v.landed = gold.Landed(rc.SinceVerdict);
        }
        var hud = new Hud();
        for (int i = 0; i < 40; i++)
        {
            if (Touch != null) Touch(v, hud);
            hud.Build(v, 0.025f);
        }
        return hud.g;
    }

    // ───── 볼 순간들 ─────

    static RunController New()
    {
        var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), 20261220u, null);
        rc.StartRun();
        return rc;
    }

    static void Put(RunController rc, string id, int c, int r, bool rot = false)
    {
        string why = "없다";
        foreach (ItemInstance it in rc.bag.items)
        {
            if (it.data.id != id || rc.layout.IsPlaced(it.uid)) continue;
            if (rc.TryPlace(it.uid, c, r, rot, 1, out why)) return;
        }
        Console.WriteLine("[game] " + id + "을(를) 놓지 못했다: " + why);
    }

    static void First(RunController rc)
    {
        Put(rc, PrototypeContent.Cloth, 0, 0);
        Put(rc, PrototypeContent.FakeGold, 2, 0);
        Put(rc, PrototypeContent.FakeGold, 1, 2, true);
        Put(rc, PrototypeContent.Lead, 0, 0);
        Put(rc, PrototypeContent.Lead, 1, 0);
    }

    static void Run(RunController rc, Func<bool> until) { for (int i = 0; i < 20000 && !until(); i++) rc.Tick(0.01f); }

    /// <summary>
    /// 볼 순간을 더하는 자리: 이름 → 그 순간까지 진행한 런. 마우스 자리나 고른 소품은 Touch로 정한다. Moments.*.cs가 [ModuleInitializer]로 등록한다.
    /// </summary>
    public static readonly System.Collections.Generic.Dictionary<string, Func<RunController>> Moments = new System.Collections.Generic.Dictionary<string, Func<RunController>>();

    /// <summary>새 런의 첫 배치 (시드 20261220, 5막 20거래).</summary>
    public static RunController Fresh()
    {
        RunController rc = New();
        Run(rc, () => rc.State == DealState.Placement);
        return rc;
    }

    /// <summary>첫 거래를 성사시키는 배치.</summary>
    public static void PlaceFirst(RunController rc) { First(rc); }

    public static bool Place(RunController rc, string id, int col, int row, bool rotated = false)
    {
        int n = rc.layout.placed.Count;
        Put(rc, id, col, row, rotated);
        return rc.layout.placed.Count > n;
    }

    /// <summary>until이 될 때까지 0.01초씩 흐르게 한다.</summary>
    public static void RunUntil(RunController rc, Func<bool> until) { Run(rc, until); }

    /// <summary>game:순간 — intro, place, count, slam, take, gold, fail / act:보스 — 그 막의 배치 화면.</summary>
    public static void Moment(SceneDump s, string what)
    {
        Func<RunController> make;
        if (Moments.TryGetValue(what, out make))
        {
            RunController ready = make();
            Draw(s, ready, 12.3f, ready.SinceVerdict);
            string[] size = (Environment.GetEnvironmentVariable("SIZE") ?? "1280x720").Split('x');       // 창 크기: SIZE=1024x768
            Shot(s, ready, "view", 12.3f, int.Parse(size[0]), int.Parse(size[1]), what == "rear" || what == "rear_grid");
            Touch = null;
            return;
        }
        RunController rc = New();
        string why;
        if (what == "probe")
        {
            // 맹인 감정사가 청진기를 접시에 댄 순간
            rc.DebugJumpToAct(1);
            rc.DebugForceCounter();
            Run(rc, () => rc.State == DealState.Placement);
            for (int k = 0; k < 3; k++) rc.bag.Add(rc.FindDef(PrototypeContent.FakeGold));
            Put(rc, PrototypeContent.FakeGold, 2, 0);
            Put(rc, PrototypeContent.FakeGold, 1, 0);
            Put(rc, PrototypeContent.FakeGold, 0, 0);
            Put(rc, PrototypeContent.FakeGold, 1, 2, true);
            if (!rc.RingBell(out why)) Console.WriteLine("[game] 종: " + why);
            Run(rc, () => rc.StepIndex >= 118 || rc.State == DealState.CollapseJudge);
            Draw(s, rc, 12.3f);
            Shot(s, rc, "view", 12.3f);
            return;
        }
        if (what == "off")
        {
            // 금괴만 올린 배치: 비치는 저울이 붉게 기운다
            Run(rc, () => rc.State == DealState.Placement);
            Put(rc, PrototypeContent.FakeGold, 2, 0);
            Put(rc, PrototypeContent.FakeGold, 1, 2, true);
            Draw(s, rc, 12.3f);
            Shot(s, rc, "view", 12.3f);
            return;
        }
        if (what.StartsWith("act_"))
        {
            int act = 0;
            for (int i = 0; i < rc.acts.Length; i++) if (rc.acts[i].id == what.Substring(4)) act = i;
            rc.DebugJumpToAct(act);
            rc.DebugForceCounter();
            rc.Tick(0.9f);
            Run(rc, () => rc.State == DealState.Placement);
            foreach (string id in new[] { Stage2Items.Smoke, Stage2Items.HotIron, Stage2Items.DryIce, Stage2Items.UnderWeight }) rc.bag.Add(rc.FindDef(id));
            Put(rc, PrototypeContent.FakeGold, 2, 0);
            Put(rc, PrototypeContent.FakeGold, 1, 1);
            Put(rc, PrototypeContent.Cloth, 0, 0);
            Put(rc, act == 2 ? Stage2Items.HotIron : Stage2Items.DryIce, 0, 0);
            Put(rc, Stage2Items.UnderWeight, 1, 0);
            Draw(s, rc, 12.3f);
            Shot(s, rc, "place", 12.3f);
            return;
        }
        if (what != "intro") Run(rc, () => rc.State == DealState.Placement);
        float since = 0f;
        switch (what)
        {
            case "intro": rc.Tick(1.1f); break;
            case "place": First(rc); rc.Tick(3.4f); break;
            case "lock":
                // 맞물린 순간
                First(rc);
                rc.Tick(3.4f);
                Touch = (v, hud) => v.lockAt = v.clock - 0.22f;
                break;
            case "tip":
                // 가방의 얼음 위에 마우스
                First(rc);
                rc.Tick(3.4f);
                Touch = (v, hud) => { v.mouseX = v.w * 0.555f; v.mouseY = v.h - 80f; };
                break;
            case "drag":
                // 얼음을 끌고 가는 중
                Put(rc, PrototypeContent.FakeGold, 2, 0);
                rc.Tick(6f);
                foreach (ItemInstance it in rc.bag.items)
                    if (it.data.id == PrototypeContent.FakeGold && !rc.layout.IsPlaced(it.uid)) { int uid = it.uid; Touch = (v, hud) => { if (!v.drag.Active) v.drag.Begin(uid); v.mouseX = v.w * 0.65f; v.mouseY = v.h * 0.62f; }; }
                break;
            case "count": First(rc); rc.RingBell(out why); Run(rc, () => rc.StepIndex >= 272); break;
            case "slam": First(rc); rc.RingBell(out why); Run(rc, () => rc.State == DealState.CollapseJudge); rc.Tick(0.02f); since = rc.StateTime; break;
            case "take": First(rc); rc.RingBell(out why); Run(rc, () => rc.State == DealState.CollapseJudge); rc.Tick(0.62f); since = rc.StateTime; break;
            case "rich":
                rc.DebugJumpToAct(3);
                Run(rc, () => rc.State == DealState.Placement);
                rc.RingBell(out why); Run(rc, () => rc.State == DealState.CollapseJudge); rc.Tick(2.0f); since = rc.StateTime;
                break;
            case "gold": First(rc); rc.RingBell(out why); Run(rc, () => rc.State == DealState.CollapseJudge); rc.Tick(1.45f); since = rc.StateTime; break;
            case "fail": Put(rc, PrototypeContent.FakeGold, 2, 0); Put(rc, PrototypeContent.FakeGold, 0, 0); rc.RingBell(out why); Run(rc, () => rc.State == DealState.CollapseJudge); rc.Tick(0.5f); break;
        }
        Draw(s, rc, 12.3f, since);
        Shot(s, rc, "view", 12.3f);
        Touch = null;
    }
}
