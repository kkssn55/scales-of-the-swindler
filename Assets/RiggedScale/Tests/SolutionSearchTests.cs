using System;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>기준 해 탐색 도구 (2단계 묶음 3): 20거래를 실제로 풀 수 있는지 확인한다.</summary>
    public class SolutionSearchTests
    {
        static readonly ItemDef[] Catalog = Stage2Items.All();
        static readonly RunRules Rules = PrototypeContent.Rules();

        static DealSolution Solve(int act, int round, ItemTag seal = ItemTag.None)
        {
            return SolutionSearch.FindBest(Catalog, Stage2Content.Campaign()[act], act + 1, round, Rules, seal);
        }

        [Test]
        public void EveryDeal_HasAReferenceSolution()
        {
            BossDef[] acts = Stage2Content.Campaign();
            int deal = 0, withContraband = 0;
            for (int a = 0; a < acts.Length; a++)
            {
                for (int r = 0; r < acts[a].rounds.Length; r++)
                {
                    deal++;
                    DealSolution s = Solve(a, r);
                    Assert.IsNotNull(s, "R" + deal + ": 탐색 범위에 해가 없다");
                    Assert.LessOrEqual(s.WorstAbsDeg, acts[a].toleranceDeg + 0.01f, "R" + deal);
                    Assert.Less(s.maxSwingDeg, acts[a].collapseDeg, "R" + deal);
                    Assert.LessOrEqual(s.bagSlots, Rules.bagSlots, "R" + deal);
                    Assert.LessOrEqual(s.bagKg, Rules.bagMaxKg, "R" + deal);
                    int bars = 0;
                    foreach (SolutionPiece p in s.pieces) if (p.itemId == PrototypeContent.FakeGold) bars++;
                    Assert.AreEqual(acts[a].rounds[r].requiredBars, bars, "R" + deal + ": 금괴 수");
                    // 환경 × 카운터(꺼짐, 켜짐) × 폭주(없음, 전부)
                    int env = acts[a].env == EnvKind.Basement ? 4 : (acts[a].env == EnvKind.Ship ? 8 : 1);
                    Assert.AreEqual(env * 2 * 2, s.cases, "R" + deal + ": 돌려 본 경우의 수");
                    if (s.contraband > 0) withContraband++;
                    if (deal < 20) Assert.AreEqual(0, s.contraband, "R" + deal + ": 밀수품 없이 풀린다");
                    Console.WriteLine("R" + deal + ": " + s.Describe(Catalog) + " | " + s.windowMinDeg.ToString("F2") + "~"
                        + s.windowMaxDeg.ToString("F2") + " | " + s.costG + "G " + s.bagKg.ToString("F2") + "kg " + s.bagSlots + "칸");
                }
            }
            Assert.AreEqual(20, deal);
            Assert.AreEqual(1, withContraband, "지금 수치에서는 R20만 초중량 납탄이 있어야 이 범위에서 풀린다");
        }

        [Test]
        public void R20_NeedsLeadShot_InTheStaticRange()
        {
            var opt = new SolutionSearchOptions { actNumber = 5 };
            Assert.IsNull(SolutionSearch.Find(Catalog, Stage2Content.Devil(), 3, Rules, opt), "밀수품 없이는 없다");
            opt.allowContraband = true;
            DealSolution s = SolutionSearch.Find(Catalog, Stage2Content.Devil(), 3, Rules, opt);
            Assert.IsNotNull(s);
            Assert.AreEqual(1, s.contraband);
        }

        [Test]
        public void Contraband_IsNotUsedBeforeItsAct()
        {
            // 초중량 납탄은 액트 4부터다. 액트 3이라고 알려 주면 허용해도 쓰지 않는다
            var opt = new SolutionSearchOptions { actNumber = 3, allowContraband = true };
            Assert.IsNull(SolutionSearch.Find(Catalog, Stage2Content.Devil(), 3, Rules, opt));
        }

        [Test]
        public void SealedHollow_LeavesNoStaticSolution_InAct5()
        {
            // 악마가 [속 파내기]를 봉인하면 납 심 금괴와 속 빈 추를 못 쓴다. 빈 금괴와 밑걸이 추만으로는 어느 거래도 못 맞춘다
            for (int r = 0; r < 4; r++) Assert.IsNull(Solve(4, r, ItemTag.Hollow), "R" + (17 + r));
            // 다른 태그가 봉인되면 그대로 풀린다
            Assert.IsNotNull(Solve(4, 0, ItemTag.Conceal | ItemTag.IceHeat));
        }

        [Test]
        public void Describe_NamesCellsAndLayers()
        {
            DealSolution s = Solve(0, 0);
            string text = s.Describe(Catalog);
            StringAssert.Contains("가짜 금괴 틀(납)", text);
            StringAssert.Contains("1층", text);
        }

        /// <summary>찾은 해를 실제 런(RunController)에 그대로 놓으면 성사된다. 각 액트의 첫 거래로 확인한다.</summary>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void Solution_SucceedsInTheRealRun(int act)
        {
            DealSolution s = Solve(act, 0);
            Assert.IsNotNull(s);
            for (uint seed = 1; seed <= 4; seed++)
            {
                RunController rc = S2.FullCampaign(seed);
                rc.bag.items.Clear();
                var placed = new ItemInstance[s.pieces.Count];
                for (int i = 0; i < placed.Length; i++)
                {
                    SolutionPiece p = s.pieces[i];
                    placed[i] = S2.Give(rc, p.itemId);
                    if (p.coreId == null) continue;
                    ItemInstance core = S2.Give(rc, p.coreId);
                    Assert.IsTrue(placed[i].TryInsertCore(core));
                    rc.bag.Remove(core.uid);
                }
                rc.DebugJumpToAct(act);
                S2.ToPlacement(rc);
                for (int i = 0; i < placed.Length; i++)
                {
                    string reason;
                    SolutionPiece p = s.pieces[i];
                    Assert.IsTrue(rc.TryPlace(placed[i].uid, p.col, p.row, p.rotated, 1, out reason), reason);
                }
                DealResult result = S2.RingAndResolve(rc);
                Assert.AreEqual(DealOutcome.Success, result.outcome, "액트 " + (act + 1) + " 시드 " + seed);
                Assert.AreEqual(0, result.exposedCount, "노출 없음");
            }
        }
    }
}
