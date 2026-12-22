namespace Convergence.App
{
    // MA:ARCH(GG-T2872 < GG-T3734) Loading veil
    //   Purpose:   says the game is working when a screen change takes longer than a moment.
    //   Shape:     ScreenRouter owns one LoadingVeil, drawn on its fade; three crescents turn over the loading bar.
    //   Flow:      the router's fade is down -> Begin -> shown after Timing.LoadingDelay -> held at least Timing.LoadingMin,
    //              before the new screen mounts -> End, and the fade lifts.
    //   Contracts: a quick change never shows it. Reduce Motion slows the crescents, never stops them (a still spinner reads
    //              as a hang). Automation reads it as state.loading.
    //   Files:     this, ScreenRouter.cs, Tokens.cs (Timing).

    /// <summary>GG-T2872: the loading veil and its three-crescent spinner.</summary>
    public sealed class LoadingVeil
    {
        // MA:PLAN(GG-T2872) Begin, Progress, Holding, End.
    }
}
