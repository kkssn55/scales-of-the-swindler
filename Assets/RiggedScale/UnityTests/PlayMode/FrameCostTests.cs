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

        static void Read(string what, System.Action paint, TextureFormat format, int w, int h)
        {
            var watch = Stopwatch.StartNew();
            RenderTexture before = RenderTexture.active;
            RenderTexture into = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            RenderTexture.active = into;
            GL.Clear(true, true, Color.black);
            if (paint != null) paint();
            long asked = watch.ElapsedMilliseconds;
            var picture = new Texture2D(w, h, format, false);
            picture.ReadPixels(new Rect(0f, 0f, w, h), 0, 0, false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(into);
            Object.Destroy(picture);
            Say("읽기, " + what + " " + format + " " + w + "x" + h + ": " + asked + "+" + (watch.ElapsedMilliseconds - asked) + "ms");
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
            while (rc.StateTime < 0.6f && Now - from < 60f) yield return null;
            game.HoldTime = true;
            yield return Measure("배치", 60, 40f);
            int w = Screen.width, h = Screen.height;
            from = Now;
            for (int turn = 0; turn < 3 && Now - from < 400f; turn++)
            {
                Read("빈 종이", null, TextureFormat.RGB24, w, h);
                yield return null;
                Read("빈 종이", null, TextureFormat.RGBA32, w, h);
                yield return null;
                Read("화면", () => game.PaintHud(), TextureFormat.RGBA32, 1, 1);
                yield return null;
                Read("화면", () => game.PaintHud(), TextureFormat.RGBA32, w, h);
                yield return null;
                Picture(game, "차례 " + turn);
                yield return Measure("쉬기", 100, 40f);
            }
            Camera.onPreRender -= Pre;
            Camera.onPostRender -= Post;
            FrameProbe.On = false;
            Object.Destroy(game.gameObject);
            yield return null;
        }
    }
}
