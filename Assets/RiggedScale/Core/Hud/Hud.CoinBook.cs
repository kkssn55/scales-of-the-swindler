using System;

namespace RiggedScale.Core
{
    public sealed partial class Hud
    {
        int CoinsOwned { get { return ((v.meta == null ? 0 : v.meta.bossCoins) | rc.BossCoins) & BossCoin.FullMask; } }
        int CoinCount
        {
            get
            {
                int n = 0;
                for (int mask = CoinsOwned; mask != 0; mask &= mask - 1) n++;
                return n;
            }
        }

        void CoinBookButton(float x, float y)
        {
            bool full = CoinsOwned == BossCoin.FullMask;
            Button(x, y, 276f, 66f, (full ? "황금손" : "보스 주화") + "   " + CoinCount + " / " + BossCoin.Count,
                full ? Look.Gold : Look.Plain, HudAct.CoinBook, size: 25f);
        }

        /// <summary>게임이 멈춘 메뉴와 결말 장부에서만 연다. 뒤의 배치, 정비, 새 판 단추는 그리지 않는다.</summary>
        void CoinBook()
        {
            float x = (w - MenuW) * 0.5f, y = (h - MenuH) * 0.5f, cx = w * 0.5f;
            int mask = CoinsOwned;
            int focus = Math.Max(0, Math.Min(BossCoin.Count - 1, v.coinFocus));
            g.Hit(new HudHit { x = 0f, y = 0f, w = w, h = h, act = HudAct.Block });
            g.Box(0f, 0f, w, h, Black.Fade(0.75f));
            MenuPlaque(x, y, MenuW, MenuH);
            GoldText("보스 주화첩", cx, y + 65f, 54f, HudAlign.Center, HudFont.Serif, 0f);
            g.Text("수집   " + CoinCount + " / " + BossCoin.Count, x + 56f, y + 66f, 27f, GoldTop);
            Button(x + MenuW - 223f, y + 30f, 181f, 70f, "돌아가기", Look.Plain, HudAct.CloseCoins, key: "Esc", size: 23f);
            MenuRule(x + 40f, y + 114f, MenuW - 80f);
            g.Text("두 금빛 칸에서 한 번씩 슬쩍하고 거래를 성사시켜라.   " + (v.touch ? "막대 터치" : "클릭 또는 E"),
                cx, y + 152f, 26f, Ivory, HudAlign.Center);
            g.Text("한 번이면 10G, 두 번이면 총 30G. 빗나가면 보너스만 잃는다.",
                cx, y + 188f, 21f, Muted, HudAlign.Center);

            float step = (MenuW - 80f) / BossCoin.Count;
            for (int i = 0; i < BossCoin.Count; i++)
            {
                bool found = (mask & (1 << i)) != 0;
                float bx = x + 40f + step * (i + 0.5f), by = y + 221f;
                var hit = new HudHit { x = bx - step * 0.5f + 5f, y = by, w = step - 10f, h = 255f, act = HudAct.PickCoin, a = i, on = true };
                g.Hit(hit);
                Ink edge = focus == i ? Gold : hot.Same(hit) ? GoldTop : BrassDim;
                g.Box(hit.x, by, hit.w, hit.h, focus == i ? Ink.Hex(0x573522) : PanelTop, PanelBottom, 10f, focus == i ? 3f : 1f, edge);
                Medallion(i, bx, by + 99f, found);
                string owner = BossCoin.At(i).owner;
                g.Text(owner, bx, by + 197f, 26f, found ? GoldTop : Ivory, HudAlign.Center, HudFont.Serif);
                g.Text(found ? "수집 완료" : "빈자리", bx, by + 230f, 18f, found ? Gold : Muted, HudAlign.Center);
            }

            var selected = BossCoin.At(focus);
            bool unlocked = (mask & (1 << focus)) != 0;
            float left = x + 59f, right = x + MenuW - 59f;
            GoldText(selected.name, left, y + 526f, 36f, HudAlign.Left, HudFont.Serif, 0f);
            string story = unlocked ? "“" + selected.reply + "”" : "주화를 얻으면 손님의 한마디가 새겨진다.";
            g.Text(story, right, y + 527f, 23f, unlocked ? Ivory : Muted, HudAlign.Right, HudFont.Serif);
            g.Text(selected.tip, left, y + 581f, Fit(selected.tip, right - left, 24f), Ivory);
            g.Text("노출 없을 때", left, y + 639f, 21f, Muted);
            float track = left + 157f, per = (right - track) / 100f;
            g.Box(track, y + 632f, 100f * per, 14f, Black, 7f);
            g.Box(track + 20f * per, y + 629f, 28f * per, 20f, GoldTop, GoldBottom, 5f, 1f, Gold);
            g.Box(track + (selected.beat - 9f) * per, y + 629f, 18f * per, 20f, GoldTop, GoldBottom, 5f, 1f, Gold);
            MenuRule(x + 40f, y + 683f, MenuW - 80f);
            string reward = mask == BossCoin.FullMask ? "주화 다섯 개를 모두 모았다. 시작 화면에 황금손 인장이 새겨진다."
                : "주화 다섯 개를 모으면 시작 화면에 황금손 인장이 새겨진다.";
            g.Text(reward, cx, y + 727f, 24f, GoldTop, HudAlign.Center);
        }

        void Etch(float x, float y, float angle, float length, float width, Ink color)
        {
            g.Bend(1f, angle, x, y);
            g.Box(x - length * 0.5f, y - width * 0.5f, length, width, color, width * 0.5f);
            g.Straight();
        }

        // 서로 다른 문양을 원형 테두리 안에 새긴다. 모으기 전에는 짙은 음각으로 보인다.
        void Medallion(int index, float x, float y, bool found)
        {
            Ink dark = Ink.Hex(found ? 0x77350C : 0x241D1C);
            Ink bright = found ? GoldTop : Ink.Hex(0x807266);
            Ink face = found ? GoldBottom : Ink.Hex(0x3D3534);
            if (found) g.Glow(x, y, 117f, 112f, Gold.Fade(0.19f));
            g.Ring(x, y + 6f, 76f, 76f, dark);
            g.Box(x - 76f, y - 76f, 152f, 152f, bright, face, 76f, 3f, bright);
            g.Ring(x, y, 70f, 2f, dark);
            g.Ring(x, y, 57f, 3f, dark);
            g.Ring(x, y + 1f, 54f, 2f, bright);
            for (int k = 0; k < 28; k++)
            {
                float a = k * 360f / 28f * V3.Deg;
                g.Ring(x + 63f * V3.Sin(a), y - 63f * V3.Cos(a), k % 7 == 0 ? 3.8f : 2f, 4f, dark);
            }
            switch (index)
            {
                case 0: // 두 고리
                    g.Ring(x - 14f, y + 8f, 26f, 7f, dark);
                    g.Ring(x + 14f, y - 8f, 26f, 7f, dark);
                    break;
                case 1: // 소리굽쇠
                    g.Ring(x, y, 23f, 7f, dark, 90f, 180f);
                    Etch(x - 19.5f, y - 15f, 90f, 36f, 7f, dark);
                    Etch(x + 19.5f, y - 15f, 90f, 36f, 7f, dark);
                    Etch(x, y + 30f, 90f, 24f, 7f, dark);
                    g.Ring(x, y - 12f, 6f, 6f, dark);
                    break;
                case 2: // 닻
                    g.Ring(x, y - 30f, 11f, 6f, dark);
                    Etch(x, y + 6f, 90f, 58f, 7f, dark);
                    Etch(x, y - 8f, 0f, 41f, 6f, dark);
                    g.Ring(x, y - 3f, 37f, 7f, dark, 110f, 140f);
                    Etch(x + 28f, y + 11f, 17f, 18f, 6f, dark);
                    Etch(x - 28f, y + 11f, -17f, 18f, 6f, dark);
                    break;
                case 3: // 촛불
                    g.Box(x - 13f, y - 5f, 26f, 36f, dark, 3f);
                    Etch(x, y + 33f, 0f, 53f, 6f, dark);
                    Etch(x, y - 24f, -65f, 32f, 15f, dark);
                    Etch(x - 28f, y - 17f, 30f, 15f, 5f, dark);
                    Etch(x + 28f, y - 17f, -30f, 15f, 5f, dark);
                    break;
                default: // 뿔과 계약의 눈
                    g.Ring(x - 13f, y - 26f, 25f, 7f, dark, 164f, 130f);
                    g.Ring(x + 13f, y - 26f, 25f, 7f, dark, 66f, 130f);
                    g.Ring(x, y + 12f, 23f, 7f, dark);
                    Etch(x, y + 12f, 90f, 22f, 9f, dark);
                    break;
            }
        }
    }
}
