using Convergence.App.Dev;
using UnityEngine;

namespace Convergence.App
{
    /// <summary>GG-T3388: the beat before a pincer that a push set off, tuned in the Hit Lab through <see cref="FeelDials"/>:
    /// the callout stands, then a held breath, then the chained pincer draws. Reduce Motion skips the breath.</summary>
    public static class PushPincerTiming
    {
        public const float CalloutSeconds = Timing.Standard, PauseSeconds = Timing.Quick;
        public const string CalloutDial = "hit.push-callout", PauseDial = "hit.push-pause";

        public static float Callout => Mathf.Max(0f, FeelDials.Get(CalloutDial, CalloutSeconds));
        public static float Pause => Mathf.Max(0f, FeelDials.Get(PauseDial, PauseSeconds));
    }
}
