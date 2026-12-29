#if RIGGEDSCALE_COMON
using System.Linq;
using NUnit.Framework;
using RiggedScale.Tests;
using static RiggedScale.Core.Tests.BossAIStateTests;

namespace RiggedScale.Core.Tests
{
    public class ParleyHudTests
    {
        const string Yes = "{\"line_ko\":\"그렇다면 약속을 지켜.\",\"emotion\":\"suspicious\",\"action\":{\"type\":\"none\",\"magnitude\":0},\"reason_tag\":\"outcome\"}";

        static void Shop(RunController rc)
        {
            if (rc.State == DealState.CollapseJudge) Assert.True(rc.ConfirmResult());
            Assert.True(rc.ShopOpen);
            if (rc.LootOpen) Assert.True(rc.TryPickLoot(0,out _));
            rc.Tick(1f);
        }

        [TestCase(0)]
        [TestCase(4)]
        public void TouchPlayersCanTakeTheirTurnAfterTheVerdictAndSeeRepeatRisk(int act)
        {
            var rc = Fresh();
            if (act > 0) rc.DebugJumpToAct(act);
            Resolve(rc,S2.Ice);
            Shop(rc);
            var t = new BossTalk();
            Assert.True(t.Eligible(rc));
            foreach (var size in HudLint.Sizes.Concat(new[] { new[]{568,320},new[]{800,600} }))
            {
                var bad=HudLint.Look(rc,size,(v,h)=>{v.touch=true;v.canTalk=t.Eligible(rc);},2,out var hud,out _);
                Assert.IsEmpty(bad,string.Join("\n",bad));
                Assert.True(hud.g.hits.Single(h=>h.act==HudAct.Parley).on);
                if (act==4) Assert.True(hud.g.draws.Any(d=>d.text?.Contains("반복 시 의심") == true));
            }
            Assert.True(t.Begin(rc));
            t.Close();
            Assert.False(t.Eligible(rc));
        }

        [Test]
        public void ThePledgeIsVisibleBeforeShoppingAndUpdatesWhenThePlayerRemovesTheProp()
        {
            var rc=Fresh(); Resolve(rc,S2.Ice);
            var t=new BossTalk();
            Assert.True(t.Begin(rc));
            Assert.True(t.Send(rc,1,"다음엔 온도 조작 안 할게.",out _));
            Assert.True(t.Receive(rc,1.5,Yes));
            t.Close();
            Shop(rc);
            Assert.AreEqual(ItemTag.IceHeat,t.Reminder(rc));
            Assert.AreEqual(ItemTag.None,t.Reminder(Fresh()));
            void Label(string expected)
            {
                foreach(var size in HudLint.Sizes)
                {
                    var bad = HudLint.Look(rc,size,(v,h)=>v.promisedTag=t.Reminder(rc),2,out var hud,out _);
                    Assert.IsEmpty(bad,string.Join("\n",bad));
                    Assert.True(hud.g.draws.Any(d=>d.text?.Contains(expected)==true),expected);
                }
            }
            Label("내 약속");
            Next(rc);
            S2.ToPlacement(rc); rc.bag.items.Clear(); S2.PlaceEmptyBars(rc,S2.Ice); rc.Tick(.8f);
            Label("지금 울리면 약속 위반");
            foreach (var p in rc.layout.Snapshot()) rc.RemoveFromPan(p.uid);
            Label("없이 거래");
            Resolve(rc,S2.Magnet);
            Assert.AreEqual(ItemTag.None,t.Reminder(rc));
            Assert.True(t.Begin(rc));
            Assert.AreEqual(PledgeProof.Kept,t.Proof);
            Assert.AreNotEqual(BossQuestions.For(t.Snapshot,t.Proof), BossQuestions.For(t.Snapshot,PledgeProof.Broken));
        }
    }
}
#endif
