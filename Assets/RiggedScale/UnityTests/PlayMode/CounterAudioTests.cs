using System.Collections.Generic;
using NUnit.Framework;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale.Tests
{
    public class CounterAudioTests
    {
        [Test]
        public void AllCounterTakesArePresentAudibleAndReplayReadable()
        {
            var names = new HashSet<string>
            {
                "drawer_open", "drawer_close", "bag_search", "drill_whir", "polish_rub",
                "magnet_click", "mouse_squeak", "inspector_whistle", "contraband_alert",
                "crowd_murmur_loop", "true_ending_fanfare", "fail_buzzer"
            };
            for (int i = 0; i < FxSynth.SoundCount; i++)
            {
                string name = CounterAudio.Take((FxSound)i);
                if (name != null) names.Add(name);
            }
            Assert.AreEqual(24, names.Count);
            foreach (string name in names)
            {
                AudioClip clip = Resources.Load<AudioClip>("Counter/" + name);
                Assert.IsNotNull(clip, name);
                Assert.AreSame(clip, CounterAudio.Named(name));
#if UNITY_EDITOR
                var raw = System.IO.File.ReadAllBytes("Assets/RiggedScale/Resources/Counter/" + name + ".wav");
                var webClip = CounterAudio.Pcm(name, raw);
                Assert.IsNotNull(webClip, name);
                Assert.That(webClip.length, Is.EqualTo(clip.length).Within(0.002f), name);
                Assert.AreEqual(clip.channels, webClip.channels, name);
                Object.Destroy(webClip);
                raw[20] = 0;
                Assert.IsNull(CounterAudio.Pcm(name, raw));
#endif
                Assert.GreaterOrEqual(clip.length, 0.2f, name);
                Assert.LessOrEqual(clip.length, 3.01f, name);
                var pcm = new float[clip.samples * clip.channels];
                Assert.IsTrue(clip.GetData(pcm, 0), name);
                float peak = 0f;
                foreach (float x in pcm) peak = Mathf.Max(peak, Mathf.Abs(x));
                Assert.That(peak, Is.InRange(0.03f, 0.99f), name);
            }
        }
    }
}
