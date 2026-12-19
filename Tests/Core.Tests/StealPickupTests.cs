using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>
    /// GG-T3652 (docs/design/RESOURCE_REWORK.md): with the team bar off a won steal makes the robbed foe drop a battle pickup
    /// on a free tile beside it, never one that only fills the bar, and nothing when no tile beside it is free.
    /// The suite plays with the bar on (TestAssemblySetup), so this fixture turns it off and runs alone.
    /// </summary>
    [NonParallelizable]
    public class StealPickupTests
    {
        private bool abilities, bar;

        [SetUp]
        public void RulesOn()
        {
            abilities = BattleConfig.AbilitiesEnabled;
            bar = BattleConfig.AbilityCurrencyEnabled;
            BattleConfig.AbilitiesEnabled = true;
            BattleConfig.AbilityCurrencyEnabled = false;
        }

        [TearDown]
        public void Restore()
        {
            BattleConfig.AbilitiesEnabled = abilities;
            BattleConfig.AbilityCurrencyEnabled = bar;
        }

        private static ContentDb Db()
        {
            var db = Mini();
            db.Classes["knight"].BaseStats.Luck = 1000; // the Luck+Agility roll always wins
            db.Pickups["pk_mote"] = new PickupDef { Id = "pk_mote", Name = "Mote", Weight = 100, AbilityCurrency100s = 1 };
            db.Pickups["pk_tonic"] = new PickupDef { Id = "pk_tonic", Name = "Tonic", Weight = 1, HealFraction = 0.25f };
            return db;
        }

        private static PickupDroppedEvent[] Steal(BattleState s, Unit tank)
        {
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = "steal" };
            k.SkillCharge["steal"] = LifeRules.RechargeTicks(s.Content.TryAbility("steal"));
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = k.Pos });
            return ev.OfType<PickupDroppedEvent>().Where(e => e.FromUnitId == tank.Id).ToArray();
        }

        [Test]
        public void A_won_steal_drops_a_non_bar_pickup_on_a_free_tile_beside_the_foe()
        {
            var (s, _) = Battle(Db(), Stage(("tank", 2, 2)), ("knight", 2, 3), ("cleric", 5, 7));
            var tank = s.Units.Single(u => u.Def.Id == "tank");
            var drops = Steal(s, tank);
            Assert.That(drops, Has.Exactly(1).Items);
            Assert.That(drops[0].PickupId, Is.EqualTo("pk_tonic"), "a bar-only pickup is never drawn while the Life rules are on");
            Assert.That(Coord.Cardinals.Select(d => tank.Pos + d), Does.Contain(drops[0].At), "beside the foe");
            Assert.That(s.UnitAt(drops[0].At), Is.Null, "on a free tile");
            Assert.That(s.PickupAt(drops[0].At), Is.Not.Null);
        }

        [Test]
        public void A_won_steal_drops_nothing_when_no_tile_beside_the_foe_is_free()
        {
            var (s, _) = Battle(Db(), Stage(("tank", 0, 0), ("wolf", 1, 0)), ("knight", 0, 1), ("cleric", 5, 7));
            var tank = s.Units.Single(u => u.Def.Id == "tank");
            int before = s.Pickups.Count;
            Assert.That(Steal(s, tank), Is.Empty);
            Assert.That(s.Pickups.Count, Is.EqualTo(before));
        }
    }
}
