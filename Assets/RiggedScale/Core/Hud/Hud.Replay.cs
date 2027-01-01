using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 15초 리플레이의 자막. 한 거래를 짧은 영화처럼 이야기한다: 거짓말, 내가, 3초, 도장, 결과, 돈, 제목.
    /// 내보내는 그림은 시각마다 따로 찍으므로 기억하는 값(Slide, Age) 없이 t만 보고 그린다.
    /// </summary>
    public sealed partial class Hud
    {
        ReplayClip clip;

        /// <summary>컷의 t초의 화면. exporting이면 닫는 법과 진행 줄을 그리지 않는다.</summary>
        public void BuildReplay(HudView view, ReplayClip clip, float t, bool exporting, float dt)
        {
            v = view;
            rc = view.rc;
            w = view.w;
            h = view.h;
            this.dt = Math.Max(0f, Math.Min(0.1f, dt));
            this.clip = clip;
            hot = default(HudHit);
            held = default(HudHit);
            g.Clear();
            if (clip == null || clip.steps <= 0) return;
            ReplayPart part = ReplayCut.PartAt(t);
            float pt = ReplayCut.PartTime(t);
            // 자막이 읽히게 아래를 어둡게
            if (part < ReplayPart.Money) g.Box(0f, h * 0.56f, w, h * 0.44f, Black.Fade(0f), Black.Fade(0.72f), 0f, 0f, default(Ink));
            switch (part)
            {
                case ReplayPart.Placement: ReplaySetup(pt); break;
                case ReplayPart.Countdown: ReplayHold(t, pt); break;
                case ReplayPart.Stamp: ReplaySlam(pt); break;
                case ReplayPart.Collapse: ReplayOutcome(pt); break;
                case ReplayPart.Money: ReplayLedger(t, pt); break;
                case ReplayPart.Logo:
                case ReplayPart.Done: ReplayLogo(t, part == ReplayPart.Done ? 3f : pt); break;
            }
            if (exporting) return;
            Button(w - Edge - 184f, Edge, 184f, 66f, "닫기", Look.Plain, HudAct.CloseReplay, key: "Esc", size: 25f);
            float k = V3.Clamp01(t / ReplayCut.TotalSec);
            g.Box(0f, h - 5f, w, 5f, Black.Fade(0.6f));
            if (k > 0.002f) g.Box(0f, h - 5f, w * k, 5f, Gold, GoldBottom, 0f, 0f, default(Ink));
        }

        // ───── 자막 ─────

        const float SubY = 0.80f;                       // 자막의 높이 (화면 높이의 비율)

        /// <summary>
        /// 큰 자막 하나: from부터 to까지. 튀어나와 조금씩 다가오다가 뚝 끊긴다. 영화의 컷처럼 앞뒤가 겹치지 않는다.
        /// </summary>
        void ReplayLine(string s, float t, float from, float to, float size, float dy = 0f, Ink? color = null)
        {
            if (t < from || t >= to) return;
            float age = t - from, was = g.Alpha(V3.Step(0f, 0.08f, age));
            g.Bend(RewardShow.Pop(age + 0.03f) * (1f + 0.018f * age), 0f, w * 0.5f, h * SubY + dy);
            Caption(s, w * 0.5f, h * SubY + dy, size, HudAlign.Center, color);
            g.Straight();
            g.Alpha(was);
        }

        /// <summary>도장 구간에서 허용을 얼마나 넘겼는가 (도). 버텼으면 0 이하.</summary>
        float MissDeg()
        {
            float worst = 0f;
            for (int s = Math.Min(clip.JudgeStartStep, clip.steps - 1); s < clip.steps; s++) worst = Math.Max(worst, Math.Abs(clip.thetaDeg[s]));
            return worst - clip.toleranceDeg;
        }

        bool ClipWon { get { return clip.outcome == DealOutcome.Success; } }
        bool ClipNear { get { return clip.outcome == DealOutcome.Unlevel && MissDeg() <= Rewards.NearMissDeg; } }

        // ───── 0~3초: 배치 ─────

        void ReplaySetup(float t)
        {
            // 첫 자막 위에 몇 번째 거래의 누구인가
            float was = g.Alpha(V3.Step(0.05f, 0.4f, t));
            float x = 34f, y = 46f;
            GoldText(clip.bossName, x, y, 40f, HudAlign.Left, HudFont.Serif, 4f);
            g.Text(clip.dealNumber + "번째 거래", x + 2f, y + 38f, 20f, Ivory, Ivory, HudAlign.Left, HudFont.Sans, 3f, Black.Fade(0.9f), 0f);
            g.Alpha(was);
            ReplayLine("저울은 *거짓말*을 못 해.", t, 0.15f, 1.65f, 64f);
            ReplayLine("그래서… *내가* 하지.", t, 1.75f, 3f, 64f);
        }

        // ───── 3~6초: 버티기 ─────

        void ReplayHold(float t, float pt)
        {
            int step = ReplayCut.StepAt(clip, t), total = Math.Max(1, clip.countdownSteps), stamp = clip.stampStartStep;
            float theta = Math.Abs(clip.ThetaAt(step)), left = Math.Max(0f, (total - step) * ScaleGeometry.Dt);
            bool window = step >= stamp;
            bool inside = !StampReading.Outside(theta, clip.toleranceDeg);
            var reading = clip.StampAt(step + 1);
            float cy = h * SubY;

            // 남은 초: 숫자는 자막 위에서 바뀔 때마다 튄다
            if (!window)
            {
                float whole = (float)Math.Ceiling(left), age = whole - left;
                g.Bend(1f + 0.4f * (1f - V3.Step(0f, 0.2f, age)), 0f, w * 0.5f, cy - 104f);
                g.Text(((int)whole).ToString(), w * 0.5f, cy - 104f, 110f, Ivory, Ink.Hex(0xE8D3A8), HudAlign.Center, HudFont.Black, 7f, Black.Fade(0.92f), 4f);
                g.Straight();
            }
            float from = clip.clothStripped ? 1.0f : 0f, edge = ReplayCut.TimeOfStep(clip, stamp) - ReplayCut.PlacementEnd;
            if (clip.clothStripped) ReplayLine("보스가 *천*을 벗겼다.", pt, 0f, 1f, 54f);
            if (!window)
            {
                float turn = from + (edge - from) * 0.5f;
                ReplayLine("*" + (total * ScaleGeometry.Dt).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "초*만 버티면 돼.", pt, from, turn, 56f);
                // 뒤 자막은 그때의 기울기를 말한다: 보이는 저울과 어긋나지 않게
                if (reading.Missed) ReplayLine("*판정 이탈*…", pt, turn, edge, 56f, 0f, Ink.Hex(0xFFD0C0));
                else if (inside) ReplayLine("숨도 *쉬지 마*.", pt, turn, edge, 56f);
                else ReplayLine("*기운다*…", pt, turn, edge, 56f, 0f, Ink.Hex(0xFFD0C0));
                return;
            }
            // 도장 구간: 한 낱말이 화면을 쥔다
            float shake = inside || v.reduceMotion ? 0f : V3.Sin(t * 60f) * 7f, beat = 1f + 0.035f * V3.Sin(t * 18f);
            g.Bend(beat * RewardShow.Pop(pt - edge + 0.03f), 0f, w * 0.5f, cy - 20f);
            if (reading.Missed) RedText("판정 이탈", w * 0.5f + shake, cy - 20f, 106f);
            else if (inside) GoldText("버텨!", w * 0.5f, cy - 20f, 118f, HudAlign.Center);
            else RedText("기운다!", w * 0.5f + shake, cy - 20f, 118f);
            g.Straight();
        }

        void RedText(string s, float x, float y, float size)
        {
            g.Text(s, x, y, size, Ink.Hex(0xFFB3A0), Ink.Hex(0xD0322A), HudAlign.Center, HudFont.Black, size * 0.07f, Black.Fade(0.92f), size * 0.05f);
        }

        // ───── 6~6.5초: 도장 ─────

        void ReplaySlam(float t)
        {
            float flash = 1f - V3.Step(0f, 0.16f, t), cy = h * SubY - 20f;
            string word = clip.stamped ? "쾅!" : "와르르!";
            // 화면 전체를 덮으면 검은 구석이 잿빛으로 뜬다: 도장 자리에서만 번쩍인다
            if (flash > 0f) g.Glow(w * 0.5f, cy, w * 0.40f, h * 0.55f, Ink.Hex(0xFFF1D0).Fade(0.55f * flash));
            g.Bend(1f + 0.9f * (1f - V3.Step(0f, 0.09f, t)), clip.stamped ? -4f : 5f * V3.Sin(t * 50f), w * 0.5f, cy);
            if (clip.stamped) g.Text(word, w * 0.5f, cy, 170f, Ivory, Ink.Hex(0xE8D3A8), HudAlign.Center, HudFont.Black, 10f, Black.Fade(0.94f), 7f);
            else RedText(word, w * 0.5f, cy, 150f);
            g.Straight();
        }

        // ───── 6.5~9초: 결과 ─────

        void ReplayOutcome(float t)
        {
            float cy = h * SubY - 44f, size = 124f;
            string word, says;
            if (ClipWon)
            {
                word = RewardText.Grade(clip.grade);
                says = clip.grade >= DealGrade.Great ? "보스는 *아무것도* 몰라." : clip.grade == DealGrade.Good ? "보스가 *고개를* 끄덕였다." : "보스가 *한참* 노려봤다.";
                float burst = 1f - V3.Step(0f, 0.7f, t), ww = HudFonts.Width(HudFont.Black, word, size);
                g.Glow(w * 0.5f, cy, ww * (0.7f + 0.3f * burst), 170f, Gold.Fade(0.16f + 0.55f * burst));
            }
            else if (ClipNear)
            {
                word = "아깝다!";
                says = "*" + F2(Math.Max(0.01f, MissDeg())) + "°*만 덜 기울었어도.";
            }
            else if (clip.outcome == DealOutcome.Collapse)
            {
                word = "무너졌다";
                says = "욕심이 *무거웠다*.";
            }
            else if (clip.outcome == DealOutcome.Unlevel)
            {
                word = "들통났다";
                says = "저울이 *다 불었다*.";
            }
            else
            {
                word = ItemText.Outcome(clip.outcome);
                says = "이번 거래는 *없던 일*이다.";
            }
            float shake = !ClipWon && t < 0.35f ? V3.Sin(t * 90f) * 10f * (1f - t / 0.35f) : 0f;
            g.Bend(RewardShow.Pop(t + 0.02f) * (1f + 0.02f * t), ClipWon && clip.grade == DealGrade.Perfect ? -2.5f : 0f, w * 0.5f, cy);
            if (ClipWon) GoldText(word, w * 0.5f, cy, size, HudAlign.Center);
            else if (ClipNear) g.Text(word, w * 0.5f, cy, size, Ink.Hex(0xFFE3B0), Ink.Hex(0xFF9A3C), HudAlign.Center, HudFont.Black, 8f, Black.Fade(0.92f), 6f);
            else RedText(word, w * 0.5f + shake, cy, size);
            g.Straight();
            ReplayLine(says, t, 0.55f, 2.5f, 46f, 62f);
        }

        // ───── 9~12초: 돈 ─────

        void ReplayLedger(float t, float pt)
        {
            float cx = w * 0.5f, k = ReplayCut.MoneyProgress(t), was = g.Alpha(V3.Step(0f, 0.15f, pt));
            g.Box(0f, 0f, w, h, Black.Fade(0.30f), Black.Fade(0.66f), 0f, 0f, default(Ink));
            g.Alpha(was);
            int cash = ReplayCut.CashShown(clip, t), debt = ReplayCut.DebtLeftShown(clip, t), gain = clip.cashAfterG - clip.cashBeforeG;
            float beat = k > 0f && k < 1f ? 1f + 0.025f * V3.Sin(t * 45f) : 1f, y = h * 0.33f;
            bool paid = gain > 0;

            // 현금: 올라가는 숫자가 주인공이다
            Shout("현금", cx, y - 92f, 26f, Muted);
            if (paid) g.Glow(cx, y, 420f, 130f, Gold.Fade(0.20f + 0.18f * (1f - k)));
            g.Bend(beat * RewardShow.Pop(pt + 0.03f), 0f, cx, y);
            if (paid) GoldText(Money(cash), cx, y, 136f, HudAlign.Center);
            else g.Text(Money(cash), cx, y, 136f, Ivory, Ink.Hex(0xC9B48E), HudAlign.Center, HudFont.Black, 9f, Black.Fade(0.92f), 6f);
            g.Straight();
            if (gain != 0)
            {
                float a = g.Alpha(V3.Step(0.25f, 0.45f, pt));
                Shout((gain > 0 ? "+" : "−") + Money(Math.Abs(gain)), cx, y + 88f, 36f, gain > 0 ? Green : Red);
                g.Alpha(a);
            }

            if (clip.sleightG > 0)
                Shout("거래값에 슬쩍 " + Money(clip.sleightG) + " 포함", cx, y + 130f, 23f, GoldTop);

            // 남은 빚: 줄어드는 만큼 막대가 짧아진다
            float dy = h * 0.33f + 178f, bw = 520f, full = Math.Max(1, clip.debtG);
            Shout("남은 빚", cx - bw * 0.5f, dy, 26f, Muted, HudAlign.Left);
            Shout(debt == 0 ? "없다" : Money(debt), cx + bw * 0.5f, dy, 38f, debt == 0 ? Green : Ivory, HudAlign.Right);
            float ratio = V3.Clamp01(debt / full);
            g.Box(cx - bw * 0.5f, dy + 30f, bw, 16f, Black.Fade(0.8f), Black.Fade(0.6f), 8f, 1.5f, BrassDim);
            if (ratio > 0.005f) g.Box(cx - bw * 0.5f + 2f, dy + 32f, Math.Max(12f, (bw - 4f) * ratio), 12f, Red, RedDeep, 6f, 0f, default(Ink));

            // 의심은 실패의 값이다
            int rise = clip.suspicionAfter - clip.suspicionBefore;
            if (rise != 0) Shout("의심 " + clip.suspicionBefore + "% → " + clip.suspicionAfter + "%", cx, dy + 82f, 26f, rise > 0 ? Ink.Hex(0xFFB3A0) : Green);
            string says = paid ? (debt == 0 ? "빚은 이걸로 *끝이다*." : "빚이 *줄어든다*.") : rise > 0 ? "오늘은 *눈총*만 벌었다." : "오늘은 *빈손*이다.";
            ReplayLine(says, pt, 0.7f, 3f, 52f, 20f);
        }

        void Shout(string s, float x, float y, float size, Ink c, HudAlign align = HudAlign.Center)
        {
            g.Text(s, x, y, size, c, c, align, HudFont.Sans, Math.Max(3f, size * 0.11f), Black.Fade(0.92f), 1.5f);
        }

        // ───── 12~15초: 제목 ─────

        void ReplayLogo(float t, float pt)
        {
            float a = ReplayCut.LogoAlpha(t), cx = w * 0.5f, cy = h * 0.44f, was = g.Alpha(a);
            g.Box(0f, 0f, w, h, Ink.Hex(0x0A0506, 0.93f), Ink.Hex(0x050203, 0.96f), 0f, 0f, default(Ink));
            float breath = 0.5f + 0.5f * V3.Sin(pt * 2.2f), size = 142f, open = V3.Step(0.15f, 0.9f, pt);
            g.Glow(cx, cy, 560f, 210f, Gold.Fade(0.13f + 0.06f * breath));
            g.Bend(1.05f - 0.05f * V3.Step(0f, 0.5f, pt) + 0.008f * pt, 0f, cx, cy);
            GoldText("사기꾼의 저울", cx, cy, size, HudAlign.Center, HudFont.Serif, 5f);
            g.Straight();
            // 제목 밑의 저울대: 가운데에서 양쪽으로 열린다
            float half = 330f * open, by = cy + 104f;
            if (half > 1f)
            {
                g.Box(cx - half, by, half * 2f, 2f, Brass);
                g.Glow(cx, by, half * 0.7f, 7f, Gold.Fade(0.6f));
                g.Ring(cx, by + 1f, 6f, 6f, Gold);
                g.Ring(cx - half, by + 1f, 4f, 4f, Brass);
                g.Ring(cx + half, by + 1f, 4f, 4f, Brass);
            }
            g.Alpha(a * V3.Step(0.45f, 0.8f, pt));
            Spaced("SCALES OF THE SWINDLER", cx, by + 46f, 30f, 8f, Ivory);
            g.Alpha(was);
        }

        static readonly string[] spacedLetters = new string[128];

        /// <summary>글자 사이를 벌려 쓴 영문 한 줄.</summary>
        void Spaced(string s, float cx, float y, float size, float gap, Ink c)
        {
            float x = cx - (HudFonts.Width(HudFont.Sans, s, size) + gap * (s.Length - 1)) * 0.5f;
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch != ' ') g.Text(spacedLetters[ch] ?? (spacedLetters[ch] = ch.ToString()), x, y, size, c);
                x += HudFonts.Advance(HudFont.Sans, ch) * size * 0.001f + gap;
            }
        }
    }
}
