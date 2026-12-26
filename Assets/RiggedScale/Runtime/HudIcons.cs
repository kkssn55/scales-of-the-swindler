using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>
    /// 가방과 상점의 소품 그림을 한 장에 모은 것. 그림은 모델을 다른 스레드에서 그려 만들고(ItemIcon), 다 된 것부터 옮긴다.
    /// 판을 다시 시작해도 다시 만들지 않는다. 색에는 알파를 미리 곱해 둔다: 작게 줄여도 가장자리에 검은 테가 생기지 않는다.
    /// </summary>
    public static class HudIcons
    {
        const int Columns = 8, Cell = 176, Pad = 8;         // 칸 사이의 여백은 밉맵이 옆 그림과 섞이지 않게 한다

        static readonly Dictionary<string, int> cells = new Dictionary<string, int>();
        static readonly HashSet<string> drawn = new HashSet<string>();
        static readonly ConcurrentQueue<KeyValuePair<string, Color32[]>> done = new ConcurrentQueue<KeyValuePair<string, Color32[]>>();
        static Texture2D sheet;
        static int waiting;
        static float uploadedAt = -1f;

        public static Texture Sheet { get { return sheet; } }
        /// <summary>아직 그리는 중인 그림의 수.</summary>
        public static int Waiting { get { return waiting; } }

        /// <summary>그 소품들과 현금, 압축 금괴의 그림을 만들기 시작한다. 먼저 쓸 것을 앞에 준다. 이미 있으면 아무 일도 하지 않는다.</summary>
        public static void Begin(ItemDef[] first, ItemDef[] rest)
        {
            if (sheet == null) LoadAtlas();
            var wanted = new List<ItemDef>();
            Want(wanted, first);
            if (!Known(Bag.CashSackDef, wanted)) wanted.Add(Bag.CashSackDef);
            Want(wanted, rest);
            if (!Known(Bag.CompressedGoldDef, wanted)) wanted.Add(Bag.CompressedGoldDef);
            if (wanted.Count == 0 && sheet != null) return;
            if (sheet == null) { cells.Clear(); drawn.Clear(); }
            int need = cells.Count + wanted.Count, rows = Mathf.Max(4, (need + Columns - 1) / Columns);
            if (sheet == null || sheet.height < rows * Cell)
            {
                // 칸이 모자라면(데이터로 소품을 더 넣었을 때) 큰 종이에 처음부터 다시 그린다
                if (sheet != null)
                {
                    UnityEngine.Object.Destroy(sheet);
                    cells.Clear();
                    drawn.Clear();
                    wanted.Clear();
                    Want(wanted, first);
                    wanted.Add(Bag.CashSackDef);
                    Want(wanted, rest);
                    wanted.Add(Bag.CompressedGoldDef);
                }
                sheet = new Texture2D(Columns * Cell, rows * Cell, TextureFormat.RGBA32, true) { name = "rs icons", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, mipMapBias = -0.4f, anisoLevel = 0, hideFlags = HideFlags.HideAndDontSave };
                sheet.SetPixels32(new Color32[Columns * Cell * rows * Cell]);
                sheet.Apply(true);
            }
            for (int i = 0; i < wanted.Count; i++) cells[wanted[i].id] = cells.Count;
            waiting += wanted.Count;
#if UNITY_WEBGL && !UNITY_EDITOR
            Work(wanted);
#else
            Task.Run(() => Work(wanted));
#endif
        }

        static void Want(List<ItemDef> wanted, ItemDef[] defs)
        {
            for (int i = 0; defs != null && i < defs.Length; i++)
                if (defs[i] != null && !Known(defs[i], wanted)) wanted.Add(defs[i]);
        }

        static bool Known(ItemDef def, List<ItemDef> wanted)
        {
            if (sheet != null && cells.ContainsKey(def.id)) return true;
            for (int i = 0; i < wanted.Count; i++) if (wanted[i].id == def.id) return true;
            return false;
        }

        // In a release, avoid CPU-rasterizing all 32 models during the first
        // frame on the browser's single thread. Custom IDs still use Work().
        static void LoadAtlas()
        {
            TextAsset file = Resources.Load<TextAsset>("ScaleIcons");
            if (file == null) return;
            using (var input = new System.IO.BinaryReader(new System.IO.MemoryStream(file.bytes)))
            {
                int n = input.ReadInt32();
                var names = new string[n];
                for (int i = 0; i < n; i++) names[i] = input.ReadString();
                var png = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!png.LoadImage(input.ReadBytes((int)(input.BaseStream.Length - input.BaseStream.Position))))
                {
                    UnityEngine.Object.Destroy(png);
                    return;
                }
                sheet = png;
                sheet.name = "rs icons";
                sheet.filterMode = FilterMode.Trilinear;
                sheet.wrapMode = TextureWrapMode.Clamp;
                sheet.mipMapBias = -0.4f;
                sheet.hideFlags = HideFlags.HideAndDontSave;
                cells.Clear();
                drawn.Clear();
                for (int i = 0; i < n; i++) { cells[names[i]] = i; drawn.Add(names[i]); }
            }
        }

#if UNITY_EDITOR
        public static void BakeAtlas(string path)
        {
            var defs = new List<ItemDef>(Stage2Items.All()) { Bag.CashSackDef, Bag.CompressedGoldDef };
            var atlas = new Texture2D(Columns * Cell, Cell * ((defs.Count + Columns - 1) / Columns), TextureFormat.RGBA32, false);
            try
            {
                atlas.SetPixels32(new Color32[atlas.width * atlas.height]);
                using (var output = new System.IO.BinaryWriter(System.IO.File.Create(path)))
                {
                    output.Write(defs.Count);
                    for (int i = 0; i < defs.Count; i++)
                    {
                        output.Write(defs[i].id);
                        Color32[] picture = DrawItem(defs[i]);
                        atlas.SetPixels32(i % Columns * Cell + Pad, i / Columns * Cell + Pad, ItemIcon.Px, ItemIcon.Px, picture);
                    }
                    atlas.Apply(false);
                    output.Write(atlas.EncodeToPNG());
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(atlas); }
        }
#endif

        static Color32[] DrawItem(ItemDef item)
        {
            byte[] raw = ItemIcon.Draw(item, ItemIcon.Px);
            var picture = new Color32[raw.Length / 4];
            for (int k = 0; k < picture.Length; k++)
            {
                int a = raw[k * 4 + 3];
                picture[k] = new Color32((byte)(raw[k * 4] * a / 255), (byte)(raw[k * 4 + 1] * a / 255), (byte)(raw[k * 4 + 2] * a / 255), (byte)a);
            }
            return picture;
        }

        static void Work(List<ItemDef> wanted)
        {
            for (int i = 0; i < wanted.Count; i++)
            {
                Color32[] picture = null;
                try { picture = DrawItem(wanted[i]); }
                catch (Exception e) { Debug.LogException(e); }
                done.Enqueue(new KeyValuePair<string, Color32[]>(wanted[i].id, picture));
            }
        }

        /// <summary>다 된 그림을 종이에 옮긴다. 메인 스레드에서 프레임마다 부른다. 밉맵을 다시 만드는 값이 있어 몇 장씩 모아서 한다.</summary>
        public static void Upload()
        {
            if (sheet == null || done.IsEmpty) return;
            float now = Time.realtimeSinceStartup;
            if (done.Count < waiting && now - uploadedAt < 0.15f) return;
            uploadedAt = now;
            KeyValuePair<string, Color32[]> one;
            bool any = false;
            while (done.TryDequeue(out one))
            {
                waiting--;
                int cell;
                if (one.Value == null || !cells.TryGetValue(one.Key, out cell)) continue;
                sheet.SetPixels32(cell % Columns * Cell + Pad, cell / Columns * Cell + Pad, ItemIcon.Px, ItemIcon.Px, one.Value);
                drawn.Add(one.Key);
                any = true;
            }
            if (any) sheet.Apply(true);
        }

        /// <summary>그림의 자리 (왼쪽 위와 오른쪽 아래). 아직 안 그렸으면 false.</summary>
        public static bool Find(string id, out Vec2f topLeft, out Vec2f bottomRight)
        {
            topLeft = bottomRight = default(Vec2f);
            int cell;
            if (sheet == null || !drawn.Contains(id) || !cells.TryGetValue(id, out cell)) return false;
            float x = cell % Columns * Cell + Pad, y = cell / Columns * Cell + Pad, w = sheet.width, h = sheet.height;
            topLeft = new Vec2f(x / w, (y + ItemIcon.Px) / h);
            bottomRight = new Vec2f((x + ItemIcon.Px) / w, y / h);
            return true;
        }
    }
}
