using System;
using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using RiggedScale.Tests;

namespace RiggedScale.Core.Tests
{
    public class CounterScreenTests
    {
        static RunController Prepare()
        {
            var rules = PrototypeContent.Rules().Quicken();
            rules.openInspection = true;
            var rc = new RunController(Stage2Items.All(),Stage2Content.Campaign(),rules,14,null){DuelsEnabled=true};
            rc.StartRun();
            return rc;
        }

        [TestCase(1024,576)]
        [TestCase(800,600)]
        [TestCase(844,390)]
        [TestCase(390,844)]
        [TestCase(320,180)]
        public void LateIntroSkipCannotPickAnAnswerOrOpenChat(int width,int height)
        {
            foreach (bool typing in new[]{false,true})
            {
                var rc=Prepare();
                var t=rc.Table;
                t.EnableTyping(typing);
                var hud=new Hud();
                float scale=HudLayout.Scale(width,height);
                var v=new HudView {rc=rc,meta=new MetaProgress(),drag=new DragSession(rc),
                    w=width/scale,h=height/scale,clock=2f,touch=width<900,landed=1f};
                rc.Tick(rc.DealIntroSec-.01f);
                hud.Build(v,.04f);
                var skip=hud.g.hits.Single(b=>b.on && b.act==HudAct.Skip);
                float x=skip.x+skip.w/2, y=skip.y+skip.h/2;
                Assert.True(hud.g.At(x,y).Same(skip));
                rc.Tick(.02f); // The intro ends before the tap reaches Unity.
                Assert.AreEqual(DealState.Placement,rc.State);
                hud.Build(v,.04f);
                Assert.True(hud.g.hits.Any(b=>b.on && b.act==(typing ? HudAct.WriteStory : HudAct.Testimony)));
                foreach (var b in hud.g.hits.Where(b=>b.on && b.act!=HudAct.Block))
                    Assert.True(b.y+b.h+8f<=skip.y || skip.y+skip.h+8f<=b.y ||
                        b.x+b.w+8f<=skip.x || skip.x+skip.w+8f<=b.x,"Late skip overlaps "+b.act);
                hud.Press(x,y);
                HudCommands.Run(v,hud.Release(x,y));
                Assert.AreEqual(-1,t.Choice);
                Assert.AreEqual(30,t.Now);
            }
        }

        [TestCase(PrototypeContent.CoinRoll,141,600)]
        [TestCase(Stage2Items.StampDie,141,700)]
        public void ATimeoutNeverRemovesLooseStockBeforeThePlayerResumes(string id,int step,int grams)
        {
            var rules=PrototypeContent.Rules().Quicken();
            rules.openInspection=true;
            rules.startItemIds=new[]{PrototypeContent.FakeGold,PrototypeContent.FakeGold,
                PrototypeContent.Lead,PrototypeContent.Lead,id,id};
            var r=new RunController(Stage2Items.All(),Stage2Content.Campaign(),rules,20261220u,null)
                { DuelsEnabled=true };
            r.StartRun();
            var t=r.Table;
            t.EnableTyping(true);
            r.Tick(2.1f);
            Assert.True(r.RemoveFromPan(r.bag.items[2].uid));
            Assert.True(r.TryPlace(r.bag.items[4].uid,0,1,false,1,out _));
            Assert.True(r.TryPlace(r.bag.items[5].uid,0,0,false,1,out _));
            Assert.True(t.Answer(t.Send(0),new ClaimFacts(true,Provenance.Inherited,2),.2));
            Assert.True(t.Play(TrickKind.Gem));
            Assert.True(r.RingBell(out _));
            r.Tick(1.1f);
            for(int i=0;i<300 && t.Running && !t.Held;i++)
            {
                if (r.CanDistract) r.TryDistract();
                r.Tick(.01f);
            }
            Assert.True(t.Asking && t.Checkup.Strikes==1);
            Assert.AreEqual(step,r.StepIndex);
            Assert.AreEqual(TrickKind.Gem,t.Card.Kind);
            Assert.AreEqual(600,t.WeightG);
            int amount=t.Value;
            float angle=r.CurrentThetaDeg;
            var model=r.CountdownModel;
            int[] points=Enumerable.Range(0,model.PointCount).Where(i=>!model.IsBossPoint(i) &&
                (model.UidOf(i)==r.bag.items[4].uid || model.UidOf(i)==r.bag.items[5].uid)).ToArray();
            Assert.AreEqual(2,points.Length);
            int ticket=t.Send(3);
            r.Tick(5);
            Assert.True(t.TimedOut(5.5));
            Assert.False(t.Answer(ticket,new ClaimFacts(true,Provenance.Inherited,2),5.6));
            Assert.AreEqual(90,t.Now);
            Assert.AreEqual(1,t.Left);
            Assert.AreEqual(2,t.OptionCount);
            Assert.True(t.Say(Enumerable.Range(0,2).Single(i=>t.Check(i).LastChance)));
            Assert.AreEqual(50,t.Now);
            r.Tick(4);
            Assert.AreEqual(amount,t.Value);
            Assert.AreEqual(step,r.StepIndex);
            Assert.AreEqual(angle,r.CurrentThetaDeg);
            var v=new HudView {rc=r,meta=new MetaProgress(),drag=new DragSession(r),w=1440,h=810,clock=2f,landed=1f};
            var hud=new Hud();
            void CheckHeader()
            {
                hud.Build(v,.04f);
                var lines=hud.g.draws.Where(d=>d.kind==HudKind.Text).Select(d=>d.text);
                Assert.True(lines.Any(x=>x.Contains(t.WeightG+"g")));
                Assert.True(lines.Any(x=>x.Contains("가짜 보석")));
            }
            CheckHeader();
            foreach (int p in points)
            {
                model.GetFrame(p,out var before);
                Assert.AreEqual(grams/2000f,before.mass,.001f);
            }
            Assert.True(t.ContinueDeal());
            Assert.False(t.Play(TrickKind.Ice));
            r.Tick(.01f);
            Assert.AreEqual(step+1,r.StepIndex);
            CheckHeader();
            foreach (int p in points)
            {
                model.GetFrame(p,out var after);
                Assert.AreEqual(grams/2000f,after.mass,.001f);
                Assert.Zero(after.flags & ItemFrame.Hidden);
                Assert.AreEqual(grams/2000f,r.recorder.FrameAt(step-1,p).mass,.001f);
                Assert.AreEqual(grams/2000f,r.recorder.FrameAt(step,p).mass,.001f);
            }
        }

        [TestCase(1280,720)]
        [TestCase(896,414)]
        [TestCase(390,844)]
        public void BothFallbackPanelsKeepTheirChoicesAndNumbersInReach(int width,int height)
        {
            var r=Prepare();
            var t=r.Table;
            var hud=new Hud();
            float scale=HudLayout.Scale(width,height);
            var v=new HudView {rc=r,meta=new MetaProgress(),drag=new DragSession(r),
                w=width/scale,h=height/scale,clock=2f,touch=width<900,landed=1f};
            void SelectFirst(int count)
            {
                hud.Build(v,.04f);
                var issues=HudLint.Check(hud.g,v.w,v.h).ToList();
                Assert.IsEmpty(issues,string.Join("\n",issues));
                var hits=hud.g.hits.Where(h=>h.on && h.act==HudAct.Testimony).ToList();
                Assert.AreEqual(count,hits.Count);
                Assert.False(hud.g.hits.Any(h=>h.on && h.act==HudAct.WriteStory));
                foreach (var hit in hits)
                    Assert.True(hud.g.At(hit.x+hit.w*.5f,hit.y+hit.h*.5f).Same(hit));
                string[] text=hud.g.draws.Where(d=>d.kind==HudKind.Text).Select(d=>d.text).ToArray();
                Assert.True(text.Any(s=>s.Contains("이번 거래는 선택지로")));
                CollectionAssert.Contains(text,Hud.Money(t.Value));
                CollectionAssert.Contains(text,t.Now+" / 90");
                if (t.Asking) CollectionAssert.Contains(text,"멈춤   1.59초 남음");
                Assert.True(HudCommands.Run(v,hits.Single(h=>h.a==(t.Asking && !t.Check(0).LastChance ? 1 : 0))));
            }
            t.EnableTyping(true);
            r.Tick(2.1f);
            Assert.True(t.Abandon(t.Send(1)));
            SelectFirst(3);
            Assert.AreEqual(5,t.Now);
            Assert.True(t.Play(TrickKind.Gem));
            Assert.True(r.RingBell(out _));
            r.Tick(1.1f);
            for (int i=0;i<200 && !t.Held;i++) r.Tick(.01f);
            Assert.True(t.Asking);
            SelectFirst(2);
            Assert.AreEqual(50,t.Now);
            Assert.AreEqual(141,r.StepIndex);
            Assert.Zero(t.Left);
        }

        [TestCase(1180,900)]
        [TestCase(1280,720)]
        [TestCase(896,414)]
        [TestCase(960,600)]
        [TestCase(1024,768)]
        [TestCase(390,844)]
        public void AllFourNumbersStayVisibleFromTheOfferThroughTheReceipt(int width,int height)
        {
            var rc = Prepare();
            var bad = new List<string>();
            float scale = HudLayout.Scale(width,height);
            var hud = new Hud();
            var v = new HudView {rc=rc,meta=new MetaProgress(),drag=new DragSession(rc),
                w=width/scale,h=height/scale,clock=2f,touch=width<=900,landed=1f};
            void Inspect(string where)
            {
                hud.Build(v,.04f);
                bad.AddRange(HudLint.Check(hud.g,v.w,v.h).Select(s => where+" "+s));
                var text = hud.g.draws.Where(d=>d.kind==HudKind.Text).Select(d => d.text).ToArray();
                Assert.That(text,Does.Contain(Hud.Money(rc.Table.Goal)));
                Assert.That(text,Does.Contain(Hud.Money(rc.Table.Value)));
                Assert.That(text,Does.Contain(rc.Table.Now+" / "+rc.Table.Line));
                Assert.That(text,Does.Contain("검사선 "+rc.Table.Line));
            }
            void Tap(HudAct action, int a = 0)
            {
                var hit=hud.g.hits.First(h=>h.on && h.act==action && h.a==a);
                Assert.IsTrue(hud.g.At(hit.x+hit.w/2,hit.y+hit.h/2).Same(hit));
                Assert.True(HudCommands.Run(v,hit));
            }
            rc.Tick(1);
            Inspect("제안");
            rc.Tick(1);
            Inspect("선택");
            Tap(HudAct.Testimony);
            Inspect("거짓말");
            Tap(HudAct.TrickCard,(int)TrickKind.Gem);
            Inspect("보석");
            Tap(HudAct.EditOffer);
            Inspect("가방");
            Tap(HudAct.EditOffer);
            Inspect("시작");
            Tap(HudAct.Bell);
            Inspect("첫 종");
            rc.Tick(1);
            for(int j=0;j<80;j++) rc.Tick(.01f);
            Inspect("경고");
            Tap(HudAct.Distract);
            for(int j=0;j<32;j++) rc.Tick(.01f);
            Inspect("시선");
            Tap(HudAct.Protect);
            Inspect("뒤집기");
            for (int j=0;j<78;j++) rc.Tick(.01f);
            Inspect("멈춤");
            int value=rc.Table.Value, risk=rc.Table.Now;
            Tap(HudAct.StopScale);
            rc.Tick(1.5f);
            Inspect("정산");
            Assert.AreEqual(value,rc.Result.payoutG);
            Assert.AreEqual(risk,rc.Result.suspicionAfter);
            Assert.AreEqual(DealState.CollapseJudge,rc.State);
            Assert.IsEmpty(bad,string.Join("\n",bad));
        }

        [TestCase(CounterTake.Guard,InspectionStamp.Pass,10,TrickKind.Ice)]
        [TestCase(CounterTake.Guard,InspectionStamp.Pass,20,TrickKind.Gem)]
        [TestCase(CounterTake.Guard,InspectionStamp.Pass,15,TrickKind.Lead)]
        [TestCase(CounterTake.Guard,InspectionStamp.Pass,17,TrickKind.Hollow)]
        [TestCase(CounterTake.Guard,InspectionStamp.Pass,15,TrickKind.Magnet)]
        [TestCase(CounterTake.Guard,InspectionStamp.Pass,20,TrickKind.Cloth)]
        [TestCase(CounterTake.Watch,InspectionStamp.Watch,60,TrickKind.Gem)]
        [TestCase(CounterTake.Excuse,InspectionStamp.Pass,50,TrickKind.Gem)]
        [TestCase(CounterTake.Expose,InspectionStamp.Expose,90,TrickKind.Gem)]
        public void EveryRecordingUsesOnlyVisibleHitTargets(CounterTake take,InspectionStamp stamp,int risk,TrickKind kind)
        {
            var rc=Prepare();
            var film=new CounterFilm(take,kind);
            var hud=new Hud();
            var v=new HudView {rc=rc,meta=new MetaProgress(),drag=new DragSession(rc),
                w=1440,h=810,clock=2f,atDoor=true,landed=1f};
            bool Tap(HudAct action,int a,int b)
            {
                foreach (var hit in hud.g.hits)
                {
                    if (!hit.on || hit.act!=action || hit.a!=a) continue;
                    Assert.True(hud.g.At(hit.x+hit.w*.5f,hit.y+hit.h*.5f).Same(hit),action.ToString());
                    if (action==HudAct.Confirm)
                    {
                        Ink TextInk(string text) => hud.g.draws
                            .Where(d=>d.kind==HudKind.Text && d.text==text)
                            .OrderByDescending(d=>d.h).First().top;
                        var warning=TextInk("경고 "+rc.Table.WarningAt);
                        Assert.True(warning.r>.9f && warning.g>.8f && warning.b<.5f,"Yellow warning marker");
                        string word=stamp==InspectionStamp.Pass ? "통과" :
                            stamp==InspectionStamp.Watch ? "의심" : "EXPOSE";
                        var ink=TextInk(word);
                        Assert.AreEqual(ink.Rgb,TextInk(risk+" / "+rc.Table.Line).Rgb);
                        if (stamp==InspectionStamp.Watch) Assert.AreEqual(warning.Rgb,ink.Rgb);
                        if (stamp==InspectionStamp.Expose) Assert.Greater(ink.r,ink.g);
                        if (stamp==InspectionStamp.Pass) Assert.Greater(ink.g,ink.r);
                    }
                    if (action==HudAct.Enter) { v.atDoor=false; return true; }
                    return HudCommands.Run(v,hit);
                }
                return false;
            }
            const float dt=1f/OpeningFilm.Fps;
            for(int i=1;i<OpeningFilm.MaxFrames && !film.Complete && film.Error==null;i++)
            {
                if(!v.atDoor) rc.Tick(dt);
                v.clock+=dt;
                hud.Build(v,dt);
                film.Advance(i,rc,Tap);
            }
            Assert.IsNull(film.Error);
            Assert.True(film.Complete);
            Assert.AreEqual(risk,rc.Table.Now);
            Assert.AreEqual(stamp,rc.Table.Stamp);
        }

        [Test]
        public void APressInAnOverlayCannotSpendAnInput()
        {
            var rc=Prepare();rc.Tick(2);
            var v = new HudView{rc=rc,paused=true};
            var hit = new HudHit{act=HudAct.Testimony,on=true};
            HudCommands.Run(v,hit);
            Assert.AreEqual(-1,rc.Table.Choice);
            v.paused=false;v.unfocused=true;
            HudCommands.Run(v,hit);
            Assert.AreEqual(-1,rc.Table.Choice);
            v.unfocused=false;
            HudCommands.Run(v,hit);
            Assert.AreEqual(0,rc.Table.Choice);
        }
    }
}
