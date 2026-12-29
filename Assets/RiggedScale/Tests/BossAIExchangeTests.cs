using System;
using System.Linq;
using NUnit.Framework;
using RiggedScale.Tests;
using static RiggedScale.Core.Tests.BossAIStateTests;

namespace RiggedScale.Core.Tests
{
    public class BossAIExchangeTests
    {
        const string Json = "{\"line_ko\":\"값을 더 쳐 주지.\",\"emotion\":\"threatening\"," +
            "\"action\":{\"type\":\"raise_stake\",\"magnitude\":2},\"reason_tag\":\"tag_repeat\"}";
        static RunController Third()
        {
            var rc = Fresh();
            for (int i = 1; i < 3; ++i) { S2.ForfeitDeal(rc); Next(rc); }
            S2.ForfeitDeal(rc);
            return rc;
        }

        [Test]
        public void WorkerOutputAndExplicitFileMarkerAreDistinct()
        {
            Assert.True(BossDecision.TryRead(Json, false, out var d));
            Assert.AreEqual("값을 더 쳐 주지.", d.Caption);
            Assert.AreEqual(BossActionKind.RaiseStake, d.Proposal.Kind);
            Assert.AreEqual(2, d.Proposal.Magnitude);
            Assert.False(BossDecision.TryRead(Json, true, out _));
            string file = Json.Replace(d.Caption, "");
            Assert.False(BossDecision.TryRead(file, false, out _));
            Assert.True(BossDecision.TryRead(file, true, out var f));
            Assert.IsNull(f.Caption);
            Assert.True(f.UseFile);
            Assert.False(BossDecision.TryRead(file.Replace("raise_stake", "win"), true, out _));
            Assert.True(BossDecision.TryRead(" {\n\"action\": {\"magnitude\": 0, \"type\":\"none\"},\n" +
                "\"emotion\":\"calm\", \"reason_tag\":\"none\", \"line_ko\":\"좋아. 어디 해 봐!\" }\n", false, out _));
        }

        [Test]
        public void RejectUnknownFieldsDuplicatesIncompleteDataMarkupAndInvalidMagnitudes()
        {
            foreach (string raw in new[] { null, "", "null", "{}", "[]", " " + Json + " null",
                Json.Replace("tag_repeat", "new_reason"), Json.Replace("threatening", "angry"),
                Json.Replace("raise_stake", "cheat"), Json.Replace("line_ko", "line_en"),
                Json.Replace("emotion", "reason_tag"), Json.Replace("\"magnitude\"", "\"type\""),
                Json.Replace("2}", "2,\"tag\":\"ice\"}"), Json.Replace("2}", "2,\"magnitude\":2}"),
                Json.Replace("2}", "2.0}"), Json.Replace("2}", "02}"), Json.Replace("2}", "-1}"),
                Json.Replace("2}", "2147483648}"), Json.Replace("2}", "1e1}"),
                Json.Replace("2}", "null}"), Json.Replace("2}", "\"2\"}"),
                Json.Replace("값을 더 쳐 주지.", "세. 문장. 금지"), Json.Replace("값을", "<b>값을</b>"),
                Json.Replace("값을", "\\u003c"), Json.Replace("값을", "말\n말"),
                Json.Replace("값을", new string('가', 61)), Json + new string(' ', 2049) })
            {
                Assert.False(BossDecision.TryRead(raw, false, out _), raw);
            }
            for (int i = 0; i < Json.Length; i++)
                Assert.False(BossDecision.TryRead(Json.Substring(0, i), false, out _));
            Assert.True(BossDecision.TryRead(Json.Replace("값을 더 쳐 주지.", new string('가', 60)), false, out _));
        }

        [TestCase(2.499, true)]
        [TestCase(2.500, true)]
        [TestCase(2.501, false)]
        [TestCase(-0.01, false)]
        public void SingleCommitAndHardRealTimeDeadline(double elapsed, bool inTime)
        {
            var rc = Third();
            var gate = new BossExchange();
            Assert.True(gate.TryOpen(rc, true, 12, out var s));
            Assert.AreEqual(3, s.DealIndex);
            Assert.False(gate.TryOpen(rc, true, 12.2, out _));
            Assert.AreEqual(inTime, gate.TryAccept(rc, 12 + elapsed, Json, false, out _, out var caption));
            Assert.AreEqual(inTime ? "값을 더 쳐 주지." : null, caption);
            Assert.False(gate.TryAccept(rc, 12.1, Json, false, out _, out _));
            Assert.False(gate.TryOpen(rc, true, 14, out _));
            Next(rc);
            Assert.AreEqual(inTime ? 660 : 550, rc.PromisedGold);
            Assert.AreEqual(rc.PromisedGold, Resolve(rc).payoutG);
        }

        [Test]
        public void NoRequestDuringInspectionOrCountdownOrBeforeTheRewindWindowCloses()
        {
            var rc = Fresh();
            var gate = new BossExchange();
            S2.ToPlacement(rc);
            S2.PlaceEmptyBars(rc);
            Assert.True(rc.RingBell(out _));
            for (int i = 0; i < 1500 && rc.State == DealState.Countdown; ++i)
            {
                Assert.False(gate.TryOpen(rc, true, i / 100.0, out _));
                rc.Tick(.01f);
            }
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            Assert.False(gate.TryOpen(rc, true, 10, out _));
            S2.TickUntil(rc, () => rc.Result.committed);
            Assert.True(gate.TryOpen(rc, true, 13, out _));
            Assert.True(gate.TryAccept(rc, 13, Json, false, out var protectedTerms, out var caption));
            Assert.False(protectedTerms.Changed);
            Assert.IsNull(caption);
        }

        [Test]
        public void SwitchingOffMalformedCancelledOldRunAndNewIntroCannotChangeTheNextDeal()
        {
            foreach (string mode in new[] { "disabled", "cancel", "stale", "malformed", "intro" })
            {
                var rc = Third();
                var gate = new BossExchange();
                Assert.AreEqual(mode != "disabled", gate.TryOpen(rc, mode != "disabled", 4, out _));
                if (mode == "cancel") gate.Cancel();
                if (mode == "intro") Next(rc);
                Assert.False(gate.TryAccept(mode == "stale" ? Third() : rc, 4.2,
                    mode == "malformed" ? "{" : Json, false, out _, out _));
                Assert.False(gate.TryOpen(rc, true, 4.3, out _));
                if (mode != "intro") Next(rc);
                Assert.AreEqual(550, rc.PromisedGold, mode);
                Assert.False(rc.Terms.Changed);
            }
        }

        [Test]
        public void ClientCapsUntrustedMagnitudeAndDropsConflictingWordsEvenWhenServerFailedToClamp()
        {
            foreach (bool file in new[] { false, true })
            {
                var rc = Third();
                var gate = new BossExchange();
                Assert.True(gate.TryOpen(rc, true, 0, out _));
                string raw = file ? Json.Replace("값을 더 쳐 주지.", "") : Json.Replace("2}", "99999}");
                Assert.True(gate.TryAccept(rc, 0, raw, file, out var applied, out var caption));
                Assert.IsNull(caption);
                Assert.AreEqual(2, applied.Action.Magnitude);
                Next(rc);
                Assert.AreEqual(660, Resolve(rc).payoutG);
            }
        }

        [Test]
        public void ApprovedEndpointHasOnlyTwoPublicKeysAndCannotRedirect()
        {
            var c = new BossConfig { endpoint = "https://game.invalid/v1/boss", build = "demo-a.1" };
            string Config() => "{\"endpoint\":\"" + c.endpoint + "\",\"build\":\"" + c.build + "\"}";
            Assert.True(c.Matches(Config() + "\n"));
            Assert.False(c.Matches(Config().Replace("}", ",\"extra\":\"bad\"}")));
            foreach (var address in new[] {
                "http://game.invalid/v1/boss","https://127.0.0.1/v1/boss","https://localhost/v1/boss",
                "https://.invalid/v1/boss","https://game.invalid:8443/v1/boss","https://test@game.invalid/v1/boss",
                "https://game.invalid/v1/boss/","https://game.invalid/v1/boss?x","https://game.invalid/v1/voice" })
            {
                c.endpoint = address;
                Assert.False(c.Matches(Config()), address);
            }
        }

        [TestCase(568,320)]
        [TestCase(800,600)]
        [TestCase(844,390)]
        [TestCase(1280,720)]
        public void OfflineToggleIsVisibleAndWorksIndependentlyOfHavingRecordings(int w, int h)
        {
            var rc = Fresh();
            S2.ToPlacement(rc);
            rc.Tick(.6f);
            foreach (bool on in new[] {false,true})
            {
                var bad = HudLint.Look(rc, new[]{w,h}, (v,_) =>
                {
                    v.touch = v.paused = v.voicePanel = v.bossAvailable = true;
                    v.voiceReady = v.liveAvailable = false;
                    if (v.voice.Online != on) v.voice.ToggleOnline();
                }, 1f, out var hud, out _);
                Assert.IsEmpty(bad, string.Join("\n", bad));
                Assert.True(hud.g.hits.Single(x => x.act == HudAct.VoiceOnline).on);
#if RIGGEDSCALE_COMON_REHEARSAL
                const string label = "담판 연습";
#else
                const string label = "보스 담판";
#endif
                Assert.True(hud.g.draws.Any(d => d.text == label + (on ? "   켬" : "   끔")));
            }
        }
    }
}
