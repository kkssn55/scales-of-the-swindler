using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// Timing for the optional first-deal recording. The caller supplies real
    /// on-screen presses. This sequence never sets a piece, timer or outcome.
    /// </summary>
    public sealed class OpeningFilm
    {
        public const int Fps = 24;
        public const int MaxFrames = Fps * 50;
        public int Stage { get; private set; }
        public string Error { get; private set; }
        public bool Complete { get; private set; }
        int started;

        public int Age(int frame) { return frame - started; }

        // Called after presenting each frame. Return true only for a new shot.
        public bool Advance(int frame, RunController rc, Func<HudAct, int, int, bool> tap)
        {
            if (Complete || Error != null) return false;
            bool acted = false;
            int age = Age(frame);
            switch (Stage)
            {
                case 0: if (age >= 54) acted = tap(HudAct.Enter, 0, 0); break;
                case 1:
                    if (rc.State == DealState.Placement && rc.StateTime > 0.94f)
                        acted = tap(HudAct.Grab, 1, 0);
                    break;
                case 2: if (age >= 28) acted = tap(HudAct.PlaceCell, 2, 0); break;
                case 3: if (age >= 23) acted = tap(HudAct.Grab, 2, 0); break;
                case 4: if (age >= 20) acted = tap(HudAct.TurnItem, 0, 0); break;
                case 5: if (age >= 22) acted = tap(HudAct.PlaceCell, 1, 2); break;
                case 6: if (age >= 31) acted = tap(HudAct.Bell, 0, 0); break;
                case 7:
                    if (rc.State == DealState.CollapseJudge && rc.StateTime >= 1.18f)
                    {
                        if (rc.Result.outcome != DealOutcome.Collapse) Error = "첫 거래가 무너지지 않았습니다.";
                        else acted = tap(HudAct.Rewind, 0, 0);
                    }
                    break;
                case 8:
                    if (rc.State == DealState.Placement && rc.StateTime >= 0.95f)
                        acted = tap(HudAct.Grab, 3, 0);
                    break;
                case 9: if (age >= 23) acted = tap(HudAct.PlaceCell, 0, 0); break;
                case 10: if (age >= 21) acted = tap(HudAct.Grab, 4, 0); break;
                case 11: if (age >= 22) acted = tap(HudAct.PlaceCell, 1, 0); break;
                case 12: if (age >= 35) acted = tap(HudAct.Grab, 5, 0); break;
                case 13: if (age >= 25) acted = tap(HudAct.PlaceCell, 0, 0); break;
                case 14: if (age >= 48) acted = tap(HudAct.Bell, 0, 0); break;
                case 15:
                case 16:
                    if (Stage == 15 && rc.CanDistract && rc.StepIndex >= 78)
                    {
                        tap(HudAct.Distract, 0, 0);
                        break;
                    }
                    // The same two highlighted beats as a player's taps. No direct cash or state changes.
                    if (rc.InGold && rc.StepIndex >= (Stage == 15 ? 96 : 215)) acted = tap(HudAct.Sleight, 0, 0);
                    break;
                case 17:
                    // The release timing already leaves the verdict after
                    // 2.9 s. Observe the settlement, never race the Confirm button.
                    if (rc.State == DealState.Maintenance)
                    {
                        if (rc.Result == null || rc.Result.outcome != DealOutcome.Success
                            || rc.Suspicion != 0 || rc.Result.sleightG != 30 || rc.bag.cashG != 550)
                            Error = "거래 결과가 예상과 다릅니다.";
                        else acted = true;
                    }
                    break;
                case 18: if (age >= 55 && rc.State == DealState.Maintenance) acted = tap(HudAct.Loot, 0, 0); break;
                case 19:
                    if (age >= 48 && rc.bag.cashG == 583 && rc.MaintPhase == MaintenancePhase.Open)
                    {
                        if (rc.MissingNextBars != 3) Error = "다음 주문의 부족 수량이 다릅니다.";
                        else acted = tap(HudAct.Restock, 0, 0);
                    }
                    break;
                case 20:
                    if (age >= 48 && rc.bag.cashG == 463 && rc.MissingNextBars == 0 && rc.ShopOpen)
                        Complete = true;
                    break;
            }
            if (acted) { Stage++; started = frame; }
            else if (age > 255 && Error == null) Error = "진행되지 않는 입력 " + Stage + " " + rc.State;
            return acted;
        }
    }
}
