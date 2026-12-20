using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>플레이어 접시의 배치와 점유 규칙 (명세 1.3, 3.4).</summary>
    public sealed class PanLayout
    {
        public readonly List<PlacedItem> placed = new List<PlacedItem>();
        readonly Bag bag;
        readonly RunRules rules;

        /// <summary>성화가 켜진 거래: 연막 향이 아무것도 가리지 못한다.</summary>
        public bool SmokeDisabled;

        public PanLayout(Bag bag, RunRules rules)
        {
            this.bag = bag;
            this.rules = rules;
        }

        public ItemDef DefOf(int uid)
        {
            if (Bag.IsCashUid(uid)) return Bag.CashSackDef;
            ItemInstance inst = bag.Find(uid);
            return inst != null ? inst.data : null;
        }

        /// <summary>점유 칸 수 (열, 행). 금괴 세로 (1,2), 가로 (2,1).</summary>
        public static void Footprint(ItemDef def, bool rotated, out int cols, out int rows)
        {
            cols = rotated ? def.panSize.y : def.panSize.x;
            rows = rotated ? def.panSize.x : def.panSize.y;
        }

        public int IndexOf(int uid)
        {
            for (int i = 0; i < placed.Count; i++) if (placed[i].uid == uid) return i;
            return -1;
        }

        public bool IsPlaced(int uid) { return IndexOf(uid) >= 0; }

        public bool IsCovered(int col, int row)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                ItemDef d = DefOf(placed[i].uid);
                if (d == null || !d.IsCover) continue;
                Cell3 a = placed[i].cell;
                if (col >= a.x && col < a.x + d.coverSize.x && row >= a.y && row < a.y + d.coverSize.y) return true;
            }
            return false;
        }

        /// <summary>연막 향이 가리는 칸인가: 향 자신과 주변 8칸. 성화가 켜져 있으면 가리지 못한다.</summary>
        public bool IsSmoked(int col, int row)
        {
            if (SmokeDisabled) return false;
            for (int i = 0; i < placed.Count; i++)
            {
                ItemDef d = DefOf(placed[i].uid);
                if (d == null || d.smokeRadius <= 0 || placed[i].cell.z != 0) continue;
                Cell3 a = placed[i].cell;
                if (System.Math.Abs(col - a.x) <= d.smokeRadius && System.Math.Abs(row - a.y) <= d.smokeRadius) return true;
            }
            return false;
        }

        /// <summary>그 칸, 그 층을 차지한 배치의 번호. 없으면 -1. 천은 칸을 차지하지 않는다. 대형 틀은 두 층을 다 차지한다.</summary>
        public int OccupantAt(int col, int row, int layer)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                PlacedItem p = placed[i];
                ItemDef d = DefOf(p.uid);
                if (d == null || d.IsCover || p.cell.z == PlacedItem.HangLayer) continue;
                if (p.cell.z != layer && !(d.tall && p.cell.z == 0 && layer == 1)) continue;
                int cols, rows;
                Footprint(d, p.rotated, out cols, out rows);
                if (col >= p.cell.x && col < p.cell.x + cols && row >= p.cell.y && row < p.cell.y + rows) return i;
            }
            return -1;
        }

        /// <summary>놓을 수 있으면 층까지 정한 칸을 돌려준다. 1층이 비면 1층, 금괴는 금괴 위 2층까지.</summary>
        public bool CanPlace(int uid, int col, int row, bool rotated, out Cell3 cell, out string reason)
        {
            cell = new Cell3(col, row, 0);
            ItemDef def = DefOf(uid);
            if (def == null) { reason = "가방에 없는 소품"; return false; }
            if (IsPlaced(uid)) { reason = "이미 저울에 있다"; return false; }
            if (Bag.IsCashUid(uid) && bag.CashSackG(Bag.CashSackIndex(uid), rules) <= 0)
            {
                reason = "빈 현금 자루"; return false;
            }
            if (!def.placeable) { reason = "접시에 올릴 수 없는 도구다"; return false; }

            if (def.kind == ItemKind.UnderWeight)
            {
                // 밑걸이 추: 접시 밑 고리에 건다. 열만 고르고 칸은 차지하지 않는다. 접시당 1개
                if (col < 0 || col >= ScaleGeometry.Columns) { reason = "격자 밖"; return false; }
                for (int i = 0; i < placed.Count; i++)
                    if (placed[i].cell.z == PlacedItem.HangLayer) { reason = "고리에는 추를 하나만 건다"; return false; }
                cell = new Cell3(col, 1, PlacedItem.HangLayer);
                reason = null;
                return true;
            }

            if (def.IsCover)
            {
                if (col < 0 || row < 0 || col + def.coverSize.x > ScaleGeometry.Columns || row + def.coverSize.y > ScaleGeometry.Rows)
                { reason = "격자 밖"; return false; }
                for (int c = col; c < col + def.coverSize.x; c++)
                    for (int r = row; r < row + def.coverSize.y; r++)
                        if (OccupantAt(c, r, 1) >= 0) { reason = "2층 금괴 위에는 천을 덮을 수 없다"; return false; }
                reason = null;
                return true;
            }

            int cols, rows;
            Footprint(def, rotated, out cols, out rows);
            if (col < 0 || row < 0 || col + cols > ScaleGeometry.Columns || row + rows > ScaleGeometry.Rows)
            { reason = "격자 밖"; return false; }

            bool layer0Free = true;
            for (int c = col; c < col + cols; c++)
                for (int r = row; r < row + rows; r++)
                    if (OccupantAt(c, r, 0) >= 0) layer0Free = false;
            if (layer0Free)
            {
                if (def.tall)
                {
                    // 두 층을 다 차지하므로 천이나 융단이 덮은 칸에는 놓을 수 없다
                    for (int c = col; c < col + cols; c++)
                        for (int r = row; r < row + rows; r++)
                            if (IsCovered(c, r)) { reason = "천이 덮은 칸에는 놓을 수 없다"; return false; }
                }
                reason = null;
                return true;
            }

            if (!def.allowLayer2) { reason = "점유된 칸"; return false; }
            for (int c = col; c < col + cols; c++)
            {
                for (int r = row; r < row + rows; r++)
                {
                    int below = OccupantAt(c, r, 0);
                    if (below < 0 || !DefOf(placed[below].uid).supportsLayer2)
                    { reason = "2층은 아래 두 칸이 모두 금괴여야 한다"; return false; }
                    if (OccupantAt(c, r, 1) >= 0) { reason = "점유된 칸"; return false; }
                    if (IsCovered(c, r)) { reason = "천이 덮은 칸 위에는 올릴 수 없다"; return false; }
                }
            }
            cell = new Cell3(col, row, 1);
            reason = null;
            return true;
        }

        public bool TryPlace(int uid, int col, int row, bool rotated, int walkDir, out string reason)
        {
            Cell3 cell;
            if (!CanPlace(uid, col, row, rotated, out cell, out reason)) return false;
            placed.Add(new PlacedItem
            {
                uid = uid, onBossPan = false, cell = cell, rotated = rotated,
                walkDir = (sbyte)(walkDir < 0 ? -1 : 1)
            });
            return true;
        }

        /// <summary>소품을 뺀다. 1층 금괴를 빼면 그 위에 얹힌 2층 금괴도 함께 뺀다. 빠진 개수를 돌려준다.</summary>
        public int Remove(int uid)
        {
            int index = IndexOf(uid);
            if (index < 0) return 0;
            PlacedItem p = placed[index];
            ItemDef d = DefOf(uid);
            int removed = 1;
            if (d != null && !d.IsCover && p.cell.z == 0)
            {
                int cols, rows;
                Footprint(d, p.rotated, out cols, out rows);
                for (int c = p.cell.x; c < p.cell.x + cols; c++)
                {
                    for (int r = p.cell.y; r < p.cell.y + rows; r++)
                    {
                        int above = OccupantAt(c, r, 1);
                        if (above < 0 || placed[above].uid == uid) continue;        // 대형 틀은 2층도 자기 자신이다
                        placed.RemoveAt(above);
                        removed++;
                        index = IndexOf(uid);
                    }
                }
            }
            placed.RemoveAt(index);
            return removed;
        }

        public void Clear() { placed.Clear(); }

        /// <summary>
        /// 천 밖에 보이는 금괴 수. 한 칸이라도 덮이거나 연막에 들면 세지 않는다.
        /// 천이 벗겨졌으면 천 아래 금괴도 센다 (연막은 그대로다). 대형 틀은 2개로 센다.
        /// </summary>
        public int VisibleBarCount(bool clothStripped)
        {
            int n = 0;
            for (int i = 0; i < placed.Count; i++)
                if (IsVisibleBar(i, clothStripped)) n += DefOf(placed[i].uid).Bars;
            return n;
        }

        public bool IsVisibleBar(int index, bool clothStripped)
        {
            PlacedItem p = placed[index];
            ItemDef d = DefOf(p.uid);
            if (d == null || d.Bars <= 0) return false;
            int cols, rows;
            Footprint(d, p.rotated, out cols, out rows);
            for (int c = p.cell.x; c < p.cell.x + cols; c++)
                for (int r = p.cell.y; r < p.cell.y + rows; r++)
                    if ((!clothStripped && IsCovered(c, r)) || IsSmoked(c, r)) return false;
            return true;
        }

        /// <summary>저울 위 흔적 합. 폭주한 달팽이의 점액과 초중량 납탄에 눌린 접시는 이 거래에만 +1씩이다.</summary>
        public int TraceSum()
        {
            int sum = 0;
            for (int i = 0; i < placed.Count; i++)
            {
                ItemInstance inst = bag.Find(placed[i].uid);
                if (inst == null) continue;
                sum += inst.TraceTotal;
                if (inst.PartRampage) sum += inst.data.rampageTraceAdd;
                if (inst.core != null && inst.core.PartRampage) sum += inst.core.data.rampageTraceAdd;
                if (inst.core2 != null && inst.core2.PartRampage) sum += inst.core2.data.rampageTraceAdd;
            }
            return sum;
        }

        /// <summary>저울에 올린 밀수품이 있는가 (속에 숨긴 것 포함).</summary>
        public bool HasContraband()
        {
            for (int i = 0; i < placed.Count; i++)
            {
                ItemInstance inst = bag.Find(placed[i].uid);
                if (inst != null && inst.IsContraband) return true;
            }
            return false;
        }

        /// <summary>저울에 올린 소품의 태그 합집합. 빈 금괴 틀은 태그가 없다.</summary>
        public ItemTag TagsOnScale()
        {
            ItemTag tags = ItemTag.None;
            for (int i = 0; i < placed.Count; i++)
            {
                ItemInstance inst = bag.Find(placed[i].uid);
                if (inst != null) tags |= inst.Tags;
            }
            return tags;
        }

        public PlacedItem[] Snapshot() { return placed.ToArray(); }

        public void Restore(PlacedItem[] snapshot)
        {
            placed.Clear();
            placed.AddRange(snapshot);
        }
    }

    /// <summary>그리드 스냅 (명세 3.4). 칸 경계를 20% 넘어야 칸이 바뀐다.</summary>
    public sealed class GridSnapper
    {
        int curCol = -1;
        int curRow = -1;

        public void Reset() { curCol = -1; curRow = -1; }

        /// <summary>접시 로컬 좌표 (x: 바깥쪽, z: 보스 쪽)를 왼쪽 아래 기준 칸으로 바꾼다.</summary>
        public void Snap(float localX, float localZ, int cols, int rows, out int col, out int row)
        {
            col = Axis(localX, cols, ScaleGeometry.Columns, ref curCol);
            row = Axis(localZ, rows, ScaleGeometry.Rows, ref curRow);
        }

        static int Axis(float local, int span, int count, ref int current)
        {
            float u = local / ScaleGeometry.CellSize - (span - 1) * 0.5f + 1f;
            int max = count - span;
            int target = (int)System.Math.Round(u);
            if (target < 0) target = 0;
            if (target > max) target = max;
            if (current < 0 || current > max) { current = target; return current; }
            float hysteresis = ScaleGeometry.SnapHysteresis / ScaleGeometry.CellSize;
            if (System.Math.Abs(u - current) > 0.5f + hysteresis) current = target;
            return current;
        }
    }
}
