using System;

namespace RiggedScale.Core
{
    // One decision and one set of observations. The offline edition only chooses
    // authored testimony. The contest edition supplies observations from a reply.
    public sealed partial class CounterTable
    {
        public const int ReliefTo = 50;
        public const double ReplySeconds = Reaction.Deadline;

        public bool Spent { get; internal set; }
        public bool Asking { get; private set; }
        public bool Resuming { get; private set; }
        public bool Rejected { get; private set; }
        public bool AnsweredHere => Plea.Spoken;
        public bool Held => Asking || Resuming || Sending;
        public int Left => Spent ? 0 : 1;
        public ClaimScore Plea { get; private set; }
        public int PleaAt { get; private set; }
        public int AtLine { get; private set; }
        public int Relief => Plea.LastChance ? Line - ReliefTo : 0;
        public bool Sending => pending != 0;
        public bool Typed => connected && !Switched;
        public bool Switched { get; internal set; }
        public bool HasQuestion => !Final && !Resuming && (Asking ||
            run.State==DealState.Placement && Choice==-1);
        public int Shown => Running ? run.CountdownModel.VisibleBarCount(run.ClothStripped) :
            run.layout.VisibleBarCount(false);
        public Provenance Before => Asking ? pledged : Earlier;
        public bool Hot => Now>=WarningAt;
        public int OptionCount => HasQuestion && !Typed ? (Asking || Hot ? 2 : 3) : 0;
        public event Action CheckpointChanged;

        int pending, serial;
        int claimRelief, cardRelief, checkRelief;
        double until;
        bool connected;
        ClaimFacts told;

        internal void ResetStatement()
        {
            pending=0;
            Asking=Resuming=Rejected=false;
            Plea=default;
            told=default;
            AtLine=PleaAt=0;
            claimRelief=cardRelief=checkRelief=0;
        }

        // The host supplies availability only at a deal boundary. A failed request
        // falls back immediately. A rewind within that deal cannot reopen the wire.
        public void EnableTyping(bool available)
        {
            if (run.State==DealState.DealIntro && !Sending) connected=available;
        }

        public int Send(double now)
        {
            if (!Typed || !HasQuestion || Sending || double.IsNaN(now) || double.IsInfinity(now)) return 0;
            until=now+ReplySeconds;
            return pending=++serial;
        }

        public bool Abandon(int ticket)
        {
            if (!Typed || !HasQuestion || ticket!=pending) return false;
            SwitchToChoices();
            return true;
        }

        // A player may disable online play from the pause menu after the deal
        // has started. Never leave a typed-only action with no input surface.
        public void SwitchToChoices()
        {
            if (!Typed || Final) return;
            pending=0;
            Switched=true;
            CheckpointChanged?.Invoke();
        }

        public bool TimedOut(double now) => Sending && (now>=until || double.IsNaN(now)) && Abandon(pending);

        public bool Answer(int ticket, ClaimFacts facts, double now)
        {
            if (!Typed || !HasQuestion || !Sending || pending!=ticket || TimedOut(now)) return false;
            if (facts.Origin>Provenance.Bought || facts.Count < -1 || facts.Count>100)
            {
                Abandon(ticket);
                return false;
            }
            pending=0;
            return Speak(facts,3);
        }

        public bool Say(int choice)
        {
            if (choice<0 || choice>=OptionCount) return false;
            var facts=CounterClaim.Observe(run.boss.id,Sentence(choice));
            return Speak(facts,choice);
        }

        public ClaimScore Check(int choice) =>
            choice<0 || choice>=OptionCount ? default :
            CounterClaim.Read(run.boss.id,Before,Shown,Sentence(choice));

        bool Speak(ClaimFacts facts,int choice)
        {
            if (Asking)
            {
                if (Spent) return false;
                Plea=facts.Compare(pledged,Shown);
                Spent=true;
                Asking=false;
                CheckpointChanged?.Invoke();
                if (Plea.LastChance)
                {
                    // A single inspection can overshoot 90. Do not charge the
                    // overshoot again when play resumes at exactly 50.
                    int relief=AtLine-ReliefTo;
                    if (bell) checkRelief=relief;
                    else if (Checkup.Active) cardRelief=relief;
                    else claimRelief=relief;
                    if (Plea.Origin!=Provenance.Unknown) pledged=Plea.Origin;
                    Resuming=true;
                }
                else
                {
                    Rejected=true;
                    run.ExposeCounter();
                }
                return true;
            }
            if (run.State!=DealState.Placement || Choice!=-1 || Final) return false;
            Choice=choice;
            told=facts;
            StatedBars=told.Count;
            RecheckGoods();
            CheckLine();
            return true;
        }

        public bool ContinueDeal()
        {
            if (!Resuming) return false;
            Resuming=false;
            return true;
        }

        internal void RecheckGoods()
        {
            if (bell || Final || Choice<0 || Held) return;
            Claim=told.Compare(Earlier,run.layout.VisibleBarCount(false));
            if (!AnsweredHere) pledged=Claim.Origin==Provenance.Unknown ? Earlier : Claim.Origin;
        }

        // Called between fixed steps, never from a draw function. During this
        // interrupt no time, pan, check, offer, random stream or input is advanced.
        internal bool CheckLine()
        {
            if (Held) return true;
            if (Final || run.State!=DealState.Placement && run.State!=DealState.Countdown ||
                run.State==DealState.Countdown && run.Phase==CountdownPhase.RewindPlayback) return false;
            if (Now<Line) return false;
            PleaAt=run.StepIndex;
            AtLine=Raw(Claim);
            if (Spent) run.ExposeCounter();
            else Asking=true;
            return true;
        }

        public string Question
        {
            get
            {
                if (Asking)
                {
                    if (Checkup.Strikes>0) switch (Card.Kind)
                    {
                        case TrickKind.Gem: return "보석 안에 웬 기포지?";
                        case TrickKind.Lead: return "금이 저런 소리를 내나?";
                        case TrickKind.Hollow: return "옆구리가 왜 벌어지지?";
                        case TrickKind.Magnet: return "쇠핀이 왜 거기로 붙지?";
                        case TrickKind.Cloth: return "천에서 물이 뚝뚝 떨어지잖아.";
                    }
                    if (Claim.Story>0) return "아까는 다른 말을 했잖아.";
                    if (Claim.Goods>0) return "눈앞의 금도 못 세나?";
                    return "마지막으로 묻지. 믿을 구석이 있나?";
                }
                if (Hot) return "또 속이면 끝이야. 몇 개지?";
                if (Earlier!=Provenance.Unknown) return "출처를 다시 말해 봐.";
                switch (run.boss.id)
                {
                    case Stage2Content.AppraiserId: return "이 안에 뭘 섞었나?";
                    case Stage2Content.CaptainId: return "어느 배에서 내렸지?";
                    case Stage2Content.ZealotId: return "누구에게 바칠 금이지?";
                    case Stage2Content.DevilId: return "금 말고 뭘 더 걸겠나?";
                    default: return "그 금, 어디서 났지?";
                }
            }
        }

        // Only authored clauses can be combined. Context rotates the sound
        // argument; order is stable while the player is reading a choice.
        public string Sentence(int choice)
        {
            int count=OptionCount;
            if (choice<0 || choice>=count) return "";
            int bars=Shown;
            var prior=Before;
            int tier=Hot ? 1 : 0;
            int start=run.DealNumber==1 && !Asking && !Hot ? 0 :
                (run.DealNumber+bars+(int)prior+tier+(int)Card.Kind)%count;
            int slot=(choice+count-start)%count;
            // The second answer is a plausible but contradictory alibi or
            // one extra bar. The third avoids the boss's weak spot altogether.
            bool change=slot==1 && prior!=Provenance.Unknown;
            bool bought=prior==Provenance.Bought ||
                prior==Provenance.Unknown && (run.DealNumber%2==0 || tier>0);
            if (change) bought=!bought;
            int stated=bars+(slot==1 && !change ? 1 : 0);
            string from=bought ? (tier==0 ? "매입한" : "사들인") : (tier==0 ? "상속받은" : "물려받은");
            // Before loading the pan a player can give the origin alone. Do not
            // silently promise zero bars and punish them for placing the first one.
            // A last plea always includes a count, even on an empty pan.
            string goods=!Asking && stated==0 ? from+" 금이오." : from+" 금괴 "+stated+"개.";
            var tags=run.layout.TagsOnScale();
            if (slot==2) return goods+((tags&ItemTag.Conceal)!=0 ? " 천은 먼지 막이요." :
                (tags&ItemTag.Forgery)!=0 ? " 각인도 있소." : " 보증서도 있소.");
            string end;
            bool urgent=Asking || Hot;
            switch (run.boss.id)
            {
                case Stage2Content.AppraiserId: end=urgent ? " 순도 다시 재시죠." : " 순도 보시죠."; break;
                case Stage2Content.CaptainId: end=urgent ? " 항구 장부를 보시오." : " 항구에서 받았소."; break;
                case Stage2Content.ZealotId: end=urgent ? " 헌금 장부에 있소." : " 헌금으로 내죠."; break;
                case Stage2Content.DevilId: end=urgent ? " 영혼도 드리죠." : " 영혼까지 걸죠."; break;
                default: end=urgent ? " 이자 두 배로 갚죠." : slot==1 ? " 이자 얘긴 나중에." : " 이자부터 갚죠."; break;
            }
            if (Asking && Checkup.Strikes>0 && run.ActIndex==0)
                switch(Card.Kind)
                {
                    case TrickKind.Gem: end=" 흠값은 이자로 메우죠."; break;
                    case TrickKind.Lead: end=" 받침 소리요. 이자도 얹죠."; break;
                    case TrickKind.Hollow: end=" 거푸집 자국이오. 이자는 따로."; break;
                    case TrickKind.Magnet: end=" 핀은 빼고 이자부터 내죠."; break;
                    case TrickKind.Cloth: end=" 비에 젖었소. 이자는 받으시오."; break;
                }
            return goods+end;
        }
    }
}
