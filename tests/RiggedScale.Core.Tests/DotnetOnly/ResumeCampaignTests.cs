using NUnit.Framework;
using RiggedScale.Core;
using RiggedScale.Balance;

namespace RiggedScale.Tests
{
    public class ResumeCampaignTests
    {
        [TestCase(20261220u)]
        [TestCase(27u)]
        public void SnapshotEveryShopInARealCampaign(uint seed)
        {
            var player = new Player(PlayerStyle.Careful(), seed);
            var rc = player.Controller;
            int saves = 0;
            rc.StateChanged += state =>
            {
                if (state != DealState.DealIntro || rc.DealNumber == 1) return;
                string checkpoint = rc.SaveDeal();
                var loaded = RunController.ResumeDeal(checkpoint, Stage2Items.All(), Stage2Content.Campaign(),
                    PrototypeContent.Rules().Quicken(), null, 1, false);
                Assert.IsNotNull(loaded, "deal " + rc.DealNumber + " " + checkpoint);
                Assert.AreEqual(checkpoint, loaded.SaveDeal());
                Assert.AreEqual(rc.Mods.sealedTags, loaded.Mods.sealedTags);
                Assert.AreEqual(rc.ActiveCounter, loaded.ActiveCounter);
                Assert.AreEqual(rc.DealNumber, loaded.DealNumber);
                Assert.AreEqual(rc.DueG, loaded.DueG);
                Assert.AreEqual(rc.RewindLeft, loaded.RewindLeft);
                Assert.AreEqual(rc.CashDiscardedG, loaded.CashDiscardedG);
                Assert.AreEqual(rc.LooksRich, loaded.LooksRich);
                saves++;
            };
            var log = player.Play();
            Assert.AreEqual(log.lastDeal-1, saves);
            Assert.GreaterOrEqual(saves, 3);
            Assert.AreEqual(log.cleared, rc.FinalFate == Fate.Paid);
            Assert.AreNotEqual(Fate.None, rc.FinalFate);
        }
    }
}
