using System;

namespace RiggedScale.Core
{
    public enum CounterTake { Guard, Watch, Excuse, Expose }

    /// <summary>
    /// Input script for -rs-capture DIR -rs-film -rs-verdict only.
    /// Wait for the actual offer, material inspection and receipt. No state or time setters.
    /// </summary>
    public sealed class CounterFilm
    {
        readonly CounterTake take;
        int since;
        public int Stage { get; private set; }
        public string Error { get; private set; }
        public bool Complete { get; private set; }
        public int Age(int frame) => frame - since;
        readonly TrickKind card;
        public CounterFilm(CounterTake take, TrickKind card = TrickKind.Lead)
        {
            this.take = take;
            this.card = take == CounterTake.Guard ? card : TrickKind.Gem;
        }

        public bool Advance(int frame, RunController r, Func<HudAct,int,int,bool> tap)
        {
            if (Complete || Error != null) return false;
            var t = r.Table;
            if (t == null) { Error = "판정 화면이 없습니다."; return false; }
            bool lens = take == CounterTake.Excuse || take == CounterTake.Expose;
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
                    if (age >= 49 && t.Claim.Spoken) pressed = tap(HudAct.TrickCard,(int)card,0);
                    break;
                case 3:
                    if (age >= 32 && t.Card.Kind == card) pressed = tap(HudAct.Bell,0,0);
                    break;
                case 4:
                    if (r.CanDistract && r.StepIndex >= 35)
                        pressed = tap(HudAct.Distract,0,0);
                    break;
                case 5:
                    if (lens)
                    {
                        if (t.Asking && age >= 128)
                            for (int i=0;i<t.OptionCount;i++)
                                if (t.Check(i).LastChance != caught)
                                {
                                    pressed = tap(HudAct.Testimony,i,0);
                                    break;
                                }
                    }
                    else if (t.CanProtect && r.StepIndex >= (card == TrickKind.Cloth ? 125 : 94))
                        pressed = tap(HudAct.Protect,0,0);
                    break;
                case 6:
                    if (lens && t.Resuming)
                    {
                        if (age >= 47 && tap(HudAct.ResumeDeal,0,0)) { since=frame; return true; }
                    }
                    else if (t.CanStop && t.Value > t.Goal && r.StepIndex >= (lens ? 231 : 201))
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
                Stage = caught && Stage == 5 ? 7 : Stage + 1;
                since = frame;
            }
            if (!pressed && age > OpeningFilm.Fps * 9)
                Error = "거래 입력을 찾을 수 없습니다. " + Stage + " / " + r.State + " / " + r.StepIndex;
            return pressed;
        }
    }
}
