using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using RiggedScale.Core;

// 장면을 파일로 뽑는다: dotnet run -- <나갈 폴더> <장면 이름>...
// 그다음 node shot.js <폴더>가 WebGL로 그려 PNG를 만든다. 자세한 쓰임은 README의 "그림을 Unity 밖에서 보기".
static class Program
{
    static int Main(string[] args)
    {
        if (args.Length < 1) { Console.WriteLine("usage: NoirPreview <outDir> [setup...]"); return 1; }
        if (args[0] == "check") return MeshCheck.Run(args);
        string dir = args[0];
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, "noise.bin"), NoirTextures.NoiseTile());
        File.WriteAllBytes(Path.Combine(dir, "relief.bin"), NoirTextures.CoinRelief());
        // 가방과 상점의 그림
        foreach (string id in ItemIcon.Ids)
        {
            string file = Path.Combine(dir, "icon-" + id + ".bin");
            if (File.Exists(file)) continue;
            byte[] px = id == "cash" ? ItemIcon.Draw(Bag.CashSackDef, ItemIcon.Px) : id == "compressed_gold" ? ItemIcon.Draw(Bag.CompressedGoldDef, ItemIcon.Px) : ItemIcon.Draw(Setups.DefOf(id), ItemIcon.Px);
            File.WriteAllBytes(file, px);
        }
        var names = new List<string>();
        for (int i = 1; i < args.Length; i++) names.Add(args[i]);
        if (names.Count == 0) names.AddRange(Setups.Names);
        foreach (string name in names)
        {
            var scene = new SceneDump();
            Setups.Build(name, scene);
            scene.Save(dir, name);
            Console.WriteLine(name + ": " + scene.Summary());
        }
        return 0;
    }
}

/// <summary>모델이 멀쩡한지 숫자로 본다: dotnet run -- check [이름...]. 면이 뒤집혔거나 값이 깨졌으면 BAD가 붙는다.</summary>
static class MeshCheck
{
    public static int Run(string[] args)
    {
        int bad = 0;
        foreach (string id in ItemModels.Ids)
            if (args.Length < 2 || Array.IndexOf(args, id) > 0)
            {
                Vec3f box = ItemModels.BoxOf(Setups.DefOf(id));
                bad += Line(id, () => ItemModels.Build(id), box);
            }
        foreach (string id in PropModels.Ids)
            if (args.Length < 2 || Array.IndexOf(args, id) > 0) bad += Line(id, () => PropModels.Build(id), V3.Zero);
        if (args.Length < 2)
            foreach (StagePiece p in StagePlan.Pieces) bad += Line(p.name, p.build, V3.Zero);
        Console.WriteLine(bad == 0 ? "all good" : bad + " BAD");
        return bad == 0 ? 0 : 1;
    }

    static int Line(string name, Func<MeshData> build, Vec3f box)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        MeshData m = build();
        long ms = clock.ElapsedMilliseconds;
        int against = 0;
        double volume = 0;
        bool broken = false;
        for (int i = 0; i < m.tri.Count; i += 3)
        {
            Vec3f a = m.pos[m.tri[i]], b = m.pos[m.tri[i + 1]], c = m.pos[m.tri[i + 2]];
            Vec3f n = V3.Cross(V3.Sub(b, a), V3.Sub(c, a)), v = V3.Add(m.nrm[m.tri[i]], V3.Add(m.nrm[m.tri[i + 1]], m.nrm[m.tri[i + 2]]));
            if (V3.Len(n) > 1e-12f && V3.Dot(V3.Norm(n), v) < -0.2f) against++;
            volume += V3.Dot(a, V3.Cross(b, c)) / 6.0;
        }
        foreach (Vec3f p in m.pos) if (float.IsNaN(p.x + p.y + p.z)) broken = true;
        foreach (Vec3f n in m.nrm) if (float.IsNaN(n.x + n.y + n.z)) broken = true;
        Vec3f lo, hi;
        m.Bounds(out lo, out hi);
        bool bad = broken || against > m.TriangleCount / 50;
        Console.WriteLine("{0,-16}{1,7} tris {2,5} ms  volume {3,8:0.0} cm3  size {4:0.000} {5:0.000} {6:0.000}  y {7:0.000}..{8:0.000}{9}{10}",
            name, m.TriangleCount, ms, volume * 1e6, hi.x - lo.x, hi.y - lo.y, hi.z - lo.z, lo.y, hi.y,
            box.x > 0f ? string.Format("  box {0:0.000} {1:0.000} {2:0.000}", box.x, box.y, box.z) : "", bad ? "  BAD (" + against + " faces against their normals" + (broken ? ", NaN" : "") + ")" : "");
        return bad ? 1 : 0;
    }
}

/// <summary>미리보기 한 장면: 메시, 놓인 것들, 빛, 카메라.</summary>
sealed class SceneDump
{
    readonly Dictionary<string, int> meshIndex = new Dictionary<string, int>();
    readonly List<MeshData> meshes = new List<MeshData>();
    readonly List<string> meshNames = new List<string>();
    readonly StringBuilder draws = new StringBuilder();
    readonly StringBuilder shots = new StringBuilder();
    int drawCount, triangles;

    static string N(float v) { return v.ToString("R", CultureInfo.InvariantCulture); }
    static string V(Vec3f v) { return "[" + N(v.x) + "," + N(v.y) + "," + N(v.z) + "]"; }

    public int Mesh(string name, Func<MeshData> build)
    {
        int i;
        if (meshIndex.TryGetValue(name, out i)) return i;
        meshes.Add(build());
        meshNames.Add(name);
        return meshIndex[name] = meshes.Count - 1;
    }

    /// <summary>물건 하나를 놓는다. color는 _Color, skin은 셰이더.</summary>
    public void Draw(string mesh, Func<MeshData> build, Xform at, Skin skin, Vec3f color, bool casts = true, float dim = 1f, float glow = 1f, Vec3f? heat = null, string shader = null,
        string set = null)
    {
        int m = Mesh(mesh, build);
        triangles += meshes[m].TriangleCount;
        if (drawCount++ > 0) draws.Append(",\n");
        draws.Append("{\"mesh\":").Append(m).Append(",\"name\":\"").Append(mesh).Append("\",\"skin\":").Append((int)skin)
            .Append(",\"shader\":\"").Append(shader ?? (skin == Skin.Gem ? "RsGem" : skin == Skin.Window ? "RsWindow" : "RsLit")).Append("\",\"m\":[")
            .Append(N(at.x.x)).Append(',').Append(N(at.x.y)).Append(',').Append(N(at.x.z)).Append(",0,")
            .Append(N(at.y.x)).Append(',').Append(N(at.y.y)).Append(',').Append(N(at.y.z)).Append(",0,")
            .Append(N(at.z.x)).Append(',').Append(N(at.z.y)).Append(',').Append(N(at.z.z)).Append(",0,")
            .Append(N(at.t.x)).Append(',').Append(N(at.t.y)).Append(',').Append(N(at.t.z)).Append(",1]")
            .Append(",\"color\":").Append(V(color)).Append(",\"casts\":").Append(casts ? "true" : "false")
            .Append(",\"dim\":").Append(N(dim)).Append(",\"glow\":").Append(N(glow)).Append(",\"heat\":").Append(V(heat ?? V3.Zero))
            .Append(Only == null ? "" : ",\"only\":\"" + Only + "\"").Append(set == null ? "" : ",\"set\":{" + set + "}").Append('}');
    }

    /// <summary>비어 있지 않으면 그다음에 놓는 것은 이 이름의 카메라(쉼표로 여럿)에서만 보인다.</summary>
    public string Only;

    public static string Set(string name, Vec4f v) { return "\"" + name + "\":[" + N(v.x) + "," + N(v.y) + "," + N(v.z) + "," + N(v.w) + "]"; }
    public static string Set(string name, float v) { return "\"" + name + "\":" + N(v); }

    /// <summary>비치는 것 (RsGhost).</summary>
    public void Ghost(string mesh, Func<MeshData> build, Xform at, Vec4f color)
    {
        Draw(mesh, build, at, Skin.Painted, V3.One, false, 1f, 1f, null, "RsGhost", Set("_Color", color));
    }

    /// <summary>흩어지는 것 (RsPuff). age는 터진 뒤의 시간 (되풀이하는 것은 0).</summary>
    public void Puff(PuffKind kind, Xform at, float age, float power = 1f)
    {
        PuffLook p = Puffs.Of(kind);
        Draw(p.mesh, p.build, at, Skin.Painted, V3.One, false, 1f, 1f, null, "RsPuff",
            Set("_Color", p.color) + "," + Set("_Shape", p.shape) + "," + Set("_Move", p.move) + "," + Set("_Age", age) + "," + Set("_Power", p.power * power));
    }

    int shotCount;

    /// <summary>카메라 하나. 빛은 그때의 rig를 그대로 적는다.</summary>
    public void Shot(string name, int width, int height, Vec3f pos, Vec3f target, float fovDeg, NoirRig rig, HudList hud = null)
    {
        if (shotCount++ > 0) shots.Append(",\n");
        shots.Append("{\"name\":\"").Append(name).Append("\",\"width\":").Append(width).Append(",\"height\":").Append(height)
            .Append(",\"pos\":").Append(V(pos)).Append(",\"target\":").Append(V(target)).Append(",\"fov\":").Append(N(fovDeg)).Append(",\"rig\":{");
        bool first = true;
        foreach (FieldInfo f in typeof(NoirRig).GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!first) shots.Append(',');
            first = false;
            shots.Append("\"_Rs").Append(f.Name).Append("\":[");
            object v = f.GetValue(rig);
            Vec4f[] list = v is Vec4f[] ? (Vec4f[])v : new[] { (Vec4f)v };
            for (int i = 0; i < list.Length; i++)
                shots.Append(i > 0 ? "," : "").Append(N(list[i].x)).Append(',').Append(N(list[i].y)).Append(',').Append(N(list[i].z)).Append(',').Append(N(list[i].w));
            shots.Append(']');
        }
        shots.Append("}");
        if (hud != null) shots.Append(",\n\"hud\":").Append(Screen(hud, HudLayout.Scale(width, height)));
        shots.Append("}");
    }

    /// <summary>화면의 글과 단추: 게임이 그리는 것과 같은 메시(HudMesh). 글자 그림은 view.html이 Sheet의 칸에 그린다.</summary>
    static string Screen(HudList hud, float scale)
    {
        var sheet = new Sheet();
        var mesh = new HudMesh();
        mesh.Build(hud, scale, sheet);
        byte[] raw = System.Runtime.InteropServices.MemoryMarshal.AsBytes(new ReadOnlySpan<HudVertex>(mesh.vertices, 0, mesh.count)).ToArray();
        return "{\"height\":" + Sheet.Height + ",\"width\":" + Sheet.Width + ",\"cells\":[" + string.Join(",\n", sheet.cells) + "],\"icons\":[\"" + string.Join("\",\"", ItemIcon.Ids)
            + "\"],\"quads\":" + mesh.count / 4 + ",\"vertices\":\"" + Convert.ToBase64String(raw) + "\"}";
    }

    public string Summary() { return drawCount + " draws, " + meshes.Count + " meshes, " + triangles + " triangles, " + shotCount + " shots"; }

    public void Save(string dir, string name)
    {
        using (var w = new BinaryWriter(File.Create(Path.Combine(dir, name + ".mesh"))))
        {
            w.Write(meshes.Count);
            foreach (MeshData m in meshes)
            {
                w.Write(m.VertexCount);
                w.Write(m.tri.Count);
                for (int i = 0; i < m.VertexCount; i++) { w.Write(m.pos[i].x); w.Write(m.pos[i].y); w.Write(m.pos[i].z); }
                for (int i = 0; i < m.VertexCount; i++) { w.Write(m.nrm[i].x); w.Write(m.nrm[i].y); w.Write(m.nrm[i].z); }
                for (int i = 0; i < m.VertexCount; i++) { w.Write(m.uv[i].x); w.Write(m.uv[i].y); }
                for (int i = 0; i < m.VertexCount; i++) { Paint p = m.paint[i]; w.Write(p.r); w.Write(p.g); w.Write(p.b); w.Write(p.tint); }
                for (int i = 0; i < m.VertexCount; i++) { Paint p = m.paint[i]; w.Write(p.metal); w.Write(p.rough); w.Write(p.glow); w.Write(p.cavity); }
                foreach (int t in m.tri) w.Write(t);
            }
        }
        File.WriteAllText(Path.Combine(dir, name + ".json"), "{\"draws\":[\n" + draws + "],\n\"shots\":[\n" + shots + "]}\n");
    }
}

/// <summary>Unity의 글꼴 그림을 대신하는 것: 쓰이는 글자마다 칸을 하나 주고, 그 칸에 글자를 그리는 일은 캔버스에 맡긴다.</summary>
sealed class Sheet : IHudArt
{
    public const int Width = 2048, Height = 4096, Pad = 3;
    public readonly List<string> cells = new List<string>();
    readonly Dictionary<(HudFont, char, int), HudGlyph> ready = new Dictionary<(HudFont, char, int), HudGlyph>();
    readonly string[] icons = ItemIcon.Ids;
    int x, y, row;

    public bool Glyph(HudFont font, char c, int px, out HudGlyph glyph)
    {
        if (ready.TryGetValue((font, c, px), out glyph)) return true;
        int advance = HudFonts.Advance(font, c);
        if (advance == 0) return false;
        int w = (int)Math.Ceiling(advance * px * 0.001f) + Pad * 2 + px / 8, up = (int)Math.Ceiling(px * 1.05f) + Pad, h = up + (int)Math.Ceiling(px * 0.35f) + Pad;
        if (x + w > Width) { x = 0; y += row; row = 0; }
        if (y + h > Height) throw new InvalidOperationException("글자 그림이 가득 찼다");
        glyph = new HudGlyph { minX = -Pad, maxX = w - Pad, maxY = up, minY = up - h, topLeft = At(x, y), topRight = At(x + w, y), bottomRight = At(x + w, y + h), bottomLeft = At(x, y + h) };
        cells.Add("[\"" + font + "\"," + (int)c + "," + px + "," + (x + Pad) + "," + (y + up) + "]");
        ready.Add((font, c, px), glyph);
        x += w;
        row = Math.Max(row, h);
        return true;
    }

    static Vec2f At(int x, int y) { return new Vec2f(x / (float)Width, y / (float)Height); }

    /// <summary>그림은 여덟 칸씩 네 줄, 한 칸은 176픽셀이고 그림은 그 안의 160픽셀이다 (HudIcons와 같다).</summary>
    public bool Icon(string id, out Vec2f topLeft, out Vec2f bottomRight)
    {
        int i = Array.IndexOf(icons, id);
        topLeft = new Vec2f((i % 8 * 176 + 8) / 1408f, (i / 8 * 176 + 8) / 704f);
        bottomRight = new Vec2f((i % 8 * 176 + 168) / 1408f, (i / 8 * 176 + 168) / 704f);
        return i >= 0;
    }
}
