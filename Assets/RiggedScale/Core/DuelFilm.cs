using System;

namespace RiggedScale.Core
{
    // A real seven-hand take, including two losses. The director requests
    // visible buttons only. Missing a cue is a failed recording, not a retake
    // from a synthetic board state.
    public sealed class DuelFilm
    {
        public const int MaxFrames = 24 * 88;
        public bool Complete { get; private set; }
        public int Hands { get; private set; }
        public int Lifts { get; private set; }
        public int Falls { get; private set; }
        public string Error { get; private set; }
        int last;
        bool lifted, fallen;

        public HudAct Next(RunController rc, int frame)
        {
            int age = frame - last;
            if (age < 3 || Complete || Error != null) return HudAct.None;
            RushRun q = rc.Rush;
            if (q == null) return age >= 27 ? HudAct.Rush : HudAct.None;
            bool lose = q.Stage == 0 && q.Attempts == 1 || q.Stage == 4 && q.Attempts == 2;
            if (rc.State == DealState.DealIntro)
            {
                lifted = fallen = false;
                // Give every first appearance time to meet the player's gaze.
                // Retries return to the pan as soon as the skip control appears.
                float hold = lose ? 1.2f : q.Stage > 0 && q.Stage < 4 ? .92f : .55f;
                if (rc.StateTime >= hold) return HudAct.Skip;
            }
            else if (rc.State == DealState.Placement && age >= 8)
            {
                if (!rc.CanRingBell(out _)) return HudAct.Assist;
                if (age >= 14) return HudAct.Bell;
            }
            else if (rc.State == DealState.Countdown)
            {
                if (!lifted && rc.LiftStep > 0) { lifted = true; Lifts++; }
                if (lose) return HudAct.None;
                if (rc.CanDistract && q.Stage == 1 && !rc.Returning && rc.StateTime > .38f) return HudAct.Distract;
                if (rc.CounterNow && rc.StepIndex >= rc.CounterStart + 7) return HudAct.Distract;
                if (rc.InGold && (rc.Defended || q.Stage == 1) && rc.StepIndex >= (rc.Hand == Sleight.One ?
                    (rc.HandStart(true) + rc.HandEnd(true)) / 2 : 82)) return HudAct.Sleight;
            }
            else if (q.Settled)
            {
                if (!fallen && rc.InFall) { fallen = true; Falls++; }
                if (q.Lost != lose || (!lose && (rc.Guard != Parry.Counter || rc.Hand != Sleight.Double)))
                {
                    Error = "한탕 결과 불일치 " + q.Stage + " " + rc.Result.outcome + " " + rc.Guard + " " + rc.Hand;
                    return HudAct.None;
                }
                if (q.Lost && rc.StateTime > RunController.FallDuration + .83f) return HudAct.Again;
                if (q.Cleared && rc.StateTime >= 2.05f)
                {
                    Complete = Hands == 7 && Lifts == 1 && Falls == 2 && q.Bank > 0;
                    if (!Complete) Error = "누락된 장면";
                    return HudAct.None;
                }
                if (!q.Cleared && !q.Lost && rc.StateTime >= 1.02f) return q.Stage == 1 ? HudAct.Bank : HudAct.Raise;
            }
            return HudAct.None;
        }

        public void Tapped(int frame, HudAct act)
        {
            last = frame;
            if (act == HudAct.Bell) Hands++;
        }
    }
}
