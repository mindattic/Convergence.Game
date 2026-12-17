namespace Convergence.App
{
    /// <summary>
    /// GG-T3351: the Momentum arm's presentation timings (ActionEconomy.SharedBar), the shipped values of the Turn Lab's
    /// feel dials (<c>momentum.*</c> in <see cref="Dev.FeelDials"/>, docs/FEEL_LAB.md). The Turn Lab's readout reads them
    /// through <see cref="Dev.FeelDials.Get(string)"/> today; the segmented Momentum bar (GG-T3358) reads the same dials.
    /// </summary>
    public static class MomentumTiming
    {
        /// <summary>Seconds the "turn continues" cue holds after an action that spent Momentum and kept the party's turn open:
        /// long enough to read two words, short enough that the next tap never waits on it.</summary>
        public const float TurnContinuesCueSeconds = 0.6f;
        /// <summary>Seconds a gain takes to fill into the bar (the mana bar's fill eases in over about this).</summary>
        public const float SegmentFillSeconds = Timing.Standard;
        /// <summary>Seconds a spend takes to drain out of the bar (the mana bar's <see cref="PartyAbilityCurrencyBar.DrainSeconds"/>).</summary>
        public const float SegmentDrainSeconds = Timing.Dramatic;
    }
}
