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
            // 시작 가방의 금괴만으로는 2~5막의 종을 못 친다. 각 막의 첫 거래를 끝까지 돌릴 수 있는 배치를 쓴다.
            DealSolution solution = SolutionSearch.FindBest(rc.catalog, rc.boss, act + 1, rc.RoundIndex, rc.rules, rc.Mods.sealedTags);
            Assert.IsNotNull(solution);
            rc.bag.items.Clear();
            string reason;
            foreach (SolutionPiece p in solution.pieces)
            {
                ItemInstance it = rc.bag.Add(rc.FindDef(p.itemId));
                if (p.coreId != null)
                {
                    ItemInstance core = rc.bag.Add(rc.FindDef(p.coreId));
                    Assert.IsTrue(it.TryInsertCore(core));
                    rc.bag.Remove(core.uid);
                }
                Assert.IsTrue(rc.TryPlace(it.uid, p.col, p.row, p.rotated, 1, out reason), reason);
            }
            Assert.IsTrue(rc.RingBell(out reason), reason);
            Clean(rc);
            if (act == 0)
            {
                for (int i = 0; i < 250 && rc.Phase == CountdownPhase.Inspection; ++i) rc.Tick(0.02f);
                Assert.AreEqual(CountdownPhase.Running, rc.Phase);
                const string sound = "저울이 삐걱인다";
                foreach (int[] size in HudLint.Sizes)
                {
                    var errors = HudLint.Look(rc, size, (v, _) => {
                        v.heard = sound; v.heardAt = v.clock; v.muted = true; v.reduceMotion = true;
                    }, 1f, out Hud hud, out HudView view);
                    Assert.IsEmpty(errors, string.Join("\n", errors));
                    Assert.IsTrue(hud.g.draws.Exists(d => d.text == sound));
                    view.muted = false;
                    hud.Build(view, 0.01f);
                    Assert.IsFalse(hud.g.draws.Exists(d => d.text == sound));
                    view.captions = true;
                    hud.Build(view, 0.01f);
                    Assert.IsTrue(hud.g.draws.Exists(d => d.text == sound));
                    view.clock += 1f;
                    hud.Build(view, 0.01f);
                    Assert.IsFalse(hud.g.draws.Exists(d => d.text == sound));
                }
            }
            for (int i = 0; i < 400 && rc.State == DealState.Countdown; i++)
            {
                rc.Tick(0.02f);
                if (i % 20 == 0) Clean(rc);
            }
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
        }
    }
}
