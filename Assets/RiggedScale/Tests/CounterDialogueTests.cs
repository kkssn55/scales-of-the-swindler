using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    public class CounterDialogueTests
    {
        static readonly ClaimFacts Honest = new ClaimFacts(true,Provenance.Inherited,2);

        static RunController Start(uint seed=17)
        {
            var rules=PrototypeContent.Rules().Quicken();
            rules.openInspection=true;
            var r=new RunController(Stage2Items.All(),Stage2Content.Campaign(),rules,seed,null);
            r.DuelsEnabled=true;
            r.StartRun();
            r.Table.EnableTyping(true);
            return r;
        }

        static RunController Restore(RunController r,string save) =>
            RunController.ResumeDeal(save,r.catalog,r.acts,r.rules,null,1,false);

        static void Lens(RunController r)
        {
            var t=r.Table;
            if (!t.Claim.Spoken)
            {
                if (t.Typed) Assert.True(t.Answer(t.Send(1),Honest,1.2));
                else Assert.True(t.Say(0));
            }
            Assert.True(t.Play(TrickKind.Gem));
            Assert.True(r.RingBell(out var err),err);
            r.Tick(1.5f);
            if (r.HasRaid) Assert.True(r.TryDistract());
            for (int i=0;i<260 && !t.Held && !t.Final;i++) r.Tick(.01f);
            Assert.True(t.Checkup.Strikes==1);
            Assert.AreEqual(141,r.StepIndex);
            Assert.AreEqual(90,t.Now);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void EachBossHasOnePersuasiveLineAfterLosingTheChat(int act)
        {
            foreach (int risk in new[]{30,60,90})
            {
                var r=Start();
                r.DebugSetSuspicion(risk);
                r.DebugJumpToAct(act);
                var t=r.Table;
                t.EnableTyping(true);
                r.Tick(2.1f);
                int ticket=t.Send(10);
                Assert.Greater(ticket,0);
                Assert.True(t.TimedOut(12.5));
                Assert.AreEqual(risk>=60 ? 2 : 3,t.OptionCount);
                int best=-1;
                for (int i=0;i<t.OptionCount;i++)
                {
                    var score=t.Check(i);
                    if (!(t.Asking ? score.LastChance : score.Persuaded)) continue;
                    Assert.AreEqual(-1,best,"Two options make the same argument.");
                    Assert.AreEqual(-20,score.Weakness,t.Sentence(i));
                    best=i;
                }
                Assert.GreaterOrEqual(best,0,r.boss.id+" at "+risk);
                int expected=risk==90 ? 50 : risk+t.Check(best).Delta;
                Assert.True(t.Say(best));
                Assert.AreEqual(expected,t.Now);
                Assert.AreEqual(risk==90 ? 0 : 1,t.Left);
            }
        }

        [TestCase(80, true, 85)]
        [TestCase(70, false, 75)]
        public void ReprieveCancelsOnlyCostsAlreadyOnTheLedger(int opening,bool beforeCard,int expected)
        {
            var r=Start();
            r.DebugSetSuspicion(opening);
            r.DebugJumpToAct(0);
            var t=r.Table;
            t.EnableTyping(true);
            r.Tick(2.1f);
            Assert.True(t.Answer(t.Send(1),new ClaimFacts(false,Provenance.Inherited,2),1.1));
            Assert.AreEqual(15,t.Claim.Delta);
            Assert.AreEqual(beforeCard,t.Asking);
            if (!beforeCard) Assert.True(t.Play(TrickKind.Lead));
            Assert.True(t.Asking);
            Assert.AreEqual(95,t.AtLine);
            Assert.True(t.Answer(t.Send(2),Honest,2.1));
            Assert.AreEqual(50,t.Now);
            Assert.True(t.ContinueDeal());
            if (beforeCard)
            {
                Assert.AreEqual(60,t.WithCard(TrickKind.Lead));
                Assert.True(t.Play(TrickKind.Lead));
            }
            Assert.True(r.RingBell(out _));
            r.Tick(1.1f);
            Assert.True(r.TryDistract());
            for (int i=0;i<121;i++) r.Tick(.01f);
            Assert.AreEqual(25,t.Checkup.Added);
            Assert.AreEqual(expected,t.Now);
            Assert.AreEqual(0,t.Left);
        }

        [Test]
        public void AClaimBeforeLoadingThePanDoesNotPromiseZeroBars()
        {
            var r=Start();
            r.Tick(2.1f);
            Assert.True(r.RemoveFromPan(1));
            Assert.True(r.RemoveFromPan(2));
            var t=r.Table;
            Assert.Zero(t.Shown);
            Assert.True(t.Abandon(t.Send(1)));
            StringAssert.DoesNotContain("0개",t.Sentence(0));
            Assert.True(t.Check(0).Persuaded);
            Assert.True(t.Say(0));
            Assert.AreEqual(-1,t.StatedBars);
            Assert.Zero(t.Claim.Goods);
            int before=t.Now;
            Assert.True(r.TryPlace(1,2,0,false,1,out _));
            Assert.AreEqual(1,t.Shown);
            Assert.Zero(t.Claim.Goods);
            Assert.AreEqual(before,t.Now);
        }

        [TestCase("헌금으로 내죠.",true)]
        [TestCase("헌금으로는 부족한가요?",true)]
        [TestCase("헌금으로도 충분합니다.",true)]
        [TestCase("기부헌금으로 내죠.",false)]
        [TestCase("헌금으로봇",false)]
        public void AParticleMayEndTheWeaknessButMustNotMatchInsideAWord(string line,bool expected)
        {
            Assert.AreEqual(expected,CounterClaim.Observe(Stage2Content.ZealotId,line).Hit);
        }

        [TestCase("timeout")]
        [TestCase("error")]
        [TestCase("malformed")]
        [TestCase("cancel")]
        public void OfferFallbackAppliesNothingUntilAChoiceIsMade(string mode)
        {
            var r=Start();
            r.Tick(2.1f);
            var t=r.Table;
            int amount=t.Value, risk=t.Now;
            Assert.True(t.Typed);
            Assert.Zero(t.OptionCount);
            Assert.False(t.Say(0));
            int id=mode=="cancel" ? 0 : t.Send(100);
            if (id!=0)
            {
                Assert.True(t.Held);
                Assert.Zero(t.Send(100));
                Assert.False(t.Abandon(id+1));
                Assert.False(t.Answer(id+1,Honest,102));
                Assert.False(r.RingBell(out _));
                Assert.False(t.Play(TrickKind.Lead));
                Assert.False(t.TimedOut(102.499));
                r.Tick(100);
            }
            if (mode=="timeout") Assert.False(t.Answer(id,Honest,102.5));
            else if (mode=="malformed") Assert.False(t.Answer(id,new ClaimFacts(true,Provenance.Bought,999),101));
            else Assert.True(t.Abandon(id));
            Assert.True(t.Switched);
            Assert.False(t.Sending || t.Held || t.Typed || t.Spent);
            Assert.AreEqual(DealState.Placement,r.State);
            Assert.AreEqual(3,t.OptionCount);
            Assert.AreEqual(amount,t.Value);
            Assert.AreEqual(risk,t.Now);
            Assert.AreEqual(1,t.Left);
            Assert.False(t.Answer(id,Honest,103));
            t.EnableTyping(true);
            Assert.False(t.Typed);
            Assert.False(t.Say(3));
            Lens(r);
            Assert.AreEqual(2,t.OptionCount,"A failed offer keeps even a later rescue local.");
            Assert.True(t.Say(t.Check(0).LastChance ? 0 : 1));
            Assert.AreEqual(50,t.Now);
            Assert.AreEqual(0,t.Left);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NoDroppedTickOrDuplicatePleaWhenServiceGoesAway(bool timeout)
        {
            var r=Start();
            r.Tick(2.1f);
            var t=r.Table;
            Lens(r);
            int gold=t.Value, steps=r.StepIndex, grams=t.WeightG;
            float angle=r.CurrentThetaDeg;
            Assert.True(t.Typed && t.Asking);
            Assert.AreEqual(1,t.Left);
            int id=t.Send(10);
            Assert.Greater(id,0);
            for(int i=0;i<1200;i++) r.Tick(.01f);
            if(timeout) Assert.True(t.TimedOut(12.5));
            else Assert.True(t.Abandon(id));
            Assert.False(t.Answer(id,Honest,12.6));
            Assert.False(t.Play(TrickKind.Gem));
            Assert.False(t.Protect());
            Assert.False(t.Stop());
            r.RequestRewind();
            r.Tick(99);
            Assert.AreEqual(steps,r.StepIndex);
            Assert.AreEqual(gold,t.Value);
            Assert.AreEqual(angle,r.CurrentThetaDeg);
            Assert.AreEqual(grams,t.WeightG);
            Assert.AreEqual(90,t.Now);
            Assert.AreEqual(1,t.Left);
            Assert.AreEqual(2,t.OptionCount);
            Assert.AreNotEqual(t.Check(0).LastChance,t.Check(1).LastChance);
            Assert.True(t.Say(t.Check(0).LastChance ? 0 : 1));
            Assert.False(t.Say(1));
            Assert.True(t.Resuming);
            Assert.AreEqual(50,t.Now);
            r.Tick(5);
            Assert.AreEqual(steps,r.StepIndex);
            Assert.True(t.ContinueDeal());
            Assert.False(t.ContinueDeal());
            for(int i=0;i<70;i++) r.Tick(.01f);
            Assert.AreEqual(211,r.StepIndex);
            Assert.True(t.Stop());
            Assert.AreEqual(DealOutcome.Success,r.Result.outcome);
            Assert.AreEqual(50,r.Suspicion);
            Assert.True(r.ConfirmResult());
            Assert.True(r.TryPickLoot(0,out _));
            for (int i=0;i<3;i++) Assert.True(r.TryBuy(PrototypeContent.FakeGold,out _));
            Assert.True(r.NextDeal());
            t.EnableTyping(true);
            Assert.AreEqual(2,r.DealNumber);
            r.Tick(2.1f);
            Assert.True(t.Typed);
            Assert.False(t.Switched);
            Assert.Zero(t.Left);
            int next=t.Send(20);
            Assert.Greater(next,id);
            Assert.False(t.Answer(id,Honest,20.1));
            Assert.True(t.Sending);
            Assert.True(t.Answer(next,new ClaimFacts(true,Provenance.Inherited,-1),20.2));
            Assert.AreEqual(25,t.Now);
        }

        [TestCase(true,Provenance.Inherited,2,true)]
        [TestCase(true,Provenance.Unknown,2,true)]
        [TestCase(true,Provenance.Bought,2,false)]
        [TestCase(false,Provenance.Inherited,2,false)]
        [TestCase(true,Provenance.Inherited,3,false)]
        [TestCase(true,Provenance.Inherited,-1,false)]
        public void TypedRescueDependsOnThreeVisibleFacts(bool hit,Provenance source,int bars,bool succeeds)
        {
            var r=Start();
            var t=r.Table;
            r.Tick(2.1f);
            Lens(r);
            int id=t.Send(6);
            Assert.True(t.Answer(id,new ClaimFacts(hit,source,bars),6.12));
            Assert.Zero(t.Left);
            Assert.False(t.Answer(id,Honest,6.2));
            Assert.AreEqual(succeeds,t.Plea.LastChance);
            Assert.AreEqual(succeeds,t.Resuming);
            Assert.AreEqual(!succeeds,t.Rejected);
            Assert.AreEqual(succeeds?50:90,t.Now);
            if(succeeds) Assert.True(t.ContinueDeal());
            else
            {
                Assert.AreEqual(DealState.CollapseJudge,r.State);
                Assert.AreEqual(InspectionStamp.Expose,t.Stamp);
                Assert.True(r.Result.busted);
                Assert.Zero(r.Result.payoutG);
            }
        }

        [Test]
        public void RetryingOrReloadingTheFirstDealDoesNotRefundAnExcuseOrReopenChat()
        {
            var r=Start();
            var entry=r.SaveDeal();
            Assert.IsNotEmpty(entry);
            Assert.NotNull(Restore(r,entry));
            string other=Start(99).SaveDeal();
            int changes=0;
            r.Table.CheckpointChanged+=()=>{ entry=r.RememberCounter(entry); changes++; };
            r.Tick(2.1f);
            Assert.True(r.Table.Abandon(r.Table.Send(5)));
            var noNetwork=Restore(r,entry);
            Assert.NotNull(noNetwork);
            noNetwork.Table.EnableTyping(true);
            Assert.False(noNetwork.Table.Typed);
            Assert.AreEqual(1,noNetwork.Table.Left);
            Lens(r);
            Assert.True(r.Table.Say(r.Table.Check(0).LastChance ? 0 : 1));
            Assert.AreEqual(2,changes);
            Assert.AreEqual(other,r.RememberCounter(other));
            var again=Restore(r,entry);
            Assert.NotNull(again);
            Assert.AreEqual(1,again.DealNumber);
            Assert.AreEqual(0,again.Table.Left);
            Assert.AreEqual(30,again.Table.Now);
            again.Tick(2.1f);
            Lens(again);
            Assert.False(again.Table.Asking);
            Assert.True(again.Result.busted);
            again.StartRun();
            Assert.AreEqual(1,again.Table.Left);
            Assert.False(again.Table.Switched);
        }

        [Test]
        public void DisconnectWhileReadingKeepsTheInputSurfaceAndCannotDoubleSpend()
        {
            var r=Start();
            r.Tick(2);
            var t=r.Table;
            int id=t.Send(0), changes=0;
            t.CheckpointChanged+=()=>changes++;
            t.SwitchToChoices();
            t.SwitchToChoices();
            Assert.AreEqual(1,changes);
            Assert.AreEqual(3,t.OptionCount);
            Assert.False(t.Sending || t.Held);
            Assert.False(t.Answer(id,Honest,.5));
            Assert.AreEqual(1,t.Left);
        }

#if RIGGEDSCALE_COMON
        [TestCase(1,0)]
        [TestCase(1,1)]
        [TestCase(3,2)]
        public void AnUnavailableOptionalBargainNeverReopensThePaidVerdict(int deal,int choice)
        {
            var r=Start();
            for (int n=1;n<deal;n++) { S2.ForfeitDeal(r); BossAIStateTests.Next(r); }
            S2.ToPlacement(r);
            Assert.True(r.Forfeit());
            int risk=r.Table.Now,gold=r.Table.Value,cash=r.bag.cashG;
            var t=new BossTalk();
            Assert.True(t.Begin(r));
            Assert.AreEqual(0,t.LocalCount(r));
            Assert.True(t.Send(r,0,"다음 거래는 얼마요?",out _));
            t.Fail();
            Assert.AreEqual(deal<=2 ? 2 : 3,t.LocalCount(r));
            Assert.False(t.ChooseLocal(r,3));
            Assert.True(t.ChooseLocal(r,choice));
            Assert.False(t.ChooseLocal(r,0));
            Assert.AreEqual(choice,t.LocalChoice);
            Assert.AreEqual(risk,r.Table.Now);
            Assert.AreEqual(gold,r.Table.Value);
            Assert.AreEqual(cash,r.bag.cashG);
            Assert.AreEqual(choice==2?BossActionKind.ExtendCountdown:BossActionKind.None,r.NextTerms.Action.Kind);
            t.Close();
            Assert.AreEqual(0,t.LocalCount(r));
        }
#endif

#if RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL
        [Test]
        public void ContestWireAcceptsSentencesButNeverExecutableActionsContactsOrForgedReceipts()
        {
            var r=Start();
            r.Tick(2.1f);
            string line="I inherited two gold bars. Interest first.";
            Assert.AreEqual("{\"deal\":1,\"phase\":\"offer\",\"prior\":\"none\",\"bars\":2,\"risk\":30,\"claim\":\""+line+"\"}",
                CounterWire.Body(r,line));
            foreach(string bad in new[]{"site.test","site. com","site. COM","Gold. I owe 123456.","<break />","foo@bar","a\nb","나\"금"})
                Assert.IsNull(CounterWire.Body(r,bad),bad);
            int id=r.Table.Send(30);
            Assert.IsNull(CounterWire.Body(r,line));
            const string receipt="{\"weakness\":true,\"origin\":\"inherited\",\"bars\":2,\"accepted\":true,\"reply\":"+
                "{\"line_ko\":\"이자부터라. 좋아.\",\"line_en\":\"Interest first. Now we can talk.\",\"emotion\":\"pleased\","+
                "\"action\":{\"type\":\"none\",\"magnitude\":0},\"reason_tag\":\"suspicion\"}}";
            foreach(string bad in new[]{receipt+"x",receipt.Replace("true","false"),receipt.Replace("accepted\":true","accepted\":false"),receipt.Replace("inherited","admin"),
                receipt.Replace("bars\":2","bars\":02"),receipt.Replace("none","watch_item"),
                receipt.Replace("weakness\":","weakness\":true,\"weakness\":"),receipt.Replace("magnitude\":0","magnitude\":9")})
                Assert.False(CounterWire.Read(r,bad,out _,out _),bad);
            Assert.True(CounterWire.Read(r,receipt,out var facts,out var answer));
            Assert.AreEqual("이자부터라. 좋아.",answer.Caption);
            Assert.True(r.Table.Answer(id,facts,31));
            Assert.AreEqual(5,r.Table.Now);
            Assert.False(CounterWire.Read(r,receipt,out _,out _));
        }
#endif
    }
}
