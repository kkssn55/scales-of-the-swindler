using System.Collections;
using NUnit.Framework;
using RiggedScale.Core;
using UnityEngine;
using UnityEngine.TestTools;

namespace RiggedScale.Tests
{
    /// <summary>한 프레임이 어디에 시간을 쓰는지 소리와 장면을 하나씩 끄며 잰다 (임시 진단).</summary>
    public sealed class FrameCostTests
    {
        static float Now { get { return Time.realtimeSinceStartup; } }

        static IEnumerator Measure(PrototypeGame game, string what, int frames, float limitSec)
        {
            FrameProbe.Clear();
            float from = Now;
            double dsp = AudioSettings.dspTime;
            int gc = System.GC.CollectionCount(0);
            for (int i = 0; i < frames && Now - from < limitSec; i++) yield return null;
            int playing = 0;
            AudioSource[] all = game != null ? game.GetComponentsInChildren<AudioSource>(true) : new AudioSource[0];
            for (int i = 0; i < all.Length; i++) if (all[i].isPlaying) playing++;
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", "[진단] " + what + ": " + FrameProbe.Report(7)
                + " | " + (Now - from).ToString("0.00") + "초 동안 소리 " + (AudioSettings.dspTime - dsp).ToString("0.00") + "초, 켜진 소리 " + playing + "/" + all.Length
                + ", GC " + (System.GC.CollectionCount(0) - gc) + ", " + game.Run.State + " " + game.Run.Phase + " " + game.Run.StepIndex);
        }

        static void Place(RunController rc, string id, int col, int row, bool rotated)
        {
            foreach (ItemInstance it in rc.bag.items)
            {
                if (it.data.id != id || rc.layout.IsPlaced(it.uid)) continue;
                string reason;
                Assert.IsTrue(rc.TryPlace(it.uid, col, row, rotated, 1, out reason), reason);
                return;
            }
            Assert.Fail("가방에 없다: " + id);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator A_WhereTheTimeGoes()
        {
            FrameProbe.On = true;
            FrameProbe.WatchLoop();
            PrototypeGame game = new GameObject("RiggedScale Prototype (cost)").AddComponent<PrototypeGame>();
            yield return null;
            AudioConfiguration c = AudioSettings.GetConfiguration();
            Debug.Log("[진단] 소리 장치: " + AudioSettings.driverCapabilities + ", " + c.sampleRate + "Hz, 버퍼 " + c.dspBufferSize + ", 실제 목소리 " + c.numRealVoices + "/" + c.numVirtualVoices
                + ", 셰이더 " + game.FxPostSupported + ", 프로세서 " + SystemInfo.processorCount + ", " + SystemInfo.graphicsDeviceName);
            game.IgnoreFocus = true;
            RunController rc = game.Run;
            yield return Measure(game, "소개", 10, 20f);
            float from = Now;
            while (rc.State != DealState.Placement && Now - from < 60f) yield return null;
            game.HoldTime = true;
            yield return Measure(game, "배치", 20, 30f);
            AudioListener.pause = true;
            yield return Measure(game, "배치, 듣는 귀를 멈춤", 20, 30f);
            AudioListener.pause = false;
            AudioLowPassFilter low = game.GetComponentInChildren<AudioLowPassFilter>(true);
            low.enabled = false;
            yield return Measure(game, "배치, 로우패스 끔", 20, 30f);
            low.enabled = true;
            AudioSource[] all = game.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < all.Length; i++) all[i].enabled = false;
            yield return Measure(game, "배치, 소리 전부 끔", 20, 30f);
            for (int i = 0; i < all.Length; i++) all[i].enabled = true;
            for (int i = 0; i < all.Length; i++) if (all[i].loop) all[i].Play();
            yield return Measure(game, "배치, 소리 다시 켬", 20, 30f);
            game.enabled = false;
            yield return Measure(game, "배치, 게임 스크립트 끔", 20, 30f);
            game.enabled = true;

            Place(rc, PrototypeContent.Cloth, 0, 0, false);
            Place(rc, PrototypeContent.FakeGold, 2, 0, false);
            Place(rc, PrototypeContent.FakeGold, 1, 2, true);
            Place(rc, PrototypeContent.Lead, 0, 0, false);
            Place(rc, PrototypeContent.Lead, 1, 0, false);
            yield return Measure(game, "배치, 소품을 올림", 20, 30f);
            string reason;
            game.HoldTime = false;
            Assert.IsTrue(rc.RingBell(out reason), reason);
            from = Now;
            for (int i = 0; i < 60 && rc.State == DealState.Countdown && Now - from < 200f; i++) yield return Measure(game, "3초", 1, 60f);
            yield return Measure(game, "판정", 10, 30f);
            Object.Destroy(game.gameObject);
            yield return null;
        }
    }
}
