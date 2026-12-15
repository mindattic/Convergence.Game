using System;
using System.Globalization;
using Convergence.Core.Content;

namespace Convergence.Core.Rules
{
    /// <summary>Formatting pieces the rules-text builders share.</summary>
    public static class RulesText
    {
        /// <summary>A fraction as a whole percent: 0.255 reads "26%".</summary>
        public static string Pct(float f) => ((int)Math.Round(f * 100f)).ToString(CultureInfo.InvariantCulture) + "%";

        /// <summary>A fraction as a percent to one decimal, dropping ".0": 0.255 reads "25.5%", 0.25 reads "25%".</summary>
        public static string Pct1(float f) => FormattableString.Invariant($"{Math.Round(f * 100f, 1):0.#}%");

        /// <summary>The buff's display name, else its id (null when both are missing).</summary>
        public static string BuffName(ContentDb c, string id) => c?.TryBuff(id)?.Name ?? id;
    }
}
