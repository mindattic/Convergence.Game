using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    // MA:ARCH(GG-T3296 < GG-T3736) Flame cloak
    // What: a foe wreathed in fire. Whoever strikes it up close is scorched for a share of their own Life and set Burning,
    //       once per action. An Ice hit, water, smoke or Frozen puts it out for the rest of the battle and leaves it Wet.
    // Why:  the pincer always lands, so the price is on the striker. Answers: shoot it (reach never burns), snuff it first
    //       (Frost Flask, any Ice hit, Drench, a smoke bomb), or pay the Life and burst it.
    // Data: buffs.json `flamecloak` (Lasts, ScorchShare, ScorchBuff, SnuffedBy*); ClassDef.Cloak puts it on at spawn.
    // MA:MEMBRANE(GG-T3296) Pure reads. BattleRunner.FlameCloak.cs is the only writer; the view reads CloakScorchEvent and
    //       CloakSnuffedEvent.
    /// <summary>GG-T3296: who a cloak burns, what puts it out, and what both are worth to the bot.</summary>
    public static class FlameCloak
    {
        // MA:PLAN(GG-T3296) Of(unit), Burns(striker, foe), Snuffs(ability, foe), PincerCost, SnuffValue.
    }
}
