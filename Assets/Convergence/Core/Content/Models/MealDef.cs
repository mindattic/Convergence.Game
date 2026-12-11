using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>GG-T2983 (owner: "eating is important mostly to stave off Malnourished, but also grants buffs from the specific
    /// meal, resistant to Poison or Fire damage on your attack (Chili Pepper Cake)"): a meal the party can eat at a rest
    /// (meals.json). Its effect lasts <c>Meals.FedBattles</c> fights.</summary>
    public sealed class MealDef
    {
        public string Id;
        public string Name;
        /// <summary>One short line for what it does ("Blows may set foes Burning").</summary>
        public string Effect;
        /// <summary>Stats each hero gains while fed on it.</summary>
        public Stats Stats;
        /// <summary>Damage taken multipliers while fed on it (Poison 0.5 = half).</summary>
        public Dictionary<DamageType, float> Resistances = new Dictionary<DamageType, float>();
        public int RegenPerTurn;
        /// <summary>A buff each landed blow may put on its target (burning, poisoned), at <see cref="StrikeBuffChance"/>.</summary>
        public string StrikeBuff;
        public float StrikeBuffChance;
    }
}
