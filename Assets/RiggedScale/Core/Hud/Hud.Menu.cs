using System;

namespace RiggedScale.Core
{
    /// <summary>일시정지 메뉴와 디버그 판. 지금 화면 위에 덮어 그린다.</summary>
    public sealed partial class Hud
    {
        // ───── 새 판: 두 번 눌러야 한다 ─────

        const float ArmSec = 3f;                        // 첫 누름 뒤 이만큼 안에 다시 눌러야 새 판이다
        // 확인 문구를 읽기도 전에 사라지지 않도록 플레이어의 프레임 보정 시계를 쓴다.
        float ButtonTime { get { return v.buttonClock ?? v.clock; } }
        const int ArmMark = 7301;
        static readonly HudHit armHit = new HudHit { act = HudAct.Block, a = ArmMark, id = "newrun" };
        float armAt = -100f;
        int menuSeen;                                   // 메뉴를 마지막으로 그린 Build

        /// <summary>
        /// 새 판 단추. 지금 판이 사라지므로 처음 누르면 말만 바뀌고, 3초 안에 다시 눌러야 HudAct.NewRun이 된다.
        /// 처음의 단추는 아무 일도 하지 않는 Block이고, 누르는 순간 Arm이 적어 둔다. 떼는 순간에는 이미 다른 단추라 한 번에 새 판이 되지 않는다.
        /// </summary>
        void NewRunButton(float x, float y, float bw, float bh)
        {
            if (menuSeen < builds - 1) armAt = -100f;       // 메뉴를 닫았다가 다시 열면 처음부터. 시간이 아니라 그린 차례로 센다: 프레임이 늦어도 누른 것은 남는다
            menuSeen = builds;
            float left = 1f - (ButtonTime - armAt) / ArmSec;
            bool lost = rc.State != DealState.RunOver && rc.State != DealState.TrueEnding;
            bool armed = left > 0f && left <= 1f;
            if (armed || !lost)
            {
                if (lost)
                {
                    float beat = 0.5f + 0.5f * V3.Sin(v.clock * 9f);
                    g.Glow(x + bw * 0.5f, y + bh * 0.5f, bw * 0.62f, bh * 1.1f, Red.Fade(0.16f + 0.20f * beat));
                }
                Button(x, y, bw, bh, rc.Rush != null ? "한탕 그만두기" : lost ? "정말 버리고 새 판" : "새 판",
                    lost ? Look.Red : Look.Gold, rc.Rush != null ? HudAct.Door : HudAct.NewRun, size: 25f);
                if (lost) g.Box(x + 12f, y + bh - 8f, (bw - 24f) * left, 3f, Ivory.Fade(0.85f), 1.5f);
            }
            else Button(x, y, bw, bh, rc.Rush != null ? "처음 화면" : "새 판", Look.Plain, armHit.act, a: armHit.a, id: armHit.id, size: 25f);
            string warn = !lost ? "다시 처음부터" : armed ? "한 번 더 누르면 지금 판이 사라진다" : "지금 판은 사라진다";
            g.Text(warn, x + bw * 0.5f, y + bh + 20f, 15f, armed && lost ? Ink.Hex(0xFFB3A0) : Muted, HudAlign.Center);
        }

        // ───── 되돌릴 수 없는 작은 단추 ─────

        const int TwoStepMark = 7302;
        HudHit twoStep;                                 // 마지막으로 처음 눌린 것
        float twoStepAt = -100f;
        int twoStepSeen;                                // 그 단추를 마지막으로 그린 Build

        public void CancelConfirmations()
        {
            armAt = -100f;
            twoStep = default(HudHit);
            held = default(HudHit);
        }

        /// <summary>
        /// 두 번 눌러야 하는 단추의 첫 누름을 적는다. 누르는 순간에 적어야 한다:
        /// 트랙패드를 톡 치거나 프레임이 늦으면 누르고 떼는 일이 두 Build 사이에 다 끝나서, 그리는 쪽에서는 눌린 줄 모른다.
        /// </summary>
        void Arm(HudHit hit)
        {
            if (v == null) return;
            if (hit.Same(armHit)) armAt = ButtonTime;
            if (hit.act != HudAct.Block || hit.a != TwoStepMark) return;
            twoStep = hit;
            twoStepAt = ButtonTime;
            twoStepSeen = builds;
        }

        /// <summary>
        /// 처음 누르면 말만 sure로 바뀌고, 3초 안에 다시 눌러야 act가 된다.
        /// 한 번이라도 안 그려졌으면 풀린다: 다른 소품을 골랐거나, 눌러서 일이 끝났거나, 다음 거래로 넘어간 것이다.
        /// 다시 누르기를 기다리는 중이면 true.
        /// </summary>
        bool TwoStep(float x, float y, float bw, float bh, string label, string sure, HudAct act, int a, string id, float size)
        {
            var first = new HudHit { act = HudAct.Block, a = TwoStepMark, b = a, id = id };
            bool mine = !v.paused && !v.unfocused && twoStep.Same(first) && twoStepSeen >= builds - 1;
            if (mine) twoStepSeen = builds;
            float left = mine ? 1f - (ButtonTime - twoStepAt) / ArmSec : 0f;
            bool armed = left > 0f && left <= 1f;
            if (!armed) Button(x, y, bw, bh, label, Look.Quiet, first.act, a: first.a, b: first.b, id: first.id, size: size);
            else
            {
                Button(x, y, bw, bh, sure, Look.Red, act, a: a, size: size);
                g.Box(x + 10f, y + bh - 7f, (bw - 20f) * left, 3f, Ivory.Fade(0.85f), 1.5f);
            }
            return armed;
        }

        // ───── 일시정지 ─────

        const float MenuW = 1120f, MenuH = 786f;

        void PauseMenu()
        {
            // 뒤의 것은 아무것도 눌리지 않는다
            g.Hit(new HudHit { x = 0f, y = 0f, w = w, h = h, act = HudAct.Block, a = 7300, on = false });
            if (v.unfocused) { Unfocused(); return; }
            if (v.voicePanel) { VoiceMenu(); return; }
            g.Box(0f, 0f, w, h, Black.Fade(0.73f), Black.Fade(0.82f), 0f, 0f, default(Ink));

            float x = (w - MenuW) * 0.5f, y = (h - MenuH) * 0.5f, cx = w * 0.5f;
            g.Glow(cx, y + 40f, MenuW * 0.55f, 170f, Gold.Fade(0.10f));
            MenuPlaque(x, y, MenuW, MenuH);
            GoldText("사기꾼의 저울", cx, y + 52f, 60f, HudAlign.Center, HudFont.Serif, 0f);
            if (!v.demo) CoinBookButton(x + 36f, y + 20f);
            Button(x + MenuW - 244f, y + 23f, 208f, 62f, "대사 음성", Look.Plain, HudAct.VoicePanel, size: 25f);
            StateLine(cx, y + 104f);
            MenuRule(x + 36f, y + 130f, MenuW - 72f);

            const float leftW = 372f, bookW = 632f;
            float top = y + 148f, lx = x + 36f, rx = x + MenuW - 36f - bookW;
            Button(lx, top, leftW, 68f, "계속", Look.Gold, HudAct.Resume, key: "Esc", size: 30f);
            MenuSound(lx, top + 90f, leftW);
            MenuKeys(lx, top + 189f, leftW);
            const float option = 120f;
            Button(lx, top + 378f, option, 56f, v.PictureLabel, Look.Plain, HudAct.Picture, size: 18f);
            Button(lx + 126f, top + 378f, option, 56f, v.reduceMotion ? "흔들림 끔" : "흔들림 켬",
                v.reduceMotion ? Look.Gold : Look.Plain, HudAct.Motion, size: 18f);
            Button(lx + 252f, top + 378f, option, 56f, v.captions ? "소리 자막" : "자막 자동",
                v.captions ? Look.Gold : Look.Plain, HudAct.Captions, size: 18f);
            TrickBook(rx, top, bookW);

            MenuRule(x + 36f, y + 596f, MenuW - 72f);
            if (rc.Rush != null)
            {
                g.Text("한탕 승부를 끝내면 이번 판을 잃습니다.", lx, y + 668f, 24f, Muted);
                NewRunButton(x + MenuW - 408f, y + 638f, 372f, 66f);
                return;
            }
            NewRunChoice(x + 36f + 320f, y + 614f);
            NewRunButton(x + MenuW - 36f - 372f, y + 638f, 372f, 66f);
        }

        /// <summary>창을 떠나서 멈췄을 때: 가는 띠 하나.</summary>
        void Unfocused()
        {
            const string say = "멈춤: 창을 누르면 이어진다";
            float bw = HudFonts.Width(HudFont.Sans, say, 26f) + 90f, y = h * 0.5f;
            g.Box(0f, 0f, w, h, Black.Fade(0.45f));
            g.Shadow(w * 0.5f - bw * 0.5f, y - 28f, bw, 62f, Black.Fade(0.6f), 31f, 18f);
            g.Box(w * 0.5f - bw * 0.5f, y - 30f, bw, 60f, Ink.Hex(0x2A1C1B, 0.95f), Ink.Hex(0x130C0E, 0.97f), 30f, 1.8f, Brass);
            g.Text(say, w * 0.5f, y, 26f, Ivory, HudAlign.Center);
        }

        /// <summary>놋쇠 테를 두른 큰 판: 두 겹의 테와 네 귀퉁이의 못.</summary>
        void MenuPlaque(float x, float y, float pw, float ph)
        {
            g.Shadow(x - 6f, y + 8f, pw + 12f, ph + 8f, Black.Fade(0.75f), 22f, 34f);
            g.Box(x, y, pw, ph, Ink.Hex(0x2C1D1A, 0.985f), Ink.Hex(0x120B0D, 0.99f), 16f, 3f, Brass);
            g.Box(x + 9f, y + 9f, pw - 18f, ph - 18f, default(Ink), default(Ink), 9f, 1.2f, BrassDim.Fade(0.9f));
            g.Box(x + 20f, y + 1f, pw - 40f, 1.5f, GoldTop.Fade(0.55f), 0.7f);
            for (int i = 0; i < 4; i++)
            {
                float nx = i % 2 == 0 ? x + 20f : x + pw - 20f, ny = i < 2 ? y + 20f : y + ph - 20f;
                g.Ring(nx, ny + 1.5f, 6f, 6f, Black.Fade(0.6f));
                g.Ring(nx, ny, 5.5f, 5.5f, Brass);
                g.Ring(nx - 1f, ny - 1.2f, 2.2f, 2.2f, GoldTop.Fade(0.8f));
            }
        }

        /// <summary>가운데가 밝은 놋쇠 줄.</summary>
        void MenuRule(float x, float y, float rw)
        {
            g.Box(x, y, rw, 1.2f, BrassDim.Fade(0.75f));
            g.Glow(x + rw * 0.5f, y, rw * 0.32f, 5f, Gold.Fade(0.55f));
        }

        readonly string[] pairName = new string[6], pairValue = new string[6];
        readonly Ink[] pairInk = new Ink[6];

        /// <summary>지금 어디까지 왔는가: 막과 보스, 거래, 현금, 빚, 의심.</summary>
        void StateLine(float cx, float y)
        {
            int n = 0;
            if (rc.acts.Length > 1) StatePair(ref n, "", (rc.ActIndex + 1) + "막 " + rc.boss.displayName, GoldTop);
            else StatePair(ref n, "", rc.boss.displayName, GoldTop);
            StatePair(ref n, "거래", rc.DealNumber + "/" + rc.TotalDeals, Ivory);
            StatePair(ref n, "현금", Money(rc.bag.cashG), Gold);
            StatePair(ref n, "빚", Money(rc.DebtG), Ivory);
            StatePair(ref n, "의심", rc.Suspicion + "%", rc.Suspicion >= BossFx.SnapSuspicion ? Red : Ivory);
            if (rc.Job != JobKind.None) StatePair(ref n, "", ItemText.Job(rc.Job), Ice);
            const float size = 19f, gap = 34f;
            float total = gap * (n - 1);
            for (int i = 0; i < n; i++) total += StatePairWidth(i, size);
            float x = cx - total * 0.5f;
            for (int i = 0; i < n; i++)
            {
                if (i > 0) g.Ring(x - gap * 0.5f, y + 1f, 2.4f, 2.4f, BrassDim);
                float at = x;
                if (pairName[i].Length > 0) at += g.Text(pairName[i], at, y, size, Muted) + 8f;
                g.Text(pairValue[i], at, y, size, pairInk[i]);
                x += StatePairWidth(i, size) + gap;
            }
        }

        void StatePair(ref int n, string name, string value, Ink ink)
        {
            pairName[n] = name;
            pairValue[n] = value;
            pairInk[n++] = ink;
        }

        float StatePairWidth(int i, float size)
        {
            return HudFonts.Width(HudFont.Sans, pairValue[i], size) + (pairName[i].Length > 0 ? HudFonts.Width(HudFont.Sans, pairName[i], size) + 8f : 0f);
        }

        /// <summary>소리의 크기. 막대를 누르거나 끌면 바뀐다 (누르는 자리의 폭이 곧 0~1이다).</summary>
        void MenuSound(float x, float y, float bw)
        {
            Vec3f off = SoundSettings.MutedTextRgb;
            g.Text(SoundSettings.VolumeText(v.volume, v.muted), x + 2f, y + 18f, 20f, v.muted ? new Ink(off.x, off.y, off.z, 1f) : Ivory);
            Button(x + bw - 112f, y, 112f, 36f, SoundSettings.MuteButtonText(v.muted), Look.Quiet, HudAct.Mute, size: 16f);
            var hit = new HudHit { x = x, y = y + 44f, w = bw, h = 36f, act = HudAct.Volume, on = true, press = true, why = "" };
            g.Hit(hit);
            bool live = hot.Same(hit) || held.Same(hit);
            float k = V3.Clamp01(v.volume), by = y + 62f, kx = x + bw * k;
            g.Box(x, by - 6f, bw, 12f, Black.Fade(0.75f), Black.Fade(0.5f), 6f, 1.2f, BrassDim);
            Ink from = v.muted ? Faint : GoldTop, to = v.muted ? Faint.Light(0.6f) : GoldBottom;
            if (k > 0.01f) g.Box(x + 1.5f, by - 4.5f, Math.Max(9f, bw * k - 3f), 9f, from, to, 4.5f, 0f, default(Ink));
            if (live) g.Glow(kx, by, 34f, 34f, Gold.Fade(0.5f));
            float r = live ? 13f : 11f, knob = V3.Clamp(kx, x + r, x + bw - r);
            g.Ring(knob, by + 2f, r + 1f, r + 1f, Black.Fade(0.55f));
            g.Ring(knob, by, r, r, v.muted ? Faint : Brass);
            g.Ring(knob, by, r, 2.2f, v.muted ? Muted : GoldTop);
        }

        static readonly string[] keyCaps = { "마우스", "우클릭", "R", "F", "Z", "E", "Space", "Enter" };
        static readonly string[] keyNotes = { "끌어서 놓기", "취소", "돌리기, 계량·판정 중 되감기", "시선 돌리기 · 운반 중 방향", "접시 확대 · 전체 보기", "금빛 칸에서 슬쩍", "종, 확인", "넘기기" };

        static readonly string[] tapAction = { "배치", "확대", "회전", "회수", "승부", "되감기" };
        static readonly string[] tapHow = { "물건을 누르고 칸 선택", "집으면 확대 · 전체 보기로 복귀", "칸을 고르기 전 돌리기", "접시 위 물건 → 가방으로", "왼쪽 시선 돌리기 · 금빛 슬쩍", "종을 친 뒤 배치로 복귀" };

        void MenuKeys(float x, float y, float bw)
        {
            if (v.touch)
            {
                for (int i = 0; i < tapAction.Length; i++)
                {
                    float cy = y + 16f + i * 30f;
                    g.Text(tapAction[i], x, cy, 23f, Gold);
                    g.Text(tapHow[i], x + 94f, cy, Fit(tapHow[i], bw - 94f, 23f), Ivory);
                }
                return;
            }
            for (int i = 0; i < keyCaps.Length; i++)
            {
                float cy = y + 12f + i * 23f;
                KeyCap(keyCaps[i], x, cy - 11f, 68f, Gold);
                g.Text(keyNotes[i], x + 84f, cy, Fit(keyNotes[i], bw - 84f, 17f), Ivory);
            }
        }

        // ───── 수법 장부 ─────

        /// <summary>수법을 나타내는 소품의 그림. 못 찾은 수법은 그림자만 보인다.</summary>
        static string ComboIcon(Combo one)
        {
            switch (one)
            {
                case Combo.LeadCore: return PrototypeContent.Lead;
                case Combo.MeltingCore: return PrototypeContent.Ice;
                case Combo.HeatOnIce: return Stage2Items.HotIron;
                case Combo.ColdOnIce: return Stage2Items.Coolant;
                case Combo.SpongeOnIce: return Stage2Items.Sponge;
                case Combo.PlateOnMagnet: return Stage2Items.IronPlate;
                case Combo.PressedBase: return Stage2Items.FalseBase;
                case Combo.AcidCore: return Stage2Items.Acid;
                case Combo.GhostWeight: return Stage2Items.Ghost;
                case Combo.Powder: return Stage2Items.Gunpowder;
                case Combo.ForgedMetal: return PrototypeContent.CoinRoll;
                case Combo.ClothFull: return PrototypeContent.Cloth;
                case Combo.DoubleDeck: return PrototypeContent.FakeGold;
                default: return Stage2Items.UnderWeight;
            }
        }

        /// <summary>수법 장부: 열네 가지를 두 줄로. 찾은 것은 금빛 인장, 못 찾은 것은 그림자와 귀띔.</summary>
        void TrickBook(float x, float y, float bw)
        {
            Combo known = rc.KnownCombos | (v.meta != null ? (Combo)v.meta.combos : Combo.None);
            int n = 0;
            for (int i = 0; i < Combos.Count; i++) if ((known & Combos.At(i)) != 0) n++;
            bool full = n == Combos.Count;
            float tw = GoldText("수법 장부", x + 2f, y + 16f, 32f, HudAlign.Left, HudFont.Serif, 0f);
            g.Text(full ? "다 찾았다" : n == 0 ? "성사한 거래에서 쓴 수법이 적힌다" : "", x + tw + 32f, y + 19f, 15f, full ? Gold : Muted);
            float cw = g.Text(" / " + Combos.Count, x + bw - 2f, y + 18f, 21f, Muted, HudAlign.Right, HudFont.Black);
            GoldText(n.ToString(), x + bw - 2f - cw, y + 16f, 34f, HudAlign.Right, HudFont.Black, 0f);
            Bar(x, y + 40f, bw, 9f, n / (float)Combos.Count, GoldTop, GoldBottom);

            const float gap = 14f, step = 53f;
            float col = (bw - gap) * 0.5f;
            for (int i = 0; i < Combos.Count; i++)
            {
                Combo one = Combos.At(i);
                TrickRow(one, (known & one) != 0, x + (i / 7) * (col + gap), y + 62f + (i % 7) * step, col, 48f, i);
            }
        }

        void TrickRow(Combo one, bool found, float x, float y, float tw, float th, int index)
        {
            float cx = x + 27f, cy = y + th * 0.5f, room = tw - 66f;
            string name = found ? Combos.Name(one) : "???", hint = Combos.Hint(one);
            if (found)
            {
                g.Box(x, y, tw, th, Ink.Hex(0x5A3B1C, 0.75f), Ink.Hex(0x2C1B12, 0.80f), th * 0.5f, 1.3f, Brass);
                // 인장마다 빛이 차례로 훑고 지나간다
                float shine = V3.Sin(v.clock * 1.6f - index * 0.45f);
                g.Glow(cx, cy, 34f, 34f, Gold.Fade(0.26f + 0.16f * Math.Max(0f, shine)));
                g.Ring(cx, cy, 23f, 23f, Ink.Hex(0x7A5220));
                g.Ring(cx, cy, 19f, 19f, Ink.Hex(0x3A2413));
                g.Ring(cx, cy, 23f, 2.2f, Gold);
                g.Icon(ComboIcon(one), cx - 18f, cy - 18f, 36f, new Ink(1f, 1f, 1f, 1f));
            }
            else
            {
                g.Box(x, y, tw, th, Black.Fade(0.34f), Black.Fade(0.22f), th * 0.5f, 1.1f, BrassDim.Fade(0.55f));
                g.Ring(cx, cy, 23f, 23f, Ink.Hex(0x2A1F1C));
                g.Icon(ComboIcon(one), cx - 18f, cy - 18f, 36f, new Ink(0f, 0f, 0f, 0.70f));
                g.Ring(cx, cy, 22f, 22f, Ink.Hex(0x1A1210, 0.55f));
                g.Ring(cx, cy, 23f, 1.5f, BrassDim.Fade(0.9f));
                g.Text("?", cx, cy, 27f, Muted, HudAlign.Center, HudFont.Black);
            }
            g.Text(name, x + 60f, cy - 9f, Fit(name, room, 18f), found ? Gold : Faint.Light(1.15f));
            g.Text(hint, x + 60f, cy + 12f, Fit(hint, room, 14f), found ? Ink.Hex(0xD9C39A) : Muted);
        }

        // ───── 디버그 ─────

        /// <summary>디버그 판. 단추의 번호는 HudAct.Debug의 a: 0 PhysX, 1 감쇠, 2 녹슨 축, 3 떨리는 손, 4 다음 보스, 5 카운터.</summary>
        void DebugPanel()
        {
            const float pw = 300f, bh = 32f;
            int rows = 0;
            string text = v.debugText ?? "";
            if (text.Length > 0) { rows = 1; for (int i = 0; i < text.Length; i++) if (text[i] == '\n') rows++; }
            float ph = 38f + 3f * (bh + 6f) + rows * 19f + 10f, x = Edge, y = Math.Max(Edge, ShelfY - 14f - ph), half = (pw - 26f) * 0.5f;
            Panel(x, y, pw, ph, 8f);
            g.Text("디버그", x + 12f, y + 19f, 15f, Muted);
            float by = y + 34f, x1 = x + 10f, x2 = x1 + half + 6f;
            CounterKind counter = rc.boss.counter.kind;
            bool can = counter != CounterKind.None && rc.ActiveCounter == CounterKind.None;
            Button(x1, by, half, bh, "물리 엔진", Look.Quiet, HudAct.Debug, a: 0, size: 15f);
            Button(x2, by, half, bh, "감쇠 직접", Look.Quiet, HudAct.Debug, a: 1, size: 15f);
            by += bh + 6f;
            Button(x1, by, half, bh, "녹슨 축", rc.debugRustyAxis ? Look.Gold : Look.Quiet, HudAct.Debug, a: 2, size: 15f);
            Button(x2, by, half, bh, "떨리는 손", rc.debugShakyHand ? Look.Gold : Look.Quiet, HudAct.Debug, a: 3, size: 15f);
            by += bh + 6f;
            Button(x1, by, half, bh, "다음 보스", Look.Quiet, HudAct.Debug, rc.acts.Length > 1, "보스가 한 명뿐이다", 4, size: 15f);
            Button(x2, by, half, bh, "카운터 켜기", Look.Quiet, HudAct.Debug, can, counter == CounterKind.None ? "카운터가 없는 보스다" : "이미 켜져 있다", 5, size: 15f);
            by += bh + 18f;
            for (int i = 0, from = 0; i < rows; i++)
            {
                int to = text.IndexOf('\n', from);
                string line = to < 0 ? text.Substring(from) : text.Substring(from, to - from);
                g.Text(line, x + 12f, by + i * 19f, Math.Max(12.5f, Fit(line, pw - 24f, 14f)), Muted);
                from = to + 1;
            }
        }
    }
}
