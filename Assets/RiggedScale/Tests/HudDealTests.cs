using System.Collections.Generic;
using NUnit.Framework;
using RiggedScale.Core;

namespace RiggedScale.Tests
{
    /// <summary>거래 화면(소개, 배치, 3초, 판정)이 모든 보스와 창 크기에서 겹치거나 잘리지 않는다.</summary>
    public class HudDealTests
    {
        static RunController New(int act = 0, bool counter = false)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), 20261220u, null);
            rc.StartRun();
            if (act > 0) rc.DebugJumpToAct(act);
            if (counter) rc.DebugForceCounter();
            return rc;
        }

        static void Until(RunController rc, DealState state) { for (int i = 0; i < 20000 && rc.State != state; i++) rc.Tick(0.01f); }

        static void Clean(RunController rc, System.Action<HudView, Hud> ready = null)
        {
            var all = new List<string>();
            foreach (int[] size in HudLint.Sizes) all.AddRange(HudLint.Look(rc, size, ready));
            Assert.IsEmpty(all, string.Join("\n", all));
        }

        [Test]
        public void Placement_FitsEveryWindow([Range(0, 4)] int act, [Values(false, true)] bool counter)
        {
            RunController rc = New(act, counter);
            Until(rc, DealState.Placement);
            rc.Tick(2f);
            Clean(rc);
        }

        [Test]
        public void Placement_FitsWithAFullBag()
        {
            RunController rc = New();
            Until(rc, DealState.Placement);
            rc.bag.Add(rc.FindDef(Stage2Items.BigGold));
            Assert.AreEqual(rc.rules.bagSlots, rc.bag.SlotsUsed(rc.rules));
            rc.Tick(2f);
            Clean(rc);
            rc.bag.Add(rc.FindDef(Stage2Items.Electromagnet));      // 넘쳐도 한 줄에 다 보인다
            Clean(rc);
        }

        [Test]
        public void Countdown_FitsEveryWindow([Range(0, 4)] int act)
        {
            RunController rc = New(act);
            Until(rc, DealState.Placement);
            foreach (ItemInstance it in rc.bag.items)
            {
                string why;
                for (int c = 0; c < 9 && !rc.layout.IsPlaced(it.uid); c++) rc.TryPlace(it.uid, c / 3, c % 3, false, 1, out why);
            }
            string reason;
            if (!rc.RingBell(out reason)) Assert.Ignore("이 막의 첫 거래에는 금괴가 모자란다: " + reason);
            Clean(rc);
            for (int i = 0; i < 400 && rc.State == DealState.Countdown; i++)
            {
                rc.Tick(0.02f);
                if (i % 20 == 0) Clean(rc);
            }
        }
    }
}
