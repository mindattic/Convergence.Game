using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>
    /// A Duo support (duos.json, §1.2.3 and §25.20, GG-T1310): two hero classes whose bond has reached <see cref="Tier"/>
    /// turn their support into a named Duo action. When one of the <see cref="Pair"/> supports a pincer the other attacks
    /// in, it performs <see cref="Support"/> instead of its class's own (its class still decides how far it reaches). The
    /// words come from Prose, never the JSON: <see cref="SupportDef.Label"/> and <see cref="Text"/> from
    /// <c>duo:&lt;id&gt;</c> ("name", "short"); the cut-in reads "Duo: &lt;Label&gt;".
    /// </summary>
    public sealed class DuoDef
    {
        /// <summary>The top cohesion tier (Meta's <c>BondsConfig.MaxTier</c>, which Core cannot see).</summary>
        public const int TopTier = 5;

        public string Id;
        /// <summary>The two hero class ids, in any order.</summary>
        public List<string> Pair = new List<string>();
        /// <summary>The cohesion tier the pair needs (§25.20); the top tier unless the data says otherwise.</summary>
        public int Tier = TopTier;
        public SupportDef Support;
        public string Text;

        public static string TextKey(string id) => "duo:" + id;

        /// <summary>The cut-in and float text of a Duo support.</summary>
        public static string CutInLabel(SupportDef s) => "Duo: " + s.DisplayLabel;

        /// <summary>Does this duo name exactly the classes <paramref name="a"/> and <paramref name="b"/>?</summary>
        public bool Names(string a, string b) =>
            Pair.Count == 2 && a != null && b != null
            && ((Same(Pair[0], a) && Same(Pair[1], b)) || (Same(Pair[0], b) && Same(Pair[1], a)));

        private static bool Same(string x, string y) => string.Equals(x?.Trim(), y?.Trim(), System.StringComparison.OrdinalIgnoreCase);
    }
}
