using System;

namespace RiggedScale.Core
{
    public sealed partial class Hud
    {
        string RushThreat()
        {
            switch (rc.Rush.Stage)
            {
                case 0: return "놈이 천을 들추려 한다";
                case 1: return "작은 소리도 놓치지 않는다";
                case 2: return "파도에 맞춰 접시를 친다";
                case 3: return "불길 아래 추를 뒤진다";
                default: return "악마가 직접 무게를 잰다";
            }
        }

        void RushHeader(float y)
        {
            RushRun q = rc.Rush;
            Panel(Edge, y, PlateW, PlateH);
            GoldText(rc.boss.displayName, Edge + 18f, y + 32f, 32f, HudAlign.Left, HudFont.Serif);
            g.Text("한탕 승부    " + (q.Stage + 1) + " / 5", Edge + 18f, y + 69f, 21f, Ivory);
            for (int i = 0; i < 5; i++)
            {
                float at = Edge + PlateW - 25f - (4 - i) * 28f;
                g.Ring(at, y + 66f, 8f, i < q.Stage ? 8f : 2f, i <= q.Stage ? Gold : Brass);
                if (i == q.Stage) g.Ring(at, y + 66f, 4f, 4f, GoldTop);
            }
            float x = w - Edge - 330f;
            Panel(x, y, 330f, PlateH);
            g.Text("판돈", x + 20f, y + 31f, 23f, Ivory);
            GoldText(Money(q.Pot), x + 235f, y + 31f, 31f, HudAlign.Right, HudFont.Black);
            g.Text("×" + q.Multiplier, x + 312f, y + 30f, 27f, GoldTop, HudAlign.Right, HudFont.Black);
            g.Text("금고", x + 20f, y + 69f, 21f, Ice);
            g.Text(Money(q.Bank), x + 310f, y + 69f, 24f, Ice, HudAlign.Right);
        }

        void RushHelp(float y)
        {
            const float bw = 346f;
            string hint = rc.Rush.Hint(rc.layout);
            bool next = hint.Length > 0;
            int left = rc.bag.items.Count - rc.layout.placed.Count;
            bool can = rc.CanRingBell(out _);
            g.Box(Edge, y, bw, next ? 195f : 151f, PanelTop, PanelBottom, 12f, 1.5f, Brass);
            g.Text(next ? left == 0 ? "직접 놓은 배치" : "남은 소품   " + left + "개" : can ? "준비 완료" : "배치를 확인하세요", Edge + 19f, y + 31f, 28f, next ? GoldTop : Green, HudAlign.Left, HudFont.Black);
            if (next)
            {
                g.Text(left == 0 ? "이대로 종을 치거나 다시 놓으세요" : "직접 놓거나 아래를 눌러 보세요", Edge + 19f, y + 71f, 21f, Ivory);
                Button(Edge + 12f, y + 98f, bw - 24f, 83f, hint, Look.Gold, HudAct.Assist, key: "H", size: 26f);
            }
            else
            {
                g.Text("종을 치고 바로 시선을 돌리세요", Edge + 18f, y + 74f, 22f, Ivory);
                g.Text(v.touch ? "왼쪽 아래  ·  시선 돌리기" : "왼쪽 아래  ·  시선 돌리기  [ F ]", Edge + 18f, y + 114f, 23f, GoldTop);
            }
        }

        string RaidLine()
        {
            if (BossChoreography.Uncovers(rc)) return "흔적이 많아 *천이 벗겨진다*";
            if (rc.Defended)
            {
                switch (rc.boss.id)
                {
                    case Stage2Content.AppraiserId: return "“잠깐. 전차가 오는군.”";
                    case Stage2Content.CaptainId: return "“갑판에 누가 있나?”";
                    case Stage2Content.ZealotId: return "“불이 흔들렸다.”";
                    case Stage2Content.DevilId: return "“누가 내 이름을 불렀지?”";
                    default: return "“밖에 누가 왔나?”";
                }
            }
            if (rc.ReadTrick) return "“또 같은 수작이군.”";
            switch (rc.Threat)
            {
                case Raid.Lift: return "“금 거래에 웬 천이야?”";
                case Raid.Listen: return "“속이 빈 소리가 나는데.”";
                case Raid.Heel: return "“한 번 흔들어 볼까?”";
                case Raid.Ember: return "“불 앞에서도 떳떳한가?”";
                case Raid.Claw: return "“네 목숨도 달아 주마.”";
                default: return "“접시 좀 보자.”";
            }
        }

        void GuardBar()
        {
            float bw = Math.Min(368f, w * .5f - 270f), x = Edge, y = h - 136f;
            float cx = x + bw * .5f;
            bool counter = rc.CounterNow;
            if (!rc.CanDistract)
            {
                if (rc.Guard == Parry.Waiting) return;
                bool good = rc.Defended, best = rc.Guard == Parry.Counter;
                Ink tint = best ? GoldTop : good ? Green : Ink.Hex(0xFF8269);
                string answer = best ? "역공!" : good ? "시선 분산 성공" : "들켰다!";
                string note = best ? (rc.Rush != null ? "성사 시  +40G  × " + rc.Rush.Multiplier : "두 번째 금빛 칸 확대")
                    : good ? rc.WillLookBack ? "슬쩍하면 다시 검사!" : "이제 금빛 칸을 노려라" : rc.Rush != null ? "되감기로 한 번 더" : "의심 증가  ·  되감기 가능";
                if (good && rc.Rush == null && !rc.HasGoldAhead)
                {
                    float hold = (rc.CountdownSteps - rc.JudgeStartStep) * ScaleGeometry.Dt;
                    note = rc.CurrentStamp.Missed ? (rc.CanRewind ? "수평 이탈  ·  되감기 가능" : "수평 이탈")
                        : "마지막 " + F1(hold) + "초   ±" + F1(rc.ToleranceDeg) + "°";
                }
                if (!good && !rc.CanRewind) note = rc.Rush != null ? "판돈을 잃는다" : "추가 의심 발생";
                float age = (rc.StepIndex - rc.GuardStep) * ScaleGeometry.Dt;
                float pop = v.reduceMotion ? 1f : RewardShow.Pop(age);
                if (age < .5f && !v.reduceMotion)
                    g.Glow(cx, y + 56f, bw * .65f, 98f, tint.Fade(.33f * (1f - age * 2f)));
                g.Box(x, y, bw, 116f, PanelTop, PanelBottom, 12f, 2f, tint);
                g.Bend(pop, 0f, cx, y + 39f);
                g.Text(answer, cx, y + 39f, 31f, tint, HudAlign.Center, HudFont.Black);
                g.Straight();
                g.Text(note, cx, y + 83f, 21f, Ivory, HudAlign.Center);
                return;
            }

            var hit = new HudHit { x = x, y = y, w = bw, h = 116f, act = HudAct.Distract, on = true, press = true };
            g.Hit(hit);
            Ink trim = counter ? GoldTop : Ink.Hex(0xFF9671);
            g.Glow(cx, y + 55f, bw * .69f, 103f, (counter ? Gold : Red).Fade(counter ? .32f : .16f));
            g.Box(x, y, bw, 116f, counter ? Ink.Hex(0x66410E) : RedDeep, PanelBottom, 12f, 3f, trim);
            g.Text(counter ? "지금 역공!" : "시선 돌리기", cx - (v.touch ? 0f : 12f), y + 31f, 30f, Ivory, HudAlign.Center, HudFont.Black);
            if (!v.touch) KeyCap("F", x + bw - 50f, y + 19f, 32f, trim);
            float rail = bw - 40f, danger = rc.StepIndex / (float)rc.StrikeStep;
            g.Box(x + 20f, y + 58f, rail, 14f, Black, 6f);
            float start = rc.CounterStart / (float)rc.StrikeStep;
            g.Box(x + 20f + rail * start, y + 58f, rail * (1f - start), 14f, Gold, 4f);
            g.Box(x + 18f + rail * danger, y + 52f, 5f, 26f, Ivory, 2f);
            string tell = rc.Returning ? "다시 본다!" : rc.SpottedHand ? "손을 봤다!" : rc.ReadTrick ? "수법을 읽었다!" : rc.Threat == Raid.Lift ? "천을 들춘다!" :
                rc.Threat == Raid.Listen ? "납 소리를 듣는다!" : "접시를 친다!";
            g.Text(counter ? (rc.Rush != null ? "성사하면  +40G" : "두 번째 기회 확대") : tell + "  ·  눌러서 막기", cx, y + 96f, 20f, Ivory, HudAlign.Center);
        }

        void RushVerdict()
        {
            RushRun q = rc.Rush;
            float t = rc.StateTime, cx = w * .5f, cy = h * .5f;
            bool lost = q.Lost, last = q.Cleared;
            bool ready = t >= .5f;
            Ink light = lost ? Ink.Hex(0xFF9774) : GoldTop;
            float show = lost || v.reduceMotion ? 1f : V3.Step(.20f, .53f, t);
            if (show <= 0f) return;
            float was = g.Alpha(show);
            g.Box(0f, 0f, w, h, Black.Fade(lost ? .66f : .23f));
            if (!lost) g.Glow(cx, cy - 38f, 663f, 364f, Gold.Fade(.14f));
            const float half = 417f;
            Panel(cx - half, cy - 266f, 2f * half, 532f);
            g.Text("한탕 승부     " + (q.Stage + 1) + " / 5     ·     " + rc.boss.displayName, cx, cy - 217f, 24f, light, HudAlign.Center);
            string title = lost ? q.LostG > 0 ? "판돈을 뺏겼다" : "사기가 들통났다" :
                last ? "악마까지 속였다" : rc.Guard == Parry.Counter ? "완벽한 역공" : "한탕 성공";
            g.Text(title, cx, cy - 150f, 56f, Ivory, HudAlign.Center, HudFont.Serif);
            int count = lost ? q.LostG : last ? q.Total : q.Earned;
            if (!lost && !v.reduceMotion)
            {
                count = (int)Math.Round(count * V3.Step(.26f, .71f, t));
                g.Bend(RewardShow.Pop(Math.Max(0f, t - .64f)), 0f, cx, cy - 57f);
            }
            if (lost)
            {
                string reason = rc.LiftStep > 0 ? "천 아래 납 " + rc.Result.exposedCount + "개"
                    : rc.Guard == Parry.Beaten ? "검사를 놓쳤다" : rc.Result.exposedCount > 0 ? "숨기지 못한 납" : "기울어진 저울";
                g.Text(q.LostG > 0 ? "-" + Money(count) : reason, cx, cy - 57f, 61f, light, HudAlign.Center, HudFont.Black);
            }
            else GoldText((last ? "" : "+") + Money(count), cx, cy - 57f, 80f, HudAlign.Center, HudFont.Black);
            g.Straight();
            string detail = lost ? (rc.Guard == Parry.Beaten ? "다음엔 종을 친 직후 시선을 돌리세요" :
                rc.Result.exposedCount > 0 ? "납이 드러났습니다. 천으로 두 덩이를 덮으세요" : "추천 배치로 무게를 다시 맞춰 보세요") :
                (q.Multiplier > 1 ? "( 거래 " : "거래 ") + Money(rc.Result.payoutG - rc.Result.sleightG) + (rc.Guard == Parry.Counter ? "  +  역공 40G" : "") +
                (rc.Result.sleightG > 0 ? "  +  슬쩍 " + Money(rc.Result.sleightG) : "") + (q.Multiplier > 1 ? " )   ×   " + q.Multiplier : "");
            g.Text(detail, cx, cy + 24f, 25f, Ivory, HudAlign.Center);
            string stakes = lost ? "금고 " + Money(q.Bank) + " 보존   ·   같은 상대부터 재도전" :
                last ? "역공 " + q.Counters + "회   ·   도전 " + q.Attempts + "회   ·   최고 " + Money(Math.Max(q.Total, v.rushBest)) :
                "금고 " + Money(q.Bank) + "    ·    판돈 " + Money(q.Pot) + "    ·    실패하면 판돈 몰수";
            g.Text(stakes, cx, cy + 84f, 23f, lost ? Ice : GoldTop, HudAlign.Center);
            bool end = lost || last;
            Button(cx - 372f, cy + 142f, 355f, 84f, end ? "처음 화면" : "금고에 넣고 계속", Look.Plain,
                end ? HudAct.Door : HudAct.Bank, ready, size: 27f);
            Button(cx + 17f, cy + 142f, 355f, 84f, lost ? "바로 재도전" : last ? "새 한탕" : "다음 보상  ×" + q.Multiplier * 2,
                Look.Gold, lost ? HudAct.Again : last ? HudAct.Rush : HudAct.Raise, ready, size: 29f);
            g.Alpha(was);
        }

        string LastWord()
        {
            switch (rc.boss.id)
            {
                case Stage2Content.AppraiserId: return "“마지막 소리는 잘 들어 둬.”";
                case Stage2Content.CaptainId: return "“바다에선 증인이 없지.”";
                case Stage2Content.ZealotId: return "“네 죄를 다 셌다.”";
                default: return "“감히 내 금에 손을 대?”";
            }
        }

        void FallFilm()
        {
            float t = rc.StateTime, cx = w * .5f;
            bool abyss = rc.LossKind == Fall.Abyss;
            float band = h * .105f;
            float fade = V3.Step(2.65f, RunController.FallDuration - .14f, t);
            g.Box(0f, 0f, w, band, Black);
            g.Box(0f, h - band, w, band, Black);
            if (!abyss && t >= 1.33f)
            {
                float a = 1f - V3.Step(1.33f, 1.61f, t);
                g.Box(0f, 0f, w, h, Ink.Hex(0xFFDC99, a * (v.reduceMotion ? .09f : .43f)));
                fade = Math.Max(fade, V3.Step(1.65f, 2.38f, t));
            }
            if (fade > 0f) g.Box(0f, 0f, w, h, Black.Fade(fade));
            string line = abyss ? t < 1.48f ? "“금 대신 네 영혼을 받지.”" : "사슬이 발목을 휘감았다."
                : t < 1.33f ? LastWord() : "한 발. 거래는 끝났다.";
            if (v.captions || v.muted || v.volume == 0f)
            {
                if (abyss && t >= 1.48f) line = "[사슬 소리와 불길]  " + line;
                if (!abyss && t >= 1.33f) line = "[총성]  " + line;
            }
            g.Text(line, cx, h - band * .52f, 30f, Ivory, HudAlign.Center, HudFont.Serif);
            if (t >= .3f) Button(w - 218f, 16f, 202f, 58f, "건너뛰기", Look.Quiet, HudAct.SkipFall, key: "Space", size: 21f);
        }
    }
}
