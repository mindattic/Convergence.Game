using System;

namespace Convergence.Core.World
{
    /// <summary>Tuning for woken Mana Waystones (BIBLE 28.8): how far each eases the Somnolith.</summary>
    public sealed class WaystoneDustConfig
    {
        public float SomnolithStepPerStone = 0.006f;
        public float MinSizeFactor = 0.7f;
    }

    /// <summary>How far woken Mana Waystones ease the Somnolith (BIBLE 28.8).</summary>
    public static class WaystoneDust
    {
        public static readonly WaystoneDustConfig Default = new WaystoneDustConfig();

        /// <summary>The Somnolith's size once <paramref name="wokenCount"/> stones are woken: each eases it by a step of the
        /// base size, never below <see cref="WaystoneDustConfig.MinSizeFactor"/> of it.</summary>
        public static float SomnolithSize(float baseSize, int wokenCount, WaystoneDustConfig config = null)
        {
            var c = config ?? Default;
            float eased = baseSize * (1f - c.SomnolithStepPerStone * Math.Max(0, wokenCount));
            return Math.Max(baseSize * c.MinSizeFactor, eased);
        }
    }
}
