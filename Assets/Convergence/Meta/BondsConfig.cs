namespace Convergence.Meta
{
    /// <summary>Every tuning number of Trust and cohesion in one place (bible §25.20), read by <see cref="Bonds"/> and the
    /// battle payoffs, so each can be dialed without touching the rules.</summary>
    public static class BondsConfig
    {
        /// <summary>Trust and cohesion both run 0..Max.</summary>
        public const int Min = 0;
        public const int Max = 100;

        /// <summary>Where tiers 0-5 begin. A bond never drops below the floor of the highest tier it has reached.</summary>
        public static readonly int[] TierFloors = { 0, 10, 25, 45, 70, 100 };
        public static int MaxTier => TierFloors.Length - 1;

        /// <summary>A dialogue choice moves a bond by this much at most either way, once per save.</summary>
        public const int ChoiceMin = -10;
        public const int ChoiceMax = 10;

        // ── Join-route seeds: Trust a hero arrives with ──────────────────────────────
        public const int StartingSeed = 0;
        /// <summary>A story recruit (§25.17) arrives at tier 1.</summary>
        public const int StoryRecruitSeed = 10;
        /// <summary>A wanderer won at full battle Rapport (§25.11.2).</summary>
        public const int RapportSeed = 15;
        /// <summary>A Summon Circle hire, a freed guest or a talk-recruitable (§25.10, §25.11, §25.11.1).</summary>
        public const int HireSeed = 5;

        // ── Battle credits ─────────────────────────────────────────────────────────
        /// <summary>Trust for each hero who fought in a won battle.</summary>
        public const int VictoryTrust = 1;
        /// <summary>Most cohesion one pair earns from a single battle.</summary>
        public const int PairCreditCapPerBattle = 5;

        // ── Battle payoffs ─────────────────────────────────────────────────────────
        /// <summary>Cohesion tier that unlocks a pair's authored Duo support.</summary>
        public const int DuoTier = 5;

        // ── Story payoffs ──────────────────────────────────────────────────────────
        /// <summary>Trust tiers that play a hero's Trust scene.</summary>
        public static readonly int[] TrustSceneTiers = { 1, 3, 5 };
    }
}
