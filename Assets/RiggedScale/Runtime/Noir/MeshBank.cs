using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RiggedScale.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiggedScale
{
    /// <summary>
    /// 코드로 만든 모양(MeshData)을 유니티 메시로 바꿔 이름으로 들고 있는다. 모양을 만드는 일은 다른 스레드에서 미리 해 두고,
    /// 유니티 메시로 옮기는 것만 메인 스레드에서 한다. 판을 다시 시작해도 다시 만들지 않는다.
    /// </summary>
    static class MeshBank
    {
        static readonly Dictionary<string, Mesh> Ready = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Task<MeshData>> Baking = new Dictionary<string, Task<MeshData>>();

        static bool Has(string name)
        {
            Mesh mesh;
            return Ready.TryGetValue(name, out mesh) && mesh != null;
        }

        /// <summary>곧 쓸 모양을 다른 스레드에서 만들기 시작한다. 이미 있거나 만드는 중이면 아무 일도 하지 않는다.</summary>
        public static void Bake(string name, Func<MeshData> build)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (!Has(name) && !Baking.ContainsKey(name)) Baking[name] = Task.Run(build);
#endif
        }

        /// <summary>이름의 메시. 아직 만드는 중이면 기다리고, 시작하지 않았으면 여기서 만든다.</summary>
        public static Mesh Get(string name, Func<MeshData> build)
        {
            Mesh mesh;
            if (Ready.TryGetValue(name, out mesh) && mesh != null) return mesh;
            Task<MeshData> task;
            MeshData data;
            if (Baking.TryGetValue(name, out task))
            {
                Baking.Remove(name);
                data = task.GetAwaiter().GetResult();
            }
            else data = build();
            mesh = ToMesh(name, data);
            Ready[name] = mesh;
            return mesh;
        }

        public static Mesh ToMesh(string name, MeshData data)
        {
            int n = data.VertexCount;
            var pos = new Vector3[n];
            var nrm = new Vector3[n];
            var uv = new Vector2[n];
            var color = new Color[n];
            var mat = new Vector4[n];
            for (int i = 0; i < n; i++)
            {
                Vec3f p = data.pos[i], m = data.nrm[i];
                Paint c = data.paint[i];
                pos[i] = new Vector3(p.x, p.y, p.z);
                nrm[i] = new Vector3(m.x, m.y, m.z);
                uv[i] = new Vector2(data.uv[i].x, data.uv[i].y);
                color[i] = new Color(c.r, c.g, c.b, c.tint);
                mat[i] = new Vector4(c.metal, c.rough, c.glow, c.cavity);
            }
            var mesh = new Mesh { name = "rs " + name, indexFormat = n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(pos);
            mesh.SetNormals(nrm);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, mat);
            mesh.SetColors(color);
            mesh.SetTriangles(data.tri, 0, true);
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>소품의 메시. 크기 1짜리라 물건의 localScale이 곧 실제 크기다. 모델이 없는 소품(데이터로 새로 넣은 것)은 제 색의 상자다.</summary>
        public static Mesh Item(ItemDef def)
        {
            Mesh mesh;
            if (Items.TryGetValue(def, out mesh) && mesh != null) return mesh;
            if (Items.Count > 200) Items.Clear();       // 판마다 소품 목록이 새로 만들어진다
            Items[def] = mesh = ItemModels.Has(def.id) ? GetItem(def.id, ItemModels.BoxOf(def)) : Cube(0f, 0f, 0.55f);
            return mesh;
        }

        static readonly Dictionary<ItemDef, Mesh> Items = new Dictionary<ItemDef, Mesh>();
        static Mesh GetItem(string id, Vec3f box) { return Get(ItemKey(id, box), () => ItemModels.Unit(id, box)); }

        public static void BakeItem(ItemDef def)
        {
            if (!ItemModels.Has(def.id)) return;
            Vec3f box = ItemModels.BoxOf(def);
            string id = def.id;
            Bake(ItemKey(id, box), () => ItemModels.Unit(id, box));
        }

        static string ItemKey(string id, Vec3f box) { return "item " + id + " " + box.x + " " + box.y + " " + box.z; }

        /// <summary>한 변이 1인 상자. 색은 물건의 색(_Color)을 그대로 쓴다. glow면 스스로 옅게 빛난다.</summary>
        public static Mesh Cube(float glow, float metal, float rough)
        {
            return Get("cube " + glow + " " + metal + " " + rough,
                () => Shapes.Box(1f, 1f, 1f, 0f, Paint.Of(1f, 1f, 1f, metal, rough).Tinted(1f).Glow(glow)));
        }
    }
}
