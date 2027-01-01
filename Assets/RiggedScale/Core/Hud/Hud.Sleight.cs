using System;

namespace RiggedScale.Core
{
    public sealed partial class Hud
    {
        /// <summary>계산에 쓰는 스텝으로 금빛 칸과 바늘을 함께 그린다. 떼는 순간이 아니라 누른 순간에 판정한다.</summary>
        void SleightBar(bool tiltMissed)
        {
            if (rc.Rush != null && rc.Guard == Parry.Beaten)
            {
                if (rc.CanRewind)
                    Caption(v.touch ? "오른쪽 *되감기*로 만회!" : "*R*로 되감아라!", w * .5f, h - 80f, 32f);
                return;
            }
            if (tiltMissed)
            {
                if (rc.PocketG > 0)
                    Chip("수평 이탈  ·  보너스 0G", w * .5f, h - 78f, 26f, Ink.Hex(0xFFAB80), .26f, HudAlign.Center);
                return;
            }
            bool first = rc.Hand == Sleight.Waiting;
            if (first && !rc.CanSleight) return;  // 참여하지 않으면 저울과 도장에 집중할 수 있게 한다.
            bool missed = rc.Hand == Sleight.Missed || rc.Hand == Sleight.Dropped;
            bool done = missed || rc.Hand == Sleight.Double || (rc.Hand == Sleight.One && rc.StepIndex >= rc.HandEnd(true) + 15);
            bool ready = rc.InGold, late = !rc.HasGoldAhead;
            float cx = w * 0.5f, cy = h - 78f;
            if (done)
            {
                string last = rc.Hand == Sleight.Dropped ? "욕심을 부렸다!  보너스 0G"
                    : missed ? "놓쳤다!  거래는 계속" : "성사하면  +" + Money(rc.PocketG);
                Ink color = missed ? Ink.Hex(0xFFAB80) : Gold;
                float fade = g.Alpha(missed ? 1f - V3.Step(58f, 82f, rc.StepIndex - rc.HandStep) : 1f);
                if (!missed) g.Glow(cx, cy, 180f, 50f, Gold.Fade(0.22f));
                Chip(last, cx, cy, 26f, color, 0.26f, HudAlign.Center);
                g.Alpha(fade);
                return;
            }

            const float bw = 474f, bh = 116f;
            float x = cx - bw * 0.5f, y = cy - bh * 0.5f;
            var hit = new HudHit { x = x, y = y, w = bw, h = bh, act = HudAct.Sleight, on = rc.CanSleight, press = true };
            g.Hit(hit);
            bool waiting = rc.CanDistract;
            Ink trim = late ? Red : ready && !waiting ? GoldTop : hot.Same(hit) ? Gold : Brass;
            if (ready && !waiting) g.Glow(cx, cy, bw * 0.68f, bh * 0.9f, Gold.Fade(0.25f));
            g.Shadow(x, y + 4f, bw, bh, Black.Fade(0.65f), 14f, 12f);
            g.Box(x, y, bw, bh, ready && !waiting ? Ink.Hex(0x60360B) : PanelTop, PanelBottom, 12f, ready && !waiting ? 3f : 1.5f, trim);
            Coin(x + 33f, y + 30f, 18f);
            string call = first ? (ready ? "지금 슬쩍!   +10G" : "금빛 칸에서 슬쩍   +10G")
                : (ready ? "지금 한 번 더!   30G" : "멈추면 10G   ·   한 번 더 30G");
            if (waiting) call = first ? "위험 감수  +10G" : "금화 소리를 들었다!";
            if (late) call = first ? "기회 끝!   거래에 집중" : "멈춰!   10G 지켜";
            g.Text(call, cx, y + 31f, 27f, late ? Ink.Hex(0xFFB897) : ready ? GoldTop : Ivory, HudAlign.Center, HudFont.Black);
            if (!v.touch && !late) KeyCap("E", x + bw - 46f, y + 19f, 30f, trim);
            else if (!late) g.Text("탭", x + bw - 32f, y + 30f, 21f, trim, HudAlign.Center);

            float left = x + 24f, barY = y + 66f, per = (bw - 48f) / rc.CountdownSteps;
            g.Box(left, barY - 7f, bw - 48f, 14f, Black, 6f);
            for (int i = 1; i < 20; i++) g.Box(left + (bw - 48f) * i / 20f, barY - 3f, 1.5f, 6f, BrassDim);
            for (int i = 0; i < 2; i++)
            {
                bool second = i == 1;
                float start = left + rc.HandStart(second) * per, width = (rc.HandEnd(second) - rc.HandStart(second)) * per;
                bool target = !late && first != second;
                g.Box(start, barY - 9f, width, 18f, target ? GoldTop : BrassDim, target ? GoldBottom : PanelBottom, 4f, 1.5f, target ? Gold : Brass);
                if (target) g.Box(start + 4f, barY - 1f, width - 8f, 2f, Ink.Hex(0xA35214));
            }
            float needle = left + rc.StepIndex * per;
            g.Box(needle - 5f, barY - 17f, 10f, 34f, Black, 5f);
            g.Box(needle - 3f, barY - 16f, 6f, 32f, Ivory, 3f);
            string risk = waiting ? (first ? "먼저 집으면 검사가 빨라진다" : "왼쪽 시선 돌리기로 다시 막기") : rc.WillLookBack ? "경고  ·  돈에 손대면 다시 본다" : first ? (rc.Guard == Parry.Counter ? "역공  ·  두 번째 칸이 더 넓다" : rc.QuietHand ? "노출 없음  ·  두 번째 칸이 넓다" : "소품 노출  ·  두 번째 칸이 좁다")
                : "빗나가면 보너스 0G";
            if (late) risk = first ? "금빛 칸을 지났다" : "지금 누르면 보너스 0G";
            g.Text(risk, cx, y + 96f, 19f, first ? Ivory : Ink.Hex(0xFFB897), HudAlign.Center);
        }

        void SleightReceipt(DealResult result, float x, float cy)
        {
            bool twice = result.sleightG == RunController.DoubleG;
            string line = "슬쩍 " + Money(result.sleightG) + " 포함";
            if (result.newBossCoin) line += "  ·  새 주화!";
            Chip(line, x, twice ? cy - 14f : cy, 21f, Gold, 0.24f);
            if (!twice) return;
            int coin = BossCoin.Index(rc.boss.id);
            if (coin < 0) return;
            string reply = BossCoin.At(coin).reply;
            g.Text("“" + reply + "”", x + 3f, cy + 20f, 19f, Ivory, Ivory, HudAlign.Left, HudFont.Serif, 3f, Black, 1f);
        }
    }
}
