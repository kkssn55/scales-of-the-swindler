using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    public class BrowserSaveTests
    {
        static BrowserSave Snapshot(string deal = "")
        {
            return new BrowserSave {
                revision = 5, seed = int.MinValue, best = 1981, picture = 2,
                accessibility = 3, meta = "1,1,0,2,5,4,33,12,17", sound = "0.20,1", deal = deal
            };
        }

        [Test]
        public void NewDealAndItsCoinsInventoryAndSettingsMoveTogether()
        {
            var rc = S2.FullCampaign();
            S2.ToMaintenance(rc);
            Assert.IsTrue(rc.TryBuy(S2.FakeGold, out _));
            Assert.IsTrue(rc.NextDeal());
            var snapshot = Snapshot(rc.SaveDeal());
            Assert.IsTrue(BrowserSave.TryReadNewer(snapshot.ToText(), 4, out var recovered));
            Assert.AreEqual(snapshot, recovered);
            var restored = RunController.ResumeDeal(recovered.deal, Stage2Items.All(), Stage2Content.Campaign(),
                S2.Rules(), null, 1, false);
            Assert.IsNotNull(restored);
            Assert.AreEqual(2, restored.DealNumber);
            Assert.AreEqual(rc.SaveDeal(), restored.SaveDeal());
            Assert.AreEqual(17, MetaProgress.FromText(recovered.meta).bossCoins);
            Assert.IsTrue(SoundSettings.FromText(recovered.sound).muted);
        }

        [Test]
        public void EndedRunClearsThePreviousDealEvenWithNoPreferencesSet()
        {
            var record = new BrowserSave { revision = 1, seed = 42 };
            Assert.IsTrue(BrowserSave.TryReadNewer(record.ToText(), 0, out var recovered));
            Assert.AreEqual("", recovered.deal);
            Assert.AreEqual("", recovered.meta);
            Assert.AreEqual("", recovered.sound);
            Assert.AreEqual(42, recovered.seed);
        }

        [TestCase(5)]
        [TestCase(6)]
        public void ACompletedOrLaterWriteAlwaysWins(int durable)
        {
            Assert.IsFalse(BrowserSave.TryReadNewer(Snapshot().ToText(), durable, out _));
        }

        [Test]
        public void MissingTruncatedOrCorruptCopyNeverSupplantsDurableProgress()
        {
            var text = Snapshot().ToText();
            foreach (var bad in new[] { null, "", "stale", text.Substring(0, text.Length - 1),
                text.Replace("1981", "1982"), text + "!", new string('x', BrowserSave.MaxChars + 1) })
            {
                Assert.IsFalse(BrowserSave.TryReadNewer(bad, 0, out var ignored));
                Assert.AreEqual(0, ignored.revision);
            }
        }

        [TestCase(-1, 0, 1)]
        [TestCase(4096, 3, 0)]
        [TestCase(100, 0, 4)]
        public void InvalidSettingOrScoreKeepsTheWholePreviousSnapshot(int best, int picture, int access)
        {
            var record = Snapshot();
            record.best = best;
            record.picture = picture;
            record.accessibility = access;
            Assert.IsFalse(BrowserSave.TryReadNewer(record.ToText(), 1, out _));
        }
    }
}
