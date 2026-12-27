using System;

namespace RiggedScale.Core
{
    /// <summary>배치 화면의 오른쪽: 직군이 이 거래에서 할 일과, 시각을 정하는 소품. 보여 줄 것이 없으면 아무것도 그리지 않는다.</summary>
    public sealed partial class Hud
    {
        const float JobW = 330f, JobPad = 16f, JobIn = JobW - JobPad * 2f;
        const float JobTimerRow = 40f;
        const float JobNarrowW = 1480f;                             // 이보다 좁은 창에서는 오른쪽 판이 내 접시 위까지 온다

        /// <summary>notesEnd는 왼쪽의 쪽지가 끝나는 높이다. 좁은 창에서 판이 둘이면, 아래 판이 내 접시를 가리지 않게 그 밑으로 옮긴다.</summary>
        void JobPanel(float right, float y, float notesEnd)
        {
            float x = right - JobW, bottom = ShelfY - 46f;         // 종 위의 "빠른 손" 자리는 비운다
            switch (rc.Job)
            {
                case JobKind.Watchmaker: y = Watchmaker(x, y) + 10f; break;
                case JobKind.GraveRobber: y = GraveRobber(x, y) + 10f; break;
                case JobKind.Arsonist: y = Arsonist(x, y) + 10f; break;
            }
            if (!v.panZoom && w < JobNarrowW && rc.Job != JobKind.None) JobTimers(Edge, notesEnd + 6f, bottom);
            else JobTimers(x, y, bottom);
        }

        /// <summary>직군 판의 바탕과 머리: 이름과 할 수 있는 일. 그 아래의 높이를 돌려준다.</summary>
        float JobHead(float x, float y, float ph)
        {
            Panel(x, y, JobW, ph);
            GoldText(ItemText.Job(rc.Job), x + JobPad, y + 25f, 26f, HudAlign.Left, HudFont.Serif, 0f);
            string note = ItemText.JobNote(rc);
            g.Text(note, x + JobPad, y + 52f, Fit(note, JobIn, 15f), Muted);
            return y + 70f;
        }

        // ───── 시계공 ─────

        readonly float[] watchCurve = new float[ScaleGeometry.MaxCountdownSteps];

        /// <summary>1.5초 동안 저울이 어떻게 흔들리는가. 초록 띠가 허용, 밝은 자리가 도장 구간이다.</summary>
        float Watchmaker(float x, float y)
        {
            const float ph = 262f, gh = 132f, range = 5f;
            float gy = JobHead(x, y, ph), gx = x + JobPad, mid = gy + gh * 0.5f, unit = (gh * 0.5f - 4f) / range, tol = rc.ToleranceDeg;
            int n = rc.PreviewTrajectory(watchCurve), stamp = rc.StampStartStep;
            if (n < 2) return y + ph;
            float per = JobIn / (n - 1), sx = gx + stamp * per, worst = 0f;
            for (int i = stamp; i < n; i++) worst = Math.Max(worst, Math.Abs(watchCurve[i]));
            bool holds = worst <= tol;

            g.Box(gx, gy, JobIn, gh, Ink.Hex(0x0B0708, 0.95f), Ink.Hex(0x160E10, 0.95f), 6f, 1.2f, BrassDim);
            g.Box(sx, gy + 1.5f, gx + JobIn - sx - 1.5f, gh - 3f, Gold.Fade(0.17f), Gold.Fade(0.07f), 4f, 0f, default(Ink));
            g.Box(gx + 1.5f, mid - tol * unit, JobIn - 3f, tol * unit * 2f, Green.Fade(0.13f));
            g.Box(sx, mid - tol * unit, gx + JobIn - sx - 1.5f, tol * unit * 2f, Green.Fade(0.24f));
            g.Box(gx + 2f, mid - 0.5f, JobIn - 4f, 1f, Ivory.Fade(0.28f));
            g.Box(sx - 0.7f, gy + 2f, 1.4f, gh - 4f, Gold.Fade(0.7f));
            for (int i = 50; i < n; i += 50) if (i != stamp) g.Box(gx + i * per, gy + gh - 8f, 1f, 7f, Muted.Fade(0.6f));

            // 곡선: 다섯 스텝마다 짧은 토막 하나. 띠를 벗어나면 붉다
            const int hop = 5;
            float ax = gx, ay = mid - V3.Clamp(watchCurve[0], -range, range) * unit;
            for (int i = hop; ; i += hop)
            {
                int s = Math.Min(i, n - 1);
                float bx = gx + s * per, by = mid - V3.Clamp(watchCurve[s], -range, range) * unit;
                float dx = bx - ax, dy = by - ay, len = (float)Math.Sqrt(dx * dx + dy * dy);
                Ink c = Math.Abs(watchCurve[s]) <= tol ? Gold : Red;
                g.Bend(1f, (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI), (ax + bx) * 0.5f, (ay + by) * 0.5f);
                g.Box((ax + bx) * 0.5f - len * 0.5f - 1f, (ay + by) * 0.5f - 1.5f, len + 2f, 3f, s >= stamp ? c : c.Fade(0.75f), 1.5f);
                ax = bx;
                ay = by;
                if (s == n - 1) break;
            }
            g.Straight();
            // 곡선을 따라 도는 점: 실제 빠르기로
            float turn = v.clock / ((n - 1) * ScaleGeometry.Dt);
            int at = (int)((turn - (float)Math.Floor(turn)) * (n - 1));
            float py = mid - V3.Clamp(watchCurve[at], -range, range) * unit;
            g.Glow(gx + at * per, py, 16f, 16f, (Math.Abs(watchCurve[at]) <= tol ? Gold : Red).Fade(0.7f));
            g.Ring(gx + at * per, py, 4f, 4f, Ivory);

            g.Text("보스 쪽", gx + 8f, gy + 14f, 13f, Muted, HudAlign.Left, HudFont.Sans, 2.5f);
            g.Text("내 쪽", gx + 8f, gy + gh - 14f, 13f, Muted, HudAlign.Left, HudFont.Sans, 2.5f);
            g.Text("도장", (sx + gx + JobIn) * 0.5f, gy + 14f, 13f, Gold, HudAlign.Center, HudFont.Sans, 2.5f);
            string says = holds ? "도장까지 버틴다" : "도장 구간에서 벗어난다";
            float ly = gy + gh + 28f;
            g.Text(says, gx, ly, 18f, holds ? Green : Red);
            g.Text("최대 " + (worst > 99f ? "99" : F1(worst)) + "°", gx + JobIn, ly, 18f, holds ? Ivory : Red, HudAlign.Right);
            return y + ph;
        }

        // ───── 도굴꾼 ─────

        bool FreeBossCell(out int col, out int row)
        {
            for (int i = 0; i < ScaleGeometry.Columns * ScaleGeometry.Rows; i++)
            {
                col = i / ScaleGeometry.Rows;
                row = i % ScaleGeometry.Rows;
                if (!rc.BossCellTaken(col, row)) return true;
            }
            col = row = 0;
            return false;
        }

        readonly int[] jobPicks = new int[24];

        float GraveRobber(float x, float y)
        {
            float gx = x + JobPad;
            string why;
            if (rc.ThrowPlanned)
            {
                const float ph = 268f;
                float py = JobHead(x, y, ph);
                ItemInstance it = rc.bag.Find(rc.ThrowUid);
                BossGrid(gx, py, 38f, rc.ThrowCol, rc.ThrowRow, false);
                float ix = gx + 142f, iw = JobIn - 142f;
                if (it != null)
                {
                    g.Glow(ix + iw * 0.5f, py + 34f, 70f, 54f, Gold.Fade(0.22f + 0.10f * V3.Sin(v.clock * 4f)));
                    g.Icon(IconOf(it.data), ix + iw * 0.5f - 34f, py - 2f, 68f, new Ink(1f, 1f, 1f, 1f));
                    g.Text(it.DisplayName, ix + iw * 0.5f, py + 78f, Fit(it.DisplayName, iw, 17f), Ivory, HudAlign.Center);
                }
                g.Text(F1(rc.ThrowT) + "초에 던진다", ix + iw * 0.5f, py + 103f, 18f, Gold, HudAlign.Center);
                Button(gx, py + 142f, JobIn, 40f, "취소", Look.Plain, HudAct.CancelThrow, size: 18f);
                return y + ph;
            }

            // 던질 수 있는 것: 접시에 없는 한 칸짜리
            int col, row, n = 0;
            bool room = FreeBossCell(out col, out row);
            for (int i = 0; i < rc.bag.items.Count && n < jobPicks.Length && room; i++)
                if (rc.CanPlanThrow(rc.bag.items[i].uid, col, row, 0f, out why)) jobPicks[n++] = rc.bag.items[i].uid;
            if (n == 0)
            {
                float ny = JobHead(x, y, 104f);
                g.Text(room ? "던질 한 칸짜리가 가방에 없다" : "보스의 접시에 빈칸이 없다", gx, ny + 12f, 16f, Faint.Light(1.2f));
                return y + 104f;
            }
            // 고르던 것이 접시로 갔거나 추가 놓인 칸이면 처음부터 다시 고른다
            bool still = false;
            for (int i = 0; i < n; i++) still |= jobPicks[i] == v.throwUid;
            if (!still) v.throwUid = 0;
            if (rc.BossCellTaken(v.throwCol, v.throwRow)) { v.throwCol = col; v.throwRow = row; }

            const int per = 6;
            const float gap = 6f, size = (JobIn - gap * (per - 1)) / per;
            int rows = (n + per - 1) / per;
            float high = 70f + rows * (size + gap) + 196f, by = JobHead(x, y, high);
            for (int i = 0; i < n; i++) PickSlot(jobPicks[i], gx + (i % per) * (size + gap), by + (i / per) * (size + gap), size, HudAct.ThrowItem, jobPicks[i] == v.throwUid);
            by += rows * (size + gap) + 8f;
            BossGrid(gx, by, 38f, v.throwCol, v.throwRow, true);
            float tx = gx + 142f, tw = JobIn - 142f, max = rc.rules.throwTimeMaxSec;
            g.Text("던질 때", tx + tw * 0.5f, by + 12f, 15f, Muted, HudAlign.Center);
            JobStepper(tx, by + 28f, tw, 40f, F1(v.throwT) + "초", HudAct.ThrowTime, -1, 0, 1, 0, v.throwT > 0.01f, v.throwT < max - 0.01f, "0초부터 " + F1(max) + "초까지다");
            g.Text("돌아오지 않는다", tx + tw * 0.5f, by + 92f, 15f, Ink.Hex(0xFFB38A), HudAlign.Center);
            string reason = null;
            bool can = v.throwUid != 0 && rc.CanPlanThrow(v.throwUid, v.throwCol, v.throwRow, v.throwT, out reason);
            Button(gx, by + 132f, JobIn, 42f, v.throwUid == 0 ? "던질 것을 고른다" : "던지기 예약", can ? Look.Gold : Look.Plain, HudAct.PlanThrow, can, v.throwUid == 0 ? "던질 소품부터 고른다" : reason ?? "", size: 19f);
            return y + high;
        }

        /// <summary>
        /// 보스의 접시 아홉 칸, 화면에 보이는 방향 그대로: 왼쪽이 바깥(2열), 위가 안쪽 깊은 줄. 추가 있는 칸은 못 고른다.
        /// </summary>
        void BossGrid(float x, float y, float cell, int col, int row, bool live)
        {
            const float gap = 4f;
            for (int c = 0; c < ScaleGeometry.Columns; c++)
                for (int r = 0; r < ScaleGeometry.Rows; r++)
                {
                    float cx = x + (ScaleGeometry.Columns - 1 - c) * (cell + gap), cy = y + (ScaleGeometry.Rows - 1 - r) * (cell + gap);
                    bool taken = rc.BossCellTaken(c, r), chosen = c == col && r == row, over = false;
                    if (live)
                    {
                        var hit = new HudHit { x = cx, y = cy, w = cell, h = cell, act = HudAct.ThrowCell, a = c, b = r, on = !taken, why = taken ? "보스의 추가 있는 칸" : "" };
                        g.Hit(hit);
                        over = hot.Same(hit) && !taken;
                    }
                    g.Box(cx, cy, cell, cell, taken ? Ink.Hex(0x4A3C30, 0.9f) : Black.Fade(0.55f), taken ? Ink.Hex(0x2A211C, 0.9f) : Black.Fade(0.35f), 6f, chosen || over ? 2.2f : 1.2f, chosen ? Gold : over ? GoldTop : BrassDim);
                    if (taken)
                    {
                        g.Ring(cx + cell * 0.5f, cy + cell * 0.5f, cell * 0.30f, cell * 0.30f, Ink.Hex(0x9A7A4A));
                        g.Ring(cx + cell * 0.5f, cy + cell * 0.5f, cell * 0.30f, 2f, Ink.Hex(0x5C4526));
                    }
                    else if (chosen)
                    {
                        g.Glow(cx + cell * 0.5f, cy + cell * 0.5f, cell * 0.8f, cell * 0.8f, Gold.Fade(0.45f));
                        g.Ring(cx + cell * 0.5f, cy + cell * 0.5f, cell * 0.24f, 3f, Gold);
                        g.Ring(cx + cell * 0.5f, cy + cell * 0.5f, 3f, 3f, Gold);
                    }
                }
        }

        /// <summary>고르는 소품 한 칸.</summary>
        void PickSlot(int uid, float x, float y, float size, HudAct act, bool chosen)
        {
            ItemInstance it = rc.bag.Find(uid);
            if (it == null) return;
            var hit = new HudHit { x = x, y = y, w = size, h = size, act = act, a = uid, on = true, why = "" };
            g.Hit(hit);
            bool over = hot.Same(hit), fire = act == HudAct.PlanBurn;
            if (over || chosen) g.Glow(x + size * 0.5f, y + size * 0.5f, size * 0.8f, size * 0.8f, (fire ? Ink.Hex(0xFF7A2A) : Gold).Fade(0.35f));
            g.Box(x, y, size, size, Ink.Hex(0x4B3529), Ink.Hex(0x1D1314), 7f, over || chosen ? 2.2f : 1.2f, chosen ? Gold : over ? (fire ? Ink.Hex(0xFF9A4A) : GoldTop) : BrassDim);
            g.Icon(IconOf(it.data), x + size * 0.06f, y + size * 0.06f, size * 0.88f, new Ink(1f, 1f, 1f, 1f));
        }

        /// <summary>[−] 값 [+]. 끝에 닿은 쪽은 꺼진다.</summary>
        void JobStepper(float x, float y, float sw, float sh, string value, HudAct act, int downA, int downB, int upA, int upB, bool canDown, bool canUp, string why)
        {
            float bw = Math.Min(sh, 36f);
            Button(x, y, bw, sh, "−", Look.Plain, act, canDown, why, downA, downB, size: 20f);
            Button(x + sw - bw, y, bw, sh, "+", Look.Plain, act, canUp, why, upA, upB, size: 20f);
            g.Text(value, x + sw * 0.5f, y + sh * 0.5f, Fit(value, sw - bw * 2f - 6f, 19f), Ivory, HudAlign.Center);
        }

        // ───── 방화범 ─────

        float Arsonist(float x, float y)
        {
            float gx = x + JobPad;
            string why;
            if (rc.BurnPlanned)
            {
                const float ph = 206f;
                float py = JobHead(x, y, ph);
                ItemInstance it = rc.bag.Find(rc.BurnUid);
                float flick = 0.5f + 0.5f * V3.Sin(v.clock * 13f) * V3.Sin(v.clock * 7.3f);
                g.Glow(gx + 38f, py + 40f, 74f, 62f, Ink.Hex(0xFF6A1E).Fade(0.70f + 0.30f * flick));
                g.Glow(gx + 38f, py + 50f, 44f, 40f, Ink.Hex(0xFFC45A).Fade(0.55f + 0.4f * flick));
                if (it != null)
                {
                    g.Icon(IconOf(it.data), gx + 4f, py + 4f, 68f, new Ink(1f, 0.80f, 0.62f, 1f));
                    g.Text(it.DisplayName, gx + 90f, py + 16f, Fit(it.DisplayName, JobIn - 90f, 19f), Ivory);
                }
                g.Text(F1(rc.rules.burnSec) + "초면 재가 된다", gx + 90f, py + 42f, 17f, Ink.Hex(0xFF9A4A));
                g.Text("버티면 의심 0에서 다시", gx + 90f, py + 65f, 15f, Green);
                Button(gx, py + 86f, JobIn, 38f, "불 끄기", Look.Plain, HudAct.CancelBurn, size: 18f);
                return y + ph;
            }
            int n = 0;
            for (int i = 0; i < rc.layout.placed.Count && n < jobPicks.Length; i++)
                if (rc.CanPlanBurn(rc.layout.placed[i].uid, out why)) jobPicks[n++] = rc.layout.placed[i].uid;
            if (n == 0)
            {
                float ny = JobHead(x, y, 104f);
                g.Text(rc.layout.placed.Count == 0 ? "태울 것을 저울에 올린다" : "금괴와 돈은 태울 수 없다", gx, ny + 12f, 16f, Faint.Light(1.2f));
                return y + 104f;
            }
            const int per = 6;
            const float gap = 6f, size = (JobIn - gap * (per - 1)) / per;
            int rows = (n + per - 1) / per;
            float high = 70f + 24f + rows * (size + gap) + 10f, by = JobHead(x, y, high);
            g.Text("태울 것을 고른다", gx, by + 8f, 16f, Ink.Hex(0xFF9A4A));
            for (int i = 0; i < n; i++) PickSlot(jobPicks[i], gx + (i % per) * (size + gap), by + 24f + (i / per) * (size + gap), size, HudAct.PlanBurn, false);
            return y + high;
        }

        // ───── 시각을 정하는 소품 ─────

        /// <summary>소품과 그 속의 시한 장치. part는 0이면 겉, 1과 2는 속.</summary>
        static ItemInstance JobPart(ItemInstance it, int part) { return part == 0 ? it : it.CoreAt(part - 1); }

        static int JobTimerCount(ItemInstance it)
        {
            int n = 0;
            for (int p = 0; p <= 2; p++)
            {
                ItemInstance one = JobPart(it, p);
                if (one != null && one.data.hasTimer) n += one.data.hasTimer2 ? 2 : 1;
            }
            return n;
        }

        /// <summary>시각을 정하는 소품을 한 줄씩. 저울에 올린 것이 먼저다. 자리가 모자라면 남은 수만 적는다.</summary>
        void JobTimers(float x, float y, float bottom)
        {
            int total = 0;
            for (int i = 0; i < rc.bag.items.Count; i++) total += JobTimerCount(rc.bag.items[i]);
            if (total == 0) return;
            int fit = Math.Max(1, (int)((bottom - y - 42f) / JobTimerRow)), shown = Math.Min(total, fit);
            if (total > fit) shown = Math.Max(1, (int)((bottom - y - 62f) / JobTimerRow));
            Panel(x, y, JobW, 42f + shown * JobTimerRow + (shown < total ? 20f : 0f));
            g.Text("시각 맞추기", x + JobPad, y + 20f, 15f, Muted);
            float ly = y + 34f;
            int line = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < rc.bag.items.Count; i++)
                {
                    ItemInstance it = rc.bag.items[i];
                    if (rc.layout.IsPlaced(it.uid) != (pass == 0)) continue;
                    for (int p = 0; p <= 2; p++)
                    {
                        ItemInstance one = JobPart(it, p);
                        if (one == null || !one.data.hasTimer) continue;
                        for (int k = 0; k < (one.data.hasTimer2 ? 2 : 1); k++, line++)
                            if (line < shown) JobTimerLine(it, one, p, k, x + JobPad, ly + line * JobTimerRow, pass == 0);
                    }
                }
            if (shown < total) g.Text("그 밖에 " + (total - shown) + "개 더", x + JobW * 0.5f, ly + shown * JobTimerRow + 9f, 14f, Muted, HudAlign.Center);
        }

        /// <summary>한 줄: 그림, 이름(두 시각이면 켤 때와 끌 때), [−] 시각 [+]. 속에 든 것은 겉의 그림 위에 작게 얹는다.</summary>
        void JobTimerLine(ItemInstance it, ItemInstance one, int part, int which, float x, float y, bool onPan)
        {
            ItemDef d = one.data;
            float cy = y + JobTimerRow * 0.5f, unit = rc.TimerUnitSec, t = one.Timer, t2 = one.Timer2, end = ScaleGeometry.Steps * ScaleGeometry.Dt, dim = onPan ? 1f : 0.62f;
            if (which == 0)
            {
                g.Icon(IconOf(it.data), x - 2f, cy - 18f, 36f, new Ink(1f, 1f, 1f, dim));
                if (part > 0)
                {
                    g.Ring(x + 26f, cy + 8f, 11f, 11f, Black.Fade(0.8f));
                    g.Icon(IconOf(d), x + 16f, cy - 2f, 20f, new Ink(1f, 1f, 1f, dim));
                }
            }
            else g.Box(x + 15f, y - 2f, 1.5f, JobTimerRow * 0.5f + 2f, BrassDim);
            string name = !d.hasTimer2 ? d.displayName : which == 0 ? d.displayName + " 켜기" : "끄기";
            const float sw = 138f;
            g.Text(name, x + 42f, cy, Fit(name, JobIn - sw - 50f, 16f), onPan ? Ivory : Muted);
            bool down, up;
            if (which == 0)
            {
                down = t - unit >= d.timerMin - 1e-3f;
                up = t + unit <= d.timerMax + 1e-3f && (!d.hasTimer2 || t + unit < t2 - 1e-3f);
            }
            else
            {
                down = t2 - unit > t + 1e-3f;
                up = t2 + unit <= end + 1e-3f;
            }
            string why = which == 1 ? "켠 뒤부터 " + F1(end) + "초까지다" : d.hasTimer2 ? "끄기 전, " + F1(d.timerMax) + "초까지다" : F1(d.timerMin) + "초부터 " + F1(d.timerMax) + "초까지다";
            int code = part * 4;
            JobStepper(x + JobIn - sw, y + 4f, sw, 32f, F1(which == 0 ? t : t2) + "초", HudAct.Timer,
                it.uid, code + (which == 0 ? HudCommands.EarlierOn : HudCommands.EarlierOff), it.uid, code + (which == 0 ? HudCommands.LaterOn : HudCommands.LaterOff), down, up, why);
        }
    }
}
