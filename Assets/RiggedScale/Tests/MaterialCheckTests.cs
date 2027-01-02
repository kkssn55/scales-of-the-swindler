using System;
using System.Linq;
using NUnit.Framework;
using RiggedScale.Tests;

namespace RiggedScale.Core.Tests
{
    public sealed class MaterialCheckTests
    {
        static RunController Offer()
        {
            var rules=PrototypeContent.Rules().Quicken();
            rules.openInspection=true;
            var r=new RunController(Stage2Items.All(),Stage2Content.Campaign(),rules,20261220,null)
                { DuelsEnabled=true };
            r.StartRun();
            r.Tick(2.1f);
            Assert.True(r.Table.Say(0));
            Assert.AreEqual(5,r.Table.Now);
            return r;
        }

        static RunController Start(TrickKind kind)
        {
            var r=Offer();
            if (kind!=TrickKind.None) Assert.True(r.Table.Play(kind));
            Assert.True(r.RingBell(out var why),why);
            r.Tick(1.1f);
            Assert.True(r.Table.Running);
            Assert.True(r.TryDistract());
            return r;
        }

        static void To(RunController r,int step)
        {
            for (int i=0;i<310 && r.StepIndex<step && r.Table.Running && !r.Table.Held;i++) r.Tick(.01f);
            Assert.AreEqual(step,r.StepIndex);
        }

        [TestCase(TrickKind.Ice,ItemTag.IceHeat)]
        [TestCase(TrickKind.Gem,ItemTag.Forgery)]
        [TestCase(TrickKind.Lead,ItemTag.Hollow)]
        [TestCase(TrickKind.Hollow,ItemTag.Hollow)]
        [TestCase(TrickKind.Magnet,ItemTag.Magnetic)]
        [TestCase(TrickKind.Cloth,ItemTag.Conceal)]
        public void DevilRemembersAProtectedSwapAndBlocksItsWholeFamily(TrickKind kind,ItemTag family)
        {
            var r=Start(kind);
            To(r,90);
            Assert.True(r.Table.Protect());
            To(r,170);
            Assert.True(r.Table.Stop());
            Assert.True(r.ConfirmResult());
            // Only skip the intervening acts. The seal must come from this
            // actual transaction, even when no evidence was left behind.
            r.DebugJumpToAct(4);
            Assert.AreEqual(4,r.ActIndex);
            Assert.AreEqual(family,r.Mods.sealedTags & family);
            r.Tick(2.1f);
            var t=r.Table;
            Assert.True(t.Say(Enumerable.Range(0,t.OptionCount).OrderBy(i=>t.Check(i).Delta).First()));
            Assert.True(t.CanPlay);
            int before=t.Now;
            for (int i=1;i<=Trick.Count;i++)
            {
                var candidate=(TrickKind)i;
                if ((Trick.Of(candidate).Tag&family)==0) continue;
                Assert.False(t.ForSale(candidate));
                Assert.False(t.Play(candidate));
                Assert.AreEqual(before,t.Now);
                Assert.False(t.Checkup.Active);
            }
            Assert.True(t.Play(Enumerable.Range(1,Trick.Count).Select(i=>(TrickKind)i).First(t.ForSale)));
        }

        // Play and reload a real R2. R1 leaves 10 risk, the matching story
        // is worth -30, and three shells and two ingots leave a 600g gap.
        static RunController LowRiskSecondDeal(bool typing)
        {
            var r=Start(TrickKind.Ice);
            To(r,90);
            Assert.True(r.Table.Protect());
            To(r,170);
            Assert.True(r.Table.Stop());
            Assert.True(r.ConfirmResult());
            Assert.True(r.TryPickLoot(0,out _));
            for (int i=0;i<3;i++) Assert.True(r.TryBuy(PrototypeContent.FakeGold,out _));
            for (int i=r.bag.items.Count(p=>p.data.id==PrototypeContent.Lead);i<2;i++)
                Assert.True(r.TryBuy(PrototypeContent.Lead,out _));
            Assert.True(r.NextDeal());
            r=RunController.ResumeDeal(r.SaveDeal(),r.catalog,r.acts,r.rules,null,1,false);
            Assert.NotNull(r);
            r.DuelsEnabled=true;
            r.Table.EnableTyping(typing);
            r.Tick(2.1f);
            int col=0;
            foreach (var item in r.bag.items.Where(p=>p.data.id==PrototypeContent.FakeGold).Take(3))
                Assert.True(r.TryPlace(item.uid,col++,0,false,1,out _));
            col=0;
            foreach (var item in r.bag.items.Where(p=>p.data.id==PrototypeContent.Lead).Take(2))
            {
                Assert.True(r.TryPlace(item.uid,col,2,false,1,out _));
                col+=2;
            }
            var t=r.Table;
            Assert.AreEqual(10,t.Opening);
            Assert.AreEqual(3,t.Shown);
            if (typing) Assert.True(t.Answer(t.Send(0),new ClaimFacts(true,Provenance.Inherited,3),.5));
            else Assert.True(t.Say(Enumerable.Range(0,t.OptionCount).OrderBy(i=>t.Check(i).Delta).First()));
            Assert.AreEqual(-30,t.Claim.Delta);
            Assert.Zero(t.Now);
            return r;
        }

        [Test]
        public void ZeroFloorIsPrintedOnTheSlipAndTheReceiptKeepsTheFullCost()
        {
            var r=LowRiskSecondDeal(false);
            var t=r.Table;
            var hud=new Hud();
            var v=new HudView { rc=r,w=1280,h=720,meta=new MetaProgress(),drag=new DragSession(r),landed=1f };
            bool Printed(string text) => hud.g.draws.Any(d=>d.text!=null && d.text.Contains(text));
            hud.Build(v,.05f);
            Assert.True(Printed("설득 10→0"));
            Assert.AreEqual(-10,t.ClaimChange(t.Claim));
            Assert.True(t.Play(TrickKind.Lead));
            Assert.True(r.RingBell(out _));
            r.Tick(1.1f);
            Assert.True(r.TryDistract());
            To(r,170);
            Assert.True(t.Stop());
            Assert.AreEqual(35,t.Now);
            r.Tick(2f);
            hud.Build(v,.05f);
            Assert.True(Printed("말 -10"));
            Assert.True(Printed("납심 +10"));
            Assert.True(Printed("둔탁한 울림 +25"));
            Assert.False(Printed("설득 -30"));
        }

        [TestCase(TrickKind.Ice,5,5)]
        [TestCase(TrickKind.Gem,15,90)]
        [TestCase(TrickKind.Lead,10,35)]
        [TestCase(TrickKind.Hollow,12,47)]
        [TestCase(TrickKind.Magnet,10,40)]
        [TestCase(TrickKind.Cloth,5,15)]
        public void PersuasionCannotPrepayAHiddenDiscountOnTheNextInspection(TrickKind kind,int cost,int after)
        {
            var r=LowRiskSecondDeal(false);
            var t=r.Table;
            Assert.AreEqual(cost,t.WithCard(kind));
            Assert.True(t.Play(kind));
            Assert.AreEqual(cost,t.Now);
            Assert.True(r.RingBell(out _));
            r.Tick(1.1f);
            Assert.True(r.TryDistract());
            for (int i=0;i<190 && t.Running && !t.Held && t.Checkup.Strikes==0;i++) r.Tick(.01f);
            Assert.AreEqual(after-cost,t.Checkup.Added);
            Assert.AreEqual(after,t.Now);
            Assert.AreEqual(kind==TrickKind.Gem,t.Asking);
            if (t.Asking)
            {
                Assert.AreEqual(141,r.StepIndex);
                Assert.True(t.Say(Enumerable.Range(0,t.OptionCount).First(i=>t.Check(i).LastChance)));
                Assert.AreEqual(50,t.Now);
                Assert.Zero(t.Left);
            }
        }

        [Test]
        public void AGoodTypedStoryCannotHideAnAirBubbleFromTheLens()
        {
            var r=LowRiskSecondDeal(true);
            var t=r.Table;
            Assert.True(t.Play(TrickKind.Gem));
            Assert.True(r.RingBell(out _));
            r.Tick(1.1f);
            Assert.True(r.TryDistract());
            To(r,141);
            Assert.True(t.Asking);
            Assert.AreEqual(90,t.Now);
            Assert.True(t.Abandon(t.Send(2)));
            Assert.True(t.Say(Enumerable.Range(0,t.OptionCount).First(i=>!t.Check(i).LastChance)));
            Assert.AreEqual(DealOutcome.Voided,r.Result.outcome);
            Assert.Zero(r.Result.payoutG);
        }

        [TestCase(TrickKind.Ice,690,0,30,5)]
        [TestCase(TrickKind.Gem,600,0,75,15)]
        [TestCase(TrickKind.Lead,600,0,40,10)]
        [TestCase(TrickKind.Hollow,600,0,65,12)]
        [TestCase(TrickKind.Magnet,200,400,55,10)]
        [TestCase(TrickKind.Cloth,640,0,45,5)]
        public void PrintThePriceBeforeCommittingAndUseTheSameMass(TrickKind kind,int grams,int pull,int gain,int risk)
        {
            var r=Offer();
            var t=r.Table;
            Assert.AreEqual(risk,t.Price(kind));
            Assert.AreEqual(5+risk,t.WithCard(kind));
            int before=t.Peak;
            float gross=r.PreviewNow.startKg;
            Assert.False(t.Play(TrickKind.None));
            Assert.False(t.Play((TrickKind)255));
            Assert.True(t.Play(kind));
            Assert.False(t.Play(TrickKind.Lead));
            Assert.AreEqual(before+gain,t.Peak);
            Assert.AreEqual(5+risk,t.Now);
            Assert.AreEqual(grams,t.WeightG);
            Assert.AreEqual(pull,t.PullG);
            Assert.That(r.PreviewNow.startKg,Is.EqualTo(gross+.001f*grams).Within(1e-4f));
            r.Tick(20);
            Assert.Zero(t.Checkup.Age);
            Assert.False(t.CanProtect);
            Assert.AreEqual(grams,t.WeightG);
            Assert.False(t.OpeningSupport);
        }

        [Test]
        public void SupportBelongsOnlyToTheUnfinishedStarterOffer()
        {
            var r=Offer();
            var t=r.Table;
            Assert.True(t.OpeningSupport);
            Assert.True(r.RemoveFromPan(3));
            Assert.False(t.OpeningSupport);
            Assert.True(r.TryPlace(3,0,1,false,1,out _));
            Assert.False(t.OpeningSupport);
            Assert.True(r.RingBell(out _));
            Assert.False(t.OpeningSupport);
            Assert.False(r.CountdownModel.OnStop(0));
        }

        [Test]
        public void WaitingDoesNotAddMassOrAwardFreeGold()
        {
            var r=Start(TrickKind.None);
            var t=r.Table;
            Assert.True(t.OpeningSupport);
            Assert.LessOrEqual(t.Value,t.Goal);
            Assert.Zero(t.WeightG);
            Assert.AreEqual(300,r.CountdownSteps);
            To(r,CounterTable.SupportSteps-1);
            Assert.True(t.OpeningSupport);
            r.Tick(.01f);
            Assert.False(t.OpeningSupport);
            Assert.False(t.Stop());
            for (int i=0;i<300 && t.Running;i++) r.Tick(.01f);
            Assert.AreEqual(StopReason.Tilt,t.Reason);
            Assert.Zero(r.Result.payoutG);
        }

        [Test]
        public void StoppingBetweenABelatedSwapAndTheLensPaysTheFullRate()
        {
            var r=Start(TrickKind.None);
            To(r,60);
            var t=r.Table;
            Assert.True(t.Play(TrickKind.Gem));
            Assert.False(t.OpeningSupport);
            Assert.True(r.CountdownModel.OnStop(59));
            Assert.False(r.CountdownModel.OnStop(60));
            To(r,199);
            Assert.True(t.CanStop && t.Value>t.Goal);
            Assert.True(t.Checkup.Warning);
            Assert.AreEqual(20,t.Now);
            int shown=t.Value;
            Assert.True(t.Stop());
            r.Tick(3);
            Assert.AreEqual(shown,r.Result.payoutG);
            Assert.AreEqual(1,t.Left);
            Assert.AreEqual(970,r.DebtG);
            Assert.Zero(t.Checkup.Strikes);

            var missed=Start(TrickKind.None);
            To(missed,60);
            Assert.True(missed.Table.Play(TrickKind.Gem));
            To(missed,201);
            Assert.True(missed.Table.Asking);
            Assert.AreEqual(90,missed.Table.Now);
            Assert.False(missed.Table.Stop());
            Assert.False(missed.Table.Protect());
        }

        [TestCase(TrickKind.Gem)]
        [TestCase(TrickKind.Lead)]
        [TestCase(TrickKind.Magnet)]
        [TestCase(TrickKind.Cloth)]
        public void APressOnTheLastVisibleWarningPrecedesTheNextPhysicsSample(TrickKind kind)
        {
            var r=Start(kind);
            var t=r.Table;
            To(r,t.Card.TestAt);
            var v=new HudView { rc=r, w=1280, h=720, meta=new MetaProgress(), drag=new DragSession(r) };
            var hud=new Hud();
            void Press(HudAct act)
            {
                hud.Build(v,.05f);
                var button=hud.g.hits.Single(x=>x.on && x.act==act);
                Assert.True(button.press,act.ToString());
                Assert.True(HudCommands.Run(v,button));
            }
            int price=t.Now;
            Press(HudAct.Protect);
            Assert.AreEqual(t.Card.TestAt,t.Checkup.Plan.ProtectedAt);
            r.Tick(.05f);
            Assert.Zero(t.Checkup.Strikes);
            Assert.AreEqual(price,t.Now);
            To(r,299);
            int quote=t.Value;
            Press(HudAct.StopScale);
            r.Tick(.05f);
            Assert.AreEqual(299,t.Stopped);
            Assert.AreEqual(StopReason.Player,t.Reason);
            Assert.AreEqual(quote,t.Value);
            Assert.AreEqual(quote>t.Goal ? quote : 0,r.Result.payoutG);
        }

        [Test]
        public void MeltRespectsTheInsertionTimeAndDoesNotRefillOnCooling()
        {
            var r=Start(TrickKind.Ice);
            var t=r.Table;
            To(r,51);
            Assert.AreEqual(660,t.WeightG);
            var a=r.CountdownModel.Evaluate(.5f,0);
            Assert.True(t.Protect());
            To(r,151);
            Assert.AreEqual(660,t.WeightG);
            To(r,201);
            Assert.AreEqual(630,t.WeightG);
            var b=r.CountdownModel.Evaluate(2f,0);
            Assert.That(a.MassTotal-b.MassTotal,Is.EqualTo(.03f).Within(.0001f));
            Assert.That(a.Sx-b.Sx,Is.EqualTo(.03f*ScaleGeometry.PanCenterX).Within(.0001f));
            var plan=new TrickPlan(TrickKind.Ice,80);
            Assert.Zero(plan.Grams(79,1f));
            Assert.AreEqual(690,plan.Grams(80,1f));
            Assert.AreEqual(600,plan.Grams(180,3f));
            Assert.AreEqual(630,plan.Grams(180,1f));
        }

        [Test]
        public void ThePlugRingsOnceAndBracingReducesTheRealImpulse()
        {
            var r=Start(TrickKind.Lead);
            var braced=Start(TrickKind.Lead);
            To(r,120); To(braced,120);
            Assert.True(r.Table.Checkup.Warning);
            Assert.AreEqual(15,r.Table.Now);
            Assert.True(braced.Table.Protect());
            To(r,121); To(braced,121);
            Assert.AreEqual(40,r.Table.Now);
            Assert.AreEqual(15,braced.Table.Now);
            Assert.False(r.Table.Protect());
            var plan=braced.Table.Checkup.Plan;
            Assert.Zero(plan.Tap(119)); Assert.Zero(plan.Tap(121));
            Assert.Greater(r.Table.Checkup.Plan.Tap(120),plan.Tap(120));
            Assert.Less(r.CurrentThetaDeg,braced.CurrentThetaDeg,"The hammer presses the right arm down.");
            To(r,149); To(braced,149);
            Assert.Greater(Math.Abs(r.CurrentThetaDeg-braced.CurrentThetaDeg),.1f);
            To(r,250);
            Assert.AreEqual(1,r.Table.Checkup.Strikes);
            Assert.AreEqual(25,r.Table.Checkup.Added);
        }

        [Test]
        public void HollowSeamNeedsSustainedRealTiltAndCanStillBeWedged()
        {
            foreach (bool save in new[]{false,true})
            {
                var r=Start(TrickKind.Hollow);
                var t=r.Table;
                int over=0;
                To(r,105);
                Assert.True(t.Checkup.Warning);
                Assert.Zero(t.Checkup.Strikes);
                while (r.StepIndex<205 && over<MaterialCheck.TiltTicks-1)
                {
                    r.Tick(.01f);
                    over=Math.Abs(r.CurrentThetaDeg)>=MaterialCheck.TiltDegrees ? over+1 : 0;
                    Assert.Zero(t.Checkup.Strikes);
                    Assert.AreEqual(over,t.Checkup.Tilted);
                }
                Assert.AreEqual(17,over);
                if (save) Assert.True(t.Protect());
                To(r,220);
                Assert.AreEqual(save ? 0 : 35,t.Checkup.Added);
                Assert.AreEqual(save ? 15 : 0,t.Checkup.Fee);
                Assert.AreEqual(save ? 17 : 52,t.Now);
                Assert.AreEqual(save ? 0 : 1,t.Checkup.Strikes);
            }
        }

        [Test]
        public void MagnetPullIsTemporaryForceNotInertialMass()
        {
            var r=Start(TrickKind.Magnet);
            var t=r.Table;
            To(r,160);
            Assert.AreEqual(400,t.PullG);
            Assert.True(t.CanProtect);
            To(r,161);
            Assert.AreEqual(560,t.PullG);
            Assert.AreEqual(200,t.WeightG);
            Assert.AreEqual(30,t.Checkup.Added);
            To(r,209);
            Assert.AreEqual(400,t.PullG);
            Assert.AreEqual(200,t.WeightG);
            var model=r.CountdownModel;
            var a=model.Evaluate(1.59f,0);
            var b=model.Evaluate(1.6f,0);
            Assert.AreEqual(a.Iz,b.Iz,1e-6f);
            Assert.AreEqual(a.MassTotal,b.MassTotal,1e-6f);
            Assert.That(b.ForceMoment-a.ForceMoment,Is.EqualTo(.16f*ScaleGeometry.G*ScaleGeometry.PanCenterX).Within(.0001f));
            Assert.AreEqual(160,t.Checkup.Plan.PullGrams(159,.4f));
            Assert.AreEqual(224,t.Checkup.Plan.PullGrams(160,.4f));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void ADripTrayOnlyCatchesFutureDrops(int lost)
        {
            var r=Start(TrickKind.Cloth);
            var t=r.Table;
            for (int i=0;i<lost;i++)
            {
                To(r,105+i*75);
                Assert.True(t.Checkup.Warning);
                Assert.AreEqual(640-i*40,t.WeightG);
                r.Tick(.01f);
                Assert.AreEqual(600-i*40,t.WeightG);
                Assert.AreEqual(i+1,t.Checkup.Strikes);
            }
            To(r,lost==0 ? 55 : r.StepIndex);
            Assert.AreEqual(lost<3,t.Protect());
            Assert.False(t.Protect());
            To(r,290);
            Assert.AreEqual(640-40*lost,t.WeightG);
            Assert.AreEqual(10+lost*10,t.Now);
            Assert.AreEqual(640,t.Checkup.Plan.Grams(104,1));
            Assert.AreEqual(640-40*lost,t.Checkup.Plan.Grams(299,1));
        }

        [Test]
        public void AllSixModelsAndTheirSignalsAreDistinctAndFinite()
        {
            var kinds=new System.Collections.Generic.HashSet<string>();
            for (int i=1;i<=Trick.Count;i++)
            {
                var k=(TrickKind)i;
                Assert.True(kinds.Add(Trick.Of(k).Action));
                foreach (var mesh in new[]{ItemModels.Swap(k),ItemModels.Probe(k),ItemModels.Safeguard(k)})
                {
                    Assert.Greater(mesh.TriangleCount,10);
                    Assert.Less(mesh.VertexCount,65536);
                    mesh.Bounds(out var lo,out var hi);
                    Assert.True(lo.x<hi.x && lo.y<hi.y && lo.z<hi.z,k.ToString());
                    Assert.That(hi.x-lo.x,Is.LessThan(.2f));
                }
            }
            Assert.AreEqual(6,kinds.Count);
        }

        [TestCase(1440,810)]
        [TestCase(1280,720)]
        [TestCase(1024,768)]
        [TestCase(896,414)]
        [TestCase(390,844)]
        public void EveryCardAndItsOwnWarningHaveReachableControls(int width,int height)
        {
            float scale=HudLayout.Scale(width,height);
            for (int i=1;i<=6;i++)
            {
                var r=Offer(); var t=r.Table;
                var hud=new Hud();
                var v=new HudView { rc=r,meta=new MetaProgress(),drag=new DragSession(r),
                    w=width/scale,h=height/scale,clock=2f,touch=width<=900,landed=1f };
                void Inspect()
                {
                    hud.Build(v,.04f);
                    var bad=HudLint.Check(hud.g,v.w,v.h).ToArray();
                    Assert.IsEmpty(bad,string.Join("\n",bad));
                }
                void Tap(HudAct act,int arg=0)
                {
                    var hit=hud.g.hits.Single(h=>h.on && h.act==act && h.a==arg);
                    Assert.True(hud.g.At(hit.x+hit.w/2,hit.y+hit.h/2).Same(hit),act.ToString());
                    Assert.True(HudCommands.Run(v,hit));
                }
                Inspect();
                Assert.AreEqual(6,hud.g.hits.Count(h=>h.on && h.act==HudAct.TrickCard));
                Tap(HudAct.TrickCard,i);
                Inspect();
                Tap(HudAct.Bell);
                r.Tick(1.1f); To(r,90);
                Inspect();
                Assert.True(hud.g.draws.Any(d=>d.kind==HudKind.Text && d.text==t.Card.Action));
                Tap(HudAct.Distract);
                Tap(HudAct.Protect);
                Assert.True(t.Checkup.Protected);
                To(r,205);
                Inspect();
                int price=t.Value;
                Tap(HudAct.StopScale);
                Assert.AreEqual(price,r.Result.payoutG);
                Assert.Greater(price,t.Goal);
                Assert.False(r.Result.busted);
                Inspect();
            }
        }

        [Test]
        public void PreviousReleaseLedgerConvertsAllFiveIdsWithoutReordering()
        {
            // A synthetic RS1 intro written and re-opened with ae7c42a. The
            // fixture owns two bars, five loose props, 0 cash and no core.
            const string snapshot="RS1.CD892F6E.AGQpNQEBAAAAAAAAAAAAAAAAAAAA6AMAAAAAAAAAAB4AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
                "AAAAAAAAAAAAAAAAAAAAAAP////8AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
                "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
                "AAAAAAAAAAAAAAAAAAAAAAAAACAAAAAcAAAABAAAACWZha2VfZ29sZAMAAAAAAAAAAAAAAMD/AADA/wAAAAACAAAACWZha2V" +
                "fZ29sZAMAAAAAAAAAAAAAAMD/AADA/wAAAAADAAAAA3JhdAIAAAAAAAAAAAAAAMD/AADA/wAAAAAEAAAABGNyYWICAAAAAAA" +
                "AAAAAAADA/wAAwP8AAAAABQAAAAVzbmFpbAEAAAAAAAAAAAAAAMD/AADA/wAAAAAGAAAABHRvYWQCAAAAAQAAAAAAAADA/wA" +
                "AwP8AAAAABwAAAAVzbmFrZQIAAAAAAAAAAAAAAMD/AADA/wAAAAAEU09CAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
                "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
            var rules=PrototypeContent.Rules().Quicken();
            rules.openInspection=true;
            RunController Read(string s) => RunController.ResumeDeal(s,Stage2Items.All(),
                Stage2Content.Campaign(),rules,null,1,false);
            var r=Read(snapshot);
            Assert.NotNull(r);
            CollectionAssert.AreEqual(new[]{PrototypeContent.FakeGold,PrototypeContent.FakeGold,PrototypeContent.CoinRoll,
                Stage2Items.TinPlate,Stage2Items.GiltLeaf,Stage2Items.StampDie,Stage2Items.FalseBase},
                r.bag.items.Select(x=>x.data.id));
            Assert.AreEqual(1,r.bag.items[4].durability);
            Assert.AreEqual(1,r.bag.items[5].trace);
            Assert.AreEqual(8,r.bag.SlotsUsed(rules));
            Assert.That(r.bag.WeightKg(rules),Is.EqualTo(2.55f).Within(.0001f));
            string next=r.SaveDeal();
            Assert.AreNotEqual(snapshot,next);
            Assert.AreEqual(next,Read(next).SaveDeal());
        }
    }
}
