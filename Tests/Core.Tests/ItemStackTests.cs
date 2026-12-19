using System.Collections.Generic;
using Convergence.Meta;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3630 (RESOURCE_REWORK decision 8): consumables are stacks spent until gone, never merged or refilled.</summary>
    public class ItemStackTests
    {
        private const string Potion = "healing_potion_basic", Charm = "revival_charm";

        [Test]
        public void Most_consumables_hold_three_uses_and_the_revival_charm_one()
        {
            Assert.That(TestKit.Real.TryItem(Potion).StackSize, Is.EqualTo(3));
            Assert.That(TestKit.Real.TryItem(Charm).StackSize, Is.EqualTo(1));
            Assert.That(TestKit.Real.TryItem("smoke_bomb").StackSize, Is.EqualTo(1));
        }

        [Test]
        public void Old_counts_migrate_into_stacks_once()
        {
            var s = new SaveData();
            s.Inventory[Potion] = 7;
            s.Inventory[Charm] = 2;
            ItemStacks.Migrate(TestKit.Real, s);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 1, 3, 3 }));
            Assert.That(ItemStacks.Of(TestKit.Real, s, Charm), Is.EqualTo(new[] { 1, 1 }));
            ItemStacks.Migrate(TestKit.Real, s);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 1, 3, 3 }), "a second run changes nothing");
        }

        [Test]
        public void A_save_written_before_stacks_reads_format_zero()
        {
            var s = JsonConvert.DeserializeObject<SaveData>("{\"Inventory\":{\"" + Potion + "\":4}}");
            Assert.That(s.ItemFormat, Is.EqualTo(0));
            ItemStacks.Migrate(TestKit.Real, s);
            Assert.That(s.ItemFormat, Is.EqualTo(ItemStacks.Format));
            var again = JsonConvert.DeserializeObject<SaveData>(JsonConvert.SerializeObject(s));
            Assert.That(again.ItemFormat, Is.EqualTo(ItemStacks.Format));
            Assert.That(ItemStacks.Of(TestKit.Real, again, Potion), Is.EqualTo(new[] { 1, 3 }));
        }

        [Test]
        public void New_stacks_never_merge_with_a_part_used_one()
        {
            var s = new SaveData { ItemFormat = ItemStacks.Format };
            s.AddItem(Potion, 1);
            Assert.That(ItemStacks.Spend(TestKit.Real, s, Potion, 3, 1), Is.True);
            s.AddItem(Potion, 1);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 1, 3 }));
            Assert.That(ItemStacks.UsesLeft(TestKit.Real, s, Potion), Is.EqualTo(4));
        }

        [Test]
        public void A_stack_never_refills()
        {
            var s = new SaveData { ItemFormat = ItemStacks.Format };
            s.AddItem(Potion, 1);
            ItemStacks.Spend(TestKit.Real, s, Potion, 3, 1);
            Assert.That(ItemStacks.Spend(TestKit.Real, s, Potion, 1, 3), Is.False);
            Assert.That(ItemStacks.Spend(TestKit.Real, s, Potion, 1, 1), Is.False);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void Spending_to_empty_takes_the_stack_away()
        {
            var s = new SaveData { ItemFormat = ItemStacks.Format };
            s.AddItem(Potion, 2);
            ItemStacks.Spend(TestKit.Real, s, Potion, 3, 2);
            ItemStacks.Spend(TestKit.Real, s, Potion, 2, 1);
            ItemStacks.Spend(TestKit.Real, s, Potion, 1, 0);
            Assert.That(s.Count(Potion), Is.EqualTo(1));
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 3 }));
            ItemStacks.Spend(TestKit.Real, s, Potion, 3, 0);
            Assert.That(s.Count(Potion), Is.EqualTo(0));
            Assert.That(s.ItemUses.ContainsKey(Potion), Is.False);
        }

        [Test]
        public void A_stack_sells_for_its_share_of_half_the_price()
        {
            var potion = TestKit.Real.TryItem(Potion); // BaseCost 25: a full stack 12
            Assert.That(ItemStacks.SellPrice(potion, 3), Is.EqualTo(12));
            Assert.That(ItemStacks.SellPrice(potion, 2), Is.EqualTo(8));
            Assert.That(ItemStacks.SellPrice(potion, 1), Is.EqualTo(4));
            Assert.That(ItemStacks.SellPrice(TestKit.Real.TryItem(Charm), 1), Is.EqualTo(225));
        }

        [Test]
        public void Removing_a_stack_takes_that_one()
        {
            var s = new SaveData { ItemFormat = ItemStacks.Format };
            s.AddItem(Potion, 3);
            ItemStacks.Spend(TestKit.Real, s, Potion, 3, 1);
            ItemStacks.Spend(TestKit.Real, s, Potion, 3, 2);
            Assert.That(ItemStacks.Remove(TestKit.Real, s, Potion, 3), Is.True);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(ItemStacks.Remove(TestKit.Real, s, Potion, 3), Is.False);
            Assert.That(ItemStacks.Remove(TestKit.Real, s, Potion, 1), Is.True);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void A_hand_in_takes_whole_stacks_most_spent_first()
        {
            var s = new SaveData { ItemFormat = ItemStacks.Format };
            s.AddItem(Potion, 3);
            ItemStacks.Spend(TestKit.Real, s, Potion, 3, 1);
            s.AddItem(Potion, -2);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 3 }), "the part-used stack and one full one went");
            Assert.That(ItemStacks.UsesLeft(TestKit.Real, s, Potion), Is.EqualTo(3));
        }

        [Test]
        public void Granted_and_crafted_items_arrive_as_full_stacks()
        {
            var s = new SaveData { ItemFormat = ItemStacks.Format };
            s.AddItem(Potion, 1);
            ItemStacks.Spend(TestKit.Real, s, Potion, 3, 1);
            s.AddItem(Potion, 2);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 1, 3, 3 }));
        }

        [Test]
        public void MaxStack_caps_stacks_not_uses()
        {
            var potion = TestKit.Real.TryItem(Potion);
            var s = new SaveData { ItemFormat = ItemStacks.Format };
            Assert.That(Shop.MaxBuy(s, potion), Is.EqualTo(potion.MaxStack));
            s.AddItem(Potion, 2);
            Assert.That(Shop.MaxBuy(s, potion), Is.EqualTo(potion.MaxStack - 2));
            ItemStacks.Spend(TestKit.Real, s, Potion, 3, 1);
            Assert.That(Shop.MaxBuy(s, potion), Is.EqualTo(potion.MaxStack - 2), "a part-used stack still takes its place");
        }
    }
}
