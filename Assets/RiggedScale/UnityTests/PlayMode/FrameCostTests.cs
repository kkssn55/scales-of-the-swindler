using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using RiggedScale.Core;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace RiggedScale.Tests
{
    /// <summary>한 프레임이 어디에 시간을 쓰는지 카메라와 재질을 하나씩 끄며 잰다 (임시 진단).</summary>
    public sealed class FrameCostTests
    {
        static readonly Dictionary<string, int> drawn = new Dictionary<string, int>();
        static float Now { get { return Time.realtimeSinceStartup; } }

        static void Say(string text) { Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", "[진단] " + text); }
        static void Pre(Camera c) { FrameProbe.Mark("카메라 앞"); }
        static void Post(Camera c)
        {
            FrameProbe.Mark("카메라 " + c.name);
            int n;
            drawn.TryGetValue(c.name, out n);
            drawn[c.name] = n + 1;
        }

        static IEnumerator Measure(string what, int frames, float limitSec)
        {
            FrameProbe.Clear();
            drawn.Clear();
            float from = Now;
            for (int i = 0; i < frames && Now - from < limitSec; i++) yield return null;
            string cams = "";
            foreach (KeyValuePair<string, int> d in drawn) cams += " " + d.Key + "×" + d.Value;
            Say(what + ": " + FrameProbe.Report(5) + " | 그린 카메라:" + (cams.Length > 0 ? cams : " 없음"));
        }

        static void Picture(PrototypeGame game, string what)
        {
            FrameProbe.Clear();
            FrameProbe.Mark("앞");
            var watch = Stopwatch.StartNew();
            game.HudPicture();
            Say("화면 그림, " + what + ": " + watch.ElapsedMilliseconds + "ms |" + FrameProbe.Report(8));
        }

        static Texture2D one;
        static void Sync(RenderTexture of)
        {
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = of;
            if (one == null) one = new Texture2D(1, 1, TextureFormat.RGBAHalf, false);
            one.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0, false);
            RenderTexture.active = before;
        }

        static string Render(Camera cam)
        {
            string text = "";
            for (int i = 0; i < 3; i++)
            {
                var watch = Stopwatch.StartNew();
                cam.Render();
                long asked = watch.ElapsedMilliseconds;
                Sync(cam.targetTexture);
                text += " " + asked + "+" + (watch.ElapsedMilliseconds - asked) + "ms";
            }
            return text;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator A_WhereTheTimeGoes()
        {
            FrameProbe.On = true;
            FrameProbe.WatchLoop();
            Camera.onPreRender += Pre;
            Camera.onPostRender += Post;
            PrototypeGame game = new GameObject("RiggedScale Prototype (cost)").AddComponent<PrototypeGame>();
            yield return null;
            yield return null;
            game.IgnoreFocus = true;
            RunController rc = game.Run;
            Camera scene = Camera.main;
            foreach (Camera c in Resources.FindObjectsOfTypeAll<Camera>())
                Say("카메라 " + c.name + ": " + (c.isActiveAndEnabled ? "켜짐" : "꺼짐") + ", 마스크 " + c.cullingMask + ", 깊이 " + c.depth
                    + ", " + (c.targetTexture != null ? c.targetTexture.name + " " + c.targetTexture.width + "x" + c.targetTexture.height + " msaa " + c.targetTexture.antiAliasing : "화면"));
            Say("화면 " + Screen.width + "x" + Screen.height + ", 화면 없이 " + Application.isBatchMode + ", 에디터 " + Application.isEditor + ", " + SystemInfo.graphicsDeviceName + ", 프로세서 " + SystemInfo.processorCount);

            yield return Measure("소개", 10, 20f);
            float from = Now;
            while (rc.State != DealState.Placement && Now - from < 60f) yield return null;
            game.HoldTime = true;
            yield return Measure("배치", 20, 40f);
            Picture(game, "하나");
            yield return null;
            Picture(game, "둘");
            yield return null;
            Picture(game, "셋");
            yield return Measure("배치 다시", 10, 40f);

            int mask = scene.cullingMask;
            scene.cullingMask = 0;
            yield return Measure("장면 카메라가 아무것도 안 그림", 20, 40f);
            Picture(game, "장면은 비움, 하나");
            yield return null;
            Picture(game, "장면은 비움, 둘");
            yield return null;
            scene.enabled = false;
            yield return Measure("장면 카메라 끔", 20, 40f);
            Picture(game, "장면 끔");
            yield return null;

            // 재질마다 한 장을 그리는 값: 부른 시간 + 다 그릴 때까지 기다린 시간. 첫 장에는 셰이더를 옮기는 값이 들어 있다
            scene.cullingMask = mask;
            from = Now;
            var by = new Dictionary<Material, List<Renderer>>();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.sharedMaterial == null) continue;
                List<Renderer> list;
                if (!by.TryGetValue(r.sharedMaterial, out list)) by[r.sharedMaterial] = list = new List<Renderer>();
                if (r.enabled) list.Add(r);
            }
            foreach (List<Renderer> list in by.Values) foreach (Renderer r in list) r.enabled = false;
            Say("빈 장면:" + Render(scene));
            foreach (KeyValuePair<Material, List<Renderer>> pair in by)
            {
                if (Now - from > 300f) break;
                long tris = 0;
                foreach (Renderer r in pair.Value)
                {
                    r.enabled = true;
                    var f = r.GetComponent<MeshFilter>();
                    if (f != null && f.sharedMesh != null) tris += f.sharedMesh.GetIndexCount(0) / 3;
                }
                Say(pair.Key.name + " (" + pair.Key.shader.name + "), 물건 " + pair.Value.Count + ", 삼각형 " + tris + ":" + Render(scene));
                foreach (Renderer r in pair.Value) r.enabled = false;
                yield return null;
            }
            foreach (List<Renderer> list in by.Values) foreach (Renderer r in list) r.enabled = true;
            Say("모두:" + Render(scene));
            Say("모두 다시:" + Render(scene));

            Camera.onPreRender -= Pre;
            Camera.onPostRender -= Post;
            FrameProbe.On = false;
            Object.Destroy(game.gameObject);
            yield return null;
        }
    }
}
