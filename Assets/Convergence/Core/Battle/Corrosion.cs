using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    // MA:ARCH(GG-T3239 < GG-T3736) Corroded
    // What: slime acid on a hero's gear. Each stack cuts the hero's weapon blows; the acid eats one stack deeper at the end
    //       of each of the bearer's own turns, to BuffDef.MaxStacks, and never wears off by itself.
    // Why:  brute force with one favourite pair gets weaker blow by blow. Answers: a Whetstone supporter, a cleanse, a Pocket
    //       Whetstone, spells, or letting a clean hero strike while the corroded one supports.
    // Data: buffs.json `corroded` (Lasts, Festers, WeaponDebuff, a negative PhysicalDamageDealtBonus). Classes lay it with
    //       OnHitBuff or an ability. It ends with the battle: gear itself is never harmed.
    // MA:MEMBRANE(GG-T3239) Pure reads. BattleRunner.Corrode.cs is the only writer.
    /// <summary>GG-T3239: how corroded a unit is, for the runner, the bot and the unit card.</summary>
    public static class Corrosion
    {
        // MA:PLAN(GG-T3239) Stacks(unit), Worth(unit): what lifting it is worth to the bot.
    }
}
