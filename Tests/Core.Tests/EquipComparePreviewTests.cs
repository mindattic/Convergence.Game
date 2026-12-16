using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3334: the Equip screen's preview starts from a full copy of the hero, so "then" differs from "now" only by
    /// the slot being changed; a hand-built copy used to drop board stats, true wounds, passives, enchants and wear.</summary>
    public class EquipComparePreviewTests
    {
        private static string[] Row(Stats s) => new[] { s.Strength, s.Vitality, s.Agility, s.Speed, s.Intelligence, s.Wisdom, s.Luck }
            .Select(v => v.ToString("0.###")).ToArray();

        [Test]
        public void Comparing_the_piece_already_worn_changes_nothing()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Cmp1");
            var hero = s.Hero(s.Party[0]);
            SkillHexProgress.Join(c, hero); // board nodes the old copy dropped
            hero.TrueWounds = 1;
            var armor = c.Items.Values.First(i => i.Slot == EquipmentSlot.Torso && Equipment.ProficiencyGate(c, hero, i) == null);
            s.AddItem(armor.Id, 1);
            Assert.That(Equipment.Equip(c, s, hero, EquipmentSlot.Torso, armor.Id).Ok, Is.True);

            var (now, then) = Equipment.Compare(c, hero, EquipmentSlot.Torso, armor.Id);
            Assert.That(Row(then), Is.EqualTo(Row(now)), "a fresh copy of the same piece previews the same stats");
        }

        [Test]
        public void Clone_copies_every_list_and_armor_piece()
        {
            var h = new HeroSave { ClassId = "knight", TotalXp = 500, TrueWounds = 2, WeaponId = "w", WeaponMastery = 1.2f, PassivesChosen = true };
            h.Known.Add("a");
            h.HexNodes.Add("0,0");
            h.ActivePassives.Add("p");
            h.Jewelry[EquipmentSlot.Ring1] = "ring";
            h.Armor[EquipmentSlot.Torso] = new EquippedArmor { ItemId = "plate", Durability = 7, Repairs = 1, Mastery = 1.1f, Enchant = "e" };

            var c = h.Clone();
            Assert.That((c.ClassId, c.TotalXp, c.TrueWounds, c.WeaponId, c.WeaponMastery, c.PassivesChosen),
                Is.EqualTo((h.ClassId, h.TotalXp, h.TrueWounds, h.WeaponId, h.WeaponMastery, h.PassivesChosen)));
            var a = c.Armor[EquipmentSlot.Torso];
            Assert.That((a.ItemId, a.Durability, a.Repairs, a.Mastery, a.Enchant), Is.EqualTo(("plate", 7, 1, 1.1f, "e")));

            c.Known.Add("b"); c.HexNodes.Clear(); c.ActivePassives.Clear(); c.Jewelry.Clear();
            c.Armor[EquipmentSlot.Torso].Durability = 0;
            Assert.That(h.Known, Is.EqualTo(new[] { "a" }));
            Assert.That(h.HexNodes, Is.EqualTo(new[] { "0,0" }));
            Assert.That(h.ActivePassives, Is.EqualTo(new[] { "p" }));
            Assert.That(h.Jewelry[EquipmentSlot.Ring1], Is.EqualTo("ring"));
            Assert.That(h.Armor[EquipmentSlot.Torso].Durability, Is.EqualTo(7), "the original's piece is untouched");
        }
    }
}
