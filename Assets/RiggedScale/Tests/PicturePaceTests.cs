using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>화질을 저절로 내리고 올리는 규칙.</summary>
    public class PicturePaceTests
    {
        const int Lowest = 3;

        [Test]
        public void OnlyUnsavedFramesInAnOfflineSoftwareGalleryUseSingleSampling()
        {
            Assert.AreEqual(1, PicturePace.SceneSamples(2, true, true, true));
            Assert.AreEqual(2, PicturePace.SceneSamples(2, false, true, true));
            Assert.AreEqual(2, PicturePace.SceneSamples(2, true, false, true));  // interactive power saver
            Assert.AreEqual(2, PicturePace.SceneSamples(2, true, true, false));  // replay export
            Assert.AreEqual(4, PicturePace.SceneSamples(4, true, true, false));  // still
            Assert.AreEqual(4, PicturePace.SceneSamples(4, true, false, false)); // 24 fps film
            Assert.IsFalse(PicturePace.ProbeFourSamples(1, 1, 588, 331));
        }

        [Test]
        public void OnlySmallTargetsMissingTwoSamplesProbeForFour()
        {
            Assert.IsTrue(PicturePace.ProbeFourSamples(2, 1, 485, 224));
            // D3D11 with a 1280x720 window in power saving mode (58%).
            Assert.IsTrue(PicturePace.ProbeFourSamples(2, 1, 742, 418));
            Assert.IsFalse(PicturePace.ProbeFourSamples(2, 4, 742, 418));
            Assert.IsFalse(PicturePace.ProbeFourSamples(2, 1, 1114, 626));
            Assert.IsTrue(PicturePace.ProbeFourSamples(2, 1, 1024, 512));
            Assert.IsFalse(PicturePace.ProbeFourSamples(2, 1, 1024, 513));
            Assert.IsFalse(PicturePace.ProbeFourSamples(2, 2, 612, 283));
            Assert.IsFalse(PicturePace.ProbeFourSamples(4, 1, 612, 283));
            Assert.IsFalse(PicturePace.ProbeFourSamples(2, 1, int.MaxValue, 2));
            Assert.IsFalse(PicturePace.ProbeFourSamples(2, 1, 0, 0));
        }

        [Test]
        public void RepeatedZeroDeltas_UnstickTheIntroAndAutoModeWithoutSkippingTheVerdict()
        {
            var clock = new GameplayClock();
            var pace = new PicturePace();
            int step = 0;
            clock.Read(26, 1.0, .02f);
            for (int f = 27; f <= 32; f++)
            {
                clock.Read(f, 1.0 + 36.0 * (f - 26), 0f);
                Assert.LessOrEqual(clock.Delta, GameplayClock.LongestStep);
                if (f == 27) Assert.AreEqual(0f, clock.Delta, "한 번 끊긴 것은 제외한다");
                float correction = clock.Correction;
                clock.Read(f, 1.5 + 36.0 * (f - 26), 0f);
                Assert.AreEqual(correction, clock.Correction, "같은 프레임의 다른 카메라");
                step = pace.Next(step, Lowest, clock.ForQuality);
            }
            Assert.AreEqual(1, step);
            Assert.AreEqual(5f / 3f, clock.Correction, .0001f);
            clock.Read(33, 218.0, .02f);
            Assert.AreEqual(.02f, clock.Delta);
            Assert.AreEqual(.02f, clock.ForQuality);
            Assert.AreEqual(5f / 3f, clock.Correction, .0001f);
        }

        [Test]
        public void BrokenStartupClock_KeepsTheControlsMovingAtRealAndSoftwareSpeeds()
        {
            var clock = new GameplayClock();
            const float epoch = 18446744000f;
            clock.Read(1, 4, epoch, epoch);
            Assert.AreEqual(0f, clock.Presentation(epoch));
            Assert.AreEqual(0f, clock.Delta);
            for (int f = 2; f <= 61; f++)
            {
                clock.Read(f, 4 + (f - 1) / 60.0, 0f, epoch);
                clock.Read(f, 4 + (f - 1) / 60.0 + 0.1, 0f, epoch);
                Assert.AreEqual(1f / 60f, clock.Delta, 0.000001f);
            }
            Assert.AreEqual(1f, clock.Presentation(epoch), 0.00001f);
            clock.Read(62, 80, 0, epoch);
            Assert.AreEqual(GameplayClock.LongestStep, clock.Delta);
            Assert.AreEqual(75f, clock.ForQuality);
            Assert.AreEqual(1f + GameplayClock.LongestStep, clock.Presentation(epoch), 0.00001f);
        }

        [TestCase(8388608f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(-1f)]
        public void BrokenStartupClock_DoesNotJumpOnMissingFramesOrRebaseTwice(float invalid)
        {
            var clock = new GameplayClock();
            clock.Read(0, 2, .03f, 2f);
            clock.Read(1, 2.125, 0, invalid);
            Assert.IsTrue(clock.UsingRelativeTime);
            Assert.AreEqual(2.125f, clock.Presentation(invalid));
            clock.Read(5, 20, 0, invalid);
            Assert.AreEqual(0f, clock.Delta);
            clock.Read(6, 19, 0, invalid);
            Assert.AreEqual(0f, clock.Delta);
            clock.Read(7, 19.25, .25f, 19.25f);
            Assert.AreEqual(2.375f, clock.Presentation(19.25f));
        }

        [Test]
        public void GoodStartupClock_KeepsTheNormalAndButtonTimebases()
        {
            var clock = new GameplayClock();
            clock.Read(1, 75.4, 2f, 75.4f);
            clock.Read(2, 84.4, 9f, 84.4f);
            Assert.AreEqual(84.4f, clock.Presentation(84.4f));
            Assert.AreEqual(.651f, clock.Presentation(.651f));
            Assert.AreEqual(9f, clock.Delta);
            clock.Read(3, 101, 0f, 84.4f);
            clock.Read(4, 110, 0f, 84.4f);
            Assert.AreEqual(84.4f + GameplayClock.LongestStep, clock.Presentation(84.4f));
        }

        [Test]
        public void RepeatedTinyDeltas_CorrectOnlyTheMissingTime()
        {
            var clock = new GameplayClock();
            clock.Read(1, 0, .02f);
            clock.Read(2, 12, .0001f);
            clock.Read(3, 24, .0001f);
            Assert.AreEqual(GameplayClock.LongestStep, clock.Delta);
            Assert.AreEqual(clock.Delta, clock.Correction + .0001f, .000001f);
            Assert.AreEqual(12f, clock.ForQuality);
        }

        [Test]
        public void GoodFramesAndOneResumeGap_DoNotChangeTheClock()
        {
            var clock = new GameplayClock();
            clock.Read(0, 0, 0f);
            clock.Read(1, .01, .01f);
            clock.Read(2, 81.2, 0f);
            clock.Read(3, 81.22, .02f);
            clock.Read(4, 81.23, 0f);
            clock.Read(5, 81.24, 0f);
            clock.Read(6, 95, 0f);
            clock.Read(10, 110, 0f);
            Assert.AreEqual(0f, clock.Delta);
            Assert.AreEqual(0f, clock.Correction);
            clock.Read(11, 120, .8f);
            Assert.AreEqual(.8f, clock.Delta);
            Assert.AreEqual(.8f, clock.ForQuality);
        }

        static int Run(PicturePace pace, int step, float sec, float dt)
        {
            for (float t = 0f; t < sec; t += dt)
            {
                int next = pace.Next(step, Lowest, dt);
                if (next != step) pace.Settle();
                step = next;
            }
            return step;
        }

        /// <summary>Play를 누른 직후 셰이더를 준비하며 0.1~0.4초씩 끊긴다. 그것으로 화질이 떨어지면 안 된다.</summary>
        [Test]
        public void RepeatedVerySlowFramesRecoverWithoutPunishingOneHitch()
        {
            var pace = new PicturePace();
            int step = pace.Next(0, Lowest, 1.2f);
            step = pace.Next(step, Lowest, 1f / 60f);
            for (int i = 0; i < 3; i++) step = pace.Next(step, Lowest, 0.65f);
            Assert.AreEqual(0, step);
            for (int i = 0; i < 16; i++) step = pace.Next(step, Lowest, 0.65f);
            Assert.AreEqual(Lowest, step);
            Assert.AreEqual(0, Run(pace, step, 90f, 1f / 60f));
        }

        [Test]
        public void StartUpHitches_DoNotLowerThePicture()
        {
            var pace = new PicturePace();
            int step = 0;
            for (int i = 0; i < 24; i++) step = pace.Next(step, Lowest, i % 3 == 0 ? 0.4f : 0.12f);
            Assert.AreEqual(0, Run(pace, step, 20f, 1f / 60f));
        }

        [Test]
        public void SlowMachine_GoesDownToTheLastStepAndStays()
        {
            var pace = new PicturePace();
            Assert.AreEqual(Lowest, Run(pace, 0, 30f, 1f / 15f));
            Assert.AreEqual(Lowest, Run(pace, Lowest, 30f, 1f / 15f));
        }

        /// <summary>다른 일로 잠깐 느렸던 것이면 돌아온다.</summary>
        [Test]
        public void PassingSlowness_ComesBack()
        {
            var pace = new PicturePace();
            int step = Run(pace, 0, 4f, 1f / 60f);
            step = Run(pace, step, 5f, 1f / 15f);
            Assert.AreEqual(2, step);
            Assert.AreEqual(2, Run(pace, step, 5f, 1f / 60f), "바로 되돌리지는 않는다");
            Assert.AreEqual(0, Run(pace, step, 30f, 1f / 60f));
        }

        /// <summary>가장 아래까지 떨어졌어도, 몇 번을 느렸어도, 그때마다 끝까지 돌아온다.</summary>
        [Test]
        public void EverySlowSpell_ComesAllTheWayBack()
        {
            var pace = new PicturePace();
            int step = Run(pace, 0, 4f, 1f / 60f);
            for (int spell = 0; spell < 5; spell++)
            {
                step = Run(pace, step, 9f, 1f / 15f);
                Assert.AreEqual(Lowest, step);
                step = Run(pace, step, 120f, 1f / 60f);
                Assert.AreEqual(0, step, spell + 1 + "번째");
            }
        }

        /// <summary>올리면 느려지고 내리면 빨라지는 장치: 몇 번 해 보고 그만둔다.</summary>
        [Test]
        public void EdgeMachine_StopsTryingAfterAWhile()
        {
            var pace = new PicturePace();
            int step = 0, changes = 0;
            float t = 0f;
            for (; t < 600f;)
            {
                float dt = step == 0 ? 1f / 18f : 1f / 60f;
                int next = pace.Next(step, Lowest, dt);
                if (next != step) { changes++; pace.Settle(); }
                step = next;
                t += dt;
            }
            Assert.AreEqual(1, step);
            Assert.AreEqual(1 + PicturePace.Failures * 2, changes);
        }

        /// <summary>30프레임에 묶인 장치는 느린 것도 빠른 것도 아니다.</summary>
        [Test]
        public void SteadyThirty_StaysWhereItIs()
        {
            Assert.AreEqual(0, Run(new PicturePace(), 0, 60f, 1f / 30f));
            Assert.AreEqual(1, Run(new PicturePace(), 1, 60f, 1f / 30f));
        }
    }
}
