using System.Linq;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3522 (docs/ABILITY_ROSTER.md §2.2): every enemy family the threat map names carries the weakness that
    /// makes its counter real, so "prepare or brute force" holds and the Bestiary's element line (read from
    /// <see cref="ClassDef.Resistances"/>) teaches it. A foe may fear its family's element more (the lich, ×1.75), never less.</summary>
    public class EnemyCounterTagTests
    {
        [TestCase("Aquatic", DamageType.Lightning)]
        [TestCase("Undead", DamageType.Holy)]
        [TestCase("IceAffinity", DamageType.Fire)]
        [TestCase("PlantBased", DamageType.Fire)]
        public void Every_enemy_of_a_family_is_weak_to_its_counter(string tag, DamageType element)
        {
            var family = Real.Classes.Values.Where(d => d.Team == Team.Enemy && d.Tags.Contains(tag)).ToList();
            Assert.That(family, Is.Not.Empty, tag);
            foreach (var d in family)
            {
                Assert.That(d.Resistances.TryGetValue(element, out var m), Is.True, $"{d.Id} ({tag}) has no {element} weakness");
                Assert.That(m, Is.GreaterThanOrEqualTo(1.5f), $"{d.Id} ({tag}) {element} ×{m}");
            }
        }

        [TestCase("yeti")]
        [TestCase("icemauler")]
        [TestCase("hoarfrostpede")]
        public void Ice_foes_carry_the_IceAffinity_tag(string id) =>
            Assert.That(Real.TryClass(id)?.Tags, Does.Contain("IceAffinity"), id);

        [Test]
        public void Frogs_keep_their_poison_so_Antidote_answers_them()
        {
            var frogs = Real.Classes.Values.Where(d => d.Team == Team.Enemy && (d.Id.StartsWith("frog") || d.Id.StartsWith("toad"))).ToList();
            Assert.That(frogs, Is.Not.Empty);
            foreach (var d in frogs)
                Assert.That(d.Abilities, Does.Contain("toxic_skin"), d.Id);
        }
    }
}
