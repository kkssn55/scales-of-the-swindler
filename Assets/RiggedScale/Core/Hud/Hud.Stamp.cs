using System;

namespace RiggedScale.Core
{
    public sealed partial class Hud
    {
        // The clock and the audible ticks share the recorded solver steps, so an
        // earlier attempt can never leave lit marks in a retried weighing.
        void StampFace(float cx, float cy, int steps, int stamp, StampReading reading, bool inside)
        {
            int ticks = StampTicks.Count(steps, stamp), lit = reading.LitTicks(steps, stamp);
            int age = reading.Samples - 1 - (stamp + lit * StampTicks.EverySteps);
            bool pulse = !v.reduceMotion && !reading.Missed && lit > 0 && age >= 0 && age < 8;
            if (pulse) g.Bend(1f + .14f * (1f - age / 8f), 0f, cx, cy - 7f);
            // On the boundary the last visible angle can still be the
            // unjudged approach. Mark the danger without claiming a loss.
            g.Text(reading.Missed ? "이탈!" : inside ? "버텨!" : "주의!", cx, cy - 7f, 49f,
                inside ? GoldTop : Ink.Hex(0xFFB0A0), inside ? GoldBottom : Red,
                HudAlign.Center, HudFont.Black, 5f, Black.Fade(.9f), 3f);
            g.Straight();

            float gap = Math.Min(25f, 94f / Math.Max(1, ticks - 1));
            float rad = Math.Min(6.5f, gap * .36f);
            for (int i = 0; i < ticks; i++)
            {
                float x = cx + (i - (ticks - 1) * .5f) * gap, y = cy + 35f;
                if (i < lit)
                {
                    g.Glow(x, y, 22f, 22f, Gold.Fade(i == lit - 1 && pulse ? .8f : .3f));
                    g.Ring(x, y, rad, rad, GoldTop);
                }
                else g.Ring(x, y, rad, 2f, reading.Missed ? Red : Brass);
            }
        }

        static string FirstSlip(StampReading reading) =>
            "첫 이탈 " + F2((reading.FirstMiss + 1) * ScaleGeometry.Dt) + "초";

        // Last half-second of *observed* tilt. Each pair of solver samples becomes
        // one column. Retaining the extrema keeps a single-frame spike visible
        // even with low frame rates. The centre strip is the allowed range.
        void TiltHistory(float cx, float y, StampReading reading, float tolerance, bool inside)
        {
            const int cols = 25;
            const float pitch = 8f, mid = 46f, band = 9f;
            float scale = band / Math.Max(.1f, tolerance);
            float left = cx - cols * pitch / 2f;
            float Head(float angle) => V3.Clamp(-angle * scale, -18f, 18f);
            var accent = reading.Missed ? Red : inside ? Green : Warn;
            g.Box(left - 10f, y, cols * pitch + 20f, 72f, Black.Fade(.83f), Black.Fade(.75f),
                9f, 1.5f, reading.Missed ? Red : BrassDim);
            string label = reading.Missed ? FirstSlip(reading)
                : GaugeText.Readout(rc.CurrentThetaDeg);
            g.Text(label, cx, y + 16f, Fit(label, 202f, 21f), reading.Missed ? Ink.Hex(0xFFB0A0) :
                inside ? Ivory : GoldTop, HudAlign.Center);
            g.Box(left, y + mid - band, cols * pitch, 2f * band, Green.Fade(.19f), 3f);
            g.Box(left, y + mid - .75f, cols * pitch, 1.5f, Ivory.Fade(.28f));
            // New samples enter at the right. No future angle, RNG state or boss
            // tell is consulted. The red marker pins the first bad sample.
            int count = reading.Samples;
            for (int k = 0; k < cols; k++)
            {
                int last = count - 1 - (cols - 1 - k) * 2;
                if (last < 0) continue;
                int first = Math.Max(0, last - 1);
                float lo = Head(rc.recorder.ThetaAt(first)), hi = Head(rc.recorder.ThetaAt(last));
                float prev = Head(rc.recorder.ThetaAt(first - 1));
                float min = Math.Min(Math.Min(lo, hi), prev), max = Math.Max(Math.Max(lo, hi), prev);
                float x = left + k * pitch;
                bool caught = reading.Missed && reading.FirstMiss <= last;
                if (caught && reading.FirstMiss >= first)
                    g.Box(x + 2f, y + mid - 19f, 3f, 38f, Red);
                Ink color = caught ? Red : Math.Max(Math.Abs(lo), Math.Abs(hi)) > band + .01f * scale ? Warn : Green;
                g.Box(x, y + mid + min - 2f, pitch + .4f, max - min + 4f, color.Fade(.5f + .5f * k / cols), 1.5f);
            }
            float tip = y + mid + Head(rc.CurrentThetaDeg);
            g.Ring(left + cols * pitch - 2f, tip, 6f, 6f, Black);
            g.Ring(left + cols * pitch - 2f, tip, 4.5f, 4.5f, accent);
        }
    }
}
