using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>GG-T2983 (owner, 2026-12-11: "eating is important mostly to stave off the Malnourished debuff, but also to
    /// grant some buffs from the specific meal"): the party chooses its next meal (<see cref="SaveData.Meal"/>), eats it at
    /// every rest that feeds it (a camp with Food, an Inn), and fights fed on it for <see cref="FedBattles"/> battles. Going
    /// <see cref="MalnourishedAfter"/> battles without a meal leaves it Malnourished (<see cref="Hunger"/>) until it eats.
    /// Design call (owner delegates): every meal costs the same Food, so the choice is which edge the road ahead wants
    /// (Bitterroot Broth for the poison swamp, Ember Tea for the ash fields), not a price ladder.</summary>
    public static class Meals
    {
        public const string Default = "camp_stew";
        /// <summary>Battles a meal's effect lasts.</summary>
        public const int FedBattles = 3;
        /// <summary>Battles fought since the last meal before the party is Malnourished.</summary>
        public const int MalnourishedAfter = 6;
        /// <summary>What Malnourished takes from every hero's stats.</summary>
        public static readonly Stats Hunger = new Stats { Strength = -2, Vitality = -2, Agility = -2, Speed = -2, Intelligence = -2, Wisdom = -2 };

        /// <summary>The meal the party will eat at its next rest.</summary>
        public static MealDef Chosen(ContentDb c, SaveData s) =>
            c == null ? null : c.Meals.TryGetValue(s?.Meal ?? Default, out var m) ? m : c.Meals.TryGetValue(Default, out var d) ? d : null;

        /// <summary>The meal the party fights fed on now, or null.</summary>
        public static MealDef Fed(ContentDb c, SaveData s) =>
            c == null || s == null || s.FedBattles <= 0 || s.FedOn == null ? null : c.Meals.TryGetValue(s.FedOn, out var m) ? m : null;

        public static bool Malnourished(SaveData s) => s != null && s.Hungry >= MalnourishedAfter;

        /// <summary>Picks the meal for the next rest.</summary>
        public static void Choose(SaveData s, string mealId) { if (s != null && !string.IsNullOrEmpty(mealId)) s.Meal = mealId; }

        /// <summary>The party ate at a rest: fed on its chosen meal for <see cref="FedBattles"/> battles, hunger gone.</summary>
        public static void Ate(SaveData s)
        {
            if (s == null) return;
            s.FedOn = string.IsNullOrEmpty(s.Meal) ? Default : s.Meal;
            s.FedBattles = FedBattles;
            s.Hungry = 0;
        }

        /// <summary>A battle was fought: one battle of the meal spent, one more since the party ate.</summary>
        public static void AfterBattle(SaveData s)
        {
            if (s == null) return;
            if (s.FedBattles > 0 && --s.FedBattles == 0) s.FedOn = null;
            s.Hungry++;
        }

        /// <summary>A hero's battle spec, fed (the meal's stats and effects) or starving (<see cref="Hunger"/>).</summary>
        public static void Apply(ContentDb c, SaveData s, Convergence.Core.Battle.HeroSpec spec)
        {
            if (spec == null || s == null) return;
            var fed = Fed(c, s);
            if (fed != null)
            {
                spec.Meal = fed;
                if (fed.Stats != null) spec.StatBonus = spec.StatBonus == null ? fed.Stats.Clone() : spec.StatBonus + fed.Stats;
            }
            if (Malnourished(s)) spec.StatBonus = spec.StatBonus == null ? Hunger.Clone() : spec.StatBonus + Hunger;
        }
    }
}
