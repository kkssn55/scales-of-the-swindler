using System;
using System.Collections.Generic;
using System.Globalization;

namespace RiggedScale.Core
{
    /// <summary>
    /// 화면에 쓰는 짧은 설명: 소품, 태그, 카운터, 보스의 규칙, 환경, 직군, 실패한 까닭.
    /// 숫자는 되도록 정의에서 만들어서 밸런스를 바꿔도 글이 틀리지 않는다. 런 상태는 읽기만 한다.
    /// </summary>
    public static class ItemText
    {
        public const int LineMax = 34, TipMax = 40, NoteMax = 30;

        const float CountdownSec = ScaleGeometry.Steps * ScaleGeometry.Dt;

        // ───────────── 소품 ─────────────

        /// <summary>무엇을 하는 소품인가. 한 줄.</summary>
        public static string Line(ItemDef def)
        {
            switch (def.id)
            {
                case PrototypeContent.FakeGold: return "속 빈 " + Kg(def.massKg) + "짜리를 " + Kg(def.declaredMassKg) + " 금괴로 내민다";
                case PrototypeContent.Ice: return Sec(CountdownSec) + " 동안 녹아 " + LossPercent(def) + "% 가벼워진다";
                case PrototypeContent.Magnet: return "제 무게 말고도 " + ForceKg(def.extraForceN) + "만큼 더 당긴다";
                case PrototypeContent.Rat: return Sec(def.walkIntervalSec) + "마다 한 칸씩 걸어간다";
                case PrototypeContent.Lead: return Kg(def.massKg) + ". " + Sec(CountdownSec) + " 내내 변하지 않는다";
                case PrototypeContent.Cloth: return CoverSize(def) + "칸을 덮어 그 밑을 숨긴다";

                case Stage2Items.DryIce: return Sec(CountdownSec) + " 동안 날아가 " + LossPercent(def) + "% 가벼워진다";
                case Stage2Items.HotIron: return Kg(def.massKg) + ". 옆의 얼음을 두 배로 빨리 녹인다";
                case Stage2Items.Coolant: return "옆의 얼음이 " + Sec(CountdownSec) + " 동안 녹지 않게 한다";
                case Stage2Items.Gunpowder: return "정한 때에 터져 제 접시를 쿵 누른다";
                case Stage2Items.IronPlate: return "옆에 둔 자석의 힘을 일정하게 붙든다";
                case Stage2Items.Electromagnet: return "정한 동안에만 " + ForceKg(def.extraForceN) + "만큼 당긴다";
                case Stage2Items.RepelMagnet: return "접시를 " + ForceKg(def.extraForceN) + "만큼 위로 밀어 올린다";
                case Stage2Items.MilitaryMagnet: return ForceKg(def.extraForceN) + "만큼 더 당기는 가장 센 자석";
                case Stage2Items.Crab: return Sec(def.walkIntervalSec) + "마다 한 칸. 막히면 돌아선다";
                case Stage2Items.Snail: return Sec(CountdownSec) + "에 걸쳐 옆 칸으로 기어간다";
                case Stage2Items.Toad: return Sec(def.jumpAtSec) + "에 " + def.jumpCells + "칸을 뛰어 쿵 내려앉는다";
                case Stage2Items.Snake: return "옆 칸에 온 생물을 그 자리에 세운다";
                case Stage2Items.BigGold: return "하나로 금괴 " + def.Bars + "개 행세. 속칸도 " + def.CoreSlots + "개다";
                case Stage2Items.HollowWeight: return Kg(def.declaredMassKg) + " 정품 추로 보이는 " + Kg(def.massKg) + " 껍데기";
                case Stage2Items.Drill: return "정비 때 납이나 쇠의 속을 " + HollowPercent() + "% 파낸다";
                case Stage2Items.Acid: return "금괴 속에 넣으면 틀째 1초에 " + Percent(def.acidRatePerSec) + "%씩 준다";
                case Stage2Items.Rug: return CoverSize(def) + "칸을 한 번에 덮어 숨긴다";
                case Stage2Items.Smoke: return "제자리와 둘레 " + SmokeCells(def) + "칸을 연기로 가린다";
                case Stage2Items.Polish: return "정비 때 소품 하나의 흔적을 1 지운다";
                case Stage2Items.Ghost: return "눈에 안 보이는 " + Kg(def.massKg) + ". 천이 필요 없다";
                case Stage2Items.Sponge: return "옆의 얼음이 녹은 물을 빨아들인다";
                case Stage2Items.UnderWeight: return "접시 밑에 매다는 " + Kg(def.massKg) + ". 칸을 안 쓴다";
                case Stage2Items.C4: return Kg(def.massKg) + "짜리 폭탄. " + Sec(CountdownSec) + " 동안은 안 터진다";
                case Stage2Items.LeadShot: return "한 칸에 " + Kg(def.massKg) + ". 소품 가운데 가장 무겁다";
            }
            if (def.kind == ItemKind.Compressed) return "현금 " + def.cashValueG + "G를 뭉친 " + Kg(def.massKg) + ". 닳지 않는다";
            if (def.id == Bag.CashSackDef.id) return "현금이 든 자루. 돈도 무게가 나간다";
            return def.massKg > 0f ? "무게 " + Kg(def.massKg) + "짜리 소품" : "쓰임새를 아직 모르는 소품";
        }

        /// <summary>요령이나 주의할 점. 한 줄.</summary>
        public static string Tip(ItemDef def)
        {
            switch (def.id)
            {
                case PrototypeContent.FakeGold: return "납을 심으면 딱 1kg. 이쯤 되면 진짜나 다름없다";
                case PrototypeContent.Ice: return "처음엔 무거워도 된다. 끝에만 맞으면 장땡이다";
                case PrototypeContent.Magnet: return "내려갈수록 더 세게 당긴다. 욕심내면 넘어간다";
                case PrototypeContent.Rat: return "바깥쪽으로 걸을수록 저울에는 더 무겁게 걸린다";
                case PrototypeContent.Lead: return "금괴 속에 심으면 감쪽같다. 맨몸이면 눈에 띈다";
                case PrototypeContent.Cloth: return "수상한 건 이 밑으로. 단, 덮인 금괴는 안 세 준다";

                case Stage2Items.DryIce: return "얼음으로 모자랄 때 써라. 물이 없어 스펀지는 헛일";
                case Stage2Items.HotIron: return "금괴 속의 얼음은 못 녹인다. 맨 얼음 옆에 붙여라";
                case Stage2Items.Coolant: return "백열등 앞에서도 얼음이 제 속도로만 녹는다";
                case Stage2Items.Gunpowder: return "조금 모자란 무게는 " + Sec(def.timerDefault) + "의 한 방으로 때워라";
                case Stage2Items.IronPlate: return "자석이 제멋대로 세지는 게 겁나면 바로 옆에 둬라";
                case Stage2Items.Electromagnet: return "켜고 끄는 때는 네 마음이다. 끝에만 맞춰라";
                case Stage2Items.RepelMagnet: return "내려갈수록 세게 민다. 저울이 알아서 버텨 준다";
                case Stage2Items.MilitaryMagnet: return "금괴 속에 숨겨도 힘은 그대로다. 맨손으로 내밀지 마";
                case Stage2Items.Crab: return "왔다 갔다 한다. 끝날 때 설 자리를 세어 보고 놔라";
                case Stage2Items.Snail: return "옆 칸을 비워 둬라. 막혀 있으면 꿈쩍도 안 한다";
                case Stage2Items.Toad: return "양 끝 열에서만 뛴다. 내려앉을 칸은 비워 둬라";
                case Stage2Items.Snake: return "쥐가 멈췄으면 하는 칸 옆에 풀어 둬라";
                case Stage2Items.BigGold: return "납 둘을 심으면 1.9kg. 모자란 0.1kg은 네 몫이다";
                case Stage2Items.HollowWeight: return "속에 뭘 심어도 겉은 멀쩡한 추다. 천도 필요 없다";
                case Stage2Items.Drill: return "파낸 자리엔 딴것을 심어라. 대신 흔적이 1 남는다";
                case Stage2Items.Acid: return "그냥 두면 옆 소품이 1초에 " + Percent(def.acidAuraRatePerSec) + "%씩 삭는다";
                case Stage2Items.Rug: return "접시의 3분의 2가 가려진다. 금괴 자리는 남겨라";
                case Stage2Items.Smoke: return "천이 벗겨져도 연기는 남는다. 금괴는 연기 밖에 둬라";
                case Stage2Items.Polish: return "한 소품에 한 번뿐이다. 제일 지저분한 놈에게 써라";
                case Stage2Items.Ghost: return "성화 앞에서는 훤히 보인다. 그날은 가방에 넣어 둬라";
                case Stage2Items.Sponge: return "녹은 무게가 스펀지 칸으로 옮겨 간다. 자리를 골라라";
                case Stage2Items.UnderWeight: return "낮게 매달려 저울이 덜 기운다. 고리는 하나뿐이다";
                case Stage2Items.C4: return "마지막 거래에 초중량 납탄 2개와 함께 올려 봐라";
                case Stage2Items.LeadShot: return "금괴 하나가 3.4kg이 된다. 자리가 모자랄 때 심어라";
            }
            if (def.kind == ItemKind.Compressed) return "맨몸으로 올려도 안 들킨다. 무거운 돈은 쓸모가 많다";
            if (def.id == Bag.CashSackDef.id) return "보여도 괜찮고 올려도 줄지 않는다. 급하면 얹어라";
            return "저울에 올려 보면 안다";
        }

        /// <summary>폭주(내구도 1)하면 벌어지는 일. 폭주가 없는 소품은 빈 문자열.</summary>
        public static string Rampage(ItemDef def)
        {
            if (!def.hasRampage) return "";
            switch (def.id)
            {
                case PrototypeContent.Ice: return Sec(GoneAt(def)) + " 만에 다 녹아 없어진다";
                case PrototypeContent.Magnet: return Percent(def.rampageFlipChance) + "% 확률로 뒤집혀 위로 민다";
                case PrototypeContent.Rat: return Sec(def.rampageWalkIntervalSec) + "마다 한 칸씩 내달린다";

                case Stage2Items.DryIce: return Sec(GoneAt(def)) + " 만에 통째로 날아간다";
                case Stage2Items.HotIron: return Sec(def.rampageRevealSec) + "에 옆의 천과 융단을 태운다";
                case Stage2Items.Coolant: return "옆의 생물까지 얼려 못 움직이게 한다";
                case Stage2Items.Gunpowder: return Sec(def.rampageTimerShift) + " 일찍 터지거나 늦게 터진다";
                case Stage2Items.IronPlate: return "스스로 자석이 되어 " + ForceKg(def.rampageForceN) + "만큼 당긴다";
                case Stage2Items.Electromagnet: return Sec(def.rampageTimerShift) + " 늦게 켜진다";
                case Stage2Items.RepelMagnet: return Percent(def.rampageFlipChance) + "% 확률로 뒤집혀 아래로 당긴다";
                case Stage2Items.MilitaryMagnet: return Percent(def.rampageFlipChance) + "% 확률로 옆 자석까지 데리고 뒤집힌다";
                case Stage2Items.Crab: return Sec(def.rampageWalkIntervalSec) + "마다 한 칸씩 휘젓고 다닌다";
                case Stage2Items.Snail: return "점액이 묻어 이번 거래 흔적 +" + def.rampageTraceAdd;
                case Stage2Items.Toad:
                    return Sec(def.jumpAtSec - def.rampageTimerShift) + "나 " + Sec(def.jumpAtSec + def.rampageTimerShift) + "에 제멋대로 뛴다";
                case Stage2Items.Snake: return Sec(def.rampageRevealSec) + "에 머리 쪽으로 한 칸 기어간다";
                case Stage2Items.Drill: return "파낸 소품에 흔적이 2 남는다";
                case Stage2Items.Acid: return "두 배로 녹이고 가방의 옆 칸도 삭인다";
                case Stage2Items.Smoke: return Sec(def.rampageRevealSec) + "에 연기가 걷힌다";
                case Stage2Items.Polish: return Percent(def.rampageChance) + "% 확률로 헛손질이 된다";
                case Stage2Items.Ghost: return Percent(def.rampageChance) + "% 확률로 " + Sec(def.rampageRevealSec) + "에 모습을 드러낸다";
                case Stage2Items.Sponge: return "녹은 물을 " + Percent(def.rampageAbsorbFactor) + "%밖에 못 빨아들인다";
                case Stage2Items.UnderWeight: return "고리가 풀려 저울을 못 잡아 준다";
                case Stage2Items.LeadShot: return "접시를 짓눌러 이번 거래 흔적 +" + def.rampageTraceAdd;
            }
            return "제멋대로 군다";
        }

        // ───────────── 태그 ─────────────

        /// <summary>"얼음/열 · 자성". 태그가 없으면 빈 문자열.</summary>
        public static string Tags(ItemTag tags)
        {
            string s = "";
            for (int bit = 0; bit < TagKinds; bit++)
            {
                var one = (ItemTag)(1 << bit);
                if ((tags & one) == ItemTag.None) continue;
                s += (s.Length > 0 ? " · " : "") + TagName(one);
            }
            return s;
        }

        const int TagKinds = 5;

        public static string TagName(ItemTag one)
        {
            switch (one)
            {
                case ItemTag.IceHeat: return "얼음/열";
                case ItemTag.Magnetic: return "자성";
                case ItemTag.Living: return "생물";
                case ItemTag.Hollow: return "속 파내기";
                case ItemTag.Conceal: return "은폐/천";
                default: return "";
            }
        }

        // ───────────── 카운터와 보스 ─────────────

        public static string Counter(CounterKind kind)
        {
            switch (kind)
            {
                case CounterKind.HeatLamp: return "백열등";
                case CounterKind.Stethoscope: return "청진기";
                case CounterKind.WoodPlank: return "나무판";
                case CounterKind.HolyFire: return "성화";
                case CounterKind.SealTopTwoTags: return "봉인";
                default: return "";
            }
        }

        /// <summary>
        /// 이 거래에 걸린 카운터가 하는 일. 없으면 빈 문자열.
        /// 판정 뒤에 새로 켜진 카운터는 다음 거래부터라서 적지 않는다 (rc.Mods에 아직 없다).
        /// </summary>
        public static string CounterNote(RunController rc)
        {
            RoundMods m = rc.Mods;
            switch (rc.ActiveCounter)
            {
                case CounterKind.HeatLamp:
                    return m.meltRateMul != 1f ? "얼음이 " + Num(m.meltRateMul) + "배 빨리 녹는다" : "";
                case CounterKind.Stethoscope:
                    return m.probeMassKg > 0f ? Num(m.probeFromStep * ScaleGeometry.Dt) + "~" + Sec(m.probeToStep * ScaleGeometry.Dt)
                        + "에 " + Grams(m.probeMassKg) + "으로 눌러 속을 듣는다" : "";
                case CounterKind.WoodPlank:
                    return m.boardMassKg > 0f ? "판이 깔려 자석 힘이 " + Num(m.magnetForceMul) + "배로 준다" : "";
                case CounterKind.HolyFire:
                    return m.coverBurnStep >= 0 ? Sec(m.coverBurnStep * ScaleGeometry.Dt) + "에 천이 타고 연기는 안 통한다" : "";
                case CounterKind.SealTopTwoTags:
                    return m.sealedTags != ItemTag.None ? "봉인된 태그의 소품은 못 올린다" : "아직 봉인한 태그가 없다";
                default: return "";
            }
        }

        /// <summary>이 거래 내내 걸려 있는 보스의 규칙. 한 줄씩 to의 뒤에 덧붙인다 (비우지 않는다).</summary>
        public static void BossNotes(RunController rc, List<string> to, bool pressureShown = false,
            bool repeatShown = false, bool rewindShown = false)
        {
            BossDef b = rc.boss;
            RoundMods m = rc.Mods;
            if (b.noExposure) to.Add("앞을 못 본다. 노출은 안 따진다");
            if (b.livingMoveAdd > 0)
            {
                to.Add("생물이 한 칸 움직일 때마다 의심 +" + Added(rc, b.livingMoveAdd));
                if (m.env == EnvKind.Basement) to.Add("전차가 지나는 동안은 못 듣는다");
            }
            if (m.probeMassKg > 0f && b.counter.probeDetectAdd > 0)
                to.Add("녹는 속이 들리면 하나에 의심 +" + Added(rc, b.counter.probeDetectAdd));
            if (b.swingAdd > 0) to.Add(Num(b.swingLimitDeg) + "° 넘게 흔들리면 성사해도 의심 +" + Added(rc, b.swingAdd));
            if (b.exposedLivingAdd > 0) to.Add("노출된 생물은 하나에 의심 +" + Added(rc, b.exposedLivingAdd));
            if (b.voidOnExposedContraband) to.Add("밀수품이 보이면 바로 파기한다");
            if (m.coverBurnStep >= 0 && m.meltRateMul != 1f) to.Add("성화에 얼음이 " + Num(m.meltRateMul) + "배 빨리 녹는다");
            if (m.ghostRevealed) to.Add("성화에 유령 추가 훤히 보인다");
            if (!pressureShown && rc.SuspicionPercent != 100) to.Add("의심이 " + Num(rc.SuspicionPercent / 100f) + "배로 오른다");
            if (!rewindShown && b.rewindAdd > 0) to.Add("되감기를 쓰면 의심 +" + Added(rc, b.rewindAdd));
            if (!repeatShown && b.lv1SuspicionAdd > Hud.UsualRepeat) to.Add("같은 수를 이어 쓰면 의심 +" + Added(rc, rc.RepeatAddNow(b)));
            to.Add(FailNote(rc));
            if (m.sealedTags != ItemTag.None) to.Add("봉인: " + Tags(m.sealedTags));
            ItemTag watched = rc.memory.inspectTags;
            if (watched != ItemTag.None) to.Add("흔적 +1: " + WatchedTags(watched));
        }

        /// <summary>지금 저울에서 들키면 의심이 얼마나 오르는가. 이 판에서 들킨 적이 있으면 얕보여서 덜 오른다.</summary>
        static string FailNote(RunController rc)
        {
            int fail = Added(rc, rc.FailAddNow(false)), fall = Added(rc, rc.FailAddNow(true));
            return (rc.Contempt > 0 ? "얕보였다. 또 들키면" : "저울에서 들키면") + " 의심 +" + fail + (fall != fail ? ", 무너지면 +" + fall : "");
        }

        /// <summary>네 가지가 넘으면 다 적지 않고 빠진 것만 적는다. 여러 태그가 걸려도 흔적은 1만 는다.</summary>
        static string WatchedTags(ItemTag tags)
        {
            int n = BossMemory.CountTags(tags);
            if (n >= TagKinds) return "모든 태그";
            if (n < TagKinds - 1) return Tags(tags);
            return Tags((ItemTag)((1 << TagKinds) - 1) & ~tags) + " 말고 전부";
        }

        /// <summary>지금 포기하면 오르는 의심. 되감기와 현재 거래의 배율을 반영한다. 종을 치지 않으므로 감시 태그는 제외한다.</summary>
        public static int ForfeitCost(RunController rc)
        {
            return Added(rc, rc.boss.forfeitAdd + rc.PendingRewindAdd);
        }

        /// <summary>이번 거래에서 이미 되감았다면 더 부과하지 않는다. 의심은 판정이 확정될 때 반영한다.</summary>
        public static int NextRewindCost(RunController rc) =>
            rc.RewindLeft > 0 && rc.PendingRewindAdd == 0 ? Added(rc, rc.boss.rewindAdd) : 0;

        /// <summary>한 항목의 의심 예고. 태그 감시는 판정 시 합계에 한 번만 더한다.</summary>
        public static int Added(RunController rc, int add)
        {
            return rc.Terms.SuspicionAdded(add, rc.boss.suspicionMulPercent, ItemTag.None);
        }

        // ───────────── 환경 ─────────────

        /// <summary>전차와 파도. 첩보가 없으면 전차는 이른지 늦은지만 적는다. 환경이 없으면 빈 문자열.</summary>
        public static string Env(RunController rc)
        {
            RoundMods m = rc.Mods;
            if (m.env == EnvKind.Basement)
            {
                if (rc.EnvIntelKnown) return "첩보: 전차가 " + Sec(m.envT0) + "에 지나간다";
                return rc.TramIsEarly ? "전차가 일찍 온다. 0.5초 아니면 1초" : "전차가 늦게 온다. 1.5초 아니면 2초";
            }
            if (m.env == EnvKind.Ship)
            {
                // φ가 양수면 보스 쪽 바닥이 낮다
                float tilt = EnvView.FloorTiltDeg(rc);
                int dir = EnvView.FloorTiltDirection(rc);
                if (Math.Abs(tilt) < 0.05f) return "배가 평평하다. 곧 " + Side(dir > 0) + " 쪽으로 기운다";
                bool peak = Math.Abs(tilt) > ScaleModel.ShipTiltDeg - 0.05f;
                bool deeper = !peak && (tilt > 0f) == (dir > 0);
                return "배가 " + Side(tilt > 0f) + " 쪽으로 " + Num1(Math.Abs(tilt)) + "° 기울었다. " + (deeper ? "더 기운다" : "곧 돌아온다");
            }
            return "";
        }

        static string Side(bool boss) { return boss ? "보스" : "내"; }

        // ───────────── 판정 ─────────────

        public static string Outcome(DealOutcome outcome)
        {
            switch (outcome)
            {
                case DealOutcome.Success: return "성사";
                case DealOutcome.Unlevel: return "수평 실패";
                case DealOutcome.Collapse: return "붕괴";
                case DealOutcome.BarShortage: return "금괴 부족";
                case DealOutcome.Voided: return "즉시 파기";
                case DealOutcome.Forfeit: return "거래 포기";
                default: return "";
            }
        }

        /// <summary>
        /// 실패한 까닭 한 줄. 성사했거나 결과가 없으면 빈 문자열.
        /// 커밋하면 접시와 프리뷰가 비므로 3초의 기록과 저울 모델에서 계산한다. 그래서 커밋 전과 뒤에 같은 글이 나온다.
        /// 문자열을 새로 만드니 결과가 바뀔 때 한 번만 부르면 된다.
        /// </summary>
        public static string FailHint(RunController rc)
        {
            DealResult r = rc.Result;
            if (r == null) return "";
            switch (r.outcome)
            {
                case DealOutcome.Forfeit:
                    return "소품은 다 지켰다. 대신 의심 +" + ForfeitCost(rc);
                case DealOutcome.BarShortage:
                    return "금괴가 " + rc.Round.requiredBars + "개는 보여야 종을 칠 수 있다";
                case DealOutcome.Voided:
                    if (!r.contrabandVoid && rc.Guard == Parry.Beaten && r.exposedCount > 0)
                        return rc.LiftStep > 0 ? "천을 들켰다. 종을 치자마자 시선을 돌려라" : "소품을 들켰다. 종을 치자마자 시선을 돌려라";
                    return r.contrabandVoid ? "밀수품이 보였다. 금괴 속에 숨겨라"
                        : "흔적이 " + rc.TraceSumAtBell + "이다. " + rc.boss.traceVoidAt + "부터는 바로 파기다";
                case DealOutcome.Unlevel:
                case DealOutcome.Collapse:
                    return WeightHint(rc, r);
                default:
                    return "";
            }
        }

        static string WeightHint(RunController rc, DealResult r)
        {
            bool collapsed = r.outcome == DealOutcome.Collapse;
            float worst = collapsed ? r.finalDeg : (Math.Abs(r.windowMinDeg) > Math.Abs(r.windowMaxDeg) ? r.windowMinDeg : r.windowMaxDeg);
            float sy, force;
            bool flipped;
            float moment = EndMoment(rc, out sy, out force, out flipped);
            float allowed = Math.Abs(sy) * (float)Math.Tan(rc.ToleranceDeg * Math.PI / 180.0);

            // 힘이 제 방향이었으면 더 잘 맞았을 때만 자석 탓을 한다
            if (flipped && Math.Abs(moment - 2f * force) < Math.Abs(moment)) return "자석이 뒤집혀 힘이 거꾸로 걸렸다";

            // 양수 각도는 보스 쪽이 내려간 것이다. 무거운 쪽과 기운 쪽이 같을 때만 무게 탓을 한다
            bool bossHeavy = moment < 0f;
            if (Math.Abs(moment) > allowed && bossHeavy == worst > 0f)
            {
                string kg = About(Math.Abs(moment) / ScaleGeometry.PanCenterX);
                return bossHeavy ? "보스 쪽이 무거웠다. 가운데 열에 " + kg + " 더" : "내 쪽이 무거웠다. 가운데 열에서 " + kg + " 빼라";
            }
            if (collapsed) return "크게 흔들려 " + Num(rc.boss.collapseDeg) + "°를 넘겼다";
            if (Math.Abs(moment) > allowed) return "흔들림이 컸다. 끝에 " + Num1(Math.Abs(worst)) + "°까지 갔다";
            if (rc.Mods.env == EnvKind.Ship) return "무게는 거의 맞았다. 파도까지 계산해라";
            if (rc.Mods.env == EnvKind.Basement) return "무게는 거의 맞았다. 전차까지 계산해라";
            return "무게는 거의 맞았다. " + Num1(Math.Abs(worst)) + "°까지 흔들렸다";
        }

        /// <summary>
        /// 마지막으로 기록한 스텝에서 저울이 수평일 때의 불균형 (kg·m). 양수면 플레이어 쪽이 무겁다.
        /// 무게와 자리는 기록에서, 자석의 힘은 저울 모델에서 읽는다. 마지막에 계산한 시각을 다시 묻는 것이라 모델의 상태는 그대로다.
        /// 청진기, 전차, 파도, 폭발처럼 잠깐 미는 힘은 넣지 않는다.
        /// </summary>
        static float EndMoment(RunController rc, out float sy, out float force, out bool flipped)
        {
            int last = rc.recorder.Count - 1;
            float sx = 0f;
            sy = ScaleGeometry.BeamSy;
            force = 0f;
            flipped = false;
            if (last < 0) return 0f;
            for (int i = 0; i < rc.recorder.ItemCount; i++)
            {
                ItemFrame f = rc.recorder.FrameAt(last, i);
                sx += f.mass * f.localPos.x;
                sy += f.mass * f.localPos.y;
                if ((f.flags & ItemFrame.Flipped) != 0) flipped = true;
            }
            force = rc.CountdownModel.Evaluate(last * ScaleGeometry.Dt, 0f).ForceMoment / ScaleGeometry.G;
            return sx + force;
        }

        // ───────────── 직군 ─────────────

        public static string Job(JobKind job)
        {
            switch (job)
            {
                case JobKind.Watchmaker: return "시계공";
                case JobKind.GraveRobber: return "도굴꾼";
                case JobKind.Arsonist: return "방화범";
                default: return "";
            }
        }

        /// <summary>직군이 이 거래에서 할 수 있는 일. 직군이 없으면 빈 문자열.</summary>
        public static string JobNote(RunController rc)
        {
            switch (rc.Job)
            {
                case JobKind.Watchmaker:
                    return Sec(rc.CountdownSteps * ScaleGeometry.Dt) + " 승부. 끝 " + Sec((rc.CountdownSteps - rc.StampStartStep) * ScaleGeometry.Dt)
                        + "에 " + Num(rc.ToleranceDeg) + "° 안이면 성사";
                case JobKind.GraveRobber:
                    return "한 칸짜리 하나를 보스 접시에 던진다. 의심 +" + Added(rc, rc.ThrowSuspicionAdd);
                case JobKind.Arsonist:
                    return "하나를 태우고 끝까지 버티면 지난 의심을 턴다";
                default: return "";
            }
        }

        // ───────────── 숫자 ─────────────

        static string Num(float v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
        static string Num1(float v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        static string Sec(float sec) { return Num(sec) + "초"; }
        static string Kg(float kg) { return Num(kg) + "kg"; }
        static string Grams(float kg) { return (int)Math.Round(kg * 1000f) + "g"; }
        static int Percent(float ratio) { return (int)Math.Round(ratio * 100f); }

        /// <summary>힘을 그만큼 당기는 무게로 바꾼다. 3.9 N이면 0.4kg.</summary>
        static string ForceKg(float newton) { return Math.Abs(newton / ScaleGeometry.G).ToString("0.#", CultureInfo.InvariantCulture) + "kg"; }

        /// <summary>어림한 무게. 1 kg 밑은 10 g 단위, 그 위는 0.1 kg 단위.</summary>
        static string About(float kg)
        {
            if (kg >= 0.995f) return Num1(kg) + "kg쯤";
            return Math.Max(10, (int)Math.Round(kg * 100f) * 10) + "g쯤";
        }

        static int LossPercent(ItemDef def) { return Percent(1f - def.massMultiplier.Evaluate(CountdownSec)); }
        static int HollowPercent() { return Percent(1f - ItemInstance.HollowMassFactor); }
        static string CoverSize(ItemDef def) { return def.coverSize.x + "×" + def.coverSize.y; }
        static int SmokeCells(ItemDef def) { return (2 * def.smokeRadius + 1) * (2 * def.smokeRadius + 1) - 1; }

        /// <summary>폭주한 얼음류가 다 없어지는 시각.</summary>
        static float GoneAt(ItemDef def)
        {
            Curve c = def.rampageMassMultiplier;
            return c != null ? c.times[c.times.Length - 1] : CountdownSec;
        }
    }
}
