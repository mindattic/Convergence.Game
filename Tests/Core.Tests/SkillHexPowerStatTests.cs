using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T2968: a Skill Hex ability's power scales with the corner stat of the wedge it sits in (the one
    /// SkillHexView colours it by), so an INT-wedge move hits with INT and a STR-wedge move with STR.</summary>
    public class SkillHexPowerStatTests
    {
        [TestCase("engineer_overclock", "INT")] // shock_wave sits exactly on the INT/VIT line, so it takes the wedge's first corner
        [TestCase("cleave", "STR")]
        [TestCase("speedster_blitz", "SPD")]
        [TestCase("ninja_fang", "AGI")]
        [TestCase("slow", "WIS")]
        [TestCase("shield_bash", "VIT")]
        public void A_hex_ability_scales_with_its_wedge_corner(string abilityId, string stat)
        {
            Assert.That(Real.Abilities[abilityId].PowerStat, Is.EqualTo(stat));
            Assert.That(Formulas.PowerStatId(Real.Abilities[abilityId]), Is.EqualTo(stat));
        }

        [Test]
        public void Every_corner_stat_has_moves_and_centre_moves_have_none()
        {
            var placed = Real.SkillHex.Nodes.Where(n => n.Kind == SkillHexNodeKind.Ability).Select(n => Real.Abilities[n.Ability]).ToList();
            foreach (var s in SkillHexContent.StatIds)
                Assert.That(placed.Count(a => a.PowerStat == s), Is.GreaterThan(10), s);
            Assert.That(Real.Abilities["mass_heal"].PowerStat, Is.Null, "the centre leans to no corner");
        }

        [Test]
        public void Off_the_board_physical_uses_str_and_the_rest_int()
        {
            Assert.That(Formulas.PowerStatId(new AbilityDef { DamageType = DamageType.Physical }), Is.EqualTo("STR"));
            Assert.That(Formulas.PowerStatId(new AbilityDef { DamageType = DamageType.Fire }), Is.EqualTo("INT"));
        }

        [Test]
        public void The_power_stat_value_reads_the_named_stat()
        {
            var s = new Stats { Vitality = 1, Strength = 2, Agility = 3, Speed = 4, Wisdom = 5, Intelligence = 6 };
            Assert.That(Formulas.PowerStatValue(new AbilityDef { PowerStat = "INT", DamageType = DamageType.Physical }, s), Is.EqualTo(6f));
            Assert.That(Formulas.PowerStatValue(new AbilityDef { PowerStat = "SPD" }, s), Is.EqualTo(4f));
            Assert.That(Formulas.PowerStatValue(new AbilityDef { PowerStat = "VIT" }, s), Is.EqualTo(1f));
        }
    }
}
