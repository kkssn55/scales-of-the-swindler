using System;

namespace RiggedScale.Core
{
    /// <summary>Five single deals. A new table receives only the stakes, never campaign inventory or debt.</summary>
    public sealed class RushRun
    {
        public const int Last = 4;
        public const int CounterG = 40;
        public int Stage { get; private set; }
        public int Bank { get; private set; }
        public int Pot { get; private set; }
        public int Multiplier { get; private set; } = 1;
        public int Earned { get; private set; }
        public int LostG { get; private set; }
        public bool Lost { get; private set; }
        public bool Settled { get; private set; }
        public bool Cleared { get { return Settled && !Lost && Stage == Last; } }
        public int Total { get { return Bank + Pot; } }
        public int Attempts { get; private set; } = 1;
        public int Counters { get; private set; }
        internal bool Initialized { get; private set; }

        internal void Settle(DealResult r, Parry guard)
        {
            if (Settled) return;
            Settled = true;
            Lost = r.busted || r.outcome != DealOutcome.Success;
            if (Lost) { LostG = Pot; Pot = 0; return; }
            if (guard == Parry.Counter) Counters++;
            Earned = (r.payoutG + (guard == Parry.Counter ? CounterG : 0)) * Multiplier;
            Pot += Earned;
            if (Cleared) { Bank += Pot; Pot = 0; }
        }

        public RushRun Next(bool raise)
        {
            if (!Settled || Cleared) return null;
            return new RushRun
            {
                Stage = Lost ? Stage : Stage + 1,
                Bank = Bank + (raise ? 0 : Pot),
                Pot = raise ? Pot : 0,
                Multiplier = raise && !Lost ? Multiplier * 2 : 1,
                Attempts = Attempts + (Lost ? 1 : 0), Counters = Counters
            };
        }

        const string Bar = PrototypeContent.FakeGold, Lead = PrototypeContent.Lead,
            Weight = Stage2Items.HollowWeight, Cloth = PrototypeContent.Cloth;
        struct Move
        {
            internal readonly string id;
            internal readonly int x, y;
            internal readonly bool horizontal, filled;
            internal Move(string pos, string id = Bar, bool filled = true)
            {
                x = pos[0] - 'A'; y = pos[1] - '1'; horizontal = pos.Length > 2;
                this.id = id; this.filled = filled;
            }
        }

        // Same definitions, grid, collision checks, cores and moving environments
        // as the first contract in each chapter. '-' means horizontal.
        static readonly Move[][] Hands = {
            new[] { new Move("C1", Bar, false), new Move("B3-", Bar, false),
                new Move("A1", Lead, false), new Move("B1", Lead, false), new Move("A1", Cloth, false) },
            new[] { new Move("A1", Bar, false), new Move("B1-"), new Move("B2-"), new Move("A3", Weight) },
            new[] { new Move("B1"), new Move("C1"), new Move("B1"), new Move("C1") },
            new[] { new Move("A1"), new Move("B1"), new Move("C1"), new Move("A1"), new Move("C3", Weight) },
            new[] { new Move("A1"), new Move("B1-"), new Move("B2-"), new Move("B1"), new Move("C1"), new Move("B3", Weight) }
        };
        Move[] Plan { get { return Hands[Stage]; } }
        int Prefill { get { return Stage >= 3 ? 3 : 2; } }
        int[] uids;
        internal void Load(Bag bag, RunController rc)
        {
            if (uids != null) throw new InvalidOperationException("A table can be played only once.");
            bag.items.Clear();
            bag.cashG = 0;
            uids = new int[Plan.Length];
            for (int i = 0; i < Plan.Length; i++)
            {
                var piece = bag.Add(rc.FindDef(Plan[i].id));
                uids[i] = piece.uid;
                if (!Plan[i].filled) continue;
                var core = bag.Add(rc.FindDef(Lead));
                if (!piece.TryInsertCore(core)) throw new InvalidOperationException("Cannot fill " + piece.data.id);
                bag.Remove(core.uid);
            }
        }

        // Return -2 for a modified layout. The player must explicitly reset it.
        int NextMove(PanLayout layout)
        {
            int next = -1;
            for (int i = 0; i < Plan.Length; i++)
            {
                int at = layout.IndexOf(uids[i]);
                if (at < 0) { if (next < 0) next = i; continue; }
                PlacedItem p = layout.placed[at];
                Move m = Plan[i];
                if (m.x != p.cell.x || m.y != p.cell.y || m.horizontal != p.rotated) return -2;
            }
            return next;
        }
        public string Hint(PanLayout layout)
        {
            int n = NextMove(layout);
            if (n == -2) return "추천 배치로 복구";
            if (n == -1) return "";
            Move m = Plan[n];
            string name = m.id == Cloth ? "천" : m.id == Lead ? "납" : m.id == Weight ? "추" : "금괴";
            return name + "  →  " + (char)('A' + m.x) + (m.y + 1);
        }
        internal bool Assist(RunController rc, bool reset)
        {
            int n = NextMove(rc.layout);
            if (n == -1 && !reset) return false;
            if (n == -2 || reset)
            {
                var before = rc.layout.Snapshot();
                rc.layout.Clear();
                for (int i = 0; i < Prefill; i++)
                {
                    if (Place(rc, i)) continue;
                    rc.layout.Restore(before);
                    rc.RecomputePreview();
                    return false;
                }
                Initialized = true;
                return true;
            }
            return Place(rc, n);
        }
        bool Place(RunController rc, int i)
        {
            Move m = Plan[i];
            return rc.TryPlace(uids[i], m.x, m.y, m.horizontal, 1, out _);
        }
    }

    public sealed partial class RunController
    {
        public RushRun Rush { get; private set; }
        public void StartRush(RushRun table)
        {
            Rush = table ?? throw new ArgumentNullException(nameof(table));
            DuelsEnabled = true;
            StartRun();
        }
        public bool AssistRush()
        {
            return Rush != null && State == DealState.Placement && Rush.Assist(this, false);
        }
        public bool ResetRushLayout()
        {
            return Rush != null && State == DealState.Placement && Rush.Assist(this, true);
        }
    }
}
