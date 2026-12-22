using UnityEngine.UIElements;

namespace Convergence.App
{
    // MA:ARCH(GG-T3737 < GG-T3701) Aura ribbon
    //   Purpose:   energy visibly flows from a supporter, or a shard, into the unit it empowers (GG-T3240).
    //   Shape:     one VisualElement and one mesh per ribbon: a solid translucent band with oil-on-water colour.
    //   Flow:      PrepBeat / ShardComboAnim / ShardAbilityCurrencyStream -> new AuraRibbon -> Show(head, tail, alpha) each
    //              frame -> removed by its beat, or by DropShardFx when a playback is stopped.
    //   Contracts: no particles. Still (Reduce Motion) draws a straight band with nothing moving. The feel numbers are
    //              dials (aura.*, docs/FEEL_LAB.md).
    //   Files:     this, BattleScreen.PincerBeats.cs, BattleScreen.Shards.cs, FeelDials.cs.

    /// <summary>GG-T3240: a band of flowing energy between two points.</summary>
    public sealed class AuraRibbon : VisualElement
    {
        // MA:PLAN(GG-T3737) Show(head, tail, alpha), the mesh, the film colours, the dials.
    }
}
