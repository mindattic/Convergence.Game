using UnityEngine.UIElements;

namespace Convergence.App
{
    // MA:ARCH(GG-T3737 < GG-T3701) Wall break burst
    //   Purpose:   an armor wall breaking throws shrapnel you can see at phone size (GG-T3297).
    //   Shape:     one VisualElement and one mesh for the whole burst: a flash on the broken edge, then plates with streaks.
    //   Flow:      PlateBrokenAnim and the Hit Lab's Strip -> WallBurst.Play(host, layer, at, edge) -> removes itself.
    //   Contracts: runs on its own and never holds the playback. Callers skip it under Reduce Motion. Size and life are
    //              dials (hit.shrapnel-*, docs/FEEL_LAB.md).
    //   Files:     this, BattleScreen.Fx.cs, HitLabRoom.cs, HitFeel.cs.

    /// <summary>GG-T3297: the shrapnel of one broken armor wall.</summary>
    public sealed class WallBurst : VisualElement
    {
        // MA:PLAN(GG-T3737) Play, the shards, their mesh.
    }
}
