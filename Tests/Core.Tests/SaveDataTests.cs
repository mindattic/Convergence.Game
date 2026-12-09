using System;
using System.Collections.Generic;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Convergence.Tests
{
    public class SaveDataTests
    {
        private static SaveData NewSave() => new SaveData
        {
            Roster = { new HeroSave { ClassId = "Paladin" } }
        };

        [Test]
        public void Migrate_of_null_returns_null()
        {
            Assert.That(SaveMigrations.Migrate(null), Is.Null);
        }

        [Test]
        public void Migrate_rejects_a_version_newer_than_current()
        {
            var s = new SaveData { Version = SaveData.CurrentVersion + 1 };
            var ex = Assert.Throws<InvalidOperationException>(() => SaveMigrations.Migrate(s));
            Assert.That(ex.Message, Does.Contain(s.Version.ToString()));
        }

        [Test]
        public void Migrate_restores_null_sections()
        {
            var s = NewSave();
            s.Bounty = null;
            s.Worn = null;
            var back = SaveMigrations.Migrate(s);
            Assert.That(back.Bounty, Is.Not.Null);
            Assert.That(back.Worn, Is.Not.Null);
            // Settings left the save for the player profile (GG-T99): see ProfileTests.
        }

        [Test]
        public void Migrate_pads_short_hero_bar()
        {
            var s = NewSave();
            s.Roster[0].Bar = new List<string> { "attack" };
            var back = SaveMigrations.Migrate(s);
            Assert.That(back.Roster[0].Bar.Count, Is.EqualTo(5));
            Assert.That(back.Roster[0].Bar[0], Is.EqualTo("attack"));
        }

        /// <summary>GG-T89: a pre-v3 save's single Armor slot becomes the new Torso slot, carrying its
        /// durability/repairs/mastery along with it (not just the item id).</summary>
        [Test]
        public void Migrate_v2_drains_the_old_armor_slot_into_torso()
        {
            var s = NewSave();
            s.Version = 2;
            s.Roster[0].ArmorId = "eq_armor_leather";
            s.Roster[0].ArmorDurability = 40;
            s.Roster[0].ArmorRepairs = 2;
            s.Roster[0].ArmorMastery = 1.2f;
            var back = SaveMigrations.Migrate(s);
            Assert.That(back.Version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(back.Roster[0].Armor.ContainsKey(EquipmentSlot.Torso), Is.True);
            var piece = back.Roster[0].Armor[EquipmentSlot.Torso];
            Assert.That(piece.ItemId, Is.EqualTo("eq_armor_leather"));
            Assert.That(piece.Durability, Is.EqualTo(40));
            Assert.That(piece.Repairs, Is.EqualTo(2));
            Assert.That(piece.Mastery, Is.EqualTo(1.2f));
            Assert.That(back.Roster[0].ArmorId, Is.Null); // legacy field drained and cleared
        }

        /// <summary>GG-T89: a pre-v3 save's three generic Relic slots become named jewelry slots, in order
        /// (Necklace, then Earring1, then Earring2) — a best-effort carry-over, not a category match.</summary>
        [Test]
        public void Migrate_v2_drains_the_old_relic_list_into_named_jewelry_slots()
        {
            var s = NewSave();
            s.Version = 2;
            s.Roster[0].Relics = new List<string> { "eq_ring_copper", "eq_amulet_iron", null };
            var back = SaveMigrations.Migrate(s);
            Assert.That(back.Roster[0].Jewelry[EquipmentSlot.Necklace], Is.EqualTo("eq_ring_copper"));
            Assert.That(back.Roster[0].Jewelry[EquipmentSlot.Earring1], Is.EqualTo("eq_amulet_iron"));
            Assert.That(back.Roster[0].Jewelry.ContainsKey(EquipmentSlot.Earring2), Is.False);
        }

        [Test]
        public void AddItem_ignores_null_id_and_zero_delta()
        {
            var s = NewSave();
            s.AddItem(null, 5);
            Assert.That(s.Inventory, Is.Empty);
            s.AddItem("potion", 0);
            Assert.That(s.Inventory, Is.Empty);
        }

        [Test]
        public void AddItem_removes_the_key_when_count_drops_to_zero_or_below()
        {
            var s = NewSave();
            s.AddItem("potion", 3);
            Assert.That(s.Count("potion"), Is.EqualTo(3));
            s.AddItem("potion", -3);
            Assert.That(s.Inventory.ContainsKey("potion"), Is.False);
            Assert.That(s.Count("potion"), Is.EqualTo(0));

            s.AddItem("elixir", 2);
            s.AddItem("elixir", -9); // drives it below zero, not just to zero
            Assert.That(s.Inventory.ContainsKey("elixir"), Is.False);
        }

        [Test]
        public void AddItem_trims_worn_copies_most_worn_first_so_worn_never_outnumbers_owned()
        {
            var s = NewSave();
            s.AddItem("sword", 3);
            s.Worn["sword"] = new List<WornGear>
            {
                new WornGear { Durability = 10 },
                new WornGear { Durability = 50 },
                new WornGear { Durability = 30 },
            };
            s.AddItem("sword", -2); // owned drops to 1; worn must shrink to the least-worn single copy
            Assert.That(s.Count("sword"), Is.EqualTo(1));
            Assert.That(s.Worn["sword"], Has.Exactly(1).Items);
            var worn = s.Worn["sword"].Single();
            Assert.That(worn.Durability, Is.EqualTo(50)); // highest remaining durability = least worn, so it survives

            s.AddItem("sword", -1); // owned drops to 0; the worn list is removed entirely
            Assert.That(s.Worn.ContainsKey("sword"), Is.False);
        }

        [Test]
        public void Hero_lookup_is_case_insensitive()
        {
            var s = NewSave();
            Assert.That(s.Hero("paladin"), Is.SameAs(s.Roster[0]));
            Assert.That(s.Hero("PALADIN"), Is.SameAs(s.Roster[0]));
            Assert.That(s.Hero("cleric"), Is.Null);
        }

        /// <summary>GG-T773: a save from before turn-mode locks (v14, no TurnModeLock field) loads unlocked, and since
        /// GG-T2445 its battles play Mode A, the only mode left.</summary>
        [Test]
        public void A_v14_save_without_a_turn_mode_loads_unlocked_and_plays_Mode_A()
        {
            var json = JObject.Parse(SaveFiles.Serialize(NewSave()));
            json.Remove(nameof(SaveData.TurnModeLock));
            json[nameof(SaveData.Version)] = 14;
            var back = SaveMigrations.Migrate(SaveFiles.Deserialize(json.ToString()));
            Assert.That(back.Version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(back.TurnModeLock, Is.Null);
            Assert.That(TurnModeSetting.Resolve(back, new SettingsSave()), Is.EqualTo(TurnMode.AnyHeroEveryTurn));
        }

        /// <summary>GG-T773: a lock still round-trips and Lock(null) unlocks, so an old locked save still loads.</summary>
        [Test]
        public void A_turn_mode_lock_round_trips_and_can_be_cleared()
        {
            var s = NewSave();
            TurnModeSetting.Lock(s, TurnMode.UnmovedThisRound);
            var back = SaveMigrations.Migrate(SaveFiles.Deserialize(SaveFiles.Serialize(s)));
            Assert.That(back.TurnModeLock, Is.EqualTo(TurnMode.UnmovedThisRound));
            TurnModeSetting.Lock(back, null);
            Assert.That(back.TurnModeLock, Is.Null);
            TurnModeSetting.Lock(back, (TurnMode)99);
            Assert.That(back.TurnModeLock, Is.Null, "a mode the enum doesn't know never locks a save");
        }

        /// <summary>GG-T2445 (owner 2026-12-07): every battle plays Mode A. A retired mode in a save's lock, the profile or
        /// a caller's argument resolves to Mode A, and BattleFactory.Build and EndlessEncounter.Build default to it.</summary>
        [Test]
        public void Every_battle_plays_Mode_A_whatever_an_old_save_or_profile_says()
        {
            Assert.That(TurnModes.Available, Is.EqualTo(new[] { TurnMode.AnyHeroEveryTurn }));
            var unlocked = NewSave();
            foreach (var retired in new[] { TurnMode.PartyWindow, TurnMode.UnmovedThisRound, TurnMode.HeroTimeline })
            {
                Assert.That(TurnModeSetting.Resolve(unlocked, retired), Is.EqualTo(TurnMode.AnyHeroEveryTurn), retired + " from the profile");
                var locked = NewSave();
                TurnModeSetting.Lock(locked, retired);
                Assert.That(TurnModeSetting.Resolve(locked, TurnMode.AnyHeroEveryTurn), Is.EqualTo(TurnMode.AnyHeroEveryTurn), retired + " from a save lock");
                Assert.That(TurnModeSetting.TryParseBuilt(retired.ToString(), out _, out _), Is.False, retired + " can't be launched");
            }
            Assert.That(TurnModeSetting.Resolve(unlocked, (SettingsSave)null), Is.EqualTo(TurnMode.AnyHeroEveryTurn));
            Assert.That(TurnModeSetting.Parse(null), Is.EqualTo(TurnMode.AnyHeroEveryTurn));

            var c = TestKit.Real;
            var stage = c.CampaignStages()[0].Id;
            var save = Progression.NewGame(c, "Turns");
            Assert.That(BattleFactory.Build(c, save, stage, 1).TurnMode, Is.EqualTo(TurnMode.AnyHeroEveryTurn));
            Assert.That(BattleFactory.Build(c, save, stage, 1, profileTurnMode: TurnMode.HeroTimeline).TurnMode, Is.EqualTo(TurnMode.AnyHeroEveryTurn));
            try { Assert.That(EndlessEncounter.Build(c, 1).TurnMode, Is.EqualTo(TurnMode.AnyHeroEveryTurn)); }
            finally { EndlessEncounter.Prune(c); }
        }

        [Test]
        public void Count_of_a_missing_item_is_zero()
        {
            var s = NewSave();
            Assert.That(s.Count("nonexistent"), Is.EqualTo(0));
            Assert.That(s.Count(null), Is.EqualTo(0));
        }
    }
}
