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
            Tap(HudAct.TrickCard,1);
            Inspect("추");
            Tap(HudAct.EditOffer);
            Inspect("가방");
            Tap(HudAct.EditOffer);
            Inspect("시작");
            Tap(HudAct.Bell);
            Inspect("첫 종");
            rc.Tick(1);
            for(int j=0;j<120;j++) rc.Tick(.01f);
            Inspect("경고");
            Tap(HudAct.Muffle,2);
            for(int j=0;j<60;j++) rc.Tick(.01f);
            Inspect("기침");
            Tap(HudAct.Muffle,1);
            Inspect("덮개");
            int value=rc.Table.Value, risk=rc.Table.Now;
            Tap(HudAct.StopScale);
            rc.Tick(1.5f);
            Inspect("정산");
            Assert.AreEqual(value,rc.Result.payoutG);
            Assert.AreEqual(risk,rc.Result.suspicionAfter);
            Assert.AreEqual(DealState.CollapseJudge,rc.State);
            Assert.IsEmpty(bad,string.Join("\n",bad));
        }

        [TestCase(CounterTake.Guard,InspectionStamp.Pass,25)]
        [TestCase(CounterTake.Watch,InspectionStamp.Watch,65)]
        [TestCase(CounterTake.Excuse,InspectionStamp.Pass,50)]
        [TestCase(CounterTake.Expose,InspectionStamp.Expose,90)]
        public void EveryRecordingUsesOnlyVisibleHitTargets(CounterTake take,InspectionStamp stamp,int risk)
        {
            var rc=Prepare();
            var film=new CounterFilm(take);
            var hud=new Hud();
            var v=new HudView {rc=rc,meta=new MetaProgress(),drag=new DragSession(rc),
                w=1440,h=810,clock=2f,atDoor=true,landed=1f};
            bool Tap(HudAct action,int a,int b)
            {
                foreach (var hit in hud.g.hits)
                {
                    if (!hit.on || hit.act!=action || hit.a!=a) continue;
                    Assert.True(hud.g.At(hit.x+hit.w*.5f,hit.y+hit.h*.5f).Same(hit),action.ToString());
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
