using System;

namespace RiggedScale.Core
{
    public enum CounterTake { Guard, Watch, Excuse, Expose }

    /// <summary>
    /// Input script for -rs-capture DIR -rs-film -rs-verdict only.
    /// Wait for the actual offer, noise and receipt. No state or time setters.
    /// </summary>
    public sealed class CounterFilm
    {
        readonly CounterTake take;
        int since;
        public int Stage { get; private set; }
        public string Error { get; private set; }
        public bool Complete { get; private set; }
        public int Age(int frame) => frame - since;
        public CounterFilm(CounterTake take) { this.take = take; }

        public bool Advance(int frame, RunController r, Func<HudAct,int,int,bool> tap)
        {
            if (Complete || Error != null) return false;
            var t = r.Table;
            if (t == null) { Error = "판정 화면이 없습니다."; return false; }
            bool escape = take == CounterTake.Excuse || take == CounterTake.Expose;
            bool caught = take == CounterTake.Expose;
            int age = Age(frame);
            bool pressed = false;
            switch (Stage)
            {
                case 0:
                    if (age >= 29) pressed = tap(HudAct.Enter,0,0);
                    break;
                case 1:
                    if (r.State == DealState.Placement && r.StateTime >= 2.5f)
                        pressed = tap(HudAct.Testimony,take == CounterTake.Watch ? 2 : 0,0);
                    break;
                case 2:
                    if (age >= 49 && t.Claim.Spoken) pressed = tap(HudAct.TrickCard,(int)Animal.Frog,0);
                    break;
                case 3:
                    if (age >= 32 && t.Card.Kind == Animal.Frog) pressed = tap(HudAct.Bell,0,0);
                    break;
                case 4:
                    if (escape)
                    {
                        if (t.Asking && age >= 130)
                            pressed = tap(HudAct.Testimony,caught ? 1 : 0,0);
                    }
                    else if (t.Noise.Sounds > 0 && r.StepIndex >= 118)
                        pressed = tap(HudAct.Muffle,(int)Mask.Cough,0);
                    break;
                case 5:
                    if (escape)
                    {
                        if (t.Resuming && age >= 47) pressed = tap(HudAct.ResumeDeal,0,0);
                    }
                    else if (r.StepIndex >= 168 && t.Noise.Used(Mask.Cough))
                        pressed = tap(HudAct.Muffle,(int)Mask.Lid,0);
                    break;
                case 6:
                    if (t.CanStop && t.Value > t.Goal && r.StepIndex >= (escape ? 248 : 193))
                        pressed = tap(HudAct.StopScale,0,0);
                    break;
                case 7:
                    if (r.State == DealState.CollapseJudge && age >= 98)
                    {
                        var stamp = caught ? InspectionStamp.Expose :
                            take == CounterTake.Watch ? InspectionStamp.Watch : InspectionStamp.Pass;
                        if (t.Stamp != stamp || r.Result.busted != caught || (!caught && r.Result.payoutG <= t.Goal))
                            Error = "정산 결과가 예상과 다릅니다.";
                        else pressed = tap(HudAct.Confirm,0,0);
                    }
                    break;
                case 8:
                    if (caught ? age > 65 && r.FinalFate == Fate.Caught :
                        age > 32 && r.State == DealState.Maintenance) Complete = true;
                    break;
            }
            if (pressed)
            {
                Stage = caught && Stage == 4 ? 7 : Stage + 1;
                since = frame;
            }
            if (!pressed && age > OpeningFilm.Fps * 9)
                Error = "거래 입력을 찾을 수 없습니다. " + Stage + " / " + r.State + " / " + r.StepIndex;
            return pressed;
        }
    }
}
