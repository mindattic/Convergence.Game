using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3341: every hero action carries a Momentum price in segments (1 for skills, items, innates and gear moves,
    /// 2 for heavy moves, 2 or 3 for spells by Cost); abilities no hero uses carry 0.</summary>
    public class AbilityCurrencyCostContentTests
    {
        private static bool HeroAction(AbilityDef a) => AbilitySources.IsHeroUsable(a) || a.Kind == AbilityKind.Item;

        [Test]
        public void Every_hero_ability_costs_1_to_3()
        {
            foreach (var a in Real.Abilities.Values.Where(HeroAction))
                Assert.That(a.AbilityCurrencyCost, Is.InRange(1, BattleConfig.MaxAbilityCurrencyCost), a.Id);
        }

        [Test]
        public void Spells_cost_2_or_more_by_ability_currency_cost()
        {
            foreach (var a in Real.Abilities.Values.Where(a => a.Kind == AbilityKind.Spell && AbilitySources.IsHeroUsable(a)))
            {
                // The 2026-12-19 kits store a power tier (the Life rules' P), no longer derived from the dead orb Cost;
                // a spell with no orb Cost (care package) may be tier 1.
                Assert.That(a.AbilityCurrencyCost, Is.InRange(a.Cost > 0 ? 2 : 1, 3), a.Id);
            }
        }

        [Test]
        public void Foe_only_abilities_cost_0()
        {
            foreach (var a in Real.Abilities.Values.Where(a => !HeroAction(a)))
                Assert.That(a.AbilityCurrencyCost, Is.EqualTo(0), a.Id);
            Assert.That(Real.Ability("enrage").AbilityCurrencyCost, Is.EqualTo(0));
            Assert.That(Real.Ability("charge_fireball").AbilityCurrencyCost, Is.EqualTo(0));
        }

        [TestCase("shield_bash", 1)]
        [TestCase("cleave", 1)]
        [TestCase("ninja_fang", 2)]
        [TestCase("marksman_execution_shot", 2)]
        [TestCase("shieldmaiden_valkyrie", 2)]
        [TestCase("meditate", 1)]
        [TestCase("heal", 2)]
        [TestCase("fireball", 3)]
        [TestCase("grenade_blast", 1)]
        public void Seeded_prices_follow_the_rule(string id, int segments)
        {
            Assert.That(Real.Ability(id).AbilityCurrencyCost, Is.EqualTo(segments));
        }

        [Test]
        public void Validation_is_clean_and_catches_a_bad_price()
        {
            Assert.That(ContentLoader.Validate(Real).Where(p => p.Contains("GG-T3341")), Is.Empty);
            var bash = Real.Ability("shield_bash");
            var enrage = Real.Ability("enrage");
            try
            {
                bash.AbilityCurrencyCost = BattleConfig.MaxAbilityCurrencyCost + 1; // 0 is allowed: it is the unset default and prices 1
                enrage.AbilityCurrencyCost = 1;
                var problems = ContentLoader.Validate(Real).Where(p => p.Contains("GG-T3341")).ToList();
                Assert.That(problems.Any(p => p.Contains("shield_bash")), Is.True);
                Assert.That(problems.Any(p => p.Contains("enrage")), Is.True);
            }
            finally
            {
                bash.AbilityCurrencyCost = 1;
                enrage.AbilityCurrencyCost = 0;
            }
        }

        [Test]
        public void A_skill_trains_for_its_segments()
        {
            Assert.That(Abilities.Price(Real.Ability("shield_bash")), Is.EqualTo(BattleConfig.SkillTrainBasePrice + BattleConfig.SkillTrainPricePerAbilityCurrency));
            Assert.That(Abilities.Price(Real.Ability("ninja_fang")), Is.EqualTo(BattleConfig.SkillTrainBasePrice + 2 * BattleConfig.SkillTrainPricePerAbilityCurrency));
        }
    }
}
