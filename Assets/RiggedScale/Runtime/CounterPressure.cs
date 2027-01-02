using System;
using RiggedScale.Core;

namespace RiggedScale
{
    // Presentation only. The clock under the ledger is stopped, so a reaction
    // to a spoken line must not be timed from RunController.StateTime.
    public sealed class CounterPressure
    {
        public const int SuspicionThreshold = 70;
        public const float PushSeconds = .8f, RedSeconds = 1f;

        float lookAge = -1f;
        double? replyAt;
        public float Zoom { get; private set; }
        public float ImpactAge { get; private set; } = -1f;
        public bool Moving => Zoom > 0f || (ImpactAge >= 0f && ImpactAge < RedSeconds);

        public void Reset()
        {
            lookAge = ImpactAge = -1f;
            Zoom = 0f;
            replyAt = null;
        }

        public void Table(int suspicion, float delta, bool canFrame, DealResult verdict, float sinceVerdict)
        {
            // Consume a rising edge once. If the player is moving a piece,
            // wait for the first unobstructed frame, never chase the finger.
            if (suspicion < SuspicionThreshold) lookAge = -1f;
            else if (lookAge >= 0f) lookAge += delta;
            else if (canFrame) lookAge = 0f;
            Zoom = canFrame ? Push(lookAge) : 0f;
            bool failed = verdict != null && (verdict.busted || verdict.outcome == DealOutcome.Collapse ||
                verdict.outcome == DealOutcome.Unlevel || verdict.outcome == DealOutcome.Voided ||
                verdict.outcome == DealOutcome.BarShortage);
            ImpactAge = failed ? sinceVerdict : -1f;
        }

        public void BeginReply() { replyAt = null; }

        public void Reply(string mood, double now)
        {
            if (mood != null && !replyAt.HasValue) replyAt = now;
            float age = (float)(now - (replyAt ?? now));
            Zoom = mood == "suspicious" ? Push(age) : 0f;
            ImpactAge = mood == "threatening" || mood == "furious" ? age : -1f;
        }

        static float Push(float age) => V3.Step(0f, PushSeconds, age) * (1f - V3.Step(1.16f, 1.72f, age));

        // tan(22.5°) / tan(30°) gives the requested 60° -> 45° push without
        // resetting each boss's off-axis portrait to a common starting lens.
        public float Fov(float degrees, bool portrait, bool reduceMotion)
        {
            if (reduceMotion || Zoom <= 0f) return degrees;
            float factor = V3.Mix(1f, portrait ? .717439f : .885f, Zoom);
            return 2f * (float)Math.Atan(Math.Tan(.5f * V3.Deg * degrees) * factor) / V3.Deg;
        }

        public static float Red(float age, bool reduceMotion)
        {
            if (age < 0f || age >= RedSeconds) return 0f;
            return (1f - V3.Step(.08f, RedSeconds, age)) * (reduceMotion ? .32f : 1f);
        }
    }
}
