using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 정비 화면: 전리품 한 장을 고르고, 채우고 고치고, 다음 거래로 간다. 왼쪽은 고른 소품과 소식, 오른쪽은 진열, 아래는 가방.
    /// 급한 일은 한 번 누르면 끝난다 (가방 바로 위의 줄).
    /// </summary>
    public sealed partial class Hud
    {
        const int KeyShopOpen = 100, KeyLootOpen = 101, KeyLootCard = 110, KeyShopCard = 30000, KeyFenceCard = 30100;
        const float QuickH = 42f, ShopMenuInset = 458f;
        float ShopGap { get { return w - Edge * 2f - PlateW - ShopMenuInset; } }
        float ShopCenter { get { return Edge + PlateW + ShopGap * .5f; } }

        static readonly Ink Smuggled = Ink.Hex(0xB277F0), Warn = Ink.Hex(0xFFB3A0);

        // 마우스 밑의 물건: 설명은 다 그린 뒤 맨 위에 띄운다
        ItemDef wareTip;
        float wareX, wareY, wareH;
        string wareState = "";
        float shopSeen, lootAge;

        float QuickY { get { return ShelfY - QuickH - 12f; } }

        void Shop()
        {
            bool loot = rc.LootOpen;
            if (rc.StateTime < shopSeen) since[KeyShopOpen] = since[KeyLootOpen] = 0f;       // 새 정비다: 처음부터 펼친다
            shopSeen = rc.StateTime;
            lootAge = Age(KeyLootOpen, loot);
            float open = Age(KeyShopOpen, !loot), come = V3.Step(0f, 0.25f, loot ? rc.StateTime : 1f);
            wareTip = null;
            BossPlate(Edge, Edge);
            MoneyPlate(w - Edge, Edge, rc.bag.cashG);
            if (!loot) Button(w - Edge - ShopMenuInset, Edge, 116f, 66f, "메뉴", Look.Plain, HudAct.Pause, size: 24f);
            if (loot) g.Box(0f, 0f, w, h, Black.Fade(0.50f * come), Black.Fade(0.72f * come), 0f, 0f, default(Ink));
            else
            {
                float was = g.Alpha(V3.Step(0f, 0.22f, open));
                float bottom = News(Edge, Edge + PlateH + 14f);
                Wares(open);
                Chosen(bottom);
                NextContract();
                g.Alpha(was);
            }

            const float askW = 176f, nextW = 224f;
            float left = Edge + askW + 12f, right = w - Edge - nextW - 12f;
            NextAsk(Edge, ShelfY, askW);
            NextBlock(w - Edge - nextW, ShelfY, nextW, loot);
            const float gap = 7f, pad = 12f;
            int slots = ShelfSlots;
            float size = Math.Min(106f, (right - left - pad * 2f - gap * (slots - 1)) / slots);
            float total = size * slots + gap * (slots - 1) + pad * 2f, sx = V3.Clamp(w * 0.5f - total * 0.5f, left, right - total);
            Panel(sx, ShelfY, total, ShelfH);
            BagGrid(sx + pad, ShelfY + (ShelfH - size) * 0.5f, size, gap, slots, BagUse.Shop);
            ShelfMarks(sx + pad, ShelfY + (ShelfH - size) * 0.5f, size, gap, slots);
            Quick(left, right, loot);
            if (loot) LootCards();
            else
            {
                Extras(Edge, QuickY, askW, w - Edge - nextW, nextW);
                Fresh(open);
            }
            if (wareTip != null) TipBox(wareX, WareTipBottom(), wareTip.displayName, wareTip.massCountsOnScale ? F2(wareTip.massKg) + "kg" : "", ItemText.Line(wareTip), ItemText.Tip(wareTip), wareState, ItemText.Rampage(wareTip));
            else if (tipUid != v.selected) ItemTip();
        }

        /// <summary>설명 상자를 물건 위에 놓는다. 위쪽 줄에서는 돈을 가리지 않게 물건 밑에 놓는다.</summary>
        float WareTipBottom()
        {
            float th = 124f + (wareTip.hasRampage ? 27f : 0f);
            return wareY - 14f - th > Edge + PlateH + 4f ? wareY : wareY + wareH + th + 24f;
        }

        /// <summary>방금 한 일이 가방 위에 튀어나온다. 고른 전리품은 화면 가운데서 빛이 되어 흩어진다.</summary>
        void Fresh(float open)
        {
            float t = v.clock - v.maintAt;
            if (t < 0f || t > 0.9f || v.ShowingNote) return;
            string word = null;
            switch (rc.LastMaintAction)
            {
                case MaintAction.Loot: word = "챙겼다!"; break;
                case MaintAction.Buy: word = rc.bag.items.Count > 0 ? "*" + rc.bag.items[rc.bag.items.Count - 1].data.displayName + "* 샀다" : null; break;
                case MaintAction.Combine: word = "감쪽같이 *심었다*"; break;
                case MaintAction.Repair: word = "새것처럼 *고쳤다*"; break;
                case MaintAction.Compress: word = "꾹 눌러 *뭉쳤다*"; break;
                case MaintAction.Stash: word = "빼돌린 돈 *" + Money(rc.StashG) + "*"; break;
                case MaintAction.Unseal: word = "봉인을 *뜯었다*"; break;
                case MaintAction.Intel: word = "귀띔을 *들었다*"; break;
            }
            if (word == null) return;
            // 가운데에 뜨되 상점 칸은 덮지 않는다. 튀어나오는 순간이 가장 크다
            bool taken = rc.LastMaintAction == MaintAction.Loot;
            float half = HudFonts.Width(taken ? HudFont.Black : HudFont.Sans, word.Replace("*", ""), taken ? 76f : 30f) * 0.5f * RewardShow.PopPeak + 16f;
            float cx = Math.Min(w * 0.5f, WaresX - half), cy = QuickY - 34f, was = g.Alpha(1f - V3.Step(0.65f, 0.9f, t));
            // 선택한 소품의 손보기 안내가 남아 있으면 구매·해제 결과도 위쪽의 빈 자리를 쓴다.
            float size = 30f;
            if (!taken && v.selected != 0)
            {
                cx = ShopCenter;
                cy = Edge + PlateH * 0.5f;
                size *= Math.Min(1f, ShopGap / (2f * half));
            }
            if (taken)
            {
                float k = V3.Step(0f, 0.55f, open);
                cy = h * 0.46f;
                g.Glow(cx, cy, 260f + 260f * k, 180f + 160f * k, Gold.Fade(0.6f * (1f - k)));
                g.Ring(cx, cy, 90f + 380f * k, 6f * (1f - k) + 0.5f, Gold.Fade(0.9f * (1f - k)));
                g.Bend(RewardShow.Pop(t + 0.02f), 0f, cx, cy);
                GoldText(word, cx, cy, 76f, HudAlign.Center);
            }
            else
            {
                if (!v.reduceMotion) g.Bend(RewardShow.Pop(t + 0.02f), 0f, cx, cy);
                Caption(word, cx, cy - (v.reduceMotion ? 0f : 12f * V3.Step(0.2f, 0.9f, t)), size);
            }
            g.Straight();
            g.Alpha(was);
        }

        // ───── 전리품 ─────

        static Ink TierInk(int tier) { return tier >= 2 ? Gold : tier == 1 ? Rare : Ink.Hex(0xD0A562); }

        /// <summary>석 장이 하나씩 날아와 놓인다. 하나를 고르면 나머지는 사라진다.</summary>
        void LootCards()
        {
#if RIGGEDSCALE_COMON
            // The verdict can advance while the player reaches for the
            // invitation. Keep that same turn available above the rewards.
            if (v.canTalk)
                Button(w * .5f - 128f, Edge, 256f, 82f, v.touch ? "담판하기" : "담판하기   T",
                    Look.Plain, HudAct.Parley, size: 24f);
#endif
            const float cw = 250f, ch = 336f, gap = 28f;
            float t = lootAge, top = h * 0.485f - ch * 0.5f, x0 = w * 0.5f - (rc.lootOffer.Count * (cw + gap) - gap) * 0.5f;
            float was = g.Alpha(V3.Step(0f, 0.2f, t));
            Caption("*하나*를 가져간다", w * 0.5f, top - 78f, 42f);
            string luck = LuckLine();
            if (luck.Length > 0) g.Text(luck, w * 0.5f, top - 36f, 18f, Ink.Hex(0xE3CFA8), Ink.Hex(0xE3CFA8), HudAlign.Center, HudFont.Sans, 2.5f, Black.Fade(0.9f), 0f);
            g.Alpha(was);
            // 빛을 먼저 다 깐다: 옆 카드의 빛이 카드 위로 번지지 않는다
            for (int i = 0; i < rc.lootOffer.Count; i++) LootLight(rc.lootOffer[i].tier, x0 + i * (cw + gap) + cw * 0.5f, top + ch * 0.5f, cw, ch, t - 0.12f - 0.12f * i);
            for (int i = 0; i < rc.lootOffer.Count; i++) LootCard(i, x0 + i * (cw + gap), top, cw, ch, t - 0.12f - 0.12f * i);
        }

        /// <summary>이 운이 어디서 왔는가: 등급, 재주, 기세.</summary>
        string LuckLine()
        {
            DealResult r = rc.Result;
            if (r == null || r.grade == DealGrade.None) return "";
            int jackpot, rare, feats = Rewards.Count(r.feats);
            Rewards.LootOdds(r.lootScore, out jackpot, out rare);
            string s = RewardText.Grade(r.grade).TrimEnd('!');
            if (feats > 0) s += " · 재주 " + feats + "개";
            if (r.streak >= 2) s += " · 기세 ×" + r.streak;
            return s + "  →  장마다 대박 " + jackpot + "%, 희귀 " + rare + "%";
        }

        /// <summary>카드 뒤의 빛: 놓이는 순간 번쩍이고, 대박 뒤에서는 빛살이 천천히 돈다.</summary>
        void LootLight(int level, float cx, float cy, float cw, float ch, float t)
        {
            if (t <= 0f) return;
            Ink tier = TierInk(level);
            float k = V3.Step(0f, 0.26f, t), flash = t > 0.2f ? 1f - V3.Step(0.2f, 0.55f, t) : 0f;
            if (level >= 2)
            {
                for (int s = 0; s < 6; s++)
                {
                    g.Bend(1f, v.clock * 14f + s * 30f, cx, cy);
                    g.Glow(cx, cy, 390f, 62f, Gold.Fade(0.66f * k));
                }
                g.Straight();
                g.Glow(cx, cy, cw * 1.05f, ch * 0.88f, Gold.Fade((0.42f + 0.12f * V3.Sin(v.clock * 3f)) * k));
            }
            else if (level == 1) g.Glow(cx, cy, cw * 0.95f, ch * 0.80f, tier.Fade(0.36f * k));
            if (flash > 0f) g.Glow(cx, cy, cw * 1.1f, ch * 0.9f, tier.Fade(0.6f * flash));
        }

        void LootCard(int i, float x, float y, float cw, float ch, float t)
        {
            if (t <= 0f) return;
            LootOption o = rc.lootOffer[i];
            ItemDef def = o.kind == LootKind.Item ? rc.FindDef(o.itemId) : null;
            string why;
            bool can = rc.CanPickLoot(i, out why);
            var hit = new HudHit { x = x, y = y, w = cw, h = ch, act = HudAct.Loot, a = i, on = can && t > 0.2f, why = why ?? "" };
            g.Hit(hit);
            bool over = hot.Same(hit) && can;
            float lift = Slide(KeyLootCard + i, over ? 1f : 0f, 18f), k = V3.Step(0f, 0.26f, t), cx = x + cw * 0.5f;
            y += 260f * (1f - k) * (1f - k) - 12f * lift;
            float cy = y + ch * 0.5f, zoom = V3.Mix(0.72f, 1f, k) * (t < 0.36f ? 1f + 0.05f * V3.Sin(V3.Clamp01((t - 0.2f) / 0.16f) * 3.1416f) : 1f), turn = (1f - k) * (i == 0 ? -16f : i == 1 ? 9f : 16f);
            Ink tier = TierInk(o.tier);

            if (lift > 0.02f) g.Glow(cx, cy, cw * 0.72f, ch * 0.66f, tier.Fade(0.35f * lift));
            g.Bend(zoom, turn, cx, cy);
            float was = g.Alpha(k);
            g.Shadow(x - 2f, y + 8f, cw + 4f, ch + 4f, Black.Fade(0.65f), 18f, 22f);
            g.Box(x, y, cw, ch, Ink.Hex(o.tier >= 2 ? 0x57381A : o.tier == 1 ? 0x3B2745 : 0x3E2A22), Ink.Hex(0x150D0F), 16f, over ? 3.5f : 2.4f, over ? tier.Light(1.2f) : tier.Fade(can ? 0.95f : 0.4f));
            g.Box(x + 7f, y + 7f, cw - 14f, ch - 14f, tier.Fade(0.05f), tier.Fade(0.02f), 11f, 1f, tier.Fade(0.30f));

            // 등급 리본
            string name = RewardText.Tier(o.tier);
            float rw = 92f;
            g.Box(cx - rw * 0.5f, y - 13f, rw, 28f, tier, tier.Light(0.62f), 8f, 1.4f, tier.Light(1.3f));
            g.Text(name, cx, y + 1f, 18f, Ink.Hex(0x1E1008), HudAlign.Center);

            // 그림
            float py = y + 98f, dim = can ? 1f : 0.45f;
            g.Glow(cx, py, 96f, 74f, tier.Fade(0.30f));
            LootPicture(o, def, cx, py, dim);

            // 이름과 하는 일
            string title = RewardText.LootTitle(o, def != null ? def.displayName : "");
            Ink said = o.tier >= 2 ? GoldTop : Ivory;
            g.Text(title, cx, y + 196f, Fit(title, cw - 28f, 29f), said, o.tier >= 2 ? Gold : Ivory, HudAlign.Center, HudFont.Sans, 0f, Black, 2f);
            g.Text(RewardText.LootNote(o), cx, y + 224f, 16f, o.contraband ? Smuggled.Light(1.25f) : Muted, HudAlign.Center);
            if (def != null)
            {
                // 두 줄이 되면 비슷한 길이로 나눈다
                string line = ItemText.Line(def);
                float lw = HudFonts.Width(HudFont.Sans, line, 15f), room = cw - 30f;
                Lines(line, cx, y + 251f, lw > room ? Math.Min(room, lw * 0.64f) : room, 15f, Ivory, HudAlign.Center, 1.4f);
            }
            if (!can) g.Text(why, cx, y + ch - 24f, Fit(why, cw - 24f, 17f), Red, HudAlign.Center);
            else if (v.touch) g.Text("선택", cx, y + ch - 24f, 20f, Gold, HudAlign.Center);
            else KeyCap((i + 1).ToString(), cx - 15f, y + ch - 35f, 30f, over ? GoldTop : Muted);
            g.Alpha(was);
            g.Straight();
        }

        /// <summary>전리품의 그림: 소품과 현금은 모델 그림, 나머지는 도형으로 그린다.</summary>
        void LootPicture(LootOption o, ItemDef def, float cx, float cy, float dim)
        {
            switch (o.kind)
            {
                case LootKind.Coins: g.Icon("cash", cx - 76f, cy - 76f, 152f, new Ink(1f, 1f, 1f, dim)); break;
                case LootKind.Item: g.Icon(IconOf(def), cx - 76f, cy - 76f, 152f, new Ink(1f, 1f, 1f, dim)); break;
                case LootKind.Ease:
                    // 감은 눈: 보스가 눈감아 준다
                    g.Ring(cx, cy - 30f, 62f, 9f, GoldBottom, 118f, 124f);
                    for (int i = 0; i < 5; i++)
                    {
                        double a = (128f + 26f * i) * Math.PI / 180.0;
                        float lx = cx + 72f * (float)Math.Sin(a), ly = cy - 30f - 72f * (float)Math.Cos(a);
                        g.Ring(lx, ly, 6.5f, 6.5f, i == 2 ? GoldTop : Gold);
                    }
                    break;
                case LootKind.Mend:
                    // 다시 차오른 내구도 눈금
                    for (int i = 0; i < 3; i++)
                    {
                        float bx = cx - 63f + i * 44f;
                        bool added = i >= 3 - o.amount;
                        if (added) g.Glow(bx + 19f, cy, 40f, 56f, Green.Fade(0.35f));
                        g.Box(bx, cy - 32f, 38f, 64f, added ? Ink.Hex(0xC4F7CF) : Ink.Hex(0xFFD465), added ? Ink.Hex(0x4FAE66) : Ink.Hex(0xC97F1E), 8f, 1.5f, added ? Ink.Hex(0xE4FFE9) : Ink.Hex(0xFFF0B8));
                        if (!added) continue;
                        g.Box(bx + 9f, cy - 3f, 20f, 6f, Ink.Hex(0x14351C), 2f);
                        g.Box(bx + 16f, cy - 10f, 6f, 20f, Ink.Hex(0x14351C), 2f);
                    }
                    break;
                default:
                    // 거꾸로 도는 시계
                    g.Ring(cx, cy, 62f, 62f, Black.Fade(0.45f));
                    g.Ring(cx, cy, 62f, 8f, Ice, 20f, 320f);
                    g.Text("◀◀", cx - 3f, cy, 46f, Ink.Hex(0xE2F3FF), Ice, HudAlign.Center, HudFont.Sans, 0f, Black, 2f);
                    break;
            }
        }

        // ───── 아래: 다음 거래 ─────

        // Show accepted conditions before the player spends any gold. At the
        // final boss a repeat can cost more than the watch, so call it out too.
        // Shop messages have priority. We never wait for the network.
        void NextContract()
        {
            var next = rc.NextTerms;
            if (!rc.HasNextDeal || v.ShowingNote || (v.selected != 0 && v.clock - v.maintAt < .9f)) return;
            bool warnRepeat = !rc.IsLastRoundOfAct && rc.memory.lastRoundTags != ItemTag.None &&
                rc.boss.lv1SuspicionAdd > UsualRepeat;
            float reserve = 0;
            string heading = "다음 거래 조건";
#if RIGGEDSCALE_COMON
            // A persistent target in the shop lets touch players take the turn
            // even if they missed the short verdict animation.
            if (v.canTalk)
            {
                bool busy = next.Changed || warnRepeat;
                float slot = busy ? Math.Min(164f, ShopGap * .36f) : 256f;
                float bx = busy ? Edge + PlateW + 12f : ShopCenter - slot * .5f;
                string act = v.touch || slot < 138f ? "담판하기" : "담판하기   T";
                Button(bx, Edge, slot, 82f, act, Look.Plain, HudAct.Parley, size: slot < 138f ? 20f : 24f);
                if (!busy) return;
                reserve = slot + 10;
            }
            if (v.promisedTag != ItemTag.None)
                heading = "내 약속   ·   " + BossPledge.Name(v.promisedTag) + " 없이 거래";
            if (!next.Changed && !warnRepeat && v.promisedTag == ItemTag.None) return;
#else
            if (!next.Changed && !warnRepeat) return;
#endif
            string clause = BossClause(next, rc.NextRound, rc.NextBoss);
            string second = next.WatchedTag == ItemTag.None ? "" :
                ItemText.TagName(next.WatchedTag) + " 사용 시 의심 +" + BossTerms.WatchCost;
            if (clause.Length == 0) { clause = second; second = ""; }
            if (warnRepeat && second.Length == 0)
            {
                int cost = next.SuspicionAdded(rc.RepeatAddNow(rc.boss), rc.boss.suspicionMulPercent, ItemTag.None);
                string tags = BossMemory.CountTags(rc.memory.lastRoundTags) > 2 ? "직전 수법" : ItemText.Tags(rc.memory.lastRoundTags);
                string repeat = tags + " 반복 시 의심 +" + cost;
                if (clause.Length == 0) clause = repeat;
                else second = repeat;
            }
#if RIGGEDSCALE_COMON
            if (clause.Length == 0 && v.promisedTag != ItemTag.None)
            {
                clause = "다음 판정 때 보스가 확인합니다";
            }
#endif
            if (clause.Length == 0) return;
            bool both = second.Length > 0;
            float width = Math.Min(ShopGap - reserve - 24f, 510f);
            float cx = ShopCenter + reserve*.5f, y = Edge;
            Panel(cx - width * .5f, y, width, PlateH);
            g.Text(heading, cx, y + (both ? 17f : 24f), Fit(heading, width-20f, 18f), Gold, HudAlign.Center);
            g.Text(clause, cx, y + (both ? 45f : 60f), Fit(clause, width - 20f, both ? 21f : 25f), Ivory, HudAlign.Center);
            if (both) g.Text(second, cx, y + 73f, Fit(second, width - 20f, 21f), Warn, HudAlign.Center);
        }

        static bool UnderWatch(ItemTag tags, BossTerms terms) => (tags & terms.WatchedTag) != ItemTag.None;

        void WatchBadge(float x, float y)
        {
            g.Box(x, y, 42f, 21f, Ink.Hex(0x652D15), Ink.Hex(0x32130A), 5f, 1.2f, Warn);
            g.Text("감시", x + 21f, y + 10.5f, 15f, Ivory, HudAlign.Center);
        }

        /// <summary>왼쪽 아래: 다음 거래가 바라는 금괴. 막이 바뀌면 누구를 만나는지도 적는다.</summary>
        void NextAsk(float x, float y, float aw)
        {
            Panel(x, y, aw, ShelfH);
            float cx = x + aw * 0.5f;
            BossDef next = rc.NextBoss;
            if (next == null)
            {
                g.Text("마지막 거래였다", cx, y + ShelfH * 0.5f, 17f, Muted, HudAlign.Center);
                return;
            }
            RoundDef round = rc.NextRound;
            int need = round.requiredBars, bars, hollows;
            HudCommands.CountBars(rc, out bars, out hollows);
            bool ok = bars >= need;
            if (next != rc.boss) g.Text("다음은 " + next.displayName, cx, y + 20f, Fit("다음은 " + next.displayName, aw - 20f, 15.5f), Gold, HudAlign.Center);
            else g.Text("다음 요구 금괴", cx, y + 20f, 15f, Muted, HudAlign.Center);
            string count = bars + " / " + need;
            if (ok) GoldText(count, cx, y + 54f, 40f, HudAlign.Center);
            else g.Text(count, cx, y + 54f, 40f, Warn, Red, HudAlign.Center, HudFont.Black, 0f, Black, 0f);
            int per = need > 4 ? (need + 1) / 2 : need;
            float bw = Math.Min(34f, (aw - 24f - (per - 1) * 5f) / per), bh = need > 4 ? 10f : 15f, x0 = cx - (per * bw + (per - 1) * 5f) * 0.5f, y0 = y + (need > 4 ? 80f : 84f);
            for (int i = 0; i < need; i++)
            {
                bool on = i < bars;
                g.Box(x0 + (i % per) * (bw + 5f), y0 + (i / per) * (bh + 4f), bw, bh, on ? Ink.Hex(0xFFDC7A) : Black.Fade(0.5f), on ? Ink.Hex(0xC98420) : Black.Fade(0.35f), 3f, 1.2f, on ? Ink.Hex(0xFFF0B0) : Red.Fade(0.7f));
            }
            g.Text("받을 돈 " + Money(rc.NextPromisedGold), cx, y + ShelfH - 14f, 15f, Gold, HudAlign.Center);
        }

        /// <summary>오른쪽 아래: 다음 거래로. 고리는 남은 정비 시간이다. 그냥 가면 잃는 것을 붉게 적는다.</summary>
        void NextBlock(float x, float y, float bw, bool loot)
        {
            float left = rc.MaintenanceTimeLeft, total = Math.Max(1f, rc.rules.maintenanceSec);
            bool waiting = rc.WaitingForStock, late = !waiting && left <= 10f;
            int lack = rc.MissingNextBars;
            bool over = rc.bag.Overflowing(rc.rules), ready = lack == 0 && !over;
            if (loot)
            {
                Panel(x, y, bw, 88f);
                g.Text("전리품부터 고른다", x + bw * 0.5f, y + 44f, 20f, Gold, HudAlign.Center);
            }
            else
            {
                float beat = 0.5f + 0.5f * V3.Sin(v.clock * 3.5f);
                if (ready) g.Glow(x + bw * 0.5f, y + 44f, bw * 0.68f, 80f, Gold.Fade(0.14f + 0.12f * beat));
                if (lack > 0)
                    Button(x, y, bw, 88f, "금괴 " + lack + "개 부족", Look.Plain, HudAct.NextDeal, false, HudCommands.StockHint(rc), size: 27f);
                else Button(x, y, bw, 88f, "다음 거래", ready ? Look.Gold : Look.Plain, HudAct.NextDeal, key: "Space", size: 30f);
            }
            float cx = x + 20f, cy = y + 112f;
            Ink c = late ? Ink.Mix(Red, Warn, 0.5f + 0.5f * V3.Sin(v.clock * 10f)) : Gold;
            g.Ring(cx, cy, 20f, 20f, Black.Fade(0.72f));
            g.Ring(cx, cy, 20f, 4f, c, 0f, 360f * V3.Clamp01(left / total));
            g.Text(waiting ? "대기" : ((int)Math.Ceiling(left)).ToString(), cx, cy, waiting ? 14f : 17f, late ? Red : Ivory, HudAlign.Center);
            float tx = x + 48f;
            if (ready)
            {
                g.Text(waiting ? "눌러서 다음 거래로" : late ? "곧 다음 거래가 시작된다" : "초 뒤에는 알아서 간다", tx, cy, 15f, late ? Red : Muted, late ? Red : Muted, HudAlign.Left, HudFont.Sans, 2f, Black.Fade(0.8f), 0f);
                return;
            }
            string first = lack > 0 ? (loot ? "금괴 " + lack + "개 부족" : HudCommands.StockHelp(rc)) : null, second = null;
            if (over)
            {
                int lost = ShopOverflowCash();
                second = lost > 0 ? "넘친 " + Money(lost) + "는 버린다" : "가방이 넘쳤다";
            }
            if (first != null && second != null)
            {
                g.Text(first, tx, cy - 10f, 15.5f, Red, Red, HudAlign.Left, HudFont.Sans, 2f, Black.Fade(0.8f), 0f);
                g.Text(second, tx, cy + 11f, 15.5f, Red, Red, HudAlign.Left, HudFont.Sans, 2f, Black.Fade(0.8f), 0f);
            }
            else g.Text(first ?? second, tx, cy, 17f, Red, Red, HudAlign.Left, HudFont.Sans, 2.2f, Black.Fade(0.8f), 0f);
        }

        /// <summary>지금 가면 버려질 현금 (Bag.DiscardOverflowCash와 같은 셈).</summary>
        int ShopOverflowCash()
        {
            int bySlots = (rc.rules.bagSlots - rc.bag.ItemSlots) * rc.rules.cashPerSlotG;
            int byWeight = (int)Math.Floor((rc.rules.bagMaxKg - rc.bag.ItemWeightKg) * rc.rules.cashPerSlotG + 1e-3f);
            return Math.Max(0, rc.bag.cashG - Math.Max(0, Math.Min(bySlots, byWeight)));
        }

        /// <summary>가방 칸에 붙는 표시: 다음 수색이 열 줄(붉은 끈)과 방금 산 것의 빛.</summary>
        void ShelfMarks(float x, float y, float size, float gap, int slots)
        {
            int mask = rc.InspectorKnownMask;
            if (rc.SearchNoticeLine != RunController.NoLine) mask |= 1 << rc.SearchNoticeLine;
            if (mask != 0)
                for (int s = 0; s < Math.Min(9, slots); s++)
                    if (RunController.SlotInMask(mask, s)) g.Box(x + s * (size + gap) + 6f, y - 8f, size - 12f, 4f, Red.Fade(0.9f), 2f);
            float t = v.clock - v.maintAt;
            if (t < 0f || t > 0.6f || rc.bag.items.Count == 0 || rc.LastMaintAction != MaintAction.Buy) return;
            ItemInstance it = rc.bag.items[rc.bag.items.Count - 1];
            int slot = rc.BagSlotOf(it.uid);
            if (slot < 0) return;
            g.Glow(x + slot * (size + gap) + size * 0.5f, y + size * 0.5f, size * 0.95f, size * 0.95f, Gold.Fade(0.75f * (1f - t / 0.6f)));
        }

        // ───── 가방 위: 한 번에 하는 일 ─────

        readonly string[] quickText = new string[7];
        readonly HudAct[] quickAct = new HudAct[7];
        readonly string[] quickId = new string[7], quickWhy = new string[7];
        readonly bool[] quickOn = new bool[7];
        int quicks;

        void AddQuick(string text, HudAct act, string id, bool on, string why)
        {
            quickText[quicks] = text;
            quickAct[quicks] = act;
            quickId[quicks] = id;
            quickOn[quicks] = on;
            quickWhy[quicks] = why ?? "";
            quicks++;
        }

        /// <summary>지금 뜻이 있는 것만 나온다. 전리품을 고르는 동안에는 빈칸을 만드는 일(납 심기)만 남는다.</summary>
        void Quick(float left, float right, bool loot)
        {
            quicks = 0;
            string why;
            int fill = HudCommands.CanFill(rc, PrototypeContent.Lead);
            if (!loot)
            {
                AddRestock("금괴 채우기 ×", PrototypeContent.FakeGold);
                AddRestock("납 채우기 ×", PrototypeContent.Lead);
            }
            if (fill > 0) AddQuick("납 심기 ×" + fill, HudAct.FillAll, PrototypeContent.Lead, true, "");
            if (!loot)
            {
                int cost;
                if (HudCommands.RepairCost(rc, out cost) > 0) AddQuick("모두 수리 " + Money(cost), HudAct.RepairAll, null, rc.FundsG + rc.TabLeftG > 0, "현금 부족");
                if (rc.CompressOffered)
                {
                    bool can = rc.CanCompress(out why);
                    AddQuick("금 압축 " + Money(Bag.CompressedGoldDef.cashValueG), HudAct.Compress, null, can, why);
                }
                // Pay can unwrap gold. A cash-only check hides a legal action and
                // makes some full bags impossible to clear in the last two acts.
                if (rc.StockActNumber >= rc.rules.stashFromAct && rc.FundsG >= rc.rules.stashUnitG)
                {
                    bool can = rc.CanStash(out why);
                    bool unwrap = rc.bag.cashG < rc.rules.stashUnitG;
                    string label = unwrap ? "금괴 풀어 " + Money(rc.rules.stashUnitG) + " 빼돌리기" : "빼돌리기 " + Money(rc.rules.stashUnitG);
                    AddQuick(label, HudAct.Stash, unwrap ? "unstow" : null, can, why);
                }
                if (rc.SealToBreak != ItemTag.None)
                {
                    bool can = rc.CanUnseal(out why);
                    AddQuick("봉인 뜯기 " + Money(rc.rules.unsealPriceG), HudAct.Unseal, null, can, why);
                }
            }
            float y = QuickY;
            if (quicks == 0)
            {
                if (!loot && v.selected == 0) g.Text("소품을 누르면 고치고, 파내고, 심는다", (left + right) * 0.5f, y + QuickH * 0.5f, 17f, Muted, Muted, HudAlign.Center, HudFont.Sans, 2.5f, Black.Fade(0.85f), 0f);
                return;
            }
            float gap = 9f, size = 18f, pad = 34f, room = right - left, total = 0f;
            for (int pass = 0; pass < 5; pass++)
            {
                if (pass > 0) { size -= 1f; pad -= 4f; }        // 단추가 많으면 글자와 여백을 같이 줄인다
                total = -gap;
                for (int i = 0; i < quicks; i++) total += HudFonts.Width(HudFont.Sans, quickText[i], size) + pad + gap;
                if (total <= room) break;
            }
            // 그래도 넘치면(4:3 창에서 일곱 개가 다 나올 때) 폭을 같은 비율로 눌러 담는다. 넘친 채로 두면 옆 단추 위에 겹친다
            float squeeze = Math.Min(1f, room / total);
            total *= squeeze;
            gap *= squeeze;
            float x = (left + right) * 0.5f - total * 0.5f;
            for (int i = 0; i < quicks; i++)
            {
                float bw = (HudFonts.Width(HudFont.Sans, quickText[i], size) + pad) * squeeze;
                bool needed = quickOn[i] && (quickAct[i] == HudAct.FillAll || quickId[i] == PrototypeContent.FakeGold);
                if (needed) g.Glow(x + bw * 0.5f, y + QuickH * 0.5f, bw * 0.62f, 34f, Gold.Fade(0.16f + 0.10f * V3.Sin(v.clock * 4f)));
                if (quickAct[i] == HudAct.Stash && quickId[i] == "unstow" && quickOn[i])
                {
                    // Unwrapping changes the available weights. Show the cost before committing.
                    TwoStep(x, y, bw, QuickH, quickText[i], Money(rc.rules.stashUnitG) + " 빼돌릴까?", HudAct.Stash, 0, "unstow", size);
                    x += bw + gap;
                    continue;
                }
                bool over = Button(x, y, bw, QuickH, quickText[i], needed ? Look.Gold : Look.Plain, quickAct[i], quickOn[i], quickWhy[i], id: quickId[i], size: size);
                if (!quickOn[i] && UnderMouse(x, y, bw, QuickH) || over && QuickHelp(quickAct[i], quickId[i]) != null) QuickNote(quickOn[i] ? QuickHelp(quickAct[i], quickId[i]) : quickWhy[i], x + bw * 0.5f, y - 18f, quickOn[i]);
                x += bw + gap;
            }
        }

        /// <summary>올려 보면 나오는 한마디. 이름만으로 알 수 있는 단추에는 없다.</summary>
        string QuickHelp(HudAct act, string id)
        {
            switch (act)
            {
                case HudAct.Restock: return TabUpTo(HudCommands.Missing(rc, id) * rc.PriceOf(rc.FindDef(id)));
                case HudAct.RepairAll:
                {
                    int cost;
                    HudCommands.RepairCost(rc, out cost);
                    return TabUpTo(cost);
                }
                case HudAct.Compress: return "현금을 뭉쳐 한 칸 " + Kg(Bag.CompressedGoldDef.massKg) + "짜리로";
                case HudAct.Stash: return "가방 한 칸이 비고 점수 +" + rc.rules.stashPoints + ". 가게에서는 못 쓴다";
                case HudAct.Unseal: return ItemText.Tags(rc.SealToBreak) + " 봉인을 푼다" + (OnTab(rc.rules.unsealPriceG) > 0 ? ". " + TabNote(rc.rules.unsealPriceG) : "");
                default: return null;
            }
        }

        /// <summary>price를 내면 새로 다는 외상. 없으면 null.</summary>
        string TabNote(int price) { return OnTab(price) > 0 ? "외상 " + Money(OnTab(price)) : null; }

        /// <summary>
        /// 여럿을 한꺼번에 하는 단추는 가방이나 한도가 차면 도중에 멈춘다. 얼마가 달릴지 못 박지 않고 어디까지 달 수 있는지만 말한다.
        /// </summary>
        string TabUpTo(int price) { return OnTab(price) > 0 && rc.TabLeftG > 0 ? "모자란 돈은 외상으로, " + Money(rc.TabLeftG) + "까지" : null; }

        bool UnderMouse(float x, float y, float bw, float bh) { return v.mouseX >= x && v.mouseX < x + bw && v.mouseY >= y && v.mouseY < y + bh; }

        void QuickNote(string s, float cx, float y, bool good)
        {
            Chip(s, cx, y, 15f, good ? Ivory : Warn, 0.05f, HudAlign.Center);
        }

        void AddRestock(string label, string id)
        {
            int n = HudCommands.Missing(rc, id);
            if (n <= 0) return;
            string why;
            ItemDef def = rc.FindDef(id);
            if (def == null) return;
            bool can = rc.CanBuy(id, out why);
            AddQuick(label + n + "  " + Money(n * rc.PriceOf(def)), HudAct.Restock, id, can, why);
        }

        /// <summary>가방 줄의 양 옆: 왼쪽은 다시 보기, 오른쪽은 수법 장부.</summary>
        void Extras(float x, float y, float aw, float rx, float rw)
        {
            if (v.canReplay && !v.fileExport)
                Button(x, y, aw, QuickH, "15초 다시 보기", Look.Quiet, HudAct.Replay, size: 20f);
            else if (v.canReplay)
            {
                float first = aw * 0.60f;
                Button(x, y + 4f, first, 34f, "다시 보기", Look.Quiet, HudAct.Replay, size: 15f);
                Button(x + first + 6f, y + 4f, aw - first - 6f, 34f, v.exporting ? "저장 중" : "저장", Look.Quiet, HudAct.Export, !v.exporting, "저장하는 중이다", size: 14f);
            }
            if (HudCommands.NeedsRetry(rc))
                TwoStep(rx, y, rw, QuickH, "이번 거래 다시 하기", "이번 거래를 되돌릴까?", HudAct.RetryDeal, 0, "retry-order", 18f);
            else if (v.meta != null) Chip("수법 " + Combos.CountOf((Combo)v.meta.combos) + " / " + Combos.Count, rx + rw, y + QuickH * 0.5f, 15f, Rare, 0.10f, HudAlign.Right);
        }

        // ───── 왼쪽 위: 소식 ─────

        /// <summary>첩보와 수색 예고. 그린 것의 아래끝을 돌려준다.</summary>
        float News(float x, float y)
        {
            string why;
            if (rc.IntelOffered && !rc.IntelBought)
            {
                bool can = rc.CanBuyIntel(out why);
                Button(x, y, PlateW, 42f, "첩보 " + Money(rc.IntelPriceG) + ": 다음 거래를 미리 본다", Look.Plain, HudAct.Intel, can, why ?? "", size: 18f);
                y += 50f;
                if (!can) { y = NewsLine(why, x, y, true); }
            }
            if (rc.Intel != null) y = IntelCard(rc.Intel, x, y);
            if (rc.SearchNoticed)
            {
                int line = rc.SearchNoticeLine;
                y = NewsLine(line != RunController.NoLine ? "수색 예고: 다음 정비에 " + NewsLineName(line) + "을 연다" : "수색 예고: 다음 정비에 가방 한 줄을 연다", x, y, true);
                if (line == RunController.NoLine) y = NewsLine("어느 줄인지는 첩보를 사면 안다", x, y, false);
            }
            int known = rc.InspectorKnownMask;
            if (known != 0)
            {
                y = NewsLine("감찰관 예고: 정산 뒤에 가방 두 줄을 연다", x, y, true);
                bool half = RunController.CountLines(known) < 2;
                y = NewsLine("아는 줄: " + NewsLinesName(known), x, y, true);
                if (half) y = NewsLine(rc.IntelOffered && !rc.IntelBought ? "남은 한 줄은 첩보를 사면 안다" : "남은 한 줄은 모른다", x, y, false);
            }
            if (known != 0 || rc.SearchNoticeLine != RunController.NoLine) y = NewsLine("붉은 끈이 달린 칸이 열린다", x, y, false);
            return y;
        }

        float NewsLine(string s, float x, float y, bool strong)
        {
            float cw = HudFonts.Width(HudFont.Sans, s, 16f) + 34f;
            g.Box(x, y, cw, 30f, Ink.Hex(0x150D0F, 0.84f), Ink.Hex(0x0C0709, 0.88f), 6f, 0f, default(Ink));
            g.Box(x, y, 4f, 30f, strong ? Red : BrassDim, 2f);
            g.Text(s, x + 18f, y + 15f, 16f, strong ? Ink.Hex(0xFFD0C0) : Muted);
            return y + 35f;
        }

        static readonly string[] newsLineNames = { "1번째 가로줄", "2번째 가로줄", "3번째 가로줄", "1번째 세로줄", "2번째 세로줄", "3번째 세로줄" };

        static string NewsLineName(int line) { return "가방 " + newsLineNames[line]; }

        static string NewsLinesName(int mask)
        {
            string s = "";
            for (int i = 0; i < newsLineNames.Length; i++) if ((mask & (1 << i)) != 0) s += (s.Length > 0 ? ", " : "") + newsLineNames[i];
            return s;
        }

        /// <summary>산 첩보: 보스의 추를 열마다 (바깥 열이 왼쪽), 그리고 다음 거래에 걸리는 것.</summary>
        float IntelCard(IntelInfo info, float x, float y)
        {
            float ch = 126f;
            string env = info.env == EnvKind.Basement ? "전차가 " + F1(info.envT0) + "초에 지나간다"
                : info.env == EnvKind.Ship ? "파도 위상 " + (int)Math.Round(info.envPhase * 180.0 / Math.PI) + "°" : null;
            string seal = info.sealedTags != ItemTag.None ? "봉인될 태그: " + ItemText.Tags(info.sealedTags) : null;
            if (env != null) ch += 24f;
            if (seal != null) ch += 24f;
            Panel(x, y, PlateW, ch);
            g.Text("첩보", x + 16f, y + 22f, 17f, Gold);
            g.Text("다음 상대 " + info.nextBossName, x + PlateW - 16f, y + 22f, 15f, Muted, HudAlign.Right);

            BossWeight[] weights = info.nextRound.weights;
            bool outerLast = ScaleGeometry.ArmOfColumn(2) > ScaleGeometry.ArmOfColumn(0);
            float sum = 0f;
            const float cell = 70f;
            for (int c = 0; c < 3; c++)
            {
                int col = outerLast ? 2 - c : c;
                float kg = 0f, cx = x + 16f + c * (cell + 6f);
                for (int i = 0; i < weights.Length; i++) if (weights[i].cell.x == col) kg += weights[i].massKg;
                sum += kg;
                g.Box(cx, y + 40f, cell, 32f, kg > 0f ? Ink.Hex(0x6A4A2A) : Black.Fade(0.45f), kg > 0f ? Ink.Hex(0x35221A) : Black.Fade(0.3f), 6f, 1.2f, kg > 0f ? Brass : BrassDim.Fade(0.5f));
                if (kg > 0f) g.Text(Kg(kg), cx + cell * 0.5f, y + 56f, 17f, Ivory, HudAlign.Center);
                g.Text("×" + F1(ScaleGeometry.ArmOfColumn(col) / ScaleGeometry.PanCenterX), cx + cell * 0.5f, y + 82f, 13f, Muted, HudAlign.Center);
            }
            g.Text("보스 추", x + PlateW - 16f, y + 48f, 14f, Muted, HudAlign.Right);
            g.Text(Kg(sum), x + PlateW - 16f, y + 71f, 23f, Ivory, HudAlign.Right);
            string rest = "금괴 " + info.nextRound.requiredBars + "개 · " + (info.counter != CounterKind.None ? "카운터 " + ItemText.Counter(info.counter) : "카운터 없음");
            float ly = y + 107f;
            g.Text(rest, x + 16f, ly, 16f, info.counter != CounterKind.None ? Ink.Hex(0xFFD9A8) : Ivory);
            if (env != null) { ly += 24f; g.Text(env, x + 16f, ly, 16f, Ink.Hex(0xFFD9A8)); }
            if (seal != null) { ly += 24f; g.Text(seal, x + 16f, ly, Fit(seal, PlateW - 32f, 16f), Warn); }
            return y + ch + 8f;
        }

        // ───── 왼쪽: 고른 소품 ─────

        /// <summary>고른 소품의 판: 크게 보고, 고치고, 파내고, 닦고, 시각을 맞춘다. top은 위의 소식이 끝나는 높이.</summary>
        void Chosen(float top)
        {
            ItemInstance it = v.selected != 0 ? rc.bag.Find(v.selected) : null;
            if (it == null) return;
            int timers = 0;
            for (int part = 0; part <= 2; part++) if (ShopPart(it, part) != null && ShopPart(it, part).data.hasTimer) timers++;
            float pw = Math.Min(720f, WaresX - Edge - 18f), ph = 246f + timers * 38f, x = Edge, y = Math.Max(top, QuickY - 14f - ph);
            Panel(x, y, pw, ph);

            // 그림
            const float pic = 138f;
            float t = Age(KeyLootCard + 9, true);
            if (chosenUid != it.uid) { chosenUid = it.uid; since[KeyLootCard + 9] = t = 0.02f; }
            g.Box(x + 14f, y + 14f, pic, pic, Ink.Hex(0x5A4030), Ink.Hex(0x1D1314), 11f, 1.6f, it.IsContraband ? Smuggled : Brass);
            g.Glow(x + 14f + pic * 0.5f, y + 14f + pic * 0.5f, pic * 0.55f, pic * 0.5f, Gold.Fade(0.16f));
            g.Bend(V3.Mix(1.12f, 1f, V3.Step(0f, 0.16f, t)), 0f, x + 14f + pic * 0.5f, y + 14f + pic * 0.5f);
            g.Icon(IconOf(it.data), x + 18f, y + 16f, pic - 8f, new Ink(1f, 1f, 1f, 1f));
            g.Straight();
            for (int k = 0; k < it.CoreCount; k++)
            {
                float kx = x + 18f + k * 46f, ky = y + 18f;
                g.Ring(kx + 26f, ky + 26f, 26f, 26f, Black.Fade(0.72f));
                g.Ring(kx + 26f, ky + 26f, 26f, 1.6f, Gold.Fade(0.8f));
                g.Icon(IconOf(it.CoreAt(k).data), kx + 3f, ky + 3f, 46f, new Ink(1f, 1f, 1f, 1f));
            }

            if (WatchedItem(it)) WatchBadge(x + 20f, y + pic - 15f);

            // 이름과 상태
            float tx = x + pic + 32f, tw = pw - pic - 48f, mass = 0f;
            if (it.data.massCountsOnScale) mass = g.Text(F2(it.BagMassKg) + "kg", x + pw - 18f, y + 32f, 22f, Ivory, HudAlign.Right) + 14f;
            string name = it.DisplayName;
            g.Text(name, tx, y + 32f, Fit(name, tw - mass, 27f), Gold);
            float cx = tx, cy = y + 66f;
            if (!it.data.noWear)
            {
                int max = Math.Min(8, it.data.maxDurability);
                cx += g.Text("내구도", cx, cy, 15f, Muted) + 8f;
                for (int k = 0; k < max; k++, cx += 17f) g.Box(cx, cy - 6f, 14f, 12f, k < it.Durability ? (it.Durability == 1 ? Red : Gold) : Black.Fade(0.6f), k < it.Durability ? (it.Durability == 1 ? RedDeep : GoldBottom) : Black.Fade(0.4f), 3f, 1f, BrassDim);
                cx += 12f;
            }
            else cx += g.Text("닳지 않는다", cx, cy, 15f, Muted) + 14f;
            if (it.TraceTotal > 0) cx += Chip("흔적 " + it.TraceTotal, cx, cy, 14f, Red, 0.14f) + 7f;
            if (it.IsContraband) cx += Chip("밀수품", cx, cy, 14f, Smuggled.Light(1.2f), 0.14f) + 7f;
            if (it.IsRampage) cx += Chip("폭주", cx, cy, 14f, Red, 0.30f) + 7f;
            if (it.Slots > 0) Chip("속 " + it.CoreCount + "/" + it.Slots, cx, cy, 14f, it.CoreCount < it.Slots ? Green : Muted, 0.12f);

            // 하는 일
            ItemDef main = it.core != null ? it.core.data : it.data;
            string line = ItemText.Line(main), tip = ItemText.Tip(main), pair = ShopPairHint(it);
            g.Text(line, tx, y + 99f, Fit(line, tw, 17f), Ivory);
            g.Text(tip, tx, y + 122f, Fit(tip, tw, 15.5f), Ink.Hex(0xE3B877));
            string wild = it.IsRampage ? ItemText.Rampage(main) : "";
            if (pair.Length > 0) g.Text(pair, tx, y + 145f, Fit(pair, tw, 16f), Green.Fade(0.86f + 0.14f * V3.Sin(v.clock * 5f)));
            else if (wild.Length > 0) g.Text("폭주: " + wild, tx, y + 145f, Fit("폭주: " + wild, tw, 15.5f), Red);

            // 시각
            float ly = y + 164f;
            for (int part = 0; part <= 2; part++)
            {
                ItemInstance p = ShopPart(it, part);
                if (p == null || !p.data.hasTimer) continue;
                ShopTimerRow(it, p, part, x + 14f, ly, pw - 28f);
                ly += 38f;
            }

            // 손보기
            string why;
            const float gap = 10f, toss = 100f;
            bool junk = rc.CanDiscardItem(it.uid);
            float bw = (pw - 28f - gap * 2f - (junk ? toss + gap : 0f)) / 3f, bx = x + 14f;
            bool can = rc.CanRepair(it.uid, out why);
            Work(bx, ly, bw, can ? "수리 " + Money(it.RepairCostG) : "수리", HudAct.Repair, it.uid, can, can ? "내구도 가득, 흔적 +1" + (OnTab(it.RepairCostG) > 0 ? ". " + TabNote(it.RepairCostG) : "") : why);
            can = rc.CanHollow(it.uid, out why);
            ItemInstance drill = rc.FindTool(ItemKind.Drill);
            Work(bx + bw + gap, ly, bw, "속 파내기", HudAct.Hollow, it.uid, can, can ? "무게 ×" + F1(ItemInstance.HollowMassFactor) + ", 흔적 +" + (drill.PartRampage ? 2 : 1) : why);
            can = rc.CanPolish(it.uid, out why);
            Work(bx + (bw + gap) * 2f, ly, bw, "광택", HudAct.Polish, it.uid, can, can ? "흔적 −1, 한 번뿐" : why);
            if (junk) TossButton(bx + (bw + gap) * 3f, ly, toss, it);
        }

        /// <summary>버리기. 되돌릴 수 없어서 두 번 눌러야 한다. 봉인돼 못 쓰는 것은 한 번에 버린다.</summary>
        void TossButton(float x, float y, float bw, ItemInstance it)
        {
            bool dead = rc.IsSealedNext(it), armed = false;
            if (dead) Button(x, y, bw, 40f, "버린다", Look.Red, HudAct.Discard, a: it.uid, size: 18f);
            else armed = TwoStep(x, y, bw, 40f, "버린다", "정말?", HudAct.Discard, it.uid, "toss", 18f);
            Lines(dead ? "봉인돼 못 쓴다" : armed ? "한 번 더 누르면 버린다" : "칸을 비운다", x + bw * 0.5f, y + 51f, bw, 13f, dead || armed ? Ink.Hex(0xFFB3A0) : Muted, HudAlign.Center, 1.25f);
        }

        int chosenUid;

        static ItemInstance ShopPart(ItemInstance it, int part) { return part == 0 ? it : it.CoreAt(part - 1); }

        /// <summary>단추 하나와 그 밑의 한마디: 하면 달라지는 것이나 못 하는 까닭.</summary>
        void Work(float x, float y, float bw, string label, HudAct act, int uid, bool on, string note)
        {
            Button(x, y, bw, 40f, label, Look.Plain, act, on, on ? "" : note, uid, size: 18f);
            if (HudFonts.Width(HudFont.Sans, note, 14f) <= bw) g.Text(note, x + bw * 0.5f, y + 55f, 14f, on ? Muted : Faint, HudAlign.Center);
            else Lines(note, x + bw * 0.5f, y + 51f, bw, 13f, on ? Muted : Faint, HudAlign.Center, 1.25f);
        }

        /// <summary>이 소품과 짝이 되는 것이 가방에 있으면 어떻게 심는지 알려 준다.</summary>
        string ShopPairHint(ItemInstance it)
        {
            for (int i = 0; i < rc.bag.items.Count; i++)
            {
                ItemInstance o = rc.bag.items[i];
                if (it.CanInsertCore(o)) return "빛나는 소품을 누르면 속에 심는다";
                if (o.CanInsertCore(it)) return "빛나는 틀을 누르면 그 속에 심는다";
            }
            return "";
        }

        void ShopTimerRow(ItemInstance it, ItemInstance p, int part, float x, float y, float rw)
        {
            g.Box(x, y, rw, 32f, Black.Fade(0.35f), Black.Fade(0.25f), 7f, 1f, BrassDim.Fade(0.6f));
            string name = p.data.displayName + (part > 0 ? " (속)" : "");
            g.Text(name, x + 12f, y + 16f, 16f, Ivory);
            float right = x + rw - 6f;
            if (p.data.hasTimer2)
            {
                ShopTimerKnob("끔", p.Timer2, right - 186f, y, it.uid, part * 4 + HudCommands.EarlierOff, part * 4 + HudCommands.LaterOff);
                right -= 200f;
            }
            ShopTimerKnob(p.data.hasTimer2 ? "켬" : "터짐", p.Timer, right - 186f, y, it.uid, part * 4 + HudCommands.EarlierOn, part * 4 + HudCommands.LaterOn);
        }

        /// <summary>시각 하나: 이름, −, 값, +. 폭 186.</summary>
        void ShopTimerKnob(string label, float sec, float x, float y, int uid, int earlier, int later)
        {
            g.Text(label, x + 36f, y + 16f, 15f, Muted, HudAlign.Right);
            Button(x + 44f, y + 3f, 34f, 26f, "−", Look.Plain, HudAct.Timer, a: uid, b: earlier, size: 19f);
            g.Text(sec.ToString(rc.TimerUnitSec < 0.095f ? "0.00" : "0.0#", System.Globalization.CultureInfo.InvariantCulture) + "초", x + 114f, y + 16f, 17f, Gold, HudAlign.Center);
            Button(x + 150f, y + 3f, 34f, 26f, "+", Look.Plain, HudAct.Timer, a: uid, b: later, size: 19f);
        }

        // ───── 오른쪽: 진열 ─────

        const int TabHintG = 200;           // 가진 돈이 이보다 적으면 외상을 알린다

        float WaresX { get { return w * 0.57f; } }

        /// <summary>price를 내면 새로 달게 될 외상.</summary>
        int OnTab(int price) { return Math.Max(0, price - rc.FundsG); }

        /// <summary>장물아비의 줄과 상점의 칸. 한눈에 다 보이도록 칸의 크기를 창에 맞춘다.</summary>
        void Wares(float open)
        {
            float x = WaresX, y = Edge + PlateH + 48f, right = w - Edge, bottom = QuickY - 12f, room = right - x;
            const float gap = 7f;
            g.Shadow(x - 6f, y - 6f, room + 12f, bottom - y + 10f, Black.Fade(0.52f), 16f, 26f);
            int n = rc.fenceSlots.Count;
            if (n > 0)
            {
                bool smuggled = false;
                int cut = 0;
                for (int i = 0; i < n; i++) { smuggled |= rc.fenceSlots[i].contraband; if (rc.fenceSlots[i].discounted) cut++; }
                float tw = g.Text("장물아비", x + 4f, y + 11f, 23f, Gold, HudAlign.Left, HudFont.Serif);
                bool lastOrder = rc.TrueEndingOn && rc.IsLastAct && rc.RoundIndex == rc.rules.c4FenceRoundIndex;
                string sale = lastOrder ? "C4와 납탄 2개를 금괴에 심어라"
                    : cut + "칸은 오늘만 반값" + (smuggled ? ". 밀수품은 못 고친다" : "");
                g.Text(sale, x + 26f + tw, y + 12f, Fit(sale, room - tw - 28f, lastOrder ? 19f : 15f), lastOrder ? GoldTop : Ink.Hex(0xFFD9A8));
                y += 28f;
                int rows = (room + gap) / n - gap >= 78f ? 1 : 2, per = (n + rows - 1) / rows;
                float cw = Math.Min(132f, (room + gap) / per - gap), ch = rows == 1 ? 112f : 70f;
                for (int i = 0; i < n; i++)
                {
                    FenceSlot s = rc.fenceSlots[i];
                    string why;
                    bool can = rc.CanBuyFence(i, out why);
                    Ware(s.def, s.priceG, s, HudAct.BuyFence, i, null, can, why, x + (i % per) * (cw + gap), y + (i / per) * (ch + gap), cw, ch, V3.Step(0.03f * i, 0.03f * i + 0.18f, open), KeyFenceCard + i);
                }
                y += rows * (ch + gap) + 8f;
            }
            float sw = g.Text("상점", x + 4f, y + 11f, 23f, Ivory, HudAlign.Left, HudFont.Serif);
            int count = 0, buyable = 0;
            string closed = "";
            for (int i = 0; i < rc.catalog.Length; i++)
            {
                if (!rc.IsOnSale(rc.catalog[i])) continue;
                count++;
                if (rc.CanBuy(rc.catalog[i].id, out closed)) buyable++;
            }
            // 아무것도 살 수 없으면 까닭을 한 번만 크게 적는다
            if (buyable == 0 && count > 0) g.Text(rc.bag.SlotsUsed(rc.rules) >= rc.rules.bagSlots ? "가방이 꽉 찼다" : closed, x + 26f + sw, y + 12f, 17f, Red);
            else if (rc.TabLeftG > 0 && rc.FundsG < TabHintG) g.Text("돈이 모자라면 외상. " + Money(rc.TabLeftG) + "까지", x + 26f + sw, y + 12f, 15f, Warn);
            else g.Text("늘 정가. 누르면 산다", x + 26f + sw, y + 12f, 15f, Muted);
            y += 28f;
            if (count == 0) return;
            int cols = Math.Max(5, Math.Min(8, (int)((room + gap) / (104f + gap)))), lines = (count + cols - 1) / cols;
            float gw = Math.Min(132f, (room + gap) / cols - gap), gh = Math.Min(124f, (bottom - y + gap) / lines - gap);
            for (int i = 0, k = 0; i < rc.catalog.Length; i++)
            {
                ItemDef def = rc.catalog[i];
                if (!rc.IsOnSale(def)) continue;
                string why;
                bool can = rc.CanBuy(def.id, out why);
                float at = 0.04f + 0.012f * k;
                Ware(def, rc.PriceOf(def), null, HudAct.Buy, 0, def.id, can, why, x + (k % cols) * (gw + gap), y + (k / cols) * (gh + gap), gw, gh, V3.Step(at, at + 0.18f, open), KeyShopCard + i);
                k++;
            }
        }

        /// <summary>물건 하나. 높은 칸은 그림 밑에 이름과 값, 낮은 칸은 그림 옆에 값.</summary>
        void Ware(ItemDef def, int price, FenceSlot slot, HudAct act, int a, string id, bool can, string why, float x, float y, float cw, float ch, float come, int key)
        {
            var hit = new HudHit { x = x, y = y, w = cw, h = ch, act = act, a = a, id = id, on = can, why = why ?? "" };
            g.Hit(hit);
            bool over = hot.Same(hit), sold = slot != null && slot.sold, smuggled = def.contraband, cut = slot != null && slot.discounted;
            float lift = Slide(key, over && can ? 1f : 0f, 20f), was = g.AlphaNow, since = v.clock - v.maintAt;
            if (over)
            {
                wareTip = def;
                wareX = x + cw * 0.5f;
                wareY = y;
                wareH = ch;
                wareState = "값 " + Money(price) + " · 가방 " + Math.Max(1, def.bagSlots) + "칸" + (smuggled ? " · 밀수품" : "") + (can ? OnTab(price) > 0 ? " · 외상 " + Money(OnTab(price)) : "" : " · " + why);
            }
            // 방금 산 것이 튄다
            bool bump = since >= 0f && since < 0.3f && rc.LastMaintAction == MaintAction.Buy && rc.bag.items.Count > 0 && rc.bag.items[rc.bag.items.Count - 1].data == def && (slot == null || sold);
            g.Alpha(was * come);
            float cx = x + cw * 0.5f, zoom = bump ? 1f + 0.10f * V3.Sin(since / 0.3f * 3.1416f) : 1f;
            y += 14f * (1f - come) - 4f * lift;
            g.Bend(zoom, 0f, cx, y + ch * 0.5f);
            if (bump) g.Glow(cx, y + ch * 0.5f, cw * 0.8f, ch * 0.8f, Gold.Fade(0.7f * (1f - since / 0.3f)));
            Ink line = smuggled ? Smuggled : cut ? Gold : slot != null ? Brass : BrassDim, top = smuggled ? Ink.Hex(0x3A2348) : slot != null ? Ink.Hex(0x553820) : Ink.Hex(0x3B2922);
            g.Box(x, y, cw, ch, can ? top : top.Light(0.6f), Ink.Hex(can ? 0x1A1112 : 0x120C0D), 9f, over ? 2.2f : smuggled || cut ? 1.8f : 1.2f, over && can ? GoldTop : line.Fade(can ? 1f : 0.55f));
            float dim = sold ? 0.18f : can ? 1f : 0.42f;
            Ink cost = sold ? Faint : can ? (OnTab(price) > 0 ? Warn : cut ? GoldTop : Gold) : Faint, said = can ? Ivory : Faint.Light(1.15f);
            string money = Money(price);
            int own = 0;
            for (int i = 0; i < rc.bag.items.Count; i++) if (rc.bag.items[i].data == def) own++;
            if (ch >= 96f)
            {
                float s = Math.Min(cw - 10f, ch - 40f);
                g.Icon(IconOf(def), cx - s * 0.5f, y + 1f, s, new Ink(1f, 1f, 1f, dim));
                g.Text(def.displayName, cx, y + ch - 32f, Math.Max(12.6f, Fit(def.displayName, cw - 6f, 14.5f)), said, HudAlign.Center);
                if (!sold) g.Text(money, cx, y + ch - 13f, 17f, cost, HudAlign.Center);
                if (own > 0) g.Text("×" + own, x + cw - 7f, y + 13f, 13f, Muted, HudAlign.Right);
            }
            else
            {
                float s = Math.Min(52f, ch - 21f);
                g.Icon(IconOf(def), x + 4f, y + 1f, s, new Ink(1f, 1f, 1f, dim));
                float py = y + (ch - 20f) * 0.5f + 1f;
                bool both = own > 0 && ch >= 64f;
                if (!sold) g.Text(money, x + cw - 8f, both ? py - 8f : py, 16.5f, cost, HudAlign.Right);
                if (both) g.Text("×" + own, x + cw - 8f, py + 10f, 13f, Muted, HudAlign.Right);
                g.Text(def.displayName, cx, y + ch - 12f, Math.Max(12.6f, Fit(def.displayName, cw - 6f, 14f)), said, HudAlign.Center);
            }
            if (sold) g.Text("팔림", cx, y + ch * 0.38f, 20f, Red, Red, HudAlign.Center, HudFont.Sans, 3f, Black.Fade(0.9f), 0f);
            else if (cut)
            {
                g.Box(x - 3f, y - 5f, 42f, 20f, Ink.Hex(0xD93A2E), Ink.Hex(0x8E1A14), 4f, 1f, Ink.Hex(0xFFA48A));
                g.Text("반값", x + 18f, y + 5f, 14f, Ivory, HudAlign.Center);
            }
            else if (slot != null && smuggled)
            {
                g.Box(x - 3f, y - 5f, 52f, 20f, Ink.Hex(0x7D45B8), Ink.Hex(0x4A2374), 4f, 1f, Ink.Hex(0xD9B4FF));
                g.Text("밀수품", x + 23f, y + 5f, 14f, Ivory, HudAlign.Center);
            }
            else if (def.placeable && (def.tags & rc.NextSealedTags) == ItemTag.None && UnderWatch(def.tags, rc.NextTerms))
                WatchBadge(x - 3f, y - 5f);
            g.Straight();
            g.Alpha(was);
        }
    }
}
