using Convergence.Core;

namespace Convergence.Meta
{
    /// <summary>Seed parts fixed by the save itself, so a save replays the same rolls.</summary>
    public static class SaveSeeds
    {
        /// <summary>The 1,000th, 10,000th and 1,000,000th primes, the seed mixers.</summary>
        public const int Prime1K = 7919, Prime10K = 104729, Prime1M = 15485863;

        /// <summary>The save's creation ticks folded to 32 bits: (int)(t ^ (t &gt;&gt; 32)).</summary>
        public static int Creation(SaveData s)
        {
            long t = s.CreatedUtc.Ticks;
            return unchecked((int)(t ^ (t >> 32)));
        }

        /// <summary>A roll seeded counter * <see cref="Prime1K"/> + <paramref name="salt"/> + the stable hash of
        /// <paramref name="id"/> (case-folded when <paramref name="ignoreCase"/>). The caller advances its counter.</summary>
        public static Rng Roll(int counter, int salt, string id, bool ignoreCase) =>
            new Rng(unchecked(counter * Prime1K + salt + (ignoreCase ? Hashing.StableIgnoreCase(id) : Hashing.Stable(id))));

        /// <summary>A seed from the save's creation time and <paramref name="key"/> (h = h * 31 + ch), then
        /// * <see cref="Prime1K"/> + <paramref name="offset"/>.</summary>
        public static int ForKey(SaveData s, string key, int offset)
        {
            unchecked
            {
                int h = Creation(s);
                foreach (char ch in key) h = h * 31 + ch;
                return h * Prime1K + offset;
            }
        }
    }
}
