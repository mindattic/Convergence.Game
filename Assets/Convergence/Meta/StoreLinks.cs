namespace Convergence.Meta
{
    /// <summary>
    /// GG-T1542: the public privacy policy, terms and support pages (docs/legal/*.md, published as the self-contained
    /// site in docs/design/legal-pages/), in one place for Settings > About, the store listing (docs/STORE_LISTING.md 7b)
    /// and StoreReadiness S1/S14.
    /// PLACEHOLDER until the owner confirms the host (GG-T1541): the repo's Pages site publishes only the brochure today,
    /// so these paths do not load yet; see docs/release/StoreReadiness.md, "Legal pages hosting".
    /// </summary>
    public static class StoreLinks
    {
        /// <summary>Where the legal pages site is served; every URL below hangs off it.</summary>
        public const string Site = "https://mindattic.github.io/Convergence.Game/legal/";

        public const string PrivacyPolicy = Site + "#privacy";
        public const string Terms = Site + "#terms";
        public const string Support = Site + "#support";
    }
}
