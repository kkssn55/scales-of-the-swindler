using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine.Rendering;
using UnityEngine;

namespace RiggedScale.EditorTools
{
    // Packed by tools/StageAssets/props.py. The runtime only sees an ordinary
    // Unity mesh. Imported geometry cannot supply scripts, paths or colliders.
    [ScriptedImporter(2, "rsprop")]
    public sealed class ShowcaseImport : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            string name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            string part = name.EndsWith("Far") ? name.Substring(0, name.Length - 3) : name;
            using (var r = new BinaryReader(File.OpenRead(ctx.assetPath)))
            {
                if (r.ReadUInt32() != 0x32505352) throw new InvalidDataException("Expected RSP2");
                int count = r.ReadInt32(), size = r.ReadInt32();
                if (count < 3 || count > 300000 || size < 3 || size > 900000 || size % 3 != 0
                    || r.BaseStream.Length != 12 + count * 32 + size * 4) throw new InvalidDataException(name);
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
                    if (part == "Ring") glow = y > 0.77f ? 2.5f : 1.1f;
                    if (part == "Street") glow = y > 0.75f && y < 0.92f ? 1.85f : 0.08f;
                    if (part == "Pendant") glow = y < 0.12f && normals[i].y < -0.1f ? 1.4f : 0.14f;
                    if (part == "Keeper") glow = 0.31f;
                    surface.Add(new Vector4(0f, 0.72f, glow, 1f));
                }
                int[] triangles = new int[size];
                for (int i = 0; i < size; i++)
                    if ((triangles[i] = r.ReadInt32()) >= count || triangles[i] < 0) throw new InvalidDataException(name);
                var mesh = new Mesh
                {
                    name = name, indexFormat = count >= 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                    vertices = vertices, normals = normals, uv = uv, triangles = triangles
                };
                mesh.RecalculateTangents();
                mesh.SetUVs(1, surface);
                mesh.RecalculateBounds();
                ctx.AddObjectToAsset("mesh", mesh);
                ctx.SetMainObject(mesh);
            }
        }
    }

    // Keep base colour in sRGB. The two data textures are read directly
    // in the shader, never as compressed Unity-style swizzled normal maps.
    public sealed class CounterTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/RiggedScale/Resources/Showcase/")) return;
            var importer = (TextureImporter)assetImporter;
            bool color = assetPath.EndsWith("Map.jpg");
            importer.sRGBTexture = color;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = color ? 2048 : 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.compressionQuality = 85;
            var web = importer.GetPlatformTextureSettings("WebGL");
            web.overridden = true;
            web.maxTextureSize = color ? 1024 : 512;
            web.format = TextureImporterFormat.Automatic;
            importer.SetPlatformTextureSettings(web);
        }
    }
}
