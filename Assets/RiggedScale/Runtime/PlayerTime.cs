using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    internal static class PlayerTime
    {
        static readonly FrameTiming timing = new FrameTiming();
        public static FrameTiming Current
        {
            get
            {
                timing.Read(Time.frameCount, Time.realtimeSinceStartupAsDouble, Time.unscaledDeltaTime);
                return timing;
            }
        }
    }
}
