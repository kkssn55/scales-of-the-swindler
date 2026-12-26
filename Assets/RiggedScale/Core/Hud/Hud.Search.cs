using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 가방 수색. 정리 15초: 가운데에 가방 세 줄, 왼쪽에 지금 열면 벌어질 일, 오른쪽에 시계와 버리기.
    /// 결과: 열린 줄이 밝아지고 "깨끗하다!"가 튀어나오거나 걸린 것에 도장이 찍힌다.
    /// </summary>
    public sealed partial class Hud
    {
        const int AllLines = 63;
        static readonly Ink PureWhite = new Ink(1f, 1f, 1f, 1f);

        // 정리하는 동안 마지막으로 본 가방. 압수된 것은 가방에서 바로 빠지므로, 결과 화면은 이것을 보고 있던 자리에 도장을 찍는다
        readonly string[] seenIcon = new string[9];
        readonly int[] seenUid = new int[9];
        readonly bool[] seenTail = new bool[9];         // 두 칸짜리의 뒤 칸
        int seenDeal = -1, seenSacks;

        void SearchScreen()
        {
            g.Box(0f, 0f, w, h, Black.Fade(0.50f), Black.Fade(0.74f), 0f, 0f, default(Ink));
            if (rc.MaintPhase == MaintenancePhase.Tidy) Tidy(); else SearchDone();
        }

        /// <summary>가방의 줄 수에 맞춘 칸의 크기와 자리. 넘친 가방은 네 줄이 되기도 한다.</summary>
        void GridPlace(out float x, out float y, out float size, out float gap)
        {
            int rows = Math.Max(3, (ShelfSlots + 2) / 3);
            gap = 12f;
            size = Math.Min(148f, (h - 356f - gap * (rows - 1)) / rows);
            x = w * 0.5f - (size * 3f + gap * 2f) * 0.5f;
            y = 206f;
        }

        // ───── 정리 15초 ─────

        void Tidy()
        {
            bool inspector = rc.InspectorSearch;
            int known = rc.TidyKnownMask, open = inspector ? 2 : 1, missing = open - RunController.CountLines(known);
            float x, y, size, gap;
            GridPlace(out x, out y, out size, out gap);
            float span = size * 3f + gap * 2f, side = Math.Min(350f, x - 100f);

            float reach = Math.Min(104f, x - side - 16f);           // 격자와 두 판 사이: 줄의 점수가 들어간다

            // 제목과 아는 줄
            g.Bend(RewardShow.Pop(rc.StateTime), 0f, w * 0.5f, 62f);
            g.Text(inspector ? "감찰관이 왔다!" : "가방 수색!", w * 0.5f, 62f, 68f, Ink.Hex(0xFFC4B0), Ink.Hex(0xD8362B), HudAlign.Center, HudFont.Black, 5f, Black.Fade(0.92f), 4f);
            g.Straight();
            string where = known == 0 ? (inspector ? "두 줄을 연다. *어느 줄인지 모른다*" : "한 줄을 연다. *어느 줄인지 모른다*")
                : "*" + LineNames(known) + "*을 연다" + (missing > 0 ? ". 한 줄은 *모른다*" : "");
            Caption(where, w * 0.5f, 124f, 27f);

            // 열릴 줄에 떨어지는 붉은 빛
            float beat = 0.5f + 0.5f * V3.Sin(v.clock * 5f);
            for (int line = 0; line < 6; line++) if ((known & (1 << line)) != 0) LineBeam(line, x, y, size, gap, Red, 0.24f + 0.10f * beat);
            BagGrid(x, y, size, gap, 3, BagUse.Tidy);
            LineMarks(known, x, y, size, gap);
            EndSlots(x, y, size, gap);
            Dangers(known, x, y, size, gap);
            RememberBag();

            Forecast(x - reach - side, y, side, span, inspector, known, missing);
            TidyTools(x + span + reach, y, side, span);

            float bw = 420f, by = h - 96f;
            Button(w * 0.5f - bw * 0.5f, by, bw, 72f, "열어 봐라", Look.Gold, HudAct.Search, key: "Space", size: 34f);
            ItemTip();
        }

        /// <summary>줄 하나를 비추는 빛. 0~2는 가로줄, 3~5는 세로줄.</summary>
        void LineBeam(int line, float x, float y, float size, float gap, Ink color, float strength)
        {
            float span = size * 3f + gap * 2f, step = size + gap, bx, by, bw, bh;
            if (line < 3) { bx = x - 9f; by = y + line * step - 6f; bw = span + 18f; bh = size + 12f; }
            else { bx = x + (line - 3) * step - 6f; by = y - 9f; bw = size + 12f; bh = span + 18f; }
            g.Glow(bx + bw * 0.5f, by + bh * 0.5f, bw * 0.75f, bh * 0.75f, color.Fade(strength));
            g.Box(bx, by, bw, bh, color.Fade(strength), color.Fade(strength * 1.5f), 14f, 2.5f, color.Fade(0.9f));
        }

        /// <summary>격자의 왼쪽과 위쪽에 줄마다의 점수. 열릴 수 있는 줄만 적는다.</summary>
        void LineMarks(int known, float x, float y, float size, float gap)
        {
            bool all = known != 0 && RunController.CountLines(known) >= (rc.InspectorSearch ? 2 : 1);
            for (int line = 0; line < 6; line++)
            {
                bool lit = (known & (1 << line)) != 0;
                if (all && !lit) continue;
                int score = rc.SearchScoreOfLine(line);
                Ink c = score > 0 ? Red : lit ? Green : Green.Fade(0.75f);
                float at = (line % 3) * (size + gap) + size * 0.5f;
                string s = score + "점";
                if (line < 3) g.Text(s + " ▶", x - 14f, y + at, lit ? 21f : 17f, c, c, HudAlign.Right, HudFont.Sans, 2.5f, Black.Fade(0.85f), 0f);
                else g.Text(s + " ▼", x + at, y - 24f, lit ? 21f : 17f, c, c, HudAlign.Center, HudFont.Sans, 2.5f, Black.Fade(0.85f), 0f);
            }
        }

        /// <summary>고른 것이 있으면 소품 뒤의 칸도 누를 수 있다: 맨 뒤로 보낸다 (소품은 늘 앞에서부터 찬다).</summary>
        void EndSlots(float x, float y, float size, float gap)
        {
            if (v.selected == 0 || rc.bag.Find(v.selected) == null) return;
            int used = 0;
            for (int i = 0; i < rc.bag.items.Count; i++) used += Math.Max(1, rc.bag.items[i].data.bagSlots);
            for (int s = used; s < rc.rules.bagSlots; s++)
            {
                float sx, sy;
                SlotAt(s, x, y, size, gap, 3, out sx, out sy);
                var hit = new HudHit { x = sx, y = sy, w = size, h = size, act = HudAct.MoveSlot, a = v.selected, b = s, on = true };
                g.Hit(hit);
                if (hot.Same(hit)) g.Box(sx, sy, size, size, Gold.Fade(0.10f), Gold.Fade(0.18f), 9f, 2f, Gold);
            }
        }

        /// <summary>걸릴 물건마다 점수를 크게 적는다. 열릴 줄에 있으면 붉게 뛴다.</summary>
        void Dangers(int known, float x, float y, float size, float gap)
        {
            float beat = WearFx.Pulse(v.clock);
            int slot = 0;
            for (int i = 0; i < rc.bag.items.Count; i++)
            {
                ItemInstance it = rc.bag.items[i];
                int score = rc.SearchScoreOf(it);
                if (score > 0) DangerMark(score, slot, rc.ItemInMask(it.uid, known), beat, x, y, size, gap);
                slot += Math.Max(1, it.data.bagSlots);
            }
            int sacks = Bag.CashSlots(rc.bag.cashG, rc.rules);
            if (sacks < rc.rules.searchCashSlots) return;
            // 현금은 몇 칸이 걸리든 한 번만 1점이다
            for (int k = 0; k < sacks; k++) DangerMark(1, slot + k, RunController.SlotInMask(known, slot + k), beat, x, y, size, gap);
        }

        void DangerMark(int score, int slot, bool caught, float beat, float x, float y, float size, float gap)
        {
            float sx, sy;
            SlotAt(slot, x, y, size, gap, 3, out sx, out sy);
            float cx = sx + size * 0.5f, cy = sy + size * 0.42f, fs = caught ? 34f : 26f;
            if (caught) g.Glow(cx, cy, size * 0.55f, size * 0.40f, Red.Fade(0.25f + 0.30f * beat));
            g.Text("+" + score + "점", cx, cy, fs, Ink.Hex(0xFFC4B0), Red, HudAlign.Center, HudFont.Black, 4f, Black.Fade(caught ? 0.95f : 0.8f), 2f);
        }

        void RememberBag()
        {
            seenDeal = rc.DealNumber;
            for (int s = 0; s < 9; s++) { seenUid[s] = 0; seenIcon[s] = null; seenTail[s] = false; }
            int slot = 0;
            for (int i = 0; i < rc.bag.items.Count; i++)
            {
                ItemInstance it = rc.bag.items[i];
                for (int k = 0; k < Math.Max(1, it.data.bagSlots); k++, slot++)
                    if (slot < 9) { seenUid[slot] = it.uid; seenIcon[slot] = IconOf(it.data); seenTail[slot] = k > 0; }
            }
            seenSacks = Bag.CashSlots(rc.bag.cashG, rc.rules);
            for (int k = 0; k < seenSacks; k++, slot++) if (slot < 9) seenIcon[slot] = "cash";
        }

        /// <summary>지금 열면 벌어질 일. 모르는 줄이 있으면 가장 나쁜 경우로 적는다.</summary>
        void Forecast(float x, float y, float pw, float ph, bool inspector, int known, int missing)
        {
            int worst = WorstScore(known, missing), dangers = 0;
            bool sure = missing == 0;
            if (!inspector && !sure) for (int line = 0; line < 6; line++) if (rc.SearchScoreOfLine(line) > 0) dangers++;
            Panel(x, y, pw, ph);
            float cx = x + pw * 0.5f;
            g.Text(sure ? "지금 열면" : "가장 나쁘면", x + 20f, y + 28f, 18f, Muted);
            if (!inspector && !sure) g.Text("여섯 줄 중 " + dangers + "줄 위험", x + pw - 18f, y + 28f, 15f, dangers > 0 ? Red : Green, HudAlign.Right);
            bool arrest = inspector && worst >= 2;
            string word = worst == 0 ? "통과" : arrest ? "체포" : "압수";
            Ink top = worst == 0 ? Ink.Hex(0xD9FFE0) : Ink.Hex(0xFFC4B0), bottom = worst == 0 ? Ink.Hex(0x4FBF6B) : Ink.Hex(0xD8362B);
            g.Glow(cx, y + 92f, pw * 0.45f, 60f, bottom.Fade(0.16f + (arrest ? 0.16f * WearFx.Pulse(v.clock) : 0f)));
            float ww = HudFonts.Width(HudFont.Black, word, 66f), nw = HudFonts.Width(HudFont.Black, worst + "점", 40f), left = cx - (ww + nw + 18f) * 0.5f;
            g.Text(worst + "점", left, y + 96f, 40f, Ivory, Ink.Hex(0xE0CBA0), HudAlign.Left, HudFont.Black, 3f, Black.Fade(0.8f), 2f);
            g.Text(word, left + nw + 18f, y + 92f, 66f, top, bottom, HudAlign.Left, HudFont.Black, 4f, Black.Fade(0.9f), 3f);

            // 의심이 어떻게 되는가
            int after = worst == 0 ? rc.Suspicion - Math.Min(rc.rules.searchPassRelief, rc.Suspicion) : Math.Min(100, rc.Suspicion + rc.rules.searchFailAdd);
            string then = arrest ? "판이 끝난다" : after >= 100 ? "의심 100%. 판이 끝난다" : "의심 " + rc.Suspicion + "% → " + after + "%";
            g.Text(then, cx, y + 148f, 21f, worst == 0 ? Green : Red, HudAlign.Center);

            // 규칙
            float ly = y + 190f, gap = Math.Min(40f, (ph - 206f) / 6.4f);
            g.Box(x + 18f, ly - gap * 0.55f, pw - 36f, 1f, BrassDim.Fade(0.8f));
            SearchRule(x, ly, pw, "0점", "통과, 의심 −" + rc.rules.searchPassRelief, worst == 0, Green);
            ly += gap;
            SearchRule(x, ly, pw, inspector ? "1점" : "1점 이상", "압수, 의심 +" + rc.rules.searchFailAdd, worst > 0 && !arrest, Red);
            ly += gap;
            if (inspector) { SearchRule(x, ly, pw, "2점 이상", "체포, 판이 끝난다", arrest, Red); ly += gap; }
            g.Box(x + 18f, ly - gap * 0.5f, pw - 36f, 1f, BrassDim.Fade(0.8f));
            SearchRule(x, ly + 4f, pw, "흔적 하나", "1점", false, Ivory);
            ly += gap;
            SearchRule(x, ly + 4f, pw, "밀수품 하나", rc.rules.searchContrabandScore + "점, 속에 숨겨도", false, Ivory);
            ly += gap;
            SearchRule(x, ly + 4f, pw, "현금 " + rc.rules.searchCashSlots + "칸 이상", "1점", false, Ivory);
        }

        void SearchRule(float x, float y, float pw, string left, string right, bool on, Ink color)
        {
            if (on) g.Box(x + 10f, y - 15f, pw - 20f, 30f, color.Fade(0.14f), 7f);
            g.Text(left, x + 20f, y, 17f, on ? color : Muted);
            g.Text(right, x + pw - 20f, y, 17f, on ? color : Ivory.Fade(0.85f), HudAlign.Right);
        }

        /// <summary>아는 줄에, 모르는 줄은 가장 나쁜 것으로 채웠을 때의 점수.</summary>
        int WorstScore(int known, int missing)
        {
            if (missing <= 0) return rc.SearchScoreOfMask(known);
            int worst = 0;
            for (int a = 0; a < 6; a++)
            {
                if ((known & (1 << a)) != 0) continue;
                if (missing == 1) { worst = Math.Max(worst, rc.SearchScoreOfMask(known | (1 << a))); continue; }
                for (int b = a + 1; b < 6; b++) worst = Math.Max(worst, rc.SearchScoreOfMask(known | (1 << a) | (1 << b)));
            }
            return worst;
        }

        /// <summary>오른쪽: 남은 시간과, 고른 소품을 버리는 통.</summary>
        void TidyTools(float x, float y, float pw, float ph)
        {
            float left = Math.Max(0f, rc.MaintenanceTimeLeft), all = Math.Max(0.1f, rc.rules.searchTidySec), cx = x + pw * 0.5f, cy = y + 104f;
            bool late = left <= 5f;
            float tick = left - (float)Math.Floor(left);            // 1초마다 1에서 0으로
            Panel(x, y, pw, ph);
            if (late) g.Glow(cx, cy, 150f, 110f, Red.Fade(0.15f + 0.45f * tick));
            g.Ring(cx, cy, 82f, 82f, Black.Fade(0.55f));
            g.Ring(cx, cy, 82f, 11f, BrassDim.Fade(0.5f));
            g.Ring(cx, cy, 82f, 11f, late ? Red : Gold, 0f, 360f * V3.Clamp01(left / all));
            g.Bend(late ? 1f + 0.16f * tick * tick : 1f, 0f, cx, cy);
            g.Text(((int)Math.Ceiling(left)).ToString(), cx, cy, 78f, late ? Ink.Hex(0xFFC4B0) : Ivory, late ? Red : Ink.Hex(0xE0CBA0), HudAlign.Center, HudFont.Black, 4f, Black.Fade(0.9f), 3f);
            g.Straight();
            g.Box(x + 18f, y + 206f, pw - 36f, 1f, BrassDim.Fade(0.8f));

            ItemInstance it = v.selected == 0 ? null : rc.bag.Find(v.selected);
            if (it == null)
            {
                Lines("소품을 누르고, 옮길 칸을 누른다", cx, y + 240f, pw - 40f, 19f, Ivory, HudAlign.Center);
                Lines("소품은 늘 앞 칸부터 찬다. 앞의 것을 버리면 뒤의 것이 당겨진다", cx, y + 318f, pw - 40f, 16f, Muted, HudAlign.Center);
                return;
            }
            int score = rc.SearchScoreOf(it);
            g.Icon(IconOf(it.data), x + 18f, y + 220f, 84f, PureWhite);
            g.Text(it.DisplayName, x + 114f, y + 246f, Fit(it.DisplayName, pw - 132f, 21f), Gold);
            g.Text(score > 0 ? "걸리면 " + score + "점" : "걸릴 것이 없다", x + 114f, y + 278f, 17f, score > 0 ? Red : Green);
            g.Text("옮길 칸을 누른다", cx, y + 334f, 18f, Ivory, HudAlign.Center);
            Button(x + 20f, y + ph - 96f, pw - 40f, 54f, "버린다", Look.Red, HudAct.Discard, a: it.uid, size: 23f);
            g.Text("버린 것은 돌아오지 않는다", cx, y + ph - 22f, 14f, Muted, HudAlign.Center);
        }

        // ───── 결과 ─────

        void SearchDone()
        {
            SearchReport rep = rc.LastSearch;
            float t = rc.StateTime;
            if (rep == null) { Button(w * 0.5f - 150f, h * 0.5f, 300f, 64f, "정비하러 간다", Look.Gold, HudAct.Search, key: "Space", size: 25f); return; }
            int mask = rep.inspector ? rep.mask : 1 << rep.line;
            float x, y, size, gap;
            GridPlace(out x, out y, out size, out gap);
            y = 218f;
            string who = LineNames(mask);
            Caption((rep.inspector ? "감찰관이 " : "") + "*" + who + "*을 열었다" + (!rep.inspector && rep.lineWasKnown ? ". 첩보대로다" : ""), w * 0.5f, 172f, 26f);

            // 열린 줄: 번쩍하고 밝아진다
            float flash = 1f - V3.Step(0f, 0.45f, t);
            Ink glow = rep.passed ? Green : Red;
            for (int line = 0; line < 6; line++) if ((mask & (1 << line)) != 0) LineBeam(line, x, y, size, gap, Ink.Mix(glow, PureWhite, flash), 0.20f + 0.6f * flash);
            OpenedBag(mask, x, y, size, gap, t);

            // 큰 말
            float wt = t - 0.22f;
            if (wt > 0f)
            {
                string word = rep.passed ? "깨끗하다!" : "걸렸다!";
                float burst = 1f - V3.Step(0f, 0.6f, wt);
                g.Glow(w * 0.5f, 88f, 420f, 110f, glow.Fade(0.14f + 0.5f * burst));
                g.Bend(RewardShow.Pop(wt), 0f, w * 0.5f, 88f);
                if (rep.passed) g.Text(word, w * 0.5f, 88f, 104f, Ink.Hex(0xE4FFE8), Ink.Hex(0x45B863), HudAlign.Center, HudFont.Black, 6f, Black.Fade(0.92f), 5f);
                else g.Text(word, w * 0.5f, 88f, 104f, Ink.Hex(0xFFC4B0), Ink.Hex(0xD0322A), HudAlign.Center, HudFont.Black, 6f, Black.Fade(0.92f), 5f);
                g.Straight();
            }

            // 왼쪽: 압수된 것. 오른쪽: 의심이 움직인다
            float side = Math.Min(350f, x - 40f), reach = Math.Min(60f, x - side - 16f), was = g.Alpha(V3.Step(0.30f, 0.50f, t));
            if (!rep.passed) Seized(rep, x - reach - side, y, side);
            float rx = x + size * 3f + gap * 2f + reach, k = V3.Step(0.45f, 1.15f, t);
            int before = rep.suspicionAfter - rep.suspicionChange;
            float now = before + (rep.suspicionAfter - before) * k;
            Panel(rx, y, side, 172f);
            g.Text("의심", rx + 20f, y + 30f, 19f, Muted);
            string change = (rep.suspicionChange > 0 ? "+" : rep.suspicionChange < 0 ? "-" : "") + Math.Abs(rep.suspicionChange);
            Ink cc = rep.passed ? Green : Red;
            g.Text(change, rx + side - 20f, y + 32f, 30f, cc, cc, HudAlign.Right, HudFont.Black, 2f, Black.Fade(0.7f), 0f);
            g.Text((int)Math.Round(now) + "%", rx + side * 0.5f, y + 88f, 60f, Ivory, cc, HudAlign.Center, HudFont.Black, 3f, Black.Fade(0.9f), 3f);
            Bar(rx + 20f, y + 134f, side - 40f, 16f, now / 100f, rep.passed ? Ink.Hex(0xC9F7D2) : Ink.Hex(0xFFB09A), rep.passed ? Ink.Hex(0x4FBF6B) : RedDeep);
            g.Alpha(was);

            if (t > 0.3f)
            {
                const float bw = 380f;
                Button(w * 0.5f - bw * 0.5f, h - 96f, bw, 72f, "정비하러 간다", Look.Gold, HudAct.Search, key: "Space", size: 29f);
            }
        }

        /// <summary>열어 본 가방: 정리할 때 보던 자리 그대로. 열리지 않은 칸은 어둡고, 압수된 자리에는 도장이 찍힌다.</summary>
        void OpenedBag(int mask, float x, float y, float size, float gap, float t)
        {
            SearchReport rep = rc.LastSearch;
            bool seen = seenDeal == rc.DealNumber;
            if (!seen) RememberBag();
            int stamps = 0;
            for (int s = 0; s < 9; s++)
            {
                float sx, sy;
                SlotAt(s, x, y, size, gap, 3, out sx, out sy);
                bool open = RunController.SlotInMask(mask, s), cash = seenIcon[s] == "cash";
                bool gone = seenIcon[s] != null && (cash ? open && rep.seizedCashG > 0 : rc.bag.Find(seenUid[s]) == null);
                float lit = open || gone ? 1f : 0.32f;
                g.Box(sx, sy, size, size, Ink.Hex(0x4B3529, 0.9f * lit), Ink.Hex(0x1D1314, 0.95f), 9f, open ? 2f : 1.2f, open ? (rep.passed ? Green : Red) : BrassDim.Fade(0.6f));
                if (seenIcon[s] == null) continue;
                g.Icon(seenIcon[s], sx + size * 0.06f, sy + size * 0.06f, size * 0.88f, new Ink(1f, 1f, 1f, seenTail[s] ? 0.45f * lit : lit));
                if (!gone || seenTail[s]) continue;
                float st = t - 0.42f - stamps++ * 0.14f;
                if (st > 0f) InkStamp("압수", sx + size * 0.5f, sy + size * 0.5f, size * 0.30f, Red, -14f, st);
            }
            seenDeal = rc.DealNumber;
        }

        /// <summary>네모 테를 두른 도장. 크게 떨어져 찍힌다.</summary>
        void InkStamp(string word, float cx, float cy, float size, Ink color, float turn, float t)
        {
            float bw = HudFonts.Width(HudFont.Black, word, size) + size * 0.8f, bh = size * 1.6f, hit = 1f - V3.Step(0f, 0.35f, t);
            if (hit > 0.01f) g.Glow(cx, cy, bw * 1.1f, bh * 1.4f, color.Fade(0.6f * hit));
            g.Bend(RewardShow.Pop(t), turn, cx, cy);
            g.Box(cx - bw * 0.5f, cy - bh * 0.5f, bw, bh, Black.Fade(0.50f), Black.Fade(0.50f), size * 0.16f, size * 0.10f, color);
            g.Text(word, cx, cy, size, color.Light(1.15f), color, HudAlign.Center, HudFont.Black, 0f, Black, 0f);
            g.Straight();
        }

        void Seized(SearchReport rep, float x, float y, float pw)
        {
            int n = rep.seizedNames.Count + (rep.seizedCashG > 0 ? 1 : 0);
            Panel(x, y, pw, 58f + Math.Max(1, n) * 34f);
            g.Text("압수", x + 20f, y + 30f, 19f, Red);
            g.Text(rep.score + "점", x + pw - 20f, y + 30f, 19f, Red, HudAlign.Right);
            float ly = y + 66f;
            for (int i = 0; i < rep.seizedNames.Count; i++, ly += 34f) g.Text(rep.seizedNames[i], x + 20f, ly, Fit(rep.seizedNames[i], pw - 40f, 20f), Ivory);
            if (rep.seizedCashG > 0) g.Text("현금 " + Money(rep.seizedCashG), x + 20f, ly, 20f, Ivory);
        }

        /// <summary>줄의 이름들: "둘째 가로줄, 첫째 세로줄".</summary>
        static string LineNames(int mask) { return lineNames[mask & AllLines] ?? (lineNames[mask & AllLines] = MakeLineNames(mask)); }

        static readonly string[] lineNames = new string[AllLines + 1];
        static readonly string[] nth = { "첫째", "둘째", "셋째" };

        static string MakeLineNames(int mask)
        {
            string text = "";
            for (int line = 0; line < 6; line++)
                if ((mask & (1 << line)) != 0) text += (text.Length > 0 ? ", " : "") + nth[line % 3] + (line < 3 ? " 가로줄" : " 세로줄");
            return text;
        }
    }
}
