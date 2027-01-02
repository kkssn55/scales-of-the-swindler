using System;
using RiggedScale.Core;

/// <summary>미리보기로 볼 장면들.</summary>
static class Setups
{
    public static readonly string[] Names = { "stage", "parts", "items" };

    public static void Build(string name, SceneDump s)
    {
        switch (name)
        {
            case "stage": Stage(s); break;
            case "parts": Parts(s); break;
            case "items": Items(s); break;
            default:
                if (name.StartsWith("game_")) { GameView.Moment(s, name.Substring(5)); break; }
                if (ItemModels.Has(name)) { Item(s, name); break; }
                if (name.StartsWith("boss_") && PropModels.Has(name)) { Boss(s, name); break; }
                if (PropModels.Has(name)) { Prop(s, name); break; }
                throw new ArgumentException("unknown setup " + name);
        }
    }

    static readonly Vec3f White = V3.One;

    /// <summary>방과 저울. theta만큼 기운 채로 놓는다.</summary>
    public static void Room(SceneDump s, float theta, bool bossPan = true)
    {
        foreach (StagePiece p in StagePlan.Pieces)
        {
            if (!bossPan && p.group == StageGroup.BossPan) continue;
            Xform at = Xform.Move(p.at);
            if (p.group == StageGroup.Beam) at = Xform.RotZ(theta) * at;
            else if (p.group == StageGroup.BossPan || p.group == StageGroup.PlayerPan)
            {
                int side = p.group == StageGroup.BossPan ? -1 : 1;
                at = Xform.Move(StagePlan.PanFloor(side, theta)) * Xform.RotZ(StageGeometry.PanTiltDeg(theta)) * at;
            }
            s.Draw(p.mesh, p.build, at, p.skin, White, p.casts, 1f, p.name == "Neon" ? 5f : 1f);
        }
        s.Draw("needle", BalanceParts.Needle, Xform.RotZ(theta) * Xform.Move(0f, 0f, -0.0165f), Skin.Painted, White);
    }

    static readonly Vec3f Ruby = V3.Of(0.88f, 0.045f, 0.10f);

    static void Treasure(SceneDump s, int side, float theta, uint seed, int coins, int gems)
    {
        var rng = new XorShift32(seed);
        Vec3f floor = StagePlan.PanFloor(side, theta);
        for (int i = 0; i < coins; i++)
        {
            float a = rng.NextFloat() * V3.Tau, r = 0.105f * (float)Math.Sqrt(rng.NextFloat());
            Xform at = Xform.Move(V3.Add(floor, V3.Of(V3.Cos(a) * r, 0.004f + i * 0.0011f * (1f - r / 0.15f), V3.Sin(a) * r)))
                * Xform.RotY(rng.NextFloat() * 360f) * Xform.RotX((rng.NextFloat() - 0.5f) * 34f);
            s.Draw("coin", TreasureParts.Coin, at, Skin.Coin, White);
        }
        for (int i = 0; i < gems; i++)
        {
            float a = rng.NextFloat() * V3.Tau, r = 0.100f * (float)Math.Sqrt(rng.NextFloat()), size = 0.012f + rng.NextFloat() * 0.007f;
            Xform at = Xform.Move(V3.Add(floor, V3.Of(V3.Cos(a) * r, 0.014f + rng.NextFloat() * 0.008f, V3.Sin(a) * r)))
                * Xform.RotY(rng.NextFloat() * 360f) * Xform.RotX(40f + rng.NextFloat() * 60f) * Xform.Scale(size);
            s.Draw("gem", () => TreasureParts.Gem(1f, 8, Paint.White), at, Skin.Gem, Ruby);
        }
    }

    public static ItemDef DefOf(string id)
    {
        foreach (ItemDef d in Stage2Items.All()) if (d.id == id) return d;
        return new ItemDef { id = id, panSize = id == ItemModels.CompressedGold ? new Cell2(1, 2) : new Cell2(1, 1) };
    }

    /// <summary>칸에 놓인 소품 하나. 자리는 게임과 같다.</summary>
    static void OnPan(SceneDump s, int side, float theta, string id, int col, int row, int layer = 0)
    {
        ItemDef def = DefOf(id);
        Vec3f box = ItemModels.BoxOf(def), floor = StagePlan.PanFloor(side, theta);
        int w = def.IsCover ? def.coverSize.x : def.panSize.x, d = def.IsCover ? def.coverSize.y : def.panSize.y;
        Vec3f c = ScaleGeometry.PanLocalCenter(new Cell3(col, row, layer), w, d);
        c.y = def.IsCover ? 0.047f : (id == Stage2Items.UnderWeight ? -0.045f : box.y * 0.5f + 0.002f + layer * ScaleGeometry.LayerHeight);
        s.Draw(id, () => ItemModels.Unit(id, box), Xform.Move(V3.Add(floor, c)) * Xform.Scale(box.x, box.y, box.z), Skin.Painted, White);
    }

    /// <summary>소품 하나를 게임의 시선(game), 낮은 시선(low), 화면에 보이는 실제 크기(real)로 본다.</summary>
    static void Item(SceneDump s, string id)
    {
        Room(s, 0f);
        ItemDef def = DefOf(id);
        if (def.IsCover) { OnPan(s, 1, 0f, PrototypeContent.FakeGold, 0, 0); OnPan(s, 1, 0f, PrototypeContent.CoinRoll, 1, 1); }
        OnPan(s, 1, 0f, id, def.IsCover ? 0 : 1, 0);
        var rig = new NoirRig();
        Vec3f at = V3.Add(StagePlan.PanFloor(1, 0f), V3.Of(0f, 0.012f, def.panSize.y > 1 ? -0.03f : -0.06f));
        if (def.IsCover) at = V3.Add(at, V3.Of(0f, 0.02f, 0.03f));
        float zoom = def.IsCover ? 2.2f : (def.panSize.y > 1 ? 1.5f : 1f);
        Action<string, Vec3f, float, int, int> look = (name, pos, fov, wide, high) =>
        {
            rig.Set(new NoirMood(), 3f);
            rig.Lens = new Vec4f(V3.Dist(pos, at), 0.20f, 0.010f, 0.030f);
            s.Shot(name, wide, high, pos, at, fov, rig);
        };
        Vec3f eye = V3.Norm(V3.Sub(V3.Of(0f, 0.42f, -1.22f), at));
        look("game", V3.Mad(at, eye, 0.40f * zoom), 16f, 640, 640);
        look("low", V3.Add(at, V3.Mul(V3.Of(-0.18f, 0.07f, -0.24f), zoom)), 20f, 640, 640);
        rig.Set(new NoirMood(), 3f);
        rig.Lens.x = 1.32f;
        s.Shot("real", 1280, 720, V3.Of(0f, 0.42f, -1.22f), V3.Of(0f, -0.12f, 0f), 40f, rig);
    }

    /// <summary>보스의 도구나 손 하나를 테이블 위, 보스 쪽 자리에서 본다.</summary>
    static void Prop(SceneDump s, string id)
    {
        Room(s, 0f, !id.StartsWith("hand_"));
        MeshData m = PropModels.Build(id);
        Vec3f lo, hi;
        m.Bounds(out lo, out hi);
        float size = Math.Max(hi.x - lo.x, Math.Max(hi.y - lo.y, hi.z - lo.z));
        var spot = V3.Of(-0.22f, StageGeometry.TableY + 0.003f - lo.y, 0.24f);
        s.Draw(id, () => m, Xform.Move(spot), Skin.Painted, White);
        Vec3f at = V3.Add(spot, V3.Mul(V3.Add(lo, hi), 0.5f));
        var rig = new NoirRig();
        Action<string, Vec3f, float, int, int> look = (name, pos, fov, wide, high) =>
        {
            rig.Set(new NoirMood(), 3f);
            rig.Lens = new Vec4f(V3.Dist(pos, at), 0.20f, 0.010f, 0.030f);
            s.Shot(name, wide, high, pos, at, fov, rig);
        };
        Vec3f eye = V3.Norm(V3.Sub(V3.Of(0f, 0.42f, -1.22f), at));
        look("game", V3.Mad(at, eye, size * 3.2f), 26f, 640, 640);
        look("low", V3.Add(at, V3.Mul(V3.Of(-0.9f, 0.55f, -2.2f), size)), 30f, 640, 640);
        rig.Set(new NoirMood(), 3f);
        rig.Lens.x = 1.45f;
        s.Shot("real", 1280, 720, V3.Of(0f, 0.42f, -1.22f), V3.Of(0f, -0.12f, 0f), 40f, rig);
    }

    /// <summary>보스를 제자리에 앉히고 본다: 게임의 시선(game), 넓은 시선(wide), 얼굴 가까이(close), 밝게 한 옆모습(clay).</summary>
    static void Boss(SceneDump s, string id)
    {
        Room(s, 0f);
        string boss = id.Substring(5);
        s.Draw(id, () => PropModels.Build(id), Xform.Move(BossModels.At), Skin.Painted, White, false);
        for (int side = -1; side <= 1; side += 2)
        {
            // 주인의 오른손은 화면 왼쪽(−x)에 온다. 왼손은 거울에 비춘 것이다
            Vec3f hand = V3.Of(BossModels.At.x + side * 0.15f, StageGeometry.TableY + 0.002f, 0.30f), shoulder = V3.Add(BossModels.At, V3.Of(side * 0.17f, 0.25f, -0.06f));
            Vec3f to = V3.Sub(shoulder, hand);
            float yaw = (float)Math.Atan2(to.x, to.z) / V3.Deg, pitch = -(float)Math.Asin(to.y / V3.Len(to)) / V3.Deg;
            string name = HandModels.Name(boss, HandShape.Rest);
            s.Draw(name + side, () => side < 0 ? PropModels.Build(name) : Mirror(PropModels.Build(name)), Xform.Move(hand) * Xform.RotY(yaw * 0.5f), Skin.Painted, White);
            Vec3f wrist = V3.Add(hand, V3.Of(to.x * 0.20f, 0.045f, 0.17f));
            float reach = V3.Dist(wrist, shoulder);
            s.Draw(HandModels.ArmName(boss), () => PropModels.Build(HandModels.ArmName(boss)), Xform.Move(wrist) * Xform.RotY(yaw) * Xform.RotX(pitch) * Xform.Scale(1f, 1f, reach), Skin.Painted, White, false);
        }
        var rig = new NoirRig();
        Vec3f head = V3.Add(BossModels.At, V3.Of(0f, 0.44f, 0f));
        rig.Set(new NoirMood(), 3f);
        BossModels.Light(rig, boss);
        rig.Lens.x = 1.32f;
        s.Shot("game", 1280, 720, V3.Of(0f, 0.42f, -1.22f), V3.Of(0f, -0.12f, 0f), 40f, rig);
        s.Shot("wide", 1280, 720, V3.Of(0f, 0.16f, -1.42f), V3.Zero, 42f, rig);
        rig.Lens = new Vec4f(0.95f, 0.30f, 0.010f, 0.030f);
        s.Shot("close", 720, 720, V3.Of(-0.12f, 0.16f, 0.05f), V3.Add(head, V3.Of(0f, -0.08f, 0f)), 40f, rig);
        rig.AmbUp = new Vec4f(0.55f, 0.55f, 0.58f, 1f);
        rig.AmbDown = new Vec4f(0.10f, 0.10f, 0.10f, 1f);
        rig.Point(5, V3.Add(head, V3.Of(0.5f, 0.35f, -0.7f)), V3.Of(1.1f, 1.0f, 0.9f), 3f);
        s.Shot("clay", 720, 720, V3.Add(head, V3.Of(0.42f, 0.10f, -0.85f)), V3.Add(head, V3.Of(0f, -0.12f, 0f)), 40f, rig);
    }

    /// <summary>x를 뒤집은 메시 (왼손).</summary>
    public static MeshData Mirror(MeshData m)
    {
        var o = new MeshData();
        o.Append(m, Xform.Scale(-1f, 1f, 1f));
        return o;
    }

    /// <summary>소품 전부를 테이블에 늘어놓고 한눈에 견준다.</summary>
    static void Items(SceneDump s)
    {
        foreach (StagePiece p in StagePlan.Pieces)
            if (p.group == StageGroup.Room && p.name != "Stand" && p.name != "Dial Frame") s.Draw(p.mesh, p.build, Xform.Move(p.at), p.skin, White, p.casts, 1f, p.name == "Neon" ? 5f : 1f);
        int i = 0;
        foreach (string id in ItemModels.Ids)
        {
            Vec3f box = ItemModels.BoxOf(DefOf(id));
            float x = (i % 8 - 3.5f) * 0.128f, z = 0.27f - (i / 8) * 0.145f;
            if (id == PrototypeContent.Cloth || id == Stage2Items.Rug) { x += 0.02f; }
            string key = id;
            s.Draw(id, () => ItemModels.Unit(key, box), Xform.Move(x, StageGeometry.TableY + (DefOf(id).IsCover ? 0.047f : box.y * 0.5f) + 0.001f, z) * Xform.Scale(box.x, box.y, box.z), Skin.Painted, White);
            i++;
        }
        var rig = new NoirRig();
        rig.Set(new NoirMood(), 3f);
        rig.Lens = new Vec4f(1.0f, 0.5f, 0.010f, 0.030f);
        s.Shot("all", 1920, 1080, V3.Of(0f, 0.10f, -0.86f), V3.Of(0f, -0.455f, 0.035f), 44f, rig);
    }

    /// <summary>장식을 가까이서 본다.</summary>
    static void Parts(SceneDump s)
    {
        Room(s, 0f);
        Treasure(s, 1, 0f, 7, 26, 12);
        var mood = new NoirMood();
        var rig = new NoirRig();
        Action<string, Vec3f, Vec3f, float> close = (name, pos, target, fov) =>
        {
            rig.Set(mood, 3f);
            rig.Lens = new Vec4f(V3.Dist(pos, target), 0.20f, 0.012f, 0.040f);
            s.Shot(name, 960, 640, pos, target, fov, rig);
        };
        close("arm", V3.Of(-0.15f, 0.10f, -0.50f), V3.Of(-0.17f, 0.01f, 0f), 40f);
        close("base", V3.Of(0.12f, -0.22f, -0.52f), V3.Of(0f, -0.36f, 0f), 36f);
        close("dial", V3.Of(0f, 0.30f, -0.62f), V3.Of(0f, 0.17f, 0f), 40f);
        rig.Set(mood, 3f);
        rig.Lens = new Vec4f(1.6f, 3f, 0.012f, 0.040f);
        rig.Beam.x = 0f;
        s.Shot("window", 960, 640, V3.Of(0f, 0.42f, 0.25f), V3.Of(0f, 0.42f, 1.6f), 66f, rig);
        close("gold", V3.Of(0.24f, -0.12f, -0.36f), V3.Of(0.295f, -0.25f, 0f), 34f);
        close("foot", V3.Of(-0.20f, -0.33f, -0.30f), V3.Of(-0.06f, -0.42f, -0.05f), 30f);
    }

    static void Stage(SceneDump s)
    {
        Room(s, 1.5f);
        Treasure(s, -1, 1.5f, 11, 26, 12);
        Treasure(s, 1, 1.5f, 7, 10, 5);
        var mood = new NoirMood();
        var rig = new NoirRig();

        rig.Set(mood, 12.3f);
        rig.Lens.x = 1.30f;
        s.Shot("wide", 1280, 720, V3.Of(0f, 0.16f, -1.42f), V3.Of(0f, 0.00f, 0f), 42f, rig);

        rig.Set(mood, 12.3f);
        rig.Lens.x = 1.32f;
        s.Shot("place", 1280, 720, V3.Of(0f, 0.42f, -1.22f), V3.Of(0f, -0.12f, 0f), 40f, rig);

        rig.Set(mood, 12.3f);
        rig.Lens = new Vec4f(0.62f, 0.10f, 0.022f, 0.055f);
        s.Shot("pan", 720, 1280, V3.Of(-0.24f, -0.17f, -0.60f), V3.Of(-0.30f, -0.17f, 0f), 46f, rig);
    }
}
