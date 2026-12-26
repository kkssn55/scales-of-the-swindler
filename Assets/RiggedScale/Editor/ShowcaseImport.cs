using System.Collections.Generic;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace RiggedScale.EditorTools
{
    // Packed by tools/StageAssets/props.py. The runtime only sees an ordinary
    // Unity mesh. Imported geometry cannot supply scripts, paths or colliders.
    [ScriptedImporter(1, "rsprop")]
    public sealed class ShowcaseImport : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            string name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            using (var r = new BinaryReader(File.OpenRead(ctx.assetPath)))
            {
                if (r.ReadUInt32() != 0x31505352) throw new InvalidDataException("Expected RSP1");
                int count = r.ReadInt32(), size = r.ReadInt32();
                if (count < 3 || count > 65535 || size < 3 || size > 100000 || size % 3 != 0
                    || r.BaseStream.Length != 12 + count * 32 + size * 2) throw new InvalidDataException(name);
                var vertices = new Vector3[count];
                var normals = new Vector3[count];
                var uv = new Vector2[count];
                var surface = new List<Vector4>(count);
                for (int i = 0; i < count; i++)
                {
                    vertices[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    normals[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    if (!(vertices[i].sqrMagnitude < 4f && normals[i].sqrMagnitude < 2f && uv[i].sqrMagnitude < 16f))
                        throw new InvalidDataException(name);
                    // Emission in the shared noir material. Only the shade's underside glows.
                    float y = vertices[i].y, glow = 0.10f;
                    if (name == "Ring") glow = y > 0.77f ? 2.5f : 1.1f;
                    if (name == "Street") glow = y > 0.75f && y < 0.92f ? 1.85f : 0.08f;
                    if (name == "Pendant") glow = y < 0.12f && normals[i].y < -0.1f ? 1.4f : 0.14f;
                    if (name == "Keeper") glow = 0.16f;
                    surface.Add(new Vector4(0f, 0.72f, glow, 1f));
                }
                int[] triangles = new int[size];
                for (int i = 0; i < size; i++)
                    if ((triangles[i] = r.ReadUInt16()) >= count) throw new InvalidDataException(name);
                var mesh = new Mesh { name = name, vertices = vertices, normals = normals, uv = uv, triangles = triangles };
                mesh.SetUVs(1, surface);
                mesh.RecalculateBounds();
                ctx.AddObjectToAsset("mesh", mesh);
                ctx.SetMainObject(mesh);
            }
        }
    }
}
