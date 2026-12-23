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

        [UnityTest, Timeout(600000)]
        public IEnumerator HudProbe3()
        {
            PrototypeGame game = new GameObject("probe").AddComponent<PrototypeGame>();
            yield return null;
            yield return null;
            float until = Time.realtimeSinceStartup + 20f;
            while (!(game.Run.State == DealState.Placement && game.Run.StateTime > 0.5f) && Time.realtimeSinceStartup < until) yield return null;
            Hud(game, "고친 뒤 첫째", true);
            Hud(game, "고친 뒤 둘째");
            yield return null;
            Hud(game, "고친 뒤 다음 프레임");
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
            // 창 있는 에디터는 시작할 때 대화상자를 띄운다(관리자로 켰다는 것 등). 창 관리자를 두고 Enter를 눌러 넘긴다
            File.WriteAllText("/tmp/p2help.sh", "export DISPLAY=:77\n(apt-get update -qq && apt-get install -y -qq openbox xdotool scrot) > /tmp/p2out/apt.log 2>&1\nopenbox &\nfor i in $(seq 1 60); do\n  sleep 10\n  echo \"$(date +%T) $(xdotool search --onlyvisible --name . getwindowname %@ 2>/dev/null | tr '\\n' '|')\" >> /tmp/p2out/windows.txt\n  [ $((i % 6)) = 2 ] && scrot -o /tmp/p2out/screen$i.png\n  [ -f /tmp/p2out/log.txt ] || xdotool key Return\ndone\n");
            var help = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("bash", "/tmp/p2help.sh") { UseShellExecute = false });
            yield return new WaitForSecondsRealtime(40f);
            var editor = System.Diagnostics.Process.Start(info);
            float until = Time.realtimeSinceStartup + 840f;
            while (!editor.HasExited && Time.realtimeSinceStartup < until) yield return new WaitForSecondsRealtime(1f);
            if (!help.HasExited) help.Kill();
            foreach (string f in new[] { "windows.txt", "apt.log" })
                if (File.Exists("/tmp/p2out/" + f)) { string[] all = File.ReadAllLines("/tmp/p2out/" + f); for (int i = Math.Max(0, all.Length - 25); i < all.Length; i++) Debug.Log("[탐침] " + f + " " + all[i]); }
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
