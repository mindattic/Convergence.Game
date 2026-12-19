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
    /// <summary>GG-T3641: with no weapon slot, the worn Gloves carry the hero's attack line (GG-T3655).</summary>
    public class GlovesAttackLineTests
    {
        private static ContentDb Db()
        {
            var db = Mini();
            db.Items["fists"] = new ItemDef { Id = "fists", Name = "Fists", Type = ItemType.Equipment, Slot = EquipmentSlot.Gloves, Durability = 1, BaseDamage = 6 };
            db.Classes["wolf"].MoveRange = 0;
            db.Classes["wolf"].BaseStats.Luck = 0;
            db.Classes["brawler"] = new ClassDef { Id = "brawler", Name = "Brawler", Team = Team.Hero, Tags = { "Humanoid", Formulas.UnarmedTag }, BaseStats = db.Classes["knight"].BaseStats };
            return db;
        }

        private static BattleState Fight(ContentDb db, string cls, float mastery = 1f, string gloves = "fists", string weaponId = null)
        {
            var spec = new HeroSpec { ClassId = cls, Start = new Coord(2, 3), WeaponId = weaponId, WeaponMastery = mastery };
            if (weaponId != null) spec.EquippedItemIds.Add(weaponId);
            if (gloves != null)
            {
                spec.Armor[EquipmentSlot.Gloves] = new ArmorPieceSpec { ItemId = gloves, Mastery = mastery };
                spec.EquippedItemIds.Add(gloves);
            }
            var setup = new BattleSetup { Stage = Stage(("wolf", 2, 2)), Seed = 3, UnlockedSlots = 2 };
            setup.Party.Add(spec);
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(5, 7) });
            return BattleEngine.Create(db, setup, new List<BattleEvent>());
        }

        [Test]
        public void Worn_gloves_give_the_attack_line_their_base_damage_times_mastery()
        {
            var k = Hero(Fight(Db(), "knight", mastery: 1.5f), "knight");
            Assert.That(k.WeaponId, Is.EqualTo("fists"));
            Assert.That(k.WeaponPower, Is.EqualTo(6f * 1.5f).Within(0.001f));
            Assert.That(k.WeaponMastery, Is.EqualTo(1.5f));
            Assert.That(k.WeaponDurability, Is.EqualTo(0), "gloves wear as armor, not per pincer");
        }

        [Test]
        public void A_hero_without_gloves_fights_at_class_stats_plus_unarmed_power()
        {
            var k = Hero(Fight(Db(), "knight", gloves: null), "knight");
            Assert.That(k.WeaponId, Is.Null);
            Assert.That(k.WeaponPower, Is.EqualTo(0f));
            Assert.That(Formulas.UnarmedPower(k), Is.EqualTo(0f), "a non-unarmed class gets no unarmed power");
        }

        [Test]
        public void Unarmed_mastery_classes_keep_unarmed_power_and_their_gloves_stay_armor_only()
        {
            var b = Hero(Fight(Db(), "brawler"), "brawler");
            Assert.That(b.WeaponId, Is.Null);
            Assert.That(b.WeaponPower, Is.EqualTo(0f));
            Assert.That(Formulas.UnarmedPower(b), Is.GreaterThan(0f));
            Assert.That(b.Gear.ContainsKey(EquipmentSlot.Gloves), Is.True);
        }

        [Test]
        public void Gloves_that_break_mid_battle_clear_the_attack_line()
        {
            var s = Fight(Db(), "knight");
            var k = Hero(s, "knight");
            Assert.That(k.WeaponPower, Is.GreaterThan(0f));
            for (int i = 0; i < 6 && k.Gear.ContainsKey(EquipmentSlot.Gloves); i++)
            {
                s.TurnEntryOf(s.Units.First(u => u.Def.Id == "wolf" && u.Alive).Id).Ip = BattleConfig.BarLength - 1;
                BattleEngine.Apply(s, new ForfeitTurnForAbilityCurrencyCommand());
            }
            Assert.That(k.Gear.ContainsKey(EquipmentSlot.Gloves), Is.False);
            Assert.That(k.WeaponId, Is.Null);
            Assert.That(k.WeaponPower, Is.EqualTo(0f));
            Assert.That(k.WeaponMastery, Is.EqualTo(1f));
        }

        [Test]
        public void A_legacy_spec_weapon_still_wins_over_gloves()
        {
            var k = Hero(Fight(Db(), "knight", weaponId: "sword"), "knight");
            Assert.That(k.WeaponId, Is.EqualTo("sword"));
            Assert.That(k.WeaponPower, Is.EqualTo(3f).Within(0.001f));
        }
    }
}
