using System.Collections.Generic;
using RiggedScale.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiggedScale
{
    /// <summary>
    /// 화면 목록(HudList)을 그린다. HudMesh가 만든 사각형을 메시 하나에 담아 RsHud 셰이더로 한 번에 그린다.
    /// 글자는 Unity의 동적 글꼴에서 가져온다: 그리기 전에 이번 프레임의 글자를 모두 부탁하고, 글꼴 그림이 새로 짜였으면 다시 부탁한다.
    /// </summary>
    sealed class HudPainter : IHudArt
    {
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.UNorm8, 4),
        };
        static readonly int[] FontIds = { Shader.PropertyToID("_FontSans"), Shader.PropertyToID("_FontBlack"), Shader.PropertyToID("_FontSerif") };
        static readonly int IconsId = Shader.PropertyToID("_Icons");
        static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 100000f);

        readonly HudMesh quads = new HudMesh();
        readonly Font[] fonts = new Font[3];
        readonly Material material;
        readonly Mesh mesh;
        int capacity;               // 메시에 잡아 둔 정점 수
        bool rebuilt;

        /// <summary>셰이더와 글꼴이 다 있는가. 없으면 화면의 글과 단추가 나오지 않는다.</summary>
        public bool Supported { get; private set; }
        /// <summary>마지막 프레임의 사각형 수 (테스트와 스크린샷 확인용).</summary>
        public int Quads { get { return quads.count / 4; } }
        /// <summary>글꼴에서 가져오지 못한 글자 수 (마지막 프레임).</summary>
        public int Missing { get; private set; }

        public HudPainter()
        {
            Shader shader = Resources.Load<Shader>("Noir/RsHud");
            Supported = shader != null && shader.isSupported;
            for (int i = 0; i < fonts.Length; i++)
            {
                fonts[i] = Resources.Load<Font>("Fonts/" + HudFonts.Files[i]);
                if (fonts[i] == null) Supported = false;
            }
            if (!Supported)
            {
                Debug.LogError("[화면] RsHud 셰이더나 Resources/Fonts의 글꼴을 읽지 못해 글과 단추를 그릴 수 없다");
                return;
            }
            material = new Material(shader) { name = "rs hud", hideFlags = HideFlags.HideAndDontSave };
            mesh = new Mesh { name = "rs hud", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            Font.textureRebuilt += OnRebuilt;
        }

        public void Dispose()
        {
            Font.textureRebuilt -= OnRebuilt;
            if (material != null) Object.Destroy(material);
            if (mesh != null) Object.Destroy(mesh);
        }

        void OnRebuilt(Font font)
        {
            for (int i = 0; i < fonts.Length; i++) if (fonts[i] == font) rebuilt = true;
        }

        /// <summary>한 프레임을 그린다. OnGUI의 Repaint에서 부른다. scale은 화면 단위 하나의 픽셀 수, width와 height는 화면의 픽셀이다.</summary>
        public void Draw(HudList list, float scale, int width, int height)
        {
            if (!Supported) return;
            HudIcons.Upload();
            FrameProbe.Mark("화면 소품");
            // 글꼴 그림이 좁아 새로 짜이면 앞에서 부탁한 글자의 자리도 바뀐다: 다시 한 바퀴 부탁한다
            for (int turn = 0; turn < 3; turn++)
            {
                rebuilt = false;
                Request(list, scale);
                if (!rebuilt) break;
            }
            FrameProbe.Mark("화면 글자");
            Missing = 0;
            quads.Build(list, scale, this);
            FrameProbe.Mark("화면 사각형");
            if (quads.count == 0) return;
            Fill();
            for (int i = 0; i < fonts.Length; i++) material.SetTexture(FontIds[i], fonts[i].material.mainTexture);
            material.SetTexture(IconsId, HudIcons.Sheet);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, width, height, 0f);
            if (material.SetPass(0)) Graphics.DrawMeshNow(mesh, Matrix4x4.identity);
            else Debug.LogError("[화면] RsHud 셰이더를 걸지 못했다");
            GL.PopMatrix();
        }

        void Request(HudList list, float scale)
        {
            List<HudDraw> draws = list.draws;
            for (int i = 0; i < draws.Count; i++)
                if (draws[i].kind == HudKind.Text) fonts[(int)draws[i].font].RequestCharactersInTexture(draws[i].text, HudMesh.RasterPx(draws[i].h * scale), FontStyle.Normal);
        }

        void Fill()
        {
            if (capacity < quads.vertices.Length)
            {
                capacity = quads.vertices.Length;
                mesh.SetVertexBufferParams(capacity, Layout);
                // 사각형의 순서는 언제나 같으므로 색인은 메시를 늘릴 때 한 번만 만든다
                int n = capacity / 4;
                var index = new int[n * 6];
                for (int i = 0; i < n; i++)
                {
                    index[i * 6] = i * 4;
                    index[i * 6 + 1] = i * 4 + 1;
                    index[i * 6 + 2] = i * 4 + 2;
                    index[i * 6 + 3] = i * 4;
                    index[i * 6 + 4] = i * 4 + 2;
                    index[i * 6 + 5] = i * 4 + 3;
                }
                mesh.SetIndexBufferParams(index.Length, IndexFormat.UInt32);
                mesh.SetIndexBufferData(index, 0, 0, index.Length, Quiet);
                mesh.subMeshCount = 1;
            }
            mesh.SetVertexBufferData(quads.vertices, 0, 0, quads.count, 0, Quiet);
            // 범위를 다시 재지 말라고 했으므로(Quiet) 쓰는 정점 수와 크기도 직접 적는다. 비워 두면 정점이 0개인 메시로 여겨 아무것도 그리지 않는다
            var part = new SubMeshDescriptor(0, quads.count / 4 * 6, MeshTopology.Triangles);
            part.firstVertex = 0;
            part.vertexCount = quads.count;
            part.bounds = Everywhere;
            mesh.SetSubMesh(0, part, Quiet);
            mesh.bounds = Everywhere;
        }

        // ───── HudMesh가 묻는 것 ─────

        bool IHudArt.Glyph(HudFont font, char c, int px, out HudGlyph glyph)
        {
            CharacterInfo info;
            glyph = default(HudGlyph);
            if (!fonts[(int)font].GetCharacterInfo(c, out info, px, FontStyle.Normal))
            {
                Missing++;
                return false;
            }
            glyph.minX = info.minX;
            glyph.maxX = info.maxX;
            glyph.minY = info.minY;
            glyph.maxY = info.maxY;
            glyph.topLeft = To(info.uvTopLeft);
            glyph.topRight = To(info.uvTopRight);
            glyph.bottomRight = To(info.uvBottomRight);
            glyph.bottomLeft = To(info.uvBottomLeft);
            return true;
        }

        bool IHudArt.Icon(string id, out Vec2f topLeft, out Vec2f bottomRight) { return HudIcons.Find(id, out topLeft, out bottomRight); }

        static Vec2f To(Vector2 v) { return new Vec2f(v.x, v.y); }
    }
}
