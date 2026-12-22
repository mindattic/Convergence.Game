using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>
    /// GG-T3723: the rules docs/gdd/04 and 06 state, held to the shipped content: a foe's charge can open a fight, a rest turn
    /// is real, a Ward takes a true wound, fliers come down, the Hierarch rises only while its Choir stands.
    /// The suite plays with the bar on (TestAssemblySetup), so this fixture turns it off and runs alone.
    /// </summary>
    [NonParallelizable]
    public class BattleRulesMatchDesignTests
    {
        private bool bar;

        [SetUp]
        public void RulesOn()
        {
            bar = BattleConfig.AbilityCurrencyEnabled;
            BattleConfig.AbilityCurrencyEnabled = false;
        }

        [TearDown]
        public void Restore() => BattleConfig.AbilityCurrencyEnabled = bar;

        private static (BattleState S, Unit Foe) Against(ContentDb db, params (string cls, int x, int y)[] foes)
        {
            var (s, _) = Battle(db, Stage(foes), ("knight", 1, 5), ("cleric", 3, 5));
            return (s, s.Living(Team.Enemy).First(u => u.Def.Id == foes[0].cls));
        }

        [Test]
        public void A_foe_charge_is_ready_at_the_start_and_a_use_empties_it()
        {
            var db = Real;
            var (_, templar) = Against(db, ("templar00", 2, 0));
            var smite = db.Ability("charge_smite");
            Assert.That(LifeRules.Charged(templar, smite), Is.True);
            LifeRules.Spend(templar, smite);
            Assert.That(LifeRules.RechargeFraction(templar, smite), Is.EqualTo(0f));
            Assert.That(LifeRules.StartTicks(smite), Is.LessThan(LifeRules.RechargeTicks(smite)), "a hero's spell still starts part full");
        }

        [Test]
        public void Silence_greys_a_skill_as_well_as_a_spell()
        {
            var db = Real;
            var (s, _) = Against(db, ("goblinthug00", 2, 0));
            var hero = s.Living(Team.Hero).First();
            var skill = db.Ability("ranged_quickshot");
            hero.Bar[0].AbilityId = skill.Id;
            hero.SkillCharge[skill.Id] = LifeRules.RechargeTicks(skill);
            var silenced = db.Buff("silenced");
            hero.Buffs.Add(new BuffInstance { Def = silenced, Remaining = silenced.Duration, SourceId = -1 });
            Assert.That(BattleEngine.GetSlotStatus(s, hero.Id, 0), Is.EqualTo(SlotStatus.Silenced));
        }

        [Test]
        public void Only_its_Choir_lets_the_Hierarch_rise()
        {
            var db = Real;
            var (s, boss) = Against(db, ("hierarch", 2, 0), ("templar00", 0, 0));
            boss.RuleBreak = RuleBreak.Undying;
            Assert.That(RuleBreakRules.HasThrall(s, boss), Is.False, "a templar is no singer");
            var (s2, boss2) = Against(db, ("hierarch", 2, 0), ("cultist01", 0, 0));
            boss2.RuleBreak = RuleBreak.Undying;
            Assert.That(RuleBreakRules.HasThrall(s2, boss2), Is.True);
            Assert.That(RuleBreakRules.IsThrall(s2, s2.Living(Team.Enemy).Single(u => u != boss2)), Is.True);
        }

        [Test]
        public void A_grounded_flier_steps_one_tile_and_dodges_no_pincer()
        {
            var db = Real;
            var (_, harpy) = Against(db, ("harpy01", 2, 0));
            Assert.That(harpy.MoveTiles, Is.EqualTo(harpy.Def.MoveRange));
            harpy.Buffs.Add(new BuffInstance { Def = db.Buff(BattleConfig.GroundedBuffId), Remaining = 1, SourceId = -1 });
            Assert.That(harpy.MoveTiles, Is.EqualTo(1));
            Assert.That(Formulas.AgileEvasionShare(harpy), Is.EqualTo(0f));
        }

        [Test]
        public void The_content_carries_the_rules()
        {
            var db = Real;
            foreach (var id in new[] { "grappling_hook", "ranged_quickshot", "skirmisher_retreat_shot" })
                Assert.That(db.Ability(id).GroundsFliers, Is.True, id);
            foreach (var id in new[] { "charge_smite", "charge_siege_shot" })
                Assert.That(db.Ability(id).RestTurns, Is.EqualTo(1), id);
            Assert.That(db.Buff("ward").TakesTrueWound, Is.True);
            foreach (var id in new[] { "cyclops01", "cyclops02", "naga00" })
                Assert.That(db.Class(id).HasTag("Boss"), Is.False, id);
        }
    }
}
