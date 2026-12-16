using System;

namespace Convergence.Core
{
    /// <summary>Small numeric helpers shared by the rules and the camp services.</summary>
    public static class MathUtil
    {
        /// <summary>v clamped to [0, 1] as Math.Max(0, Math.Min(1, v)): NaN stays NaN, -0 becomes +0.</summary>
        public static float Clamp01(float v) => Math.Max(0f, Math.Min(1f, v));

        /// <summary><see cref="Clamp01(float)"/>, with <paramref name="nanFallback"/> for NaN.</summary>
        public static float Clamp01(float v, float nanFallback) => float.IsNaN(v) ? nanFallback : Clamp01(v);

        /// <summary>v clamped to [lo, hi]; NaN stays NaN.</summary>
        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);

        /// <summary>v clamped to [lo, hi] as Math.Max(lo, Math.Min(hi, v)): lo wins when lo &gt; hi.</summary>
        public static int Clamp(int v, int lo, int hi) => Math.Max(lo, Math.Min(hi, v));

        /// <summary>a + b, capped at <see cref="int.MaxValue"/> instead of overflowing.</summary>
        public static int SaturatingAdd(int a, int b) => (int)Math.Min(int.MaxValue, (long)a + b);
    }
}
