using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3632: heroes wear Head, Torso, Gloves and Boots only. Gear a save still has in a retired slot goes back to
    /// the bag on load, sells for full price, and no hero is lost.</summary>
    public class RetiredGearSlotTests
    {
        private static ContentDb Real => TestKit.Real;

        private static ItemDef First(EquipmentSlot slot) =>
            Real.Items.Values.Where(i => i.Type == ItemType.Equipment && i.Slot == slot && i.BaseCost > 0).OrderBy(i => i.Id).First();

        private static SaveData SaveWearingRetiredGear(out HeroSave h, out ItemDef weapon, out ItemDef legs, out ItemDef ring, out ItemDef gloves)
        {
            var s = Progression.NewGame(Real, "Retired");
            h = s.Roster[0];
            weapon = First(EquipmentSlot.Weapon);
            legs = First(EquipmentSlot.Legs);
            ring = First(EquipmentSlot.Ring1);
            gloves = First(EquipmentSlot.Gloves);
            h.WeaponId = weapon.Id;
            h.WeaponDurability = weapon.Durability;
            h.Armor[EquipmentSlot.Legs] = new EquippedArmor { ItemId = legs.Id, Durability = legs.Durability, Mastery = 1f };
            h.Armor[EquipmentSlot.Gloves] = new EquippedArmor { ItemId = gloves.Id, Durability = gloves.Durability, Mastery = 1f };
            h.Jewelry[EquipmentSlot.Ring2] = ring.Id;
            return s;
        }

        [Test]
        public void Only_the_four_slots_take_gear()
        {
            Assert.That(Equipment.AllSlots, Is.EqualTo(new[] { EquipmentSlot.Head, EquipmentSlot.Torso, EquipmentSlot.Gloves, EquipmentSlot.Boots }));
            Assert.That(Equipment.Fits(First(EquipmentSlot.Weapon), EquipmentSlot.Weapon), Is.False);
            Assert.That(Equipment.Fits(First(EquipmentSlot.Necklace), EquipmentSlot.Necklace), Is.False);
            Assert.That(Equipment.Fits(First(EquipmentSlot.Gloves), EquipmentSlot.Gloves), Is.True);
        }

        [Test]
        public void Equipping_a_retired_slot_is_refused()
        {
            var s = Progression.NewGame(Real, "Retired");
            var h = s.Roster[0];
            var weapon = First(EquipmentSlot.Weapon);
            s.AddItem(weapon.Id, 1);

            Assert.That(Equipment.Equip(Real, s, h, EquipmentSlot.Weapon, weapon.Id).Ok, Is.False);
            Assert.That(h.WeaponId, Is.Null);
            Assert.That(s.Count(weapon.Id), Is.EqualTo(1));
        }

        [Test]
        public void Load_returns_retired_slot_gear_to_the_bag_and_keeps_every_hero()
        {
            var s = SaveWearingRetiredGear(out var h, out var weapon, out var legs, out var ring, out var gloves);
            var heroes = s.Roster.Select(x => x.ClassId).ToList();
            int weapons = s.Count(weapon.Id), legsHeld = s.Count(legs.Id), rings = s.Count(ring.Id);

            SaveSync.Sync(s, Real);

            Assert.That(s.Roster.Select(x => x.ClassId), Is.EqualTo(heroes));
            Assert.That(h.WeaponId, Is.Null);
            Assert.That(h.Armor.ContainsKey(EquipmentSlot.Legs), Is.False);
            Assert.That(h.Jewelry, Is.Empty);
            Assert.That(h.Armor[EquipmentSlot.Gloves].ItemId, Is.EqualTo(gloves.Id));
            Assert.That(s.Count(weapon.Id), Is.EqualTo(weapons + 1));
            Assert.That(s.Count(legs.Id), Is.EqualTo(legsHeld + 1));
            Assert.That(s.Count(ring.Id), Is.EqualTo(rings + 1));
        }

        [Test]
        public void Returning_retired_gear_is_idempotent()
        {
            var s = SaveWearingRetiredGear(out _, out var weapon, out _, out _, out _);
            SaveSync.Sync(s, Real);
            int after = s.Count(weapon.Id);

            SaveSync.Sync(s, Real);

            Assert.That(s.Count(weapon.Id), Is.EqualTo(after));
        }

        [Test]
        public void An_unknown_item_in_a_retired_slot_never_throws()
        {
            var s = Progression.NewGame(Real, "Retired");
            var h = s.Roster[0];
            h.WeaponId = "no_such_weapon";
            h.Jewelry[EquipmentSlot.Necklace] = "no_such_necklace";
            h.Armor[EquipmentSlot.Legs] = null;

            Assert.DoesNotThrow(() => SaveSync.Sync(s, Real));
            Assert.That(s.Roster, Does.Contain(h));
            Assert.That(h.WeaponId, Is.Null);
            Assert.That(h.Jewelry, Is.Empty);
            Assert.That(h.Armor.ContainsKey(EquipmentSlot.Legs), Is.False);
        }

        [Test]
        public void Retired_gear_sells_for_full_price_even_worn()
        {
            var weapon = Real.Items.Values.First(i => i.IsRetiredGear && i.BaseCost > 0 && i.Durability > 1);

            Assert.That(Shop.SellPrice(weapon), Is.EqualTo(weapon.BaseCost));
            Assert.That(Shop.WornSellPrice(weapon, 1), Is.EqualTo(weapon.BaseCost));
            Assert.That(Shop.CanSell(weapon), Is.True);
            Assert.That(Shop.Stock(Real).Any(i => i.IsRetiredGear), Is.False);
        }
    }
}
