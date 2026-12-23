using System;
using System.Collections;
using System.Reflection;
using RiggedScale.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace RiggedScale.Tests
{
    /// <summary>임시 진단: 화면 없는 에디터에서 글과 단추의 첫 그림이 왜 비는가. 원인을 찾으면 지운다.</summary>
    public class HudProbeTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        static object Get(object o, string name) { return o.GetType().GetField(name, Any).GetValue(o); }

        static void Report(string name, Color32[] px, int w, int h, float sec, bool show)
        {
            int lit = 0, max = 0;
            for (int i = 0; i < px.Length; i++) { int s = px[i].r + px[i].g + px[i].b; if (s > 24) lit++; if (s > max) max = s; }
            Debug.Log("[탐침] " + name + ": " + (lit * 100f / px.Length).ToString("0.00") + "%, 가장 밝은 값 " + max + ", " + sec.ToString("0.00") + "초");
            if (!show) return;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            t.SetPixels32(px);
            string code = Convert.ToBase64String(t.EncodeToJPG(70));
            UnityEngine.Object.Destroy(t);
            for (int i = 0; i < code.Length; i += 4000) Debug.Log("[탐침그림] " + name.Replace(' ', '_') + " " + i + " " + code.Substring(i, Math.Min(4000, code.Length - i)));
        }

        static void Hud(PrototypeGame game, string name, bool show = false)
        {
            float from = Time.realtimeSinceStartup;
            Color32[] px = game.HudPicture();
            Report(name, px, Screen.width, Screen.height, Time.realtimeSinceStartup - from, show);
        }

        static void Own(string name, bool show, Action<int, int> draw)
        {
            float from = Time.realtimeSinceStartup;
            int w = Screen.width, h = Screen.height;
            RenderTexture before = RenderTexture.active, into = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            RenderTexture.active = into;
            GL.Clear(true, true, Color.black);
            draw(w, h);
            RenderTexture.active = into;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0f, 0f, w, h), 0, 0, false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(into);
            Color32[] px = t.GetPixels32();
            UnityEngine.Object.Destroy(t);
            Report(name, px, w, h, Time.realtimeSinceStartup - from, show);
        }

        static void Mesh(Material m, Mesh mesh, int w, int h)
        {
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, w, h, 0f);
            bool set = m.SetPass(0);
            Graphics.DrawMeshNow(mesh, Matrix4x4.identity);
            GL.PopMatrix();
            if (!set) Debug.Log("[탐침] SetPass가 거짓이다");
        }

        [UnityTest]
        public IEnumerator HudProbe()
        {
            PrototypeGame game = new GameObject("probe").AddComponent<PrototypeGame>();
            yield return null;
            yield return null;
            float until = Time.realtimeSinceStartup + 20f;
            while (!(game.Run.State == DealState.Placement && game.Run.StateTime > 0.5f) && Time.realtimeSinceStartup < until) yield return null;
            object painter = Get(game, "painter");
            Debug.Log("[탐침] " + Screen.width + "x" + Screen.height + ", 셰이더 " + ((Material)Get(painter, "material")).shader.isSupported + ", 소품 그림 " + game.HudIconsWaiting);
            Hud(game, "첫째", true);
            Hud(game, "둘째 같은 프레임");
            yield return null;
            Hud(game, "셋째 다음 프레임", true);
            var material = (Material)Get(painter, "material");
            var mesh = (Mesh)Get(painter, "mesh");
            Debug.Log("[탐침] 메시: 정점 " + mesh.vertexCount + ", 색인 " + mesh.GetIndexCount(0) + ", 부분 정점 " + mesh.GetSubMesh(0).vertexCount + ", 크기 " + mesh.GetSubMesh(0).bounds.size);
            var plain = new Material(Shader.Find("Hidden/Internal-Colored"));
            Own("같은 메시, 기본 셰이더", true, (w, h) => Mesh(plain, mesh, w, h));
            Own("같은 메시, 화면 셰이더", false, (w, h) => Mesh(material, mesh, w, h));
            Own("명령 버퍼", true, (w, h) =>
            {
                var c = new CommandBuffer();
                c.SetRenderTarget(RenderTexture.active);
                c.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0f, w, h, 0f, -1f, 1f));
                c.DrawMesh(mesh, Matrix4x4.identity, material, 0, 0);
                Graphics.ExecuteCommandBuffer(c);
                c.Release();
            });
            Own("한 장 채우기", false, (w, h) => { GL.PushMatrix(); GL.LoadPixelMatrix(0f, w, h, 0f); plain.SetPass(0); GL.Begin(GL.QUADS); GL.Color(Color.white); GL.Vertex3(0, 0, 0); GL.Vertex3(w, 0, 0); GL.Vertex3(w, h, 0); GL.Vertex3(0, h, 0); GL.End(); GL.PopMatrix(); });
            painter.GetType().GetField("capacity", Any).SetValue(painter, 0);
            Hud(game, "메시를 새로 잡은 직후");
            Hud(game, "그다음");
            for (int i = 0; i < 20; i++) yield return null;
            Hud(game, "스무 프레임 뒤", true);
            UnityEngine.Object.Destroy(plain);
            UnityEngine.Object.Destroy(game.gameObject);
            yield return null;
        }
    }
}
