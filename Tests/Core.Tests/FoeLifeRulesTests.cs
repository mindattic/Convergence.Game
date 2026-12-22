using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>
    /// GG-T3645 (RESOURCE_REWORK decision 6): foes play by the heroes' Life rules. A foe skill recharges on the battle clock
    /// from half, a foe spell costs the foe's own Life as it starts (the life-price float) and the brain skips one whose cost
    /// is not under its current Life; foe CooldownTurns is read only with the team bar on.
    /// </summary>
    [NonParallelizable] // turns the team bar off, which the rest of the suite plays with on (TestAssemblySetup)
    public class FoeLifeRulesTests
    {
        private bool bar;

        [SetUp]
        public void RulesOn()
        {
            bar = BattleConfig.AbilityCurrencyEnabled;
            BattleConfig.AbilityCurrencyEnabled = false;
        }

        [TearDown]
        public void Restore()
        {
            BattleConfig.AbilityCurrencyEnabled = bar;
        }

        private static (BattleState s, Unit witch, AbilityDef bolt) Board(AbilityKind kind)
        {
            var db = Mini();
            db.Abilities["charge_bolt"].Kind = kind;
            db.Abilities["charge_bolt"].BaseDamage = 5;
            var (s, _) = Battle(db, Stage(("witch", 2, 0)), ("knight", 5, 7), ("cleric", 0, 7));
            var witch = Enemy(s, "witch");
            var bolt = s.Content.TryAbility("charge_bolt");
            if (kind == AbilityKind.Spell) witch.SkillCharge[bolt.Id] = LifeRules.RechargeTicks(bolt); // GG-T3668: spells recharge too
            return (s, witch, bolt);
        }

        private static Unit Enemy(BattleState s, string cls) => s.Units.First(u => u.Def.Id == cls && u.Alive);

        /// <summary>Brings the witch's icon to the trigger and runs the clock one forfeit.</summary>
        private static List<BattleEvent> WitchActs(BattleState s, Unit witch)
        {
            s.TurnEntryOf(witch.Id).Ip = BattleConfig.BarLength - 1;
            return BattleEngine.Apply(s, new ForfeitTurnForAbilityCurrencyCommand());
        }

        [Test]
        public void A_foe_that_cannot_afford_its_spell_does_not_cast_it()
        {
            var (s, witch, bolt) = Board(AbilityKind.Spell);
            int cost = LifeRules.LifeCostHp(bolt, witch);
            Assert.That(cost, Is.GreaterThan(0));
            witch.Hp = cost;
            Assert.That(EnemyPlanner.Ready(witch, bolt), Is.False, "cost equal to Life: not castable");
            Assert.That(EnemyPlanner.PlanCast(s, witch, false), Is.Null);
            var ev = WitchActs(s, witch);
            Assert.That(ev.OfType<CastQueuedEvent>().Any(q => q.CasterId == witch.Id), Is.False, "the brain skipped the spell");
            Assert.That(ev.OfType<DamagedEvent>().Any(d => d.TargetId == witch.Id && d.NoteId == "life-price"), Is.False);
            witch.Hp = cost + 1;
            Assert.That(EnemyPlanner.Ready(witch, bolt), Is.True, "one Life over the cost: castable");
        }

        [Test]
        public void A_foe_spell_pays_its_Life_cost_as_it_starts()
        {
            var (s, witch, bolt) = Board(AbilityKind.Spell);
            int cost = LifeRules.LifeCostHp(bolt, witch);
            int before = witch.Hp;
            var ev = WitchActs(s, witch);
            Assert.That(ev.OfType<CastQueuedEvent>().Any(q => q.CasterId == witch.Id), Is.True, "it charges its spell");
            var price = ev.OfType<DamagedEvent>().SingleOrDefault(d => d.TargetId == witch.Id && d.NoteId == "life-price");
            Assert.That(price, Is.Not.Null, "the life-price float shows the cost");
            Assert.That(price.Amount, Is.EqualTo(cost));
            Assert.That(price.HpAfter, Is.EqualTo(before - cost), "a casting foe visibly weakens itself");
            Assert.That(witch.Cooldowns.ContainsKey(bolt.Id), Is.False, "CooldownTurns unread under the Life rules");
        }

        [Test]
        public void A_foe_skill_recharges_from_half_and_a_use_empties_it()
        {
            var (s, witch, bolt) = Board(AbilityKind.Skill);
            int full = LifeRules.RechargeTicks(bolt);
            Assert.That(LifeRules.StartTicks(bolt), Is.EqualTo(full / 2).Within(1), "a foe skill starts half charged");
            Assert.That(LifeRules.Charged(witch, bolt), Is.True, "but its telegraphed charge starts ready (GG-T3723)");
            witch.SkillCharge[bolt.Id] = full / 2;
            Assert.That(LifeRules.Charged(witch, bolt), Is.False);
            Assert.That(EnemyPlanner.PlanCast(s, witch, false), Is.Null, "half charged: it acts normally");

            int start = LifeRules.ChargeTicks(witch, bolt);
            long clock = s.Clock;
            BattleEngine.Apply(s, new ForfeitTurnForAbilityCurrencyCommand());
            Assert.That(s.Clock, Is.GreaterThan(clock));
            Assert.That(witch.SkillCharge.ContainsKey(bolt.Id), Is.True, "the foe's kit is tracked on the clock");
            Assert.That(LifeRules.ChargeTicks(witch, bolt), Is.GreaterThan(start).And.LessThanOrEqualTo(full), "it recharges on the battle clock");

            witch.SkillCharge[bolt.Id] = full;
            Assert.That(EnemyPlanner.Ready(witch, bolt), Is.True);
            int hp = witch.Hp;
            var ev = WitchActs(s, witch);
            Assert.That(ev.OfType<CastQueuedEvent>().Any(q => q.CasterId == witch.Id), Is.True, "charged: it casts");
            Assert.That(LifeRules.ChargeTicks(witch, bolt), Is.LessThan(full / 2), "the use emptied it");
            Assert.That(ev.OfType<DamagedEvent>().Any(d => d.TargetId == witch.Id && d.NoteId == "life-price"), Is.False, "a skill costs no Life");
            Assert.That(witch.Hp, Is.EqualTo(hp));
        }

        [Test]
        public void With_the_team_bar_on_foe_CooldownTurns_gates_as_before()
        {
            BattleConfig.AbilityCurrencyEnabled = true;
            var (s, witch, bolt) = Board(AbilityKind.Spell);
            witch.Cooldowns[bolt.Id] = 2;
            Assert.That(EnemyPlanner.Ready(witch, bolt), Is.False);
            witch.Cooldowns[bolt.Id] = 0;
            witch.Hp = 1;
            Assert.That(EnemyPlanner.Ready(witch, bolt), Is.True, "no Life price with the bar on");
        }
    }
}
