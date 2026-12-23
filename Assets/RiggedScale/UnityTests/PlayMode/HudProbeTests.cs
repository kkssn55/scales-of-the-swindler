using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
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

        static void Command(Material m, Mesh mesh, int w, int h, bool own)
        {
            var c = new CommandBuffer();
            if (own)
            {
                c.SetRenderTarget(RenderTexture.active);
                c.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0f, w, h, 0f, -1f, 1f));
            }
            else
            {
                GL.PushMatrix();
                GL.LoadPixelMatrix(0f, w, h, 0f);
            }
            c.DrawMesh(mesh, Matrix4x4.identity, m, 0, 0);
            Graphics.ExecuteCommandBuffer(c);
            c.Release();
            if (!own) GL.PopMatrix();
        }

        static Mesh Square(bool wide, bool dynamic)
        {
            var m = new Mesh();
            if (dynamic) m.MarkDynamic();
            if (wide) m.indexFormat = IndexFormat.UInt32;
            m.vertices = new[] { new Vector3(0, 0, 0), new Vector3(320, 0, 0), new Vector3(320, 240, 0), new Vector3(0, 240, 0) };
            m.colors32 = new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            return m;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator HudProbe2()
        {
            PrototypeGame game = new GameObject("probe").AddComponent<PrototypeGame>();
            yield return null;
            yield return null;
            float until = Time.realtimeSinceStartup + 20f;
            while (!(game.Run.State == DealState.Placement && game.Run.StateTime > 0.5f) && Time.realtimeSinceStartup < until) yield return null;
            object painter = Get(game, "painter");
            Debug.Log("[탐침] 스레드 " + SystemInfo.renderingThreadingMode + ", 비동기 컴파일 " + UnityEditor.ShaderUtil.allowAsyncCompilation);
            Hud(game, "준비");
            var hudMat = (Material)Get(painter, "material");
            var mesh = (Mesh)Get(painter, "mesh");
            var plain = new Material(Shader.Find("Hidden/Internal-Colored"));
            Mesh a = Square(false, false), b = Square(true, false), c = Square(false, true);
            Own("네모 16비트", false, (w, h) => Mesh(plain, a, w, h));
            Own("네모 32비트", false, (w, h) => Mesh(plain, b, w, h));
            Own("네모 움직이는 메시", false, (w, h) => Mesh(plain, c, w, h));
            Own("네모 명령 버퍼", false, (w, h) => Command(plain, a, w, h, true));
            Own("네모 다시", false, (w, h) => Mesh(plain, a, w, h));
            Own("화면 메시 기본 셰이더", false, (w, h) => Mesh(plain, mesh, w, h));
            Own("화면 메시 기본 셰이더 명령 버퍼", false, (w, h) => Command(plain, mesh, w, h, true));
            Own("화면 메시 기본 셰이더 명령 버퍼 GL 행렬", false, (w, h) => Command(plain, mesh, w, h, false));
            Own("화면 메시 기본 셰이더 다시", false, (w, h) => Mesh(plain, mesh, w, h));
            Mesh copy = UnityEngine.Object.Instantiate(mesh);
            Own("복사한 메시 기본 셰이더", false, (w, h) => Mesh(plain, copy, w, h));
            Own("네모 행렬을 먼저 건 뒤", false, (w, h) => { GL.PushMatrix(); GL.LoadPixelMatrix(0f, w, h, 0f); GL.modelview = Matrix4x4.identity; plain.SetPass(0); Graphics.DrawMeshNow(a, Vector3.zero, Quaternion.identity); GL.PopMatrix(); });
            Own("네모 z -1", false, (w, h) => { GL.PushMatrix(); GL.LoadPixelMatrix(0f, w, h, 0f); plain.SetPass(0); Graphics.DrawMeshNow(a, Matrix4x4.Translate(new Vector3(0f, 0f, -1f))); GL.PopMatrix(); });
            Own("네모 z -50", false, (w, h) => { GL.PushMatrix(); GL.LoadPixelMatrix(0f, w, h, 0f); plain.SetPass(0); Graphics.DrawMeshNow(a, Matrix4x4.Translate(new Vector3(0f, 0f, -50f))); GL.PopMatrix(); });
            Own("네모 LoadOrtho", false, (w, h) => { GL.PushMatrix(); GL.LoadOrtho(); plain.SetPass(0); Graphics.DrawMeshNow(a, Matrix4x4.Scale(new Vector3(1f / w, 1f / h, 1f))); GL.PopMatrix(); });
            Own("네모 투영을 직접", false, (w, h) => { GL.PushMatrix(); GL.LoadProjectionMatrix(Matrix4x4.Ortho(0f, w, h, 0f, -1f, 1f)); GL.modelview = Matrix4x4.identity; plain.SetPass(0); Graphics.DrawMeshNow(a, Matrix4x4.identity); GL.PopMatrix(); });
            Own("네모 화면 셰이더", false, (w, h) => Mesh(hudMat, a, w, h));
            SubMeshDescriptor all = mesh.GetSubMesh(0);
            foreach (int n in new[] { 1, 10, 100, 300 })
            {
                SubMeshDescriptor part = all;
                part.indexCount = n * 6;
                part.vertexCount = n * 4;
                mesh.SetSubMesh(0, part, MeshUpdateFlags.DontRecalculateBounds);
                Own("화면 메시 " + n + "조각", false, (w, h) => Mesh(hudMat, mesh, w, h));
                if (n <= 100) Own("화면 메시 " + n + "조각 명령 버퍼", false, (w, h) => Command(hudMat, mesh, w, h, true));
            }
            mesh.SetSubMesh(0, all, MeshUpdateFlags.DontRecalculateBounds);
            yield return new WaitForEndOfFrame();
            Own("프레임 끝에서 네모", false, (w, h) => Mesh(plain, a, w, h));
            UnityEngine.Object.Destroy(game.gameObject);
            yield return null;
        }

        const string Shooter = @"
using System; using System.IO; using UnityEditor; using UnityEngine;
[InitializeOnLoad] static class GameViewProbe
{
    const string Out = ""/tmp/p2out/"";
    static bool asked; static int last = -1;
    static GameViewProbe() { EditorApplication.update += Tick; Say(""로드""); }
    static void Say(string s) { File.AppendAllText(Out + ""log.txt"", DateTime.UtcNow.ToString(""HH:mm:ss "") + s + ""\n""); }
    static void Tick()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (!EditorApplication.isPlaying)
        {
            if (asked || EditorApplication.isPlayingOrWillChangePlaymode) return;
            asked = true;
            EditorWindow view = EditorWindow.GetWindow(typeof(Editor).Assembly.GetType(""UnityEditor.GameView""));
            view.Show(); view.Focus();
            Say(""재생, 게임 뷰 "" + view.position);
            EditorApplication.isPlaying = true;
            return;
        }
        Application.runInBackground = true;
        if (Time.frameCount == last) return;
        last = Time.frameCount;
        foreach (MonoBehaviour m in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (m.GetType().Name == ""PrototypeGame"") m.GetType().GetProperty(""IgnoreFocus"").SetValue(m, true);
        if (last <= 5 || last % 10 == 0) Say(""프레임 "" + last + "", "" + Screen.width + ""x"" + Screen.height + "", "" + Time.realtimeSinceStartup.ToString(""0.0"") + ""초"");
        if (last == 6 || last == 25 || last == 60) ScreenCapture.CaptureScreenshot(Out + ""f"" + last.ToString(""00"") + "".png"");
        if (last > 64) { Say(""끝""); EditorApplication.Exit(0); }
    }
}";

        static void CopyTree(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            foreach (string d in Directory.GetDirectories(from)) CopyTree(d, Path.Combine(to, Path.GetFileName(d)));
        }

        /// <summary>에디터를 하나 더, 이번에는 창을 띄워서 켜고 Play를 누른 게임 뷰를 찍는다.</summary>
        [UnityTest, Timeout(1500000)]
        public IEnumerator HudProbeGameView()
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            foreach (string d in new[] { "Assets", "Packages", "ProjectSettings" }) CopyTree(Path.Combine(root, d), "/tmp/p2/" + d);
            Directory.CreateDirectory("/tmp/p2/Assets/Probe/Editor");
            Directory.CreateDirectory("/tmp/p2out");
            File.WriteAllText("/tmp/p2/Assets/Probe/Editor/GameViewProbe.cs", Shooter);
            var screen = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("Xvfb", ":77 -screen 0 1600x1000x24") { UseShellExecute = false });
            yield return new WaitForSecondsRealtime(2f);
            var info = new System.Diagnostics.ProcessStartInfo(UnityEditor.EditorApplication.applicationPath, "-projectPath /tmp/p2 -logFile /tmp/p2out/editor.log -force-glcore") { UseShellExecute = false };
            info.EnvironmentVariables["DISPLAY"] = ":77";
            var editor = System.Diagnostics.Process.Start(info);
            float until = Time.realtimeSinceStartup + 1080f;
            while (!editor.HasExited && Time.realtimeSinceStartup < until) yield return new WaitForSecondsRealtime(1f);
            Debug.Log("[탐침] 창 있는 에디터: " + (editor.HasExited ? "끝남 " + editor.ExitCode : "시간이 다 됐다"));
            if (!editor.HasExited) editor.Kill();
            if (!screen.HasExited) screen.Kill();
            if (File.Exists("/tmp/p2out/log.txt")) foreach (string l in File.ReadAllLines("/tmp/p2out/log.txt")) Debug.Log("[탐침] 창 " + l);
            if (File.Exists("/tmp/p2out/editor.log"))
            {
                string[] log = File.ReadAllLines("/tmp/p2out/editor.log");
                for (int i = Math.Max(0, log.Length - 60); i < log.Length; i++) Debug.Log("[탐침] 기록 " + log[i]);
            }
            foreach (string f in Directory.GetFiles("/tmp/p2out", "*.png"))
            {
                var t = new Texture2D(2, 2);
                t.LoadImage(File.ReadAllBytes(f));
                Report("게임뷰 " + Path.GetFileNameWithoutExtension(f) + " " + t.width + "x" + t.height, t.GetPixels32(), t.width, t.height, 0f, true);
                UnityEngine.Object.Destroy(t);
            }
        }
    }
}
