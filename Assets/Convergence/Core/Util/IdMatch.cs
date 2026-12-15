using System;

namespace Convergence.Core
{
    /// <summary>Content id comparison, case ignored. The three null and whitespace rules differ on purpose, so each has
    /// its own name.</summary>
    public static class IdMatch
    {
        /// <summary>Equal ignoring case; two nulls match.</summary>
        public static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        /// <summary>Equal ignoring case, and a null never matches (not even another null).</summary>
        public static bool SameNotNull(string a, string b) => a != null && Same(a, b);

        /// <summary>Equal ignoring case and surrounding whitespace; two nulls match.</summary>
        public static bool SameTrimmed(string a, string b) => Same(a?.Trim(), b?.Trim());
    }
}
