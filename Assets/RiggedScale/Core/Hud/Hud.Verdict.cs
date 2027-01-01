using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>판정 화면. 성사는 도장이 찍히는 순간부터 바로 터진다: 등급, 돈, 재주 딱지, 새 수법. 글은 화면 왼쪽에 놓인다 (금화는 오른쪽).</summary>
    public sealed partial class Hud
    {
        // 결과가 새로 나오거나 확정될 때 한 번만 짓는 글
        readonly List<string> marks = new List<string>();
        readonly List<string> lines = new List<string>();
        string failMiss = "", failHint = "", comboNames = "", failedClock;
        int verdictBuild = -2;
        float moneyAt;              // 첫 금화가 내려앉은 때 (판정부터의 초)
        bool verdictFixed;

        void Verdict()
        {
            DealResult r = rc.Result;
            if (r == null) return;
            if (verdictBuild != builds - 1 || verdictFixed != r.committed) Compose(r);
            verdictBuild = builds;
            float t = rc.SinceVerdict > 0f ? rc.SinceVerdict : rc.StateTime;
            bool won = r.outcome == DealOutcome.Success;
            MoneyPlate(w - Edge, Edge, RewardShow.CashShown(rc.bag.cashG, r, v.landed, rc.TabG));
            float was = g.Alpha(V3.Step(0.6f, 1.0f, t));
            BossPlate(Edge, Edge);
            g.Alpha(was);
            if (won) Won(r, t); else Lost(r, t);
        }

        void Compose(DealResult r)
        {
            verdictFixed = r.committed;
            failMiss = failHint = comboNames = "";
            failedClock = MissedClock(r);
            marks.Clear();
            lines.Clear();
            if (r.outcome == DealOutcome.Success)
            {
                for (int i = 0; i < 8; i++)
                    if ((r.feats & (DealFeat)(1 << i)) != 0) marks.Add(RewardText.Feat((DealFeat)(1 << i)));
                for (int i = 0; i < Combos.Count; i++)
                    if ((r.newCombos & Combos.At(i)) != 0) comboNames += (comboNames.Length > 0 ? ", " : "") + Combos.Name(Combos.At(i));
            }
            else
            {
                string miss = RewardText.NearMiss(r);
                if (miss.Length > 0) failMiss = "*" + miss + "*로 놓쳤다";
                failHint = ItemText.FailHint(rc);
            }
            if (r.committed) ResultLines(r, lines);
        }

        static string StampPeak(DealResult r) => "도장 구간 최대 " + F2(Math.Abs(r.worstDeg)) + "°";

        // The agreed duration also exists on an abandoned deal. Only a completed
        // weighing can attribute the stamp reading to that clock.
        string MissedClock(DealResult r)
        {
            if (r.outcome != DealOutcome.Unlevel || !r.countdownRan || r.stepsRun != rc.CountdownSteps) return null;
            var kind = rc.Terms.Action.Kind;
            if (kind == BossActionKind.ShortenCountdown || kind == BossActionKind.ExtendCountdown)
                return "담판   3.0초 → " + F1(r.stepsRun * ScaleGeometry.Dt) + "초   ·   " + StampPeak(r);
            var reading = rc.CurrentStamp;
            if (!reading.Missed || reading.Samples != r.stepsRun) return null;
            return FirstSlip(reading) + "   ·   " + (reading.MissAngle > 0f ? "보스 쪽 " : "내 쪽 ") +
                F2(Math.Abs(reading.MissAngle)) + "°   /   허용 " + F1(rc.ToleranceDeg) + "°";
        }

        // ───── 성사 ─────

        void Won(DealResult r, float t)
        {
            float x = Math.Max(56f, w * 0.055f), y = h * 0.335f;
            bool great = r.grade >= DealGrade.Great;

            // 등급: 크게 튀어나온다. 완벽은 빛이 터진다
            float gt = t - RewardShow.GradeAt;
            if (gt > 0f)
            {
                string word = RewardText.Grade(r.grade);
                float size = r.grade == DealGrade.Perfect ? 104f : great ? 94f : 82f, ww = HudFonts.Width(HudFont.Black, word, size);
                if (great)
                {
                    float burst = 1f - V3.Step(0f, 0.7f, gt);
                    g.Glow(x + ww * 0.5f, y, ww * (0.75f + 0.25f * burst), 150f, Gold.Fade(0.16f + 0.55f * burst));
                }
                g.Bend(RewardShow.Pop(gt), r.grade == DealGrade.Perfect ? -3f : 0f, x + ww * 0.35f, y);
                if (great) GoldText(word, x, y, size, HudAlign.Left);
                else g.Text(word, x, y, size, Ivory, Ink.Hex(0xE0CBA0), HudAlign.Left, HudFont.Black, 6f, Black.Fade(0.92f), 5f);
                g.Straight();
            }

            // 돈: 첫 금화가 내려앉을 때 튀어나와서, 쌓이는 만큼 올라간다
            int got = (int)Math.Round(r.payoutDueG * (double)V3.Clamp01(v.landed));
            if (got <= 0 || moneyAt > t) moneyAt = t;
            if (got > 0 && t > RewardShow.PourAt)
            {
                float beat = v.landed < 1f ? 1f + 0.03f * V3.Sin(t * 40f) : 1f;
                g.Bend(RewardShow.Pop(t - moneyAt) * beat, 0f, x + 120f, y + 92f);
                GoldText("+" + Money(got), x, y + 92f, 74f, HudAlign.Left);
                g.Straight();
                if (r.sleightG > 0 && t > 0.8f) SleightReceipt(r, x + HudFonts.Width(HudFont.Black, "+" + Money(r.payoutDueG), 74f) + 22f, y + 92f);
            }

            // 얼마나 아슬아슬했나
            if (t > 0.55f)
            {
                float was = g.Alpha(V3.Step(0.55f, 0.8f, t));
                string line = StampPeak(r) + (r.swindledKg > 0.05f ? "  ·  속인 무게 " + F1(r.swindledKg) + "kg" : "");
                if (rc.Terms.RewardPercent != 100 || rc.Terms.Action.Kind == BossActionKind.ShortenCountdown)
                    line = "보스 조건   " + BossClause() + "    ·    " + line;
                g.Text(line, x + 4f, y + 146f, 20f, Ivory, Ivory, HudAlign.Left, HudFont.Sans, 3f, Black.Fade(0.9f), 0f);
                g.Alpha(was);
            }

            // 재주 딱지
            float cx = x, cy = y + 190f;
            for (int i = 0; i < marks.Count; i++)
            {
                float ft = t - RewardShow.FeatAt(i);
                if (ft <= 0f) break;
                float cw = HudFonts.Width(HudFont.Sans, marks[i], 20f) + 22f;
                if (cx + cw > x + Math.Min(520f, w * 0.42f)) { cx = x; cy += 44f; }
                g.Bend(RewardShow.Pop(ft), 0f, cx + cw * 0.5f, cy);
                if (ft < 0.3f) g.Glow(cx + cw * 0.5f, cy, cw * 0.8f, 40f, Gold.Fade(0.5f * (1f - ft / 0.3f)));
                Chip(marks[i], cx, cy, 20f, Gold, 0.20f);
                g.Straight();
                cx += cw + 10f;
            }
            float after = RewardShow.FeatAt(marks.Count);
            cy += marks.Count > 0 ? 56f : 6f;

            // 처음 쓴 수법은 장부에 적힌다
            if (comboNames.Length > 0 && t > after + 0.1f)
            {
                float nt = t - after - 0.1f;
                g.Bend(RewardShow.Pop(nt), 0f, x + 130f, cy);
                g.Glow(x + 160f, cy, 240f, 50f, Rare.Fade(0.10f + 0.40f * (1f - V3.Step(0f, 0.6f, nt))));
                float lw = g.Text("새 수법", x, cy, 21f, Rare, Rare, HudAlign.Left, HudFont.Sans, 3f, Black.Fade(0.9f), 0f);
                float size = Fit(comboNames, w * 0.42f - lw - 16f, 30f);
                g.Text(comboNames, x + lw + 14f, cy, size, Ivory, Ink.Hex(0xE6CCFF), HudAlign.Left, HudFont.Sans, 3.5f, Black.Fade(0.9f), 2f);
                g.Straight();
                cy += 50f;
            }

            // 기세
            int streak = r.committed ? r.streak : rc.Streak + 1;
            if (streak >= 2 && t > after)
            {
                g.Bend(RewardShow.Pop(t - after), 0f, x + 80f, cy);
                g.Text("기세 ×" + streak, x, cy, 34f, Ink.Hex(0xFFD08A), Ink.Hex(0xFF6A2A), HudAlign.Left, HudFont.Black, 4f, Black.Fade(0.92f), 3f);
                g.Straight();
                cy += 46f;
            }
            if (r.committed) Aftermath(r, x, cy);
            Next(x, true);
        }

        // ───── 실패 ─────

        void Lost(DealResult r, float t)
        {
            float x = Math.Max(56f, w * 0.055f), y = h * 0.36f, ft = t - RewardShow.FailWordAt;
            bool close = r.nearMiss && r.outcome == DealOutcome.Unlevel;
            if (ft > 0f)
            {
                string word = close ? "아깝다!" : ItemText.Outcome(r.outcome);
                float size = 88f, ww = HudFonts.Width(HudFont.Black, word, size);
                float shake = !v.reduceMotion && ft < 0.35f && r.outcome == DealOutcome.Collapse ? V3.Sin(ft * 90f) * 9f * (1f - ft / 0.35f) : 0f;
                g.Bend(RewardShow.Pop(ft), 0f, x + ww * 0.35f, y);
                if (close) g.Text(word, x + shake, y, size, Ink.Hex(0xFFE3B0), Ink.Hex(0xFF9A3C), HudAlign.Left, HudFont.Black, 6f, Black.Fade(0.92f), 5f);
                else g.Text(word, x + shake, y, size, Ink.Hex(0xFFB3A0), Ink.Hex(0xD0322A), HudAlign.Left, HudFont.Black, 6f, Black.Fade(0.92f), 5f);
                g.Straight();
                float was = g.Alpha(V3.Step(0.12f, 0.32f, ft));
                float ly = y + 74f;
                if (failMiss.Length > 0) { Caption(failMiss, x + 4f, ly, 32f, HudAlign.Left); ly += 44f; }
                if (failedClock != null) { Caption(failedClock, x + 4f, ly, 23f, HudAlign.Left, GoldTop); ly += 36f; }
                if (failHint.Length > 0) { Caption(failHint, x + 4f, ly, 25f, HudAlign.Left); ly += 42f; }
                g.Alpha(was);
                if (r.committed) Aftermath(r, x, ly + 6f);
            }

            // 되감기: 2초 안에 정한다. 고리가 줄어든다
            if (rc.CanRewind)
            {
                float left = V3.Clamp01(1f - rc.StateTime / Math.Max(0.1f, rc.rules.rewindWindowSec));
                float bw = 330f, bx = w * 0.5f - bw * 0.5f, by = h - 168f, beat = 0.5f + 0.5f * V3.Sin(v.clock * 14f);
                g.Glow(w * 0.5f, by + 42f, 300f, 110f, Ice.Fade(0.20f + 0.25f * beat));
                g.Bend(1f + 0.025f * beat, 0f, w * 0.5f, by + 42f);
                Button(bx, by, bw, 84f, "◀◀ 되감기", Look.Red, HudAct.Rewind, key: "R", size: 36f);
                g.Straight();
                g.Ring(bx - 40f, by + 42f, 26f, 26f, Black.Fade(0.6f));
                g.Ring(bx - 40f, by + 42f, 26f, 7f, Ink.Mix(Red, Ice, left), 0f, 360f * left);
                int cost = ItemText.NextRewindCost(rc);
                string hint = cost > 0 ? "되감으면 의심 *+" + cost + "*  ·  남은 기회 *" + rc.RewindLeft + "번*"
                    : "다시 놓을 수 있다. 남은 되감기 *" + rc.RewindLeft + "번*";
                Caption(hint, w * 0.5f, by + 112f, 21f);
                Button(w - Edge - 190f, h - 60f, 190f, 42f, "그냥 넘어간다", Look.Quiet, HudAct.Confirm, key: "Enter", size: 16f);
            }
            else Next(x, false);
        }

        /// <summary>확정 뒤 의심과 손실을 표시한다. 감시를 피한 경우 기존 수치 옆에서 원인을 알려 준다.</summary>
        void Aftermath(DealResult r, float x, float y)
        {
            Ink first = r.suspicionAdded > 0 ? Ink.Hex(0xFFB3A0) : Green;
            for (int i = 0; i < lines.Count && i < 6; i++)
                g.Text(lines[i], x + 4f, y + i * 28f, 19f, i == 0 ? first : Ivory, i == 0 ? first : Ivory, HudAlign.Left, HudFont.Sans, 3f, Black.Fade(0.9f), 0f);
            // A receipt only. No extra feat, money, timing change or implied
            // immunity to the independent repeat and exposure penalties.
            var watch = rc.Terms.WatchedTag;
            if (r.outcome == DealOutcome.Success && !r.busted && watch != ItemTag.None && (r.tags & watch) == 0)
            {
                float left = x + HudFonts.Width(HudFont.Sans, lines[0], 19f) + 22f;
                Chip(ItemText.TagName(watch) + " 감시 회피!", left, y, 18f, Green, .26f);
            }
        }

        /// <summary>거래가 남긴 것을 한 줄씩. 첫 줄은 늘 의심이다.</summary>
        void ResultLines(DealResult r, List<string> to)
        {
            if (r.suspicionReset) to.Add("의심을 태워 없앴다. 지금 " + r.suspicionAfter + "%");
            else if (r.suspicionAdded > 0) to.Add("의심 +" + r.suspicionAdded + "  →  " + r.suspicionAfter + "%");
            else if (r.suspicionAfter > 0) to.Add("의심 " + r.suspicionAfter + "% 유지");
            else to.Add("아무도 의심하지 않는다");
            if (rc.Guard == Parry.Beaten && r.countdownRan)
                to.Add((rc.LiftStep > 0 ? "천을 들켰다" : rc.Returning ? "금화 소리에 돌아봤다" : "검사를 놓쳤다") +
                    "  ·  기본 의심 +" + rc.RaidPenalty);
            if (rc.Terms.Action.Kind == BossActionKind.SuspicionPressure) to.Add(BossClause());
            if ((r.tags & rc.Terms.WatchedTag) != 0) to.Add(ItemText.TagName(rc.Terms.WatchedTag) + " 감시 적중   ·   의심 +" + BossTerms.WatchCost + " 포함");
            if (r.tabPaidG > 0) to.Add("거래값에서 외상 " + Money(r.tabPaidG) + "를 떼였다");
            if (r.counterNewlyActive) to.Add("보스가 눈치챘다: 다음부터 " + ItemText.Counter(rc.boss.counter.kind));
            if (r.newSealedTags != ItemTag.None) to.Add("다음부터 봉인: " + ItemText.Tags(r.newSealedTags));
            if (r.newInspectTags != ItemTag.None) to.Add("다음부터 꼼꼼히 본다: " + ItemText.Tags(r.newInspectTags));
            if (r.brokenCount > 0) to.Add("부서졌다: " + string.Join(", ", r.brokenNames.ToArray()));
            if (r.exposedCount > 0) to.Add("들킨 소품 " + r.exposedCount + "개" + (r.exposedContraband > 0 ? ", 그중 밀수품 " + r.exposedContraband + "개" : ""));
            if (r.contrabandVoid) to.Add("밀수품이 보여서 거래가 깨졌다");
            if (r.clothStripped) to.Add("흔적이 많아 천을 벗겨 봤다");
            if (r.knocked && r.bellRung) to.Add("흔적이 보여 두드려 봤다" + (r.inspectBonus > 0 ? " (아는 수라 흔적 +" + r.inspectBonus + ")" : ""));
            if (r.probeDetected > 0) to.Add("청진기가 녹는 속 " + r.probeDetected + "개를 들었다");
            if (r.livingMoves > 0 && rc.boss.livingMoveAdd > 0) to.Add("산 것이 " + r.livingMoves + "번 움직이는 소리를 들었다");
            if (r.swung) to.Add("너무 크게 흔들렸다 (" + F1(r.maxAbsDeg) + "°)");
            // lv1 compares neighbouring deals. The boss can also quote a larger count for the act.
            if (r.lv1) to.Add("직전 거래와 수법이 겹쳤다");
            if (r.rewindPenalty) to.Add("악마는 되감은 것을 안다");
            if (r.coverBurned) to.Add("성화에 천이 탔다");
            if (r.thrown) to.Add("던진 소품은 돌아오지 않는다");
            if (r.burned && !r.suspicionReset)
            {
                string limit = rc.CountdownSteps == ScaleGeometry.Steps ? "3" : F1(rc.CountdownSteps * ScaleGeometry.Dt);
                to.Add(limit + "초를 못 채워 의심은 타지 않았다");
            }
            if (r.acidCorroded > 0) to.Add("새어 나온 염산이 소품 " + r.acidCorroded + "개를 삭였다");
            // 이 거래의 의심을 풀이한 줄들 뒤에 온다. 막이 끝나면 다음 보스는 다른 값을 매기므로 약속하지 않는다
            if (r.slipped && !r.busted && !rc.IsLastRoundOfAct) to.Add("얕보였다: 다음에 들키면 의심이 덜 오른다");
        }

        /// <summary>다음으로 넘어가는 단추와 남은 시간.</summary>
        void Next(float x, bool won)
        {
            float wait = rc.StateTime;
            if (wait < 0.35f) return;
            float was = g.Alpha(V3.Step(0.35f, 0.6f, wait));
            Button(w - Edge - 250f, h - 84f, 250f, 62f, won ? "챙겨 가자" : "다음으로", won ? Look.Gold : Look.Plain, HudAct.Confirm, key: "Space", size: 25f);
            if (v.canReplay && !v.fileExport)
                Button(Edge, h - 84f, 294f, 62f, "15초 다시 보기", Look.Quiet, HudAct.Replay, size: 25f);
            else if (v.canReplay)
            {
                Button(Edge, h - 60f, 176f, 42f, "15초 다시 보기", Look.Quiet, HudAct.Replay, size: 16f);
                Button(Edge + 184f, h - 60f, 110f, 42f, v.exporting ? "저장 중" : "내보내기", Look.Quiet, HudAct.Export, !v.exporting, size: 16f);
            }
            g.Alpha(was);
        }
    }
}
