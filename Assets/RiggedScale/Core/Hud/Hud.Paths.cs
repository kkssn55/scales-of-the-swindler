using System;

namespace RiggedScale.Core
{
    public sealed partial class Hud
    {
        static string FateTitle(Fate fate)
        {
            switch (fate)
            {
                case Fate.Paid: return "완납 도장";
                case Fate.Defaulted: return "압류 딱지";
                case Fate.Caught: return "들통난 수법";
                default: return "장부의 재";
            }
        }

        static Ink FateColor(Fate fate)
        {
            switch (fate)
            {
                case Fate.Paid: return Gold;
                case Fate.Defaulted: return Ink.Hex(0xFF9979);
                case Fate.Caught: return Ice;
                default: return Green;
            }
        }

        // The title is withheld until the player has seen this ending.
        // Every branch, including unseen ones, gives a concrete next move.
        string FateClue(Fate fate, bool seen)
        {
            switch (fate)
            {
                case Fate.Paid: return seen ? "악마가 장부에서 내 이름에 두 줄을 그었다." : "다섯 번째 장부에 마지막 금화를 올려라.";
                case Fate.Defaulted:
                    if (!seen) return "이자까지 치를 현금이 바닥나면 가게도 내 것이 아니다.";
                    if (rc.FinalFate == fate && rc.LossKind == Fall.Abyss)
                        return "가게 문엔 압류 딱지가 붙고 내 발목엔 사슬이 감겼다.";
                    return "아침이 왔다. 문에는 내 이름 대신 붉은 딱지가 붙었다.";
                case Fate.Caught:
                    if (!seen) return "속임수가 들키면 저울보다 먼저 의심이 기운다.";
                    // History stores the unlocked fate, but only this run knows how it happened.
                    if (rc.FinalFate == fate)
                    {
                        if (rc.Arrested) return "감찰관이 내 손목에 수갑을 채웠다.";
                        if (rc.LastSearch?.busted == true) return "가방이 열리자 내 수법이 바닥에 쏟아졌다.";
                        if (rc.LossKind == Fall.Abyss) return "악마가 내 발목에 사슬을 걸었다.";
                        if (rc.LossKind == Fall.Muzzle) return "마지막 흥정은 한 발의 총성으로 끝났다.";
                    }
                    return "내 수법이 들킨 날, 가게의 불이 꺼졌다.";
                default: return seen ? "한 장도 남기지 않았다. 이제 그 누구도 빚진 자가 아니다." : "빚을 다 갚아도 저 장부에는 다른 이름이 남는다.";
            }
        }

        string FateHint(Fate fate)
        {
            switch (fate)
            {
                case Fate.Paid:
                    if (rc.FinalFate != Fate.Paid) return "5막 마지막 거래까지 버틴 뒤 빚과 외상을 전액 상환하세요.";
                    if (rc.Cycle == 1) return "2회차가 열렸습니다. 직군을 고르고 감찰관의 수색에 대비하세요.";
                    if (rc.Cycle == 2 && rc.InspectorPasses < rc.rules.inspectorActs.Length)
                        return "감찰관 통과 " + rc.InspectorPasses + "회. 두 번 통과하고 전액 상환하면 3회차가 열립니다.";
                    return "3회차의 마지막 거래에서는 종을 치기 전에 장부를 없앨 수 있습니다.";
                case Fate.Defaulted:
                    return "의무 상환을 " + rc.rules.overdueRunOverAt + "번 놓치거나 마지막 빚을 남기면 압류됩니다. 외상도 함께 계산하세요.";
                case Fate.Caught:
                    if (rc.FinalFate == fate && (rc.Arrested || rc.LastSearch?.busted == true))
                        return "수색 전엔 자리를 바꾸거나 물건을 버릴 수 있습니다. 흔적이 남은 물건부터 살피세요.";
#if RIGGEDSCALE_COMON
                    if (rc.FinalFate == fate && CaughtUnderWatch)
                    {
                        if (rc.RiskWithoutWatch >= 100)
                            return "감시만 피해서는 부족합니다. 같은 수법을 연달아 쓰지 말고 의심을 더 낮추세요.";
                        return ItemText.TagName(rc.Terms.WatchedTag) +
                            " 감시가 붙으면 가방의 붉은 밑줄을 확인하고 다른 수법을 골라 보세요.";
                    }
#endif
                    if (rc.FinalFate == fate && BustedWithBreakage)
                        return "소품이 부서져 의심이 올랐습니다. 내구도가 한 칸이면 저울에서 빼거나 정비 때 수리하세요.";
                    return "의심 100% 또는 체포로 끝납니다. 같은 수법을 피하세요. 손님이 천을 들출 수 있습니다.";
                default:
                    if (v.meta.HighestCycle < 2 && !v.openAll) return "첫 열쇠는 전액 상환. 2회차에서 감찰관을 두 번 통과하고 빚을 모두 갚으세요.";
                    if (v.meta.HighestCycle < 3 && !v.openAll) return "2회차 감찰관 두 번 통과와 전액 상환으로 3회차를 여세요.";
                    return "3회차 18번째 거래 뒤 C4와 납탄 2개를 금괴에 심고, 마지막 접시에 올려 기폭하세요.";
            }
        }

        void PathNode(int index, float cx, float y, float bw, Fate fate, Fate focus, bool seen)
        {
            bool here = fate == rc.FinalFate, picked = fate == focus;
            Ink hue = FateColor(fate);
            Ink edge = picked ? hue : here ? hue.Fade(0.84f) : seen ? BrassDim : Ink.Hex(0x554D4D);
            float x = cx - bw * 0.5f;
            if (picked) g.Glow(cx, y + 57f, bw * 0.7f, 112f, hue.Fade(0.12f));
            g.Box(x, y, bw, 124f, picked ? Ink.Hex(0x392729) : Ink.Hex(0x211A1C), Ink.Hex(0x120F13), 10f, picked ? 3f : 1.5f, edge);
            string id = "0" + index;
            g.Text(id, x + 20f, y + 29f, 21f, seen ? hue : Muted);
            if (!seen)
            {
                g.Ring(cx + bw * 0.5f - 31f, y + 26f, 7f, 3f, Muted, 270f, 180f);
                g.Box(cx + bw * 0.5f - 41f, y + 26f, 20f, 14f, Muted, 3f);
            }
            else g.Text(here ? "이번 결말" : "발견", x + bw - 19f, y + 29f, 19f, here ? hue : Muted, HudAlign.Right);
            string title = seen ? FateTitle(fate) : "미발견";
            g.Text(title, cx, y + 81f, Fit(title, bw - 28f, 37f, HudFont.Serif), seen ? Ivory : Muted, HudAlign.Center, HudFont.Serif);
            g.Hit(new HudHit { act = HudAct.InspectFate, on = true, a = index, x = x, y = y, w = bw, h = 124f });
        }

#if RIGGEDSCALE_COMON
        bool CaughtUnderWatch => rc.Result != null && rc.Result.committed && rc.Result.busted &&
            (rc.Terms.WatchedTag & rc.Result.tags) != 0;

        // One arithmetic comparison with the same decisions. Never claim
        // the player would have won a different game or invent past dialogue.
        string LastBargain(Fate fate)
        {
            var r = rc.Result;
            if (r == null || !r.committed || fate == Fate.Free || !rc.Terms.Changed) return null;
            string deal = "거래 " + rc.DealNumber + "   /   ";
            if (fate == Fate.Caught && CaughtUnderWatch)
            {
                int risk = rc.RiskWithoutWatch;
                return deal + BossPledge.Name(rc.Terms.WatchedTag) + " 감시 +" + BossTerms.WatchCost + "%p   ·   " +
                    (risk < 100 ? "감시를 빼면 의심 " + risk + "%" : "감시가 없어도 의심 100%");
            }
            string miss = MissedClock(r);
            if (miss != null) return deal + miss + "   ·   수평 실패";
            if (r.outcome != DealOutcome.Success || r.payoutG <= 0 || !r.countdownRan) return null;
            int difference = r.payoutG - r.sleightG - rc.Round.requiredBars * rc.Round.payoutPerBarG;
            if (rc.Terms.Action.Kind == BossActionKind.RaiseStake && difference > 0)
            {
                string sentence = deal + "담판으로 +" + Money(difference);
                // What remains after full payment includes compressed gold
                // and any stash that wasn't needed for this settlement.
                int gap = difference - rc.FundsG - rc.StashG;
                if (fate == Fate.Paid && rc.Settlement?.fullRepay == true && gap > 0)
                    sentence += "   ·   인상분을 빼면 상환에 " + Money(gap) + " 부족";
                return sentence;
            }
            if (rc.Terms.Action.Kind == BossActionKind.LowerStake && difference < 0)
                return deal + "담판으로 판돈 " + Money(-difference) + " 감소";
            if (rc.Terms.Action.Kind == BossActionKind.ExtendCountdown && difference < 0)
                return deal + "3.3초 버티기   ·   연장 대가 " + Money(-difference);
            if (rc.Terms.Action.Kind == BossActionKind.ShortenCountdown)
                return deal + "담판으로 2.7초 버티기 성사";
            // A standing watch can outlast the dialogue that created it.
            // Use the settled tray and risk, never a hypothetical extra fine.
            ItemTag watch = rc.Terms.WatchedTag;
            if (fate == Fate.Paid && !r.busted && watch != ItemTag.None)
            {
                string result = (r.tags & watch) == 0 ? "회피" : "+" + BossTerms.WatchCost + "%p";
                return deal + BossPledge.Name(watch) + " 감시 " + result +
                    "   ·   의심 " + r.suspicionAfter + "%로 완납";
            }
            return null;
        }
#endif

        // Trace the actual deals, including losses and forfeits. Each act has
        // its own length, so a shortened campaign cannot draw phantom deals.
        void Paths()
        {
            float span = Math.Min(w - 96f, 1392f), x = (w - span) * 0.5f, cx = w * 0.5f;
            float y = h * 0.5f - 423f;
            Fate fate = rc.FinalFate, focus = v.focusFate;
            if (focus < Fate.Paid || focus > Fate.Free) focus = fate;
#if RIGGEDSCALE_COMON
            string bargain = focus == fate ? LastBargain(fate) : null;
#endif
            int mask = v.meta.seenFates | (1 << ((int)fate - 1)), total = 0;
            for (int k = 1; k <= 8; k *= 2) if ((mask & k) != 0) total++;
            g.Box(0f, 0f, w, h, Ink.Hex(0x100B10, 0.88f), Ink.Hex(0x0E080B, 0.98f), 0f, 0f, Black);
            g.Glow(cx, y + 18f, span * 0.64f, 245f, Brass.Fade(0.10f));
            GoldText("거래의 끝", x, y + 61f, 58f, HudAlign.Left, HudFont.Serif, 0f);
            CoinBookButton(cx - 138f, y + 20f);
            g.Text("발견한 결말   " + total + " / 4", x + span, y + 59f, 28f, GoldTop, HudAlign.Right);
            g.Text(rc.Cycle + "회차    /    " + rc.DealNumber + "번째 거래    /    의심 " + rc.Suspicion + "%", x, y + 122f, 22f, Ivory);
            g.Text("금색은 성사   ·   × 는 실패와 포기", x + span, y + 122f, 20f, Muted, HudAlign.Right);
            g.Box(x, y + 153f, span, 1.5f, BrassDim);

            int acts = rc.acts.Length, num = 0;
            float step = span / acts, cy = y + 253f, join = y + 323f;
            float departure = x + (rc.ActIndex + 0.5f) * step;
            Ink chosen = FateColor(fate), track = Ink.Hex(0x595256);
            g.Box(x + step * 0.5f, cy - 2f, span - step, 4f, track);
            if (rc.ActIndex > 0) g.Box(x + step * 0.5f, cy - 2f, step * rc.ActIndex, 4f, Gold);
            for (int a = 0; a < acts; a++)
            {
                float ax = x + (a + 0.5f) * step;
                string name = (a + 1) + "막  " + rc.acts[a].displayName;
                g.Text(name, ax, y + 201f, Fit(name, step - 16f, 24f), a <= rc.ActIndex ? GoldTop : Muted, HudAlign.Center);
                int count = rc.acts[a].rounds.Length;
                for (int i = 0; i < count; i++)
                {
                    float tx = ax + (i - (count - 1) * 0.5f) * Math.Min(36f, (step - 44f) / count);
                    DealOutcome result = rc.PastDeal(++num);
                    bool blast = fate == Fate.Free && num == rc.DealNumber;
                    bool won = result == DealOutcome.Success;
                    bool played = result != DealOutcome.None;
                    Ink dot = blast ? Green : won ? Gold : played ? Red : track;
                    g.Box(tx - 13f, cy - 13f, 26f, 26f, Black, 13f);
                    if (won || blast) g.Box(tx - 8f, cy - 8f, 16f, 16f, dot, 8f);
                    else if (played) g.Text("×", tx, cy - 1f, 28f, dot, HudAlign.Center);
                    else g.Ring(tx, cy, 8f, 3f, dot);
#if RIGGEDSCALE_COMON
                    if (bargain != null && num == rc.DealNumber) g.Ring(tx, cy, 16f, 3f, chosen);
#endif
                }
            }

            float branch = span / 4f, first = x + branch * 0.5f, last = first + branch * 3f;
            float target = first + ((int)fate - 1) * branch;
            g.Box(Math.Min(first, departure), join - 1.5f, Math.Max(last, departure) - Math.Min(first, departure), 3f, track);
            g.Box(departure - 2f, cy + 18f, 4f, join - cy - 16f, chosen);
            g.Box(Math.Min(departure, target) - 2f, join - 2f, Math.Abs(target - departure) + 4f, 4f, chosen);
            for (int i = 1; i <= 4; i++)
            {
                float nx = first + (i - 1) * branch;
                g.Box(nx - 2f, join, 4f, 39f, i == (int)fate ? chosen : track);
                PathNode(i, nx, y + 361f, branch - 16f, (Fate)i, focus, (mask & (1 << (i - 1))) != 0);
            }

            bool known = (mask & (1 << ((int)focus - 1))) != 0;
            string line = FateClue(focus, known), hint = FateHint(focus);
            string heading = known ? FateTitle(focus) : "숨은 결말  0" + (int)focus;
#if RIGGEDSCALE_COMON
            if (bargain != null) heading = bargain;
#endif
            g.Text(heading, cx, y + 536f, Fit(heading, span - 40f, 23f), FateColor(focus), HudAlign.Center);
            g.Text(line, cx, y + 599f, Fit(line, span - 80f, 36f, HudFont.Serif), Ivory, HudAlign.Center, HudFont.Serif);
            g.Text(hint, cx, y + 664f, Fit(hint, span - 40f, 25f), GoldTop, HudAlign.Center);
            g.Box(x, y + 710f, span, 1.5f, BrassDim);
            g.Text("결말을 누르면 조건을 볼 수 있습니다", x, y + 780f, 22f, Muted);
            Button(x + span - 584f, y + 740f, 242f, 80f, "정산으로", Look.Plain, HudAct.CloseRoute, size: 25f);
            string next = v.nextCycle + "회차 시작";
            Button(x + span - 326f, y + 740f, 326f, 80f, next, Look.Gold, HudAct.NewRun, size: 31f);
        }
    }
}
