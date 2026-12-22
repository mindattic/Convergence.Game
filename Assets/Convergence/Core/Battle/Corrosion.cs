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
        /// <summary>How deep the acid has eaten: how many stacks of a <see cref="BuffDef.Festers"/> status the unit carries.</summary>
        public static int Stacks(Unit u)
        {
            int n = 0;
            if (u != null) foreach (var b in u.Buffs) if (b.Def.Festers) n++;
            return n;
        }

        /// <summary>What a cure that takes <paramref name="buffId"/> off <paramref name="u"/> is worth to the hero bot beyond a plain
        /// one: nothing at the first stack, more for every stack after it, so it waits for the acid to bite but not long.</summary>
        public static float CureValue(Unit u, string buffId)
        {
            int n = 0;
            foreach (var b in u.Buffs) if (b.Def.Festers && b.Def.Id == buffId) n++;
            return 2.5f * System.Math.Max(0, n - 1);
        }

        /// <summary>What a pincer loses, on the bot's 10-a-foe scale, when <paramref name="striker"/>'s weapon is fouled: it sends
        /// a clean hero to strike and keeps the corroded one behind as the supporter.</summary>
        public static float StrikeCost(Unit striker)
        {
            float cut = 1f - Rules.Formulas.PhysicalDealtMultiplier(striker);
            return cut > 0f && Stacks(striker) > 0 ? 5f * cut : 0f;
        }
    }
}
