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
    /// GG-T3653 (docs/design/RESOURCE_REWORK.md): the bar abilities re-specced in Life terms, played from their real
    /// abilities.json rows. Meditate heals the monk <see cref="AbilityDef.HealMaxLifeShare"/> (20%) of max Life, Soul Siphon's
    /// drain mends the ritualist within the spell restore cap, and Overdrive Tap lays Silenced.
    /// The suite plays with the bar on (TestAssemblySetup), so this fixture turns it off and runs alone.
    /// </summary>
    [NonParallelizable]
    public class BarAbilityLifeTests
    {
        private bool bar;

        [SetUp]
        public void RulesOn()
        {
            bar = BattleConfig.AbilityCurrencyEnabled;
            BattleConfig.AbilityCurrencyEnabled = false;
        }

        [Test]
        public void Aura_casks_are_not_offered_while_the_team_bar_is_off()
        {
            Assert.That(Convergence.Meta.Features.OffersCaravan(Convergence.Meta.CaravanUpgrades.AuraCasks), Is.False);
            Assert.That(Convergence.Meta.Features.OffersCaravan(Convergence.Meta.CaravanUpgrades.MedicWagon), Is.True);
        }

        [TearDown]
        public void Restore()
        {
            BattleConfig.AbilityCurrencyEnabled = bar;
        }

        private static ContentDb Db()
        {
            var db = Mini();
            foreach (var id in new[] { "meditate", "ritualist_soul_siphon", "fieldeng_overdrive" }) db.Abilities[id] = Real.Abilities[id];
            db.Buffs["silenced"] = Real.Buffs["silenced"];
            return db;
        }

        private static (BattleState s, Unit k, Unit tank) Board()
        {
            var (s, _) = Battle(Db(), Stage(("tank", 2, 1)), ("knight", 2, 5), ("cleric", 6, 7));
            return (s, Hero(s, "knight"), s.Units.Single(u => u.Def.Id == "tank"));
        }

        private static List<BattleEvent> Use(BattleState s, Unit k, string id, Coord target)
        {
            k.Bar[0] = new AbilitySlot { AbilityId = id };
            var a = s.Content.TryAbility(id);
            if (LifeRules.Recharges(a)) k.SkillCharge[id] = LifeRules.RechargeTicks(a);
            return BattleEngine.Apply(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = target });
        }

        private static int HealedOn(List<BattleEvent> ev, Unit u) =>
            ev.OfType<HealedEvent>().Where(e => e.TargetId == u.Id).Sum(e => e.Amount);

        [Test]
        public void Meditate_heals_the_caster_a_fifth_of_max_Life()
        {
            var (s, k, _) = Board();
            Assert.That(s.Content.TryAbility("meditate").HealMaxLifeShare, Is.EqualTo(0.2f));
            k.Hp = k.MaxHp / 2;
            int before = k.Hp;
            var ev = Use(s, k, "meditate", k.Pos);
            int expected = Triggers.FloorScaled(k.MaxHp, 0.2f);
            Assert.That(HealedOn(ev, k), Is.EqualTo(expected));
            Assert.That(k.Hp, Is.EqualTo(before + expected));
        }

        [Test]
        public void Soul_Siphon_drains_a_foe_and_mends_the_caster_within_the_restore_cap()
        {
            var (s, k, tank) = Board();
            var siphon = s.Content.TryAbility("ritualist_soul_siphon");
            Assert.That(siphon.StealsAbilityCurrency, Is.False, "the bar steal is gone");
            int cost = LifeRules.LifeCostHp(siphon, k);
            int cap = LifeRules.RestoreCap(cost);
            Assume.That(cap, Is.GreaterThan(0));
            k.Hp = k.MaxHp - 2 * cost;
            int tankBefore = tank.Hp;
            var ev = Use(s, k, "ritualist_soul_siphon", tank.Pos);
            Assert.That(tank.Hp, Is.LessThan(tankBefore), "the foe is drained");
            int healed = HealedOn(ev, k);
            Assert.That(healed, Is.GreaterThan(0), "the drain mends the caster");
            Assert.That(healed, Is.LessThanOrEqualTo(cap), "never more than the spell restore cap");
            Assert.That(HealedOn(ev, tank), Is.Zero, "a drain never mends the foe");
        }

        [Test]
        public void Overdrive_strikes_and_silences_the_foe()
        {
            var (s, k, tank) = Board();
            int tankBefore = tank.Hp;
            var ev = Use(s, k, "fieldeng_overdrive", tank.Pos);
            Assert.That(tank.Hp, Is.LessThan(tankBefore));
            Assert.That(tank.HasBuff("silenced"), Is.True);
            Assert.That(ev.OfType<BuffAppliedEvent>().Any(e => e.UnitId == tank.Id && e.BuffId == "silenced"), Is.True);
        }
    }
}
