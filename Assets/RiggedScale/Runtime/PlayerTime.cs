using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    internal static class PlayerTime
    {
        static readonly GameplayClock timing = new GameplayClock();
        public static GameplayClock Current
        {
            get
            {
                timing.Read(Time.frameCount, Time.realtimeSinceStartupAsDouble, Time.unscaledDeltaTime);
                return timing;
            }
        }
    }
}
