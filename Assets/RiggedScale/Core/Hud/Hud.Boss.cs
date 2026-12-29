using System;

namespace RiggedScale.Core
{
    public sealed partial class Hud
    {
        string BossClause() => BossClause(rc.Terms, rc.Round, rc.boss);

        string BossClause(BossTerms t, RoundDef round, BossDef boss)
        {
            int baseG = round.requiredBars * round.payoutPerBarG;
            switch (t.Action.Kind)
            {
                case BossActionKind.RaiseStake:
                case BossActionKind.LowerStake:
                    return "판돈 " + (t.StakePercent > 100 ? "+" : "") + (t.StakePercent - 100) + "%   " +
                        Money(baseG) + " → " + Money(t.Target(round));
                case BossActionKind.ShortenCountdown: return "제한 시간   3.0초 → 2.7초";
                case BossActionKind.ExtendCountdown: return "제한 시간   3.0초 → 3.3초   ·   보상 -5%";
                case BossActionKind.SuspicionPressure: return "의심 증가량   ×" + F1(t.SuspicionPercent(boss.suspicionMulPercent) * 0.01f);
                case BossActionKind.Mercy: return "한 번의 자비   ·   의심 -10";
                default: return "";
            }
        }

        string WatchClause() => ItemText.TagName(rc.Terms.WatchedTag) + " 감시   ·   이번 막 사용 시 의심 +" + BossTerms.WatchCost;

        void BossOffer()
        {
            if (!rc.Terms.Changed) return;
            string clause = BossClause();
            bool hasWatch = rc.Terms.WatchedTag != ItemTag.None;
            string title = "보스의 조건";
            if (clause.Length == 0) { clause = WatchClause(); hasWatch = false; }
            string second = hasWatch ? WatchClause() : "";
            float size = v.touch ? 32f : 30f;
            float label = HudFonts.Width(HudFont.Sans, title, 24f) + 114f;
            // Keep the suspicion meter, transaction count and available money visible at 4:3.
            float left = PlateGapLeft, right = PlateGapRight;
            float em = Math.Max(HudFonts.Width(HudFont.Sans, clause, 1), HudFonts.Width(HudFont.Sans, second, 1));
            float width = label + em * size + 34f;
            bool stack = width > right - left;
            if (stack) width = right - left;
            float x = V3.Clamp((w - width) * .5f, left, right - width);
            float y = stack ? Edge : Edge + 4f, height = stack ? PlateH : hasWatch ? 110f : 74f;
            float cy = y + height * .5f;
            g.Box(x, y, width, height, Ink.Hex(0x311B13, .97f), Ink.Hex(0x140C0A, .97f), 12f, 2f, BrassDim);
            if (stack)
            {
                float middle = x + width * .5f;
                float heading = y + (hasWatch ? 18f : 24f);
                float stamp = middle - HudFonts.Width(HudFont.Sans, title, 21f) * .5f - 12f;
                g.Ring(stamp, heading, 13f, 14f, Ink.Hex(0x902D20));
                g.Ring(stamp, heading, 12f, 1.5f, Gold);
                g.Text("!", stamp, heading, 18f, Gold, HudAlign.Center, HudFont.Black);
                g.Text(title, middle + 11f, heading, 21f, Gold, HudAlign.Center);
                size = Math.Min(hasWatch ? 23f : size, (width - 28f) / em);
                g.Text(clause, middle, y + (hasWatch ? 47f : 63f), size, Ivory, HudAlign.Center);
                if (hasWatch) g.Text(second, middle, y + 74f, Math.Min(size, 20f), Gold, HudAlign.Center);
                return;
            }
            // A wax seal, drawn using the same primitives as the rest of the HUD.
            float seal = x + 41f;
            g.Ring(seal, cy, 22f, 23f, Ink.Hex(0x902D20));
            g.Ring(seal, cy, 18f, 2f, Gold);
            g.Text("!", seal, cy, 27f, Gold, HudAlign.Center, HudFont.Black);
            g.Text(title, x + 79f, cy, 24f, Gold);
            g.Box(x + label - 17f, y + 16f, 2f, height - 32f, BrassDim);
            g.Text(clause, x + label, cy - (hasWatch ? 20f : 0f), size, Ivory);
            if (hasWatch) g.Text(second, x + label, cy + 20f, size * .82f, Gold);
        }
    }
}
