using System;
using System.Collections.Generic;
using RiggedScale.Core;

namespace RiggedScale.Tests
{
    /// <summary>
    /// 화면 하나를 눈 대신 살핀다: 글꼴에 없는 글자, 화면 밖으로 나간 글, 겹친 글, 겹친 단추, 너무 작은 글씨.
    /// 튀어나오는 중(zoom이 1이 아님)이거나 거의 안 보이는 것은 보지 않는다.
    /// </summary>
    public static class HudLint
    {
        /// <summary>시험할 창 크기 (픽셀). 화면 단위로 바꿔서 쓴다.</summary>
        public static readonly int[][] Sizes = { new[] { 1280, 720 }, new[] { 1920, 1080 }, new[] { 1920, 1200 }, new[] { 1024, 768 }, new[] { 2560, 1080 }, new[] { 960, 540 } };

        struct Rect
        {
            public float x0, y0, x1, y1;
            public float Area { get { return Math.Max(0f, x1 - x0) * Math.Max(0f, y1 - y0); } }
            public static float Common(Rect a, Rect b)
            {
                return Math.Max(0f, Math.Min(a.x1, b.x1) - Math.Max(a.x0, b.x0)) * Math.Max(0f, Math.Min(a.y1, b.y1) - Math.Max(a.y0, b.y0));
            }
            public bool Inside(Rect o, float slack) { return x0 >= o.x0 - slack && y0 >= o.y0 - slack && x1 <= o.x1 + slack && y1 <= o.y1 + slack; }
        }

        /// <summary>눈에 보이는 글의 자리: 한글의 위끝에서 밑끝까지.</summary>
        static Rect Of(HudDraw d) { return new Rect { x0 = d.x, y0 = d.y - d.h * 0.76f, x1 = d.x + d.w, y1 = d.y + d.h * 0.10f }; }

        static bool Still(HudDraw d) { return Math.Abs(d.zoom - 1f) < 0.004f && Math.Abs(d.turn) < 0.01f; }

        public static List<string> Check(HudList g, float w, float h)
        {
            var bad = new List<string>();
            var screen = new Rect { x0 = 0f, y0 = 0f, x1 = w, y1 = h };
            for (int i = 0; i < g.draws.Count; i++)
            {
                HudDraw d = g.draws[i];
                if (float.IsNaN(d.x + d.y + d.w + d.h + d.top.a + d.zoom)) { bad.Add("숫자가 아닌 값: " + d.kind + " " + d.text); continue; }
                if (d.kind != HudKind.Text) continue;
                foreach (char c in d.text)
                    if (c != ' ' && !HudFonts.Has(d.font, c)) { bad.Add("글꼴 " + d.font + "에 없는 글자 '" + c + "': " + d.text); break; }
                if (d.top.a < 0.25f || !Still(d) || Hidden(g, i)) continue;
                if (d.h < 12.5f) bad.Add("글씨가 작다 (" + d.h + "): " + d.text);
                Rect r = Of(d);
                if (!r.Inside(screen, 1f)) bad.Add("화면 밖: " + d.text + " (" + r.x0.ToString("0") + "," + r.y0.ToString("0") + ")~(" + r.x1.ToString("0") + "," + r.y1.ToString("0") + ") / " + w.ToString("0") + "x" + h.ToString("0"));
                for (int k = i + 1; k < g.draws.Count; k++)
                {
                    HudDraw o = g.draws[k];
                    if (o.kind != HudKind.Text || o.top.a < 0.25f || !Still(o)) continue;
                    Rect q = Of(o);
                    float common = Rect.Common(r, q);
                    if (common > 0.12f * Math.Min(r.Area, q.Area) && !Between(g, i, k, r)) bad.Add("글이 겹친다: \"" + d.text + "\"와 \"" + o.text + "\"");
                }
            }
            for (int i = 0; i < g.hits.Count; i++)
            {
                HudHit a = g.hits[i];
                if (a.act == HudAct.Block || a.act == HudAct.None) continue;
                Rect r = Of(a);
                if (Covered(g, i, r)) continue;
                if (!r.Inside(screen, 1f)) bad.Add("화면 밖의 단추: " + a.act + " " + a.a + " " + a.id);
                if (a.act != HudAct.Grab && a.act != HudAct.Select && a.on && (a.w < 22f || a.h < 22f)) bad.Add("단추가 작다: " + a.act + " " + a.w + "x" + a.h);
                for (int k = i + 1; k < g.hits.Count; k++)
                {
                    HudHit b = g.hits[k];
                    if (b.act == HudAct.Block || b.act == HudAct.None) continue;
                    Rect q = Of(b);
                    if (Covered(g, k, q)) continue;
                    if (Rect.Common(r, q) > 2f) bad.Add("단추가 겹친다: " + a.act + " " + a.a + " " + a.id + " / " + b.act + " " + b.a + " " + b.id);
                }
            }
            return bad;
        }

        static Rect Of(HudHit h) { return new Rect { x0 = h.x, y0 = h.y, x1 = h.x + h.w, y1 = h.y + h.h }; }

        /// <summary>뒤에 그린 판이 통째로 가린 단추인가.</summary>
        static bool Covered(HudList g, int index, Rect r)
        {
            for (int k = index + 1; k < g.hits.Count; k++) if (g.hits[k].act == HudAct.Block && r.Inside(Of(g.hits[k]), 1f)) return true;
            return false;
        }

        static bool Opaque(HudDraw d) { return d.kind == HudKind.Box && d.soft <= 0f && Math.Min(d.top.a, d.bottom.a) > 0.72f; }
        static Rect Area(HudDraw d) { return new Rect { x0 = d.x, y0 = d.y, x1 = d.x + d.w, y1 = d.y + d.h }; }

        static bool Hidden(HudList g, int index)
        {
            Rect r = Of(g.draws[index]);
            for (int k = index + 1; k < g.draws.Count; k++) if (Opaque(g.draws[k]) && r.Inside(Area(g.draws[k]), 2f)) return true;
            return false;
        }

        /// <summary>두 글 사이에 그린 판이 앞의 글을 가렸는가 (겹쳐 보이지 않는다).</summary>
        static bool Between(HudList g, int first, int second, Rect r)
        {
            for (int k = first + 1; k < second; k++)
                if (Opaque(g.draws[k]) && Rect.Common(r, Area(g.draws[k])) > 0.6f * r.Area) return true;
            return false;
        }

        /// <summary>그 창 크기의 화면을 만들어 살핀다. ready로 마우스 자리나 고른 소품을 정한다. 움직임이 가라앉을 때까지 여러 번 만든다.</summary>
        public static List<string> Look(RunController rc, int[] size, Action<HudView, Hud> ready = null, float clock = 12f)
        {
            Hud hud;
            HudView v;
            return Look(rc, size, ready, clock, out hud, out v);
        }

        public static List<string> Look(RunController rc, int[] size, Action<HudView, Hud> ready, float clock, out Hud hud, out HudView v)
        {
            float k = HudLayout.Scale(size[0], size[1]), w = size[0] / k, h = size[1] / k;
            CameraPose pose = CameraPlan.At(rc);
            float fov = HudLayout.FovDeg(size[0], size[1]);
            v = new HudView { rc = rc, meta = new MetaProgress(), drag = new DragSession(rc), w = w, h = h, clock = clock, project = p => pose.Screen(p, fov, w, h), canReplay = true, landed = 1f };
            hud = new Hud();
            for (int i = 0; i < 30; i++)
            {
                if (ready != null) ready(v, hud);
                hud.Build(v, 0.05f);
                v.clock += 0.0f;
            }
            List<string> bad = Check(hud.g, w, h);
            for (int i = 0; i < bad.Count; i++) bad[i] = size[0] + "x" + size[1] + " " + rc.State + ": " + bad[i];
            return bad;
        }
    }
}
