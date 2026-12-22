using System;
using Convergence.Core.Battle;

namespace Convergence.App
{
    // MA:ARCH(GG-T3745 < GG-T3403) What a foe is weak to, on its tile: the element icons once the first kill of its kind has
    // taught them (BestiaryKnowledge.Weaknesses through BattleScreen's one KnowsWeaknesses gate), "?" before, nothing when it has
    // none. BattleScreen.SyncAll calls Sync. It sits inside the armor walls' thickness, at the corner no other badge uses, and
    // takes no taps: the hold card's element row (Ui.ElementChips, which says "Weakness: ?" while unknown) explains it.
    // MA:PLAN(GG-T3745) Sync; BestiaryKnowledge.Weaknesses; Ui.ElementChips' unknown chip.
    public static class WeaknessBadge
    {
        /// <summary>Draws, changes or hides the badge on foe <paramref name="u"/>'s tile.</summary>
        public static void Sync(UnitView v, Unit u, bool known) => throw new NotImplementedException();
    }
}
