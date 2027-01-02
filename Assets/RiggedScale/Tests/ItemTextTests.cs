using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>화면의 짧은 설명: 길이, 쓰는 글자, 그리고 글에 적힌 숫자와 규칙이 코드와 같은지.</summary>
    public class ItemTextTests
    {
        const int HintMax = 34;

        static ItemDef Def(string id)
        {
            foreach (ItemDef d in Stage2Items.All()) if (d.id == id) return d;
            throw new ArgumentException(id);
        }

        static List<ItemDef> Everything()
        {
            var all = new List<ItemDef>(Stage2Items.All());
            all.Add(Bag.CompressedGoldDef);
            all.Add(Bag.CashSackDef);
            return all;
        }

        // ───────────── 글자 ─────────────

        /// <summary>한국어 완성형 인코딩. 없는 환경이면 null이고, 그때는 한글 음절인지만 본다.</summary>
        static readonly Encoding Korean = FindKorean();

        static Encoding FindKorean()
        {
            try
            {
                // dotnet에서는 등록해야 쓸 수 있다. Unity에는 이 형식이 없을 수 있어서 이름으로 찾는다
                Type t = Type.GetType("System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages", false);
                PropertyInfo instance = t != null ? t.GetProperty("Instance") : null;
                if (instance != null) Encoding.RegisterProvider((EncodingProvider)instance.GetValue(null, null));
                return Encoding.GetEncoding(949, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>KS X 1001의 한글 2350자는 949에서 앞 바이트 B0~C8, 뒤 바이트 A1 이상이다.</summary>
        static bool Plain(char c)
        {
            if (c >= 0x20 && c < 0x7F) return true;
            if ("·×°−%…".IndexOf(c) >= 0) return true;
            if (c < 0xAC00 || c > 0xD7A3) return false;
            if (Korean == null) return true;
            byte[] b = Korean.GetBytes(new[] { c });
            return b.Length == 2 && b[0] >= 0xB0 && b[0] <= 0xC8 && b[1] >= 0xA1;
        }

        static void Check(string s, int max, string what)
        {
            Assert.IsFalse(string.IsNullOrEmpty(s), what + ": 글이 비었다");
            Assert.LessOrEqual(s.Length, max, what + ": 너무 길다 (" + s.Length + "자) " + s);
            Assert.AreEqual(s.Trim(), s, what + ": 앞뒤에 빈칸이 있다");
            foreach (char c in s) Assert.IsTrue(Plain(c), what + ": 쓸 수 없는 글자 '" + c + "' " + s);
        }

        [Test]
        public void CharacterCheck_KnowsTheCompleteSet()
        {
            if (Korean == null) Assert.Ignore("949 인코딩이 없는 환경이다");
            Assert.IsTrue(Plain('가') && Plain('힝') && Plain('훤'));
            Assert.IsFalse(Plain('똠') || Plain('뷁'), "완성형에 없는 글자는 걸러야 한다");
            Assert.IsFalse(Plain('±') || Plain('漢'));
        }

        // ───────────── 소품 ─────────────

        [Test]
        public void EveryItem_HasShortTexts()
        {
            var seen = new HashSet<string>();
            foreach (ItemDef d in Everything())
            {
                Check(ItemText.Line(d), ItemText.LineMax, d.displayName + " 설명");
                Check(ItemText.Tip(d), ItemText.TipMax, d.displayName + " 요령");
                Assert.IsTrue(seen.Add(ItemText.Line(d)), "설명이 겹친다: " + d.displayName);
                Assert.IsTrue(seen.Add(ItemText.Tip(d)), "요령이 겹친다: " + d.displayName);
                if (d.hasRampage)
                {
                    Check(ItemText.Rampage(d), ItemText.LineMax, d.displayName + " 폭주");
                    Assert.IsTrue(seen.Add(ItemText.Rampage(d)), "폭주가 겹친다: " + d.displayName);
                }
                else Assert.AreEqual("", ItemText.Rampage(d), d.displayName + "은(는) 폭주가 없다");
            }
            var unknown = new ItemDef { id = "x", massKg = 0.25f, hasRampage = true };
            Check(ItemText.Line(unknown), ItemText.LineMax, "모르는 소품");
            Check(ItemText.Tip(unknown), ItemText.TipMax, "모르는 소품");
            Check(ItemText.Rampage(unknown), ItemText.LineMax, "모르는 소품");
        }

        [Test]
        public void Numbers_ComeFromTheDefinitions()
        {
            Assert.AreEqual("3초 동안 녹아 18% 가벼워진다", ItemText.Line(Def(PrototypeContent.Ice)));
            StringAssert.Contains("36%", ItemText.Line(Def(Stage2Items.DryIce)));
            StringAssert.Contains("0.4kg", ItemText.Line(Def(PrototypeContent.Magnet)), "3.9 N은 0.40 kg이 누르는 힘이다");
            StringAssert.StartsWith("0.6kg", ItemText.Line(Def(PrototypeContent.Lead)));
            StringAssert.StartsWith("30%", ItemText.Rampage(Def(PrototypeContent.Magnet)));
            StringAssert.StartsWith("2초", ItemText.Rampage(Def(PrototypeContent.Ice)));
            StringAssert.StartsWith("인주가 묻어", ItemText.Rampage(Def(Stage2Items.StampDie)));

            // 값을 바꾸면 글도 바뀐다
            ItemDef ice = Def(PrototypeContent.Ice), magnet = Def(PrototypeContent.Magnet), lead = Def(PrototypeContent.Lead), roll = Def(PrototypeContent.CoinRoll);
            ice.massMultiplier = Curve.Linear(0f, 1f, 3f, 0.75f);
            magnet.extraForceN = 9.81f;
            magnet.rampageFlipChance = 0.45f;
            lead.massKg = 0.75f;
            roll.massKg = 0.23f;
            StringAssert.Contains("25%", ItemText.Line(ice));
            StringAssert.Contains("1kg", ItemText.Line(magnet));
            StringAssert.StartsWith("45%", ItemText.Rampage(magnet));
            StringAssert.StartsWith("0.75kg", ItemText.Line(lead));
            StringAssert.Contains("0.23kg", ItemText.Line(roll));
        }

        /// <summary>글에 그대로 적은 숫자와 규칙. 여기서 틀리면 ItemText의 글을 고친다.</summary>
        [Test]
        public void ClaimsWrittenByHand_AreTrue()
        {
            ItemDef[] all = Stage2Items.All();
            float lead = Def(PrototypeContent.Lead).massKg, bar = Def(PrototypeContent.FakeGold).massKg;
            Assert.AreEqual(1.0f, bar + lead, 1e-4f, "납을 심으면 딱 1kg");
            Assert.AreEqual(1.9f, Def(Stage2Items.BigGold).massKg + 2f * lead, 1e-4f, "납 둘을 심으면 1.9kg");
            Assert.AreEqual(2.0f, Def(Stage2Items.BigGold).declaredMassKg, 1e-4f);
            Assert.AreEqual(3.4f, bar + Def(Stage2Items.LeadShot).massKg, 1e-4f, "금괴 하나가 3.4kg");
            Assert.AreEqual(2, new RunRules().endingLeadShots, "초중량 납탄 2개");
            foreach (ItemDef d in all)
            {
                Assert.LessOrEqual(d.massKg, Def(Stage2Items.LeadShot).massKg, "가장 무거운 소품");
                Assert.LessOrEqual(Math.Abs(d.extraForceN), Def(Stage2Items.MilitaryMagnet).extraForceN, "가장 센 자석");
            }
            Cell2 rug = Def(Stage2Items.Rug).coverSize;
            Assert.AreEqual(ScaleGeometry.Columns * ScaleGeometry.Rows * 2, rug.x * rug.y * 3, "접시의 3분의 2");
            foreach (string id in new[] { PrototypeContent.Lead, Stage2Items.LeadShot, Stage2Items.HotIron, Stage2Items.IronPlate })
                Assert.IsTrue(Def(id).canHollow, id + ": 드릴로 판다");
            foreach (string id in new[] { Stage2Items.MilitaryMagnet, PrototypeContent.Lead, Stage2Items.LeadShot, PrototypeContent.Ice, Stage2Items.Acid })
                Assert.IsTrue(Def(id).canBeCore, id + ": 금괴 속에 들어간다");
            Assert.IsFalse(Def(Stage2Items.DryIce).absorbable, "스펀지는 헛일");
            Assert.IsFalse(Def(Stage2Items.HollowWeight).exposedIfUncovered, "천도 필요 없다");
            Assert.IsTrue(Bag.CompressedGoldDef.noWear && !Bag.CompressedGoldDef.exposedIfUncovered);
        }

        /// <summary>저울 모델이 정하는 규칙: 두 배로 녹이기, 붙들기, 금괴 속은 못 녹이기.</summary>
        [Test]
        public void ClaimsAboutNeighbours_MatchTheScale()
        {
            float alone = IceLoss(null, false), hot = IceLoss(Stage2Items.HotIron, false), cold = IceLoss(Stage2Items.Coolant, false);
            Assert.AreEqual(0.108f, alone, 1e-3f, "0.6 kg의 18%");
            Assert.AreEqual(2f * alone, hot, 1e-3f, "달군 쇳덩이 옆은 두 배");
            Assert.AreEqual(0f, cold, 1e-4f, "냉각 스프레이 옆은 그대로");
            Assert.AreEqual(alone, IceLoss(Stage2Items.HotIron, true), 1e-3f, "금괴 속의 얼음은 못 녹인다");
            Assert.AreEqual(alone, IceLoss(Stage2Items.Coolant, false, 3f), 1e-3f, "백열등 앞에서도 제 속도");
        }

        /// <summary>얼음 하나가 3초 동안 잃는 무게. inBar면 금괴 속에 심은 얼음이다.</summary>
        static float IceLoss(string neighbour, bool inBar, float melt = 1f)
        {
            var bag = new Bag();
            var rules = new RunRules();
            var layout = new PanLayout(bag, rules);
            ItemInstance ice = bag.Add(Def(PrototypeContent.Ice)), top = ice;
            if (inBar)
            {
                top = bag.Add(Def(PrototypeContent.FakeGold));
                Assert.IsTrue(top.TryInsertCore(ice));
                bag.Remove(ice.uid);
            }
            string why;
            Assert.IsTrue(layout.TryPlace(top.uid, 0, 0, false, 1, out why), why);
            if (neighbour != null) Assert.IsTrue(layout.TryPlace(bag.Add(Def(neighbour)).uid, 1, 0, false, 1, out why), why);
            var model = new ScaleModel();
            model.Build(new RoundDef(), layout.placed, bag, rules, null, melt);
            return model.Evaluate(0f, 0f).MassTotal - model.Evaluate(3f, 0f).MassTotal;
        }

        // ───────────── 이름 ─────────────

        [Test]
        public void Names_AreFixed()
        {
            Assert.AreEqual("", ItemText.Tags(ItemTag.None));
            Assert.AreEqual("얼음/열 · 자성", ItemText.Tags(ItemTag.IceHeat | ItemTag.Magnetic));
            Assert.AreEqual("위조 · 속 파내기 · 은폐/천", ItemText.Tags(ItemTag.Forgery | ItemTag.Hollow | ItemTag.Conceal));
            Assert.AreEqual("", ItemText.TagName(ItemTag.None));
            Assert.AreEqual("", ItemText.Counter(CounterKind.None));
            string[] counters = { "백열등", "청진기", "나무판", "성화", "봉인" };
            BossDef[] acts = Stage2Content.Campaign();
            for (int i = 0; i < acts.Length; i++) Assert.AreEqual(counters[i], ItemText.Counter(acts[i].counter.kind));
            string[] outcomes = { "", "거래 포기", "즉시 파기", "붕괴", "금괴 부족", "수평 실패", "성사" };
            for (int i = 0; i < outcomes.Length; i++) Assert.AreEqual(outcomes[i], ItemText.Outcome((DealOutcome)i));
            Assert.AreEqual("", ItemText.Job(JobKind.None));
            foreach (JobKind j in new[] { JobKind.Watchmaker, JobKind.GraveRobber, JobKind.Arsonist }) Check(ItemText.Job(j), 4, j.ToString());
        }

        // ───────────── 보스, 카운터, 환경 ─────────────

        /// <summary>그 보스의 round번째 거래로 간다 (0부터). 앞 거래는 포기한다.</summary>
        static RunController At(int act, int round, uint seed, JobKind job = JobKind.None)
        {
            var rc = new RunController(Stage2Items.All(), Stage2Content.Campaign(), S2.Rules(), seed, null);
            rc.SetJob(job);
            rc.StartRun();
            rc.DebugJumpToAct(act);
            for (int i = 0; i < round; i++)
            {
                S2.ForfeitDeal(rc);
                rc.DebugSetSuspicion(0);
                Assert.IsTrue(S2.NextWithStock(rc));
            }
            Assert.AreEqual(act * 4 + round + 1, rc.DealNumber);
            return rc;
        }

        static List<string> Notes(RunController rc)
        {
            var list = new List<string>();
            ItemText.BossNotes(rc, list);
            return list;
        }

        static void CheckDeal(RunController rc, string what)
        {
            foreach (string s in Notes(rc)) Check(s, ItemText.NoteMax, what + " 보스");
            string note = ItemText.CounterNote(rc);
            if (rc.ActiveCounter == CounterKind.None) Assert.AreEqual("", note, what);
            else Check(note, ItemText.NoteMax, what + " 카운터");
            string env = ItemText.Env(rc);
            if (rc.Mods.env == EnvKind.None) Assert.AreEqual("", env, what);
            else Check(env, HintMax, what + " 환경");
        }

        [Test]
        public void AllBossesAndDeals_HaveValidNotes()
        {
            int deals = 0;
            for (int act = 0; act < 5; act++)
                for (int round = 0; round < 4; round++)
                    for (uint seed = 1; seed <= 6; seed++)
                    {
                        RunController rc = At(act, round, seed);
                        string what = "거래 " + rc.DealNumber + " 시드 " + seed;
                        CheckDeal(rc, what);
                        rc.DebugForceCounter();
                        Assert.AreNotEqual("", ItemText.CounterNote(rc), what);
                        CheckDeal(rc, what + " 카운터 켜짐");
                        deals++;
                    }
            Assert.AreEqual(120, deals);
        }

        [Test]
        public void LongestTagLists_StillFit()
        {
            RunController rc = At(4, 0, 1);
            const int all = 31;
            for (int mask = 0; mask <= all; mask++)
            {
                rc.memory.inspectTags = (ItemTag)mask;
                foreach (string s in Notes(rc)) Check(s, ItemText.NoteMax, "검사 강화 " + mask);
            }
            Assert.IsTrue(Notes(rc).Contains("흔적 +1: 모든 태그"));
            rc.memory.inspectTags = (ItemTag)all & ~ItemTag.Magnetic;
            Assert.IsTrue(Notes(rc).Contains("흔적 +1: 자성 말고 전부"));

            // 악마는 많이 쓴 태그부터 봉인한다. 가장 긴 세 가지를 막아도 한 줄에 든다
            foreach (int bit in new[] { 0, 3, 4 }) { rc.memory.dealsInRun[bit] = 5; rc.memory.lastDealInRun[bit] = bit + 1; }
            rc.boss.counter.sealCount = 3;
            rc.DebugJumpToAct(4);
            Assert.AreEqual(ItemTag.IceHeat | ItemTag.Hollow | ItemTag.Conceal, rc.Mods.sealedTags);
            Assert.IsTrue(Notes(rc).Contains("봉인: 얼음/열 · 속 파내기 · 은폐/천"));
            CheckDeal(rc, "봉인 셋");
            Assert.AreEqual("봉인된 태그의 소품은 못 올린다", ItemText.CounterNote(rc));
        }

        [Test]
        public void CounterNumbers_ComeFromTheDeal()
        {
            string[] parts = { "3배", "1~2초에 100g", "0.4배", "1.5초" };
            for (int act = 0; act < parts.Length; act++)
            {
                RunController rc = At(act, 0, 1);
                Assert.AreEqual("", ItemText.CounterNote(rc), "아직 켜지지 않았다");
                rc.memory.counterActive = true;
                Assert.AreEqual("", ItemText.CounterNote(rc), "판정에서 새로 켜진 카운터는 다음 거래부터다");
                rc.DebugForceCounter();
                StringAssert.Contains(parts[act], ItemText.CounterNote(rc));
            }
            Assert.IsTrue(Notes(At(4, 0, 1)).Contains("되감기를 쓰면 의심 +15"), "+10에 1.5배");
            Assert.IsTrue(Notes(At(4, 0, 1)).Contains("같은 수를 이어 쓰면 의심 +45"), "+30에 1.5배: 악마만 무거우니 미리 알린다");
            for (int act = 0; act < 4; act++)
                foreach (string note in Notes(At(act, 0, 1))) StringAssert.DoesNotContain("이어 쓰면", note, "막 " + (act + 1) + ": 늘 있던 규칙이라 따로 적지 않는다");
        }

        [Test]
        public void Tram_IsExactOnlyWithIntel()
        {
            var seen = new HashSet<string>();
            for (uint seed = 1; seed <= 20; seed++)
            {
                RunController rc = At(1, 0, seed);
                Assert.IsFalse(rc.EnvIntelKnown);
                string s = ItemText.Env(rc);
                Assert.AreEqual(rc.TramIsEarly, s.Contains("일찍"), "이른지 늦은지는 맞아야 한다");
                seen.Add(s);
            }
            Assert.AreEqual(2, seen.Count, "첩보가 없으면 두 가지로만 말한다");
        }

        /// <summary>배가 보스 쪽으로 기울었다고 적은 때의 φ와, 그때 수평인 빔이 받는 힘의 방향.</summary>
        [Test]
        public void Wave_NamesTheLowerSide()
        {
            var seen = new HashSet<string>();
            for (uint seed = 1; seed <= 40; seed++)
            {
                RunController rc = At(2, 0, seed);
                string s = ItemText.Env(rc);
                Check(s, HintMax, "파도 " + rc.Mods.envPhase);
                seen.Add(s);
                float now = ScaleModel.FloorTiltRad(0f, rc.Mods.envPhase), soon = ScaleModel.FloorTiltRad(0.05f, rc.Mods.envPhase);
                if (Math.Abs(now) < 1e-3f) Assert.AreEqual(soon > 0f, s.Contains("보스 쪽"), s);
                else
                {
                    Assert.AreEqual(now > 0f, s.Contains("보스 쪽"), s);
                    Assert.AreEqual(Math.Abs(soon) > Math.Abs(now) + 1e-3f, s.Contains("더 기운다"), s);
                }
            }
            Assert.AreEqual(8, seen.Count, "파도 여덟 위상이 다 다르게 적힌다");
        }

        // ───────────── 직군 ─────────────

        [Test]
        public void JobNotes_FollowTheRules()
        {
            Assert.AreEqual("", ItemText.JobNote(At(0, 0, 1)));
            for (int act = 0; act < 5; act++)
                foreach (JobKind j in new[] { JobKind.Watchmaker, JobKind.GraveRobber, JobKind.Arsonist })
                    Check(ItemText.JobNote(At(act, 0, 1, j)), HintMax, j + " " + act);
            StringAssert.Contains("1.5초 승부. 끝 0.5초에 1.2°", ItemText.JobNote(At(0, 0, 1, JobKind.Watchmaker)));
            StringAssert.EndsWith("+10", ItemText.JobNote(At(0, 0, 1, JobKind.GraveRobber)));
            StringAssert.EndsWith("+20", ItemText.JobNote(At(1, 0, 1, JobKind.GraveRobber)), "맹인 감정사");
            StringAssert.EndsWith("+15", ItemText.JobNote(At(4, 0, 1, JobKind.GraveRobber)), "악마는 1.5배");
        }

        // ───────────── 실패한 까닭 ─────────────

        static RunController Placing(int act = 0, uint seed = 1)
        {
            RunController rc = At(act, 0, seed);
            S2.ToPlacement(rc);
            return rc;
        }

        /// <summary>종을 치고 판정까지 간다 (커밋 전).</summary>
        static DealResult Judge(RunController rc)
        {
            string why;
            Assert.IsTrue(rc.RingBell(out why), why);
            for (int i = 0; i < 900 && rc.State != DealState.CollapseJudge; i++) rc.Tick(0.01f);
            Assert.AreEqual(DealState.CollapseJudge, rc.State);
            Assert.IsFalse(rc.Result.committed);
            return rc.Result;
        }

        /// <summary>커밋 전의 글을 돌려준다. 커밋한 뒤에도, 불러 본 뒤에도 달라지지 않아야 한다.</summary>
        static string Hint(RunController rc)
        {
            int visible = rc.VisibleBars;
            float theta = rc.CurrentThetaDeg;
            string s = ItemText.FailHint(rc);
            Check(s, HintMax, "실패 " + rc.Result.outcome);
            Assert.AreEqual(s, ItemText.FailHint(rc));
            Assert.AreEqual(visible, rc.VisibleBars, "읽기만 해야 한다");
            Assert.AreEqual(theta, rc.CurrentThetaDeg);
            for (int i = 0; i < 400 && !rc.Result.committed; i++) rc.Tick(0.01f);
            Assert.IsTrue(rc.Result.committed);
            Assert.AreEqual(s, ItemText.FailHint(rc), "커밋해도 같은 글");
            return s;
        }

        static void Bars(RunController rc)
        {
            S2.Place(rc, S2.GiveBar(rc), "C1");
            S2.Place(rc, S2.GiveBar(rc), "B3", rotated: true);
        }

        [Test]
        public void FailHint_NamesTheHeavierSide_AndTheMissingWeight()
        {
            // 보스 2 kg이 B열에 있고, 빈 금괴 둘은 0.4 × 0.36 + 0.4 × 0.33. 모자란 0.324 kg·m는 가운데 열의 1.08 kg이다
            RunController rc = Placing();
            Bars(rc);
            PreviewResult p = rc.PreviewNow;
            Assert.AreEqual(1.08f, (p.bossTorque - p.playerTorque30) / ScaleGeometry.PanCenterX, 1e-3f);
            Assert.AreEqual(DealOutcome.Collapse, Judge(rc).outcome);
            Assert.AreEqual("보스 쪽이 무거웠다. 가운데 열에 1.1kg쯤 더", Hint(rc));

            // 유령 추 0.5 kg 셋을 올리면 이번에는 내 쪽이 무겁다
            rc = Placing();
            Bars(rc);
            foreach (string cell in new[] { "A1", "B1", "B2" }) S2.Place(rc, S2.Give(rc, Stage2Items.Ghost), cell);
            p = rc.PreviewNow;
            float over = (p.playerTorque30 - p.bossTorque) / ScaleGeometry.PanCenterX;
            Assert.AreEqual(0.32f, over, 1e-3f);
            Assert.Less(Judge(rc).finalDeg, 0f, "내 쪽이 내려가면 음수다");
            Assert.AreEqual("내 쪽이 무거웠다. 가운데 열에서 320g쯤 빼라", Hint(rc));
        }

        /// <summary>글이 말한 만큼 더 올리면 정말 성사한다.</summary>
        [Test]
        public void FailHint_Followed_Succeeds()
        {
            RunController rc = Placing();
            Bars(rc);
            S2.Place(rc, S2.Give(rc, S2.Lead), "B1");
            Judge(rc);
            Assert.AreEqual("보스 쪽이 무거웠다. 가운데 열에 480g쯤 더", Hint(rc));

            rc = Placing();
            Bars(rc);
            S2.Place(rc, S2.Give(rc, S2.Lead), "B1");
            S2.Place(rc, S2.Give(rc, Stage2Items.Ghost), "B2");         // 0.5 kg
            Assert.AreEqual(DealOutcome.Success, Judge(rc).outcome);
            Assert.AreEqual("", ItemText.FailHint(rc));
        }

        [Test]
        public void FailHint_CountsTheMagnet()
        {
            // 자석은 제 무게 0.2 kg에 3.9 N(0.398 kg)을 더한다: 1.08 − 0.598 = 0.48 kg
            RunController rc = Placing();
            Bars(rc);
            S2.Place(rc, S2.Give(rc, S2.Magnet), "B1");
            Judge(rc);
            Assert.AreEqual("보스 쪽이 무거웠다. 가운데 열에 480g쯤 더", Hint(rc));

            // 뒤집힌 자석. 주사위는 거래 소개에서 가방에 있던 소품에만 굴려서 소개 전에 넣는다
            for (uint seed = 1; seed < 60; seed++)
            {
                rc = At(0, 0, seed);
                ItemInstance magnet = S2.Give(rc, S2.Magnet);
                magnet.durability = 1;
                rc.DebugJumpToAct(0);
                S2.ToPlacement(rc);
                RampageRoll roll = Array.Find(rc.Rolls, x => x.uid == magnet.uid);
                if (roll.u0 >= magnet.data.rampageFlipChance) continue;
                Bars(rc);
                S2.Place(rc, magnet, "B1");
                Judge(rc);
                Assert.AreEqual("자석이 뒤집혀 힘이 거꾸로 걸렸다", Hint(rc));
                return;
            }
            Assert.Fail("뒤집히는 시드를 못 찾았다");
        }

        [Test]
        public void FailHint_OtherReasons()
        {
            // 거래 포기
            RunController rc = Placing();
            Assert.AreEqual("", ItemText.FailHint(rc), "결과가 없다");
            rc.Forfeit();
            Assert.AreEqual("소품은 다 지켰다. 대신 의심 +5", Hint(rc));
            Assert.AreEqual(5, rc.Result.suspicionAdded);
            rc = Placing(4);
            rc.Forfeit();
            Assert.AreEqual("소품은 다 지켰다. 대신 의심 +8", Hint(rc));
            Assert.AreEqual(8, rc.Result.suspicionAdded);

            // 시간이 다 됐는데 금괴가 모자란다
            rc = Placing();
            rc.debugShakyHand = true;
            S2.TickUntil(rc, () => rc.State == DealState.CollapseJudge);
            Assert.AreEqual(DealOutcome.BarShortage, rc.Result.outcome);
            StringAssert.StartsWith("금괴가 2개는", Hint(rc));

            // 흔적
            rc = Placing();
            Bars(rc);
            rc.bag.Find(rc.layout.placed[0].uid).trace = 6;
            Assert.AreEqual(DealOutcome.Voided, Judge(rc).outcome);
            Assert.AreEqual("흔적이 6이다. 5부터는 바로 파기다", Hint(rc));

            // 광신도 앞의 밀수품
            rc = Placing(3);
            for (int i = 0; i < 3; i++) S2.Place(rc, S2.GiveBar(rc), "ABC"[i] + "1");
            S2.Place(rc, S2.GiveBar(rc), "A1");
            S2.Place(rc, S2.Give(rc, Stage2Items.C4), "B3");
            Assert.AreEqual(DealOutcome.Voided, Judge(rc).outcome);
            Assert.AreEqual("밀수품이 보였다. 금괴 속에 숨겨라", Hint(rc));
        }

        /// <summary>무게는 맞고 화약이 엉뚱한 때에 터졌다: 무게 탓을 하지 않는다.</summary>
        [Test]
        public void FailHint_Swinging_DoesNotBlameTheWeight()
        {
            RunController rc = Placing();
            Bars(rc);
            S2.Place(rc, S2.Give(rc, S2.Lead), "B1");
            ItemInstance powder = S2.Give(rc, Stage2Items.Gunpowder);
            S2.Place(rc, powder, "B2");
            S2.Place(rc, S2.Give(rc, Stage2Items.GiltLeaf), "A1", dir: -1);
            string why;
            Assert.IsTrue(rc.TrySetTimer(powder.uid, 0, 2.5f, 0f, out why), why);
            PreviewResult p = rc.PreviewNow;
            Assert.LessOrEqual(Math.Abs(p.theta30), 3f, "3초의 평형은 띠 안이다");
            DealResult r = Judge(rc);
            Assert.AreEqual(DealOutcome.Unlevel, r.outcome);
            StringAssert.StartsWith("무게는 거의 맞았다. " + r.worstDeg.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "°", Hint(rc));
        }

        // ───────────── 전부 찍기 ─────────────

        [Test]
        public void PrintEverything()
        {
            var sb = new StringBuilder();
            foreach (ItemDef d in Everything())
            {
                sb.Append(d.displayName).Append(" [").Append(ItemText.Tags(d.tags)).Append("]\n");
                sb.Append("  설명 ").Append(ItemText.Line(d)).Append("\n  요령 ").Append(ItemText.Tip(d)).Append('\n');
                if (d.hasRampage) sb.Append("  폭주 ").Append(ItemText.Rampage(d)).Append('\n');
            }
            for (int act = 0; act < 5; act++)
            {
                RunController rc = At(act, 0, 1);
                sb.Append("보스 ").Append(rc.boss.displayName).Append('\n');
                foreach (string s in Notes(rc)) sb.Append("  규칙 ").Append(s).Append('\n');
                rc.memory.dealsInRun[0] = 3;
                rc.memory.dealsInRun[3] = 2;
                if (act == 4) rc.DebugJumpToAct(4); else rc.DebugForceCounter();
                sb.Append("  ").Append(ItemText.Counter(rc.ActiveCounter)).Append(": ").Append(ItemText.CounterNote(rc)).Append('\n');
                rc.memory.inspectTags = ItemTag.Forgery | ItemTag.Conceal;
                foreach (string s in Notes(rc)) sb.Append("  규칙(카운터) ").Append(s).Append('\n');
            }
            for (int act = 1; act <= 2; act++)
            {
                var envs = new SortedSet<string>(StringComparer.Ordinal);
                for (uint seed = 1; seed <= 40; seed++) envs.Add(ItemText.Env(At(act, 0, seed)));
                foreach (string s in envs) sb.Append("환경 ").Append(s).Append('\n');
            }
            foreach (JobKind j in new[] { JobKind.Watchmaker, JobKind.GraveRobber, JobKind.Arsonist })
                sb.Append(ItemText.Job(j)).Append(": ").Append(ItemText.JobNote(At(0, 0, 1, j))).Append('\n');
            TestContext.WriteLine(sb.ToString());
        }
    }
}
