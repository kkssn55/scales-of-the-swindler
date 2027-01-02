using System;

namespace RiggedScale.Core
{
    public enum Sleight { Waiting, One, Double, Missed, Dropped }

    /// <summary>슬쩍. 조용히 숨기면 두 번째 기회가 길어진다. 칸은 검사 직후 확정하고 물리 스텝으로만 잰다.</summary>
    public sealed partial class RunController
    {
        public const int SingleG = 10, DoubleG = 30;
        public int BossCoins { get; set; }     // 수법과 마찬가지로 프로필에서 한 번 읽고 성사할 때 더한다.
        public Sleight Hand { get; private set; }
        public bool QuietHand { get; private set; }
        public int HandStep { get; private set; }

        public int PocketG { get { return Hand == Sleight.One ? SingleG : Hand == Sleight.Double ? DoubleG : 0; } }

        // 같은 보스에게는 같은 박자다. 시계공의 짧은 거래에서도 두 번의 기회가 있다.
        int SecondBeat
        {
            get
            {
                int i = BossCoin.Index(boss.id);
                return i < 0 ? 73 : BossCoin.At(i).beat;
            }
        }

        public int HandStart(bool second)
        {
            int percent = second ? SecondBeat - (Guard == Parry.Counter ? 12 : QuietHand ? 9 : 5) : 20;
            return CountdownSteps * percent / 100;
        }

        public int HandEnd(bool second)
        {
            int percent = second ? SecondBeat + (Guard == Parry.Counter ? 12 : QuietHand ? 9 : 5) : 48;
            return CountdownSteps * percent / 100; // 끝 스텝은 제외
        }

        public bool CanSleight
        {
            get
            {
                if (Table != null || State != DealState.Countdown || Phase != CountdownPhase.Running || rewindRequested) return false;
                if (Hand == Sleight.Waiting) return StepIndex < HandEnd(false) + 15;
                // 한 번 성공하고 바로 겹쳐 온 터치나 키 입력에는 확보한 돈을 잃지 않는다.
                if (Hand != Sleight.One || StepIndex < HandEnd(false) || StepIndex - HandStep < 16) return false;
                return StepIndex < Math.Min(CountdownSteps, HandEnd(true) + 15);
            }
        }

        // A late press is still a miss during the existing 15-step tail.
        // Separately expose whether there is a *future* hit to aim for.
        public bool HasGoldAhead =>
            (Hand == Sleight.Waiting && StepIndex < HandEnd(false)) ||
            (Hand == Sleight.One && StepIndex < HandEnd(true));

        public bool InGold
        {
            get
            {
                bool second = Hand == Sleight.One;
                return CanSleight && StepIndex >= HandStart(second) && StepIndex < HandEnd(second);
            }
        }

        /// <summary>한 번은 10G, 두 번은 합계 30G, 헛손질은 0G. 성사 커밋 전에는 돈과 점수를 바꾸지 않는다.</summary>
        public bool TrySleight()
        {
            if (!CanSleight) return false;
            bool hit = InGold;
            NoticeSleight();
            Hand = Hand == Sleight.One ? (hit ? Sleight.Double : Sleight.Dropped) : (hit ? Sleight.One : Sleight.Missed);
            HandStep = StepIndex;
            return true;
        }

        void ClearHand()
        {
            Hand = Sleight.Waiting;
            HandStep = 0;
            QuietHand = false;
        }
    }
}
