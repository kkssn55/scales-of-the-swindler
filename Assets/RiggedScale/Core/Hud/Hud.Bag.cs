using System;

namespace RiggedScale.Core
{
    /// <summary>가방의 칸과 소품의 설명. 배치, 정비, 수색 화면이 같이 쓴다.</summary>
    public sealed partial class Hud
    {
        enum BagUse { Place, Shop, Tidy }

        // Check the completed item, including both hidden cores. An existing
        // seal already prevents the drop and has priority over the watch.
        bool WatchedItem(ItemInstance it)
        {
            if (!it.data.placeable) return false;
            if (rc.State == DealState.Placement)
                return !rc.IsSealed(it.uid) && UnderWatch(it.Tags, rc.Terms);
            return rc.ShopOpen && !rc.IsSealedNext(it) && UnderWatch(it.Tags, rc.NextTerms);
        }

        int tipUid;                     // 마우스 밑의 소품과 그 칸의 자리
        float tipX, tipY;

        /// <summary>그 소품의 그림 이름 (ItemIcon).</summary>
        static string IconOf(ItemDef def) { return def.id; }

        /// <summary>가방을 한 줄로 늘어놓을 때의 칸 수. 넘친 만큼도 보인다 (정비에서는 산 것과 받은 돈으로 넘칠 수 있다).</summary>
        int ShelfSlots { get { return Math.Max(rc.rules.bagSlots, rc.bag.SlotsUsed(rc.rules)); } }

        /// <summary>slot번째 칸의 왼쪽 위.</summary>
        static void SlotAt(int slot, float x, float y, float size, float gap, int perRow, out float sx, out float sy)
        {
            sx = x + (slot % perRow) * (size + gap);
            sy = y + (slot / perRow) * (size + gap);
        }

        /// <summary>
        /// 이 소품을 누르면 할 일. 배치에서는 집는다. 정비에서는 고르고, 고른 것과 맞는 짝이면 속을 채운다 (틀을 고르고 납을, 납을 고르고 틀을).
        /// 수색 정리에서는 고른 것을 그 자리로 옮긴다.
        /// </summary>
        HudAct ActOn(ItemInstance it, int index, BagUse use, out int a, out int b)
        {
            a = it.uid;
            b = 0;
            if (use == BagUse.Place) return HudAct.Grab;
            if (v.selected == 0 || v.selected == it.uid) return HudAct.Select;
            if (use == BagUse.Tidy) { a = v.selected; b = index; return HudAct.MoveSlot; }
            ItemInstance picked = rc.bag.Find(v.selected);
            if (picked == null) return HudAct.Select;
            if (picked.Slots > picked.CoreCount && picked.CanInsertCore(it)) { a = picked.uid; b = it.uid; return HudAct.Combine; }
            if (it.Slots > it.CoreCount && it.CanInsertCore(picked)) { b = picked.uid; return HudAct.Combine; }
            return HudAct.Select;
        }

        // 가로 2층이 세로 금괴의 끝 칸에 걸칠 수도 있다. 대형 틀은 혼자 두 층을 쓴다.
        bool SupportsAnother(PlacedItem item)
        {
            if (item.cell.z != 0) return false;
            ItemDef def = rc.layout.DefOf(item.uid);
            if (def == null || !def.supportsLayer2 || def.tall) return false;
            PanLayout.Footprint(def, item.rotated, out int cols, out int rows);
            for (int c = 0; c < cols; c++)
                for (int r = 0; r < rows; r++)
                    if (rc.layout.OccupantAt(item.cell.x + c, item.cell.y + r, 1) >= 0) return true;
            return false;
        }

        /// <summary>천 아래나 다른 물건 뒤에 있어도 가방에서 그 물건을 바로 다시 집을 수 있다.</summary>
        void PlacedLabel(int uid, float x, float y, float width, float size)
        {
            PlacedItem item = rc.layout.placed[rc.layout.IndexOf(uid)];
            Cell3 p = item.cell;
            bool hanging = p.z == PlacedItem.HangLayer, cover = rc.layout.DefOf(uid).IsCover;
            string label = ((char)('A' + p.x)).ToString();
            if (!hanging) label += (p.y + 1).ToString();
            if (hanging) label += " 아래";
            else if (cover) label += " 덮개";
            else if (p.z == 1) label += " 2층";
            else if (SupportsAnother(item)) label += " 1층";
            else if (size >= 58f) label += " 수정";
            float cy = y + size * 0.46f;
            g.Box(x + 3f, cy - 12f, width - 6f, 24f, Black.Fade(0.76f), 4f);
            g.Text(label, x + width * 0.5f, cy, Fit(label, width - 9f, 17f), cover || hanging ? Ivory : Gold, HudAlign.Center);
        }

        /// <summary>가방 전체를 칸으로 그린다. perRow칸마다 줄을 바꾼다. 칸 번호는 가방의 순서와 같다.</summary>
        void BagGrid(float x, float y, float size, float gap, int perRow, BagUse use)
        {
            tipUid = 0;
            int slot = 0, total = ShelfSlots, room = rc.rules.bagSlots;
            for (int i = 0; i < rc.bag.items.Count; i++)
            {
                ItemInstance it = rc.bag.items[i];
                ItemSlot(it, i, slot, x, y, size, gap, perRow, use);
                slot += Math.Max(1, it.data.bagSlots);
            }
            int sacks = Bag.CashSlots(rc.bag.cashG, rc.rules);
            for (int s = 0; s < sacks; s++, slot++) SackSlot(s, slot, x, y, size, gap, perRow, use);
            for (; slot < total; slot++)
            {
                float sx = x + (slot % perRow) * (size + gap), sy = y + (slot / perRow) * (size + gap);
                g.Box(sx, sy, size, size, Black.Fade(0.42f), Black.Fade(0.26f), 9f, 1.2f, BrassDim.Fade(0.45f));
            }
            // 가방에 안 들어가는 칸: 붉은 테
            for (int s = room; s < total; s++)
            {
                float sx = x + (s % perRow) * (size + gap), sy = y + (s / perRow) * (size + gap);
                g.Box(sx - 2f, sy - 2f, size + 4f, size + 4f, Red.Fade(0.10f), Red.Fade(0.22f), 10f, 2f, Red.Fade(0.55f + 0.45f * WearFx.Pulse(v.clock)));
            }
        }

        /// <summary>칸의 바탕. 마우스가 위에 있으면 떠오른다. 그린 높이(위로 뜬 만큼)를 돌려준다.</summary>
        float SlotBox(int key, float x, float y, float sw, float size, bool over, bool faded, Ink line)
        {
            float lift = Slide(KeySlot + key, over ? 1f : 0f, 20f) * 7f;
            y -= lift;
            if (lift > 0.5f) g.Glow(x + sw * 0.5f, y + size * 0.5f, sw * 0.8f, size * 0.8f, Gold.Fade(0.030f * lift));
            Ink top = Ink.Hex(0x4B3529), bottom = Ink.Hex(0x1D1314);
            if (faded) { top = top.Fade(0.45f); bottom = bottom.Fade(0.55f); }
            g.Box(x, y, sw, size, top, bottom, 9f, over ? 2f : 1.4f, over ? Gold : line);
            return lift;
        }

        void ItemSlot(ItemInstance it, int index, int slot, float x, float y, float size, float gap, int perRow, BagUse use)
        {
            int n = Math.Max(1, it.data.bagSlots), here = Math.Min(n, perRow - slot % perRow);
            float sx, sy, sw = here * (size + gap) - gap;
            SlotAt(slot, x, y, size, gap, perRow, out sx, out sy);
            bool onPan = rc.layout.IsPlaced(it.uid), dragged = v.drag != null && v.drag.Active && v.drag.Uid == it.uid;
            bool isSealed = use == BagUse.Place ? rc.IsSealed(it.uid) : rc.IsSealedNext(it), idle = use == BagUse.Place && !it.data.placeable;
            int a, b;
            HudAct act = ActOn(it, index, use, out a, out b);
            var hit = new HudHit { x = sx, y = sy, w = sw, h = size, act = act, a = a, b = b, on = use != BagUse.Place || !isSealed && !idle, press = use == BagUse.Place,
                why = use != BagUse.Place ? "" : isSealed ? "봉인된 소품이다" : idle ? "정비할 때 쓰는 도구다" : "" };
            g.Hit(hit);
            bool over = hot.Same(hit), chosen = use != BagUse.Place && v.selected == it.uid, warn = WearFx.Active(rc.State) && WearFx.Warns(it);
            Ink line = chosen ? Gold : act == HudAct.Combine ? Green : it.IsContraband ? Ink.Hex(0xA35CE0) : BrassDim;
            if (warn) line = Ink.Mix(line, Red, WearFx.Pulse(v.clock));
            if (use == BagUse.Place && it.uid == exampleUid && !dragged)
            {
                line = Gold;
                g.Box(sx - 3f, sy - 3f, sw + 6f, size + 6f, Gold.Fade(0.6f), 13f);
            }
            // 두 칸짜리가 줄 끝에 걸리면 나머지 반은 다음 줄 앞에 있다
            if (here < n)
            {
                float rx, ry;
                SlotAt(slot + here, x, y, size, gap, perRow, out rx, out ry);
                g.Box(rx, ry, size, size, Ink.Hex(0x4B3529), Ink.Hex(0x1D1314), 9f, 1.4f, line);
                g.Icon(IconOf(it.data), rx + size * 0.08f, ry + size * 0.04f, size * 0.84f, new Ink(1f, 1f, 1f, 0.45f));
                g.Text("이어짐", rx + size * 0.5f, ry + size - 13f, 13f, Muted, HudAlign.Center);
            }
            bool pointed = onPan && v.panZoom && it.uid == v.hoverUid;
            sy -= SlotBox(it.uid, sx, sy, sw, size, over || chosen || pointed, onPan || dragged || isSealed || idle, line);
            if (use != BagUse.Tidy && WatchedItem(it))
                g.Box(sx + sw * .15f, sy + size - 4f, sw * .7f, 4f, Warn, 2f);
            if (over) { tipUid = it.uid; tipX = sx + sw * 0.5f; tipY = sy; }
            if (act == HudAct.Combine) g.Glow(sx + sw * 0.5f, sy + size * 0.5f, sw * 0.7f, size * 0.7f, Green.Fade(0.10f + 0.12f * WearFx.Pulse(v.clock)));

            float s = size * 0.90f, dim = dragged ? 0.15f : onPan ? 0.54f : isSealed || idle ? 0.40f : 1f;
            g.Icon(IconOf(it.data), sx + (sw - s) * 0.5f, sy + size * 0.01f, s, new Ink(1f, 1f, 1f, dim));
            // 속에 든 것은 구석에 작게
            for (int k = 0; k < it.CoreCount; k++)
            {
                ItemInstance core = it.CoreAt(k);
                if (core == null) continue;
                float cs = size * 0.40f, kx = sx + 3f + k * cs * 0.8f;
                g.Ring(kx + cs * 0.5f, sy + 3f + cs * 0.5f, cs * 0.5f, cs * 0.5f, Black.Fade(0.72f * dim));
                g.Ring(kx + cs * 0.5f, sy + 3f + cs * 0.5f, cs * 0.5f, 1.4f, Gold.Fade(0.8f * dim));
                g.Icon(IconOf(core.data), kx + cs * 0.06f, sy + 3f + cs * 0.06f, cs * 0.88f, new Ink(1f, 1f, 1f, dim));
            }

            if (onPan && !dragged) PlacedLabel(it.uid, sx, sy, sw, size);
            else if (isSealed) g.Text("봉인", sx + sw * 0.5f, sy + size * 0.46f, 20f, Red, Red, HudAlign.Center, HudFont.Sans, 3f, Black.Fade(0.9f), 0f);

            // 아래 줄: 내구도 눈금과 무게
            float py = sy + size - 12f;
            int marks = it.data.noWear ? 0 : Math.Min(6, it.data.maxDurability);
            string kg = it.data.massCountsOnScale ? F2(it.BagMassKg) : "";
            // 칸이 좁아 눈금과 무게가 한 줄에 못 서면 눈금을 한 줄 올린다. 가운데에 글이 적힌 칸은 무게를 뺀다 (설명에 있다)
            float my = py;
            float kgAt = sx + sw - 7f - HudFonts.Width(HudFont.Sans, kg, 13f);
            // 폭주 딱지는 더 아래에 있어서 칸이 조금만 좁아도 무게에 닿는다
            if (it.IsRampage && !onPan && size < 88f && sx + sw * 0.5f + 17f > kgAt) kg = "";
            if (kg.Length > 0 && marks > 0 && sx + 7f + marks * 10f > kgAt)
            {
                if (onPan || isSealed || it.IsRampage) kg = "";
                else my = py - 13f;
            }
            if (!it.data.noWear)
            {
                int max = marks, left = it.Durability;
                for (int k = 0; k < max; k++)
                    g.Box(sx + 7f + k * 10f, my - 3.5f, 8f, 7f, k < left ? (left == 1 ? Ink.Mix(Red, Ink.Hex(0xFFB09A), WearFx.Pulse(v.clock)) : Gold) : Black.Fade(0.65f), 2f);
            }
            if (kg.Length > 0) g.Text(kg, sx + sw - 7f, py, 13f, Ivory.Fade(onPan ? 0.5f : 0.95f), Ivory.Fade(onPan ? 0.5f : 0.95f), HudAlign.Right, HudFont.Sans, 1.8f, Black.Fade(0.8f), 0f);
            // 흔적: 보스가 살필 때 걸리는 것
            for (int k = 0; k < Math.Min(5, it.TraceTotal); k++) g.Ring(sx + sw - 9f - k * 10f, sy + 10f, 3.6f, 3.6f, Red);
            // 폭주: 좁은 칸에서는 눈금을 덮지 않게 올려 적는다. 그 자리에 봉인이나 심기가 적혀 있으면 설명에 맡긴다
            float rage = Math.Min(size * 0.70f, size - 26f);
            bool rampage = it.IsRampage && !onPan && !((isSealed || act == HudAct.Combine) && rage < size * 0.46f + 18f);
            // 시한 장치: 겉이나 속의 것이 몇 초에 터지거나 켜지는가. 속의 그림과 흔적 점 사이에 적고, 좁거나 폭주가 올라와 있으면 설명에 맡긴다
            for (int k = 0; size >= 46f && !(rampage && rage < 30f) && k <= it.CoreCount; k++)
            {
                ItemInstance part = k == 0 ? it : it.CoreAt(k - 1);
                if (part == null || !part.data.hasTimer) continue;
                float right = sx + sw - 6f - 10f * Math.Min(5, it.TraceTotal);
                float left = use == BagUse.Tidy ? sx + 20f : sx + 4f + (it.CoreCount > 0 ? size * (0.08f + 0.32f * it.CoreCount) : 0f);
                string when = Tick(part.Timer) + (part.data.hasTimer2 ? "~" + Tick(part.Timer2) : "") + "초";
                if (Fit(when, right - left, 14f) < 12.5f) when = Tick(part.Timer) + "초~";
                float px = Fit(when, right - left, 14f);
                Ink fuse = Ink.Hex(0xFFB45A).Fade(onPan ? 0.6f : 1f);
                if (px >= 12.5f) g.Text(when, right, sy + 12f, px, fuse, fuse, HudAlign.Right, HudFont.Sans, 2f, Black.Fade(0.85f), 0f);
                break;
            }
            if (rampage) g.Text("폭주", sx + sw * 0.5f, sy + rage, 16f, Ink.Hex(0xFFC0AE), Red, HudAlign.Center, HudFont.Sans, 2.8f, Black.Fade(0.9f), 0f);
            // 봉인된 칸은 가운데에 봉인만 적는다. 심을 수 있는 짝은 초록 테와 빛으로 계속 알린다.
            if (act == HudAct.Combine && !isSealed)
                g.Text(it.uid == a && sw >= 78f ? "여기 심기" : "심기", sx + sw * 0.5f, sy + size * 0.46f, 17f, Green, Green, HudAlign.Center, HudFont.Sans, 2.8f, Black.Fade(0.9f), 0f);
            if (use == BagUse.Tidy) g.Text((slot + 1).ToString(), sx + 9f, sy + 13f, 13f, Muted);
        }

        /// <summary>초를 짧게: 2.0은 "2", 0.5는 "0.5".</summary>
        static string Tick(float sec) { return sec.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture); }

        void SackSlot(int sack, int slot, float x, float y, float size, float gap, int perRow, BagUse use)
        {
            int uid = Bag.CashUid(sack);
            float sx, sy;
            SlotAt(slot, x, y, size, gap, perRow, out sx, out sy);
            bool onPan = rc.layout.IsPlaced(uid), dragged = v.drag != null && v.drag.Active && v.drag.Uid == uid;
            var hit = new HudHit { x = sx, y = sy, w = size, h = size, act = use == BagUse.Place ? HudAct.Grab : HudAct.Block, a = uid, on = use == BagUse.Place, press = true };
            g.Hit(hit);
            bool over = hot.Same(hit) && use == BagUse.Place;
            sy -= SlotBox(5000 + sack, sx, sy, size, size, over || (onPan && v.panZoom && uid == v.hoverUid), onPan || dragged, BrassDim);
            if (over) { tipUid = uid; tipX = sx + size * 0.5f; tipY = sy; }
            float s = size * 0.86f, dim = dragged ? 0.15f : onPan ? 0.54f : 1f;
            g.Icon("cash", sx + (size - s) * 0.5f, sy, s, new Ink(1f, 1f, 1f, dim));
            if (onPan && !dragged) PlacedLabel(uid, sx, sy, size, size);
            g.Text(Money(rc.bag.CashSackG(sack, rc.rules)), sx + size * 0.5f, sy + size - 12f, 15f, Gold, Gold, HudAlign.Center, HudFont.Sans, 2f, Black.Fade(0.8f), 0f);
        }

        // ───── 설명 ─────

        /// <summary>마우스 밑의 소품이 무엇을 하는지. 칸 바로 위에 뜬다.</summary>
        void ItemTip()
        {
            if (tipUid == 0) return;
            if (Bag.IsCashUid(tipUid))
            {
                int sack = Bag.CashSackIndex(tipUid);
                TipBox(tipX, tipY, "현금 자루", F2(rc.bag.CashSackKg(sack, rc.rules)) + "kg", "돈도 무게다. 저울에 올려도 줄지 않는다", "", "", null);
                return;
            }
            ItemInstance it = rc.bag.Find(tipUid);
            if (it == null) return;
            ItemDef main = it.core != null ? it.core.data : it.data;
            string state = it.data.noWear ? "" : "내구도 " + it.Durability + "/" + it.data.maxDurability;
            if (it.TraceTotal > 0) state += (state.Length > 0 ? " · " : "") + "흔적 " + it.TraceTotal;
            if (it.IsContraband) state += (state.Length > 0 ? " · " : "") + "밀수품";
            if (WatchedItem(it))
                state = "감시 중 · 사용 시 의심 +" + BossTerms.WatchCost + (state.Length > 0 ? " · " + state : "");
            string rampage = it.IsRampage ? ItemText.Rampage(main) : "";
            TipBox(tipX, tipY, it.DisplayName, it.data.massCountsOnScale ? F2(it.BagMassKg) + "kg" : "", ItemText.Line(main), ItemText.Tip(main), state, rampage);
        }

        /// <summary>설명 상자: 이름, 무게, 하는 일, 귀띔, 상태, 폭주. (cx, bottom)은 가리키는 칸의 위쪽 가운데.</summary>
        void TipBox(float cx, float bottom, string name, string mass, string line, string tip, string state, string rampage)
        {
            const float tw = 400f;
            float th = 74f + (tip.Length > 0 ? 25f : 0f) + (state.Length > 0 ? 25f : 0f) + (string.IsNullOrEmpty(rampage) ? 0f : 27f);
            float x = V3.Clamp(cx - tw * 0.5f, 12f, w - tw - 12f), y = Math.Max(10f, bottom - th - 14f);
            Panel(x, y, tw, th, 10f, false);
            g.Text(name, x + 18f, y + 24f, 21f, Gold);
            if (mass.Length > 0) g.Text(mass, x + tw - 18f, y + 24f, 17f, Ivory, HudAlign.Right);
            float ly = y + 52f;
            g.Text(line, x + 18f, ly, Fit(line, tw - 36f, 17f), Ivory);
            if (tip.Length > 0) { ly += 25f; g.Text(tip, x + 18f, ly, Fit(tip, tw - 36f, 15.5f), Ink.Hex(0xE3B877)); }
            if (!string.IsNullOrEmpty(rampage)) { ly += 27f; g.Text("폭주: " + rampage, x + 18f, ly, Fit("폭주: " + rampage, tw - 36f, 16f), Red); }
            if (state.Length > 0) { ly += 25f; g.Text(state, x + 18f, ly, Fit(state, tw - 36f, 14.5f), Muted); }
        }
    }
}
