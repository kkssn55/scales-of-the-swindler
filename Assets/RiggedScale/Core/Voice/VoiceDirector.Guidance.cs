namespace RiggedScale.Core
{
    public sealed partial class VoiceDirector
    {
        int lastMove, lastBars, selection;
        bool hasTouched, wasWrong;

        void Placement(HudView v, bool entered, bool rewind)
        {
            // The counter is already stocked. The old B1/cloth tutorial contradicts the live offer.
            if (run.Table != null) { request = null; return; }
            var pan = run.layout.placed;
            int n = pan.Count;
            bool zoom = v.panZoom;
            bool held = v.drag != null && v.drag.Active;
            bool rotated = held && v.drag.Rotated;
            if (entered)
            {
                placed = n;
                turn = rotated;
                wasZoom = zoom;
                lastMove = -1;
                hasTouched = covered = wasWrong = false;
                if (rewind)
                {
                    bool guided = deal == 1 && run.Cycle == 1;
                    if (!guided || !Say(run.ClothStripped ? Tutor + "caught" : Tutor + "rewind", true))
                        Say("narrator_bark_rewind");
                }
                return;
            }
            if (request != null)
            {
                Say(request, true);
                request = null;
                return;
            }
            // Only the first, unmodified contract uses fixed placement advice.
            if (run.Rush != null)
            {
                if (Current != null || quiet < 1.4f || held) return;
                if (run.Rush.Stage == 0 && n < 5 && Say(Tutor + "rush", true)) return;
                if (run.Rush.Stage > 0 && run.Rush.Bank > 0 && Say(End + "rushsave", true)) return;
                if (quiet > 8f && run.Rush.Hint(run.layout) != null && n < 5) Say(Tutor + "assist", true);
                return;
            }
            if (deal != 1 || run.Job != JobKind.None || run.Round.requiredBars != 2)
            {
                if (Current == null && !held && n == 0 && quiet > 1.6f)
                {
                    if (deal == 2) Say(Tutor + "second", true);
                    else if (run.RoundIndex == 0 && run.Cycle == 1) Say(Tutor + "next", true);
                }
                if (Current == null && n > 0 && quiet > 3f && run.TraceSumNow >= run.boss.traceUncoverAt)
                    Say(Tutor + "marks", true);
                return;
            }

            bool bar1 = false, bar2 = false, first = false, second = false, cloth = false, evidence = false;
            int lead = 0, bars = 0, stamp = 0, barStamp = 0;
            foreach (var p in pan)
            {
                var d = run.layout.DefOf(p.uid);
                if (d == null || p.onBossPan) continue;
                int location = unchecked(p.uid * 23 + p.cell.x * 6 + p.cell.y * 2 + (p.rotated ? 1 : 0));
                stamp = unchecked(stamp * 31 + location);
                if (d.id == PrototypeContent.FakeGold)
                {
                    barStamp = unchecked(barStamp * 31 + location);
                    bars++;
                    bar1 |= p.cell.x == 2 && p.cell.y == 0 && !p.rotated;
                    bar2 |= p.cell.x == 1 && p.cell.y == 2 && p.rotated;
                }
                if (d.id == PrototypeContent.Lead)
                {
                    lead++;
                    first |= p.cell.x == 0 && p.cell.y == 0;
                    second |= p.cell.x == 1 && p.cell.y == 0;
                    if (!run.layout.IsCovered(p.cell.x, p.cell.y)) evidence = true;
                }
                cloth |= d.IsCover;
            }
            bool moved = lastMove != -1 && n == placed && lastMove != stamp;
            bool barMoved = moved && lastBars != barStamp;
            bool modified = placed != n || moved || turn != rotated;
            bool newCover = cloth && !covered;
            bool zoomed = zoom && !wasZoom;
            bool wrong = held && rotated && n == 0 && run.layout.DefOf(v.drag.Uid)?.id == PrototypeContent.FakeGold;
            bool turnedWrong = wrong && !wasWrong;
            lastMove = stamp;
            lastBars = barStamp;
            wasWrong = wrong;
            wasZoom = zoom;
            turn = rotated;
            covered = cloth;
            placed = n;
            hasTouched |= held || modified;
            if (modified) quiet = 0f;
            if (turnedWrong) { Say(Tutor + "wrong", true); return; }
            if (wrong) return;
            // A suggestion for a completed move must not be heard over the next one.
            if (modified && Current != null && Current.Category == "tutorial") Cancel();
            // The rewind button can lead straight to a covered ice cube.
            // The instruction about moving a bar only fits a bar.
            int heldIndex = held ? run.layout.IndexOf(v.drag.Uid) : -1;
            if (heldIndex >= 0)
            {
                var item = pan[heldIndex];
                var def = run.layout.DefOf(item.uid);
                string tip = def?.id == PrototypeContent.FakeGold ? Tutor + "move"
                    : def != null && !def.IsCover && run.layout.IsCovered(item.cell.x, item.cell.y)
                        ? Tutor + "hidden" : null;
                if (Current != null && Current.Category == "tutorial" && Current.Id != tip) Cancel();
                if (tip != null) Say(tip, true);
                return;
            }
            if (zoomed && held && bars > 0 && !bar2 && Current == null && Say(Tutor + "rear", true)) return;
            if (barMoved && Say(Tutor + "move", true)) return;
            if (newCover && evidence && Say(Tutor + "uncovered", true)) return;
            if (Current != null)
            {
                if (Current.Category != "intro" || n == 0) return;
                Cancel();
            }
            if (quiet < .32f) return;
            bool canRing = bars >= 2 && run.CanRingBell(out _);
            if (canRing && held) return;
            var inspection = canRing ? run.InspectionAtBell : default;
            if (inspection.Voids || inspection.ForcedLift)
            {
                Say(Tutor + "marks", true);
                return;
            }
            if (canRing && !evidence && v.lockLevel >= LockOn.Locked)
            {
                // "ready" explicitly tells the player to stop a hand lifting the cloth.
                if (Say(Tutor + (inspection.Threat == Raid.Lift ? "ready" : "shaky"), true)) return;
                if (quiet > 2.6f && Say(Tutor + "wait", true)) return;
                if (quiet > 5f && Say(Tutor + "shaky", true)) return;
                if (quiet > 7f) Say("narrator_bark_steady", true);
            }
            else if (n == 0)
            {
                if (!hasTouched && Say(Tutor + "welcome", true)) return;
                if (!held || !rotated) Say(Tutor + "vertical", true);
            }
            else if (bar1 && !bar2 && bars == 1) Say(Tutor + "turn", true);
            else if (bar1 && bar2 && !first && lead < 2 && run.layout.OccupantAt(0, 0, 0) < 0) Say(Tutor + "lead1", true);
            else if (bar1 && bar2 && first && !second && lead == 1 && run.layout.OccupantAt(1, 0, 0) < 0) Say(Tutor + "lead2", true);
            else if (first && second && !cloth) Say(Tutor + "cloth", true);
            else if (evidence && lead >= 2) Say(Tutor + "uncovered", true);
            else if (cloth && quiet >= 3f) Say(Tutor + "hidden", true);
            else if (zoom && quiet >= 2f) Say(Tutor + "focus", true);
        }

        void Maintenance(HudView v)
        {
            bool entering = shop != run.MaintPhase;
            shop = run.MaintPhase;
            if (entering)
            {
                if (Current?.Category != "judge" || !run.ShopOpen) Cancel();
                request = null;
                quiet = 0f;
            }
            if (!run.ShopOpen)
            {
                if (shop == MaintenancePhase.Tidy)
                {
                    if (entering)
                        Say("inspector_search_" + (run.InspectorSearch ? "tidy" :
                            run.TidyLine == RunController.NoLine ? "blind" : "full"));
                    else if (run.StateTime + 1f >= run.rules.searchTidySec && Current == null)
                        Say("inspector_bark_open", true);
                    else if (run.StateTime + 3.5f >= run.rules.searchTidySec && Current == null)
                        Say("inspector_search_warning", true);
                    else if (Current == null && run.StateTime > 1f && v.selected > 0)
                        Say("inspector_bark_move", true);
                }
                else if (entering && run.LastSearch != null)
                {
                    var rep = run.LastSearch;
                    string which = rep.inspector ? rep.passed ? "clear" : "seizure" :
                        rep.passed ? "empty" : "quiet";
                    Say("inspector_search_" + which);
                }
                else if (Current == null && quiet > 2f) Say("inspector_bark_done", true);
                return;
            }
            int missing = run.MissingNextBars;
            int soldNow = 0;
            if (run.FenceOpen) foreach (FenceSlot item in run.fenceSlots) if (item.sold) soldNow++;
            bool newIntel = !entering && !shopIntel && run.IntelBought;
            bool restocked = !entering && shortage > 0 && missing == 0;
            bool justSold = !entering && soldNow > sold;
            bool pickedLoot = !entering && loot && !run.LootOpen;
            bool changed = !entering && (bagActions != run.MaintActions || v.selected != selection);
            bool newNotice = run.InspectorKnownMask != 0 && (entering || notice != run.InspectorKnownMask);
            shopIntel = run.IntelBought;
            shortage = missing;
            bagActions = run.MaintActions;
            notice = run.InspectorKnownMask;
            sold = soldNow;
            selection = v.selected;
            loot = run.LootOpen;
            if (changed) quiet = 0f;
            if (loot)
            {
                if (Current == null && deal == 1) Say(Tutor + "reward", true);
                return;
            }
            if (pickedLoot) Cancel();
            if (newIntel && run.Intel != null)
            {
                var intel = run.Intel;
                string kind = intel.inspectorMask != 0 ? "inspector" : intel.searchLine >= 0 ? "search" :
                    intel.counter != CounterKind.None ? "counter" : intel.env == EnvKind.Basement ? "tram" :
                    intel.env == EnvKind.Ship ? "wave" : "bought";
                Say("broker_shop_" + kind);
                return;
            }
            if (restocked && deal <= 2) { Say(Tutor + "stocked", true); return; }
            if (justSold)
            {
                request = null;
                if (run.TabG > 0) Say("fence_shop_tab", true);
                else if (!Say("fence_shop_bought", true)) Say("fence_bark_sold", true);
                return;
            }
            if (request != null) { Say(request, true); request = null; return; }
            if (newNotice && run.InspectorDueThisAct)
                { Say("inspector_search_" + (shopIntel ? "known" : "notice"), true); return; }
            if (Current != null) return;
            if (missing > 0 && (deal == 1 || run.WaitingForStock) && Say(Tutor + "shortage", true)) return;
            if (quiet < 1f && !entering && !pickedLoot) return;
            if (run.IntelOffered && !shopIntel)
            {
                if (Say("broker_shop_" + (run.ActIndex == 0 ? "hello" : "again"), true)) return;
                if (quiet > 3f && run.InspectorKnownMask != 0 && Say("broker_bark_quiet", true)) return;
                if (quiet > 6f && Say("broker_bark_look", true)) return;
            }
            if (run.FenceOpen)
            {
                if (Say("fence_shop_" + (run.ActIndex == 0 ? "hello" : "again"), true)) return;
                if (run.bag.SlotsUsed(run.rules) >= run.rules.bagSlots && Say("fence_shop_full", true)) return;
                if (run.IsLastAct && run.TabG > 0 && Say("fence_shop_late", true)) return;
                if (quiet > 3.5f)
                    foreach (var slot in run.fenceSlots)
                        if (slot.contraband && !slot.sold && Say("fence_shop_contraband", true)) return;
                if (quiet > 6f) Say("fence_bark_sale", true);
            }
            if (run.Result != null && run.Result.newBossCoin && Say(Tutor + "firstcoin", true)) return;
            if (deal == 1 && v.canReplay && quiet > 5f) Say(Tutor + "replay", true);
        }
    }
}
