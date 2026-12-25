using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T1816 (BIBLE §9.0): every hero ability says how it targets and who it targets.</summary>
    public class TargetTextTests
    {
        [Test]
        public void Every_hero_ability_says_how_and_who_it_targets()
        {
            var ids = Real.Classes.Values.Where(c => c.Team == Team.Hero).SelectMany(c => c.Abilities).Distinct().ToList();
            Assert.That(ids, Is.Not.Empty);
            var blank = ids.Select(id => Real.Ability(id)).Where(a => a != null)
                .Where(a => string.IsNullOrWhiteSpace(TargetText.How(Real, a)) || string.IsNullOrWhiteSpace(TargetText.Who(Real, a)))
                .Select(a => a.Id).ToList();
            Assert.That(blank, Is.Empty, string.Join(", ", blank));
        }

        [Test]
        public void Reach_shape_and_side_come_from_the_data()
        {
            var melee = new AbilityDef { Mode = TargetMode.PickActor, Shape = TargetShape.SingleActor, Filter = TargetFilter.EnemyOnly, AdjacentOnly = true };
            Assert.That(TargetText.How(Real, melee), Does.Contain("[adjacent]"));
            Assert.That(TargetText.Who(Real, melee), Is.EqualTo("One foe."));

            var nova = new AbilityDef { Mode = TargetMode.Auto, Shape = TargetShape.Square, Radius = 1, Filter = TargetFilter.AllyOnly };
            Assert.That(TargetText.How(Real, nova), Does.Contain("3×3 square").And.Contain("9 tiles"));
            Assert.That(TargetText.Who(Real, nova), Does.Contain("up to 9").And.Contain("you included"));

            Assert.That(TargetText.Who(Real, new AbilityDef { Mode = TargetMode.Auto, Shape = TargetShape.AllEnemies }), Does.StartWith("Every foe"));
            Assert.That(TargetText.Cells(new TargetPattern { Shape = PatternShape.Row }), Is.EqualTo(BattleConfig.Cols));
        }
    }
}
