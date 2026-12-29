using System;
using NUnit.Framework;
using RiggedScale.Core;

namespace RiggedScale.Tests
{
    public class SceneSamplingTests
    {
        [TestCase(640, 360, 0, false, 1280, 720)]
        [TestCase(640, 360, 1, false, 800, 450)]
        [TestCase(640, 360, 2, false, 640, 360)]
        [TestCase(640, 360, 3, false, 640, 360)]
        [TestCase(640, 360, 4, false, 640, 360)]
        [TestCase(640, 360, 4, true, 1280, 720)]
        [TestCase(800, 450, 4, false, 800, 450)]
        [TestCase(1280, 720, 3, false, 1280, 720)]
        [TestCase(1280, 720, 3, true, 1600, 900)]
        [TestCase(1920, 1080, 0, false, 2304, 1296)]
        [TestCase(1920, 1080, 1, false, 1920, 1080)]
        [TestCase(1920, 1080, 3, false, 1382, 778)]
        [TestCase(1920, 1080, 4, false, 1056, 594)]
        [TestCase(2560, 1440, 0, false, 2560, 1440)]
        [TestCase(3840, 2160, 0, false, 2560, 1440)]
        public void AutoTargetsResolveTheBrimAndScaleAtSmallWindowSizes(
            int width, int height, int step, bool portrait, int w, int h)
        {
            var scene = SceneSampling.Plan(width, height, step, true, portrait, false, 8192);
            Assert.AreEqual(w, scene.width);
            Assert.AreEqual(h, scene.height);
            Assert.AreEqual(4, scene.msaa);
            Assert.AreEqual(step < 3, scene.lens);
        }

        [TestCase(640, 360, 1280, 720)]
        [TestCase(1280, 720, 2560, 1440)]
        [TestCase(1920, 1080, 2560, 1440)]
        [TestCase(3840, 2160, 2560, 1440)]
        public void MaximumKeepsFourSamplesAndBoundsHdrCost(int width, int height, int w, int h)
        {
            var scene = SceneSampling.Plan(width, height, 0, false, false, false, 8192);
            Assert.AreEqual(w, scene.width);
            Assert.AreEqual(h, scene.height);
            Assert.AreEqual(4, scene.msaa);
            Assert.AreEqual(2048, scene.shadow);
            Assert.True(scene.lens);
        }

        [TestCase(3, 371, 209)]
        [TestCase(4, 294, 166)]
        public void PowerSavingDoesNotSpendExtraOnDialogues(int step, int w, int h)
        {
            var scene = SceneSampling.Plan(640, 360, step, false, true, false, 8192);
            Assert.AreEqual(w, scene.width);
            Assert.AreEqual(h, scene.height);
            Assert.AreEqual(2, scene.msaa);
            Assert.False(scene.lens);
        }

        [TestCase(853, 479, 4096)]
        [TestCase(1365, 768, 2048)]
        [TestCase(2560, 1080, 2048)]
        [TestCase(1440, 3088, 2048)]
        [TestCase(7680, 2160, 8192)]
        [TestCase(1920, 1080, 512)]
        public void AdaptiveStepsRespectTheDeviceAndNeverIncreasePixelCount(int width, int height, int limit)
        {
            foreach (bool compact in new[] { false, true })
            foreach (bool portrait in new[] { false, true })
            {
                int previous = int.MaxValue;
                for (int i = 0; i <= SceneSampling.LowestStep; i++)
                {
                    var scene = SceneSampling.Plan(width, height, i, true, portrait, compact, limit);
                    int pixels = scene.width * scene.height;
                    Assert.LessOrEqual(pixels, previous, $"step {i}, compact {compact}, portrait {portrait}");
                    Assert.LessOrEqual(pixels, (compact ? 1920 * 1080 : 2560 * 1440) + width + height);
                    Assert.LessOrEqual(Math.Max(scene.width, scene.height), limit);
                    Assert.LessOrEqual(scene.shadow, limit);
                    Assert.LessOrEqual(Math.Abs(width * scene.height - height * scene.width), (width + height) / 2);
                    previous = pixels;
                }
            }
        }

        [TestCase(0, 0)]
        [TestCase(-1, -20)]
        [TestCase(int.MaxValue, int.MaxValue)]
        public void EvenAResizeBetweenFramesGetsAValidTarget(int width, int height)
        {
            var scene = SceneSampling.Plan(width, height, -1, true, false, true, 1024);
            Assert.That(scene.width, Is.InRange(16, 1024));
            Assert.That(scene.height, Is.InRange(16, 1024));
        }
    }
}
