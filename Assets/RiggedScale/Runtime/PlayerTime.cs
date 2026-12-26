using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    internal static class PlayerTime
    {
        static readonly GameplayClock timing = new GameplayClock();
        public static float Display { get { return Current.Presentation(Time.unscaledTime); } }
        public static GameplayClock Current
        {
            get
            {
                timing.Read(Time.frameCount, Time.realtimeSinceStartupAsDouble, Time.unscaledDeltaTime, Time.unscaledTime);
                return timing;
            }
        }
    }
}
