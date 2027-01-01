using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// A reading from the samples already recorded for this weighing. The beam can
    /// return to level after a miss. Neither a later sample nor a new frame erases it.
    /// </summary>
    public readonly struct StampReading
    {
        public readonly int Samples, FirstMiss;
        public readonly float MissAngle;
        public bool Missed => Samples > 0 && FirstMiss >= 0;

        // Keep the original solver allowance in one place. This is deliberately
        // independent of the dial's nominal marks and the static placement preview.
        public static bool Outside(float angle, float tolerance) => Math.Abs(angle) > tolerance + .01f;

        internal StampReading(float[] angles, int samples, int start, float tolerance)
        {
            Samples = Math.Min(samples, angles.Length);
            FirstMiss = -1;
            MissAngle = 0f;
            for (int s = Math.Max(0, start); s < Samples; s++)
            {
                if (!Outside(angles[s], tolerance)) continue;
                FirstMiss = s;
                MissAngle = angles[s];
                break;
            }
        }

        // Step s is the sample AFTER integrating [s, s+1). At sample count 260,
        // step 260 has not happened yet. Never light or sound a future tick.
        public bool HeardTick(int step, int steps, int stampStart) =>
            step < Samples && (!Missed || step < FirstMiss) && StampTicks.IsTickStep(step, steps, stampStart);

        public int LitTicks(int steps, int stampStart)
        {
            int last = Math.Min(steps, Missed ? FirstMiss : Samples) - 1;
            return Math.Max(0, StampTicks.Index(last, stampStart));
        }
    }
}
