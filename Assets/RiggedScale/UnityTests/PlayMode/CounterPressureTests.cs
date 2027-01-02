using NUnit.Framework;
using RiggedScale.Core;

namespace RiggedScale.Tests
{
    public sealed class CounterPressureTests
    {
        [Test]
        public void SuspicionLooksOncePerCrossingAndWaitsForAnUnobstructedTable()
        {
            var lens = new CounterPressure();
            lens.Table(69, 1f, true, null, 0f);
            Assert.AreEqual(0f, lens.Zoom);
            lens.Table(70, 1f, false, null, 0f);
            lens.Table(88, 2f, false, null, 0f);
            Assert.IsFalse(lens.Moving);
            lens.Table(88, .5f, true, null, 0f);
            Assert.AreEqual(0f, lens.Zoom);
            lens.Table(88, .4f, true, null, 0f);
            Assert.AreEqual(.5f, lens.Zoom, .0001f);
            lens.Table(90, 0f, true, null, 0f);
            Assert.AreEqual(.5f, lens.Zoom, .0001f);
            lens.Table(90, .4f, true, null, 0f);
            Assert.AreEqual(1f, lens.Zoom);
            Assert.That(lens.Fov(40f, false, false), Is.InRange(35f, 37f));
            Assert.AreEqual(40f, lens.Fov(40f, false, true));
            lens.Table(90, 2f, true, null, 0f);
            lens.Table(99, 1f, true, null, 0f);
            Assert.IsFalse(lens.Moving);
            lens.Table(69, 0f, true, null, 0f);
            lens.Table(70, 0f, true, null, 0f);
            lens.Table(70, .8f, true, null, 0f);
            Assert.AreEqual(1f, lens.Zoom);
            lens.Reset();
            Assert.IsFalse(lens.Moving);
        }

        [Test]
        public void SilentWaitDoesNotConsumeTheReplyAndTheSameLineCanBeReplayed()
        {
            var lens = new CounterPressure();
            lens.BeginReply();
            lens.Reply(null, 10);
            lens.Reply(null, 12);
            lens.Reply("suspicious", 12.3);
            Assert.AreEqual(60f, lens.Fov(60f, true, false));
            lens.Reply("suspicious", 13.1);
            Assert.AreEqual(45f, lens.Fov(60f, true, false), .001f);
            Assert.AreEqual(60f, lens.Fov(60f, true, true));
            Assert.Less(lens.ImpactAge, 0f);
            lens.Reply("suspicious", 14.1);
            Assert.IsFalse(lens.Moving);
            lens.BeginReply();
            lens.Reply("suspicious", 28);
            lens.Reply("suspicious", 28.8);
            Assert.AreEqual(45f, lens.Fov(60f, true, false), .001f);
        }

        [TestCase("threatening")]
        [TestCase("furious")]
        public void AngerShakesForThreeTenthsAndLightsTheRoomForOneSecond(string mood)
        {
            var lens = new CounterPressure();
            lens.Reply(mood, 8);
            Assert.AreEqual(0f, lens.Zoom);
            Assert.AreEqual(1f, CounterPressure.Red(lens.ImpactAge, false));
            lens.Reply(mood, 8.299);
            Assert.Positive(ImpactFx.ShakeAmplitude(lens.ImpactAge));
            lens.Reply(mood, 8.3);
            Assert.AreEqual(0f, ImpactFx.ShakeAmplitude(lens.ImpactAge));
            Assert.Positive(CounterPressure.Red(lens.ImpactAge, false));
            Assert.Less(CounterPressure.Red(lens.ImpactAge, true), .33f);
            lens.Reply(mood, 9);
            Assert.IsFalse(lens.Moving);
            Assert.AreEqual(0f, CounterPressure.Red(lens.ImpactAge, false));
        }

        [TestCase("calm")]
        [TestCase("pleased")]
        [TestCase("mocking")]
        [TestCase("anxious")]
        public void OtherRepliesDoNotInheritThePreviousLook(string mood)
        {
            var lens = new CounterPressure();
            lens.Reply("furious", 2);
            lens.BeginReply();
            lens.Reply(mood, 3);
            lens.Reply(mood, 3.8);
            Assert.IsFalse(lens.Moving);
            Assert.AreEqual(0f, CounterPressure.Red(lens.ImpactAge, false));
        }

        [TestCase(DealOutcome.Unlevel, true)]
        [TestCase(DealOutcome.Collapse, true)]
        [TestCase(DealOutcome.Voided, true)]
        [TestCase(DealOutcome.BarShortage, true)]
        [TestCase(DealOutcome.None, false)]
        [TestCase(DealOutcome.Success, false)]
        [TestCase(DealOutcome.Forfeit, false)]
        public void FailureFollowsTheReversibleVerdictClock(DealOutcome outcome, bool red)
        {
            var result = new DealResult { outcome = outcome };
            var lens = new CounterPressure();
            lens.Table(35, .02f, true, result, .05f);
            Assert.AreEqual(red, lens.Moving);
            lens.Table(35, 0f, true, result, .05f);
            Assert.AreEqual(red, CounterPressure.Red(lens.ImpactAge, false) > 0f);
            lens.Table(35, .02f, false, null, 0f);
            Assert.IsFalse(lens.Moving, "A rewind must clear the reversible verdict.");
            Assert.IsFalse(result.committed);
            Assert.AreEqual(outcome, result.outcome);
        }
    }
}
