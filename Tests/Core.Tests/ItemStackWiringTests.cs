using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3656: item stacks wired into battle, shop, camp and the save switch.</summary>
    public class ItemStackWiringTests
    {
        private const string Potion = "healing_potion_basic";

        private static (SaveData s, HeroSave h) TwoPotionSlots()
        {
            var c = TestKit.Real;
            var s = Progression.NewGame(c, "Stacks");
            var h = s.Hero(s.Party[0]);
            while (h.Bar.Count < 2) h.Bar.Add(null);
            h.Bar[0] = h.Bar[1] = "item:" + Potion;
            s.Inventory[Potion] = 2;
            s.ItemUses[Potion] = new List<int> { 1 };
            return (s, h);
        }

        [Test]
        public void Each_item_slot_fights_with_its_own_stack_most_spent_first()
        {
            var (s, h) = TwoPotionSlots();
            var setup = BattleFactory.Build(TestKit.Real, s, TestKit.Real.CampaignStages()[0].Id, 7);
            Assert.That(setup.Party[0].Bar[0], Is.EqualTo("item:" + Potion + ":1:3"));
            Assert.That(setup.Party[0].Bar[1], Is.EqualTo("item:" + Potion + ":3:3"));
            Assert.That(h.Bar[0], Is.EqualTo("item:" + Potion), "the save's bar is untouched");

            var battle = BattleEngine.Create(TestKit.Real, setup, new List<BattleEvent>());
            var u = battle.Units.First(x => x.IsHero && x.Def.Id == h.ClassId);
            Assert.That(u.Bar[0].Charges, Is.EqualTo(1));
            Assert.That(u.Bar[0].MaxCharges, Is.EqualTo(3));
            Assert.That(u.Bar[1].Charges, Is.EqualTo(3));
        }

        [Test]
        public void Battle_spends_each_stack_and_a_used_up_stack_empties_its_slot()
        {
            var (s, h) = TwoPotionSlots();
            var battle = BattleEngine.Create(TestKit.Real, BattleFactory.Build(TestKit.Real, s, TestKit.Real.CampaignStages()[0].Id, 7), new List<BattleEvent>());
            var u = battle.Units.First(x => x.IsHero && x.Def.Id == h.ClassId);
            u.Bar[0].Charges = 0;
            u.Bar[1].Charges = 2;
            battle.Phase = BattlePhase.Defeat;
            BattleFactory.Commit(TestKit.Real, s, battle);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 2 }));
            Assert.That(h.Bar[0], Is.Null, "the spent stack's slot is empty");
            Assert.That(h.Bar[1], Is.EqualTo("item:" + Potion));
        }

        [Test]
        public void Selling_takes_the_most_spent_stack_first_at_its_own_price()
        {
            var (s, _) = TwoPotionSlots();
            var item = TestKit.Real.TryItem(Potion);
            Assert.That(Shop.SellValue(s, item, 1), Is.EqualTo(ItemStacks.SellPrice(item, 1)));
            Assert.That(Shop.Sell(TestKit.Real, s, new Dictionary<string, int> { [Potion] = 1 }).Ok, Is.True);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 3 }));
        }

        [Test]
        public void Camp_use_spends_one_use_of_the_most_spent_stack()
        {
            var (s, _) = TwoPotionSlots();
            Assert.That(ItemStacks.UseOne(TestKit.Real, s, Potion), Is.True);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 3 }));
            Assert.That(ItemStacks.UseOne(TestKit.Real, s, Potion), Is.True);
            Assert.That(ItemStacks.Of(TestKit.Real, s, Potion), Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void A_slot_with_no_stack_left_fights_empty_handed()
        {
            var (s, h) = TwoPotionSlots();
            s.Inventory[Potion] = 1;
            var setup = BattleFactory.Build(TestKit.Real, s, TestKit.Real.CampaignStages()[0].Id, 7);
            Assert.That(setup.Party[0].Bar[1], Is.EqualTo("item:" + Potion + ":0:3"));
        }
    }
}
