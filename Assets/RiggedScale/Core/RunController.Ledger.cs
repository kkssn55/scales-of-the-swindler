using System;
using System.Collections.Generic;
using System.IO;

namespace RiggedScale.Core
{
    // These are the existing terminal branches. Recording one must never change
    // whether the controller settles a debt, grants a cycle, or allows a rewind.
    public enum Fate { None, Paid, Defaulted, Caught, Free }

    public sealed partial class RunController
    {
        readonly DealOutcome[] trail;

        public DealOutcome PastDeal(int number)
        {
            return number >= 1 && number <= trail.Length ? trail[number - 1] : DealOutcome.None;
        }

        public Fate FinalFate
        {
            get
            {
                if (rules.demo) return Fate.None;
                if (EndingReached) return Fate.Free;
                if (State == DealState.RunOver) return Fate.Caught;
                if (State != DealState.ActSettlement || Settlement == null) return Fate.None;
                if (Settlement.runOver) return Fate.Defaulted;
                return RunCleared ? Fate.Paid : Fate.None;
            }
        }

        public uint Seed { get { return runSeed; } }

        // Only save a new deal, after the shop/search/settlement has committed.
        // EnterDealIntro deterministically rebuilds the pan, rolls, modifiers
        // and both RNG streams from the run seed and deal number. Never persist
        // a partly paid reward, an active timer or a solver-specific snapshot.
        const string SavePrefix = "RS1.";
        const int MaxSaveChars = 12288;

        public string SaveDeal()
        {
            if (Rush != null || State != DealState.DealIntro || DealNumber <= 1 || Summary.deals != DealNumber - 1) return "";
            using (var stream = new MemoryStream(1024))
            using (var w = new BinaryWriter(stream))
            {
                w.Write(rules.demo); w.Write(runSeed); w.Write(Cycle); w.Write((int)Job);
                w.Write(ActIndex); w.Write(RoundIndex);
                w.Write(DebtG); w.Write(Overdue); w.Write(CurseRustyAxis); w.Write(CurseShakyHand);
                w.Write(Suspicion); w.Write(Slips); w.Write(TabG); w.Write(StashG); w.Write(CashDiscardedG);
                w.Write(Streak); w.Write((int)KnownCombos); w.Write(RewindsThisDeal - rules.rewindsPerRound);
                w.Write(inspectorMask); w.Write(inspectorKnownMask); w.Write(InspectorVisits); w.Write(InspectorPasses);
                w.Write(pendingLine); w.Write(pendingKnown); w.Write(intelForDeal); w.Write(toolUses);
                w.Write(memory.counterActive); w.Write((int)memory.lastRoundTags); w.Write((int)memory.inspectTags);
                w.Write((int)memory.sealedTags); w.Write((int)memory.freedTags);
                foreach (int v in memory.usesInAct) w.Write(v);
                foreach (int v in memory.dealsInRun) w.Write(v);
                foreach (int v in memory.lastDealInRun) w.Write(v);
                foreach (int v in Summary.grades) w.Write(v);
                w.Write(Summary.wins); w.Write(Summary.deals); w.Write(Summary.points); w.Write(Summary.bestStreak);
                w.Write(Summary.bestPayoutG); w.Write(Summary.totalPayoutG); w.Write(Summary.combosFound); w.Write(Summary.swindledKg);
                for (int i = 0; i < Summary.deals; i++) w.Write((byte)trail[i]);
                w.Write(bag.cashG); w.Write(bag.NextUid); w.Write(bag.items.Count);
                foreach (var item in bag.items) WriteItem(w, item);
                // Keep existing saves byte-identical unless the next COM:ON
                // transaction actually has an outstanding player promise.
                int version = 0x424f5302;
#if RIGGEDSCALE_COMON
                if (Pledge.Due(this)) version = 0x424f5303;
#endif
                w.Write(version);
                bossHistory.Write(w);
                bossLimits.Write(w, Terms);
                w.Write(endBossWatch);
#if RIGGEDSCALE_COMON
                if (version == 0x424f5303) w.Write((byte)Pledge.Tag);
#endif
                byte[] body = stream.ToArray();
                return SavePrefix + Checksum(body).ToString("X8") + "." + Convert.ToBase64String(body);
            }
        }

        static void WriteItem(BinaryWriter w, ItemInstance item)
        {
            w.Write(item.uid); w.Write(item.data.id); w.Write(item.durability); w.Write(item.trace);
            w.Write(item.hollowed); w.Write(item.polished); w.Write(item.timer); w.Write(item.timer2);
            w.Write(item.CoreCount);
            if (item.core != null) WriteItem(w, item.core);
            if (item.core2 != null) WriteItem(w, item.core2);
        }

        // Adler-32 detects truncated/damaged local preferences. All values are
        // still validated before they can be used to rebuild the game.
        internal static uint Checksum(byte[] data)
        {
            uint a = 1, b = 0;
            foreach (byte v in data) { a = (a + v) % 65521; b = (b + a) % 65521; }
            return b * 65536 + a;
        }

        public static RunController ResumeDeal(string text, ItemDef[] catalog, BossDef[] acts, RunRules rules,
            IScaleSolver solver, int highestCycle, bool jobsUnlocked)
        {
            if (string.IsNullOrEmpty(text) || text.Length > MaxSaveChars || text.Length < SavePrefix.Length + 10
                || !text.StartsWith(SavePrefix, StringComparison.Ordinal) || text[SavePrefix.Length + 8] != '.') return null;
            try
            {
                byte[] body = Convert.FromBase64String(text.Substring(SavePrefix.Length + 9));
                if (text.Substring(SavePrefix.Length, 8) != Checksum(body).ToString("X8")) return null;
                using (var stream = new MemoryStream(body))
                using (var r = new BinaryReader(stream))
                {
                    if (r.ReadBoolean() != rules.demo) return null;
                    var rc = new RunController(catalog, acts, rules, r.ReadUInt32(), solver);
                    rc.SetCycle(Read(r, rules.demo ? 1 : Math.Min(3, highestCycle), 1));
                    rc.SetJob((JobKind)Read(r, jobsUnlocked && !rules.demo ? (int)JobKind.Arsonist : 0));
                    rc.StartRun();
                    rc.ReadDeal(r);
                    if (stream.Position < stream.Length)
                    {
                        int version = r.ReadInt32();
#if RIGGEDSCALE_COMON
                        const int latest = 0x424f5303;
#else
                        const int latest = 0x424f5302;
#endif
                        if (version < 0x424f5301 || version > latest) return null;
                        rc.bossHistory.Read(r, rc.DealNumber - 1);
                        if (version >= 0x424f5302)
                        {
                            rc.Terms = rc.bossLimits.Read(r, rc);
                            rc.endBossWatch = ReadFlag(r);
                            rc.restoredBossTerms = true;
                        }
#if RIGGEDSCALE_COMON
                        if (version == 0x424f5303)
                            rc.Pledge = BossPledge.Restore(rc, (ItemTag)r.ReadByte());
#endif
                    }
                    if (stream.Position != stream.Length) return null;
                    rc.EnterDealIntro();
                    return rc;
                }
            }
            catch (InvalidDataException) { return null; }
            catch (IOException) { return null; }
            catch (ArgumentException) { return null; }
            catch (FormatException) { return null; }
            catch (OverflowException) { return null; }
        }

        static bool ReadFlag(BinaryReader r)
        {
            byte value = r.ReadByte();
            if (value > 1) throw new InvalidDataException();
            return value != 0;
        }

        static int Read(BinaryReader r, int max = 100000000, int min = 0)
        {
            int v = r.ReadInt32();
            if (v < min || v > max) throw new InvalidDataException();
            return v;
        }

        void ReadDeal(BinaryReader r)
        {
            ActIndex = Read(r, acts.Length - 1);
            RoundIndex = Read(r, boss.rounds.Length - 1);
            int played = DealNumber - 1;
            if (played <= 0) throw new InvalidDataException();
            DebtG = Read(r); Overdue = Read(r, played);
            CurseRustyAxis = r.ReadBoolean(); CurseShakyHand = r.ReadBoolean();
            Suspicion = Read(r, 99); Slips = Read(r, played); TabG = Read(r); StashG = Read(r); CashDiscardedG = Read(r);
            Streak = Read(r, played); KnownCombos = (Combo)Read(r, (1 << Combos.Count) - 1);
            bonusRewinds = Read(r, 8);
            inspectorMask = Read(r, 63); inspectorKnownMask = Read(r, 63);
            InspectorVisits = Read(r, acts.Length); InspectorPasses = Read(r, InspectorVisits);
            pendingLine = Read(r, 5, NoLine); pendingKnown = r.ReadBoolean(); intelForDeal = Read(r, DealNumber);
            toolUses = Read(r);
            memory.counterActive = r.ReadBoolean(); memory.lastRoundTags = (ItemTag)Read(r, 31);
            memory.inspectTags = (ItemTag)Read(r, 31); memory.sealedTags = (ItemTag)Read(r, 31); memory.freedTags = (ItemTag)Read(r, 31);
            for (int i = 0; i < memory.usesInAct.Length; i++) memory.usesInAct[i] = Read(r, played);
            for (int i = 0; i < memory.dealsInRun.Length; i++) memory.dealsInRun[i] = Read(r, played);
            for (int i = 0; i < memory.lastDealInRun.Length; i++) memory.lastDealInRun[i] = Read(r, played);
            for (int i = 0; i < Summary.grades.Length; i++) Summary.grades[i] = Read(r, played);
            Summary.wins = Read(r, played); Summary.deals = Read(r, played, played); Summary.points = Read(r);
            Summary.bestStreak = Read(r, played); Summary.bestPayoutG = Read(r); Summary.totalPayoutG = Read(r);
            Summary.combosFound = Read(r, Combos.Count); Summary.swindledKg = r.ReadSingle();
            if (!(Summary.swindledKg >= 0 && Summary.swindledKg < 100000f)) throw new InvalidDataException();
            int wins = 0;
            for (int i = 0; i < played; i++)
            {
                int v = r.ReadByte();
                if (v < 1 || v > (int)DealOutcome.Success) throw new InvalidDataException();
                trail[i] = (DealOutcome)v;
                if (trail[i] == DealOutcome.Success) wins++;
            }
            if (wins != Summary.wins) throw new InvalidDataException();
            bag.cashG = Read(r); bag.NextUid = Read(r, 1000000, 1);
            int count = Read(r, rules.bagSlots);
            var ids = new HashSet<int>();
            bag.items.Clear();
            for (int i = 0; i < count; i++) bag.items.Add(ReadItem(r, ids, false));
            if (bag.Overflowing(rules)) throw new InvalidDataException();
        }

        ItemInstance ReadItem(BinaryReader r, HashSet<int> ids, bool core)
        {
            int uid = Read(r, bag.NextUid - 1, 1);
            var def = FindDef(r.ReadString());
            if (def == null || !ids.Add(uid)) throw new InvalidDataException();
            var item = new ItemInstance(uid, def)
            {
                durability = Read(r, def.maxDurability), trace = Read(r, 1000),
                hollowed = r.ReadBoolean(), polished = r.ReadBoolean(),
                timer = ReadTimer(r), timer2 = ReadTimer(r)
            };
            if (item.hollowed && !def.canHollow) throw new InvalidDataException();
            int count = Read(r, core ? 0 : item.Slots);
            for (int i = 0; i < count; i++)
                if (!item.TryInsertCore(ReadItem(r, ids, true))) throw new InvalidDataException();
            return item;
        }

        static float ReadTimer(BinaryReader r)
        {
            float t = r.ReadSingle();
            if (float.IsNaN(t) || (t >= 0 && t <= 60f)) return t;
            throw new InvalidDataException();
        }
    }
}
