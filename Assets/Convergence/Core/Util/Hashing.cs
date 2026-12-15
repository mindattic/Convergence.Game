namespace Convergence.Core
{
    /// <summary>String hashes that are the same in every process and platform, unlike <see cref="string.GetHashCode"/>,
    /// so seeds and keys built from them replay identically.</summary>
    public static class Hashing
    {
        public const uint FnvOffset = 2166136261u;
        private const uint FnvPrime = 16777619u;

        /// <summary>h = 17, then h * 31 + ch per char; case-sensitive, null hashes as "".</summary>
        public static int Stable(string text)
        {
            unchecked
            {
                int h = 17;
                foreach (var ch in text ?? "") h = h * 31 + ch;
                return h;
            }
        }

        /// <summary><see cref="Stable"/> over each char lower-cased with <see cref="char.ToLowerInvariant"/>.</summary>
        public static int StableIgnoreCase(string text)
        {
            unchecked
            {
                int h = 17;
                foreach (var ch in text ?? "") h = h * 31 + char.ToLowerInvariant(ch);
                return h;
            }
        }

        /// <summary>One FNV-1a step: (h ^ v) * prime.</summary>
        public static uint Fnv1a(uint h, uint v) => unchecked((h ^ v) * FnvPrime);

        /// <summary>FNV-1a steps over each char of <paramref name="text"/> (null as "").</summary>
        public static uint Fnv1a(uint h, string text)
        {
            foreach (var ch in text ?? "") h = Fnv1a(h, ch);
            return h;
        }

        /// <summary>32-bit FNV-1a of <paramref name="text"/> from the standard offset basis.</summary>
        public static uint Fnv1a(string text) => Fnv1a(FnvOffset, text);
    }
}
