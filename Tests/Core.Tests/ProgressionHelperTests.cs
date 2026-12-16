using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3332: the one place each of these happens: XP with its level-up skill points, raising a hero to a level,
    /// empty hands, and the walk over a hero's worn gear.</summary>
    public class ProgressionHelperTests
    {
        [Test]
        public void GrantXp_adds_the_xp_and_a_skill_point_for_each_level_gained()
        {
            var h = new HeroSave { ClassId = "knight" };
            int xp = Formulas.TotalXpForLevel(3) - h.TotalXp;
            var (before, after) = Progression.GrantXp(h, xp);
            Assert.That((before, after), Is.EqualTo((1, 3)));
            Assert.That(h.TotalXp, Is.EqualTo(Formulas.TotalXpForLevel(3)));
            Assert.That(h.SkillPoints, Is.EqualTo(Formulas.SkillPointsForLevelUp(1, 3)));
        }

        [Test]
        public void GrantXp_gives_a_tame_monster_only_its_share()
        {
            var h = new HeroSave { ClassId = "slime", Domesticated = true };
            int raw = 1000;
            Progression.GrantXp(h, raw);
            Assert.That(h.TotalXp, Is.EqualTo(Domestication.XpFor(new HeroSave { ClassId = "slime", Domesticated = true }, raw)));
        }

        [Test]
        public void RaiseTo_trains_to_the_level_and_never_lowers()
        {
            var c = Real;
            var h = Progression.NewHero(c, "barbarian");
            Progression.RaiseTo(c, h, 6);
            Assert.That(Progression.Level(h), Is.EqualTo(6));
            Assert.That(h.SkillPoints, Is.GreaterThanOrEqualTo(Formulas.SkillPointsForLevelUp(1, 6)));
            int xp = h.TotalXp, sp = h.SkillPoints;
            Progression.RaiseTo(c, h, 4);
            Assert.That((h.TotalXp, h.SkillPoints), Is.EqualTo((xp, sp)), "a lower level changes nothing");
        }

        [Test]
        public void ClearWeapon_resets_the_weapon_and_its_wear()
        {
            var h = new HeroSave { WeaponId = "sword", WeaponDurability = 9, WeaponRepairs = 2, WeaponMastery = 1.3f };
            h.ClearWeapon();
            Assert.That((h.WeaponId, h.WeaponDurability, h.WeaponRepairs, h.WeaponMastery), Is.EqualTo(((string)null, 0, 0, 1f)));
        }

        [Test]
        public void Worn_walks_every_filled_slot_in_slot_order()
        {
            var h = new HeroSave { WeaponId = "sword" };
            h.Jewelry[EquipmentSlot.Ring1] = "ring";
            h.Armor[EquipmentSlot.Torso] = new EquippedArmor { ItemId = "plate" };
            h.Armor[EquipmentSlot.Head] = null;
            var worn = Equipment.Worn(h).ToList();
            Assert.That(worn.Select(w => w.ItemId), Is.EquivalentTo(new[] { "sword", "plate", "ring" }));
            Assert.That(worn.Select(w => (int)w.Slot), Is.Ordered, "slot order, so grants credit the same piece every time");
            Assert.That(Equipment.Worn(null), Is.Empty);
        }
    }
}
