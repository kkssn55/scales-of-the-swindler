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
