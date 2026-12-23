using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace RiggedScale.Core
{
    /// <summary>글자 하나가 글꼴 그림의 어디에 있고 펜에서 얼마나 떨어져 앉는가. 길이는 픽셀이고, 밑선에서 위가 +y다.</summary>
    public struct HudGlyph
    {
        public float minX, minY, maxX, maxY;
        public Vec2f topLeft, topRight, bottomRight, bottomLeft;        // 글꼴 그림의 자리. 누워 있을 수도 있어서 모서리마다 따로 적는다
    }

    /// <summary>글꼴과 소품 그림을 들고 있는 쪽: Unity에서는 HudPainter, 미리보기에서는 캔버스.</summary>
    public interface IHudArt
    {
        /// <summary>그 크기(픽셀)로 그려 둔 글자. 아직 없거나 글꼴에 없으면 false.</summary>
        bool Glyph(HudFont font, char c, int px, out HudGlyph glyph);
        /// <summary>소품 그림의 자리 (u0, v0는 왼쪽 위, u1, v1은 오른쪽 아래). 아직 안 그렸으면 false.</summary>
        bool Icon(string id, out Vec2f topLeft, out Vec2f bottomRight);
    }

    /// <summary>RsHud 셰이더의 정점 하나 (52바이트). 필드의 순서가 곧 정점 버퍼의 모양이다.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HudVertex
    {
        public float x, y, z;
        public uint fill;               // RGBA, 채널마다 1바이트
        public float a, b, c, d;        // TEXCOORD0
        public float e, f, g, kind;     // TEXCOORD1
        public uint rim;
    }

    /// <summary>
    /// 화면 목록(HudList)을 사각형으로 옮긴다. 네 정점이 사각형 하나이고 앞의 것이 먼저 그려진다. 좌표는 픽셀, 왼쪽 위가 (0,0).
    /// 상자와 고리의 가장자리는 셰이더가 거리로 다듬고, 글자는 글꼴 그림을 붙인다. 외곽선은 같은 글자를 둘레로 조금씩 밀어 여러 번 그린 것이다.
    /// </summary>
    public sealed class HudMesh
    {
        public const float KindBox = 0f, KindRing = 1f, KindGlow = 2f, KindText = 3f, KindIcon = 6f;

        public HudVertex[] vertices = new HudVertex[8192];
        public int count;

        /// <summary>글꼴 그림에 새길 글자의 크기. 64픽셀까지는 딱 그 크기로 (또렷하다), 그보다 크면 4픽셀마다 한 벌로 새기고 늘려 쓴다.</summary>
        public static int RasterPx(float px)
        {
            int n = (int)Math.Round(px);
            if (n < 6) return 6;
            if (n > 220) return 220;
            return n <= 64 ? n : (n + 2) / 4 * 4;
        }

        // 지금 그리는 것의 변환: 화면 단위 → 픽셀. px = ox + x·ax − y·bx, py = oy + x·bx + y·ax
        float k, s, cos, sin, ox, oy, ax, bx;

        void Aim(ref HudDraw d)
        {
            s = k * d.zoom;
            if (d.turn == 0f) { cos = 1f; sin = 0f; }
            else { cos = V3.Cos(d.turn * V3.Tau / 360f); sin = V3.Sin(d.turn * V3.Tau / 360f); }
            ax = s * cos;
            bx = s * sin;
            ox = k * d.px - d.px * ax + d.py * bx;
            oy = k * d.py - d.px * bx - d.py * ax;
        }

        public void Build(HudList list, float scale, IHudArt art)
        {
            count = 0;
            k = scale;
            List<HudDraw> draws = list.draws;
            for (int i = 0; i < draws.Count; i++)
            {
                HudDraw d = draws[i];
                Aim(ref d);
                switch (d.kind)
                {
                    case HudKind.Box: Box(ref d); break;
                    case HudKind.Ring: Ring(ref d); break;
                    case HudKind.Glow: Glow(ref d); break;
                    case HudKind.Icon: Icon(ref d, art); break;
                    default: Text(ref d, art); break;
                }
            }
        }

        static uint Pack(Ink c) { return Byte(c.r) | Byte(c.g) << 8 | Byte(c.b) << 16 | Byte(c.a) << 24; }
        static uint Byte(float x) { return x <= 0f ? 0u : x >= 1f ? 255u : (uint)(x * 255f + 0.5f); }

        int Quad()
        {
            if (count + 4 > vertices.Length) Array.Resize(ref vertices, vertices.Length * 2);
            int at = count;
            count += 4;
            return at;
        }

        /// <summary>가운데가 (cx, cy)인 사각형: 모서리의 자리와, 거기서 셰이더가 읽는 자리(uv0.xy = 가운데에서 본 픽셀 × unit).</summary>
        void Plate(float cx, float cy, float hw, float hh, float unitX, float unitY, uint top, uint bottom, HudVertex rest)
        {
            int at = Quad();
            for (int i = 0; i < 4; i++)
            {
                float lx = i == 1 || i == 2 ? hw : -hw, ly = i >= 2 ? hh : -hh;
                HudVertex q = rest;
                q.x = cx + lx * cos - ly * sin;
                q.y = cy + lx * sin + ly * cos;
                q.fill = i >= 2 ? bottom : top;
                q.a = lx * unitX;
                q.b = ly * unitY;
                vertices[at + i] = q;
            }
        }

        void Box(ref HudDraw d)
        {
            float hw = d.w * 0.5f, hh = d.h * 0.5f, x = d.x + hw, y = d.y + hh;
            hw *= s;
            hh *= s;
            float soft = d.soft * s, pad = 1f + soft;
            Plate(ox + x * ax - y * bx, oy + x * bx + y * ax, hw + pad, hh + pad, 1f, 1f, Pack(d.top), Pack(d.bottom),
                new HudVertex { c = hw, d = hh, e = Math.Min(d.radius * s, Math.Min(hw, hh)), f = d.border * s, g = soft, kind = KindBox, rim = Pack(d.line) });
        }

        void Ring(ref HudDraw d)
        {
            float r = d.w * s, reach = r + 1f;
            Plate(ox + d.x * ax - d.y * bx, oy + d.x * bx + d.y * ax, reach, reach, 1f, 1f, Pack(d.top), Pack(d.top),
                new HudVertex { c = r, d = d.h * s, e = d.from / 360f - (float)Math.Floor(d.from / 360f), f = d.sweep / 360f, kind = KindRing });
        }

        void Glow(ref HudDraw d)
        {
            float x = d.x + d.w * 0.5f, y = d.y + d.h * 0.5f, hw = d.w * 0.5f * s, hh = d.h * 0.5f * s;
            if (hw < 0.01f || hh < 0.01f) return;
            Plate(ox + x * ax - y * bx, oy + x * bx + y * ax, hw, hh, 1f / hw, 1f / hh, Pack(d.top), Pack(d.top), new HudVertex { kind = KindGlow });
        }

        void Icon(ref HudDraw d, IHudArt art)
        {
            Vec2f from, to;
            if (!art.Icon(d.text, out from, out to)) return;
            float x = d.x + d.w * 0.5f, y = d.y + d.h * 0.5f;
            int at = count;
            Plate(ox + x * ax - y * bx, oy + x * bx + y * ax, d.w * 0.5f * s, d.h * 0.5f * s, 0f, 0f, Pack(d.top), Pack(d.top), new HudVertex { kind = KindIcon });
            for (int i = 0; i < 4; i++)
            {
                vertices[at + i].a = i == 1 || i == 2 ? to.x : from.x;
                vertices[at + i].b = i >= 2 ? to.y : from.y;
            }
        }

        // ───── 글 ─────

        HudGlyph[] glyphs = new HudGlyph[64];
        float[] pens = new float[64];

        void Text(ref HudDraw d, IHudArt art)
        {
            string text = d.text;
            float px = d.h * k;
            int raster = RasterPx(px), n = 0;
            float startX = ox + d.x * ax - d.y * bx, startY = oy + d.x * bx + d.y * ax, step = d.h * 0.001f * s, pen = 0f;
            // 가만히 있는 글은 픽셀에 맞춰 앉힌다: 늘이거나 반 칸 어긋나면 작은 글씨가 흐려진다
            bool still = d.turn == 0f && d.zoom > 0.999f && d.zoom < 1.001f && raster <= 64 && raster > 6;
            float size = still ? 1f : px / raster * d.zoom;
            if (still) startY = (float)Math.Round(startY);
            if (text.Length > glyphs.Length)
            {
                glyphs = new HudGlyph[text.Length + 32];
                pens = new float[text.Length + 32];
            }
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c != ' ' && art.Glyph(d.font, c, raster, out glyphs[n]))
                {
                    pens[n] = still ? (float)Math.Round(startX + pen) - startX : pen;
                    n++;
                }
                pen += HudFonts.Advance(d.font, c) * step;
            }
            if (n == 0) return;

            float kind = KindText + (int)d.font, rim = d.border * s, drop = d.soft * s;
            if (d.line.a > 0.002f)
            {
                uint line = Pack(Thin(d.line, rim > 0f));
                if (rim > 0f)
                {
                    int around = rim < 1.2f ? 8 : rim < 2.6f ? 12 : rim < 6f ? 16 : 20;
                    // 두꺼운 외곽선은 안쪽에도 한 겹: 가는 획의 둘레에 틈이 남지 않는다
                    if (rim > 4f) Around(n, startX, startY, size, rim * 0.5f, 8, 0f, line, kind);
                    if (drop > 0f) Around(n, startX, startY, size, rim, around, drop, line, kind);
                    Around(n, startX, startY, size, rim, around, 0f, line, kind);
                }
                else if (drop > 0f) for (int i = 0; i < n; i++) Letter(i, startX, startY, size, 0f, drop, line, line, kind);
            }
            uint top = Pack(d.top), bottom = Pack(d.bottom);
            float tall = 1f / (d.h * s);
            for (int i = 0; i < n; i++)
            {
                if (top == bottom) { Letter(i, startX, startY, size, 0f, 0f, top, bottom, kind); continue; }
                // 글줄의 위(밑선에서 0.78)부터 아래(0.10)까지 색이 바뀐다
                uint high = Pack(Ink.Mix(d.top, d.bottom, V3.Clamp01((0.78f - glyphs[i].maxY * size * tall) / 0.88f)));
                uint low = Pack(Ink.Mix(d.top, d.bottom, V3.Clamp01((0.78f - glyphs[i].minY * size * tall) / 0.88f)));
                Letter(i, startX, startY, size, 0f, 0f, high, low, kind);
            }
        }

        /// <summary>외곽선은 여러 장이 겹친다. 사라지는 중이라 옅을 때는 한 장을 더 옅게 해서, 겹친 뒤의 짙기가 글자와 같이 옅어지게 한다.</summary>
        static Ink Thin(Ink line, bool layered)
        {
            if (!layered || line.a >= 0.9f) return line;
            line.a = 1f - (float)Math.Pow(1f - line.a, V3.Mix(0.28f, 1f, V3.Step(0.6f, 0.9f, line.a)));
            return line;
        }

        /// <summary>반지름 r의 둘레에 글줄을 여러 번. drop이 있으면 아래쪽 반 바퀴만 그만큼 내려서 그린다 (그림자).</summary>
        void Around(int n, float startX, float startY, float size, float r, int copies, float drop, uint line, float kind)
        {
            for (int j = 0; j < copies; j++)
            {
                float at = j * V3.Tau / copies, dx = V3.Cos(at) * r, dy = V3.Sin(at) * r;
                if (drop > 0f && dy < -0.01f * r) continue;
                for (int i = 0; i < n; i++) Letter(i, startX, startY, size, dx, dy + drop, line, line, kind);
            }
        }

        void Letter(int i, float startX, float startY, float size, float dx, float dy, uint top, uint bottom, float kind)
        {
            int at = Quad();
            HudGlyph g = glyphs[i];
            float x0 = pens[i] + g.minX * size + dx, x1 = pens[i] + g.maxX * size + dx, y0 = dy - g.maxY * size, y1 = dy - g.minY * size;
            Corner(at, startX, startY, x0, y0, g.topLeft, top, kind);
            Corner(at + 1, startX, startY, x1, y0, g.topRight, top, kind);
            Corner(at + 2, startX, startY, x1, y1, g.bottomRight, bottom, kind);
            Corner(at + 3, startX, startY, x0, y1, g.bottomLeft, bottom, kind);
        }

        void Corner(int at, float startX, float startY, float x, float y, Vec2f uv, uint color, float kind)
        {
            vertices[at] = new HudVertex { x = startX + x * cos - y * sin, y = startY + x * sin + y * cos, fill = color, a = uv.x, b = uv.y, kind = kind };
        }
    }
}
