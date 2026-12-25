using Convergence.Core.Content;
using NUnit.Framework;

namespace Convergence.App.Tests
{
    /// <summary>GG-T3818: the router tells one hero, slot and piece from another, so Back and Equip land on the right list.</summary>
    public class EquipPagesTests
    {
        [Test]
        public void Each_hero_slot_and_piece_is_its_own_page()
        {
            string key = new EquipSlotPage("mage", EquipmentSlot.Head).RouteKey;
            Assert.That(new EquipSlotPage("mage", EquipmentSlot.Head).RouteKey, Is.EqualTo(key));
            Assert.That(new EquipSlotPage("mage", EquipmentSlot.Boots).RouteKey, Is.Not.EqualTo(key));
            Assert.That(new EquipSlotPage("knight", EquipmentSlot.Head).RouteKey, Is.Not.EqualTo(key));
            Assert.That(new EquipItemPage("mage", EquipmentSlot.Head, "cap").RouteKey, Is.Not.EqualTo(new EquipItemPage("mage", EquipmentSlot.Head, "helm").RouteKey));
            Assert.That(new EquipItemPage("mage", EquipmentSlot.Head, "cap", worn: true).RouteKey, Is.Not.EqualTo(new EquipItemPage("mage", EquipmentSlot.Head, "cap").RouteKey));
        }

        [Test]
        public void Equipping_goes_back_to_the_slots_list_or_puts_it_in_the_pieces_place()
        {
            var item = (new EquipItemPage("mage", EquipmentSlot.Head, "cap").RouteKey, true);
            var slot = new EquipSlotPage("mage", EquipmentSlot.Head).RouteKey;
            Assert.That(Crumbs.Plan(new[] { item, (slot, true), ("hub", false) }, slot), Is.EqualTo((1, false)));
            Assert.That(Crumbs.Plan(new[] { item, ("hub", false) }, slot), Is.EqualTo((1, true)));
        }
    }
}
