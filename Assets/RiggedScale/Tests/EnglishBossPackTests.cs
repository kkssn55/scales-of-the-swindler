using System;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    public class EnglishBossPackTests
    {
        internal static byte[] Wave(int size)
        {
            using (var stream = new System.IO.MemoryStream())
            using (var writer = new System.IO.BinaryWriter(stream))
            {
                writer.Write(0x46464952); writer.Write(36+size); writer.Write(0x45564157);
                writer.Write(0x20746d66); writer.Write(16); writer.Write(0x00010001);
                writer.Write(24000); writer.Write(48000); writer.Write(0x00100002);
                writer.Write(0x61746164); writer.Write(size);
                for (int i=0; i<size; i++) writer.Write((byte)(i%256));
                return stream.ToArray();
            }
        }

        static EnglishBossPack.Take Take(string id, byte[] wave)
        {
            using var h = SHA256.Create();
            return new EnglishBossPack.Take {
                id = id, samples = (wave.Length-44)/2,
                sha256 = BitConverter.ToString(h.ComputeHash(wave)).Replace("-","").ToLowerInvariant()
            };
        }

        static EnglishBossPack Pack(params EnglishBossPack.Take[] extra)
        {
            var opening = Take(BossSpeech.OpeningId,Wave(38400));
            return new EnglishBossPack {
                schema=1, lang="en", source=EnglishBossPack.Source, model="sonic-3.6", script=EnglishBossPack.ScriptHash,
                cast=BossVoiceCast.EnglishRevision, catalog=Dialogue.CatalogHash,
                entries=new[]{opening}.Concat(extra).ToArray()
            };
        }

        [Test]
        public void RejectKoreanAndScratchRecordingsEvenWithAMatchingCatalog()
        {
            var pack = Pack();
            Assert.True(pack.Validate());
            pack.lang = "ko";
            Assert.False(pack.Validate());
            Assert.IsNull(pack.Find(Dialogue.Find(BossSpeech.OpeningId)));
            pack.lang = "en";
            pack.source = "qa";
            Assert.False(pack.Validate());
#if !RIGGEDSCALE_VOICE_QA
            pack.source = "qa-signal";
            Assert.False(pack.Validate());
#endif
        }

        [TestCase(true, "devil_ending_release", "devil_ending_release")]
        [TestCase(false, "devil_ending_collect", "devil_ending_collect")]
        [TestCase(true, "devil_ending_collect", "narrator_ending_paid")]
        [TestCase(false, "devil_ending_release", "narrator_ending_finaldebt")]
        [TestCase(true, null, "narrator_ending_paid")]
        [TestCase(false, null, "narrator_ending_finaldebt")]
        public void FirstLedgerUsesOnlyTheRecordedDevilForItsActualOutcome(bool paid, string recording, string cue)
        {
            var run = S2.FullCampaign();
            run.DebugJumpToAct(4);
            S2.ForfeitToSettlement(run,paid ? 9000 : 100);
            var fate = run.FinalFate;
            var cash = run.bag.cashG;
            Assert.AreEqual(paid ? Fate.Paid : Fate.Defaulted,fate);
            var director = new VoiceDirector();
            if (recording != null)
            {
                var pack = Pack(Take(recording,Wave(24000)));
                Assert.True(pack.Validate());
                director.EnglishRecordings = pack;
            }
            var view = new HudView { rc=run };
            director.Tick(view,0f);
            Assert.AreEqual(cue,director.Current?.Id);
            int serial = director.Serial;
            director.Tick(view,.1f);
            Assert.AreEqual(serial,director.Serial);
            Assert.AreEqual(fate,run.FinalFate);
            Assert.AreEqual(cash,run.bag.cashG);
        }

        [Test]
        public void CatalogCoversAllAndOnlyTheFiveBossVoices()
        {
            var all = Enumerable.Range(0,Dialogue.Count).Select(Dialogue.At).ToArray();
            var assigned = all.Where(l=>BossSpeech.CastMember(l.Speaker)).ToArray();
            Assert.AreEqual(124,assigned.Length);
            Assert.AreEqual(88,all.Length-assigned.Length);
            Assert.AreEqual(20,assigned.Count(l=>l.LimitMs==780));
            Assert.AreEqual(30,assigned.Count(l=>l.LimitMs==1000));
            var wav = Wave(4800);
            var pack = Pack(assigned.Where(l=>l.Id!=BossSpeech.OpeningId).Select(l=>Take(l.Id,wav)).ToArray());
            Assert.IsTrue(pack.Validate());
            foreach (var l in all)
            {
                var t = pack.Find(l);
                if (!BossSpeech.CastMember(l.Speaker)) { Assert.IsNull(t); continue; }
                Assert.NotNull(t);
                Assert.AreEqual((l.Id==BossSpeech.OpeningId ? "EnglishOpening/" : "EnglishBoss/")+l.Id,t.Path);
                if (l.Id!=BossSpeech.OpeningId)
                    Assert.AreEqual(4800,t.Read(wav).Length);
            }
        }

        [TestCase("lender_inspect_cloth",780)]
        [TestCase("lender_bark_safe",1000)]
        [TestCase("lender_intro_second",10000)]
        public void LocalCueBudgetWinsEvenIfTheManifestClaimsMore(string id,int maxMs)
        {
            var ok=Wave(maxMs*48);
            var t=Take(id,ok);
            Assert.IsTrue(Pack(t).Validate());
            Assert.AreEqual(maxMs*48,t.Read(ok).Length);
            ok[111]^=1;
            Assert.IsNull(t.Read(ok));
            var longWave=Wave(maxMs*48+2);
            var bad=Take(id,longWave);
            Assert.IsFalse(Pack(bad).Validate());
            Assert.IsNull(bad.Read(longWave));
        }

        [Test]
        public void NoStalePartialEntriesSurviveARejectedIndex()
        {
            var wave=Wave(5000);
            var take=Take("lender_inspect_plain",wave);
            var pack=Pack(take);
            Assert.IsTrue(pack.Validate());
            Assert.IsNull(pack.Find(Dialogue.Find("lender_intro_second")));
            pack.catalog="stale";
            Assert.IsFalse(pack.Validate());
            Assert.IsNull(pack.Find(Dialogue.Find("lender_inspect_plain")));
            pack=Pack(take); pack.cast="old";
            Assert.IsFalse(pack.Validate());
            pack=Pack(take); pack.lang="ko";
            Assert.IsFalse(pack.Validate());
            pack=Pack(take); pack.script="unapproved";
            Assert.IsFalse(pack.Validate());
            pack=Pack(take); pack.source=EnglishBossPack.Source=="qa-signal" ? "navi-approved" : "qa-signal";
            Assert.IsFalse(pack.Validate());
            pack=Pack(take); pack.entries=new[]{take};
            Assert.IsFalse(pack.Validate());
            Assert.IsFalse(Pack(take,take).Validate());
            Assert.IsFalse(Pack(Take("../lender_intro_first",wave)).Validate());
            Assert.IsFalse(Pack(Take("narrator_tutorial_ready",wave)).Validate());
        }

        [Test]
        public void TheFirstClickCannotHaveAnUnboundedLeadIn()
        {
            var wav=Wave(9600);
            Array.Clear(wav,44,4800);
            Assert.NotNull(EnglishBossPack.ApprovedPcm(wav));
            wav[4844]=wav[4845]=0;
            Assert.IsNull(EnglishBossPack.ApprovedPcm(wav));
            Assert.IsNull(EnglishBossPack.ApprovedPcm(null));
            Assert.IsNull(EnglishBossPack.ApprovedPcm(new byte[44]));
        }
    }
}
