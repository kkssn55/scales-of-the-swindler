using System;

namespace RiggedScale.Core
{
    // Numeric order is also the order on the tray and on keys 1–6.
    public enum TrickKind : byte { None, Ice, Gem, Lead, Hollow, Magnet, Cloth }

    public readonly struct Trick
    {
        public const int Count = 6;
        public readonly TrickKind Kind;
        public readonly ItemTag Tag;
        public readonly string Name, Tell, Action, Evidence;
        public readonly int Gold, Cost, TestAt, Penalty, PreventionFee;

        Trick(TrickKind kind, ItemTag tag, string name, int gold, int cost,
            int testAt, int penalty, string tell, string action, string evidence, int fee = 0)
        {
            Kind = kind; Tag = tag; Name = name; Gold = gold; Cost = cost;
            TestAt = testAt; Penalty = penalty; Tell = tell; Action = action;
            Evidence = evidence; PreventionFee = fee;
        }

        public static Trick Of(TrickKind kind)
        {
            switch (kind)
            {
                case TrickKind.Ice:
                    return new Trick(kind,ItemTag.IceHeat,"얼음",30,5,0,0,"해빙","냉각포 덮기","얼음이 녹음");
                case TrickKind.Gem:
                    return new Trick(kind,ItemTag.Forgery,"가짜 보석",75,15,140,0,"돋보기","보석 뒤집기","기포가 보임",25);
                case TrickKind.Lead:
                    return new Trick(kind,ItemTag.Hollow,"납심",40,10,120,25,"두드리기","심 고정","둔탁한 울림");
                case TrickKind.Hollow:
                    return new Trick(kind,ItemTag.Hollow,"속 빈 금괴",65,12,105,35,"기울이기","쐐기 끼우기","이음새가 벌어짐",15);
                case TrickKind.Magnet:
                    return new Trick(kind,ItemTag.Magnetic,"자석",55,10,160,30,"쇠핀 검사","차폐판 대기","쇠핀이 붙음",10);
                case TrickKind.Cloth:
                    return new Trick(kind,ItemTag.Conceal,"물 먹은 천",45,5,105,10,"물방울","물받이 대기","물자국");
                default: return default;
            }
        }
    }

    // Both the analytic and the PhysX solver may sample an earlier time again.
    // Keep this history immutable between inputs; only the controller charges risk.
    public readonly struct TrickPlan
    {
        public const int ColdTicks = 100, RockTicks = 100, Drops = 3, DripEvery = 75, DropGrams = 40;
        public readonly Trick Card;
        public readonly int Start, ProtectedAt;
        public TrickPlan(TrickKind kind, int start, int protectedAt = -1)
        {
            Card = Trick.Of(kind);
            Start = Math.Max(0,start);
            ProtectedAt = protectedAt;
        }
        public bool Protected(int step) => ProtectedAt >= Start && step >= ProtectedAt;
        public int Age(int step) => Math.Max(0,step-Start);
        public int ColdLeft(int step) => Card.Kind==TrickKind.Ice && Protected(step) ? Math.Max(0,ProtectedAt+ColdTicks-step) : 0;
        public int DropsLost(int step)
        {
            if (Card.Kind!=TrickKind.Cloth || step<Start) return 0;
            // Protection starts before this sample. A drop that already fell stays lost.
            int last = Protected(step) ? ProtectedAt-1 : step;
            int age = last-Start;
            return age < Card.TestAt ? 0 : Math.Min(Drops,1+(age-Card.TestAt)/DripEvery);
        }
        public static int MeltPerSecond(float heat) => heat>1f ? 90 : 60;

        public int Grams(int step,float heat)
        {
            if (step<Start || Card.Kind==TrickKind.None) return 0;
            switch (Card.Kind)
            {
                case TrickKind.Ice:
                    int cooled = Protected(step) ? Math.Min(step-ProtectedAt,ColdTicks) : 0;
                    return Math.Max(0,690-(Age(step)-cooled)*MeltPerSecond(heat)/100);
                case TrickKind.Cloth: return 640-DropGrams*DropsLost(step);
                case TrickKind.Magnet: return 200;
                default: return 600;
            }
        }

        // The extra 400g on a magnet is force, never mass or angular inertia.
        public int PullGrams(int step,float factor)
        {
            if (step<Start || Card.Kind!=TrickKind.Magnet) return 0;
            int t=Age(step)-Card.TestAt;
            int pull = t>=0 && t<48 && !Protected(step) ? 560 : 400;
            return (int)Math.Round(pull*(factor>0 ? factor : 1f));
        }
        public float Offset(int step)
        {
            if (Card.Kind!=TrickKind.Hollow || Protected(step)) return 0;
            int t=Age(step)-Card.TestAt;
            if (t<=0 || t>=RockTicks) return 0;
            return -.044f*Math.Min(1f,Math.Min(t,RockTicks-t)/16f);
        }
        public float Tap(int step) => Card.Kind==TrickKind.Lead && Age(step)==Card.TestAt
            ? (Protected(step) ? .008f : .055f) : 0f;
    }

    /// <summary>One announced check per swap. The player can beat the deadline,
    /// stay level during the tilt, or stop before a late swap is inspected.</summary>
    public sealed class MaterialCheck
    {
        public const int LeadTime = 95, TiltTicks = 18;
        public const float TiltDegrees = 1f;
        public TrickPlan Plan { get; private set; }
        public Trick Card => Plan.Card;
        public TrickKind Kind => Card.Kind;
        public bool Active => Kind!=TrickKind.None;
        public int Sample { get; private set; }
        public int Age => Plan.Age(Sample);
        public int Tilted { get; private set; }
        public int Strikes { get; private set; }
        public int Added { get; private set; }
        public int LastHit { get; private set; }
        public int Next => Card.TestAt+(Kind==TrickKind.Cloth ? Strikes*TrickPlan.DripEvery : 0);
        public bool Protected => Active && Plan.ProtectedAt>=Plan.Start;
        public int Fee => Protected ? Card.PreventionFee : 0;
        public int Until => Math.Max(0,Next-Age);
        public bool Resolved => Protected || Kind==TrickKind.Cloth && Strikes==TrickPlan.Drops ||
            Kind==TrickKind.Hollow && Age>=Card.TestAt+TrickPlan.RockTicks ||
            Kind!=TrickKind.Cloth && Strikes>0;
        public bool Warning => Active && !Resolved && (Kind==TrickKind.Ice || Until<=LeadTime);
        public bool TestingTilt => Kind==TrickKind.Hollow && !Resolved && Age>=Card.TestAt;

        internal void Begin(TrickKind kind,int start)
        {
            Plan=new TrickPlan(kind,start);
            Sample=Plan.Start;
            Tilted=Strikes=Added=0;
            LastHit=-1;
        }

        internal bool Protect(int step)
        {
            if (!Warning || step<Plan.Start) return false;
            Plan=new TrickPlan(Kind,Plan.Start,step);
            return true;
        }

        internal void Step(int sample,float angle,int risk,int line)
        {
            if (!Active || sample<Plan.Start) return;
            Sample=sample;
            if (Resolved || Kind==TrickKind.Ice || Age<Next) return;
            if (Kind==TrickKind.Hollow)
            {
                Tilted=Math.Abs(angle)>=TiltDegrees ? Tilted+1 : 0;
                if (Tilted<TiltTicks) return;
            }
            // A lens finding the air bubble always reaches the same inspection
            // line. The usual once-per-run plea still owns the final decision.
            Added += Kind==TrickKind.Gem ? Math.Max(0,line-risk) : Card.Penalty;
            Strikes++;
            LastHit=sample;
        }
    }
}
