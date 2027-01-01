using System;

namespace RiggedScale.Core
{
    public sealed partial class Hud
    {
        // The optional first deal example is exactly the five legal moves from
        // the R1 reference solution. Advice never changes the pan or the timer.
        int exampleUid, exampleCol, exampleRow;
        bool turnExample, exampleReady;
        int exampleStep, swapIce;
        string exampleText;

        void FirstTip(BellRisk risk)
        {
            exampleUid = exampleStep = swapIce = 0;
            exampleReady = false;
            exampleText = null;
            if (rc.Rush != null || rc.DealNumber != 1 || rc.Job != JobKind.None || rc.Round.requiredBars != 2) return;
            if ((risk.Inspection.Voids || risk.Inspection.ForcedLift) && rc.CanRingBell(out _))
            {
                exampleText = "흔적이 적은 소품으로 바꾸자.";
                return;
            }
            bool exposed = false;
            foreach (PlacedItem p in rc.layout.placed)
            {
                ItemDef d = rc.layout.DefOf(p.uid);
                if (d != null && d.exposedIfUncovered && !rc.layout.IsCovered(p.cell.x, p.cell.y)) exposed = true;
            }
            if (!exposed && rc.CanRingBell(out _) && v.lockLevel >= LockOn.Locked)
            {
                exampleReady = true;
                exampleText = !rc.DuelsEnabled ? "평형이 맞았다. 종을 울리자." : v.touch ? "종을 치면 시선 돌리기!" : "종을 치고 F로 시선 돌리기.";
                return;
            }
            if (!AtStart(PrototypeContent.FakeGold, 2, 0, false, "금괴를 C1에 세우자.")) return;
            if (!AtStart(PrototypeContent.FakeGold, 1, 2, true, "금괴를 돌려 B3에 놓자.")) return;
            if (!AtStart(PrototypeContent.Lead, 0, 0, false, "납 하나를 A1에 놓자.")) return;
            if (!AtStart(PrototypeContent.Lead, 1, 0, false, "납 하나를 B1에 더 놓자.")) return;
            AtStart(PrototypeContent.Cloth, 0, 0, false, "A1에 천을 놓아 납을 가리자.");
        }

        bool AtStart(string id, int col, int row, bool turn, string tip)
        {
            foreach (PlacedItem p in rc.layout.placed)
            {
                ItemDef def = rc.layout.DefOf(p.uid);
                if (def != null && def.id == id && p.cell.x == col && p.cell.y == row && p.rotated == turn) return true;
            }
            foreach (ItemInstance item in rc.bag.items)
            {
                if (item.data.id != id || rc.layout.IsPlaced(item.uid) || rc.IsSealed(item.uid)) continue;
                if (!rc.CanMove(item.uid, col, row, turn, out _, out _))
                {
                    if (id == PrototypeContent.Lead && TryIceLesson(item, col, row)) return false;
                    break;
                }
                exampleUid = item.uid;
                exampleStep = id == PrototypeContent.FakeGold ? (turn ? 2 : 1)
                    : id == PrototypeContent.Lead ? (col == 0 ? 3 : 4) : 5;
                exampleCol = col;
                exampleRow = row;
                turnExample = turn;
                exampleText = tip;
                return false;
            }
            exampleText = rc.VisibleBars < rc.Round.requiredBars
                ? "금괴를 가리지 말고 2개를 보이자."
                : "바깥 C열은 같은 무게도 더 무겁다.";
            return false;
        }

        // Both starting props weigh 600g. Use the actual predicted loss, not
        // a fixed melt rate, and ask for a replacement only if it would fit.
        bool TryIceLesson(ItemInstance lead, int col, int row)
        {
            var p = rc.PreviewNow;
            if (!p.LoadChanges || p.finalKg >= p.startKg || p.theta30 <= rc.ToleranceDeg ||
                p.unstable || p.magnetUncertain || lead.durability <= 1) return false;
            int i = rc.layout.OccupantAt(col, row, 0);
            if (i < 0) return false;
            int uid = rc.layout.placed[i].uid;
            if (rc.layout.DefOf(uid)?.id != PrototypeContent.Ice || !rc.CanRestoreBalance(uid, lead.uid)) return false;
            swapIce = uid;
            exampleCol = col;
            exampleRow = row;
            exampleText = SwapCell + " 얼음을 납으로 바꾸자.";
            return true;
        }

        string SwapCell => ((char)('A' + exampleCol)).ToString() + (exampleRow + 1);

        void DeskTip(float y)
        {
            if (exampleText == null || v.drag != null && v.drag.Active) return;
            float x = Edge, width = PlateW;
            // The tip describes the next legal move. A balanced but exposed
            // stack still risks suspicion and must not get the green prompt.
            string header = swapIce != 0 ? "얼음이 녹으면   " + Kg(rc.PreviewNow.startKg) + " → " + Kg(rc.PreviewNow.finalKg)
                : exampleReady ? "3초를 버티면 " + Money(rc.Round.payoutPerBarG * rc.VisibleBars)
                : exampleStep == 0 ? "저울의 요령"
                : exampleStep + "/5  ·  " + (exampleStep == 1 ? "가짜 금괴는 " + Kg(rc.FindDef(PrototypeContent.FakeGold).massKg)
                    : exampleStep == 2 ? "금괴 두 개를 보여라"
                    : exampleStep == 3 ? "모자란 무게는 납으로"
                    : exampleStep == 4 ? "납 하나는 " + Kg(rc.FindDef(PrototypeContent.Lead).massKg) : "납이 보이면 의심받는다");
            Panel(x, y, width, 124f);
            g.Box(x + 2f, y + 12f, 4f, 100f, exampleReady ? Green : Gold, 2f);
            g.Text(header, x + 17f, y + 26f, Fit(header, width - 32f, 24f), exampleReady ? Green : Gold);
            g.Text(exampleText, x + 17f, y + 63f, Fit(exampleText, width - 32f, 29f), Ivory);
            string how = swapIce != 0 ? SwapCell + " 수정  →  가방으로"
                : exampleReady ? (rc.RewindLeft > 0 ? "흔들리면 되감기" : "이번엔 되감을 수 없다.")
                : exampleStep > 0 ? "가방에서 선택 후 칸 선택" : "접시 위 물건도 옮길 수 있다";
            g.Text(how, x + 17f, y + 100f, Fit(how, width - 32f, 23f), Muted);
        }

        // Read only what the ordinary static beam would show after this move.
        // Taking away a needed bar matters more than a good angle.
        string DropReading(MovePreview move, out Ink color)
        {
            color = Warn;
            if (move.VisibleBars < rc.VisibleBars || move.RemovedSupport)
                return "금괴 " + move.VisibleBars + "/" + rc.Round.requiredBars;
            var p = move.Preview;
            if (p.unstable || float.IsNaN(p.theta30)) return "불안정";
            if (p.magnetUncertain) return "자석 ?";
            bool near = PreviewBeam.InBand(p, rc.ToleranceDeg);
            color = near ? Green : Ivory;
            string angle = GaugeText.Magnitude(p.theta30, rc.ToleranceDeg);
            return near ? angle + " 적정" : (p.theta30 > 0f ? "보스 " : "내 쪽 ") + angle;
        }

        // A tap picks an object up. The enlarged grid is an alternative input
        // surface for the same rules as the 3D drop plane.
        void TapGrid()
        {
            DragSession d = v.drag;
            ItemDef item = d.Def;
            if (item == null) return;
            const float bw = 388f, bh = 530f, cw = 112f;
            float x = Edge, y = Math.Max(Edge + PlateH + 8f, ShelfY - bh - 56f);
            Panel(x, y, bw, bh);
            g.Text(item.displayName, x + 18f, y + 32f, Fit(item.displayName, 218f, 26f), Gold);
            Button(x + bw - 110f, y + 11f, 96f, 52f, "취소", Look.Quiet, HudAct.PutBack, size: 20f);
            int cols, rows;
            d.Footprint(out cols, out rows);
            bool clue = exampleUid != 0 && d.Def.id == rc.layout.DefOf(exampleUid).id && !d.FromPan;
            bool rotate = clue && d.Rotated != turnExample;
            bool compare = !clue && rc.Rush == null;
            // The target orientation differs between the two bars. Once the
            // turn is complete only point to the cell, even if the player
            // picked up the other identical bar first.
            string text;
            int originIndex = d.FromPan ? rc.layout.IndexOf(d.Uid) : -1;
            Cell3 origin = originIndex >= 0 ? rc.layout.placed[originIndex].cell : default;
            if (originIndex >= 0)
            {
                string at = ((char)('A' + origin.x)).ToString() + (origin.z == PlacedItem.HangLayer ? " 아래" : (origin.y + 1).ToString());
                text = swapIce != 0 && d.Uid == swapIce ? "가방으로 보낸 뒤 " + at + "에 납을 놓자."
                    : SupportsAnother(rc.layout.placed[originIndex])
                    ? at + " 이동 시 위 금괴는 가방으로"
                    : compare ? at + "에서 옮길 칸 선택  ·  목표 " + F1(rc.ToleranceDeg) + "°"
                    : at + "에서 옮길 칸 선택  ·  " + cols + "×" + rows;
            }
            else if (compare) text = cols + "×" + rows + "칸 예상  ·  목표 " + F1(rc.ToleranceDeg) + "° 이내";
            else if (!clue) text = cols + "×" + rows + "칸  ·  왼쪽 아래 모서리를 선택";
            else if (rotate) text = turnExample ? "돌리기를 눌러 가로로 눕히자." : "돌리기를 눌러 세로로 세우자.";
            else text = turnExample ? "가로 금괴를 B3에 놓자." : exampleText;
            g.Text(text, x + 18f, y + 85f, Fit(text, bw - 36f, 26f), Ivory);
            for (int col = 0; col < 3; col++)
            {
                float bx = x + 18f + col * (cw + 8f);
                g.Text(col == 0 ? "안쪽" : col == 1 ? "가운데" : "바깥쪽", bx + cw * .5f, y + 121f, 21f, Muted, HudAlign.Center);
                for (int row = 2; row >= 0; row--)
                {
                    float by = y + 141f + (2 - row) * 96f;
                    Cell3 cell;
                    string why;
                    bool can;
                    string detail = null;
                    Ink tone = Ivory;
                    if (compare)
                    {
                        can = rc.TryPreviewMove(d.Uid, col, row, d.Rotated, d.WalkDir, out var move, out why);
                        cell = move.Cell;
                        if (can) detail = DropReading(move, out tone);
                    }
                    else can = d.CanDropAt(col, row, out cell, out why);
                    bool here = can && clue && !rotate && col == exampleCol && row == exampleRow;
                    string label = ((char)('A' + col)).ToString() + (row + 1);
                    if (can && cell.z == 1) label += "  2층";
                    Button(bx, by, cw, 88f, label, here ? Look.Gold : Look.Plain, HudAct.PlaceCell,
                        can, why, col, row, size: detail == null ? 29f : 26f, detail: detail, detailColor: tone);
                    if (originIndex >= 0 && origin.z != PlacedItem.HangLayer && col == origin.x && row == origin.y)
                        g.Box(bx + 28f, by + 79f, cw - 56f, 4f, Gold, 2f);
                }
            }
            bool action = item.CanRotate || item.HasDirection;
            if (action) Button(x + 18f, y + 439f, 172f, 72f, item.CanRotate ? "돌리기" : "방향 바꾸기",
                rotate ? Look.Gold : Look.Plain, HudAct.TurnItem, size: 23f);
            Button(x + (action ? 198f : 18f), y + 439f, action ? 172f : 352f, 72f,
                d.FromPan ? "가방으로" : "내려놓기", swapIce != 0 && d.Uid == swapIce ? Look.Gold : Look.Plain, HudAct.ReturnItem, size: 22f);
        }

        string BossLine()
        {
            switch (rc.boss.id)
            {
                case Stage2Content.AppraiserId: return "놈이 놓친 소리까지, 나는 듣지.";
                case Stage2Content.CaptainId: return "귀는 속였겠지. 파도도 속여 봐.";
                case Stage2Content.ZealotId: return "바다를 건넌 밀수품은 불로 가린다.";
                case Stage2Content.DevilId: return rc.Mods.sealedTags != ItemTag.None
                    ? "네 손버릇을 장부에 적어 뒀지. 그 수는 봉인이다." : "끝까지 왔군. 되돌릴 때마다 의심은 커진다.";
                default: return "오늘 밤, 네 빚을 저울에 달겠다.";
            }
        }
    }
}
