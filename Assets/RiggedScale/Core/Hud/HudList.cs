using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    // 화면의 글과 버튼도 엔진을 모르는 목록으로 만든다: 무엇을 어디에 그리는가(HudDraw)와 어디를 누르면 무엇을 하는가(HudHit).
    // Unity 쪽(HudPainter)은 이 목록을 메시로 옮겨 그리기만 하고, tools/NoirPreview는 같은 목록을 캔버스에 그린다.
    // 좌표는 화면 단위다: 왼쪽 위가 (0,0), 높이가 900인 화면을 기준으로 한다 (HudLayout.Scale을 곱하면 픽셀).

    /// <summary>화면에 칠하는 색 (sRGB 0~1)과 불투명도.</summary>
    public struct Ink
    {
        public float r, g, b, a;

        public Ink(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }

        /// <summary>0xRRGGBB와 불투명도.</summary>
        public static Ink Hex(int rgb, float a = 1f)
        {
            return new Ink(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
        }

        /// <summary>불투명도에 k를 곱한다.</summary>
        public Ink Fade(float k) { return new Ink(r, g, b, a * k); }

        /// <summary>k가 1보다 크면 밝게, 작으면 어둡게.</summary>
        public Ink Light(float k) { return new Ink(Math.Min(1f, r * k), Math.Min(1f, g * k), Math.Min(1f, b * k), a); }

        public static Ink Mix(Ink x, Ink y, float k)
        {
            return new Ink(V3.Mix(x.r, y.r, k), V3.Mix(x.g, y.g, k), V3.Mix(x.b, y.b, k), V3.Mix(x.a, y.a, k));
        }

        public Vec3f Rgb { get { return new Vec3f(r, g, b); } }
    }

    /// <summary>Sans 화면의 글, Black 큰 판정 글과 숫자, Serif 제목과 이름.</summary>
    public enum HudFont : byte { Sans, Black, Serif }
    public enum HudAlign : byte { Left, Center, Right }
    public enum HudKind : byte { Box, Ring, Glow, Text, Icon }

    /// <summary>그릴 것 하나. 앞의 것부터 차례로 그린다.</summary>
    public struct HudDraw
    {
        public HudKind kind;
        /// <summary>
        /// Box, Glow, Icon: 왼쪽 위와 크기. Ring: 가운데(x, y), 바깥 반지름(w), 굵기(h). Text: 글줄의 시작(x)과 밑선(y), 재어 둔 폭(w), 글자 크기(h).
        /// </summary>
        public float x, y, w, h;
        public Ink top, bottom;             // 위에서 아래로 바뀌는 색 (Icon은 top을 곱한다)
        public Ink line;                    // 테두리나 글자 외곽선의 색
        public float border;                // 그 굵기
        public float radius;                // Box: 모서리의 반지름
        public float soft;                  // Box: 가장자리를 이만큼 흐린다 (그림자). Text: 이만큼 아래로 그림자
        public float from, sweep;           // Ring: 시작 각과 도는 각 (도, 12시에서 시계 방향)
        public string text;                 // 글 또는 그림의 이름
        public HudFont font;
        public float zoom, turn, px, py;    // (px, py)를 중심으로 zoom배, 시계 방향으로 turn도
    }

    /// <summary>누르면 할 일.</summary>
    public enum HudAct : byte
    {
        None,
        // 거래
        Skip, Bell, Forfeit, Detonate, Rewind, Confirm, Grab,
        // 직군
        ThrowItem, ThrowCell, ThrowTime, PlanThrow, CancelThrow, PlanBurn, CancelBurn,
        // 정비
        Select, Repair, RepairAll, Hollow, Polish, Combine, FillAll, Discard, MoveSlot, Timer,
        Buy, BuyFence, Restock, Intel, Compress, Stash, Unseal, Loot, Tab, Search, NextDeal,
        // 막과 판
        Continue, NewRun, SameSeed, Cycle, Job, Route, InspectFate, CloseRoute,
        // 메뉴
        Pause, Resume, Volume, Mute, Replay, Export, Debug, Enter, Picture, Motion, Captions, PlaceCell, TurnItem, ReturnItem, PutBack,
        /// <summary>누를 수 없지만 뒤의 것을 가린다 (판, 카드의 바탕).</summary>
        Block,
        CloseReplay, PanView, RetryDeal, Sleight, CoinBook, PickCoin, CloseCoins,
        Rush, Raise, Bank, ResetRush, Assist, Again, Door, Distract, SkipFall,
        VoicePanel, VoiceLevel, VoiceMute, VoiceOnline,
#if RIGGEDSCALE_COMON
        Parley,
#endif
        Testimony, TrickCard, Protect, StopScale, EditOffer, WriteStory, ResumeDeal,
    }

    /// <summary>누를 수 있는 자리.</summary>
    public struct HudHit
    {
        public float x, y, w, h;
        public HudAct act;
        public int a, b;
        public string id;
        public bool on;             // 꺼져 있으면 눌러도 아무 일이 없다 (까닭은 why)
        public bool press;          // 뗄 때가 아니라 누르는 순간 한다 (가방에서 집기, 소리 크기)
        public string why;

        public bool Holds(float px, float py) { return px >= x && px < x + w && py >= y && py < y + h; }
        public bool Same(HudHit o) { return act != HudAct.None && act == o.act && a == o.a && b == o.b && id == o.id; }
    }

    /// <summary>글자의 폭과 자리. 글꼴 파일에서 뽑은 표(HudFontData)를 쓴다.</summary>
    public static class HudFonts
    {
        const int Count = 3, HangulFirst = 0xAC00, HangulCount = 11172;
        static readonly int[][] ascii = { HudFontData.SansAscii, HudFontData.BlackAscii, HudFontData.SerifAscii };
        static readonly string[] other = { HudFontData.SansOther, HudFontData.BlackOther, HudFontData.SerifOther };
        static readonly int[][] otherWidth = { HudFontData.SansOtherWidth, HudFontData.BlackOtherWidth, HudFontData.SerifOtherWidth };
        static readonly short[][] hangul = { Table(HudFontData.SansHangul, HudFontData.SansHangulPick, HudFontData.SansHangulWidth),
            Table(HudFontData.BlackHangul, HudFontData.BlackHangulPick, HudFontData.BlackHangulWidth),
            Table(HudFontData.SerifHangul, HudFontData.SerifHangulPick, HudFontData.SerifHangulWidth) };

        /// <summary>Resources/Fonts 안의 파일 이름.</summary>
        public static readonly string[] Files = { "IBMPlexSansKR-Bold", "BlackHanSans-Regular", "SongMyung-Regular" };

        // 글줄의 가운데에서 밑선까지 (글자 크기의 배수): 한글의 눈에 보이는 가운데에 맞춘다
        static readonly float[] middle = { 0.31f, 0.345f, 0.325f };

        static short[] Table(string text, string pick, int[] widths)
        {
            var t = new short[HangulCount];
            if (text == null) { for (int i = 0; i < t.Length; i++) t[i] = (short)widths[0]; return t; }
            for (int i = 0; i < text.Length; i++) t[text[i] - HangulFirst] = (short)widths[pick[i] - 'A'];
            return t;
        }

        /// <summary>글자의 폭 (글자 크기 1000일 때). 글꼴에 없는 글자는 0.</summary>
        public static int Advance(HudFont font, char c)
        {
            int f = (int)font;
            if (c >= HangulFirst && c < HangulFirst + HangulCount) return hangul[f][c - HangulFirst];
            if (c >= 32 && c < 127) return ascii[f][c - 32];
            int i = other[f].IndexOf(c);
            return i < 0 ? 0 : otherWidth[f][i];
        }

        public static bool Has(HudFont font, char c) { return Advance(font, c) > 0; }

        public static float Width(HudFont font, string text, float size)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            int sum = 0;
            for (int i = 0; i < text.Length; i++) sum += Advance(font, text[i]);
            return sum * size * 0.001f;
        }

        /// <summary>글줄의 가운데 높이가 y일 때 밑선의 높이.</summary>
        public static float Baseline(HudFont font, float y, float size) { return y + middle[(int)font] * size; }
    }

    /// <summary>한 프레임의 화면: 그릴 것과 누를 수 있는 자리.</summary>
    public sealed class HudList
    {
        public readonly List<HudDraw> draws = new List<HudDraw>();
        public readonly List<HudHit> hits = new List<HudHit>();

        float zoom = 1f, turn, px, py, alpha = 1f;

        public void Clear()
        {
            draws.Clear();
            hits.Clear();
            Straight();
            alpha = 1f;
        }

        /// <summary>그다음에 그리는 것들을 (px, py) 중심으로 키우고 돌린다. Straight()로 되돌린다.</summary>
        public void Bend(float zoom, float turnDeg, float px, float py) { this.zoom = zoom; turn = turnDeg; this.px = px; this.py = py; }
        public void Straight() { zoom = 1f; turn = 0f; px = 0f; py = 0f; }

        /// <summary>그다음에 그리는 것들의 불투명도. 지난 값을 돌려준다.</summary>
        public float Alpha(float a) { float was = alpha; alpha = a; return was; }
        public float AlphaNow { get { return alpha; } }

        void Add(HudDraw d)
        {
            d.top = d.top.Fade(alpha);
            d.bottom = d.bottom.Fade(alpha);
            d.line = d.line.Fade(alpha);
            d.zoom = zoom; d.turn = turn; d.px = px; d.py = py;
            if (zoom > 0.001f && (d.top.a > 0.002f || d.bottom.a > 0.002f || d.line.a > 0.002f)) draws.Add(d);
        }

        public void Box(float x, float y, float w, float h, Ink fill, float radius = 0f) { Box(x, y, w, h, fill, fill, radius, 0f, default(Ink)); }

        public void Box(float x, float y, float w, float h, Ink top, Ink bottom, float radius, float border, Ink line)
        {
            if (w <= 0f || h <= 0f) return;
            Add(new HudDraw { kind = HudKind.Box, x = x, y = y, w = w, h = h, top = top, bottom = bottom, radius = Math.Min(radius, Math.Min(w, h) * 0.5f), border = border, line = line });
        }

        /// <summary>가장자리가 soft만큼 번지는 그림자.</summary>
        public void Shadow(float x, float y, float w, float h, Ink color, float radius, float soft)
        {
            Add(new HudDraw { kind = HudKind.Box, x = x, y = y, w = w, h = h, top = color, bottom = color, radius = radius, soft = soft });
        }

        /// <summary>빛처럼 더해지는 둥근 번짐.</summary>
        public void Glow(float cx, float cy, float rx, float ry, Ink color)
        {
            Add(new HudDraw { kind = HudKind.Glow, x = cx - rx, y = cy - ry, w = rx * 2f, h = ry * 2f, top = color, bottom = color });
        }

        /// <summary>고리나 고리의 한 토막. 각도는 12시에서 시계 방향.</summary>
        public void Ring(float cx, float cy, float radius, float thick, Ink color, float fromDeg = 0f, float sweepDeg = 360f)
        {
            if (sweepDeg <= 0f) return;
            Add(new HudDraw { kind = HudKind.Ring, x = cx, y = cy, w = radius, h = thick, top = color, bottom = color, from = fromDeg, sweep = Math.Min(360f, sweepDeg) });
        }

        /// <summary>모델로 그린 그림 (ItemIcon). tint를 곱한다.</summary>
        public void Icon(string id, float x, float y, float size, Ink tint)
        {
            Add(new HudDraw { kind = HudKind.Icon, x = x, y = y, w = size, h = size, top = tint, bottom = tint, text = id });
        }

        /// <summary>글 한 줄. y는 글줄의 가운데다. 그린 폭을 돌려준다.</summary>
        public float Text(string s, float x, float y, float size, Ink color, HudAlign align = HudAlign.Left, HudFont font = HudFont.Sans, float outline = 0f)
        {
            return Text(s, x, y, size, color, color, align, font, outline, new Ink(0f, 0f, 0f, 1f), 0f);
        }

        public float Text(string s, float x, float y, float size, Ink top, Ink bottom, HudAlign align, HudFont font, float outline, Ink line, float drop)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            float w = HudFonts.Width(font, s, size);
            if (align == HudAlign.Center) x -= w * 0.5f;
            else if (align == HudAlign.Right) x -= w;
            Add(new HudDraw { kind = HudKind.Text, x = x, y = HudFonts.Baseline(font, y, size), w = w, h = size, top = top, bottom = bottom, line = outline > 0f || drop > 0f ? line : default(Ink),
                border = outline, soft = drop, text = s, font = font });
            return w;
        }

        public void Hit(HudHit h) { hits.Add(h); }

        /// <summary>그 자리의 가장 위에 있는 것. 없으면 act가 None.</summary>
        public HudHit At(float x, float y)
        {
            for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Holds(x, y)) return hits[i];
            return default(HudHit);
        }
    }
}
