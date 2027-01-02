using System;

namespace RiggedScale.Core
{
    public sealed partial class Hud
    {
        // First frame is interactive. No deal time, pressure or debt is spent on the cover.
        void Cover()
        {
            const int bands = 64;
            float width = Math.Min(600f, w * 0.405f);
            float x = Math.Max(36f, w * 0.065f), y = h * 0.5f;
            bool resume = rc.DealNumber > 1;
            float shade = x + width * 1.12f;
            for (int k = 0; k < bands; k++)
            {
                float a = 1f - V3.Step(0.27f, 1f, k / (float)bands);
                g.Box(shade * k / bands, 0f, shade / bands + 0.25f, h, Ink.Hex(0x100A10, 0.88f * a));
            }
            g.Box(0f, h - 210f, w, 210f, Black.Fade(0f), Black.Fade(0.60f), 0f, 0f, Black);
            g.Box(x, y - 306f, 54f, 3f, Gold);
            g.Text("SCALES OF THE SWINDLER", x + 72f, y - 305f, 20f, GoldTop);
            float heading = Math.Min(102f, width * 0.188f);
            g.Text("사기꾼의", x - 3f, y - 204f, heading, Ivory, HudAlign.Left, HudFont.Serif);
            GoldText("저울", x - 6f, y - 61f, heading * 1.43f, HudAlign.Left, HudFont.Serif, 0f);
            float sealX = x + heading * 2.97f, sealY = y - 49f;
            g.Bend(1f, -9f, sealX, sealY);
            if (CoinsOwned == BossCoin.FullMask)
            {
                g.Box(sealX - 28f, sealY - 31f, 112f, 62f, GoldTop, GoldBottom, 6f, 2f, GoldTop);
                g.Box(sealX - 24f, sealY - 27f, 104f, 54f, PanelBottom, PanelTop, 4f, 1f, Brass);
                g.Text("황금손", sealX + 28f, sealY, 31f, GoldTop, HudAlign.Center, HudFont.Serif);
            }
            else
            {
                g.Box(sealX - 29f, sealY - 29f, 58f, 58f, Ink.Hex(0xAE2418), 6f);
                g.Box(sealX - 25f, sealY - 25f, 50f, 50f, RedDeep, RedDeep, 4f, 1.5f, Ivory);
                g.Text("빚", sealX, sealY, 34f, Ivory, HudAlign.Center, HudFont.Serif);
            }
            g.Straight();
            g.Text(resume ? (rc.ActIndex + 1) + "막  ·  " + rc.boss.displayName : "빚 " + Money(rc.DebtG) + ". 손에 든 건 가짜 금괴.",
                x, y + 51f, 26f, GoldTop);
            string hook = "저울을 맞추고, 놈의 눈을 속여라.";
#if RIGGEDSCALE_COMON
            if (v.bossAvailable) hook = "손으로 저울을, 말로 보스를 속여라.";
#endif
            if (rc.Table != null) hook = "3초. 속여 올린 값을 직접 멈춰라.";
            g.Text(resume ? "거래 " + rc.DealNumber + "  ·  남은 빚 " + Money(rc.DebtG) : hook,
                x, y + 92f, 29f, Ivory, HudAlign.Left, HudFont.Serif);
            float bw = Math.Min(width - 38f, 426f);
            bool rush = !v.demo && rc.acts.Length == 5;
#if RIGGEDSCALE_COMON
            if (rush && v.bossAvailable)
            {
#if RIGGEDSCALE_COMON_REHEARSAL
                const string mode = "담판 연습";
#else
                const string mode = "음성 담판";
#endif
                Button(x, y + 131f, bw, 82f, (resume ? "이어하기" : "빚 갚기") + "   ·   " + mode,
                    Look.Gold, HudAct.Enter, size: 31f);
                Button(x, y + 225f, bw, 70f, "한탕 승부   ·   담판 없음", Look.Plain, HudAct.Rush, size: 26f);
            }
            else
#endif
            {
                if (rush && rc.Table != null)
                {
                    Button(x, y + 131f, bw, 82f, resume ? "거래 이어하기" : "빚 갚기   ·   20거래", Look.Gold, HudAct.Enter, size: 31f);
                    Button(x, y + 225f, bw, 70f, "한탕 승부   ·   별도 규칙", Look.Plain, HudAct.Rush, size: 26f);
                }
                else
                {
                if (rush) Button(x, y + 131f, bw, 82f, "한탕 승부   ·   5명", Look.Gold, HudAct.Rush, size: 32f);
                Button(x, y + 225f, bw, 70f, resume ? "거래 이어하기" : rush ? "빚 갚기   ·   20거래" : "첫 거래 시작",
                    rush ? Look.Plain : Look.Gold, HudAct.Enter, size: 28f);
                }
            }
            Button(x, y + 307f, 180f, 60f, v.muted ? "소리 켜기" : "소리 끄기", Look.Plain, HudAct.Mute, size: 23f);
            Button(x + 192f, y + 307f, bw - 192f, 60f, v.PictureLabel, Look.Plain, HudAct.Picture, size: 23f);
            g.Text(v.rushBest > 0 ? "한탕 최고 기록   " + Money(v.rushBest) : "빚 갚기는 매 거래 시작 때 자동 저장", x + 1f, y + 398f, 19f, Muted);
        }
    }
}
