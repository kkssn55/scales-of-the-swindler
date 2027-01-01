#if RIGGEDSCALE_COMON
using System;
using NUnit.Framework;
using RiggedScale.Tests;
using static RiggedScale.Core.Tests.BossAIStateTests;

namespace RiggedScale.Core.Tests
{
    public class BossTalkTests
    {
        const string Line = "얼음은 운반할 때만 썼어. 판돈을 올려.";

        // Cross-language vectors from Python's compact JSON. No account or voice identifiers.
        [TestCase("cf13e49643c70e24cf4bf6cad931b27301fff8c022337eab26cea4767623857c")]
        [TestCase("f9b1188f9214238b938a9cbbc2ea1dccf6b006decd357e4b85881af277f98950")]
        [TestCase("30b555f58fa164e30ad0e64b8835b570ba6390d554f8900d2e3323399cc7752a")]
        public void SpokenRepliesMustUseTheInstalledCast(string profile)
        {
            var config = new BossTalkConfig {revision = profile};
            Assert.True(config.MatchesCast(new string('a',64)));
            Assert.False(config.MatchesCast(new string('b',64)));
            Assert.False(config.MatchesCast(Dialogue.UnassignedCastHash));
            Assert.False(config.MatchesCast(null));
            config.revision = null;
            Assert.False(config.MatchesCast(new string('a',64)));
        }

        const string Reply = "{\"line_ko\":\"좋아. 판돈을 올리지.\",\"emotion\":\"pleased\"," +
            "\"action\":{\"type\":\"raise_stake\",\"magnitude\":2},\"reason_tag\":\"tag_repeat\"}";

        const string English = "Good. I'll raise the stakes.";
        static string Paired(string text) => "{\"line_en\":\"" + text + "\"," + Reply.Substring(1);

        [Test]
        public void TheEnglishEchoAndKoreanContractAreSeparate()
        {
            var rc = Third();
            var turn = Submit(rc);
            Assert.True(turn.Receive(rc,4.1,Paired(English)));
            Assert.AreEqual("좋아. 판돈을 올리지.",turn.Caption);
            Assert.AreEqual(English,turn.Spoken);
            Assert.AreEqual(660,rc.NextPromisedGold);
            turn.Close();
            Assert.IsNull(turn.Spoken);
            Next(rc);
            Assert.AreEqual(660,rc.PromisedGold);
            foreach (string text in new[]{"", "한국어", "Cash <break>", "say 123 ☃"})
            {
                rc = Third();
                turn = Submit(rc);
                Assert.True(turn.Receive(rc,4.1,Paired(text)));
                Assert.IsNull(BossSpeech.Body(turn.Snapshot.Act,turn.Spoken));
                Assert.AreEqual("좋아. 판돈을 올리지.",turn.Caption);
                Assert.AreEqual(660,rc.NextPromisedGold);
            }
            rc = Fresh();
            Resolve(rc,S2.Ice);
            var capped = Submit(rc);
            Assert.True(capped.Receive(rc,4.1,Paired(English)));
            Assert.True(capped.Capped);
            Assert.IsNull(capped.Spoken);
        }

        [Test]
        public void TheOptionalReplyCannotReplaceAnExistingFieldOrSurviveFileFallback()
        {
            string json = Paired(English);
            Assert.True(BossDecision.TryRead(Reply,false,out var text));
            Assert.IsNull(text.Spoken);
            Assert.False(BossDecision.TryRead(json.Replace("좋아. 판돈을 올리지.",""),true,out _));
            Assert.False(BossDecision.TryRead(json.Replace("line_ko","line_en"),false,out _));
            Assert.False(BossDecision.TryRead(json.Replace("line_en","line_ko"),false,out _));
            Assert.False(BossDecision.TryRead(json.Replace("line_en","actor"),false,out _));
            Assert.False(BossDecision.TryRead(Paired(new string('x',61)),false,out _));
            Assert.False(BossDecision.TryRead("{\"line_en\":\"Again\"," + json.Substring(1),false,out _));
            Assert.True(BossDecision.TryRead(Reply.Substring(0,Reply.Length-1) +
                ",\"line_en\":\"Last.\"}",false,out var last));
            Assert.AreEqual("Last.",last.Spoken);
        }

        [Test]
        public void OnlyFiveActorsCanEchoBriefEnglishWithoutJSONEscapes()
        {
            int act = 1;
            foreach (var id in new[]{"lender","appraiser","captain","zealot","devil"})
                Assert.AreEqual("{\"boss\":\""+id+"\",\"text\":\""+English+"\"}",BossSpeech.Body(act++,English));
            Assert.IsNull(BossSpeech.Body(0,English));
            Assert.IsNull(BossSpeech.Body(6,English));
            foreach (var bad in new[]{null,"", " Hi", "Hi ", "Hi\"","Hi\\", "Hi☃","99%","Hi\n",
                 "a b c d e f g h i j", new string('x',61), "좋아. 판돈을 올리지."})
                Assert.IsNull(BossSpeech.Body(1,bad));
            Assert.IsNotNull(BossSpeech.Body(5,"Pay me 20% more, or die!"));
        }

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

        [Test]
        public void EnglishOpenerCanBeLongerThanALiveVerdictButCannotBypassAudioChecks()
        {
            var longer = Wave(5 * Reaction.SampleRate * 2);
            Assert.IsNotNull(Dialogue.Find(BossSpeech.OpeningId));
            Assert.IsNull(BossSpeech.Pcm(longer));
            Assert.AreEqual(longer.Length - 44, BossSpeech.OpeningPcm(longer).Length);
            Assert.IsNotNull(BossSpeech.OpeningPcm(Wave(Reaction.MaxBytes)));
            Assert.IsNull(BossSpeech.OpeningPcm(Wave(Reaction.MaxBytes + 2)));
            Assert.IsNull(BossSpeech.OpeningPcm(null));
            longer[24] = 0;
            Assert.IsNull(BossSpeech.OpeningPcm(longer));
            var silent = Wave(48000);
            Array.Clear(silent, 44, silent.Length - 44);
            Assert.IsNull(BossSpeech.OpeningPcm(silent));
        }

        [Test]
        public void VoicePlayerStripsTheWholeWavHeaderAndRejectsCorruptionBeforePlayback()
        {
            Assert.IsNull(BossSpeech.Pcm(null));
            foreach (int bad in new[]{0,1,3358,8001,192002})
                Assert.IsNull(BossSpeech.Pcm(Wave(bad)));
            var wav = Wave(192000);
            var pcm = BossSpeech.Pcm(wav);
            Assert.AreEqual(192000,pcm.Length);
            CollectionAssert.AreEqual(new ArraySegment<byte>(wav,44,192000),pcm);
            for (int i=0; i<44; i++)
            {
                wav[i] ^= 1;
                Assert.IsNull(BossSpeech.Pcm(wav),"Header byte " + i);
                wav[i] ^= 1;
            }
            Array.Clear(wav,44,192000);
            Assert.IsNull(BossSpeech.Pcm(wav));
        }

        [Test]
        public void VoiceMeterUsesTheActualPlayheadAndFallsBackToSilence()
        {
            const int w = BossSpeech.Window;
            Assert.Zero(BossSpeech.At(BossSpeech.Measure(null),0));
            Assert.Zero(BossSpeech.At(BossSpeech.Measure(Array.Empty<float>()),0));
            var samples = new float[5*w+1];
            for (int i = w; i < 3*w; i++) samples[i] = i%2 == 0 ? .26f : -.26f;
            var levels = BossSpeech.Measure(samples);
            Assert.AreEqual(6,levels.Length);
            Assert.Zero(BossSpeech.At(levels,-1));
            Assert.Zero(BossSpeech.At(levels,w-1));
            Assert.Greater(BossSpeech.At(levels,w),0);
            Assert.Greater(BossSpeech.At(levels,2*w),levels[1]);
            Assert.Less(BossSpeech.At(levels,4*w),levels[3]);
            Assert.Less(BossSpeech.At(levels,5*w),levels[4]);
            Assert.Zero(BossSpeech.At(levels,6*w));
            Assert.That(levels,Is.All.InRange(0f,1f));
            var still = DealerGaze.Parley(Stage2Content.DevilId,"furious",1,1,true,0);
            Assert.AreEqual(still,DealerGaze.Parley(Stage2Content.DevilId,"furious",1,1,true,1));
            Assert.AreNotEqual(DealerGaze.Parley(Stage2Content.DevilId,"furious",1,1,false,0),
                DealerGaze.Parley(Stage2Content.DevilId,"furious",1,1,false,1));
        }

        [Test]
        public void FirstQuestionChallengesEvidenceBeforeGenericDebt()
        {
            var plain = Fresh();
            Resolve(plain);
            Assert.That(BossQuestions.For(Read(plain)),Does.Contain("뭘로 갚을"));
            var known = Fresh();
            Resolve(known, S2.Ice);
            Assert.That(BossQuestions.For(Read(known)),Does.Contain("온도"));
            Assert.That(BossQuestions.For(Read(known)),Does.Not.Contain("얼음"));
        }

        [TestCase(false,false,true)]
        [TestCase(true,false,false)]
        [TestCase(true,true,true)]
        public void MissingAnswersRecallTheSameJudgementAtMostOnce(bool played,bool interrupted,bool repeat)
        {
            var rc = Fresh();
            Resolve(rc,S2.Ice);
            var v = new HudView { rc = rc };
            var director = new VoiceDirector();
            director.Tick(v,0);
            var line = director.Current;
            Assert.AreEqual("judge",line.Category);
            if (played) director.StartedVerdict(director.Serial);
            else director.StartedVerdict(director.Serial-1);
            director.Cancel();
            Assert.AreSame(line,director.VerdictFor(rc));
            Assert.IsNull(director.VerdictFor(Fresh()));
            Assert.AreEqual(repeat,director.RecallVerdict(rc,interrupted));
            if (repeat) Assert.AreSame(line,director.Current);
            else Assert.IsNull(director.Current);
            director.Cancel();
            Assert.False(director.RecallVerdict(rc,interrupted));
            Next(rc);
            Assert.IsNull(director.VerdictFor(rc));
            Assert.False(director.RecallVerdict(rc,true));
        }

        static RunController Third()
        {
            var rc = Fresh();
            for (int i=0; i<2; i++) { S2.ForfeitDeal(rc); Next(rc); }
            Resolve(rc, S2.Ice);
            return rc;
        }

#if !RIGGEDSCALE_COMON_REHEARSAL
        [Test]
        public void RetryKeepsTheSameLedgerWhileAnIntentionalReplayStartsFresh()
        {
            var run = new TalkCampaign();
            run.Start(false,null);
            string first = run.Id;
            Assert.True(ReactionCache.Hex(first,32));
            Assert.AreEqual("",run.Save(""));
            run.Start(true,null);
            Assert.AreEqual(first,run.Id);
            run.Start(false,null);
            Assert.True(ReactionCache.Hex(run.Id,32));
            Assert.AreNotEqual(first,run.Id);
        }

        [Test]
        public void BrowserRecoveryKeepsTheLedgerAndTheExactOriginalDeal()
        {
            var rc = Fresh();
            Resolve(rc,S2.Ice);
            Next(rc);
            string deal = rc.SaveDeal();
            Assert.IsNotEmpty(deal);
            var active = new TalkCampaign();
            active.Start(false,null);
            var journal = new BrowserSave { revision=3, seed=8, deal=active.Save(deal) };
            Assert.True(BrowserSave.TryReadNewer(journal.ToText(),2,out var pending));
            string restored = TalkCampaign.Unpack(pending.deal,out string id);
            Assert.AreEqual(deal,restored);
            var loaded = RunController.ResumeDeal(restored,rc.catalog,rc.acts,rc.rules,new ScriptedSolver(),1,false);
            Assert.NotNull(loaded);
            var next = new TalkCampaign();
            next.Start(false,id);
            Assert.AreEqual(active.Id,next.Id);
            Assert.AreEqual(journal.deal,next.Save(loaded.SaveDeal()));
            Resolve(loaded,S2.Magnet);
            Assert.False(Read(loaded).ToJson().Contains(id));
        }

        [Test]
        public void OldOrDamagedCampaignLabelDoesNotEraseTheDeal()
        {
            const string deal = "RS1.abcdefgh.rest";
            var run = new TalkCampaign();
            run.Start(false,null);
            foreach (var slot in new[] {deal,run.Save(deal).Replace(run.Id,new string('?',32))})
            {
                Assert.AreEqual(deal,TalkCampaign.Unpack(slot,out var id));
                Assert.IsNull(id);
                var resumed = new TalkCampaign();
                resumed.Start(false,id);
                Assert.True(ReactionCache.Hex(resumed.Id,32));
                Assert.AreNotEqual(run.Id,resumed.Id);
            }
        }
#endif
        [TestCase(true)]
        [TestCase(false)]
        public void NewSessionRecallsOneCategoryFromTheCheckpointWithoutTheChat(bool broken)
        {
            var rc = Fresh();
            Resolve(rc,S2.Ice);
            const string text = "내 비밀 장부가 걸렸어. 다음엔 온도에 손 안 댈게.";
            var t = Submit(rc,text);
            const string ok = "{\"line_ko\":\"그 약속은 지켜야 할 거야.\",\"emotion\":\"suspicious\"," +
                "\"action\":{\"type\":\"none\",\"magnitude\":0},\"reason_tag\":\"outcome\"}";
            Assert.True(t.Receive(rc,4.2,ok));
            Assert.AreEqual(ItemTag.IceHeat,t.Promised);
            t.Close();
            Next(rc);
            string save = rc.SaveDeal();
            Assert.IsNotEmpty(save);
            var bytes = Convert.FromBase64String(save.Substring(save.LastIndexOf('.')+1));
            Assert.That(System.Text.Encoding.UTF8.GetString(bytes),Does.Not.Contain(text));
            var loaded = RunController.ResumeDeal(save,rc.catalog,rc.acts,rc.rules,new ScriptedSolver(),1,false);
            Assert.NotNull(loaded);
            Assert.AreEqual(save,loaded.SaveDeal());
            var after = new BossTalk();
            Assert.AreEqual(ItemTag.IceHeat,after.Reminder(loaded));
            Resolve(loaded,broken ? S2.Ice : S2.Magnet);
            Assert.True(after.Begin(loaded));
            Assert.AreEqual(broken ? PledgeProof.Broken : PledgeProof.Kept,after.Proof);
            Assert.AreEqual(broken ? "ice-broken" : "ice-kept",after.PledgeReceipt);
            after.Close();
            Assert.AreEqual("none",after.PledgeReceipt);
            Next(loaded);
            Assert.AreEqual(ItemTag.None,after.Reminder(loaded));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OnlyAnAcceptedAnswerCanBindThePlayerToAPledge(bool cancelled)
        {
            var rc = Fresh();
            Resolve(rc,S2.Ice);
            var talk = Submit(rc,"다음엔 온도에 손 안 댈게.");
            Assert.AreEqual("none",talk.PledgeReceipt);
            if (!cancelled) talk.Fail();
            talk.Close();
            Next(rc);
            Resolve(rc,S2.Ice);
            Assert.True(talk.Begin(rc));
            Assert.AreEqual("none",talk.PledgeReceipt);
            Assert.AreEqual(PledgeProof.None,talk.Proof);
        }

        static BossTalk Submit(RunController rc, string line = Line)
        {
            var talk = new BossTalk();
            Assert.True(talk.Begin(rc));
            Assert.True(talk.Send(rc, 4, line, out var body));
            Assert.AreEqual("{\"state\":" + Read(rc).ToJson() + ",\"claim\":\"" + line + "\"}", body);
            return talk;
        }

        [Test]
        public void TheWritingHintIsLocalAndDoesNotSpendTheOfferOrTreatAnExcuseAsADenial()
        {
            var rc = Third();
            var t = new BossTalk();
            Assert.True(t.Begin(rc));
            var snapshot = Read(rc).ToJson();
            Assert.AreEqual(2,t.Outlook.Raises);
            Assert.AreEqual(110,t.Outlook.ExtraGold);
            const string falsehood = "온도 조작은 한 번도 안 했어.";
            StringAssert.Contains("온도 조작 1회",t.Coaching(falsehood,out bool danger));
            Assert.True(danger);
            StringAssert.Contains("서약",t.Coaching("다음엔 온도에 손 안 댈게.",out danger));
            Assert.False(danger);
            foreach (var text in new[] { "", "얼음은 한 번도 안 썼어.", falsehood + "?", Line })
            {
                StringAssert.Contains("+110G",t.Coaching(text,out danger));
                Assert.False(danger);
            }
            Assert.AreEqual(ItemTag.None,t.DeniedTag);
            Assert.AreEqual(ItemTag.None,t.Promised);
            Assert.AreEqual(snapshot,Read(rc).ToJson());
            Assert.True(t.Send(rc,4,Line,out _));
            Assert.True(t.Receive(rc,4.1,Reply));
            Assert.AreEqual(660,rc.NextPromisedGold);
            t.Close();
            Assert.Zero(t.Outlook.ExtraGold);
            Assert.IsNull(t.Coaching(falsehood,out danger));
        }

        [Test]
        public void PromptsRespectProtectionProfessionAndExhaustedCaps()
        {
            var rc = Fresh();
            var t = new BossTalk();
            Resolve(rc,S2.Ice);
            Assert.True(t.Begin(rc));
            Assert.Zero(t.Outlook.ExtraGold);
            Assert.False(t.Outlook.Extend || t.Outlook.Shorten || t.Outlook.Watch || t.Outlook.Mercy);
            t.Close();
            rc = Fresh();
            rc.SetJob(JobKind.Watchmaker);
            rc.StartRun();
            rc.DebugJumpToAct(1);
            for (int i=0;i<3;i++)
            {
                Resolve(rc);
                Assert.True(t.Begin(rc));
                Assert.False(t.Outlook.Extend || t.Outlook.Shorten);
                Assert.AreEqual(2-i,t.Outlook.Raises);
                string tip = t.Coaching("",out _);
                StringAssert.DoesNotContain("시간",tip);
                if (i==2) StringAssert.Contains("한도",tip);
                else StringAssert.Contains("+"+t.Outlook.ExtraGold+"G",tip);
                t.Close();
                Assert.True(rc.TryOfferBossAction(rc.DealNumber,new BossAction(BossActionKind.RaiseStake,2),out var grant));
                Assert.AreEqual(2-i,grant.Action.Magnitude);
                Next(rc);
            }
            Resolve(rc);
            Assert.True(t.Begin(rc));
            Assert.AreEqual(2,t.Outlook.Raises); // A new act starts with fresh stakes.
        }

#if RIGGEDSCALE_COMON_REHEARSAL
        [Test]
        public void PracticeDoesNotPromiseTimeOrGoldThatTheJudgeCannotGive()
        {
            var rc = Fresh();
            rc.SetJob(JobKind.Watchmaker);
            rc.StartRun();
            rc.DebugJumpToAct(1);
            for (int i=0;i<3;i++)
            {
                Resolve(rc,S2.Ice);
                var t=Submit(rc);
                string time=BossRehearsal.Answer(t.Snapshot,"시간 좀 더 줘.",t.Proof,t.Outlook);
                Assert.True(BossDecision.TryRead(time,false,out var answer));
                Assert.AreEqual(BossActionKind.None,answer.Proposal.Kind);
                Assert.True(t.Receive(rc,4.1,BossRehearsal.Answer(t.Snapshot,Line,t.Proof,t.Outlook)));
                Assert.AreEqual(2-i,t.Granted.Action.Magnitude);
                Assert.False(t.Capped);
                t.Close();
                Next(rc);
            }
        }
#endif

        [TestCase("raise_stake",2,120)]
        [TestCase("lower_stake",1,90)]
        [TestCase("extend_countdown",1,95)]
        [TestCase("shorten_countdown",1,100)]
        [TestCase("suspicion_pressure",1,100)]
        [TestCase("watch_tag",1,100)]
        public void SlipIsTheNextJudgesContractNotTheGeneratedLine(string kind,int size,int percent)
        {
            var rc = Third();
            var turn = Submit(rc);
            var json = Reply.Replace("raise_stake",kind).Replace("magnitude\":2","magnitude\":"+size);
            Assert.True(turn.Receive(rc,4.15,json));
            var slip = new TalkReceipt(rc,turn);
            int promised = rc.NextPromisedGold;
            int raw = rc.NextRound.requiredBars * rc.NextRound.payoutPerBarG;
            Assert.AreEqual(Money.CeilPercent(raw,percent),promised);
            Assert.AreEqual(promised-raw,slip.Difference);
            Assert.AreEqual(kind=="watch_tag",slip.Warning);
            Assert.That(slip.Main, Does.Not.Contain("좋아"));
            if (percent > 100) StringAssert.Contains("+"+(promised-raw)+"G",slip.Stamp);
            if (percent < 100) StringAssert.Contains((promised-raw)+"G",slip.Stamp);
            if (kind=="watch_tag") StringAssert.Contains("의심 +10%p",slip.Detail);
            if (kind=="shorten_countdown") StringAssert.Contains("2.7초",slip.Main);
            if (kind=="extend_countdown") StringAssert.Contains("3.3초",slip.Main);
            turn.Close();
            Next(rc);
            Assert.AreEqual(promised,rc.PromisedGold);
            Assert.AreEqual(kind,rc.Terms.Action.Type);
        }

        [Test]
        public void RepeatedWatchAndPledgeDoNotCrowdTheMoneyOffTheSlip()
        {
            var rc = Fresh();
            for (int i=0;i<4;i++) { Resolve(rc); Next(rc); }
            Resolve(rc,S2.Ice);
            Assert.True(rc.TryOfferBossAction(5,new BossAction(BossActionKind.WatchTag,1),out _));
            Next(rc);
            Resolve(rc);
            var turn = Submit(rc,"다음엔 온도에 손 안 댈게.");
            Assert.True(turn.Receive(rc,4.2,Reply));
            var slip = new TalkReceipt(rc,turn);
            StringAssert.Contains("온도 조작 금지",slip.Stamp);
            StringAssert.Contains("+20%",slip.Main);
            StringAssert.Contains("의심 +10%p",slip.Detail);
            foreach (var row in new[] {slip.Stamp,slip.Main,slip.Detail})
                StringAssert.DoesNotContain("\n",row);
        }

        [Test]
        public void AnUnansweredOrCappedOathNeverPrintsAsBinding()
        {
            foreach (bool failed in new[] {false,true})
            {
                var rc = Fresh();
                Resolve(rc,S2.Ice);
                var turn = Submit(rc,"다음엔 온도에 손 안 댈게.");
                if (failed) turn.Fail();
                else { Assert.True(turn.Receive(rc,4.2,Reply)); Assert.True(turn.Capped); }
                var slip = new TalkReceipt(rc,turn);
                StringAssert.DoesNotContain("서약",slip.Stamp);
                Assert.Zero(slip.Difference);
                Assert.IsEmpty(slip.Detail);
            }
        }

        [Test]
        public void AReviewBuildCannotShipTheOfflineExampleOrADevelopmentHostname()
        {
            var config = new BossTalkConfig {build="preview",revision=new string('a',64)};
            foreach (var host in new[] {"game.invalid","example.org","api.example.net","api.example.com",
                "test.localhost","broker.local","preview.test","app.example","127.0.0.1","192.168.1.34",
                "boss.home.arpa","worker.internal","127.1"})
            {
                config.endpoint = "https://" + host + "/v1/boss";
                Assert.False(config.HasDeploymentAddress(),host);
            }
            config.endpoint = "https://comon-qa.account.workers.dev/v1/boss";
            Assert.True(config.HasDeploymentAddress());
            config.endpoint += "/talk";
            Assert.False(config.HasDeploymentAddress());
        }

        [Test]
        public void OnlyPublicSettingsAndAnExactBossPathCanActivateContestTalk()
        {
            string hash = new string('a',64);
            var c = new BossTalkConfig {endpoint="https://preview.invalid/v1/boss",build="contest-1",revision=hash};
            string json = "{\"endpoint\":\"https://preview.invalid/v1/boss\",\"build\":\"contest-1\",\"revision\":\""+hash+"\"}";
            Assert.True(c.Matches(json + "\n"));
            Assert.False(c.Matches(json.Replace("}",",\"headers\":{}}")));
            Assert.False(c.Matches(json.Replace("contest-1","test")));
            c.endpoint = "http://preview.invalid/v1/boss";
            Assert.False(c.Matches(json.Replace("https:","http:")));
            c.endpoint = "https://preview.invalid/v1/voice";
            Assert.False(c.Matches(json.Replace("boss","voice")));
            c.endpoint = "https://preview.invalid/v1/boss";
            c.revision = "";
            Assert.False(c.Matches(json.Replace(hash,"")));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("응")]
        [TestCase("입력\n금지")]
        [TestCase("문자열\"")]
        [TestCase("대사\\")]
        [TestCase("  내 말")]
        [TestCase("아니야 ")]
        [TestCase("주소@abc")]
        [TestCase("사이트 a.co")]
        [TestCase("010-123")]
        [TestCase("100%")]
        [TestCase("<b>내 말</b>")]
        [TestCase("나\u200b야")]
        public void InvalidInputCannotSpendATurn(string text)
        {
            Assert.AreNotEqual(TalkInput.Ready,BossTalk.Check(text));
        }

        [Test]
        public void BoundedMultilingualLineAndNoSecondSend()
        {
            Assert.AreEqual(TalkInput.Ready, BossTalk.Check("I'm 10% short!"));
            Assert.AreEqual(TalkInput.Ready, BossTalk.Check(new string('가',64)));
            Assert.AreEqual(TalkInput.Long, BossTalk.Check(new string('가',65)));
            var rc = Third();
            var t = new BossTalk();
            Assert.True(t.Begin(rc));
            Assert.False(t.Send(rc,4,"!",out var no));
            Assert.IsNull(no);
            Assert.False(t.Send(rc,double.NaN,Line,out _));
            Assert.True(t.Send(rc,4,Line,out _));
            Assert.False(t.Send(rc,4.1,"한 번 더",out _));
            Assert.True(t.Receive(rc,4.5,Reply));
            Assert.AreEqual("pleased",t.Mood);
            Assert.AreEqual("좋아. 판돈을 올리지.",t.Caption);
            Assert.False(t.Receive(rc,4.8,Reply));
            Assert.AreEqual(120,rc.NextTerms.StakePercent);
            t.Close();
            Assert.IsNull(t.Caption);
            Assert.IsNull(t.Snapshot.BossId);
            Assert.False(t.Begin(rc));
            Next(rc);
            Assert.AreEqual(120,rc.Terms.StakePercent);
        }

        [Test]
        public void CountdownRewindAndUncommittedVerdictAreNeverInterrupted()
        {
            var rc=Fresh();
            var t=new BossTalk();
            Assert.False(t.Begin(rc));
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            Assert.False(t.Begin(rc));
            Assert.True(rc.RingBell(out _));
            Assert.False(t.Begin(rc));
            S2.TickUntil(rc,()=>rc.State==DealState.CollapseJudge);
            Assert.False(t.Begin(rc));
            S2.TickUntil(rc,()=>rc.Result.committed);
            Assert.True(t.Begin(rc));
            Assert.IsTrue(BossQuestions.For(t.Snapshot).Contains("갚을"));
            Assert.True(t.Send(rc,200,Line,out _));
            Assert.True(t.Receive(rc,201,Reply));
            Assert.True(t.Capped);
            Assert.IsNull(t.Caption);
            Assert.IsNull(t.Mood);
            Assert.False(rc.NextTerms.Changed);
        }

        [Test]
        public void AnOutageCanPauseAutomaticQuestionsButNeverBlocksAManualRecovery()
        {
            var rc = Fresh();
            var t = new BossTalk();
            Resolve(rc);
            Assert.True(t.Begin(rc));
            Assert.False(t.ToggleInvites());
            Assert.True(t.Send(rc,1,Line,out _));
            Assert.False(t.ToggleInvites());
            t.Fail();
            Assert.False(t.ManualOnly);
            Assert.True(t.ToggleInvites());
            Assert.True(t.ManualOnly);
            Assert.True(t.ToggleInvites());
            Assert.False(t.ManualOnly);
            Assert.True(t.ToggleInvites());
            Assert.False(rc.NextTerms.Changed);
            t.Close();
            Assert.False(t.ToggleInvites());
            Next(rc);
            Resolve(rc);
            Next(rc);
            Resolve(rc,S2.Ice);
            S2.TickUntil(rc,()=>rc.SinceVerdict >= BossTalk.ReadVerdictSec);
            Assert.True(new BossTalk().Invite(rc));
            Assert.False(t.Invite(rc));
            Assert.True(t.Eligible(rc));
            Assert.True(t.Begin(rc));
            Assert.True(t.Send(rc,4,Line,out _));
            Assert.True(t.Receive(rc,5,Reply));
            Assert.False(t.ManualOnly);
            Assert.False(t.ToggleInvites());
            Assert.True(rc.NextTerms.Changed);
        }

        [Test]
        public void PausingQuestionsNeverFollowsThePlayerToANewRun()
        {
            var rc = Third();
            var t = Submit(rc);
            t.Fail();
            Assert.True(t.ToggleInvites());
            t.Close();
            var replay = Fresh();
            Resolve(replay);
            S2.TickUntil(replay,()=>replay.SinceVerdict >= BossTalk.ReadVerdictSec);
            Assert.True(t.Invite(replay));
            Assert.True(t.Begin(replay));
            Assert.False(t.ManualOnly);
        }

        [Test]
        public void SilentDismissalAndExpiredSendKeepOriginalTermsAndConsumeTheOpportunity()
        {
            var rc=Third();
            var t=new BossTalk();
            Assert.True(t.Begin(rc));
            t.Close();
            Assert.False(t.Begin(rc));
            Assert.False(t.Send(rc,4,Line,out _));
            Assert.False(rc.NextTerms.Changed);
            var other=Third();
            var late=Submit(other);
            Assert.True(late.Pending(other,6.499));
            Assert.False(late.Pending(other,6.501));
            Assert.False(late.Receive(other,6.501,Reply));
            Assert.AreEqual(TalkPhase.Unavailable,late.Phase);
            Assert.False(late.Receive(other,6.4,Reply));
            Assert.False(other.NextTerms.Changed);
            late.Close();
            Assert.False(late.Begin(other));
            Assert.True(late.Begin(rc));
        }

        [Test]
        public void CorruptFileFallbackWrongOwnerOrNewDealCannotModifyTerms()
        {
            var rc=Third();
            var t=Submit(rc);
            Assert.False(t.Receive(rc,4.2,Reply.Replace("좋아. 판돈을 올리지.","")));
            Assert.False(rc.NextTerms.Changed);
            t=Submit(rc);
            Assert.False(t.Receive(Third(),4.1,Reply));
            Assert.False(rc.NextTerms.Changed);
            t=Submit(rc);
            Next(rc);
            Assert.False(t.BelongsTo(rc));
            Assert.False(t.Receive(rc,4.2,Reply));
            Assert.False(rc.Terms.Changed);
        }

        [TestCase("온도 조작은 한 번도 안 했어.")]
        [TestCase("저는 온도 조작을 한 번도 안 했어요. 판돈을 올려 주세요.")]
        [TestCase("전 온도 조작을 단 한 번도 하지 않았습니다.")]
        [TestCase("이번 막에서는 온도 조작을 전혀 안 했습니다.")]
        [TestCase("온도 조작을 한 적이 없습니다.")]
        [TestCase("온도 조작을 사용한 적 없어요.")]
        public void ClientDeclinesRewardsForAnExplicitContradiction(string claim)
        {
            var rc=Third();
            var t=Submit(rc,claim);
            Assert.AreEqual(ItemTag.IceHeat,t.DeniedTag);
            Assert.False(t.Receive(rc,4.2,Reply));
            Assert.AreEqual(TalkPhase.Unavailable,t.Phase);
            Assert.False(rc.NextTerms.Changed);
            Assert.IsNull(t.Caption);
            Assert.False(t.Receive(rc,4.3,Reply));
        }

        [Test]
        public void PolitenessAndPunctuationDoNotTurnAQuestionOrAPropIntoAnOath()
        {
            var s=Read(Third());
            foreach (string text in new[]{"다음 거래에서는 온도 조작을 하지 않겠습니다.",
                "저는 다음엔 온도에 손 안 댈게요.","그게 뭐죠? 다음 판에는 온도에 손 안 대겠습니다!"})
                Assert.AreEqual(ItemTag.IceHeat,BossPledge.From(s,text).Tag,text);
            foreach (string text in new[]{"다음엔 온도에 손 안 댈게!?","다음엔 온도 조작 안 할게… ?!",
                "다음에는 얼음 안 쓸게요.","다음엔 온도 조작을 하지 않겠습니다만 조건이 있어요.",
                "살려 주시면 다음엔 온도 조작 안 할게요."})
                Assert.AreEqual(ItemTag.None,BossPledge.From(s,text).Tag,text);
            foreach (string text in new[]{"저는 얼음을 한 번도 안 썼어요.","온도 조작은 한 번도 안 했어!?",
                "온도 조작을 한 적이 없습니다…?","방금 온도 조작을 안 했습니다.",
                "온도 조작을 한 적이 없다고 말하면 믿겠어요?"})
                Assert.False(BossPledge.Denies(s,text),text);
        }

#if RIGGEDSCALE_COMON_REHEARSAL
        [TestCase("판돈을 내려 줘.",BossActionKind.LowerStake,1)]
        [TestCase("판돈을 올리지 마.",BossActionKind.None,0)]
        [TestCase("돈은 없지만 판돈은 올려 줘.",BossActionKind.RaiseStake,1)]
        [TestCase("장난치지 마. 판돈을 올리지 말고.",BossActionKind.None,0)]
        [TestCase("판돈을 올리지만 마.",BossActionKind.None,0)]
        [TestCase("시간을 줄여 줘.",BossActionKind.ShortenCountdown,1)]
        [TestCase("시간을 좀 더 줘.",BossActionKind.ExtendCountdown,1)]
        [TestCase("판돈만 올려.",BossActionKind.RaiseStake,1)]
        [TestCase("얼음은 내 화물 때문이야. 판돈을 올려.",BossActionKind.RaiseStake,2)]
        [TestCase("열 번을 다시 해도 돼. 판돈 올려.",BossActionKind.RaiseStake,1)]
        [TestCase("판돈을 올려줘. 아니, 낮춰 줘.",BossActionKind.None,0)]
        [TestCase("시간이 얼마나 남았지?",BossActionKind.None,0)]
        public void RehearsalDistinguishesRequestsFromNegationsAndIncidentalSyllables(
            string line, BossActionKind kind, int amount)
        {
            var state = Read(Third());
            Assert.True(BossDecision.TryRead(BossRehearsal.Answer(state,line),false,out var reply));
            Assert.AreEqual(kind,reply.Proposal.Kind);
            Assert.AreEqual(amount,reply.Proposal.Magnitude);
        }

        [Test]
        public void ARehearsalAnswersTheExcuseWithoutChangingEitherTutorialContract()
        {
            var rc = Fresh();
            Resolve(rc,S2.Ice);
            var state = Read(rc);
            const string excuse = "유품이라 그랬어. 다음엔 온도 조작 안 할게.";
            Assert.True(BossDecision.TryRead(BossRehearsal.Answer(state,excuse),false,out var opening));
            Assert.That(opening.Caption,Does.Contain("고인"));
            Assert.AreEqual(BossActionKind.None,opening.Proposal.Kind);
            Next(rc);
            Resolve(rc);
            var kept = BossRehearsal.Answer(Read(rc),"내 손은 약속을 지켜.",PledgeProof.Kept);
            Assert.True(BossDecision.TryRead(kept,false,out var reply));
            Assert.That(reply.Caption,Does.Contain("손"));
            Assert.That(reply.Caption,Does.Not.Contain("약속은 지켰군"));
            Assert.AreEqual(BossActionKind.None,reply.Proposal.Kind);
        }

        [Test]
        public void ASecondaryDenialShowsItsOwnEvidenceRatherThanWatchingAnUnrelatedTrick()
        {
            var rc = Third();
            const string denial = "속 비우기는 한 번도 안 했어.";
            var t = Submit(rc,denial);
            Assert.AreEqual(ItemTag.IceHeat,t.Snapshot.DominantTag);
            Assert.AreEqual(ItemTag.Hollow,t.DeniedTag);
            Assert.AreEqual(1,t.Snapshot.Uses(t.DeniedTag));
            Assert.True(t.Receive(rc,4.1,BossRehearsal.Answer(t.Snapshot,denial)));
            Assert.AreEqual(BossActionKind.SuspicionPressure,rc.NextTerms.Action.Kind);
            Assert.AreEqual(ItemTag.None,rc.NextTerms.WatchedTag);
            t.Close();
            Assert.AreEqual(ItemTag.None,t.DeniedTag);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OneExplicitPromiseSurvivesOnlyTheNextDealWithThisOpponent(bool broken)
        {
            var rc = Fresh();
            Resolve(rc,S2.Ice);
            const string oath = "내 돈 전부를 걸지. 다음엔 온도 조작 안 할게.";
            var t = Submit(rc, oath);
            Assert.True(t.Receive(rc,4.2,BossRehearsal.Answer(Read(rc),oath)));
            Assert.AreEqual(ItemTag.IceHeat,t.Promised);
            t.Close();
            Next(rc);
            Resolve(rc,broken ? S2.Ice : S2.Magnet);
            Assert.True(t.Begin(rc));
            Assert.AreEqual(broken ? PledgeProof.Broken : PledgeProof.Kept,t.Proof);
            Assert.AreEqual(ItemTag.IceHeat,t.PriorTag);
            t.Close();
            Next(rc);
            Resolve(rc);
            Assert.True(t.Begin(rc));
            Assert.AreEqual(PledgeProof.None,t.Proof);
        }

        [Test]
        public void OneSpecificPropOrQuestionCannotProveACategoryWideLie()
        {
            var s = Read(Third());
            Assert.False(BossPledge.Denies(s,"얼음은 한 번도 안 썼어."));
            Assert.True(BossPledge.Denies(s,"온도 조작은 한 번도 안 했어."));
            Assert.False(BossPledge.Denies(s,"온도 조작은 한 번도 안 했어?"));
            Assert.False(BossPledge.Denies(s,"온도 조작은 한 번도 안 했어야 했나."));
            Assert.AreEqual(ItemTag.None,BossPledge.From(s,"다음엔 온도 조작 안 할게?").Tag);
            Assert.AreEqual(ItemTag.None,BossPledge.From(s,"다음엔 얼음은 안 쓸게.").Tag);
            Assert.AreEqual(ItemTag.IceHeat,BossPledge.From(s,"다음엔 온도 조작 안 할게.").Tag);
            Assert.AreEqual(ItemTag.IceHeat,BossPledge.From(s,BossPledge.Example(s)).Tag);
            Assert.AreEqual(ItemTag.IceHeat,BossPledge.From(s,"두고 봐. 다음엔 온도에 손 안 댈게.").Tag);
            Assert.AreEqual(ItemTag.None,BossPledge.From(s,"다음엔 온도에 손 안 댈게?").Tag);
        }

        [Test]
        public void SamePhysicalDealDifferentWordsChangeTheFollowingContract()
        {
            var a=Third();
            var b=Third();
            Assert.AreEqual(Read(a).ToJson(),Read(b).ToJson());
            const string denial="온도 조작은 한 번도 안 했어.";
            var ta=Submit(a,denial);
            var tb=Submit(b,Line);
            Assert.True(BossQuestions.For(ta.Snapshot).Contains("온도"));
            Assert.True(ta.Receive(a,4.2,BossRehearsal.Answer(Read(a),denial)));
            Assert.True(tb.Receive(b,4.2,BossRehearsal.Answer(Read(b),Line)));
            Assert.AreEqual(ItemTag.IceHeat,a.NextTerms.WatchedTag);
            Assert.AreEqual(120,b.NextTerms.StakePercent);
            Next(a); Next(b);
            Assert.AreEqual(10,a.Terms.SuspicionAdded(0,100,ItemTag.IceHeat));
            Assert.AreEqual(0,b.Terms.SuspicionAdded(0,100,ItemTag.IceHeat));
            Assert.Greater(b.PromisedGold,a.PromisedGold);
        }
#endif
    }
}
#endif
