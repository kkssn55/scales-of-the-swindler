using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>Observes a completed game tick. Never advances the game, consumes randomness or changes the bag.</summary>
    public sealed partial class VoiceDirector
    {
        public VoiceLine Current { get; private set; }
        public int Serial { get; private set; }
        public float Age { get; private set; }
        public float Remaining { get; private set; }

        // A validated, read-only index. A partial recording set must never
        // trigger the other ending or replace a narrator without a take.
        public EnglishBossPack EnglishRecordings { get; set; }

#if RIGGEDSCALE_COMON
        VoiceLine verdict;
        bool verdictStarted, verdictRecalled;

        // The frozen deal can outlive its caption. Keep the actual judgement,
        // never reclassify the result using the player's later shop actions.
        public VoiceLine VerdictFor(RunController rc) =>
            rc != null && run == rc && rc.DealNumber == deal && rc.Rush == null && !rc.InFall &&
            (rc.State == DealState.CollapseJudge || rc.State == DealState.Maintenance ||
                rc.State == DealState.ActSettlement) ? verdict : null;

        public void StartedVerdict(int serial)
        {
            if (serial == Serial && verdict != null && Current == verdict) verdictStarted = true;
        }

        public bool RecallVerdict(RunController rc, bool interrupted)
        {
            if (VerdictFor(rc) == null || Current != null || verdictRecalled ||
                (!interrupted && verdictStarted)) return false;
            verdictRecalled = Say(verdict.Id);
            return verdictRecalled;
        }
#endif

        RunController run;
        int deal;
        string who;
        DealState? state;
        CountdownPhase? phase;
        MaintenancePhase? shop;
        EndingPhase? ending;
        Parry guard;
        Sleight hand;
        bool returning, danger, sawFree, wasZoom, shopIntel, loot, turn, covered;
        int placed, bagActions, shortage, sold, notice;
        bool waitingForVerdict;
        float quiet;
        string request;
        readonly HashSet<string> seen = new HashSet<string>();
        const string Tutor = "narrator_tutorial_";
        const string End = "narrator_ending_";

        // The ledger has already committed the outcome. Only the automatic map reveal may wait.
        // The longest accepted line is 20 s. A stuck audio device must never hide the map forever.
        public static bool AutoRouteDue(float readSeconds, bool speaking) =>
            readSeconds >= 5.5f && (!speaking || readSeconds >= 26f);

        public void Cancel()
        {
            if (Current == null) return;
            Current = null;
            Remaining = Age = 0f;
            Serial++;
        }

        public void Extend(int serial, float duration)
        {
            if (serial == Serial && Current != null && Current.LimitMs == 0)
                Remaining = Math.Max(Remaining, Math.Min(duration, 20f));
        }

        void Begin(RunController rc, HudView view)
        {
            Cancel();
            run = rc;
            deal = rc.DealNumber;
#if RIGGEDSCALE_COMON
            verdict = null;
            verdictStarted = verdictRecalled = false;
#endif
            who = Dialogue.Rival(rc);
            state = null;
            phase = null;
            shop = null;
            ending = null;
            request = null;
            seen.Clear();
            sawFree = view.meta != null && view.meta.trueEndingSeen;
            quiet = 0f;
            ResetInspection();
        }

        void ResetInspection()
        {
            guard = Parry.Waiting;
            hand = Sleight.Waiting;
            danger = returning = false;
        }

        bool Say(string id, bool once = false)
        {
            VoiceLine line = Dialogue.Find(id);
            if (line == null || !line.Allowed(run.State, run.Phase)) return false;
            if (once && seen.Contains(id)) return false;
            if (once) seen.Add(id);
            Current = line;
            Serial++;
            Age = quiet = 0f;
            Remaining = line.LimitMs == 0 ? Math.Max(2.6f, .8f + .101f * line.Text.Length)
                                          : line.LimitMs * .001f;
            return true;
        }

        // A command may be processed in between two ticks. Do not infer a purchase from a click.
        public void Action(HudAct action)
        {
            if (run == null || run.DealNumber != deal) return;
            if (run.State == DealState.Placement && run.Rush != null)
            {
                if (action == HudAct.ResetRush) request = Tutor + "reset";
                else if (action == HudAct.Assist) request = "narrator_bark_more";
            }
            if (run.State == DealState.Maintenance && run.ShopOpen && !run.LootOpen)
            {
                if (action == HudAct.BuyFence && run.LastMaintAction == MaintAction.Buy && run.MaintActions != bagActions)
                    request = "fence_shop_bought";
                if (action == HudAct.Tab && run.FenceOpen) request = "fence_shop_bargain";
            }
        }

        public void Tick(HudView view, float dt)
        {
            var rc = view.rc;
            if (rc == null || view.atDoor)
            {
                Cancel();
                run = null;
                return;
            }
            if (rc != run || deal != rc.DealNumber) Begin(rc, view);
            if (view.paused || view.unfocused || view.coinBook) return;
            if (view.route || rc.InFall)
            {
                Cancel();
                request = null;
                if (rc.InFall) state = null;
                return;
            }
            if (who == null) { Cancel(); return; }
            dt = Math.Max(0f, dt);
            quiet += dt;
            if (Current != null)
            {
                Age += dt;
                Remaining -= dt;
                if (Remaining <= 0f || !Current.Allowed(rc.State, rc.Phase)) Cancel();
            }
            var previous = state;
            bool changed = previous != rc.State;
            if (changed)
            {
                // The beam settles before the ledger charges exposure and
                // surveillance. Commit may jump directly to a loss, or a fast
                // confirm may carry a valid ruling to the unopened loot.
                waitingForVerdict = rc.State == DealState.CollapseJudge ||
                    (waitingForVerdict && previous == DealState.CollapseJudge && rc.ShopOpen);
                // An introduction may finish over the empty pan. A confirmed verdict may finish
                // over the unopened loot. Neither may leak into an inspection, search or a new deal.
                bool looking = previous == DealState.DealIntro && rc.State == DealState.Placement;
                bool collecting = previous == DealState.CollapseJudge && rc.ShopOpen && Current?.Category == "judge";
                if (!looking && !collecting) Cancel();
                state = rc.State;
                phase = null;
                shop = null;
                request = null;
                quiet = 0f;
            }
            if (waitingForVerdict && rc.Result != null && rc.Result.committed)
            {
                waitingForVerdict = false;
                if (!rc.Result.busted || rc.Rush != null) Verdict();
            }
            switch (rc.State)
            {
                case DealState.DealIntro:
                    if (changed) Say(who + "_intro_" + Intro());
                    break;
                case DealState.Placement:
                    Placement(view, changed, previous == DealState.Countdown || previous == DealState.CollapseJudge);
                    break;
                case DealState.Countdown:
                    Inspection();
                    break;
                case DealState.CollapseJudge:
                    if (Current == null && rc.Rush != null && !rc.Rush.Settled && quiet > 2f)
                        Say(Tutor + "risk", true);
                    else if (Current == null && rc.Rush != null && !rc.Rush.Lost && !rc.Rush.Cleared && quiet > 1f)
                        Say(Tutor + (rc.Rush.Multiplier > 1 ? "risk" : "bank"), true);
                    break;
                case DealState.Maintenance:
                    Maintenance(view);
                    break;
                case DealState.ActSettlement:
                case DealState.RunOver:
                case DealState.TrueEnding:
                    Settlement(changed);
                    break;
            }
        }

        string Intro()
        {
            if (run.Rush != null && run.Rush.Attempts > 1) return "retry";
            if (run.RoundIndex == 0) return run.Cycle > 1 ? "again" : "first";
            if (run.IsLastRoundOfAct) return "last";
            return run.RoundIndex == 1 ? "second" : "third";
        }

        void Inspection()
        {
            if (phase != run.Phase)
            {
                phase = run.Phase;
                Cancel();
                if (phase == CountdownPhase.Inspection)
                {
                    ResetInspection();
                    string cue = run.ReadTrick ? "repeat" : (run.Table?.Now ?? run.Suspicion) >= 60 ? "wary"
                        : run.Threat == Raid.Lift ? "cloth" : "plain";
                    Say(who + "_inspect_" + cue);
                    return;
                }
            }
            if (phase != CountdownPhase.Running) return;
            string reaction = null;
            if (returning != run.Returning && run.Returning) reaction = "return";
            else if (guard != run.Guard)
            {
                if (run.Guard == Parry.Beaten) reaction = "hit";
                else if (run.Guard == Parry.Counter) reaction = "counter";
                else if (run.Guard == Parry.Safe) reaction = "safe";
            }
            else if (hand != run.Hand && (run.Hand == Sleight.Dropped || run.Hand == Sleight.Missed)) reaction = "slip";
            else if (!danger && run.CounterNow) reaction = "danger";
            guard = run.Guard;
            hand = run.Hand;
            returning = run.Returning;
            danger = run.CounterNow;
            // No stack of delayed shouts. Leave space for the heartbeat and stamp.
            if (reaction != null && (Current == null || Age >= .48f)) Say(who + "_bark_" + reaction);
        }

        void Verdict()
        {
            if (run.Rush != null)
            {
                if (run.Rush.Lost) { Say(End + (run.LossKind == Fall.Abyss ? "rushfall" : "rushlose")); return; }
                if (run.Rush.Cleared) { Say(End + "rushwin"); return; }
            }
            var r = run.Result;
            if (r == null) return;
            string cue;
            switch (r.outcome)
            {
                case DealOutcome.Success:
                    // Leave a one-off wager's counter intact. In a four-deal room,
                    // let the same boss pay up without repeating the same retort every time.
                    // Active reaction requests still key off Guard, not the spoken line.
                    cue = run.Guard == Parry.Counter
                        ? (run.Rush == null && run.DealNumber % 2 == 0 ? "success" : "counter") :
                        r.exposedCount > 0 || r.suspicionAdded > 0 || run.Guard == Parry.Beaten ||
                        run.Suspicion >= 60 ? "suspicion" : "success";
                    break;
                case DealOutcome.Collapse: cue = "collapse"; break;
                case DealOutcome.BarShortage: cue = "shortage"; break;
                case DealOutcome.Unlevel: cue = "unlevel"; break;
                case DealOutcome.Voided: cue = "voided"; break;
                case DealOutcome.Forfeit: cue = "forfeit"; break;
                default: return;
            }
            if (!Say(who + "_judge_" + cue)) return;
#if RIGGEDSCALE_COMON
            verdict = Current;
#endif
        }

        void Settlement(bool entered)
        {
            if (run.State == DealState.TrueEnding)
            {
                if (ending == run.Ending) return;
                ending = run.Ending;
                if (ending == EndingPhase.Drop) Say("devil_ending_drop");
                if (ending == EndingPhase.Blast) Cancel();
                if (ending == EndingPhase.Retreat) Say("devil_ending_retreat");
                if (ending == EndingPhase.Card)
                    Say(End + (sawFree ? "freeagain" : "free"));
                return;
            }
            if (!entered) return;
            var s = run.Settlement;
            if (run.State == DealState.RunOver)
            {
                var report = run.LastSearch;
                bool search = report != null && (report.busted || report.arrested);
                // An arrest bypasses SearchResult entirely. The inspector reads their own first
                // judgment on the second cycle. On return the narrator recalls the scene.
                if (search && report.inspector && run.Cycle == 2)
                    Say("inspector_search_" + (report.arrested ? "arrest" : "caught"));
                else Say(End + (!search ? "caught" : report.arrested ? "arrested" : "searched"));
            }
            else if (s != null && !s.demoEnd)
            {
                // The first clean repayment and first final default normally
                // use narration. Let the devil hand over or take the key when
                // his matching English part is installed. Later cycles keep
                // their own epilogues, as do early defaults and the real end.
                if (s.fullRepay && run.Cycle == 1 && EnglishRecordings != null)
                {
                    string close = s.runOver ? "devil_ending_collect" :
                        run.FinalFate == Fate.Paid ? "devil_ending_release" : null;
                    if (close != null && EnglishRecordings.Find(Dialogue.Find(close)) != null && Say(close)) return;
                }
                if (s.runOver)
                    Say(!s.fullRepay ? End + "defaulted" : run.Cycle > 1 ? "devil_ending_collect" : End + "finaldebt");
                else if (run.FinalFate == Fate.Paid)
                    Say(run.Cycle >= 3 ? End + "paidthird" : run.Cycle == 2 ? End + "paidagain" :
                        run.Overdue > 0 ? "devil_ending_release" : End + "paid");
                else if (!s.paid) Say(End + (s.overdueCount == 1 ? "late1" : "late2"));
                else Say(End + "act" + s.actNumber);
            }
        }
    }
}
