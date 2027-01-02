using System;
using System.Collections.Generic;
using System.Globalization;

namespace RiggedScale.Core
{
    /// <summary>화면을 그리는 데 드는 것: 런의 상태와, 런이 모르는 화면 쪽의 값 (마우스, 시각, 고른 소품, 소리 크기).</summary>
    public sealed class HudView
    {
        public RunController rc;
        public MetaProgress meta;
        public DragSession drag;

        public float w = 1600f, h = 900f;               // 화면의 크기 (화면 단위)
        public float mouseX = -1f, mouseY = -1f;
        public bool mouseDown, touch;
        public bool panZoom, editOffer;
        bool preferWide;

        public void ResetPanView() { panZoom = preferWide = false; }
        public void FocusHeldItem()
        {
            if (!preferWide && rc.State == DealState.Placement && drag != null && drag.Active) panZoom = true;
        }
        public void TogglePanView()
        {
            if (rc.State != DealState.Placement) return;
            panZoom = !panZoom;
            preferWide = !panZoom;
        }
        public float pressX, pressY, pressClock = -1f;
        public float clock;                             // 멈추지 않는 시계 (초)
        public float? buttonClock;                      // 긴 프레임을 보정한 확인용 시계. 없으면 clock을 쓴다
        /// <summary>저울 좌표가 화면의 어디인가. 없으면 장면에 붙는 글을 그리지 않는다.</summary>
        public Func<Vec3f, Vec2f> project;

        public bool paused, unfocused, atDoor;
        public bool route, routeSeen, reduceMotion, captions, coinBook;
        public VoiceSettings voice = new VoiceSettings();
        public bool voicePanel, voiceReady, liveAvailable, bossAvailable;
        public int englishTakes;
#if RIGGEDSCALE_COMON
        public bool canTalk;
        public ItemTag promisedTag;
#endif
        public VoiceLine spoken;
        public string spokenText;
        public int coinFocus, rushBest;
        public string heard = "";
        public float heardAt = -10f;
        public Fate focusFate;
        public int picture;
        public string PictureLabel { get { return picture == 1 ? "화질  최고" : picture == 2 ? "화질  절전" : "화질  자동"; } }
        public bool demo, openAll;                      // openAll: 회차와 직군을 다 연다 (디버그)
        public int nextCycle = 1;                       // 새 판에서 고를 회차와 직군
        public JobKind nextJob;

        public string note = "";                        // 화면에 잠깐 띄우는 말: 거절당한 까닭(붉은색)이나 알림
        public bool noteBad;
        public float noteAt = -10f, noteSec = 1.8f;
        int warnedAtAction = -1;
        internal bool ShowingNote { get { return !string.IsNullOrEmpty(note) && clock >= noteAt && clock - noteAt <= noteSec + 0.4f; } }

        public void Say(string text, bool bad, float sec = 1.8f)
        {
            note = text ?? "";
            noteBad = bad;
            noteAt = clock;
            noteSec = sec;
            warnedAtAction = bad && rc != null && rc.ShopOpen ? rc.MaintActions : -1;
        }

        // 부분 구매가 새로 낸 거절은 남기고, 구매·조합·봉인 해제 전에 했던 안내만 거둔다.
        internal void RefreshShopWarning()
        {
            if (warnedAtAction < 0 || (rc.ShopOpen && rc.MaintActions == warnedAtAction)) return;
            note = "";
            noteBad = false;
            warnedAtAction = -1;
        }

        public void Refused(bool ok, string why) { if (!ok) Say(why, true); }

        public int lockLevel;                           // 평형에 다가선 단계 (LockOn.Level)와 올라선 때
        public float lockAt = -10f;
        public float maintAt = -10f;                    // 정비에서 마지막으로 무엇을 한 때
        public float landed;                            // 내려앉은 금화의 비율 (Cascade.Landed)

        public float volume = 1f;
        public bool muted;
        public bool canReplay, exporting;
        public bool fileExport = true;  // 브라우저 저장소는 사용자에게 보이는 폴더가 아니다

        public int selected;                            // 정비에서 고른 소품 (없으면 0)
        public int tab, page;                           // 정비에서 펼친 진열과 쪽
        public int throwUid, throwCol, throwRow;        // 도굴꾼이 고르는 중인 것
        public float throwT;
        public string dragNote = "";                    // 끌고 있는 소품을 지금 자리에 놓을 수 없는 까닭
        public MovePreview? dropPreview;                // 실제로 고스트가 떠 있는 한 칸만
        public int hoverUid;                            // 배치에서 마우스 밑에 있는 접시 위의 소품 (없으면 0)

        public bool debug;                              // 디버그 판을 연다
        public string debugText = "";
    }

    /// <summary>
    /// 게임의 화면. 상태만 보고 그릴 것(g)을 새로 채운다. 여기 남는 것은 부드럽게 움직이려고 기억하는 값뿐이라, 언제 다시 그려도 게임에는 영향이 없다.
    /// 화면마다 파일이 하나다: Deal(배치와 3초), Verdict(판정), Shop(정비), Search(수색), End(정산과 끝), Menu(일시정지).
    /// </summary>
    public sealed partial class Hud
    {
        public readonly HudList g = new HudList();
        HudView v;
        RunController rc;
        float w, h, dt;
        HudHit hot, held;               // 마우스 밑에 있는 것(지난 프레임), 누르고 있는 것

        // ───── 색 ─────

        static readonly Ink Black = new Ink(0f, 0f, 0f, 1f);
        static readonly Ink Ivory = Ink.Hex(0xF7EDD8), Muted = Ink.Hex(0xBCAB91), Faint = Ink.Hex(0x85765F);
        static readonly Ink Gold = Ink.Hex(0xFFC94A), GoldTop = Ink.Hex(0xFFEDB0), GoldBottom = Ink.Hex(0xF09E22), Brass = Ink.Hex(0xB98A3C), BrassDim = Ink.Hex(0x6B5029);
        static readonly Ink Red = Ink.Hex(0xFF6250), RedDeep = Ink.Hex(0xA81F1C), Green = Ink.Hex(0x86E59A), Ice = Ink.Hex(0x9AD6FF), Rare = Ink.Hex(0xCFA2FF);
        static readonly Ink PanelTop = Ink.Hex(0x2A1C1B, 0.90f), PanelBottom = Ink.Hex(0x130C0E, 0.95f);

        // ───── 한 프레임 ─────

        /// <summary>화면을 새로 만든다. dt는 지난 프레임부터의 시간 (멈춘 동안에도 흐른다).</summary>
        public void Build(HudView view, float dt)
        {
            v = view;
            rc = view.rc;
            w = view.w;
            h = view.h;
            this.dt = Math.Max(0f, Math.Min(0.1f, dt));
            hot = g.At(view.mouseX, view.mouseY);
            if (!view.mouseDown) held = default(HudHit);
            g.Clear();
            builds++;
            if (rc == null) return;
            v.RefreshShopWarning();
            if (v.atDoor) { Cover(); TouchEcho(); return; }
            if (rc.InFall)
            {
                FallFilm();
                if (v.paused) PauseMenu();
                return;
            }
            if (!v.paused && (!v.route || rc.FinalFate == Fate.None)) v.coinBook = false;
            if (v.coinBook && !v.unfocused)
            {
                CoinBook();
                TouchEcho();
                return;
            }
            if (v.route && rc.FinalFate != Fate.None)
            {
                Paths();
                if (v.paused) PauseMenu();
                TouchEcho();
                return;
            }
            if (rc.Table != null && (rc.State == DealState.DealIntro || rc.State == DealState.Placement ||
                rc.State == DealState.Countdown || rc.State == DealState.CollapseJudge))
                OpenCounter(rc.Table);
            else switch (rc.State)
            {
                case DealState.DealIntro:
                case DealState.Placement:
                case DealState.Countdown: Deal(); break;
                case DealState.CollapseJudge: if (rc.Rush != null) RushVerdict(); else Verdict(); break;
                case DealState.Maintenance: if (rc.MaintPhase == MaintenancePhase.Open) Shop(); else SearchScreen(); break;
                case DealState.ActSettlement: SettlementScreen(); break;
                case DealState.RunOver: RunOverScreen(); break;
                case DealState.TrueEnding: EndingScreen(); break;
            }
            Note();
            if (!v.paused && v.spoken != null) DialogueCaption();
            if (v.debug) DebugPanel();
            if (v.paused) PauseMenu();
            TouchEcho();
        }

        void TouchEcho()
        {
            if (v.reduceMotion) return;
            float p = (v.clock - v.pressClock) / 0.34f;
            if (p < 0f || p > 1f) return;
            float k = (1f - p) * (1f - p);
            g.Ring(v.pressX, v.pressY, 10f + 30f * (1f - k), 3f, GoldTop.Fade(0.95f * k));
            g.Box(v.pressX - 5f, v.pressY - 5f, 10f, 10f, Ivory.Fade(k), 5f);
        }

        /// <summary>몇 번째 그림인가. 화면이 끊기지 않고 이어졌는지 볼 때 쓴다.</summary>
        int builds;

        /// <summary>마우스 단추를 눌렀다: 누른 자리. 떼는 자리(Release)와 같아야 눌린 것이다.</summary>
        public HudHit Press(float x, float y)
        {
            held = g.At(x, y);
            Arm(held);
            return held;
        }

        /// <summary>마우스 단추를 뗐다: 같은 자리에서 뗐으면 그것을 돌려준다.</summary>
        public HudHit Release(float x, float y)
        {
            HudHit was = held, now = g.At(x, y);
            held = default(HudHit);
            return was.Same(now) && now.on ? now : default(HudHit);
        }

        // ───── 부드럽게 움직이는 값 ─────

        readonly Dictionary<int, float> eased = new Dictionary<int, float>();
        readonly Dictionary<int, float> since = new Dictionary<int, float>();

        /// <summary>key의 값이 target을 따라간다. 처음 보는 key는 바로 target이다. rate는 1초에 다가가는 빠르기.</summary>
        float Slide(int key, float target, float rate)
        {
            float now;
            if (!eased.TryGetValue(key, out now) || float.IsNaN(now)) now = target;
            now = target + (now - target) * (float)Math.Exp(-rate * dt);
            if (Math.Abs(now - target) < 1e-4f) now = target;
            eased[key] = now;
            return now;
        }

        /// <summary>key가 켜진 뒤의 시간 (초). 꺼져 있으면 0이다.</summary>
        float Age(int key, bool on)
        {
            float t;
            if (!on) { since[key] = 0f; return 0f; }
            since.TryGetValue(key, out t);
            t += dt;
            since[key] = t;
            return t;
        }

        // 기억하는 값의 이름표. 소품마다 하나씩 쓰는 것은 여기에 uid를 더한다
        const int KeyCash = 1, KeyDebt = 2, KeySuspicion = 3, KeyFill = 4, KeyPlates = 5, KeyReady = 6, KeyShop = 7, KeyLoot = 8, KeyVerdict = 9, KeyShelf = 10,
            KeySlot = 10000, KeyCard = 20000;

        // ───── 글 ─────

        static readonly Dictionary<int, string> numbers = new Dictionary<int, string>();

        /// <summary>세 자리마다 쉼표를 찍은 수.</summary>
        public static string Num(int n)
        {
            string s;
            if (numbers.TryGetValue(n, out s)) return s;
            if (numbers.Count > 4000) numbers.Clear();
            s = n.ToString("#,0", CultureInfo.InvariantCulture);
            numbers[n] = s;
            return s;
        }

        public static string Money(int g) { return Num(g) + "G"; }
        static string F1(float x) { return x.ToString("0.0", CultureInfo.InvariantCulture); }
        static string F2(float x) { return x.ToString("0.00", CultureInfo.InvariantCulture); }

        static bool Jong(string word)
        {
            if (string.IsNullOrEmpty(word)) return false;
            char c = word[word.Length - 1];
            return c >= 0xAC00 && c <= 0xD7A3 && (c - 0xAC00) % 28 != 0;
        }

        /// <summary>받침에 맞는 조사를 붙인다: Josa("청진기", "을", "를") → "청진기를".</summary>
        public static string Josa(string word, string closed, string open) { return word + (Jong(word) ? closed : open); }

        /// <summary>폭에 맞춘 글자 크기. 원래 크기의 0.7배까지 줄인다.</summary>
        static float Fit(string s, float maxW, float size, HudFont font = HudFont.Sans)
        {
            float width = HudFonts.Width(font, s, size);
            return width <= maxW ? size : Math.Max(size * 0.7f, size * maxW / width);
        }

        readonly List<string> wrapped = new List<string>();

        /// <summary>폭에 맞춰 여러 줄로 쓴다 (띄어쓰기에서 끊는다). 쓴 높이를 돌려준다.</summary>
        float Lines(string s, float x, float y, float maxW, float size, Ink color, HudAlign align = HudAlign.Left, float gap = 1.45f, float outline = 0f)
        {
            wrapped.Clear();
            int start = 0, space = -1;
            for (int i = 0; i <= s.Length; i++)
            {
                if (i < s.Length && s[i] != ' ') continue;
                if (space > start && HudFonts.Width(HudFont.Sans, s.Substring(start, i - start), size) > maxW)
                {
                    wrapped.Add(s.Substring(start, space - start));
                    start = space + 1;
                }
                space = i;
            }
            wrapped.Add(s.Substring(start));
            for (int i = 0; i < wrapped.Count; i++) g.Text(wrapped[i], x, y + i * size * gap, size, color, align, HudFont.Sans, outline);
            return wrapped.Count * size * gap;
        }

        /// <summary>장면 위에 바로 쓰는 자막: 흰 글씨에 두꺼운 검은 외곽선. *별표* 사이의 말만 금색이다.</summary>
        float Caption(string s, float x, float y, float size, HudAlign align = HudAlign.Center, Ink? color = null)
        {
            float total = 0f;
            for (int i = 0; i < s.Length; i++) if (s[i] != '*') total += HudFonts.Advance(HudFont.Sans, s[i]) * size * 0.001f;
            float at = align == HudAlign.Center ? x - total * 0.5f : (align == HudAlign.Right ? x - total : x);
            int from = 0;
            bool gold = false;
            for (int i = 0; i <= s.Length; i++)
            {
                if (i < s.Length && s[i] != '*') continue;
                if (i > from)
                {
                    string part = s.Substring(from, i - from);
                    Ink c = gold ? Gold : (color ?? Ivory);
                    at += g.Text(part, at, y, size, gold ? Ink.Mix(c, GoldTop, 0.4f) : c, c, HudAlign.Left, HudFont.Sans, Math.Max(2.5f, size * 0.10f), Black.Fade(0.92f), size * 0.07f);
                }
                gold = !gold;
                from = i + 1;
            }
            return total;
        }

        /// <summary>금빛 큰 글씨.</summary>
        float GoldText(string s, float x, float y, float size, HudAlign align, HudFont font = HudFont.Black, float outline = -1f)
        {
            return g.Text(s, x, y, size, GoldTop, GoldBottom, align, font, outline < 0f ? size * 0.07f : outline, Black.Fade(0.92f), size * 0.05f);
        }

        // ───── 판과 단추 ─────

        /// <summary>어두운 나무 판에 놋쇠 테.</summary>
        void Panel(float x, float y, float pw, float ph, float radius = 12f, bool block = true)
        {
            g.Shadow(x - 2f, y + 4f, pw + 4f, ph + 4f, Black.Fade(0.55f), radius + 4f, 16f);
            g.Box(x, y, pw, ph, PanelTop, PanelBottom, radius, 1.5f, BrassDim.Fade(0.95f));
            g.Box(x + radius, y + 1.5f, pw - radius * 2f, 1f, Gold.Fade(0.28f));
            if (block) g.Hit(new HudHit { x = x, y = y, w = pw, h = ph, act = HudAct.Block, a = (int)(x * 7f + y * 13f), on = false });
        }

        enum Look { Plain, Gold, Red, Quiet }

        /// <summary>단추 하나. 켜져 있고 마우스가 위에 있으면 밝아지고, 누르고 있으면 내려앉는다.</summary>
        bool Button(float x, float y, float bw, float bh, string label, Look look, HudAct act, bool on = true, string why = "", int a = 0, int b = 0, string id = null, string key = null, float size = 0f,
            string detail = null, Ink? detailColor = null, bool press = false)
        {
            var hit = new HudHit { x = x, y = y, w = bw, h = bh, act = act, a = a, b = b, id = id, on = on, why = why, press = press };
            bool over = hot.Same(hit) && on, down = held.Same(hit) && on;
            g.Hit(hit);
            float r = Math.Min(10f, bh * 0.28f), lift = down ? 1.5f : (over ? -1.5f : 0f);
            y += lift;
            if (size <= 0f) size = Math.Min(22f, bh * 0.44f);
            Ink top, bottom, line, text;
            switch (look)
            {
                case Look.Gold: top = Ink.Hex(0xFFD465); bottom = Ink.Hex(0xC97F1E); line = Ink.Hex(0xFFF0B8); text = Ink.Hex(0x2A1405); break;
                case Look.Red: top = Ink.Hex(0xC4342B); bottom = Ink.Hex(0x74130F); line = Ink.Hex(0xFF9A80); text = Ivory; break;
                case Look.Quiet: top = Ink.Hex(0x1C1314, 0.55f); bottom = Ink.Hex(0x120B0D, 0.65f); line = BrassDim.Fade(0.8f); text = Muted; break;
                default: top = Ink.Hex(0x4A3427); bottom = Ink.Hex(0x281A16); line = Brass; text = Ivory; break;
            }
            if (over) { top = top.Light(1.16f); bottom = bottom.Light(1.16f); if (look == Look.Quiet) text = Ivory; }
            if (!on) { top = Ink.Hex(0x2B2423, 0.75f); bottom = Ink.Hex(0x1B1616, 0.8f); line = Ink.Hex(0x50453A, 0.8f); text = Faint; }
            if (on && look != Look.Quiet) g.Shadow(x, y + 4f, bw, bh, Black.Fade(0.5f), r, 9f);
            g.Box(x, y, bw, bh, top, bottom, r, over ? 2f : 1.5f, line);
            float room = bw - 16f;
            float cy = y + bh * (detail == null ? .5f : .34f);
            if (detail != null)
                g.Text(detail, x + bw * .5f, y + bh * .72f, Fit(detail, room, 21f), detailColor ?? text, HudAlign.Center);
            if (key != null && !v.touch)
            {
                float kw = Math.Max(24f, HudFonts.Width(HudFont.Sans, key, 13f) + 12f), kx = x + bw - kw - 8f;
                KeyCap(key, kx, cy - 11f, kw, on ? (look == Look.Gold ? Ink.Hex(0x2A1405) : Ivory) : Faint);
                room -= kw + 6f;
                size = Fit(label, room, size);
                g.Text(label, x + 8f + room * 0.5f, cy, size, text, HudAlign.Center);
            }
            else g.Text(label, x + bw * 0.5f, cy, Fit(label, room, size), text, HudAlign.Center);
            return over;
        }

        /// <summary>자판의 글쇠 그림.</summary>
        void KeyCap(string key, float x, float y, float kw, Ink color)
        {
            g.Box(x, y, kw, 22f, color.Fade(0.10f), color.Fade(0.16f), 5f, 1.2f, color.Fade(0.65f));
            g.Text(key, x + kw * 0.5f, y + 11f, 13f, color, HudAlign.Center);
        }

        /// <summary>둥근 딱지. 폭을 돌려준다.</summary>
        float Chip(string s, float x, float y, float size, Ink color, float fill = 0.16f, HudAlign align = HudAlign.Left)
        {
            float cw = HudFonts.Width(HudFont.Sans, s, size) + size * 1.1f, ch = size * 1.75f;
            if (align == HudAlign.Right) x -= cw;
            else if (align == HudAlign.Center) x -= cw * 0.5f;
            g.Box(x, y - ch * 0.5f, cw, ch, Ink.Hex(0x120B0D, 0.82f), Ink.Hex(0x0C0708, 0.86f), ch * 0.5f, 1.2f, color.Fade(0.65f));
            g.Box(x, y - ch * 0.5f, cw, ch, color.Fade(fill), ch * 0.5f);
            g.Text(s, x + cw * 0.5f, y, size, color, HudAlign.Center);
            return cw;
        }

        /// <summary>채워지는 막대.</summary>
        void Bar(float x, float y, float bw, float bh, float value, Ink from, Ink to)
        {
            g.Box(x, y, bw, bh, Black.Fade(0.65f), Black.Fade(0.45f), bh * 0.5f, 1f, BrassDim.Fade(0.7f));
            float fill = V3.Clamp01(value) * (bw - 3f);
            if (fill > 1f) g.Box(x + 1.5f, y + 1.5f, Math.Max(fill, bh - 3f), bh - 3f, from, to, bh * 0.5f, 0f, default(Ink));
        }

        /// <summary>정비 중에는 상점과 가방을 가리지 않게 보스와 메뉴 사이에 놓는다.</summary>
        void Note()
        {
            float t = v.clock - v.noteAt;
            if (!v.ShowingNote) return;
            float was = g.Alpha(1f - V3.Step(v.noteSec, v.noteSec + 0.4f, t));
            float shake = t < 0.3f ? V3.Sin(t * 70f) * 6f * (1f - t / 0.3f) : 0f;
            // 긴 오류 문구는 기존의 넓은 줄을 쓴다. Fit은 원래 크기의 70%까지만 글자를 줄인다.
            bool shop = rc.ShopOpen && !rc.LootOpen && HudFonts.Width(HudFont.Sans, v.note, 22f * .7f) <= ShopGap - 64f;
            float size = Fit(v.note, shop ? ShopGap - 64f : w - 100f, 22f);
            float tw = HudFonts.Width(HudFont.Sans, v.note, size) + 44f;
            if (!v.noteBad || v.reduceMotion) shake = 0f;
            float cx = (shop ? ShopCenter : w * 0.5f) + shake, y = shop ? Edge + PlateH * .5f : h - 232f;
            g.Box(cx - tw * 0.5f, y - 21f, tw, 42f, Ink.Hex(v.noteBad ? 0x3A0F0E : 0x2A1C10, 0.92f), Ink.Hex(v.noteBad ? 0x210808 : 0x140C08, 0.95f), 21f, 1.5f, (v.noteBad ? Red : Gold).Fade(0.8f));
            g.Text(v.note, cx, y, size, v.noteBad ? Ink.Hex(0xFFD9CF) : GoldTop, HudAlign.Center);
            g.Alpha(was);
        }
    }
}
