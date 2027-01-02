using System;
using System.Collections.Generic;
using NUnit.Framework;
using RiggedScale.Tests;

namespace RiggedScale.Core.Tests
{
    /// <summary>규칙의 모서리: 전리품이 헛것이 되는 자리, 막이 바뀌는 자리, 봉인된 금괴, 그리고 아무렇게나 누르는 손님.</summary>
    public class RuleEdgeTests
    {
        static RunController New(uint seed = 20261220u, bool win = false)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), seed, null);
            rc.StartRun();
            rc.Tick(3f);
            Assert.AreEqual(DealState.Placement, rc.State);
            if (!win) return rc;
            R1(rc, true);
            Judge(rc);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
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
        static void R1(RunController rc, bool good)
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

        static ItemInstance Give(RunController rc, string id) { return rc.bag.Add(rc.FindDef(id)); }

        static ItemInstance FilledBar(RunController rc, int coreDurability = 3)
        {
            ItemInstance bar = Give(rc, PrototypeContent.FakeGold), core = Give(rc, PrototypeContent.Lead);
            core.durability = coreDurability;
            Assert.IsTrue(bar.TryInsertCore(core));
            rc.bag.Remove(core.uid);
            return bar;
        }

        static void Offer(RunController rc, LootKind kind, int amount)
        {
            rc.lootOffer.Clear();
            rc.lootOffer.Add(new LootOption { kind = kind, amount = amount });
        }

        /// <summary>act(0부터)의 마지막 거래를 포기하고 정산을 지나 다음 막 앞의 정비로 간다.</summary>
        static RunController BeforeAct(int act)
        {
            RunController rc = New();
            rc.DebugJumpToAct(act - 1);
            for (int guard = 0; guard < 40 && rc.State != DealState.ActSettlement; guard++)
            {
                rc.Tick(3f);
                rc.Forfeit();
                rc.ConfirmResult();
                if (rc.State == DealState.Maintenance) S2.NextWithStock(rc);
                rc.DebugSetSuspicion(0);
            }
            Assert.AreEqual(DealState.ActSettlement, rc.State);
            Assert.IsTrue(rc.ContinueAfterSettlement());
            return rc;
        }

        // ───── 전리품 ─────

        [Test]
        public void Loot_ExtraRewind_ReallyRewindsTwice()
        {
            RunController rc = New(win: true);
            rc.ConfirmResult();
            Offer(rc, LootKind.Rewind, 1);
            string why;
            Assert.IsTrue(rc.TryPickLoot(0, out why), why);
            rc.bag.items.Clear();                                   // 둘째 거래를 틀림없이 실패할 가방: 금괴만
            for (int i = 0; i < rc.NextRound.requiredBars; i++) Give(rc, PrototypeContent.FakeGold);
            S2.NextWithStock(rc);
            rc.Tick(3f);
            Assert.AreEqual(2, rc.RewindLeft);
            for (int k = 0; k < rc.Round.requiredBars; k++) Put(rc, PrototypeContent.FakeGold, k, 0);
            for (int left = 1; left >= 0; left--)
            {
                Judge(rc);
                Assert.IsTrue(rc.CanRewind, "남은 되감기 " + rc.RewindLeft);
                rc.RequestRewind();
                for (int i = 0; i < 200 && rc.State != DealState.Placement; i++) rc.Tick(0.01f);
                Assert.AreEqual(DealState.Placement, rc.State);
                Assert.AreEqual(left, rc.RewindLeft);
            }
            Judge(rc);
            Assert.IsFalse(rc.CanRewind);
        }

        [Test]
        public void Loot_Mend_HealsTheWornCore_AndNeverPassesTheMaximum()
        {
            RunController rc = New(win: true);
            rc.ConfirmResult();
            rc.bag.items.Clear();
            ItemInstance bar = FilledBar(rc, 1), lead = Give(rc, PrototypeContent.Lead);
            lead.durability = 1;
            Offer(rc, LootKind.Mend, 1);
            string why;
            Assert.IsTrue(rc.TryPickLoot(0, out why), why);
            Assert.AreEqual(3, bar.durability, "성한 틀은 그대로다");
            Assert.AreEqual(2, bar.core.durability);
            Assert.AreEqual(2, bar.Durability);
            Assert.AreEqual(2, lead.durability);
        }

        [Test]
        public void Loot_ThatTheSearchOrTheSettlementMadeUseless_IsReplaced()
        {
            RunController rc = New(win: true);
            rc.DebugSetSuspicion(15);
            rc.DebugNoticeSearch(5, false);
            rc.ConfirmResult();
            Assert.AreEqual(MaintenancePhase.Tidy, rc.MaintPhase);
            Offer(rc, LootKind.Ease, 12);
            for (int i = rc.bag.items.Count - 1; i >= 0; i--) if (rc.SearchScoreOf(rc.bag.items[i]) > 0) rc.TryDiscard(rc.bag.items[i].uid);
            rc.ConfirmSearch();
            Assert.IsTrue(rc.LastSearch.passed);
            Assert.AreEqual(0, rc.Suspicion);
            rc.ConfirmSearch();
            Assert.IsTrue(rc.LootOpen);
            foreach (LootOption o in rc.lootOffer)
                Assert.IsFalse(o.kind == LootKind.Ease, "의심이 0인데 의심을 덜어 준다는 전리품");

            rc.DebugNoticeSearch(5, false);
            rc = New(win: true);
            rc.DebugSetSuspicion(28);
            rc.DebugNoticeSearch(5, false);
            rc.ConfirmResult();
            Offer(rc, LootKind.Ease, 12);
            rc.ConfirmSearch();
            rc.ConfirmSearch();
            Assert.LessOrEqual(rc.lootOffer[0].amount, rc.Suspicion, "카드에 적힌 만큼 덜어 준다");
        }

        [Test]
        public void Loot_LeftOnTheTable_PaysTheCoins_WhenTheTimeRunsOut()
        {
            RunController rc = New(win: true);
            rc.ConfirmResult();
            int coins = rc.lootOffer[0].amount;
            for (int i = 0; i < 700; i++) rc.Tick(0.1f);
            Assert.AreEqual(DealState.Maintenance, rc.State);
            Assert.IsTrue(rc.WaitingForStock);
            Assert.AreEqual(520 + coins, rc.bag.cashG);
            Assert.AreEqual(0, rc.lootOffer.Count);
            HudCommands.Restock(new HudView { rc = rc }, S2.FakeGold);
            Assert.IsTrue(rc.NextDeal());
            Assert.AreEqual(DealState.DealIntro, rc.State);
        }

        [Test]
        public void Replay_HasTheThrownItem()
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), 7u, null);
            rc.SetJob(JobKind.GraveRobber);
            rc.StartRun();
            rc.Tick(3f);
            ItemInstance stone = null;
            foreach (ItemInstance it in rc.bag.items) if (it.data.id == PrototypeContent.Ice) stone = it;
            Put(rc, PrototypeContent.FakeGold, 2, 0);
            Put(rc, PrototypeContent.FakeGold, 1, 2, true);
            Put(rc, PrototypeContent.Lead, 0, 0);
            Put(rc, PrototypeContent.Lead, 1, 0);
            string why;
            Assert.IsTrue(rc.TryPlanThrow(stone.uid, 0, 0, 0.5f, out why), why);
            Judge(rc);
            rc.ConfirmResult();
            ReplayClip c = rc.LastReplay;
            Assert.IsTrue(c.ready);
            ReplayItem item = c.items.Find(i => i.uid == stone.uid);
            Assert.AreEqual(stone.data, item.def);
            int point = -1;
            for (int p = 0; p < c.pointCount; p++) if (c.pointDrawn[p] && c.pointUid[p] == stone.uid) point = p;
            Assert.GreaterOrEqual(point, 0);
            Assert.AreNotEqual(0, c.FrameAt(10, point).flags & ItemFrame.Hidden, "아직 던지지 않았다");
            Assert.AreEqual(0, c.FrameAt(60, point).flags & ItemFrame.Hidden);
            Assert.Less(c.FrameAt(60, point).localPos.x, 0f, "보스 접시에 있다");
            Assert.IsFalse(ReplayCut.Placed(c, item, ReplayCut.PlacementEnd - 0.01f), "배치하는 동안에는 저울에 없다");
            Assert.IsTrue(item.thrown, "보스 접시에 매달아 그린다. 내 접시에 매달면 저울이 기운 만큼 떠 있다");
            Assert.IsFalse(item.collapses, "실제 판정에서도 보스 접시의 것은 튀어 나가지 않는다");
        }

        /// <summary>
        /// 도굴꾼이 R1에서 (0, 0)에 throwT초에 던지는 거래를 배치까지 마친다. balanced면 스크린샷이 찍는 거래와 같은 배치라 3초를 버티고,
        /// 아니면 던지기 전에 무너진다.
        /// </summary>
        static RunController ThrowDeal(float throwT, bool balanced, out ItemInstance thrown)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), 7u, null);
            rc.SetJob(JobKind.GraveRobber);
            rc.StartRun();
            rc.Tick(3f);
            string why;
            for (int i = 0; balanced && i < 2; i++)
            {
                ItemInstance bar = rc.bag.Add(rc.FindDef(PrototypeContent.FakeGold)), core = rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
                Assert.IsTrue(bar.TryInsertCore(core));
                rc.bag.Remove(core.uid);
                Assert.IsTrue(rc.TryPlace(bar.uid, 1, 0, false, 1, out why), why);
            }
            if (balanced) Put(rc, PrototypeContent.Lead, 0, 2);
            else
            {
                Put(rc, PrototypeContent.FakeGold, 2, 0);
                Put(rc, PrototypeContent.FakeGold, 1, 2, true);
            }
            thrown = rc.bag.Add(rc.FindDef(balanced ? PrototypeContent.Magnet : PrototypeContent.Lead));
            Assert.IsTrue(rc.TryPlanThrow(thrown.uid, 0, 0, throwT, out why), why);
            return rc;
        }

        static float Apart(Vec3f a, Vec3f b)
        {
            return (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y) + (a.z - b.z) * (a.z - b.z));
        }

        [TestCase(0f), TestCase(0.5f), TestCase(2.5f)]
        public void ThrownItem_FliesToTheBossPan_AndNeverJumps(float throwT)
        {
            ItemInstance thrown;
            RunController rc = ThrowDeal(throwT, true, out thrown);
            float turn;
            Assert.AreEqual(0f, Apart(ThrowView.Hand, ThrowView.Position(rc, thrown.data, out turn)), 1e-5f, "종을 치기 전에는 들고 있다");
            string why;
            Assert.IsTrue(rc.RingBell(out why), why);
            Vec3f last = ThrowView.Hand;
            bool midway = false, landed = false;
            const float frame = 1f / 60f;
            // 던진 거리를 0.25초에 간다: 한 프레임에 갈 수 있는 거리의 두 배를 넘으면 순간이동이다
            float limit = 2f * frame / ThrowView.ArcSec * Apart(ThrowView.Hand, new Vec3f(-ScaleGeometry.ArmOfColumn(0), -ScaleGeometry.PanDrop, 0f));
            for (int i = 0; i < 600 && rc.State == DealState.Countdown; i++)
            {
                rc.Tick(frame);
                if (rc.State != DealState.Countdown) break;
                Vec3f at = ThrowView.Position(rc, thrown.data, out turn);
                Assert.Less(Apart(last, at), limit, "프레임 " + i + ": " + last.x + " → " + at.x);
                midway |= Math.Abs(turn) > 90f && Math.Abs(turn) < 270f;
                if (ThrowView.Landed(rc) != landed)
                {
                    landed = true;
                    Assert.AreEqual(CountdownPhase.Running, rc.Phase);
                    Assert.AreEqual(throwT, rc.StepIndex * ScaleGeometry.Dt, 0.021f, "예약한 시각에 닿는다");
                    Assert.AreEqual(-ScaleGeometry.ArmOfColumn(0), at.x, 1e-4f);
                    Assert.AreEqual(0f, turn);
                }
                last = at;
            }
            Assert.IsTrue(midway, "날아가는 모습이 보인다");
            Assert.IsTrue(landed);
        }

        [TestCase(0f), TestCase(1f)]
        public void Replay_ShowsTheThrow_FromTheAirToThePan(float throwT)
        {
            ItemInstance thrown;
            RunController rc = ThrowDeal(throwT, true, out thrown);
            Judge(rc);
            rc.ConfirmResult();
            ReplayClip c = rc.LastReplay;
            Assert.AreEqual(300, c.steps, "끝까지 간 거래다");
            ReplayItem item = c.items.Find(i => i.uid == thrown.uid);
            Assert.AreEqual(throwT, item.throwT);
            float lands = ReplayCut.PlacementEnd + throwT, turn;
            Vec3f pos;
            Assert.IsFalse(ReplayCut.Thrown(c, item, lands - ThrowView.ReplayArcSec - 0.05f, out pos, out turn), "던지기 전에는 없다");
            Assert.IsTrue(ReplayCut.Thrown(c, item, lands - ThrowView.ReplayArcSec * 0.5f, out pos, out turn), "날아가는 동안 보인다");
            Assert.Greater(pos.x, -ScaleGeometry.ArmOfColumn(0) + 0.05f, "아직 가는 중이다");
            Assert.AreNotEqual(0f, turn, "돌면서 난다");
            Assert.Less(ThrowView.Lean(turn), -50f, "윗면이 보는 사람을 향해, 옆날이 아니라 제 모양으로 보인다");
            foreach (float t in new[] { lands + 0.05f, ReplayCut.CountdownEnd - 0.1f, ReplayCut.StampEnd + 0.5f, ReplayCut.CollapseEnd - 0.1f })
            {
                Assert.IsTrue(ReplayCut.Thrown(c, item, t, out pos, out turn), t + "초");
                Assert.AreEqual(-ScaleGeometry.ArmOfColumn(0), pos.x, 1e-4f, t + "초: 보스 접시의 칸");
                Assert.AreEqual(0f, turn);
                Assert.AreEqual(0f, ThrowView.Lean(turn), 1e-4f, "접시에는 바로 놓인다");
            }
        }

        [Test]
        public void Replay_OfACollapseBeforeTheThrow_HasNoFlyingItem()
        {
            ItemInstance thrown;
            RunController rc = ThrowDeal(2.5f, false, out thrown);
            Judge(rc);
            rc.ConfirmResult();
            ReplayClip c = rc.LastReplay;
            Assert.Less(c.steps, 210, "던지기 전에 무너진 거래다");
            ReplayItem item = c.items.Find(i => i.uid == thrown.uid);
            Vec3f pos;
            float turn;
            for (float t = 0f; t < ReplayCut.TotalSec; t += 0.1f) Assert.IsFalse(ReplayCut.Thrown(c, item, t, out pos, out turn), t + "초");
        }

        // ───── 막이 끝날 때 낼 돈 ─────

        [Test]
        public void Due_InTheMaintenanceBeforeTheLastBoss_IsTheWholeDebt()
        {
            RunController rc = BeforeAct(4);
            Assert.AreEqual(DealState.Maintenance, rc.State);
            Assert.AreEqual(rc.acts[3], rc.boss);
            int due = rc.DueG, left = rc.DealsLeftInAct;
            S2.NextWithStock(rc);
            Assert.IsTrue(rc.boss.fullRepay);
            Assert.AreEqual(rc.DebtG + Money.CeilPercent(rc.DebtG, rc.rules.compoundPercent), rc.DueG);
            Assert.AreEqual(rc.DueG, due, "정비에서 본 돈과 막이 시작된 뒤의 돈이 같다");
            Assert.AreEqual(4, left);
            Assert.AreEqual(4, rc.DealsLeftInAct);
        }

        [Test]
        public void DealsLeft_CountsTheDealsThatCanStillEarn()
        {
            RunController rc = New(win: true);
            Assert.AreEqual(4, rc.DealsLeftInAct, "아직 돈을 받기 전이다");
            rc.Tick(1.6f);
            Assert.IsTrue(rc.Result.committed);
            Assert.AreEqual(3, rc.DealsLeftInAct);
            rc.ConfirmResult();
            Assert.AreEqual(3, rc.DealsLeftInAct);
            S2.NextWithStock(rc);
            Assert.AreEqual(3, rc.DealsLeftInAct);
        }

        // ───── 악마의 봉인 ─────

        /// <summary>액트 5 앞의 정비. 납 심은 금괴를 가장 많이 썼으므로 [속 파내기]가 봉인된다.</summary>
        static RunController SealedHollow(int filledBars)
        {
            RunController rc = BeforeAct(4);
            rc.memory.dealsInRun[BossMemory.BitIndex(ItemTag.Hollow)] = 9;
            rc.bag.items.Clear();
            rc.bag.cashG = 500;
            for (int i = 0; i < filledBars; i++) FilledBar(rc);
            return rc;
        }

        [Test]
        public void SealedBars_AreNotCountedAsBarsForTheNextDeal()
        {
            RunController rc = SealedHollow(5);
            Assert.AreEqual(5, rc.NextRound.requiredBars);
            Assert.AreNotEqual(ItemTag.None, rc.NextSealedTags & ItemTag.Hollow);
            Assert.AreEqual(5, HudCommands.Missing(rc, PrototypeContent.FakeGold), "심은 금괴는 하나도 못 올린다");
            Give(rc, PrototypeContent.FakeGold);
            Assert.AreEqual(4, HudCommands.Missing(rc, PrototypeContent.FakeGold));
            Assert.AreEqual(0, HudCommands.Missing(rc, PrototypeContent.Lead), "심으면 봉인된다: 납을 사라고 하지 않는다");
            Give(rc, PrototypeContent.Lead);
            Assert.AreEqual(0, HudCommands.CanFill(rc, PrototypeContent.Lead));
            ItemTag seals = rc.NextSealedTags;
            Assert.IsFalse(rc.NextDeal(), "금괴 6개 가운데 5개는 봉인됐다");
            Assert.AreEqual(DealState.Maintenance, rc.State);
            Assert.AreEqual(3, rc.ActIndex);
            Assert.IsTrue(rc.TryUnseal(out var why), why);
            Assert.AreEqual(0, rc.MissingNextBars);
            Assert.IsTrue(rc.NextDeal());
            Assert.AreEqual(4, rc.ActIndex);
            Assert.AreEqual(seals & ~ItemTag.Hollow, rc.Mods.sealedTags);
            Assert.IsFalse(rc.BarShortageWarning);
        }

        [Test]
        public void SealedJunk_CanBeThrownAway_SoTheLastBossIsNeverUnwinnable()
        {
            RunController rc = SealedHollow(7);                     // R16을 포기하고 남은 금괴 7개 + 현금 1칸
            string why;
            int bought = 0;
            while (rc.TryBuy(PrototypeContent.FakeGold, out why)) bought++;
            Assert.Less(bought, rc.NextRound.requiredBars, "봉인된 금괴가 가방을 막고 있다");
            for (int i = rc.bag.items.Count - 1; i >= 0; i--) if (rc.IsSealedNext(rc.bag.items[i])) Assert.IsTrue(rc.TryDiscard(rc.bag.items[i].uid));
            while (rc.TryBuy(PrototypeContent.FakeGold, out why)) bought++;
            Assert.GreaterOrEqual(bought, rc.NextRound.requiredBars, why);
        }

        [Test]
        public void SealedBar_InTheShop_ShowsTheThrowAwayButton()
        {
            RunController rc = SealedHollow(6);
            for (int k = 0; k < 2; k++)
            {
                int chosen = rc.bag.items[0].uid;
                foreach (int[] size in HudLint.Sizes)
                {
                    Hud hud;
                    HudView v;
                    List<string> bad = HudLint.Look(rc, size, (view, h) => view.selected = chosen, 12f, out hud, out v);
                    Assert.IsEmpty(bad, size[0] + "x" + size[1] + ": " + string.Join(" / ", bad.ToArray()));
                    if (size != HudLint.Sizes[0]) continue;
                    HudHit hit = hud.g.hits.Find(h => h.act == HudAct.Discard && h.a == chosen);
                    Assert.IsTrue(hit.on && hit.act == HudAct.Discard);
                }
                HudCommands.Run(new HudView { rc = rc }, new HudHit { act = HudAct.Discard, a = chosen, on = true });
                Assert.IsNull(rc.bag.Find(chosen));
            }
        }

        [Test]
        public void Shop_ThrowsAwayWhatIsUseless_ButNeverMoney()
        {
            RunController rc = New(win: true);
            rc.ConfirmResult();
            Assert.AreEqual(DealState.Maintenance, rc.State);
            ItemInstance roll = Give(rc, PrototypeContent.CoinRoll), gold = rc.bag.Add(Bag.CompressedGoldDef);
            Assert.IsTrue(rc.TryDiscard(roll.uid), "파는 길이 없으니 버릴 수는 있어야 칸이 빈다");
            Assert.IsNull(rc.bag.Find(roll.uid));
            Assert.IsFalse(rc.TryDiscard(gold.uid), "압축 금괴는 돈이다. 풀어서 쓴다");
            S2.NextWithStock(rc);
            rc.Tick(3f);
            Assert.IsFalse(rc.TryDiscard(rc.bag.items[0].uid), "거래 중에는 버리지 못한다");
        }

        [Test]
        public void ShopThrowAway_NeedsTwoClicks()
        {
            RunController rc = New(win: true);
            rc.ConfirmResult();
            foreach (LootOption o in rc.lootOffer.ToArray()) { string why; if (rc.TryPickLoot(rc.lootOffer.IndexOf(o), out why)) break; }
            int uid = Give(rc, PrototypeContent.CoinRoll).uid;
            Hud hud;
            HudView v;
            Assert.IsEmpty(HudLint.Look(rc, HudLint.Sizes[0], (view, h) => view.selected = uid, 12f, out hud, out v));
            HudHit first = hud.g.hits.Find(h => h.id == "toss");
            Assert.Greater(first.w, 0f, "멀쩡한 소품에도 버리기 단추가 있다");
            float x = first.x + first.w * 0.5f, y = first.y + first.h * 0.5f;
            Assert.AreNotEqual(HudAct.Discard, Tap(hud, v, x, y).act, "되돌릴 수 없는 일은 한 번에 하지 않는다");
            HudHit second = Tap(hud, v, x, y);
            Assert.AreEqual(HudAct.Discard, second.act);
            Assert.AreEqual(uid, second.a);

            // 3초가 지나면 풀린다
            for (int i = 0; i < 40; i++) { v.clock += 0.1f; hud.Build(v, 0.1f); }
            Assert.AreNotEqual(HudAct.Discard, Tap(hud, v, x, y).act);
        }

        [Test]
        public void Forfeit_NeedsTwoClicks()
        {
            RunController rc = New();
            rc.Tick(0.5f);                                          // 판이 다 들어온 뒤
            Hud hud;
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[0], null, 12f, out hud, out v);
            HudHit first = hud.g.hits.Find(h => h.id == "forfeit");
            Assert.Greater(first.w, 0f);
            float x = first.x + first.w * 0.5f, y = first.y + first.h * 0.5f;
            Assert.AreNotEqual(HudAct.Forfeit, Tap(hud, v, x, y).act, "종 바로 밑의 단추다. 잘못 누른 한 번으로 거래를 잃지 않는다");
            Assert.IsEmpty(HudLint.Check(hud.g, v.w, v.h));
            Assert.AreEqual(HudAct.Forfeit, Tap(hud, v, x, y).act);
        }

        static bool Says(Hud hud, string text) { return hud.g.draws.Exists(d => d.kind == HudKind.Text && d.text.Contains(text)); }

        /// <summary>누르고 떼는 일이 두 화면 사이에 다 끝난 것: 트랙패드를 톡 쳤거나 프레임이 늦었다.</summary>
        static HudHit QuickTap(Hud hud, HudView v, float x, float y)
        {
            hud.Press(x, y);
            HudHit got = hud.Release(x, y);
            v.clock += 0.02f;
            hud.Build(v, 0.02f);
            return got;
        }

        static HudHit Middle(Hud hud, string id, out float x, out float y)
        {
            HudHit hit = hud.g.hits.Find(h => h.id == id);
            Assert.Greater(hit.w, 0f, "단추가 없다: " + id);
            x = hit.x + hit.w * 0.5f;
            y = hit.y + hit.h * 0.5f;
            return hit;
        }

        [Test]
        public void TwoClickButtons_AnswerToATapBetweenFrames()
        {
            RunController rc = New();
            rc.Tick(0.5f);
            Hud hud;
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[0], null, 12f, out hud, out v);
            float x, y;
            Middle(hud, "forfeit", out x, out y);
            Assert.AreNotEqual(HudAct.Forfeit, QuickTap(hud, v, x, y).act);
            Assert.AreEqual(HudAct.Forfeit, QuickTap(hud, v, x, y).act, "톡 치는 손님도 포기할 수 있다");

            HudLint.Look(rc, HudLint.Sizes[0], (view, h) => view.paused = true, 12f, out hud, out v);
            Middle(hud, "newrun", out x, out y);
            Assert.AreNotEqual(HudAct.NewRun, QuickTap(hud, v, x, y).act);
            Assert.AreEqual(HudAct.NewRun, QuickTap(hud, v, x, y).act);
        }

        [Test]
        public void Forfeit_WaitsForTheSecondTapEvenWhenFramesAreSlow()
        {
            var rc = New();
            rc.Tick(.5f);
            HudLint.Look(rc, HudLint.Sizes[0], null, 12f, out Hud hud, out HudView v);
            Middle(hud, "forfeit", out float x, out float y);
            v.buttonClock = 2f;
            Assert.AreNotEqual(HudAct.Forfeit, QuickTap(hud, v, x, y).act);
            // Four slow paints in the software WebGL player. The display clock
            // has advanced six seconds, but only 1.33 seconds of play elapsed.
            for (int i = 0; i < 4; i++)
            {
                v.clock += 1.5f;
                v.buttonClock += 1f / 3f;
                hud.Build(v, 1.5f);
            }
            Assert.AreEqual(DealState.Placement, rc.State);
            Assert.AreEqual(HudAct.Forfeit, QuickTap(hud, v, x, y).act);
            v.buttonClock += 1.7f;
            v.clock += 1.7f;
            hud.Build(v, .02f);
            Assert.AreNotEqual(HudAct.Forfeit, QuickTap(hud, v, x, y).act, "확인 시간이 지나면 처음부터");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Confirmations_ClearOnPauseOrLossOfFocus(bool pause)
        {
            var rc = New();
            rc.Tick(.5f);
            HudLint.Look(rc, HudLint.Sizes[0], null, 12f, out Hud hud, out HudView v);
            Middle(hud, "forfeit", out float x, out float y);
            Assert.AreNotEqual(HudAct.Forfeit, QuickTap(hud, v, x, y).act);
            Assert.IsTrue(hud.g.hits.Exists(h => h.act == HudAct.Forfeit && h.on));
            if (pause)
            {
                v.paused = true;
                hud.Build(v, .02f);
                v.paused = false;
            }
            else hud.CancelConfirmations();
            hud.Build(v, .02f);
            Assert.AreNotEqual(HudAct.Forfeit, QuickTap(hud, v, x, y).act);
            Assert.AreEqual(HudAct.Forfeit, QuickTap(hud, v, x, y).act);
        }

        [Test]
        public void Forfeit_IsNotArmedInTheNextDeal()
        {
            RunController rc = New();
            rc.Tick(0.5f);
            Hud hud;
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[0], null, 12f, out hud, out v);
            float x, y;
            Middle(hud, "forfeit", out x, out y);
            Tap(hud, v, x, y);
            Assert.AreEqual(HudAct.Forfeit, Tap(hud, v, x, y).act);
            // 서둘러 넘긴다: 시계는 첫 누름에서 3초가 안 지났다
            Assert.IsTrue(rc.Forfeit());
            hud.Build(v, 0.02f);
            rc.ConfirmResult();
            hud.Build(v, 0.02f);
            S2.NextWithStock(rc);
            hud.Build(v, 0.02f);
            rc.Tick(3f);
            Assert.AreEqual(DealState.Placement, rc.State);
            rc.Tick(0.5f);
            hud.Build(v, 0.02f);
            Middle(hud, "forfeit", out x, out y);
            Assert.AreNotEqual(HudAct.Forfeit, Tap(hud, v, x, y).act, "새 거래를 한 번에 포기했다");
        }

        [Test]
        public void ShopThrowAway_LetsGoWhenAnotherItemIsChosen()
        {
            RunController rc = New(win: true);
            rc.ConfirmResult();
            foreach (LootOption o in rc.lootOffer.ToArray()) { string why; if (rc.TryPickLoot(rc.lootOffer.IndexOf(o), out why)) break; }
            int a = Give(rc, PrototypeContent.CoinRoll).uid, b = Give(rc, PrototypeContent.Ice).uid;
            Hud hud;
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[0], (view, h) => view.selected = a, 12f, out hud, out v);
            float x, y;
            Middle(hud, "toss", out x, out y);
            Tap(hud, v, x, y);
            v.selected = b;
            hud.Build(v, 0.02f);
            v.selected = a;
            hud.Build(v, 0.02f);
            Assert.AreNotEqual(HudAct.Discard, Tap(hud, v, x, y).act, "마음을 바꿨다가 돌아왔다");
            Assert.AreEqual(HudAct.Discard, Tap(hud, v, x, y).act);
        }

        /// <summary>단추에 적힌 값과 실제로 오르는 값이 같다. 되감기를 쓴 뒤에는 그 값까지 더해진다.</summary>
        [Test]
        public void Forfeit_CostsWhatTheButtonSays([Range(0, 4)] int act, [Values(false, true)] bool rewound)
        {
            RunController rc = New();
            if (act > 0) rc.DebugJumpToAct(act);
            for (int i = 0; i < 60 && rc.State != DealState.Placement; i++) rc.Tick(0.1f);
            if (rewound)
            {
                rc.bag.items.Clear();
                rc.bag.cashG = 300;
                for (int i = 0; i < rc.Round.requiredBars; i++) Give(rc, PrototypeContent.FakeGold);
                string why;
                int put = 0;
                foreach (ItemInstance bar in rc.bag.items.ToArray())
                    for (int cell = 0; cell < 18; cell++) if (rc.TryPlace(bar.uid, cell % 3, cell / 3 % 3, cell >= 9, 1, out why)) { put++; break; }
                Assert.Greater(put, 0);
                if (!rc.RingBell(out why)) Assert.Ignore(why);
                for (int i = 0; i < 400 && rc.State == DealState.Countdown && rc.StepIndex < 30; i++) rc.Tick(0.01f);
                rc.RequestRewind();
                for (int i = 0; i < 400 && rc.State != DealState.Placement; i++) rc.Tick(0.01f);
                Assert.Less(rc.RewindLeft, rc.RewindsThisDeal);
            }
            rc.DebugSetSuspicion(0);
            rc.Tick(0.5f);
            int said = ItemText.ForfeitCost(rc);
            Hud hud;
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[0], null, 12f, out hud, out v);
            Assert.IsTrue(Says(hud, "포기  의심 +" + said), "단추에 +" + said + "가 없다");
            Assert.IsTrue(rc.Forfeit());
            rc.ConfirmResult();
            Assert.AreEqual(said, rc.Suspicion);
        }

        /// <summary>봉인은 접시에 올리는 것만 막는다. 광택제와 드릴은 정비에서 그대로 쓰이므로 못 쓴다고 하지 않는다.</summary>
        [Test]
        public void SealedTools_AreStillTools()
        {
            RunController rc = SealedHollow(0);
            ItemInstance drill = null;
            foreach (ItemDef d in rc.catalog)
                if (!d.placeable && (d.tags & rc.NextSealedTags) != ItemTag.None) drill = rc.bag.Add(d);
            Assert.IsNotNull(drill, "봉인된 태그를 가진 도구가 있어야 뜻이 있는 검사다");
            Assert.IsFalse(rc.IsSealedNext(drill));
            Hud hud;
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[0], (view, h) => view.selected = drill.uid, 12f, out hud, out v);
            Assert.IsFalse(hud.g.hits.Exists(h => h.act == HudAct.Discard), "쓸 수 있는 도구를 한 번에 버리게 하지 않는다");
            Assert.IsFalse(Says(hud, "봉인돼"));

            // 거래에 들어가서도 같은 말을 한다: 봉인이 아니라 원래 정비에서 쓰는 도구다
            S2.NextWithStock(rc);
            for (int i = 0; i < 60 && rc.State != DealState.Placement; i++) rc.Tick(0.1f);
            Assert.AreNotEqual(ItemTag.None, drill.Tags & rc.Mods.sealedTags);
            HudLint.Look(rc, HudLint.Sizes[0], null, 12f, out hud, out v);
            Assert.AreEqual("정비할 때 쓰는 도구다", hud.g.hits.Find(h => h.a == drill.uid && h.act == HudAct.Grab).why);
        }

        /// <summary>정산은 빼돌린 돈에서도 메운다. 돈판도 그렇게 말해야 빼돌렸다고 빚이 모자라 보이지 않는다.</summary>
        [Test]
        public void MoneyPlate_CountsTheStash()
        {
            RunController rc = SealedHollow(0);
            rc.bag.cashG = rc.DueG + 500;
            Hud hud;
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[0], null, 12f, out hud, out v);
            Assert.IsTrue(Says(hud, "준비됨"));
            string why;
            for (int i = 0; i < 2; i++) Assert.IsTrue(rc.TryStash(out why), why);
            Assert.Less(rc.FundsG, rc.DueG);
            HudLint.Look(rc, HudLint.Sizes[0], null, 12f, out hud, out v);
            Assert.IsTrue(Says(hud, "준비됨"), "낼 돈은 그대로 있다");
        }

        /// <summary>돈의 막대도 글과 같은 돈을 센다: 낼 수 있으면 끝까지 찬다.</summary>
        [Test]
        public void MoneyBar_IsFullWhenTheDebtIsCovered([Values(false, true)] bool stashed)
        {
            RunController rc = SealedHollow(0);
            rc.bag.cashG = 100;
            if (stashed) typeof(RunController).GetProperty("StashG").SetValue(rc, rc.DueG);
            else while (rc.FundsG < rc.DueG) rc.bag.Add(Bag.CompressedGoldDef);
            Hud hud;
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[0], null, 12f, out hud, out v);
            Assert.IsTrue(Says(hud, "준비됨"));
            List<HudDraw> bars = hud.g.draws.FindAll(d => d.kind == HudKind.Box && d.h == 5f && d.x > v.w * 0.5f);
            Assert.AreEqual(2, bars.Count, "바탕과 채운 것");
            Assert.AreEqual(bars[0].w, bars[1].w, 0.5f);
        }

        /// <summary>악마가 두드리면 적힌 만큼 오른다. 악마 앞에서는 모든 의심이 1.5배다.</summary>
        [Test]
        public void Knock_SaysWhatItCosts()
        {
            RunController rc = New();
            rc.DebugJumpToAct(4);
            for (int i = 0; i < 60 && rc.State != DealState.Placement; i++) rc.Tick(0.1f);
            rc.bag.items.Clear();
            for (int i = 0; i < rc.Round.requiredBars; i++) Give(rc, PrototypeContent.FakeGold);
            rc.bag.items[0].trace = rc.boss.traceKnockAt;
            string why;
            int put = 0;
            foreach (ItemInstance bar in rc.bag.items.ToArray())
                for (int cell = 0; cell < 18; cell++) if (rc.TryPlace(bar.uid, cell % 3, cell / 3 % 3, cell >= 9, 1, out why)) { put++; break; }
            Assert.IsTrue(rc.RingBell(out why), put + ": " + why);
            for (int i = 0; i < 200 && rc.StateTime < BossFx.KnockStartSec + 0.05f; i++) rc.Tick(0.01f);
            Assert.AreEqual(CountdownPhase.Inspection, rc.Phase, "살피는 동안, 손이 두드릴 때 말한다");
            Hud hud;
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[0], null, 12f, out hud, out v);
            Assert.AreEqual(150, rc.boss.suspicionMulPercent);
            Assert.IsTrue(Says(hud, "의심 +" + Money.CeilPercent(rc.boss.traceKnockAdd, 150)));
        }

        /// <summary>새 판 단추를 누른 다음 프레임이 늦어도 누른 것은 남는다. 메뉴를 닫았다가 다시 열면 풀린다.</summary>
        [Test]
        public void NewRun_StaysArmedThroughALateFrame()
        {
            RunController rc = New();
            Hud hud;
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[0], (view, h) => view.paused = true, 12f, out hud, out v);
            float x, y;
            Middle(hud, "newrun", out x, out y);
            hud.Press(x, y);
            hud.Release(x, y);
            v.clock += 0.4f;
            hud.Build(v, 0.4f);
            Assert.IsTrue(Says(hud, "정말 버리고"));
            v.paused = false;
            v.clock += 0.05f;
            hud.Build(v, 0.05f);
            v.paused = true;
            v.clock += 0.05f;
            hud.Build(v, 0.05f);
            Assert.IsFalse(Says(hud, "정말 버리고"), "닫았다가 다시 열었다");
        }

        /// <summary>실제 흐름대로 프레임마다 화면을 만들며, 나온 말을 전부 모은다.</summary>
        static void Watch(RunController rc, Hud hud, HudView v, HashSet<string> said, Func<bool> until)
        {
            for (int i = 0; i < 3000 && !until(); i++)
            {
                rc.Tick(1f / 60f);
                v.clock += 1f / 60f;
                hud.Build(v, 1f / 60f);
                foreach (HudDraw d in hud.g.draws) if (d.kind == HudKind.Text) said.Add(d.text);
            }
            Assert.IsTrue(until(), "여기까지 오지 못했다: " + rc.State);
        }

        static void Heard(HashSet<string> said, string part)
        {
            foreach (string s in said) if (s.Contains(part)) return;
            Assert.Fail("한 번도 나오지 않은 말: " + part);
        }

        /// <summary>
        /// 조건이 한 번도 맞지 않아 아무도 못 보는 말이 없어야 한다 ("두드린다!"가 그랬다: 켜지는 순간 그 화면이 끝났다).
        /// 첫 거래를 한 번 실패해 되감고, 납 심은 금괴로 성사한다.
        /// </summary>
        [Test]
        public void BigWords_ReallyShowUpInPlay()
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), 20261220u, null);
            var said = new HashSet<string>();
            rc.StartRun();
            Hud hud;
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[0], null, 12f, out hud, out v);
            Watch(rc, hud, v, said, () => rc.State == DealState.Placement);
            Heard(said, "고리대금업자");
            Heard(said, "+1.0kg");
            R1(rc, false);
            string why;
            Assert.IsTrue(rc.RingBell(out why), why);
            Watch(rc, hud, v, said, () => rc.State == DealState.CollapseJudge && rc.StateTime > 0.5f);
            Heard(said, "살핀다");
            Heard(said, "되감기");
            rc.RequestRewind();
            Watch(rc, hud, v, said, () => rc.State == DealState.Placement && rc.StateTime > 0.2f);
            Heard(said, "되감는 중");
            foreach (ItemInstance it in rc.bag.items.ToArray()) { if (rc.layout.IsPlaced(it.uid)) rc.RemoveFromPan(it.uid); rc.bag.Remove(it.uid); }
            for (int i = 0; i < 2; i++) Assert.IsTrue(rc.TryPlace(FilledBar(rc).uid, 1, 0, false, 1, out why), why);
            typeof(RunController).GetProperty("Streak").SetValue(rc, 1);        // 앞의 거래를 성사한 것으로 친다
            Assert.IsTrue(rc.RingBell(out why), why);
            Watch(rc, hud, v, said, () => rc.State == DealState.CollapseJudge && rc.Result.committed && rc.StateTime > 4f);
            Assert.AreEqual(DealOutcome.Success, rc.Result.outcome);
            Heard(said, "버텨!");
            Heard(said, "사기!");
            Heard(said, "새 수법");
            Heard(said, "기세 ×2");
            // The beam can swing farther before the stamp. The receipt reports
            // the judged interval, not the peak over the entire countdown.
            float stampPeak = Math.Max(Math.Abs(rc.Result.windowMinDeg), Math.Abs(rc.Result.windowMaxDeg));
            Heard(said, "도장 구간 최대 " + stampPeak.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "°");
        }

        /// <summary>금괴 경고는 지금 들어가는 거래의 봉인으로 센다. 그다음 거래에 봉인될 것까지 빼면 거짓 경고가 된다.</summary>
        [Test]
        public void BarWarning_UsesTheSealsOfThisDeal()
        {
            RunController rc = New();
            rc.DebugJumpToAct(3);
            for (int guard = 0; guard < 40 && !(rc.State == DealState.Maintenance && rc.RoundIndex == 2); guard++)
            {
                if (rc.State == DealState.Maintenance) S2.NextWithStock(rc);
                rc.Tick(3f);
                rc.Forfeit();
                rc.ConfirmResult();
                rc.DebugSetSuspicion(0);
            }
            rc.memory.dealsInRun[BossMemory.BitIndex(ItemTag.Hollow)] = 9;
            rc.bag.items.Clear();
            for (int i = 0; i < 8; i++) FilledBar(rc);
            rc.NextDeal();
            Assert.AreEqual(3, rc.RoundIndex);
            Assert.AreEqual(ItemTag.None, rc.Mods.sealedTags & ItemTag.Hollow, "광신도의 거래다. 봉인은 다음 막의 악마가 한다");
            Assert.IsFalse(rc.BarShortageWarning, "여덟 개 다 올릴 수 있다");
            Assert.AreEqual(rc.BarsReady < rc.Round.requiredBars, rc.BarShortageWarning);
        }

        static HudHit Tap(Hud hud, HudView v, float x, float y)
        {
            v.mouseX = x;
            v.mouseY = y;
            hud.Build(v, 0.02f);
            hud.Press(x, y);
            v.mouseDown = true;
            v.clock += 0.02f;
            hud.Build(v, 0.02f);
            HudHit got = hud.Release(x, y);
            v.mouseDown = false;
            v.clock += 0.02f;
            hud.Build(v, 0.02f);
            return got;
        }

        // ───── 도구 ─────

        [Test]
        public void HollowLead_IsNotOfferedAsACore()
        {
            RunController rc = New(win: true);
            rc.ConfirmResult();
            rc.bag.items.Clear();
            Give(rc, PrototypeContent.FakeGold);
            Give(rc, PrototypeContent.Lead).hollowed = true;
            Assert.AreEqual(0, HudCommands.CanFill(rc, PrototypeContent.Lead), "눌러도 심을 수 없는 납이다");
            Assert.AreEqual(1, HudCommands.Missing(rc, PrototypeContent.Lead));
        }

        [Test]
        public void HollowingCompressedGold_CountsTheWeightThatIsLeft()
        {
            RunController rc = New(win: true);
            rc.ConfirmResult();
            rc.bag.items.Clear();
            Give(rc, Stage2Items.Drill);                            // 0.4
            for (int i = 0; i < 4; i++) Give(rc, Bag.CompressedGoldDef.id);     // 12
            ItemInstance gold = rc.bag.items[1];
            rc.bag.cashG = 1200;                                    // 2.4: 합 14.8 kg
            string why;
            Assert.IsFalse(rc.bag.Overflowing(rc.rules));
            Assert.IsTrue(rc.TryHollow(gold.uid, out why), why);
            Assert.AreEqual(1600, rc.bag.cashG);
            Assert.IsFalse(rc.bag.Overflowing(rc.rules), "3 kg이 1.8 kg이 되고 0.8 kg을 돌려받는다");
        }

        // ───── 아무렇게나 누르는 손님 ─────

        /// <summary>
        /// 무작위로 고른 합법·불법 행동으로 수십 판을 끝까지 돌리고, 한 걸음마다 지켜야 할 것을 본다:
        /// 돈과 의심의 범위, 소품이 사라지거나 둘이 되지 않는 것, 가방의 한도, 되감기의 복원, 기세와 전리품, 정산할 돈.
        /// </summary>
        [Test]
        public void RandomCustomer_NeverBreaksTheRules()
        {
            int wins = 0, rewinds = 0, ends = 0;
            for (int seed = 1; seed <= 70; seed++)
            {
                var rnd = new Random(seed);
                var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), (uint)seed, null);
                rc.SetCycle(1 + seed % 3);
                rc.SetJob((JobKind)(seed / 3 % 4));
                rc.StartRun();
                int guard = 0;
                string start = "";
                for (; guard < 400; guard++)
                {
                    string at = "시드 " + seed + ", 거래 " + rc.DealNumber + ", " + rc.State;
                    Check(rc, at);
                    if (rc.State == DealState.DealIntro)
                    {
                        Assert.IsFalse(rc.bag.Overflowing(rc.rules), at);
                        start = rc.SaveDeal();
                        if (rc.Suspicion > 60) rc.DebugSetSuspicion(20);        // 뒤의 막까지 가 보게
                        rc.Tick(3f);
                        Assert.AreEqual(DealState.Placement, rc.State, at);
                    }
                    else if (rc.State == DealState.Placement) { if (Deal(rc, rnd, at, ref rewinds)) wins++; }
                    else if (rc.State == DealState.Maintenance)
                    {
                        if (!HudCommands.NeedsRetry(rc)) Shop(rc, rnd, at);
                        else if (rc.DealNumber == 1) rc.StartRun();
                        else
                        {
                            int deal = rc.DealNumber;
                            rc = RunController.ResumeDeal(start, rc.catalog, rc.acts, rc.rules, null, 3, true);
                            Assert.IsNotNull(rc, at);
                            Assert.AreEqual(deal, rc.DealNumber, at);
                        }
                    }
                    else if (!rc.ContinueAfterSettlement()) break;
                }
                Assert.Less(guard, 400, "시드 " + seed + ": 판이 끝나지 않는다");
                ends++;
            }
            Assert.AreEqual(70, ends);
            Assert.Greater(wins, 25);
            Assert.Greater(rewinds, 25);
        }

        static string Sig(ItemInstance it)
        {
            return it == null ? "" : it.uid + it.data.id + it.durability + "," + it.trace + it.hollowed + it.polished + it.Timer + "," + it.Timer2 + "[" + Sig(it.core) + Sig(it.core2) + "]";
        }

        static string Sig(RunController rc)
        {
            string s = rc.bag.cashG + "/" + rc.TabG + "/" + rc.Suspicion + "/" + rc.Streak + "/" + rc.ThrowUid + "/" + rc.BurnUid + "/";
            foreach (ItemInstance it in rc.bag.items) s += Sig(it);
            foreach (PlacedItem p in rc.layout.placed) s += "|" + p.uid + "@" + p.cell.x + p.cell.y + p.cell.z + p.rotated + p.walkDir;
            return s;
        }

        static void Check(RunController rc, string at)
        {
            Assert.GreaterOrEqual(rc.bag.cashG, 0, at);
            Assert.GreaterOrEqual(rc.DebtG, 0, at);
            Assert.GreaterOrEqual(rc.TabG, 0, at);
            Assert.IsTrue(rc.Suspicion >= 0 && rc.Suspicion <= 100, at);
            Assert.LessOrEqual(rc.bag.ItemSlots, rc.rules.bagSlots, at);
            var seen = new HashSet<int>();
            foreach (ItemInstance it in rc.bag.items)
                for (int k = -1; k < 2; k++)
                {
                    ItemInstance part = k < 0 ? it : it.CoreAt(k);
                    if (part == null) continue;
                    if (!seen.Add(part.uid)) Assert.Fail(at + ": 둘이 된 소품 " + Sig(it));
                    if (part.durability < 1 || part.durability > part.data.maxDurability || part.trace < 0) Assert.Fail(at + ": " + Sig(it));
                }
        }

        static bool Deal(RunController rc, Random rnd, string at, ref int rewinds)
        {
            string why;
            for (int k = 0; k < 150 && Off(rc) > 0.012f; k++)
            {
                if (rc.bag.items.Count == 0) break;
                ItemInstance it = rc.bag.items[rnd.Next(rc.bag.items.Count)];
                int uid = rnd.Next(5) == 0 ? Bag.CashUid(rnd.Next(3)) : it.uid;
                PlacedItem[] was = rc.layout.Snapshot();
                float off = Off(rc);
                if (rnd.Next(4) == 0 && rc.RemoveFromPan(uid)) { if (Off(rc) > off) rc.layout.Restore(was); }
                else if (rc.TryMove(uid, rnd.Next(-1, 4), rnd.Next(-1, 4), rnd.Next(2) == 0, 1, out why) && Off(rc) > off) rc.layout.Restore(was);
            }
            if (rc.layout.placed.Count > 0) rc.TryPlanBurn(rc.layout.placed[rnd.Next(rc.layout.placed.Count)].uid, out why);
            if (rc.bag.items.Count > 0) rc.TryPlanThrow(rc.bag.items[rnd.Next(rc.bag.items.Count)].uid, rnd.Next(3), rnd.Next(3), 0.5f, out why);
            bool rang = rc.RingBell(out why);
            if (!rang) Assert.IsTrue(rc.Forfeit(), at);
            else if (rnd.Next(3) == 0)
            {
                string before = Sig(rc);
                int left = rc.RewindLeft;
                for (int i = rnd.Next(400); i > 0 && rc.State == DealState.Countdown; i--) rc.Tick(0.01f);
                if (rc.CanRewind)
                {
                    rc.RequestRewind();
                    for (int i = 0; i < 100 && rc.State != DealState.Placement; i++) rc.Tick(0.01f);
                    Assert.AreEqual(DealState.Placement, rc.State, at);
                    Assert.AreEqual(before, Sig(rc), at);
                    Assert.AreEqual(left - 1, rc.RewindLeft, at);
                    Assert.IsTrue(rc.RingBell(out why), at + why);
                    rewinds++;
                }
            }
            for (int i = 0; i < 100 && rc.State == DealState.Countdown; i++) rc.Tick(0.05f);
            Assert.AreEqual(DealState.CollapseJudge, rc.State, at);
            DealResult r = rc.Result;
            int cash = rc.bag.cashG, streak = rc.Streak, due = rc.DueG, tab = rc.TabG, back = r.outcome == DealOutcome.Success ? Math.Min(tab, r.payoutDueG) : 0;
            bool next = rc.HasNextDeal, win = r.outcome == DealOutcome.Success;
            Assert.IsFalse(float.IsNaN(r.finalDeg), at);
            Assert.AreEqual(win, r.grade != DealGrade.None, at);
            rc.ConfirmResult();
            Assert.AreEqual(win ? streak + 1 : r.outcome == DealOutcome.Forfeit ? streak : 0, rc.Streak, at);
            Assert.AreEqual(win && next && !r.busted ? 3 : 0, rc.lootOffer.Count, at);
            if (rc.State == DealState.ActSettlement) Assert.AreEqual(due - back, rc.Settlement.mandatoryG, at);
            else Assert.AreEqual(cash + r.payoutDueG - back, rc.bag.cashG, at);
            Assert.AreEqual(rc.State == DealState.ActSettlement ? 0 : tab - back, rc.TabG, at + ": 외상은 거래값에서 갚고, 정산에서 끝난다");
            return win;
        }

        static float Off(RunController rc)
        {
            return Math.Abs(1f - LockOn.Fill(rc.PreviewNow)) + Math.Max(0, rc.Round.requiredBars - rc.layout.VisibleBarCount(false));
        }

        static void Shop(RunController rc, Random rnd, string at)
        {
            string why;
            bool worked;
            if (rc.MaintPhase != MaintenancePhase.Open)
            {
                if (rc.bag.items.Count > 0 && rnd.Next(2) == 0) rc.TryMoveInBag(rc.bag.items[0].uid, rnd.Next(10));
                if (rnd.Next(2) == 0) rc.ConfirmSearch(); else rc.Tick(16f);
                return;
            }
            var v = new HudView { rc = rc };
            foreach (LootOption o in rc.lootOffer) if (o.kind == LootKind.Ease) Assert.IsTrue(o.amount > 0 && o.amount <= rc.Suspicion, at);
            if (rc.LootOpen && rnd.Next(4) != 0) { if (rc.TryPickLoot(rnd.Next(3), out why)) Assert.IsFalse(rc.TryPickLoot(0, out why), at); }
            for (int k = 0; k < 16; k++)
            {
                if (rc.bag.items.Count == 0) rc.TryBuy(PrototypeContent.FakeGold, out why);
                if (rc.bag.items.Count == 0) break;
                int a = rc.bag.items[rnd.Next(rc.bag.items.Count)].uid, b = rc.bag.items[rnd.Next(rc.bag.items.Count)].uid, funds = rc.FundsG - rc.TabG, owed = rc.TabG;
                bool over = rc.bag.Overflowing(rc.rules);
                string was = Sig(rc);
                switch (k == 0 ? 0 : rnd.Next(9))
                {
                    case 0: HudCommands.Restock(v, rnd.Next(2) == 0 ? PrototypeContent.FakeGold : PrototypeContent.Lead); break;
                    case 1:
                        int can = HudCommands.CanFill(rc, PrototypeContent.Lead);
                        Assert.AreEqual(can, HudCommands.FillAll(rc, PrototypeContent.Lead), at);
                        Assert.AreEqual(funds, rc.FundsG - rc.TabG, at);
                        break;
                    case 2: ItemDef d = rc.catalog[rnd.Next(rc.catalog.Length)]; if (rc.TryBuy(d.id, out why)) Assert.AreEqual(funds - d.priceG, rc.FundsG - rc.TabG, at); else Assert.AreEqual(was, Sig(rc), at); break;
                    case 3: if (!rc.TryCombine(a, b, out why)) Assert.AreEqual(was, Sig(rc), at); else Assert.AreEqual(1, rc.FundsG - rc.TabG == funds || rc.bag.Find(a).data.kind == ItemKind.Compressed ? 1 : 0, at); break;
                    case 4: if (rc.TryHollow(a, out why)) Assert.AreEqual(funds, rc.FundsG - rc.TabG, at); break;
                    case 5: rc.TryPolish(a, out worked, out why); break;
                    case 6: if (rc.TryCompress(out why)) Assert.AreEqual(funds, rc.FundsG - rc.TabG, at); break;
                    case 7: HudCommands.RepairAll(v); break;
                    default: if (rc.fenceSlots.Count > 0) rc.TryBuyFence(rnd.Next(rc.fenceSlots.Count), out why); break;
                }
                Check(rc, at);
                if (rc.TabG > owed) Assert.IsTrue(rc.FundsG == 0 && rc.TabG <= rc.TabLimitG, at + ": 외상은 가진 돈을 다 낸 뒤에 한도까지만");
                if (!over) Assert.IsFalse(rc.bag.Overflowing(rc.rules), at + ": 산 것 때문에 가방이 넘쳤다");
            }
            int lack = rc.MissingNextBars;
            if (rnd.Next(5) == 0) rc.Tick(61f); else rc.NextDeal();
            if (lack > 0)
            {
                Assert.AreEqual(DealState.Maintenance, rc.State, at);
                // 무작위로 가방을 가득 채웠다. 실제로 살 수 있을 때까지 한 칸씩 정리한다.
                while (rc.MissingNextBars > 0)
                {
                    if (HudCommands.NeedsRetry(rc)) return;
                    if (rc.TryBuy(S2.FakeGold, out _) || rc.TryStash(out _) || rc.TryCompress(out _)) continue;
                    var spare = rc.bag.items.Find(it => (it.data.Bars == 0 || rc.IsSealedNext(it)) && rc.CanDiscardItem(it.uid));
                    Assert.IsNotNull(spare, at);
                    Assert.IsTrue(rc.TryDiscard(spare.uid), at);
                }
                Assert.IsTrue(rc.NextDeal(), at);
            }
            Assert.AreEqual(DealState.DealIntro, rc.State, at);
            Assert.IsFalse(rc.BarShortageWarning, at);
        }
    }
}
