using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3229: a move the hero's worn gear grants is a battle slot after the bar, in the Abilities tab's Gear
    /// folder; it is live while its piece is held and intact, its cooldown is a skill's, and gear is fixed at battle start.</summary>
    public class GearGrantTests
    {
        /// <summary>The fixture: the Mini sword grants Steal (an Auto skill); a helm grants Teleport.</summary>
        private static ContentDb Db()
        {
            var db = Mini();
            db.Items["sword"].GrantsAbilities.Add("steal");
            db.Items["grant_helm"] = new ItemDef { Id = "grant_helm", Name = "Grant Helm", Type = ItemType.Equipment, Slot = EquipmentSlot.Head, Durability = 5, GrantsAbilities = { "teleport" } };
            return db;
        }

        private static HeroSpec Knight(params string[] bar) =>
            new HeroSpec { ClassId = "knight", Start = new Coord(1, 3), WeaponId = "sword", WeaponDurability = 2, EquippedItemIds = { "sword" }, Bar = bar.ToList() };

        private static BattleState Fight(ContentDb db, HeroSpec knight)
        {
            var setup = new BattleSetup { Stage = Stage(("tank", 2, 3)), Seed = 3, UnlockedSlots = 2 };
            setup.Party.Add(knight);
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(3, 4) });
            return BattleEngine.Create(db, setup, new List<BattleEvent>());
        }

        private static int GearSlot(Unit h, string abilityId) => h.Bar.FindIndex(sl => sl.IsGranted && sl.AbilityId == abilityId);

        [Test]
        public void A_worn_weapons_move_sits_after_the_bar_in_the_Gear_folder()
        {
            var s = Fight(Db(), Knight());
            var knight = Hero(s, "knight");
            int slot = GearSlot(knight, "steal");
            Assert.That(slot, Is.EqualTo(Progression.MaxBarSlots));
            Assert.That(knight.Bar[slot].GrantedBy, Is.EqualTo(new[] { "sword" }));

            var tabs = ActionTree.For(s, knight);
            var path = ActionTree.PathTo(tabs, slot);
            Assert.That(path, Is.Not.Null);
            Assert.That(path[0].Name, Is.EqualTo("Abilities"));
            Assert.That(path[1].Category, Is.EqualTo(ActionTree.Gear));
            Assert.That(path.Last().Key, Is.EqualTo("grant:steal"));
        }

        [Test]
        public void A_gear_move_is_usable_and_recharges_like_a_skill()
        {
            var s = Fight(Db(), Knight());
            var knight = Hero(s, "knight");
            int slot = GearSlot(knight, "steal");
            Assert.That(BattleEngine.GetSlotStatus(s, knight.Id, slot), Is.EqualTo(SlotStatus.Ready));
            var ev = Turn(s, new UseSlotCommand { HeroId = knight.Id, Slot = slot });
            Assert.That(ev.OfType<AbilityRefusedEvent>(), Is.Empty);
            Assert.That(knight.Cooldowns.TryGetValue("steal", out var cd) && cd > 0, Is.True);
        }

        [Test]
        public void A_move_already_on_the_bar_is_not_added_again()
        {
            var s = Fight(Db(), Knight("steal"));
            var knight = Hero(s, "knight");
            Assert.That(GearSlot(knight, "steal"), Is.EqualTo(-1));
            Assert.That(knight.Bar.Count, Is.EqualTo(Progression.MaxBarSlots));
        }

        [Test]
        public void A_carried_unworn_weapon_grants_nothing()
        {
            var spec = Knight();
            spec.WeaponId = null;
            var s = Fight(Db(), spec);
            Assert.That(Hero(s, "knight").Bar.Any(sl => sl.IsGranted), Is.False);
        }

        [Test]
        public void Worn_armor_grants_its_move_too()
        {
            var spec = Knight();
            spec.Armor[EquipmentSlot.Head] = new ArmorPieceSpec { ItemId = "grant_helm", Durability = 5 };
            var s = Fight(Db(), spec);
            var knight = Hero(s, "knight");
            Assert.That(knight.Bar.Where(sl => sl.IsGranted).Select(sl => sl.AbilityId), Is.EqualTo(new[] { "steal", "teleport" }));

            int slot = GearSlot(knight, "teleport");
            knight.Gear.Remove(EquipmentSlot.Head); // the helm broke
            Assert.That(BattleEngine.GetSlotStatus(s, knight.Id, slot), Is.EqualTo(SlotStatus.GearGone));
        }

        [Test]
        public void A_shattered_weapons_move_is_refused_and_gone_but_keeps_its_cooldown()
        {
            var s = Fight(Db(), Knight());
            var knight = Hero(s, "knight");
            int slot = GearSlot(knight, "steal");
            Turn(s, new UseSlotCommand { HeroId = knight.Id, Slot = slot });
            int cd = knight.Cooldowns["steal"];

            knight.WeaponId = null; // what a shatter leaves (BattleRunner.Combat)
            Assert.That(BattleEngine.SlotLive(s, knight, slot), Is.False);
            Assert.That(BattleEngine.GetSlotStatus(s, knight.Id, slot), Is.EqualTo(SlotStatus.GearGone));
            Assert.That(ActionTree.PathTo(ActionTree.For(s, knight), slot), Is.Null);
            Assert.That(knight.Cooldowns["steal"], Is.EqualTo(cd));

            knight.Cooldowns["steal"] = 0;
            ActsAfterAction(s, knight);
            var ev = BattleEngine.Apply(s, new UseSlotCommand { HeroId = knight.Id, Slot = slot });
            Assert.That(ev.OfType<AbilityRefusedEvent>().Select(r => r.Reason), Does.Contain("gear-gone"));
        }

        [Test]
        public void A_real_shatter_takes_the_move_for_the_rest_of_the_battle()
        {
            var s = Fight(Db(), Knight());
            var knight = Hero(s, "knight");
            var cleric = Hero(s, "cleric");
            int slot = GearSlot(knight, "steal");
            var all = new List<BattleEvent>();
            for (int i = 0; i < 4 && !s.IsOver; i++)
                all.AddRange(Turn(s, new MoveCommand { HeroId = cleric.Id, Path = cleric.Pos.Y == 4 ? P((3, 3)) : P((3, 4)) }));
            Assume.That(all.Any(e => e is WeaponShatteredEvent), Is.True);
            Assert.That(BattleEngine.SlotLive(s, knight, slot), Is.False);
        }

        [Test]
        public void A_domesticated_monster_gets_no_gear_moves()
        {
            var spec = Knight();
            spec.Domesticated = true;
            var s = Fight(Db(), spec);
            Assert.That(Hero(s, "knight").Bar.Any(sl => sl.IsGranted), Is.False);
        }

        [Test]
        public void The_same_seed_and_commands_replay_the_same_battle()
        {
            string Run()
            {
                var s = Fight(Db(), Knight());
                var knight = Hero(s, "knight");
                var ev = Turn(s, new UseSlotCommand { HeroId = knight.Id, Slot = GearSlot(knight, "steal") });
                var cleric = Hero(s, "cleric");
                ev.AddRange(Turn(s, new MoveCommand { HeroId = cleric.Id, Path = P((3, 3)) }));
                return string.Join("\n", ev.Select(e => e.ToString())) + "|" + knight.Cooldowns["steal"];
            }
            Assert.That(Run(), Is.EqualTo(Run()));
        }

        [Test]
        public void Out_of_battle_the_tree_lists_gear_moves_in_the_Gear_folder()
        {
            var db = Db();
            var grants = AbilitySources.GrantedBy(db, new[] { db.Items["sword"] });
            var moves = ActionTree.MovesOf(db, db.Classes["knight"], new List<string> { "shield_bash", null }, 2, grants);
            var gear = moves.Single(m => m.Node.Key == "grant:steal");
            Assert.That((gear.Tab, gear.Category, gear.Node.Slot), Is.EqualTo((0, ActionTree.Gear, Progression.MaxBarSlots)));

            var dup = ActionTree.MovesOf(db, db.Classes["knight"], new List<string> { "steal", null }, 2, grants);
            Assert.That(dup.Any(m => m.Node.Key == "grant:steal"), Is.False);
        }
    }
}
