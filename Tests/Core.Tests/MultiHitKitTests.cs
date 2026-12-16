using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3244: multi-hit skills and spells (each hit from a walled side knocks a pip off) are spread across the
    /// hero kits, so most classes carry an armor-chipping option. The exceptions answer plate another way (Sunder,
    /// weapon-granted Sundering Blow, Shredded) or deal no damage at all.</summary>
    public class MultiHitKitTests
    {
        private static readonly Dictionary<string, int> MultiHit = new Dictionary<string, int>
        {
            ["combobrawler_onetwoflurry"] = 2,
            ["ninja_fang"] = 3,
            ["duelist_exploit_opening"] = 3,
            ["duelist_probingthrust"] = 2,
            ["ranged_quickshot"] = 2,
            ["machinist_turret"] = 3,
            ["skirmisher_hitandrun"] = 2,
            ["skirmishmenders_guardiansrush"] = 2,
            ["frost"] = 2,
        };

        private static readonly HashSet<string> Exceptions = new HashSet<string>
        {
            // no damaging skill: healers and support
            "alchemist", "cleric", "doctor", "tactician", "sage", "whitewitch", "monstertamer",
            // shield and heavy-weapon lines: Sunder, Sundering Blow from their weapons
            "knight", "defender", "paladin", "shieldmaiden", "warchief", "tank", "warden", "myrmidon", "darktemplar", "jadeknight",
            "barbarian", "basher", "bruiser", "pandagirl", "odachi", "druidbrawler",
            // Shredded and drain kits
            "slasher", "ripper", "vampire",
        };

        [Test]
        public void The_multi_hit_set_has_its_hit_counts()
        {
            foreach (var kv in MultiHit)
                Assert.That(Real.Ability(kv.Key).Hits, Is.EqualTo(kv.Value), kv.Key);
        }

        [Test]
        public void Every_hero_class_reaches_a_multi_hit_option_or_is_a_listed_exception()
        {
            var heroes = Real.Classes.Values.Where(c => c.Team == Team.Hero).ToList();
            Assert.That(heroes, Is.Not.Empty);
            foreach (var c in heroes)
            {
                bool multi = c.Abilities.Any(id => Real.TryAbility(id)?.Hits > 1);
                if (Exceptions.Contains(c.Id)) continue;
                Assert.That(multi, Is.True, $"{c.Id} has no Hits > 1 ability and is not a listed exception");
            }
            int covered = heroes.Count(c => c.Abilities.Any(id => Real.TryAbility(id)?.Hits > 1));
            Assert.That(covered, Is.GreaterThan(heroes.Count / 2), "most hero classes carry a multi-hit option");
        }

        [Test]
        public void Every_real_ability_keeps_hits_in_range_and_multi_hits_deal_damage()
        {
            foreach (var a in Real.Abilities.Values)
            {
                Assert.That(a.Hits, Is.InRange(1, 6), a.Id);
                if (a.Hits > 1) Assert.That(a.BaseDamage, Is.GreaterThan(0), a.Id);
            }
            Assert.That(ContentLoader.Validate(Real).Where(p => p.Contains("Hits")), Is.Empty);
        }

        [Test]
        public void Element_variants_of_a_multi_hit_skill_keep_its_hits()
        {
            var fang = Real.Ability("ninja_fang");
            foreach (var c in new[] { "blackninja", "blueninja", "redninja", "chromaninja" })
                Assert.That(fang.ForCaster(Real.Classes[c]).Hits, Is.EqualTo(3), c);
        }
    }
}
