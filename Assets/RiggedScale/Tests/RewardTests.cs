using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>보상: 등급, 재주, 기세, 전리품, 수법 장부, 한 판의 성적.</summary>
    public class RewardTests
    {
        static RunController New(uint seed = 20261220u, Combo known = Combo.None)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), seed, null) { KnownCombos = known };
            rc.StartRun();
            rc.Tick(3f);
            Assert.AreEqual(DealState.Placement, rc.State);
            return rc;
        }

        static void Put(RunController rc, string id, int col, int row, bool rotated = false)
        {
            foreach (ItemInstance it in rc.bag.items)
            {
                if (it.data.id != id || rc.layout.IsPlaced(it.uid)) continue;
                string why;
                Assert.IsTrue(rc.TryPlace(it.uid, col, row, rotated, 1, out why), id + ": " + why);
                return;
            }
            Assert.Fail("가방에 없다: " + id);
        }

        /// <summary>R1의 기준 해. good이 아니면 납 하나를 얼음으로 바꿔 살짝 모자란다.</summary>
        static void R1(RunController rc, bool good = true)
        {
            Put(rc, PrototypeContent.Cloth, 0, 0);
            Put(rc, PrototypeContent.FakeGold, 2, 0);
            Put(rc, PrototypeContent.FakeGold, 1, 2, true);
            Put(rc, PrototypeContent.Lead, 0, 0);
            Put(rc, good ? PrototypeContent.Lead : PrototypeContent.Ice, 1, 0);
        }

        static void Judge(RunController rc)
        {
            string why;
            Assert.IsTrue(rc.RingBell(out why), why);
            for (int i = 0; i < 900 && rc.State != DealState.CollapseJudge; i++) rc.Tick(0.01f);
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
        }

        static RunController WonR1(uint seed = 20261220u, Combo known = Combo.None)
        {
            RunController rc = New(seed, known);
            R1(rc);
            Judge(rc);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            return rc;
        }

        [Test]
        public void Grade_IsKnownAtTheStamp_AndCashIsUntouchedUntilTheCommit()
        {
            RunController rc = WonR1();
            DealResult r = rc.Result;
            Assert.IsFalse(r.committed);
            Assert.AreEqual(DealGrade.Perfect, r.grade, "도장이 찍힌 순간에 이미 안다");
            Assert.AreEqual(220, r.payoutDueG);
            Assert.AreEqual(300, rc.bag.cashG);
            Assert.AreEqual(1.2f, r.swindledKg, 1e-4f, "2 kg이라고 넘긴 금괴는 0.8 kg이다");
            Assert.IsFalse(rc.CanRewind, "성사는 되감을 수 없으니 보상을 바로 보여 줘도 된다");

            rc.Tick(1.6f);
            Assert.IsTrue(r.committed);
            Assert.AreEqual(520, rc.bag.cashG, "지급은 전과 같다");
            Assert.AreEqual(1, rc.Streak);
            Assert.AreEqual(DealFeat.Clean | DealFeat.BigSwindle | DealFeat.Swift, r.feats & ~DealFeat.NewCombo);
        }

        [Test]
        public void GradeLimits_FollowTheToleranceAndTheRoom()
        {
            Assert.AreEqual(DealGrade.Perfect, Rewards.Grade(DealOutcome.Success, 0.5f, 3f, EnvKind.None));
            Assert.AreEqual(DealGrade.Great, Rewards.Grade(DealOutcome.Success, 0.51f, 3f, EnvKind.None));
            Assert.AreEqual(DealGrade.Good, Rewards.Grade(DealOutcome.Success, 1.9f, 3f, EnvKind.None));
            Assert.AreEqual(DealGrade.Pass, Rewards.Grade(DealOutcome.Success, 2.9f, 3f, EnvKind.None));
            Assert.AreEqual(DealGrade.Perfect, Rewards.Grade(DealOutcome.Success, 1.0f, 3f, EnvKind.Ship), "파도가 흔든 만큼 봐준다");
            Assert.AreEqual(DealGrade.Great, Rewards.Grade(DealOutcome.Success, 0.4f, 1.2f, EnvKind.None), "시계공의 좁은 띠");
            Assert.AreEqual(DealGrade.None, Rewards.Grade(DealOutcome.Unlevel, 0f, 3f, EnvKind.None));
        }

        [Test]
        public void Failure_GetsNothing_ButTheNearMissIsNamed()
        {
            RunController rc = New();
            R1(rc, false);
            Judge(rc);
            DealResult r = rc.Result;
            Assert.AreEqual(DealOutcome.Unlevel, r.outcome);
            Assert.AreEqual(DealGrade.None, r.grade);
            Assert.AreEqual(DealFeat.None, r.feats);
            Assert.AreEqual(r.worstDeg - rc.ToleranceDeg, r.missDeg, 1e-4f);
            Assert.AreEqual(r.missDeg <= Rewards.NearMissDeg, r.nearMiss);
            Assert.AreEqual(r.nearMiss, RewardText.NearMiss(r).Length > 0);
        }

        [Test]
        public void Rewind_LeavesNoReward_AndTheSaveIsAFeat()
        {
            RunController rc = New();
            R1(rc, false);
            Judge(rc);
            int cash = rc.bag.cashG, suspicion = rc.Suspicion;
            float used = rc.PlacementSec;
            rc.RequestRewind();
            for (int i = 0; i < 200 && rc.State != DealState.Placement; i++) rc.Tick(0.01f);
            Assert.AreEqual(DealState.Placement, rc.State);
            Assert.AreEqual(cash, rc.bag.cashG);
            Assert.AreEqual(suspicion, rc.Suspicion);
            Assert.AreEqual(0, rc.Streak);
            Assert.AreEqual(0, rc.lootOffer.Count);
            Assert.AreEqual(0, rc.Summary.deals);
            Assert.AreEqual(used, rc.PlacementSec, 0.02f, "되감아도 배치에 쓴 시간은 돌아오지 않는다");

            foreach (ItemInstance it in rc.bag.items) if (it.data.id == PrototypeContent.Ice) rc.RemoveFromPan(it.uid);
            Put(rc, PrototypeContent.Lead, 1, 0);
            Judge(rc);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.AreNotEqual(DealFeat.None, rc.Result.feats & DealFeat.RewindSave);
        }

        [Test]
        public void QuickHands_RunsOutAfterTwentySeconds()
        {
            RunController rc = New();
            R1(rc);
            Assert.Greater(rc.SwiftLeft, 0.9f);
            for (int i = 0; i < 210; i++) rc.Tick(0.1f);
            Assert.AreEqual(0f, rc.SwiftLeft);
            Judge(rc);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Assert.AreEqual(DealFeat.None, rc.Result.feats & DealFeat.Swift);
        }

        [Test]
        public void Streak_GrowsWithWins_SurvivesAForfeit_AndBreaksOnAFailure()
        {
            RunController rc = WonR1();
            rc.ConfirmResult();
            Assert.AreEqual(1, rc.Streak);
            S2.NextWithStock(rc);
            rc.Tick(3f);
            rc.Forfeit();
            rc.ConfirmResult();
            Assert.AreEqual(1, rc.Streak, "발을 뺀 것은 들킨 것이 아니다");
            S2.NextWithStock(rc);
            rc.Tick(3f);
            for (int i = 0; i < rc.Round.requiredBars; i++)         // 가짜 금괴만 쌓는다: 가벼워서 들킨다
            {
                ItemInstance bar = Give(rc, PrototypeContent.FakeGold);
                string why;
                for (int cell = 0; cell < 16 && !rc.layout.IsPlaced(bar.uid); cell++) rc.TryPlace(bar.uid, cell % 4, cell / 4, false, 1, out why);
                Assert.IsTrue(rc.layout.IsPlaced(bar.uid));
            }
            Judge(rc);
            Assert.AreNotEqual(DealOutcome.Success, rc.Result.outcome);
            rc.ConfirmResult();
            Assert.AreEqual(0, rc.Streak);
            Assert.AreEqual(1, rc.Summary.bestStreak);
            Assert.AreEqual(3, rc.Summary.deals);
            Assert.AreEqual(1, rc.Summary.wins);
        }

        [Test]
        public void Loot_ThreeCards_OnePick_AndNothingElseChanges()
        {
            RunController rc = WonR1();
            Assert.AreEqual(0, rc.lootOffer.Count, "커밋 전에는 전리품이 없다");
            rc.ConfirmResult();
            Assert.AreEqual(DealState.Maintenance, rc.State);
            Assert.AreEqual(3, rc.lootOffer.Count);
            Assert.AreEqual(LootKind.Coins, rc.lootOffer[0].kind);
            Assert.AreEqual(LootKind.Item, rc.lootOffer[1].kind);
            Assert.AreEqual(520, rc.bag.cashG, "고르기 전에는 현금이 그대로다");
            int extra = rc.lootOffer[0].amount;
            string why;
            Assert.IsTrue(rc.TryPickLoot(0, out why), why);
            Assert.AreEqual(520 + extra, rc.bag.cashG);
            Assert.AreEqual(MaintAction.Loot, rc.LastMaintAction);
            Assert.IsFalse(rc.TryPickLoot(1, out why), "하나만 고른다");
            S2.NextWithStock(rc);
            Assert.AreEqual(0, rc.lootOffer.Count);
        }

        [Test]
        public void Loot_Item_NeedsRoomInTheBag()
        {
            RunController rc = WonR1();
            rc.ConfirmResult();
            string why;
            while (rc.bag.ItemSlots + Bag.CashSlots(rc.bag.cashG, rc.rules) < rc.rules.bagSlots) rc.bag.Add(rc.FindDef(PrototypeContent.Cloth));
            Assert.IsFalse(rc.CanPickLoot(1, out why));
            Assert.IsFalse(string.IsNullOrEmpty(why));
            Assert.AreEqual(3, rc.lootOffer.Count, "못 고르면 그대로 남는다");
            rc.bag.Remove(rc.bag.items[rc.bag.items.Count - 1].uid);
            int had = rc.bag.items.Count;
            Assert.IsTrue(rc.TryPickLoot(1, out why), why);
            Assert.AreEqual(had + 1, rc.bag.items.Count);
        }

        [Test]
        public void Loot_IsSeeded_AndEveryTierComesOut()
        {
            Assert.AreEqual(Offer(5u), Offer(5u), "같은 시드면 같은 전리품");
            var tiers = new int[3];
            var kinds = new int[5];
            var texts = new HashSet<string>();
            for (uint seed = 1; seed <= 60; seed++)
            {
                RunController rc = WonR1(seed);
                rc.ConfirmResult();
                foreach (LootOption o in rc.lootOffer)
                {
                    tiers[o.tier]++;
                    kinds[(int)o.kind]++;
                    Assert.Greater(o.amount, 0);
                    if (o.kind == LootKind.Item) Assert.IsNotNull(rc.FindDef(o.itemId));
                    Assert.IsFalse(string.IsNullOrEmpty(RewardText.LootTitle(o, o.itemId)) || string.IsNullOrEmpty(RewardText.LootNote(o)));
                }
                texts.Add(Offer(seed));
            }
            Console.WriteLine("[전리품] 등급 " + string.Join("/", tiers) + ", 종류 " + string.Join("/", kinds) + ", 서로 다른 제안 " + texts.Count);
            Assert.Greater(texts.Count, 30);
            for (int t = 0; t < 3; t++) Assert.Greater(tiers[t], 0, RewardText.Tier(t));
            Assert.Greater(kinds[(int)LootKind.Rewind] + kinds[(int)LootKind.Mend] + kinds[(int)LootKind.Ease], 0);
        }

        static string Offer(uint seed)
        {
            RunController rc = WonR1(seed);
            rc.ConfirmResult();
            string t = "";
            foreach (LootOption o in rc.lootOffer) t += o.kind + ":" + o.itemId + ":" + o.amount + ":" + o.tier + " ";
            return t;
        }

        [Test]
        public void Loot_ExtraRewind_LastsOneDeal()
        {
            for (uint seed = 1; seed <= 200; seed++)
            {
                RunController rc = WonR1(seed);
                rc.ConfirmResult();
                int at = rc.lootOffer.FindIndex(o => o.kind == LootKind.Rewind);
                if (at < 0) continue;
                string why;
                Assert.IsTrue(rc.TryPickLoot(at, out why), why);
                S2.NextWithStock(rc);
                Assert.AreEqual(2, rc.RewindLeft);
                Assert.AreEqual(2, rc.RewindsThisDeal);
                rc.Tick(3f);
                rc.Forfeit();
                rc.ConfirmResult();
                S2.NextWithStock(rc);
                Assert.AreEqual(1, rc.RewindLeft, "다음 거래에만 준다");
                return;
            }
            Assert.Fail("200판 동안 되감기 전리품이 한 번도 나오지 않았다");
        }

        [Test]
        public void LootOdds_RiseWithGradeFeatsAndStreak()
        {
            Assert.AreEqual(0, Rewards.LootScore(DealGrade.None, DealFeat.Clean, 5));
            Assert.AreEqual(0, Rewards.LootScore(DealGrade.Pass, DealFeat.None, 1));
            Assert.AreEqual(3, Rewards.LootScore(DealGrade.Perfect, DealFeat.None, 1));
            Assert.AreEqual(3, Rewards.LootScore(DealGrade.Good, DealFeat.Clean, 2));
            Assert.AreEqual(Rewards.MaxLootScore, Rewards.LootScore(DealGrade.Perfect, DealFeat.Clean | DealFeat.Swift | DealFeat.BigSwindle | DealFeat.NewCombo, 9));
            int lastJackpot = 0, lastRare = 0;
            for (int s = 0; s <= Rewards.MaxLootScore; s++)
            {
                int jackpot, rare;
                Rewards.LootOdds(s, out jackpot, out rare);
                Assert.Greater(jackpot, lastJackpot);
                Assert.Greater(rare, lastRare);
                Assert.LessOrEqual(jackpot + rare, 102, "일반이 거의 안 나올 수는 있어도 확률은 넘치지 않는다");
                lastJackpot = jackpot;
                lastRare = rare;
            }
            Assert.LessOrEqual(lastJackpot, 30, "가장 잘해도 대박은 셋에 하나를 넘지 않는다");
        }

        [Test]
        public void LockOn_RisesWithEveryPieceOfTheReferenceSolution()
        {
            RunController rc = New();
            var levels = new List<int>();
            var fills = new List<float>();
            Action note = () =>
            {
                levels.Add(LockOn.Level(rc.PreviewNow, rc.ToleranceDeg, rc.VisibleBars, rc.Round.requiredBars));
                fills.Add(LockOn.Fill(rc.PreviewNow));
            };
            note();
            Put(rc, PrototypeContent.FakeGold, 2, 0); note();
            Put(rc, PrototypeContent.FakeGold, 1, 2, true); note();
            Put(rc, PrototypeContent.Cloth, 0, 0); note();
            Put(rc, PrototypeContent.Lead, 0, 0); note();
            Put(rc, PrototypeContent.Lead, 1, 0); note();
            Console.WriteLine("[맞춤] " + string.Join(" ", levels) + " / " + string.Join(" ", fills.ConvertAll(f => f.ToString("0.00"))));
            for (int i = 1; i < fills.Count; i++) Assert.GreaterOrEqual(fills[i], fills[i - 1], "소품을 놓을 때마다 오른다");
            Assert.AreEqual(0, levels[0]);
            Assert.AreEqual(LockOn.DeadCenter, levels[levels.Count - 1]);
        }

        [Test]
        public void StampTicks_FourInTheLastHalfSecond()
        {
            var at = new List<int>();
            for (int s = 0; s < 300; s++) if (StampTicks.IsTickStep(s, 300, 250)) at.Add(s);
            Assert.AreEqual(new[] { 260, 270, 280, 290 }, at.ToArray());
            Assert.AreEqual(1, StampTicks.Index(260, 250));
        }

        [Test]
        public void CashShown_CountsUpWithTheCoins_BeforeAndAfterTheCommit()
        {
            RunController rc = WonR1();
            DealResult r = rc.Result;
            Assert.AreEqual(300, RewardShow.CashShown(rc.bag.cashG, r, 0f));
            Assert.AreEqual(410, RewardShow.CashShown(rc.bag.cashG, r, 0.5f));
            rc.Tick(1.6f);
            Assert.AreEqual(410, RewardShow.CashShown(rc.bag.cashG, r, 0.5f), "커밋해도 숫자가 튀지 않는다");
            Assert.AreEqual(520, RewardShow.CashShown(rc.bag.cashG, r, 1f));
            Assert.AreEqual(0f, RewardShow.Pop(0f));
            Assert.AreEqual(1f, RewardShow.Pop(0.3f));
        }

        /// <summary>외상을 떼인 거래에서도 돈은 0부터 남는 만큼까지만 곧게 오른다. 커밋 순간에 음수로 튀던 것을 검토에서 찾았다.</summary>
        [Test]
        public void CashShown_NeverJumpsOrGoesNegative_WhenTheTabIsTakenFromThePayout()
        {
            foreach (int tab in new[] { 60, 220, 500 })
            {
                var r = new DealResult { outcome = DealOutcome.Success, payoutDueG = 220 };
                int kept = 220 - Math.Min(tab, 220);
                Assert.AreEqual(0, RewardShow.CashShown(0, r, 0f, tab));
                int half = RewardShow.CashShown(0, r, 0.5f, tab);
                Assert.AreEqual(kept / 2, half);
                r.committed = true;
                r.payoutG = 220;
                r.tabPaidG = 220 - kept;
                Assert.AreEqual(half, RewardShow.CashShown(kept, r, 0.5f, tab - r.tabPaidG), "커밋해도 숫자가 튀지 않는다");
                Assert.AreEqual(kept, RewardShow.CashShown(kept, r, 1f, tab - r.tabPaidG));
            }
        }

        // ───── 수법 ─────

        static ItemInstance Give(RunController rc, string id) { return rc.bag.Add(rc.FindDef(id)); }

        static Combo Found(Action<RunController> build)
        {
            RunController rc = New();
            rc.bag.items.Clear();
            build(rc);
            return Combos.Find(rc.layout, rc.bag);
        }

        static void At(RunController rc, ItemInstance it, int col, int row, bool rotated = false)
        {
            string why;
            Assert.IsTrue(rc.TryPlace(it.uid, col, row, rotated, 1, out why), it.data.id + ": " + why);
        }

        [Test]
        public void Combos_AreFoundFromTheLayout()
        {
            Assert.AreEqual(Combo.None, Found(rc => At(rc, Give(rc, PrototypeContent.FakeGold), 0, 0)));
            Assert.AreEqual(Combo.LeadCore, Found(rc =>
            {
                ItemInstance bar = Give(rc, PrototypeContent.FakeGold), lead = Give(rc, PrototypeContent.Lead);
                Assert.IsTrue(bar.TryInsertCore(lead));
                rc.bag.Remove(lead.uid);
                At(rc, bar, 0, 0);
            }));
            Assert.AreEqual(Combo.HeatOnIce, Found(rc => { At(rc, Give(rc, PrototypeContent.Ice), 0, 0); At(rc, Give(rc, Stage2Items.HotIron), 1, 0); }));
            Assert.AreEqual(Combo.None, Found(rc => { At(rc, Give(rc, PrototypeContent.Ice), 0, 0); At(rc, Give(rc, Stage2Items.HotIron), 1, 1); }), "모서리만 닿으면 아니다");
            Assert.AreEqual(Combo.DoubleDeck, Found(rc =>
            {
                At(rc, Give(rc, PrototypeContent.FakeGold), 0, 0);
                At(rc, Give(rc, PrototypeContent.FakeGold), 0, 0);
            }));
            Assert.AreEqual(Combo.PressedBase | Combo.ForgedMetal, Found(rc =>
            {
                At(rc, Give(rc, Stage2Items.FalseBase), 0, 0);          // 두 칸: 아래 칸 옆의 동전 묶음도 맞닿는다
                At(rc, Give(rc, PrototypeContent.CoinRoll), 1, 1);
            }));
        }

        [Test]
        public void ClothFull_NeedsEveryCellUnderTheCloth()
        {
            Assert.AreEqual(Combo.None, Found(rc =>
            {
                At(rc, Give(rc, PrototypeContent.Cloth), 0, 0);
                At(rc, Give(rc, PrototypeContent.FakeGold), 0, 0);
            }));
            Assert.AreEqual(Combo.ClothFull, Found(rc =>
            {
                At(rc, Give(rc, PrototypeContent.Cloth), 0, 0);
                At(rc, Give(rc, PrototypeContent.FakeGold), 0, 0);
                At(rc, Give(rc, PrototypeContent.FakeGold), 1, 0);
            }));
        }

        [Test]
        public void NewCombo_IsAFeatOnce_AndTheBookIsSaved()
        {
            // R1의 천 밑은 납 둘뿐이라 새 수법이 없다. 얼음과 납으로 넷을 채우면 '천 밑 만석'이다
            RunController rc = New();
            Combo before = rc.KnownCombos;
            R1(rc);
            Judge(rc);
            Assert.AreEqual(rc.Result.combos & ~before, rc.Result.newCombos);
            Assert.AreEqual(rc.Result.newCombos != Combo.None, (rc.Result.feats & DealFeat.NewCombo) != DealFeat.None);

            var meta = new MetaProgress();
            rc.KnownCombos = Combo.DoubleDeck | Combo.GhostWeight;
            Assert.IsTrue(meta.Note(rc));
            Assert.IsFalse(meta.Note(rc), "바뀐 것이 없으면 다시 저장하지 않는다");
            MetaProgress back = MetaProgress.FromText(meta.ToText());
            Assert.AreEqual((int)(Combo.DoubleDeck | Combo.GhostWeight), back.combos);
            Assert.AreEqual(0, MetaProgress.FromText("1,0,0,2").combos, "전에 저장한 기록도 읽는다");
            Assert.AreEqual(2, MetaProgress.FromText("1,0,0,2").clears);
        }

        [Test]
        public void EveryName_IsFilledIn()
        {
            for (int i = 0; i < Combos.Count; i++)
            {
                Assert.IsFalse(string.IsNullOrEmpty(Combos.Name(Combos.At(i))));
                Assert.IsFalse(string.IsNullOrEmpty(Combos.Hint(Combos.At(i))));
            }
            for (int bit = 0; bit < 8; bit++) Assert.IsFalse(string.IsNullOrEmpty(RewardText.Feat((DealFeat)(1 << bit))));
            for (int g = 1; g <= 4; g++) Assert.IsFalse(string.IsNullOrEmpty(RewardText.Grade((DealGrade)g)));
        }

        // ───── 다음 거래와 성적 ─────

        [Test]
        public void NextRound_LooksAcrossTheActs()
        {
            RunController rc = New();
            Assert.AreEqual(rc.acts[0].rounds[1].requiredBars, rc.NextRound.requiredBars);
            Assert.AreSame(rc.acts[0], rc.NextBoss);
            rc.DebugJumpToAct(4);
            Assert.AreEqual(rc.acts[4].rounds[1].requiredBars, rc.NextRound.requiredBars);
            for (int deal = 0; deal < 3; deal++)
            {
                rc.Tick(3f);
                rc.Forfeit();
                rc.DebugSetSuspicion(0);
                rc.ConfirmResult();
                S2.NextWithStock(rc);
            }
            Assert.IsTrue(rc.IsLastRoundOfAct && rc.IsLastAct);
            Assert.IsFalse(rc.HasNextDeal, "마지막 거래 뒤에는 없다");
            Assert.IsNull(rc.NextBoss);
            Assert.AreEqual(0, rc.NextRound.requiredBars);
        }

        [Test]
        public void Summary_CountsTheRun_AndNamesTheRank()
        {
            RunController rc = WonR1();
            rc.ConfirmResult();
            RunSummary s = rc.Summary;
            Assert.AreEqual(1, s.grades[(int)DealGrade.Perfect]);
            Assert.AreEqual(220, s.totalPayoutG);
            Assert.AreEqual(220, s.bestPayoutG);
            Assert.AreEqual(Rewards.Points(DealGrade.Perfect, rc.Result.feats), s.points);
            Assert.AreEqual("견습 사기꾼", new RunSummary().Rank(false));
            Assert.AreEqual("저울의 주인", new RunSummary().Rank(true));
            rc.StartRun();
            Assert.AreEqual(0, s.wins, "새 판에서는 처음부터 센다");
        }

        [Test]
        public void ShortIntro_OnlyAfterTheFirstDealOfAnAct()
        {
            RunRules rules = PrototypeContent.Rules();
            rules.dealIntroNextSec = 1.4f;
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), rules, 1u, null);
            rc.StartRun();
            Assert.AreEqual(2.5f, rc.DealIntroSec);
            rc.Tick(3f);
            rc.Forfeit();
            rc.ConfirmResult();
            S2.NextWithStock(rc);
            Assert.AreEqual(1.4f, rc.DealIntroSec);
            rc.Tick(1.41f);
            Assert.AreEqual(DealState.Placement, rc.State);
        }
    }
}
