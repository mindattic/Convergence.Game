using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3228: one ability-sources model. Gear grants are its weapon type's grants plus the item's own, deduped;
    /// a grant must be a hero-usable Skill; SourceOf names the board, a Tome, a weapon or a consumable.</summary>
    public class AbilitySourcesTests
    {
        private static ContentDb Db()
        {
            var db = Mini();
            db.Abilities["sunder_lite"] = new AbilityDef { Id = "sunder_lite", Name = "Sunder Lite", Kind = AbilityKind.Skill, CooldownTurns = 3 };
            db.Abilities["guard_up"] = new AbilityDef { Id = "guard_up", Name = "Guard Up", Kind = AbilityKind.Skill, CooldownTurns = 2 };
            db.Abilities["iron_skin"] = new AbilityDef { Id = "iron_skin", Name = "Iron Skin", Kind = AbilityKind.Passive };
            db.Weapons = new WeaponSheet { Types = { ["Axe"] = new WeaponTypeDef { Strikes = 1, Grants = { "sunder_lite" } } } };
            db.Items["iron_axe"] = new ItemDef { Id = "iron_axe", Name = "Iron Axe", Type = ItemType.Equipment, Slot = EquipmentSlot.Weapon, WeaponType = "Axe",
                GrantsAbilities = { "sunder_lite", "guard_up" } };
            db.Items["guard_helm"] = new ItemDef { Id = "guard_helm", Name = "Guard Helm", Type = ItemType.Equipment, Slot = EquipmentSlot.Head, GrantsAbilities = { "guard_up" } };
            db.Items["tome_frost"] = new ItemDef { Id = "tome_frost", Name = "Tome of Frost", Type = ItemType.Tome, TeachesAbility = "frost" };
            db.Items["sleep_dart"] = new ItemDef { Id = "sleep_dart", Name = "Sleep Dart", Type = ItemType.Consumable, OnUseAbility = "steal" };
            db.Classes["knight"].DefaultLoadout = new List<string> { "shield_bash" };
            return db;
        }

        [Test]
        public void A_piece_grants_its_type_grants_then_its_own_deduped()
        {
            var db = Db();
            Assert.That(AbilitySources.Granted(db, db.Items["iron_axe"]), Is.EqualTo(new[] { "sunder_lite", "guard_up" }));
            Assert.That(AbilitySources.Granted(db, db.Items["guard_helm"]), Is.EqualTo(new[] { "guard_up" }));
            Assert.That(AbilitySources.Granted(db, db.Items["sword"]), Is.Empty);
            Assert.That(AbilitySources.Granted(db, null), Is.Empty);
        }

        [Test]
        public void Held_gear_grants_each_ability_once_and_the_weapon_in_hand_wins()
        {
            var db = Db();
            var grants = AbilitySources.GrantedBy(db, new[] { db.Items["iron_axe"], db.Items["guard_helm"] });
            Assert.That(grants.Select(g => g.AbilityId), Is.EqualTo(new[] { "sunder_lite", "guard_up" }));
            Assert.That(grants.All(g => g.ItemId == "iron_axe" && g.Source == AbilitySource.Weapon));

            var helmOnly = AbilitySources.GrantedBy(db, new[] { db.Items["guard_helm"] }).Single();
            Assert.That((helmOnly.AbilityId, helmOnly.ItemId, helmOnly.Source), Is.EqualTo(("guard_up", "guard_helm", AbilitySource.Equipment)));
        }

        [Test]
        public void A_heros_held_set_is_the_weapon_then_worn_gear_in_slot_order()
        {
            var db = Db();
            var h = new HeroSave { ClassId = "knight", WeaponId = "iron_axe" };
            h.Armor[EquipmentSlot.Head] = new EquippedArmor { ItemId = "guard_helm" };
            Assert.That(Equipment.Held(db, h).Select(i => i.Id), Is.EqualTo(new[] { "iron_axe", "guard_helm" }));
            Assert.That(Equipment.Granted(db, h).Select(g => g.ItemId), Is.EqualTo(new[] { "iron_axe", "iron_axe" }));
            h.WeaponId = null;
            Assert.That(Equipment.Granted(db, h).Single().ItemId, Is.EqualTo("guard_helm"));
        }

        [Test]
        public void The_real_content_validates_clean_with_its_grants()
        {
            Assert.That(ContentLoader.Validate(Real).Where(p => p.Contains("grants")), Is.Empty);
        }

        [Test]
        public void A_spell_or_passive_grant_is_a_validation_error()
        {
            var db = Db();
            db.Items["iron_axe"].GrantsAbilities = new List<string> { "fireball" };
            db.Items["guard_helm"].GrantsAbilities = new List<string> { "iron_skin" };
            db.Items["potion"].GrantsAbilities = new List<string> { "guard_up" };
            db.Weapons.Types["Axe"].Grants = new List<string> { "nonesuch" };
            var p = ContentLoader.Validate(db);
            Assert.That(p, Has.Some.Contains("item iron_axe: grants 'fireball'"));
            Assert.That(p, Has.Some.Contains("item guard_helm: grants 'iron_skin'"));
            Assert.That(p, Has.Some.Contains("item potion: only Equipment may set GrantsAbilities"));
            Assert.That(p, Has.Some.Contains("weapons Axe: grants unknown ability 'nonesuch'"));
        }

        [Test]
        public void Good_grants_validate_clean()
        {
            var p = ContentLoader.Validate(Db());
            Assert.That(p.Where(x => x.Contains("grants") || x.Contains("GrantsAbilities")), Is.Empty, string.Join("\n", p));
        }

        [Test]
        public void SourceOf_names_the_board_a_tome_a_weapon_and_a_consumable()
        {
            var db = Db();
            var h = new HeroSave { ClassId = "knight", WeaponId = "iron_axe", Known = { "shield_bash", "frost" } };
            h.Bar = new List<string> { "shield_bash", "item:sleep_dart", null, null, null };

            var kit = Abilities.SourceOf(db, h, "shield_bash");
            Assert.That((kit.Source, kit.ItemId), Is.EqualTo((AbilitySource.SkillBoard, (string)null)));

            var tome = Abilities.SourceOf(db, h, "frost");
            Assert.That((tome.Source, tome.ItemId), Is.EqualTo((AbilitySource.Tome, "tome_frost")));

            var weapon = Abilities.SourceOf(db, h, "sunder_lite");
            Assert.That((weapon.Source, weapon.ItemId), Is.EqualTo((AbilitySource.Weapon, "iron_axe")));

            var dart = Abilities.SourceOf(db, h, "item:sleep_dart");
            Assert.That((dart.Source, dart.ItemId, dart.AbilityId), Is.EqualTo((AbilitySource.Consumable, "sleep_dart", "steal")));
            Assert.That(Abilities.SourceOf(db, h, "steal").Source, Is.EqualTo(AbilitySource.Consumable));

            Assert.That(Abilities.SourceOf(db, h, "meteor"), Is.Null);
        }

        [Test]
        public void A_learned_ability_is_credited_to_its_learning_not_to_gear_that_also_grants_it()
        {
            var db = Db();
            var h = new HeroSave { ClassId = "knight", WeaponId = "iron_axe", Known = { "guard_up" } };
            Assert.That(Abilities.SourceOf(db, h, "guard_up").Source, Is.EqualTo(AbilitySource.SkillBoard));
        }
    }
}
