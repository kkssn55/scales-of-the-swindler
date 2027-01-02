using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>막의 정산, 판의 끝, 진엔딩. 정산은 장부 한 장이 스스로 적히고 도장이 떨어진다. 판이 끝나면 성적과 다음 판의 단추가 바로 나온다.</summary>
    public sealed partial class Hud
    {
        const float EndColumnW = 620f;
        const float LedgerStampAt = 1.45f;              // 장부가 다 적히고 도장이 떨어지는 때

        static readonly Ink PaperTop = Ink.Hex(0xE9DABA), PaperBottom = Ink.Hex(0xC9B28A), PenInk = Ink.Hex(0x2B1B12), PenFaint = Ink.Hex(0x6E563C), PenRed = Ink.Hex(0x9E1F18);

        readonly List<string> endNotes = new List<string>();
        SettlementResult endNotesOf;                    // endNotes가 어느 정산에서 적은 것인가

        DealState endState;                             // 끝 화면이 뜬 뒤의 시간
        float endAge, endClock = -10f;

        /// <summary>
        /// 이 화면이 뜬 뒤의 시간. 런의 시계(StateTime)를 따르고, 그것이 서 있으면 화면이 스스로 잰다.
        /// </summary>
        float EndTime()
        {
            if (endState != rc.State || v.clock - endClock > 1f) endAge = 0f;
            endState = rc.State;
            endClock = v.clock;
            endAge += dt;
            return rc.StateTime > 0f ? rc.StateTime : endAge;
        }

        // ───── 막의 정산 ─────

        void SettlementScreen()
        {
            SettlementResult s = rc.Settlement;
            if (s == null) return;
            float t = EndTime();
            g.Box(0f, 0f, w, h, Black.Fade(0.30f), Black.Fade(0.66f), 0f, 0f, default(Ink));
            float pw = Math.Max(480f, Math.Min(570f, w - EndColumnW - 76f)), gap = Math.Min(44f, w - pw - EndColumnW - 36f), x = (w - pw - gap - EndColumnW) * 0.5f;
            Ledger(s, x, 62f, pw, h - 124f, t);

            if (t < 0.35f) return;
            float rx = x + pw + gap, slide = 1f - V3.Step(0.35f, 0.65f, t), was = g.Alpha(1f - slide);
            if (rc.CanContinueAfterSettlement) NextBoss(rx + slide * 12f, 62f, EndColumnW, h - 124f, t);
            else FinalColumn(s, rx + slide * 12f, 62f, EndColumnW, t);
            g.Alpha(was);
        }

        /// <summary>장부 한 장: 빚, 이자, 낸 돈, 남은 빚, 남은 돈이 차례로 적히고 도장이 떨어진다.</summary>
        void Ledger(SettlementResult s, float x, float y, float pw, float ph, float t)
        {
            float st = t - LedgerStampAt, shake = !v.reduceMotion && st > 0f && st < 0.28f ? V3.Sin(st * 95f) * 8f * (1f - st / 0.28f) : 0f;
            x += shake;
            g.Shadow(x - 2f, y + 8f, pw + 6f, ph + 4f, Black.Fade(0.7f), 6f, 22f);
            g.Box(x, y, pw, ph, PaperTop, PaperBottom, 5f, 1.5f, Ink.Hex(0x7D6443));
            // 줄 친 종이
            for (float ly = y + 118f; ly < y + ph - 20f; ly += 30f) g.Box(x + 24f, ly, pw - 48f, 1f, PenFaint.Fade(0.16f));
            g.Box(x + 40f, y + 14f, 1.5f, ph - 28f, PenRed.Fade(0.35f));

            float l = x + 58f, r = x + pw - 34f, cy = y + 48f;
            g.Text(s.actNumber + "막 정산", l, cy, 40f, PenInk, HudAlign.Left, HudFont.Serif);
            g.Text(rc.boss.displayName, r, cy + 4f, 24f, PenFaint, HudAlign.Right, HudFont.Serif);
            g.Box(l, y + 82f, r - l, 2.5f, PenInk.Fade(0.8f));

            // 외상이 남아 있으면 한 줄이 더 들어간다
            int lines = s.tabG > 0 ? 5 : 4;
            float row = 62f * 4f / lines, ry = y + 122f;
            LedgerRow("빚", s.debtBeforeG, 0, "", l, r, ry, 27f, PenInk, t - 0.10f);
            LedgerRow("이자 ×" + F2(1f + rc.rules.compoundPercent / 100f), s.debtWithInterestG, s.debtBeforeG, "", l, r, ry + row, 27f, PenRed, t - 0.35f);
            string due = s.fullRepay ? "전액 상환" : "의무 상환 " + rc.rules.mandatoryPercent + "%";
            LedgerRow(due, s.mandatoryG - s.tabG, 0, s.paid ? "-" : "", l, r, ry + row * 2f, 27f, PenInk, t - 0.65f);
            if (s.tabG > 0) LedgerRow(s.paid ? "밀린 외상" : "빚에 얹힌 외상", s.tabG, 0, s.paid ? "-" : "+", l, r, ry + row * 3f, 27f, PenRed, t - 0.80f);
            float line = V3.Step(0.90f, 1.05f, t);
            g.Box(l, ry + row * (lines - 1.5f), (r - l) * line, 2f, PenInk.Fade(0.8f));
            LedgerRow("남은 빚", s.remainingDebtG, s.debtWithInterestG, "", l, r, ry + row * (lines - 1), 38f, s.remainingDebtG > 0 ? PenRed : PenInk, t - 0.95f);
            LedgerRow(s.fromStashG > 0 ? "빼돌린 돈에서 메움" : "남은 현금", s.fromStashG > 0 ? s.fromStashG : s.cashAfterG, 0, s.fromStashG > 0 ? "-" : "", l, r, ry + row * lines, 27f, PenInk, t - 1.20f);

            // 도장
            float sy = ry + row * lines + (s.final ? 160f : 108f), stamp = s.final ? 112f : 78f;
            if (st > 0f)
            {
                float cx = x + pw * 0.60f, burst = 1f - V3.Step(0f, 0.5f, st);
                if (s.paid) g.Glow(cx, sy, 260f, 120f, Gold.Fade(0.20f + 0.6f * burst));
                LedgerStamp(s.paid ? "상환" : "연체", cx, sy, stamp, s.paid ? Ink.Hex(0xB97A12) : Ink.Hex(0xB3231B), s.paid ? -8f : 7f, st);
            }

            // 도장 밑: 연체의 값과 의심
            float ny = sy + stamp + 26f, was = g.Alpha(g.AlphaNow * V3.Step(LedgerStampAt + 0.15f, LedgerStampAt + 0.40f, t));
            if (!s.paid && s.curse != null)
            {
                g.Text("연체 " + s.overdueCount + "번. " + s.curse, l, ny, 23f, PenRed);
                ny += 32f;
                string curse = rc.CurseShakyHand && s.overdueCount >= 2 ? "놓는 시간이 " + (int)rc.rules.shakyHandLimitSec + "초뿐이다" : "저울이 " + F1(rc.rules.rustyAxisInertiaMul) + "배 굼뜨게 움직인다";
                g.Text(curse + ". 판이 끝날 때까지 남는다", l, ny, Fit(curse + ". 판이 끝날 때까지 남는다", r - l, 18f), PenInk);
                ny += 30f;
                int last = rc.rules.overdueRunOverAt;
                g.Text(last - s.overdueCount == 1 ? "한 번 더 못 내면 판이 끝난다" : last + "번 못 내면 판이 끝난다", l, ny, 18f, PenInk);
                ny += 40f;
            }
            else if (s.paid && !s.final)
            {
                g.Text("제때 냈다. 저주는 없다", l, ny, 20f, PenFaint);
                ny += 40f;
            }
            if (rc.CanContinueAfterSettlement)
            {
                float k = V3.Step(LedgerStampAt + 0.25f, LedgerStampAt + 0.75f, t), now = s.suspicionBefore + (s.suspicionAfter - s.suspicionBefore) * k;
                g.Text("의심", l, ny + 6f, 23f, PenInk, HudAlign.Left, HudFont.Serif);
                g.Text(s.suspicionBefore + "% → " + (int)Math.Round(now) + "%", l + 66f, ny + 6f, 26f, PenInk);
                g.Text("절반만 넘어간다", r, ny + 6f, 17f, PenFaint, HudAlign.Right);
            }
            g.Alpha(was);
        }

        /// <summary>장부의 한 줄: 글이 먼저 적히고 수가 from에서 to까지 올라간다.</summary>
        void LedgerRow(string label, int to, int from, string sign, float l, float r, float y, float size, Ink color, float t)
        {
            if (t <= 0f) return;
            float k = V3.Step(0f, 0.12f, t), run = V3.Step(0.04f, 0.38f, t), was = g.Alpha(g.AlphaNow * k);
            g.Text(label, l + (1f - k) * -14f, y, size * 0.92f, PenInk, HudAlign.Left, HudFont.Serif);
            g.Bend(t < 0.5f ? 1f + 0.06f * V3.Sin(V3.Clamp01((t - 0.36f) / 0.14f) * 3.1416f) : 1f, 0f, r, y);
            g.Text(sign + Money((int)Math.Round(from + (to - from) * (double)run)), r, y, size, color, HudAlign.Right, HudFont.Black);
            g.Straight();
            g.Alpha(was);
        }

        /// <summary>종이에 찍힌 도장: 테 두 겹에 글자. 종이가 비친다.</summary>
        void LedgerStamp(string word, float cx, float cy, float size, Ink color, float turn, float t)
        {
            float bw = HudFonts.Width(HudFont.Black, word, size) + size * 0.7f, bh = size * 1.45f;
            g.Bend(1f + 1.4f * (1f - V3.Step(0f, 0.09f, t)) + (t < 0.2f ? 0.05f * V3.Sin(V3.Clamp01((t - 0.09f) / 0.11f) * 3.1416f) : 0f), turn, cx, cy);
            g.Box(cx - bw * 0.5f, cy - bh * 0.5f, bw, bh, color.Fade(0.10f), color.Fade(0.16f), 12f, 7f, color.Fade(0.92f));
            g.Box(cx - bw * 0.5f + 12f, cy - bh * 0.5f + 12f, bw - 24f, bh - 24f, default(Ink), default(Ink), 6f, 2f, color.Fade(0.8f));
            g.Text(word, cx, cy, size, color, HudAlign.Center, HudFont.Black);
            g.Straight();
        }

        /// <summary>다음 보스: 이름, 이 보스만의 규칙, 감찰관 경고, 큰 단추.</summary>
        void NextBoss(float x, float y, float pw, float ph, float t)
        {
            BossDef next = rc.acts[rc.ActIndex + 1];
            if (endNotesOf != rc.Settlement)
            {
                endNotes.Clear();
                AboutBoss(next, rc.rules, endNotes, rc);
                endNotesOf = rc.Settlement;
            }
            bool inspector = rc.InspectorDueThisAct;
            const float bh = 88f, warnH = 126f;
            float top = ph - bh - 20f - (inspector ? warnH + 16f : 0f);
            Panel(x, y, pw, top);
            g.Text("다음 보스", x + 28f, y + 36f, 19f, Muted);
            g.Text((rc.ActIndex + 2) + "막", x + pw - 28f, y + 36f, 19f, Muted, HudAlign.Right);
            g.Glow(x + 170f, y + 88f, 260f, 70f, Gold.Fade(0.12f));
            GoldText(next.displayName, x + 28f, y + 88f, 60f, HudAlign.Left, HudFont.Serif, 0f);
            RoundDef first = next.rounds[0];
            int expected = rc.NextPromisedGold;
            string firstDeal = expected == first.requiredBars * first.payoutPerBarG
                ? "첫 거래: 금괴 " + first.requiredBars + "개, 하나에 " + Money(first.payoutPerBarG)
                : "첫 거래   금괴 " + first.requiredBars + "개   ·   보스 조건 적용 " + Money(expected);
            g.Text(firstDeal, x + 30f, y + 142f, Fit(firstDeal, pw - 60f, 20f), Ivory);
            g.Box(x + 28f, y + 168f, pw - 56f, 1f, Brass.Fade(0.6f));
            const float dueH = 74f;
            float room = top - 184f - dueH, gap = Math.Min(54f, room / Math.Max(1, endNotes.Count)), ly = y + 176f + gap * 0.5f, size = gap > 46f ? 24f : 21f;
            for (int i = 0; i < endNotes.Count; i++, ly += gap)
            {
                float k = V3.Step(0.55f + i * 0.07f, 0.75f + i * 0.07f, t), was = g.Alpha(g.AlphaNow * k);
                g.Ring(x + 36f, ly, 4f, 4f, Gold);
                g.Text(endNotes[i], x + 54f + (1f - k) * 14f, ly, Fit(endNotes[i], pw - 82f, size), Ivory);
                g.Alpha(was);
            }
            // 다음 막이 끝날 때 낼 돈: 남은 빚에 이자를 붙이고, 마지막 보스는 전부 받는다
            int grown = rc.DebtG + RiggedScale.Core.Money.CeilPercent(rc.DebtG, rc.rules.compoundPercent), due = next.fullRepay ? grown : RiggedScale.Core.Money.CeilPercent(grown, rc.rules.mandatoryPercent);
            float dy = y + top - dueH;
            g.Box(x + 28f, dy, pw - 56f, 1f, Brass.Fade(0.6f));
            g.Text(next.fullRepay ? "막이 끝나면 갚을 빚 전부" : "막이 끝나면 낼 돈", x + 30f, dy + dueH * 0.5f, 20f, Muted);
            GoldText(Money(due), x + pw - 28f, dy + dueH * 0.5f, 38f, HudAlign.Right, HudFont.Black, 0f);
            if (inspector)
            {
                float wy = y + top + 16f, beat = WearFx.Pulse(v.clock);
                g.Shadow(x - 2f, wy, pw + 4f, warnH, Red.Fade(0.20f + 0.20f * beat), 12f, 18f);
                g.Box(x, wy, pw, warnH, Ink.Hex(0x4A1210, 0.94f), Ink.Hex(0x220707, 0.96f), 12f, 2f, Red.Fade(0.7f + 0.3f * beat));
                int known = rc.InspectorKnownMask;
                g.Text("감찰관이 온다", x + 26f, wy + 32f, 28f, Ink.Hex(0xFFC4B0), Red, HudAlign.Left, HudFont.Black, 0f, Black, 2f);
                g.Text("넘어가면 정리 " + (int)rc.rules.searchTidySec + "초 뒤에 가방 두 줄을 연다", x + 26f, wy + 68f, 19f, Ivory);
                string lines = known == 0 ? "어느 줄인지 모른다" : "아는 줄: " + LineNames(known) + (RunController.CountLines(known) < 2 ? ". 한 줄은 모른다" : "");
                g.Text(lines, x + 26f, wy + 98f, 19f, known == 0 ? Muted : Gold);
            }
            Button(x, y + ph - bh, pw, bh, "다음 보스에게", Look.Gold, HudAct.Continue, key: "Space", size: 38f);
            g.Text("가는 길에 장물아비를 거친다", x + pw * 0.5f, y + ph + 24f, 16f, Muted, HudAlign.Center);
        }

        /// <summary>아직 만나지 않은 보스가 어떤 자인가. 만난 뒤에는 ItemText.BossNotes가 자세히 적는다. rc가 있으면 지금 얕보이는 만큼으로 적는다.</summary>
        public static void AboutBoss(BossDef b, RunRules rules, List<string> to, RunController rc = null)
        {
            int percent = rc != null && rc.boss == b ? rc.SuspicionPercent : b.suspicionMulPercent;
            if (b.env == EnvKind.Basement) to.Add("지하실이다. 전차가 지나가면 저울이 떨린다");
            if (b.env == EnvKind.Ship) to.Add("밀수선이다. 파도에 바닥이 기운다");
            if (b.noExposure) to.Add("앞을 못 본다. 노출은 안 따진다");
            if (b.forgeryTapAdd > 0) to.Add("1.2초에 두드린 위조품마다 의심 +" + Raised(b.forgeryTapAdd, percent));
            if (b.collapseAdd > 0) to.Add("저울이 무너지면 의심 +" + Raised(rc != null ? rc.FailAddNow(b, true) : b.collapseAdd, percent));
            if (b.swingAdd > 0) to.Add((int)b.swingLimitDeg + "° 넘게 흔들리면 성사해도 의심 +" + Raised(b.swingAdd, percent));
            if (b.exposedForgeryAdd > 0) to.Add("노출된 위조품은 하나에 의심 +" + Raised(b.exposedForgeryAdd, percent));
            if (b.voidOnExposedContraband) to.Add("밀수품이 보이면 바로 파기한다");
            if (percent != 100) to.Add("의심이 " + F1(percent / 100f) + "배로 오른다");
            if (b.rewindAdd > 0) to.Add("되감기를 쓰면 의심 +" + Raised(b.rewindAdd, percent));
            if (b.lv1SuspicionAdd > UsualRepeat) to.Add("같은 수를 이어 쓰면 의심 +" + Raised(rc != null ? rc.RepeatAddNow(b) : b.lv1SuspicionAdd, percent));
            CounterDef c = b.counter;
            if (c.kind == CounterKind.SealTopTwoTags) to.Add("네가 가장 많이 쓴 수 " + c.sealCount + "가지를 처음부터 봉인한다");
            else if (ItemText.Counter(c.kind).Length > 0) to.Add(ItemText.TagName(c.triggerTag) + " " + b.lv2UsesInAct + "번이면 " + Josa(ItemText.Counter(c.kind), "을", "를") + " 꺼낸다");
            if (b.fullRepay) to.Add("마지막이다. 빚을 한 번에 다 갚아야 한다");
        }

        /// <summary>보통의 보스가 이어 쓴 수에 올리는 의심. 이보다 무거운 보스만 따로 알린다.</summary>
        internal static readonly int UsualRepeat = new BossDef().lv1SuspicionAdd;

        static int Raised(int add, int percent) { return percent == 100 ? add : RiggedScale.Core.Money.CeilPercent(add, percent); }

        /// <summary>다음 막이 없는 정산: 다 갚았거나, 데모의 끝이거나, 못 갚아서 끝났다.</summary>
        void FinalColumn(SettlementResult s, float x, float y, float cw, float t)
        {
            float cx = x + cw * 0.5f, tt = t - 0.45f;
            string title = s.demoEnd ? "데모는 여기까지다" : s.runOver ? "판이 끝났다" : "빚을 다 갚았다!";
            if (tt > 0f)
            {
                g.Bend(RewardShow.Pop(tt), 0f, cx, y + 36f);
                if (s.runOver) g.Text(title, cx, y + 36f, 68f, Ink.Hex(0xFFC4B0), Ink.Hex(0xD0322A), HudAlign.Center, HudFont.Black, 5f, Black.Fade(0.92f), 4f);
                else { g.Glow(cx, y + 36f, 360f, 90f, Gold.Fade(0.20f + 0.4f * (1f - V3.Step(0f, 0.6f, tt)))); GoldText(title, cx, y + 36f, 68f, HudAlign.Center); }
                g.Straight();
            }
            float ly = y + 98f;
            if (s.runOver) { Caption(rc.RunOverReason ?? "", cx, ly, 24f); ly += 40f; }
            if (s.demoEnd)
            {
                if (s.cleared) { Caption("이번 빚은 갚았다. 시드를 바꿔 *몇 번이든* 다시 할 수 있다", cx, ly, 21f); ly += 34f; }
                else if (!s.runOver) { Caption("데모는 시드를 바꿔 *몇 번이든* 다시 할 수 있다", cx, ly, 21f); ly += 34f; }
                Caption("*풀버전*: 5막 20거래, 보스 5명, 소품 30종, 드릴 속 파내기,", cx, ly, 19f);
                Caption("지하실과 밀수선, 직군 3종과 감찰관, 진엔딩", cx, ly + 28f, 19f);
                ly += 62f;
            }
            else if (s.cleared)
            {
                string clear = rc.Cycle + "회차를 깼다";
#if RIGGEDSCALE_COMON
                if (rc.Result != null && rc.Result.committed && rc.Result.outcome == DealOutcome.Success &&
                    rc.Terms.StakePercent != 100)
                    clear += "   ·   마지막 판돈 " + (rc.Terms.StakePercent > 100 ? "+" : "") +
                        (rc.Terms.StakePercent - 100) + "%   ·   지급 " + Money(rc.Result.payoutG);
#endif
                Caption(clear, cx, ly, 24f);
                string next = NextCycleNews();
                if (next.Length > 0) { Caption(next, cx, ly + 36f, 22f); ly += 36f; }
                ly += 40f;
            }
            RunCard(cx, ly, cw, t - 0.35f, h - 18f);
        }

        /// <summary>깬 회차가 여는 것.</summary>
        string NextCycleNews()
        {
            if (rc.acts.Length <= 1) return "";
            if (rc.Cycle == 1) return "*2회차*와 *직군 3종*이 열렸다";
            if (rc.Cycle == 2) return rc.InspectorPasses >= rc.rules.inspectorActs.Length ? "*3회차*가 열렸다" : "감찰관을 *두 번 통과*해야 3회차가 열린다";
            return "";
        }

        // ───── 판이 끝났다 ─────

        bool BustedWithBreakage => !rc.Arrested && rc.LastSearch?.busted != true &&
            rc.Result?.busted == true && rc.Result.committed && rc.Result.brokenCount > 0 && rc.boss.breakAdd > 0;

        void RunOverScreen()
        {
            float t = EndTime(), cx = w * 0.5f;
            g.Box(0f, 0f, w, h, Black.Fade(0.52f), Black.Fade(0.78f), 0f, 0f, default(Ink));
            string word = rc.Arrested ? "체포됐다!" : "들통났다!";
            float shake = !v.reduceMotion && t < 0.35f ? V3.Sin(t * 90f) * 9f * (1f - t / 0.35f) : 0f;
            g.Glow(cx, 92f, 460f, 120f, Red.Fade(0.12f + 0.35f * (1f - V3.Step(0f, 0.7f, t))));
            g.Bend(RewardShow.Pop(t), 0f, cx, 88f);
            g.Text(word, cx + shake, 88f, 104f, Ink.Hex(0xFFC4B0), Ink.Hex(0xD0322A), HudAlign.Center, HudFont.Black, 6f, Black.Fade(0.92f), 5f);
            g.Straight();
            string reason = rc.RunOverReason ?? "";
            if (BustedWithBreakage)
            {
                var r = rc.Result;
                string broken = r.brokenNames.Count == 1 ? r.brokenNames[0] : "소품 " + r.brokenCount + "개";
                string outcome = r.outcome == DealOutcome.Success ? "저울 통과" : ItemText.Outcome(r.outcome);
                reason = outcome + "   ·   " + broken + " 파손   ·   의심 100%";
            }
#if RIGGEDSCALE_COMON
            // A successful balance may still end the run before the usual receipt.
            // Show the flat surcharge even when the gauge was clamped at 100.
            if (!rc.Arrested && rc.Result != null && rc.Result.committed && rc.Result.busted &&
                (rc.Result.tags & rc.Terms.WatchedTag) != 0)
                reason = "의심 100%   ·   " + BossPledge.Name(rc.Terms.WatchedTag) + " 감시 +" +
                    BossTerms.WatchCost + " 포함";
#endif
            Caption(reason, cx, 166f, 25f);
            RunCard(cx, 200f, 880f, t - 0.15f, h - 18f);
            ReplayButtons();
        }

        const float ReplayTopInset = 108f, ReplayWidth = 176f;
        float RunButtonTop(float bottom) => bottom - (v.demo ? 0f : ChoiceH + 14f) - 78f;
        // In the demo the replay buttons may start above the restart row.
        float RunOverCaptionBottom => Math.Min(RunButtonTop(h - 18f), h - ReplayTopInset) - 12f;

        /// <summary>마지막 거래를 다시 보는 조용한 단추 둘.</summary>
        void ReplayButtons()
        {
            if (!v.canReplay) return;
            if (!v.fileExport)
            {
                Button(Edge, h - 88f, ReplayWidth, 72f, "15초 다시 보기", Look.Quiet, HudAct.Replay, size: 21f);
                return;
            }
            Button(Edge, h - ReplayTopInset, ReplayWidth, 42f, "15초 다시 보기", Look.Quiet, HudAct.Replay, size: 16f);
            Button(Edge, h - 58f, ReplayWidth, 42f, v.exporting ? "저장 중" : "내보내기", Look.Quiet, HudAct.Export, !v.exporting, size: 16f);
        }

        /// <summary>한 판의 성적과 다음 판의 단추: 칭호, 큰 수 넷, 작은 수 한 줄, 아쉬웠던 것, 단추, 회차와 직군. y부터 bottom까지 쓴다.</summary>
        void RunCard(float cx, float y, float cw, float t, float bottom)
        {
            RunSummary sum = rc.Summary;
            float x = cx - cw * 0.5f, by = RunButtonTop(bottom);
            float space = by - y, k = V3.Clamp((space - 285f) / 85f, 0f, 1.7f);         // 자리가 모자라면 줄 사이를 좁힌다
            int points = sum.points;
            // 끝난 판은 기록이 먼저 적힌다: 가장 높은 점수와 같으면 이 판이 세운 것이다
            bool bestPoints = points > 0 && points >= v.meta.bestPoints, bestStreak = sum.bestStreak >= 2 && sum.bestStreak >= v.meta.bestStreak;

            // 칭호가 찍힌다
            float ry = y + 34f + 16f * k, rt = t - 0.20f, rs = 50f + 18f * k;
            string rank = sum.Rank(rc.RunCleared);
            if (rt > 0f)
            {
                float burst = 1f - V3.Step(0f, 0.6f, rt);
                g.Glow(cx, ry, 330f, 70f, Gold.Fade(0.12f + 0.5f * burst));
                g.Bend(RewardShow.Pop(rt), 0f, cx, ry);
                GoldText(rank, cx, ry, rs, HudAlign.Center);
                g.Straight();
            }

            // 큰 수 넷
            float ty = ry + 42f + 14f * k, th = 78f + 18f * k, tw = (cw - 36f) / 4f;
            EndTile(0, "점수", Num(Counted(points, t, 0)), bestPoints, x, ty, tw, th, t);
            EndTile(1, "챙긴 돈", Money(Counted(sum.totalPayoutG, t, 1)), false, x + (tw + 12f), ty, tw, th, t);
            EndTile(2, "가장 긴 기세", sum.bestStreak > 0 ? "×" + Counted(sum.bestStreak, t, 2) : "-", bestStreak, x + (tw + 12f) * 2f, ty, tw, th, t);
            EndTile(3, "성사", Counted(sum.wins, t, 3) + " / " + sum.deals, false, x + (tw + 12f) * 3f, ty, tw, th, t);

            // Leave a full subtitle row below the last hint on the caught card.
            // Keep the same spacing when the voice ends so the score never jumps.
            float detailSpace = rc.State == DealState.RunOver ? 0f : k;
            float ly = ty + th + 20f + 8f * detailSpace, gap = 25f + 6f * detailSpace, was = g.Alpha(g.AlphaNow * V3.Step(0.65f, 0.9f, t));
            int found = Combos.CountOf((Combo)v.meta.combos | rc.KnownCombos);
            string small = (sum.wins > 0 ? "가장 큰 거래 " + Money(sum.bestPayoutG) + "  ·  속인 무게 " + F1(sum.swindledKg) + "kg  ·  " : "") + "찾은 수법 " + found + "/" + Combos.Count + (sum.combosFound > 0 ? " (이번에 " + sum.combosFound + ")" : "")
                + (rc.StashG > 0 ? "  ·  빼돌린 돈 " + Money(rc.StashG) : "");
            g.Text(small, cx, ly, Fit(small, cw, 18f), Ivory, Ivory, HudAlign.Center, HudFont.Sans, 2.5f, Black.Fade(0.85f), 0f);
            ly += gap;
            string grades = GradeLine(sum);
            if (grades.Length > 0) { g.Text(grades, cx, ly, Fit(grades, cw, 17f), Muted, Muted, HudAlign.Center, HudFont.Sans, 2.5f, Black.Fade(0.85f), 0f); ly += gap; }
            string close = CloseCall(sum);
            if (close.Length > 0 && ly < by - 26f) { Caption(close, cx, ly + 3f, 21f); ly += gap + 3f; }
            string hint = NextTrick();
            if (!v.demo && hint.Length > 0 && ly < by - 26f) Caption(hint, cx, ly + 3f, 19f);
            g.Alpha(was);

            // 다시 하는 단추
            // At 4:3 the demo places restart and replay on the same row.
            float buttonW = v.demo && rc.State == DealState.RunOver
                ? Math.Min(cw, w - 2f * (Edge + ReplayWidth + 12f)) : cw;
            EndButtons(cx - buttonW * 0.5f, by, buttonW);
            NewRunChoice(cx, by + 84f);
        }

        void EndButtons(float x, float y, float cw)
        {
            bool paths = !v.demo && rc.FinalFate != Fate.None;
            float bw = cw * (paths ? 0.40f : 0.58f);
            float sw = paths ? (cw - bw - 24f) * 0.5f : cw - bw - 12f;
            Button(x, y, bw, 70f, "다시 한 판", Look.Gold, HudAct.NewRun, key: "Space", size: paths ? 25f : 32f);
            Button(x + bw + 12f, y, sw, 70f, "같은 판으로", Look.Plain, HudAct.SameSeed, size: 22f);
            if (paths) Button(x + cw - sw, y, sw, 70f, "결말 지도", Look.Plain, HudAct.Route, size: 23f);
        }

        static int Counted(int to, float t, int index) { return (int)Math.Round(to * (double)V3.Step(0.35f + index * 0.08f, 0.95f + index * 0.08f, t)); }

        void EndTile(int index, string label, string value, bool record, float x, float y, float tw, float th, float t)
        {
            float it = t - 0.28f - index * 0.07f;
            if (it <= 0f) return;
            g.Bend(RewardShow.Pop(it), 0f, x + tw * 0.5f, y + th * 0.5f);
            Panel(x, y, tw, th, 10f, false);
            g.Text(label, x + tw * 0.5f, y + 20f, 15f, Muted, HudAlign.Center);
            float size = Fit(value, tw - 20f, 38f, HudFont.Black);
            g.Text(value, x + tw * 0.5f, y + 20f + (th - 20f) * 0.5f, size, record ? GoldTop : Ivory, record ? GoldBottom : Ink.Hex(0xE0CBA0), HudAlign.Center, HudFont.Black, 0f, Black, 2f);
            g.Straight();
            float nt = t - 1.05f - index * 0.06f;
            if (!record || nt <= 0f) return;
            g.Bend(RewardShow.Pop(nt), -7f, x + tw - 26f, y - 7f);
            if (nt < 0.4f) g.Glow(x + tw - 26f, y - 7f, 70f, 36f, Gold.Fade(0.7f * (1f - nt / 0.4f)));
            g.Box(x + tw - 62f, y - 21f, 72f, 27f, Ink.Hex(0xFFD465), Ink.Hex(0xD98A20), 6f, 1.5f, Ink.Hex(0xFFF0B8));
            g.Text("신기록", x + tw - 26f, y - 7f, 17f, Ink.Hex(0x2A1405), HudAlign.Center);
            g.Straight();
        }

        /// <summary>등급마다 몇 번: "완벽한 사기 ×2 · 감쪽같아 ×1".</summary>
        static string GradeLine(RunSummary sum)
        {
            string s = "";
            for (int i = sum.grades.Length - 1; i > 0; i--)
                if (sum.grades[i] > 0) s += (s.Length > 0 ? "  ·  " : "") + RewardText.Grade((DealGrade)i).Replace("!", "") + " ×" + sum.grades[i];
            return s;
        }

        /// <summary>무엇이 아쉬웠나: 모자란 돈이나 다음 칭호까지 남은 점수.</summary>
        string CloseCall(RunSummary sum)
        {
            SettlementResult s = rc.State == DealState.ActSettlement ? rc.Settlement : null;
            if (s != null && s.runOver)
            {
                int lack = s.mandatoryG - rc.FundsG - rc.StashG;
                if (lack > 0) return "빚까지 *" + Money(lack) + "* 모자랐다";
            }
            if (rc.RunCleared) return "";
            // 칭호가 바뀌는 점수 (RunSummary.Rank)
            int next = 0;
            for (int i = RunSummary.RankAt.Length - 1; i >= 0; i--) if (sum.points < RunSummary.RankAt[i]) next = RunSummary.RankAt[i];
            if (next > 0) return "다음 칭호까지 *" + (next - sum.points) + "점*";
            return v.meta.bestPoints > sum.points ? "최고 기록까지 *" + (v.meta.bestPoints - sum.points) + "점*" : "";
        }

        /// <summary>아직 못 찾은 수법 하나의 귀띔. 판마다 다른 것을 보여 준다.</summary>
        string NextTrick()
        {
            Combo known = (Combo)v.meta.combos | rc.KnownCombos;
            for (int i = 0; i < Combos.Count; i++)
            {
                Combo one = Combos.At((i + rc.Summary.deals * 5 + rc.Summary.points) % Combos.Count);
                if ((known & one) == 0) return "못 찾은 수법: *" + Combos.Hint(one) + "*";
            }
            return "";
        }

        // ───── 새 판의 회차와 직군 ─────

        const float ChoiceH = 146f;

        /// <summary>
        /// 새 판에서 고를 회차와 직군. cx는 가운데, y는 위. 폭 620, 높이 146. 잠긴 것은 여는 법을 적는다. 데모에는 없다.
        /// 일시정지 화면도 이것을 쓴다.
        /// </summary>
        void NewRunChoice(float cx, float y)
        {
            if (v.demo) return;
            const float label = 56f, gap = 8f, ch = 69f;
            float x = cx - EndColumnW * 0.5f, room = EndColumnW - label;
            int highest = v.openAll ? 3 : v.meta.HighestCycle;
            bool jobs = v.openAll || v.meta.JobsUnlocked;
            g.Text("회차", x, y + ch * 0.5f, 17f, Muted, Muted, HudAlign.Left, HudFont.Sans, 2f, Black.Fade(0.8f), 0f);
            float cw = (room - gap * 2f) / 3f;
            for (int c = 1; c <= 3; c++)
            {
                bool open = c <= highest;
                string about = !open ? (c == 2 ? "빚을 다 갚으면 열린다" : "감찰관 두 번 통과") : c == 1 ? "다섯 보스와 빚" : c == 2 ? "감찰관이 온다" : "진엔딩이 있다";
                string why = c == 2 ? "1회차에서 빚을 다 갚으면 열린다" : "2회차에서 감찰관을 두 번 통과하고 빚을 다 갚으면 열린다";
                ChoiceCard(c == 1 ? "1회차" : c == 2 ? "2회차" : "3회차", about, x + label + (c - 1) * (cw + gap), y, cw, ch, HudAct.Cycle, c, v.nextCycle == c, open, open ? "" : why);
            }
            y += ch + gap;
            g.Text("직군", x, y + ch * 0.5f, 17f, Muted, Muted, HudAlign.Left, HudFont.Sans, 2f, Black.Fade(0.8f), 0f);
            float jw = (room - gap * 3f) / 4f;
            for (int k = 0; k < 4; k++)
            {
                var job = (JobKind)k;
                bool open = jobs || job == JobKind.None;
                string about = !open ? "1회차를 깨면" : job == JobKind.Watchmaker ? F1(rc.rules.watchSteps * ScaleGeometry.Dt) + "초 승부" : job == JobKind.GraveRobber ? "하나를 던진다" : job == JobKind.Arsonist ? "하나를 태운다" : "맨손으로";
                ChoiceCard(job == JobKind.None ? "직군 없음" : ItemText.Job(job), about, x + label + k * (jw + gap), y, jw, ch, HudAct.Job, k, v.nextJob == job, open, open ? "" : "직군은 1회차에서 빚을 다 갚으면 열린다");
            }
        }

        /// <summary>고르는 작은 카드. 고른 것은 금테, 잠긴 것은 어둡다.</summary>
        void ChoiceCard(string name, string about, float x, float y, float cw, float ch, HudAct act, int a, bool picked, bool open, string why)
        {
            var hit = new HudHit { x = x, y = y, w = cw, h = ch, act = act, a = a, on = open, why = why };
            g.Hit(hit);
            bool over = open && hot.Same(hit);
            picked = picked && open;
            if (picked) g.Glow(x + cw * 0.5f, y + ch * 0.5f, cw * 0.7f, ch * 0.9f, Gold.Fade(0.16f));
            Ink top = picked ? Ink.Hex(0x5E431F, 0.95f) : open ? Ink.Hex(0x33231F, 0.90f) : Ink.Hex(0x1E1717, 0.80f), bottom = picked ? Ink.Hex(0x2E1D10, 0.97f) : open ? Ink.Hex(0x1B1213, 0.94f) : Ink.Hex(0x120D0E, 0.85f);
            if (over) { top = top.Light(1.25f); bottom = bottom.Light(1.25f); }
            g.Box(x, y, cw, ch, top, bottom, 9f, picked ? 2.2f : 1.3f, picked ? Gold : over ? Brass : BrassDim.Fade(open ? 0.9f : 0.5f));
            g.Text(name, x + cw * 0.5f, y + ch * 0.36f, Fit(name, cw - 14f, 19f), picked ? Gold : open ? Ivory : Faint, HudAlign.Center);
            g.Text(about, x + cw * 0.5f, y + ch * 0.72f, Fit(about, cw - 12f, 14f), open ? Muted : Faint, HudAlign.Center);
        }

        // ───── 진엔딩 ─────

        void EndingScreen()
        {
            float t = rc.EndingTime, cx = w * 0.5f;
            RunRules rules = rc.rules;
            if (rc.Ending != EndingPhase.Card)
            {
                // 영화처럼 위아래가 닫힌다. 말은 짧게
                float bar = 74f * V3.Step(0f, 0.5f, t);
                g.Box(0f, 0f, w, bar, Black);
                g.Box(0f, h - bar, w, bar, Black);
                float from = rc.Ending == EndingPhase.Drop ? 0f : rc.Ending == EndingPhase.Blast ? rules.endingBlastSec : rules.endingRetreatSec, pt = t - from;
                string say = rc.Ending == EndingPhase.Drop ? "*접시*가 떨어진다" : rc.Ending == EndingPhase.Blast ? "*기폭!*" : "*악마의 손*이 물러난다";
                float size = rc.Ending == EndingPhase.Blast ? 72f : 42f, y = h - 138f;
                g.Bend(RewardShow.Pop(pt), 0f, cx, y);
                Caption(say, cx, y, size);
                g.Straight();
            }
            else EndingCard(t - rules.endingCardSec, cx);
            float flash = v.reduceMotion ? 0f : EndingPlan.FlashAlpha(t, rules.endingBlastSec);
            if (flash > 0f) g.Box(0f, 0f, w, h, PureWhite.Fade(flash));
        }

        /// <summary>마지막 자막: 금빛 제목, 점수, 다음 판.</summary>
        void EndingCard(float t, float cx)
        {
            float dark = V3.Step(0f, 0.7f, t);
            g.Box(0f, 0f, w, h, Black.Fade(0.62f * dark), Black.Fade(0.86f * dark), 0f, 0f, default(Ink));
            g.Box(0f, 0f, w, 74f * (1f - dark), Black);
            g.Box(0f, h - 74f * (1f - dark), w, 74f, Black);
            float was = g.Alpha(V3.Step(0.15f, 0.9f, t));
            g.Glow(cx, 226f, 620f, 130f, Gold.Fade(0.16f));
            g.Text("진엔딩", cx, 142f, 24f, Muted, HudAlign.Center, HudFont.Serif);
            const string title = "빚 장부는 재가 됐다.";
            // 제목은 아주 천천히 다가온다
            g.Bend(1f + 0.05f * V3.Step(0f, 6f, t), 0f, cx, 226f);
            GoldText(title, cx, 226f, Fit(title, w - 120f, 92f, HudFont.Serif), HudAlign.Center, HudFont.Serif, 0f);
            g.Straight();
            float line = V3.Step(0.6f, 1.4f, t) * 250f;
            g.Box(cx - line, 296f, line * 2f, 1.5f, Brass);
            g.Alpha(V3.Step(0.8f, 1.2f, t));
            g.Text("마지막 점수", cx, 340f, 20f, Muted, HudAlign.Center);
            GoldText(Money((int)Math.Round(rc.EndingScoreG * (double)V3.Step(0.9f, 1.9f, t))), cx, 402f, 76f, HudAlign.Center);
            g.Text(rc.StashG > 0 ? "가방의 현금과 압축 금괴, 빼돌린 돈 " + Money(rc.StashG) : "가방의 현금과 압축 금괴", cx, 458f, 17f, Muted, HudAlign.Center);
            RunSummary sum = rc.Summary;
            string run = sum.wins == 0 ? "" : "성사 " + sum.wins + " / " + sum.deals + "  ·  점수 " + Num(sum.points) + "  ·  가장 긴 기세 ×" + sum.bestStreak + "  ·  속인 무게 " + F1(sum.swindledKg) + "kg";
            g.Text(run, cx, 506f, 18f, Ivory, HudAlign.Center);
            g.Alpha(V3.Step(0.3f, 0.7f, t));
            float x = cx - EndColumnW * 0.5f, by = h - 18f - ChoiceH - 14f - 78f;
            EndButtons(x, by, EndColumnW);
            NewRunChoice(cx, by + 84f);
            ReplayButtons();
            g.Alpha(was);
        }
    }
}
