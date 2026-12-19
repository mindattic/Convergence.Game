using System.Linq;
using Convergence.Core.Battle;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>
    /// GG-T3607 (owner 2026-12-19, GG-T3520): any of the 4 loadout cells can hold an item stack. A tap uses one from the stack,
    /// the cell greys at 0 (OutOfCharges), and an item works while <see cref="BattleConfig.AbilitiesEnabled"/> is off
    /// (GG-T3490), so a potion works before GG-T3524 turns abilities on.
    /// </summary>
    public class BarItemSlotTests
    {
        private bool abilities;

        [SetUp]
        public void AbilitiesOff()
        {
            abilities = BattleConfig.AbilitiesEnabled;
            BattleConfig.AbilitiesEnabled = false;
        }

        [TearDown]
        public void Restore() => BattleConfig.AbilitiesEnabled = abilities;

        private static (BattleState s, Unit c) Board(int charges)
        {
            var (s, _) = Battle(Mini(), Stage(("wolf", 0, 0)), ("knight", 5, 7), ("cleric", 4, 7));
            var c = Hero(s, "cleric");
            c.Bar[3] = new AbilitySlot { ItemId = "potion", Charges = charges, MaxCharges = 9 };
            return (s, c);
        }

        [Test]
        public void An_item_stack_in_a_loadout_slot_is_ready_with_abilities_off()
        {
            var (s, c) = Board(2);
            Assert.That(BattleEngine.GetSlotStatus(s, c.Id, 3), Is.EqualTo(SlotStatus.Ready));
        }

        [Test]
        public void A_spell_slot_stays_locked_with_abilities_off()
        {
            var (s, c) = Board(2);
            c.Bar[0] = new AbilitySlot { AbilityId = "heal" };
            Assert.That(BattleEngine.GetSlotStatus(s, c.Id, 0), Is.EqualTo(SlotStatus.Locked));
        }

        [Test]
        public void A_tap_uses_one_from_the_stack_and_it_resolves()
        {
            var (s, c) = Board(2);
            c.Hp = 1;
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = c.Id, Slot = 3, Target = c.Pos });
            Assert.That(ev.OfType<ItemUsedEvent>().Single().ChargesLeft, Is.EqualTo(1));
            Assert.That(c.Bar[3].Charges, Is.EqualTo(1));
            Assert.That(c.Hp, Is.GreaterThan(1), "the potion heals with abilities off");
        }

        [Test]
        public void An_empty_stack_is_out_of_charges_and_refused()
        {
            var (s, c) = Board(0);
            Assert.That(BattleEngine.GetSlotStatus(s, c.Id, 3), Is.EqualTo(SlotStatus.OutOfCharges));
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = c.Id, Slot = 3, Target = c.Pos });
            Assert.That(ev.OfType<ItemUsedEvent>(), Is.Empty);
            Assert.That(c.Bar[3].Charges, Is.EqualTo(0));
        }
    }
}
