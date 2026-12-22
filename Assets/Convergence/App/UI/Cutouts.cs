namespace Convergence.App
{
    // MA:ARCH(GG-T2714 < GG-T3734) Display cutouts
    //   Purpose:   nothing sits under a notch or punch-hole that Screen.safeArea leaves inside the safe area.
    //   Shape:     Cutouts.Clear is a pure function: safe area + cutout rects -> a safe area holding no cutout.
    //   Flow:      GameApp.SafeAreaPx -> Cutouts.Clear -> ApplySafeArea -> SafeTop/Bottom/Left/Right, as every screen and
    //              overlay already reads them.
    //   Contracts: the edge that costs the least area gives way. A cutout away from every edge is ignored.
    //   Files:     this, GameApp.cs, ScreenRouter.cs (backdrops bleed under all four insets), Tokens.cs (Fit).

    /// <summary>GG-T2714: takes the display's cutouts out of the safe area.</summary>
    public static class Cutouts
    {
        // MA:PLAN(GG-T2714) Clear(safe, cutouts, screen), the device's cutouts read once per screen shape, a faked one for desktop.
    }
}
