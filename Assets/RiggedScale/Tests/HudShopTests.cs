using System;
using System.Collections.Generic;
using NUnit.Framework;
using RiggedScale.Core;
using RiggedScale.Core.Tests;

namespace RiggedScale.Tests
{
    /// <summary>정비 화면이 어느 막, 어느 창에서도 겹치거나 잘리지 않고, 단추가 제 일을 한다.</summary>
    public class HudShopTests
    {
        static RunController New(int act = 0, uint seed = 20261220u, int cycle = 1)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), PrototypeContent.Rules(), seed, null);
            if (cycle > 1) rc.SetCycle(cycle);
            rc.StartRun();
            if (act > 0) rc.DebugJumpToAct(act);
            return rc;
        }

        /// <summary>거래를 포기로 넘기며 그 막의 deal번째 거래 뒤 정비까지 간다 (0 기본 상점, 1 장물아비, 2 첩보).</summary>
        static RunController At(int act, int deal, uint seed = 20261220u, int cycle = 1)
        {
            RunController rc = New(act, seed, cycle);
            for (int i = 0; i < 60000; i++)
            {
                if (rc.State == DealState.Maintenance)
                {
                    if (rc.RoundIndex == deal && rc.MaintPhase == MaintenancePhase.Open) { rc.Tick(1f); return rc; }
                    if (rc.MaintPhase == MaintenancePhase.Open) Assert.IsTrue(S2.NextWithStock(rc)); else rc.ConfirmSearch();
                }
                else if (rc.State == DealState.Placement) { rc.DebugSetSuspicion(0); rc.Forfeit(); }
                else if (rc.State == DealState.CollapseJudge) rc.ConfirmResult();
                rc.Tick(0.05f);
            }
            Assert.Fail("정비에 닿지 못했다");
            return null;
        }

        static void Clean(RunController rc, Action<HudView, Hud> ready = null)
        {
            Assert.AreEqual(DealState.Maintenance, rc.State);
            Assert.AreEqual(MaintenancePhase.Open, rc.MaintPhase);
            var all = new List<string>();
            foreach (int[] size in HudLint.Sizes) all.AddRange(HudLint.Look(rc, size, ready));
            Assert.IsEmpty(all, string.Join("\n", all));
        }

        static HudHit Find(Hud hud, HudAct act, string id = null, int a = -1)
        {
            foreach (HudHit x in hud.g.hits) if (x.act == act && (id == null || x.id == id) && (a < 0 || x.a == a)) return x;
            return default(HudHit);
        }

        /// <summary>그 단추를 가운데에서 눌렀다 떼고 실행한다. 다시 만든 화면을 남긴다.</summary>
        static void Click(HudView v, Hud hud, HudAct act, string id = null, int a = -1)
        {
            HudHit hit = Find(hud, act, id, a);
            Assert.AreEqual(act, hit.act, "단추가 없다: " + act + " " + id);
            Assert.IsTrue(hit.on, "꺼진 단추: " + act + " " + id + " " + hit.why);
            float x = hit.x + hit.w * 0.5f, y = hit.y + hit.h * 0.5f;
            hud.Press(x, y);
            HudHit got = hud.Release(x, y);
            Assert.IsTrue(got.Same(hit), "다른 것이 눌렸다: " + got.act + " " + got.id);
            Assert.IsTrue(HudCommands.Run(v, got));
            if (v.rc.State == DealState.Maintenance) for (int i = 0; i < 20; i++) hud.Build(v, 0.05f);
        }

        static Hud See(RunController rc, out HudView v, int size = 1)
        {
            Hud hud;
            HudLint.Look(rc, HudLint.Sizes[size], null, 12f, out hud, out v);
            return hud;
        }

        static readonly LootOption[] Offers =
        {
            new LootOption { kind = LootKind.Coins, tier = 2, amount = 1320 },
            new LootOption { kind = LootKind.Item, tier = 0, amount = 1, itemId = Stage2Items.HollowWeight },
            new LootOption { kind = LootKind.Item, tier = 2, amount = 1, itemId = Stage2Items.MilitaryMagnet, contraband = true },
            new LootOption { kind = LootKind.Ease, tier = 1, amount = 12 },
            new LootOption { kind = LootKind.Mend, tier = 2, amount = 2 },
            new LootOption { kind = LootKind.Rewind, tier = 1, amount = 1 },
        };

        [Test]
        public void Loot_EveryKindFits([Values(0, 3)] int from, [Values(false, true)] bool full)
        {
            RunController rc = At(1, 0);
            rc.lootOffer.Clear();
            for (int i = 0; i < 3; i++) rc.lootOffer.Add(Offers[from + i]);
            if (full) while (rc.bag.SlotsUsed(rc.rules) < rc.rules.bagSlots) rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
            Assert.IsTrue(rc.LootOpen);
            Clean(rc);
            Clean(rc, (v, hud) => { v.mouseX = v.w * 0.5f; v.mouseY = v.h * 0.45f; });
            HudView view;
            Hud seen = See(rc, out view);
            for (int i = 0; i < 3; i++)
            {
                HudHit hit = Find(seen, HudAct.Loot, null, i);
                Assert.AreEqual(!(full && Offers[from + i].kind == LootKind.Item), hit.on, i + "번 카드");
                if (!hit.on) Assert.IsNotEmpty(hit.why);
            }
            Assert.AreEqual(HudAct.None, Find(seen, HudAct.Buy).act, "고르기 전에는 진열이 닫혀 있다");
            Assert.AreEqual(HudAct.None, Find(seen, HudAct.NextDeal).act);
        }

        [Test]
        public void Loot_EveryItemFits()
        {
            RunController rc = At(1, 0);
            foreach (ItemDef def in rc.catalog)
            {
                rc.lootOffer.Clear();
                for (int i = 0; i < 3; i++) rc.lootOffer.Add(new LootOption { kind = LootKind.Item, itemId = def.id, tier = i, amount = 1, contraband = def.contraband });
                List<string> bad = HudLint.Look(rc, HudLint.Sizes[3]);
                Assert.IsEmpty(bad, string.Join("\n", bad));
            }
        }

        [Test]
        public void BrokenStartupClock_LootCardsCanBePickedBeforeTimeout()
        {
            RunController rc = At(1, 0);
            for (int i = 0; i < 3; i++) rc.lootOffer.Add(Offers[i]);
            var hud = new Hud();
            var v = new HudView { rc = rc, meta = new MetaProgress(), drag = new DragSession(rc), w = 1600, h = 900 };
            var clock = new GameplayClock();
            // The unscaled startup epoch swallowed even the 1/3 second recovery steps.
            const float epoch = 18446744000f;
            clock.Read(1, 6.5, epoch, epoch);
            v.clock = clock.Presentation(epoch);
            for (int frame = 2; frame <= 11; frame++)
            {
                clock.Read(frame, 6.5 + 1.5 * (frame - 1), 0, epoch);
                rc.Tick(clock.Delta);
                float was = v.clock;
                v.clock = clock.Presentation(epoch);
                hud.Build(v, v.clock - was);
            }
            Assert.IsTrue(rc.LootOpen);
            for (int card = 0; card < 3; card++)
                Assert.IsTrue(Find(hud, HudAct.Loot, null, card).on, "reward " + card);
            Click(v, hud, HudAct.Loot, null, 1);
            Assert.IsFalse(rc.LootOpen);
            Assert.AreEqual(HudAct.Buy, Find(hud, HudAct.Buy).act);
        }

        [Test]
        public void Loot_PickOpensTheShop()
        {
            RunController rc = At(1, 0);
            rc.lootOffer.Clear();
            for (int i = 0; i < 3; i++) rc.lootOffer.Add(Offers[i]);
            int cash = rc.bag.cashG;
            HudView v;
            Hud hud = See(rc, out v);
            Click(v, hud, HudAct.Loot, null, 0);
            Assert.AreEqual(cash + 1320, rc.bag.cashG);
            Assert.IsFalse(rc.LootOpen);
            Assert.AreEqual(HudAct.Buy, Find(hud, HudAct.Buy).act);
            Clean(rc);
        }

        [Test]
        public void Loot_IsNeverSkippedByAKey([Values(false, true)] bool enter)
        {
            RunController rc = At(1, 0);
            rc.lootOffer.Clear();
            for (int i = 0; i < 3; i++) rc.lootOffer.Add(Offers[i]);
            HudView v;
            See(rc, out v);
            rc.Tick(1f);
            Assert.AreEqual(HudAct.None, HudCommands.Primary(v, enter), "모르고 전리품을 버리지 않는다");
            string why;
            Assert.IsTrue(rc.TryPickLoot(0, out why), why);
            Assert.AreEqual(HudAct.None, HudCommands.Primary(v, enter), "금괴도 필요하다");
            Assert.IsFalse(rc.CanBuy(PrototypeContent.FakeGold, out _), "전리품으로 가방이 찼다");
            Assert.AreEqual("현금 빼돌리기", HudCommands.StockHelp(rc));
            for (int i = 0; i < 3; i++) Assert.IsTrue(rc.TryStash(out _));
            HudCommands.Restock(v, PrototypeContent.FakeGold);
            Assert.AreEqual(HudAct.NextDeal, HudCommands.Primary(v, enter));
        }

        [Test]
        public void Shop_FitsInEveryAct([Range(0, 4)] int act, [Range(0, 2)] int deal)
        {
            RunController rc = At(act, deal);
            Clean(rc);
            rc.bag.cashG = 0;
            Clean(rc);
            rc.Tick(50f);           // 마지막 10초
            Clean(rc);
        }

        [Test]
        public void Shop_ShowsEveryWareOnOnePage([Values(0, 1)] int deal)
        {
            RunController rc = At(3, deal);
            foreach (int[] size in HudLint.Sizes)
            {
                Hud hud;
                HudView v;
                HudLint.Look(rc, size, null, 12f, out hud, out v);
                foreach (ItemDef def in rc.catalog)
                    if (rc.IsOnSale(def)) Assert.AreEqual(HudAct.Buy, Find(hud, HudAct.Buy, def.id).act, def.id);
                for (int i = 0; i < rc.fenceSlots.Count; i++) Assert.AreEqual(HudAct.BuyFence, Find(hud, HudAct.BuyFence, null, i).act);
            }
        }

        [Test]
        public void Shop_TipFitsOverEveryWare()
        {
            RunController rc = At(3, 1);
            rc.bag.cashG = 0;
            foreach (int s in new[] { 0, 3, 4 })
            {
                HudView v;
                Hud hud = See(rc, out v, s);
                var spots = new List<HudHit>();
                foreach (HudHit x in hud.g.hits) if (x.act == HudAct.Buy || x.act == HudAct.BuyFence || x.act == HudAct.Select) spots.Add(x);
                Assert.Greater(spots.Count, 24);
                foreach (HudHit x in spots)
                {
                    v.mouseX = x.x + x.w * 0.5f;
                    v.mouseY = x.y + x.h * 0.5f;
                    for (int i = 0; i < 12; i++) hud.Build(v, 0.05f);
                    List<string> bad = HudLint.Check(hud.g, v.w, v.h);
                    // 상자의 가장자리에 걸린 다른 물건의 이름은 괜찮다. 가진 돈은 가리지 않는다
                    bad.RemoveAll(b => b.StartsWith("글이 겹친다") && !b.Contains("\"0G\""));
                    Assert.IsEmpty(bad, x.id + x.a + "\n" + string.Join("\n", bad));
                }
            }
        }

        [Test]
        public void Fence_FitsWithContrabandAndSoldSlots()
        {
            RunController rc = null;
            for (uint seed = 1; seed < 60 && (rc == null || rc.fenceSlots.Count < 7); seed++) rc = At(3, 1, seed);
            Assert.AreEqual(7, rc.fenceSlots.Count, "밀수품 칸이 나온 씨앗이 없다");
            rc.bag.cashG = 1200;
            rc.bag.items.Clear();
            Clean(rc);
            HudView v;
            Hud hud = See(rc, out v);
            for (int i = 0; i < 7; i++)
            {
                if (!Find(hud, HudAct.BuyFence, null, i).on) continue;
                int cash = rc.FundsG;
                Click(v, hud, HudAct.BuyFence, null, i);
                Assert.IsTrue(rc.fenceSlots[i].sold);
                Assert.AreEqual(cash - rc.fenceSlots[i].priceG, rc.FundsG);
                Assert.IsFalse(Find(hud, HudAct.BuyFence, null, i).on);
            }
            Clean(rc);
            rc.fenceSlots.Add(new FenceSlot { def = rc.FindDef(Stage2Items.C4), priceG = 300, contraband = true });      // 3회차의 여덟째 칸
            Clean(rc);
        }

        [Test]
        public void Overflow_FitsAndTellsTheLoss()
        {
            RunController rc = At(4, 1);
            while (rc.bag.ItemSlots < 8) rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
            rc.bag.cashG = 1400;
            Assert.IsTrue(rc.bag.Overflowing(rc.rules));
            HudView v;
            Hud hud = See(rc, out v);
            bool told = false;
            string want = "넘친 " + Hud.Money(LostIfLeft(rc)) + "는 버린다";
            foreach (HudDraw d in hud.g.draws) told |= d.text == want;
            Assert.IsTrue(told, want);
            Clean(rc);
            while (rc.bag.ItemSlots < 13) rc.bag.Add(rc.FindDef(Stage2Items.IronPlate));
            Clean(rc);
        }

        static int LostIfLeft(RunController rc)
        {
            var copy = new Bag { cashG = rc.bag.cashG };
            foreach (ItemInstance it in rc.bag.items) copy.items.Add(it);
            return copy.DiscardOverflowCash(rc.rules);
        }

        [Test]
        public void Selected_EveryItemFits([Values(false, true)] bool tools)
        {
            RunController rc = At(1, 0);
            var defs = new List<ItemDef>(rc.catalog) { Bag.CompressedGoldDef };
            foreach (ItemDef def in defs)
            {
                rc.bag.items.Clear();
                ItemInstance it = rc.bag.Add(def);
                it.durability = 1;
                it.trace = tools ? 2 : 0;
                if (tools) { rc.bag.Add(rc.FindDef(Stage2Items.Drill)); rc.bag.Add(rc.FindDef(Stage2Items.Polish)); }
                rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
                rc.bag.Add(rc.FindDef(PrototypeContent.FakeGold));
                Clean(rc, (v, hud) => v.selected = it.uid);
            }
        }

        [Test]
        public void Selected_ShellWithTimersFitsUnderAllTheNews()
        {
            RunController rc = At(4, 1, 7u, 2);
            Assert.IsTrue(rc.IntelOffered);
            rc.DebugNoticeSearch(4, false);
            ItemInstance shell = rc.bag.Add(rc.FindDef(Stage2Items.BigGold));
            shell.TryInsertCore(new ItemInstance(900, rc.FindDef(Stage2Items.Electromagnet)));
            shell.TryInsertCore(new ItemInstance(901, rc.FindDef(Stage2Items.Gunpowder)));
            Clean(rc, (v, hud) => v.selected = shell.uid);
            rc.bag.cashG = 2000;
            string why;
            Assert.IsTrue(rc.TryBuyIntel(out why), why);
            Clean(rc, (v, hud) => v.selected = shell.uid);

            HudView view;
            Hud seen = See(rc, out view);
            view.selected = shell.uid;
            seen.Build(view, 0.05f);
            float on = shell.CoreAt(0).Timer;
            Click(view, seen, HudAct.Timer, null, shell.uid);       // 첫 단추: 전자석을 더 일찍 켜거나 끈다
            Assert.AreNotEqual(on + shell.CoreAt(0).data.timer2Default, shell.CoreAt(0).Timer + shell.CoreAt(0).Timer2);
        }

        [Test]
        public void SealedPair_ShowsSealAndStillCombines([Values(false, true)] bool pickCore)
        {
            RunController rc = At(4, 0);
            rc.bag.items.Clear();
            rc.bag.cashG = 500;
            rc.memory.sealedTags = pickCore ? ItemTag.Hollow : ItemTag.IceHeat;
            ItemInstance shell = rc.bag.Add(rc.FindDef(pickCore ? Stage2Items.HollowWeight : PrototypeContent.FakeGold));
            ItemInstance core = rc.bag.Add(rc.FindDef(PrototypeContent.Ice));
            HudView v;
            Hud hud = See(rc, out v);
            Click(v, hud, HudAct.Select, null, pickCore ? core.uid : shell.uid);
            Clean(rc, (view, _) => view.selected = v.selected);
            Assert.IsTrue(hud.g.draws.Exists(d => d.kind == HudKind.Text && d.text == "봉인"));

            // 봉인은 접시에 올리기만 막는다. 어느 쪽을 먼저 골라도 속은 심을 수 있다.
            Click(v, hud, HudAct.Combine, null, shell.uid);
            Assert.AreSame(core, shell.core);
            Assert.IsTrue(rc.IsSealedNext(shell));
            Click(v, hud, HudAct.Unseal);
            Assert.IsFalse(rc.IsSealedNext(shell));
            Assert.IsFalse(hud.g.draws.Exists(d => d.kind == HudKind.Text && d.text == "봉인"));
        }

        [Test]
        public void Unseal_LeavesTheSelectedItemsControlsReadable()
        {
            RunController rc = At(4, 0);
            rc.bag.items.Clear();
            rc.bag.cashG = 500;
            rc.memory.sealedTags = ItemTag.IceHeat;
            ItemInstance ice = rc.bag.Add(rc.FindDef(PrototypeContent.Ice));
            HudView v;
            Hud hud = See(rc, out v);
            Click(v, hud, HudAct.Select, null, ice.uid);
            Click(v, hud, HudAct.Unseal);
            Assert.AreEqual(ice.uid, v.selected);
            Assert.IsFalse(rc.IsSealedNext(ice));
            // 알림이 제 크기로 돌아온 뒤에도 버리기 안내가 가려지지 않아야 한다.
            Clean(rc, (view, _) => { view.selected = ice.uid; view.maintAt = view.clock - 0.3f; });
            v.maintAt = v.clock;
            hud.Build(v, 0.02f);
            HudDraw word = hud.g.draws.Find(d => d.text == "뜯었다");
            Assert.IsNotNull(word.text);
            HudHit toss = Find(hud, HudAct.Block, "toss");
            Assert.AreEqual(ice.uid, toss.b, "해제 뒤에는 다시 두 번 눌러야 버린다");
            Assert.Less(word.py + (word.y + word.h * 0.10f - word.py) * word.zoom, toss.y);
        }

        [Test]
        public void RestockWhileEditingAPropLeavesItsControlsVisible([Range(0, 5)] int size)
        {
            RunController rc = At(0, 0);
            int uid = rc.bag.items[0].uid;
            HudLint.Look(rc, HudLint.Sizes[size], (v, _) => v.selected = uid, 12f, out Hud hud, out HudView view);
            Assert.AreEqual(HudAct.None, HudCommands.Primary(view));
            HudCommands.Restock(view, PrototypeContent.FakeGold);
            Assert.AreEqual(0, rc.MissingNextBars);
            for (float t = 0f; t < .7f; t += .04f)
            {
                view.maintAt = view.clock - t;
                hud.Build(view, .04f);
                Assert.IsEmpty(view.note);
                var word = hud.g.draws.Find(d => d.kind == HudKind.Text && d.text.Contains("샀다"));
                Assert.IsNotNull(word.text);
                var menu = Find(hud, HudAct.Pause);
                float right = word.px + (word.x + word.w - word.px) * word.zoom;
                Assert.Less(right, menu.x);
                Assert.Less(word.y, 110f);
                Assert.AreEqual(uid, view.selected);
            }
        }

        [Test]
        public void Tools_WorkOnTheSelectedItem()
        {
            RunController rc = At(1, 0);
            rc.bag.items.Clear();
            rc.bag.cashG = 500;
            ItemInstance lead = rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
            lead.durability = 1;
            rc.bag.Add(rc.FindDef(Stage2Items.Drill));
            rc.bag.Add(rc.FindDef(Stage2Items.Polish));
            ItemInstance ice = rc.bag.Add(rc.FindDef(PrototypeContent.Ice));
            HudView v;
            Hud hud = See(rc, out v);
            Click(v, hud, HudAct.Select, null, lead.uid);
            Click(v, hud, HudAct.Repair);
            Assert.AreEqual(lead.data.maxDurability, lead.Durability);
            Click(v, hud, HudAct.Hollow);
            Assert.IsTrue(lead.hollowed);
            Click(v, hud, HudAct.Polish);
            Assert.IsTrue(lead.polished);
            Click(v, hud, HudAct.Combine);                         // 속이 빈 납에 얼음을 심는다
            Assert.AreSame(ice, lead.core);
            Assert.AreEqual(0, v.selected);
        }

        [Test]
        public void QuickRow_FillsRepairsAndCompresses()
        {
            RunController rc = At(1, 1);
            rc.bag.items.Clear();
            rc.bag.cashG = 1900;
            ItemInstance worn = rc.bag.Add(rc.FindDef(PrototypeContent.CoinRoll));
            worn.durability = 1;
            Assert.IsTrue(rc.CompressOffered);
            Clean(rc);
            HudView v;
            Hud hud = See(rc, out v);
            Click(v, hud, HudAct.Compress);
            Assert.AreEqual(900, rc.bag.cashG);
            Click(v, hud, HudAct.RepairAll);
            Assert.AreEqual(worn.data.maxDurability, worn.Durability);
            rc.bag.items.RemoveAt(1);
            rc.bag.cashG = 900;
            hud.Build(v, 0.05f);
            Click(v, hud, HudAct.Restock, PrototypeContent.FakeGold);
            Assert.AreEqual(0, HudCommands.Missing(rc, PrototypeContent.FakeGold));
            Click(v, hud, HudAct.Restock, PrototypeContent.Lead);
            int can = HudCommands.CanFill(rc, PrototypeContent.Lead);
            Assert.Greater(can, 0);
            Click(v, hud, HudAct.FillAll);
            Assert.AreEqual(0, HudCommands.CanFill(rc, PrototypeContent.Lead));
            Clean(rc);
        }

        [Test]
        public void Intel_ShowsWhatWasBought([Values(1, 2, 3, 4)] int act)
        {
            RunController rc = At(act, 0);
            for (int deal = 1; deal < 3 && !rc.IntelOffered; deal++) rc = At(act, deal);
            Assert.IsTrue(rc.IntelOffered);
            rc.DebugNoticeSearch(2, false);
            rc.bag.cashG = 900;
            Clean(rc);
            HudView v;
            Hud hud = See(rc, out v);
            Click(v, hud, HudAct.Intel);
            Assert.IsTrue(rc.IntelBought);
            Assert.AreEqual(2, rc.SearchNoticeLine);
            Assert.AreEqual(HudAct.None, Find(hud, HudAct.Intel).act);
            Clean(rc);
            ItemInstance any = rc.bag.Add(rc.FindDef(Stage2Items.Electromagnet));
            Clean(rc, (view, h) => view.selected = any.uid);
        }

        [Test]
        public void NextDeal_LeavesTheShop()
        {
            RunController rc = At(0, 0);
            HudView v;
            Hud hud = See(rc, out v);
            Click(v, hud, HudAct.Buy, PrototypeContent.Lead);
            Assert.AreEqual(MaintAction.Buy, rc.LastMaintAction);
            v.maintAt = v.clock - 0.1f;
            hud.Build(v, 0.02f);                                    // 산 것이 튀는 순간에도 숫자가 멀쩡하다
            foreach (HudDraw d in hud.g.draws) Assert.IsFalse(float.IsNaN(d.x + d.y + d.w + d.h + d.zoom + d.top.a), d.text);
            Assert.IsFalse(Find(hud, HudAct.NextDeal).on);
            Click(v, hud, HudAct.Restock, PrototypeContent.FakeGold);
            Click(v, hud, HudAct.NextDeal);
            Assert.AreEqual(DealState.DealIntro, rc.State);
        }

        /// <summary>현금이 넘쳐 칸이 열셋이 된 좁은 가방: 폭주 딱지, 무게, 내구도 눈금이 서로 가리지 않는다.</summary>
        [Test]
        public void CrowdedBag_IsReadable([Values(false, true)] bool placing)
        {
            RunController rc = placing ? New(4) : At(4, 1);
            if (placing) for (int i = 0; i < 80 && rc.State != DealState.Placement; i++) rc.Tick(0.1f);
            if (placing) rc.Tick(1f);
            rc.bag.items.Clear();
            foreach (string id in new[] { PrototypeContent.Magnet, PrototypeContent.FakeGold, PrototypeContent.Lead, PrototypeContent.Ice, Stage2Items.Electromagnet, Stage2Items.DryIce, PrototypeContent.Magnet })
                rc.bag.Add(rc.FindDef(id)).durability = 1;
            rc.bag.cashG = 2700;
            var all = new List<string>();
            int tags = 0;
            foreach (int[] size in HudLint.Sizes)
            {
                Hud hud;
                HudView v;
                all.AddRange(HudLint.Look(rc, size, null, 12f, out hud, out v));
                // 눈금은 글이 아니라 네모라서 위의 검사에 걸리지 않는다: 딱지와 따로 견준다 (글의 y는 밑선이다)
                foreach (HudDraw t in hud.g.draws)
                {
                    if (t.kind != HudKind.Text || t.text != "폭주") continue;
                    tags++;
                    foreach (HudDraw m in hud.g.draws)
                        if (m.kind == HudKind.Box && m.w == 8f && m.h == 7f && m.x < t.x + t.w && m.x + m.w > t.x && m.y < t.y + t.h * 0.15f && m.y + m.h > t.y - t.h * 0.85f)
                            all.Add(size[0] + "x" + size[1] + ": 폭주가 눈금을 덮는다 " + (m.y - t.y));
                }
            }
            Assert.IsEmpty(all, string.Join("\n", all));
            Assert.Greater(tags, 6, "딱지가 나오기는 한다");
        }

        /// <summary>방금 한 일을 알리는 말은 가운데에 뜨되, 이미 펼쳐진 상점 칸을 덮지 않는다.</summary>
        [Test]
        public void FreshWord_StaysOffTheShelves([Range(0, 5)] int size, [Values(MaintAction.Loot, MaintAction.Buy)] MaintAction done)
        {
            RunController rc = At(0, 0);
            string why;
            if (done == MaintAction.Loot)
            {
                rc.lootOffer.Add(Offers[0]);
                Assert.IsTrue(rc.TryPickLoot(0, out why), why);
            }
            else Assert.IsTrue(rc.TryBuy(Stage2Items.DryIce, out why), why);
            Assert.AreEqual(done, rc.LastMaintAction);
            Hud hud;
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[size], null, 12f, out hud, out v);
            float shelf = float.MaxValue, most = 0f;
            foreach (HudHit hit in hud.g.hits) if (hit.act == HudAct.Buy) shelf = Math.Min(shelf, hit.x);
            // 튀어나왔다가 앉고 흐려지기 전까지 내내 잰다: 앉은 뒤만 재면 가장 클 때 덮는 것을 놓친다
            for (float at = 0f; at < 0.6f; at += 0.02f)
            {
                v.maintAt = v.clock - at;
                hud.Build(v, 0.02f);
                HudDraw word = hud.g.draws.Find(d => d.kind == HudKind.Text && (d.text == "챙겼다!" || d.text.Contains("샀다")));
                Assert.IsNotNull(word.text, "방금 한 일을 알린다");
                float right = word.x + word.w;                      // 글은 여러 토막일 수 있지만 뒤의 토막이 더 오른쪽이다
                foreach (HudDraw d in hud.g.draws) if (d.kind == HudKind.Text && d.text != null && d.y == word.y && d.h == word.h) right = Math.Max(right, d.x + d.w);
                Assert.Less(word.px + (right - word.px) * word.zoom, shelf, word.text + " " + at + "초");
                most = Math.Max(most, word.zoom);
            }
            Assert.Greater(most, 1.4f, "가장 클 때를 재지 못했다");
        }

        /// <summary>가방 위 단추 일곱 개가 한꺼번에 나오는 가장 붐비는 정비. 4:3 창에서도 리플레이 단추를 덮지 않는다.</summary>
        [Test]
        public void Stash_WithGoldAnd352Cash_RequiresConfirmationAndProducesCorrectChange()
        {
            var rc = At(3, 2);
            rc.bag.items.Clear();
            rc.bag.cashG = 352;
            rc.bag.Add(Bag.CompressedGoldDef);
            rc.bag.Add(Bag.CompressedGoldDef);
            Assert.IsTrue(rc.CanStash(out string why), why);
            Clean(rc);
            var hud = See(rc, out HudView v);
            void Arm()
            {
                var hit = Find(hud, HudAct.Block, "unstow");
                Assert.IsTrue(hit.on);
                float x = hit.x + hit.w * .5f, y = hit.y + hit.h * .5f;
                hud.Press(x, y);
                hud.Release(x, y);
                hud.Build(v, .02f);
                Assert.AreEqual(352, rc.bag.cashG);
                Assert.AreEqual(2000, rc.bag.CompressedValueG);
                Assert.IsTrue(Find(hud, HudAct.Stash).on);
            }
            Arm();
            v.clock += 4f;
            hud.Build(v, .02f);
            Assert.IsFalse(Find(hud, HudAct.Stash).on);
            Arm();
            Click(v, hud, HudAct.Stash);
            Assert.AreEqual(500, rc.StashG);
            Assert.AreEqual(852, rc.bag.cashG);
            Assert.AreEqual(1000, rc.bag.CompressedValueG);
        }

        [Test]
        public void Stash_LastCashSackNeedsNoGoldOrSecondTap()
        {
            var rc = At(3, 2);
            rc.bag.items.Clear();
            rc.bag.cashG = rc.rules.stashUnitG;
            var hud = See(rc, out HudView v);
            Click(v, hud, HudAct.Stash);
            Assert.AreEqual(0, rc.bag.cashG);
            Assert.AreEqual(rc.rules.stashUnitG, rc.StashG);
            Assert.IsFalse(Find(hud, HudAct.Stash).on);
        }

        [Test]
        public void QuickRow_FitsWithAllSevenButtons()
        {
            RunController rc = At(4, 1);
            rc.memory.sealedTags = ItemTag.Magnetic;
            rc.bag.items.Clear();
            rc.bag.cashG = 1200;
            for (int i = 0; i < 2; i++) rc.bag.Add(rc.FindDef(PrototypeContent.FakeGold));
            rc.bag.Add(rc.FindDef(PrototypeContent.Lead));
            rc.bag.Add(rc.FindDef(PrototypeContent.Cloth)).durability = 1;
            Hud hud;
            HudView v;
            HudLint.Look(rc, HudLint.Sizes[3], null, 12f, out hud, out v);
            int shown = 0;
            foreach (HudAct act in new[] { HudAct.Restock, HudAct.FillAll, HudAct.RepairAll, HudAct.Compress, HudAct.Stash, HudAct.Unseal })
                foreach (HudHit hit in hud.g.hits) if (hit.act == act) shown++;
            Assert.AreEqual(7, shown, "가장 붐비는 줄이어야 뜻이 있는 검사다");
            Clean(rc);
        }
    }
}
