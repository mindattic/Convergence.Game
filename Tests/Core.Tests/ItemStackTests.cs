using System.Collections.Generic;
using System.Linq;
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
            var s = new SaveData { ItemFormat = 0 };
            s.Inventory[Potion] = 7;
            s.Inventory[Charm] = 2;
            ItemStacks.Migrate(TestKit.Real, s);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 1, 3, 3 }));
            Assert.That(ItemStacks.Of(TestKit.Real, s, Charm), Is.EqualTo(new[] { 1, 1 }));
            ItemStacks.Migrate(TestKit.Real, s);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 1, 3, 3 }), "a second run changes nothing");
        }

        [Test]
        public void Retired_orbs_and_fragments_turn_into_what_replaced_them()
        {
            var s = new SaveData();
            s.Inventory[ItemStacks.RetiredOrb] = 2;
            s.Inventory[ItemStacks.RetiredFragment] = 13;
            int tickets = s.Summon?.Tickets ?? 0;
            ItemStacks.Migrate(TestKit.Real, s);
            Assert.That(s.Count(ItemStacks.RetiredOrb) + s.Count(ItemStacks.RetiredFragment), Is.EqualTo(0));
            Assert.That(s.Count(DustEconomy.DustId), Is.EqualTo(2 * AbilityCurrencyRewards.HalcyonFindDust));
            Assert.That(s.Summon.Tickets, Is.EqualTo(tickets + 1));
            Assert.That(s.Summon.Fragments, Is.EqualTo(3));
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

        /// <summary>GG-T3663: a new game's bag already holds stacks (one per starting item slot), so it starts at the current
        /// format and a load never migrates it again.</summary>
        [Test]
        public void A_new_game_starts_at_the_stack_format_and_is_not_migrated()
        {
            var s = Progression.NewGame(TestKit.Real, "Stacks");
            Assert.That(s.ItemFormat, Is.EqualTo(ItemStacks.Format));
            var before = new Dictionary<string, int>(s.Inventory);
            Assert.That(before.Keys.Any(id => TestKit.Real.TryItem(id)?.IsStack == true), Is.True, "a starting bar holds a stack item");
            var back = SaveSync.Sync(SaveFiles.Deserialize(SaveFiles.Serialize(s)), TestKit.Real);
            Assert.That(back.ItemFormat, Is.EqualTo(ItemStacks.Format));
            Assert.That(back.Inventory, Is.EquivalentTo(before));
            foreach (var id in before.Keys.Where(id => TestKit.Real.TryItem(id)?.IsStack == true))
                Assert.That(ItemStacks.Of(TestKit.Real, back, id), Has.All.EqualTo(TestKit.Real.TryItem(id).StackSize), id);
        }

        /// <summary>GG-T3663: a save written before stacks (format 0) turns its counts into stacks on its first Sync, and only then.</summary>
        [Test]
        public void An_old_save_migrates_once_on_sync()
        {
            var s = Progression.NewGame(TestKit.Real, "Old");
            s.ItemFormat = 0;
            s.Inventory[Potion] = 7;
            s.Inventory[Charm] = 2;
            var back = SaveSync.Sync(SaveFiles.Deserialize(SaveFiles.Serialize(s)), TestKit.Real);
            Assert.That(back.ItemFormat, Is.EqualTo(ItemStacks.Format));
            Assert.That(ItemStacks.Of(TestKit.Real, back, Potion), Is.EqualTo(new[] { 1, 3, 3 }));
            Assert.That(ItemStacks.Of(TestKit.Real, back, Charm), Is.EqualTo(new[] { 1, 1 }));
            back = SaveSync.Sync(SaveFiles.Deserialize(SaveFiles.Serialize(back)), TestKit.Real);
            Assert.That(ItemStacks.Of(TestKit.Real, back, Potion), Is.EqualTo(new[] { 1, 3, 3 }), "a second load changes nothing");
            Assert.That(back.Count(Potion), Is.EqualTo(3));
        }
    }
}
