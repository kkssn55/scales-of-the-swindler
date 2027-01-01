using System;

namespace RiggedScale.Core
{
    public sealed partial class Hud
    {
        void VoiceMenu()
        {
            g.Box(0, 0, w, h, Black.Fade(.85f));
            float cx = w * .5f, y = h * .5f - 311f;
            float x = cx - 394f;
            MenuPlaque(cx - 456f, y, 912f, 622f);
            GoldText("대사 음성", cx, y + 66f, 48f, HudAlign.Center, HudFont.Serif, 0f);
            MenuRule(x, y + 114f, 788f);
            var setting = v.voice;
            g.Text("목소리 크기", x, y + 163f, 28f, Ivory);
            string source = v.voiceReady ? "파일 음성" : "자막 전용";
#if RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL
            if (v.englishTakes > 0) source = v.englishTakes == 1 ? "영어 도입부 · 한국어 자막" : "영어 녹음 " + v.englishTakes + "개 · 한국어 자막";
            if (v.bossAvailable && setting.Online) source = "영어 음성 · 한국어 자막";
#endif
            g.Text(v.muted || v.volume <= 0f ? "전체 소리 꺼짐" : source,
                x + 788f, y + 163f, 23f, Gold, HudAlign.Right);
            for (int i = 0; i <= VoiceSettings.Steps; i++)
                Button(x + i * 160f, y + 199f, 148f, 74f, (25 * i) + "%",
                    setting.Level == i ? Look.Gold : Look.Plain, HudAct.VoiceLevel, a: i, size: 27f);
            Button(x, y + 300f, 382f, 83f, setting.Muted ? "목소리   끔" : "목소리   켬",
                setting.Muted ? Look.Plain : Look.Gold, HudAct.VoiceMute, size: 28f);
            bool connected = v.liveAvailable || v.bossAvailable;
            string feature = !connected ? "오프라인" : v.bossAvailable ? "보스 담판" : "실시간";
#if RIGGEDSCALE_COMON_REHEARSAL
            if (v.bossAvailable) feature = "담판 연습";
#endif
            Button(x + 406f, y + 300f, 382f, 83f, feature + (!connected ? "" : setting.Online ? "   켬" : "   끔"),
                setting.Online && connected ? Look.Gold : Look.Plain, HudAct.VoiceOnline,
                connected, connected ? "" : "이 빌드는 오프라인으로 동작합니다", size: 28f);
            g.Text("목소리를 꺼도 대사 자막은 표시됩니다.", cx, y + 425f, 24f, Ivory, HudAlign.Center);
            string detail = !connected ? "이 빌드는 오프라인으로 동작합니다." :
                v.bossAvailable ? "입력·거래 기록은 Gemini에, 영어 답은 Cartesia에 보냅니다." :
                "실시간을 끄면 전송 없이 파일 음성과 자막만 사용합니다.";
#if RIGGEDSCALE_COMON_REHEARSAL
            if (v.bossAvailable) detail = "기기 안에서 담판을 연습합니다. 외부 전송은 없습니다.";
#endif
            g.Text(detail, cx, y + 463f, 22f, Muted, HudAlign.Center);
            Button(cx - 185f, y + 505f, 370f, 76f, "메뉴로", Look.Gold, HudAct.VoicePanel, key: "Esc", size: 28f);
        }

        // Captions are presentation only. They never add a hit region or move gameplay controls.
        readonly string[] phrases = new string[5];
        string phraseSource;
        float phraseWidth, phraseSize;
        int phraseCount;
        void WrapDialogue(string text, float size, float width)
        {
            if (phraseSource == text && phraseWidth == width && phraseSize == size) return;
            phraseSource = text;
            phraseSize = size;
            phraseWidth = width;
            phraseCount = 0;
            int start = 0;
            while (start < text.Length && phraseCount < phrases.Length)
            {
                int end = start, gap = -1;
                float used = 0f;
                while (end < text.Length)
                {
                    float advance = HudFonts.Advance(HudFont.Sans, text[end]) * size / 1000f;
                    if (used + advance > width && end > start) break;
                    used += advance;
                    if (text[end] == ' ') gap = end;
                    end++;
                }
                if (end < text.Length && gap > start) end = gap;
                phrases[phraseCount++] = text.Substring(start, end - start);
                start = end;
                while (start < text.Length && text[start] == ' ') start++;
            }
        }

        void DialogueCaption()
        {
            VoiceLine line = v.spoken;
            string text = v.spokenText ?? line.Caption;
            if (string.IsNullOrEmpty(text)) return;
            bool shortCall = line.LimitMs > 0;
            bool shop = rc.ShopOpen && !rc.LootOpen;
            bool board = rc.State == DealState.Placement;
            bool duel = rc.State == DealState.Countdown;
            bool ledger = rc.State == DealState.ActSettlement;
            bool caught = rc.State == DealState.RunOver;
            bool fixedBand = ledger || caught;
            float size = shortCall ? 30f : v.touch ? 28f : 26f;
            float name = HudFonts.Width(HudFont.Sans, line.Name, 22f) + 36f;
            float max = Math.Min(w - 60f, shop ? Math.Max(575f, w * .49f) : board ? 910f : 1120f);
            // The grid has HUD hit boxes. The actual pan cells underneath the
            // pointer do not. Leave the whole first row visible when zoomed in.
            bool editing = board && v.panZoom;
            const float gridEdge = PlateGapLeft + 16f, rewindInset = 132f;
            if (editing) max = Math.Min(max, w - gridEdge - rewindInset);
            // Reserve up to 500 layout units for the instruction itself.
            // On narrow touch screens this keeps long hints within three rows.
            float pad = editing ? V3.Clamp((max - name - 500f) * .5f, 8f, 20f) : 20f;
            if (fixedBand)
            {
                // Reserve one row above the ledger or below the caught scorecard.
                // Don't let the animation make the rank look like free space.
                max = w - 36f;
                size = Math.Min(size, (max - name - 2f * pad - 3f) / HudFonts.Width(HudFont.Sans, text, 1f));
            }
            float width = Math.Min(max, HudFonts.Width(HudFont.Sans, text, size) + name + 2f * pad + 2f);
            if (width < name + 120f) width = name + 120f;
            // The verdict fades the boss plate in. Reserve both whole panels from frame
            // one, including their borders. Trim at most 8 per side, never the font.
            bool verdict = rc.State == DealState.CollapseJudge && rc.Rush == null;
            float gap = PlateGapRight - PlateGapLeft;
            if (verdict && width > gap && width - gap <= 16f)
            {
                pad -= (width - gap) * .5f;
                width = gap;
            }
            WrapDialogue(text, size, width - 2f * pad - name);
            if (phraseCount == 0) return;
            float dy = size * 1.23f;
            // In a 4:3 window the same tutorial wraps to a third row.
            // Trim leading before letting that panel reach the rear gold.
            bool threeRows = editing && phraseCount == 3;
            if (threeRows) dy = size + 2f;
            float height = Math.Max(54f, phraseCount * dy + (threeRows ? 12f : 18f));
            float middle = shop ? 18f + width * .5f :
                editing ? (w + gridEdge - rewindInset) * .5f :
                duel ? w * .185f : w * .5f;
            float top = ledger ? 8f : caught ? RunOverCaptionBottom - height :
                rc.State == DealState.DealIntro ? h - height - 18f :
                editing ? Edge + PlateH + 8f : board ? h - 199f - height : duel ? h - 209f - height :
                shop ? 129f : rc.State == DealState.CollapseJudge ? 22f : h - height - 21f;
            float cx = Math.Max(16f, Math.Min(w - width - 16f, middle - width * .5f));
            if (verdict)
            {
                if (width <= gap) cx = V3.Clamp(cx, PlateGapLeft, PlateGapRight - width);
                else top = Edge + PlateH + 12f;
            }
            float x = cx, y = top;
            float best = float.MaxValue;
            // Prefer the same anchor on consecutive frames. Try free bands before any occupied one.
            for (int side = 0; !fixedBand && side < 3 && best > 0f; side++)
            {
                float testX = side == 0 ? cx : side == 1 ? 18f : w - 18f - width;
                for (int i = -1; i <= 12; i++)
                {
                    float testY = i < 0 ? top : 14f + (h - height - 28f) * i / 12f;
                    if (testY < 8f || testY + height > h - 8f) continue;
                    if (verdict && testY < Edge + PlateH + 12f &&
                        (testX < PlateGapLeft || testX + width > PlateGapRight + .01f)) continue;
                    float cost = Math.Abs(testX - cx) * .7f + Math.Abs(testY - top);
                    if (cost >= best) continue;
                    foreach (var hit in g.hits)
                    {
                        if (hit.act == HudAct.Block || hit.act == HudAct.None) continue;
                        if (Overlap(testX, testY, width, height, hit.x, hit.y, hit.w, hit.h)) cost += 100000f;
                    }
                    if (cost >= best) continue;
                    foreach (var d in g.draws)
                        if (d.kind == HudKind.Text && Overlap(testX, testY, width, height, d.x, d.y - d.h, d.w, d.h * 1.3f))
                            cost += 2500f;
                    if (cost >= best) continue;
                    best = cost;
                    x = testX;
                    y = testY;
                    if (cost == 0) break;
                }
            }
            g.Box(x, y, width, height, Ink.Hex(0x120E10, .94f), Ink.Hex(0x160E11, .96f), 10f, 1.5f, BrassDim);
            float center = y + height * .5f;
            g.Text(line.Name, x + pad, center, 22f, shortCall ? GoldTop : Gold);
            g.Box(x + pad + name - 17f, y + 13f, 2f, height - 26f, BrassDim);
            float row = center - (phraseCount - 1) * dy * .5f;
            for (int i = 0; i < phraseCount; i++) g.Text(phrases[i], x + name + pad, row + dy * i, size, Ivory);
        }

        static bool Overlap(float x, float y, float width, float height, float l, float t, float sw, float sh)
        {
            return x < l + sw && x + width > l && y < t + sh && y + height > t;
        }
    }
}
