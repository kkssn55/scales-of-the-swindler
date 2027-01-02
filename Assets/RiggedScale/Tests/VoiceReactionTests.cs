using System;
using System.IO;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    public class VoiceReactionTests
    {
        static RunController Judge()
        {
            var rc = S2.FullCampaign();
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            rc.boss.collapseDeg = rc.boss.toleranceDeg = 1000f;
            Assert.True(rc.RingBell(out _));
            return rc;
        }

        [Test]
        public void OnlyTheGeneratedClientProfileForThisCastCanEnableRequests()
        {
            string cast = new string('c', 64);
            var cfg = new ReactionConfig { endpoint = "https://voice.invalid/v1/voice", build = "offline-test",
                cast = cast, templates = Reaction.TemplateHash, revision = new string('a', 64) };
            string Json() => "{\"endpoint\":\"" + cfg.endpoint + "\",\"build\":\"" + cfg.build +
                "\",\"revision\":\"" + cfg.revision + "\",\"cast\":\"" + cast +
                "\",\"templates\":\"" + cfg.templates + "\"}";
            Assert.True(cfg.Matches(Json() + "\r\n", cast));
            Assert.False(cfg.Matches(Json(), new string('b', 64)));
            Assert.False(cfg.Matches(Json().Replace("}", ",\"extra\":1}"), cast));
            Assert.False(cfg.Matches(Json().Replace("}", ",\"build\":\"offline-test\"}"), cast));
            foreach (var wrong in new[] { "http://voice.invalid/v1/voice", "https://localhost/v1/voice",
                "https://user@voice.invalid/v1/voice", "https://voice.invalid/v1/voice?query",
                "https://voice.invalid:443/v1/voice", "https://127.0.0.1/v1/voice",
                "https://a-.invalid/v1/voice", "https://voice.invalid/v1/voice#" })
            {
                cfg.endpoint = wrong;
                Assert.False(cfg.Matches(Json(), cast), wrong);
            }
        }

        [Test]
        public void OnlyCommittedNumbersLeaveTheClientOnce()
        {
            var g = new ReactionGate();
            var rc = Judge();
            var line = Dialogue.Find("lender_judge_success");
            Assert.False(g.TryClaim(rc, line, out _));
            S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.False(rc.Result.committed);
            Assert.False(g.TryClaim(rc, line, out _));
            S2.TickUntil(rc, () => rc.Result.committed);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.False(g.TryClaim(rc, Dialogue.Find("devil_judge_success"), out _));
            Assert.False(g.TryClaim(rc, Dialogue.Find("lender_intro_first"), out _));
            Assert.True(g.TryClaim(rc, line, out var r));
            Assert.AreEqual("boss1_judge_success_amount", r.Id);
            Assert.AreEqual("여기 " + rc.Result.payoutG + "골드. 장부엔 아직 " + rc.DebtG + "골드일세.", r.Caption);
            Assert.AreEqual("{\"template_id\":\"boss1_judge_success_amount\",\"params\":{\"amount\":" +
                rc.Result.payoutG + ",\"debt\":" + rc.DebtG + "}}", r.Body);
            Assert.False(g.TryClaim(rc, line, out _));
            Assert.True(rc.ConfirmResult());
            Assert.Null(Reaction.Confirmed(rc, line));
        }

        [Test]
        public void NeverNarrateBeforeTheLedgerIsFinalOrReplaceTheEnding()
        {
            var rc = S2.FullCampaign();
            var g = new ReactionGate();
            var line = Dialogue.Find("narrator_ending_act1");
            Assert.Null(Reaction.Confirmed(rc, line));
            rc.bag.items.Clear();
            S2.ForfeitToSettlement(rc, 900);
            Assert.True(rc.Settlement.paid);
            Assert.True(g.TryClaim(rc, line, out var message));
            Assert.AreEqual("ledger_paid_balance", message.Id);
            StringAssert.Contains("\"deal\":4", message.Body);
            StringAssert.Contains("\"debt\":" + rc.Settlement.remainingDebtG, message.Body);
            Assert.False(g.TryClaim(rc, line, out _));
            Assert.True(rc.ContinueAfterSettlement());
            Assert.Null(Reaction.Confirmed(rc, line));
            rc.bag.items.Clear();
            rc.DebugJumpToAct(4);
            S2.ForfeitToSettlement(rc, 5000);
            Assert.True(rc.Settlement.final);
            Assert.Null(Reaction.Confirmed(rc, Dialogue.Find("narrator_ending_paid")));
        }

        [TestCase(.299, true)]
        [TestCase(.8, true)]
        [TestCase(2.5, true)]
        [TestCase(2.5000001, false)]
        [TestCase(double.NaN, false)]
        [TestCase(-.001, false)]
        public void DeadlineIncludesTheFrameThatActuallyPlays(double elapsed, bool ok)
        {
            Assert.AreEqual(ok, Reaction.OnTime(elapsed));
        }

        static byte[] Pcm()
        {
            var data = new byte[4800];
            for (int i = 1; i < data.Length; i += 2) data[i] = 3;
            return data;
        }

        [Test]
        public void BoundedSignedLittleEndianMono()
        {
            Assert.Null(Reaction.Decode(new byte[Reaction.MaxBytes + 2]));
            Assert.Null(Reaction.Decode(new byte[5000]));
            Assert.Null(Reaction.Decode(new byte[1001]));
            var samples = Pcm();
            samples[0] = 0; samples[1] = 128;
            samples[2] = 255; samples[3] = 127;
            var decoded = Reaction.Decode(samples);
            Assert.AreEqual(samples.Length / 2, decoded.Length);
            Assert.AreEqual(-1f, decoded[0]);
            Assert.AreEqual(32767 / 32768f, decoded[1]);
            Array.Copy(System.Text.Encoding.ASCII.GetBytes("RIFF"), samples, 4);
            Assert.Null(Reaction.Decode(samples));
        }

        [Test]
        public void LocalCacheSurvivesRestartAndRejectsCorruptOrForeignFiles()
        {
            string folder = Path.Combine(Path.GetTempPath(), "rigged-voice-" + Guid.NewGuid().ToString("N"));
            try
            {
                var rc = Judge();
                S2.TickUntil(rc, () => rc.Result != null && rc.Result.committed);
                var req = Reaction.Confirmed(rc, Dialogue.Find("lender_judge_success"));
                var cache = new ReactionCache(folder);
                string key = ReactionCache.Key(new string('a', 64), req);
                Assert.True(ReactionCache.Hex(key, 64));
                Assert.AreNotEqual(key, ReactionCache.Key(new string('b', 64), req));
                Assert.False(cache.Store("../other", Pcm()));
                Assert.False(cache.Store(key, new byte[4000]));
                Assert.True(cache.Store(key, Pcm()));
                var restart = new ReactionCache(folder);
                CollectionAssert.AreEqual(Pcm(), restart.Load(key));
                var stored = Directory.GetFiles(folder, "*.pcm", SearchOption.AllDirectories)[0];
                var modified = File.ReadAllBytes(stored);
                modified[103] ^= 1;
                File.WriteAllBytes(stored, modified);
                Assert.Null(restart.Load(key));
                Assert.True(restart.Store(key, Pcm()));
                for (int i = 0; i < 45; i++) Assert.True(restart.Store(i.ToString("x64"), Pcm()));
                Assert.AreEqual(ReactionCache.Capacity, Directory.GetFiles(folder, "*.pcm", SearchOption.AllDirectories).Length);
                Assert.False(new ReactionCache(null).Store(key, Pcm()));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
