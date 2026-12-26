using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3839: gear advice weighs a piece's stats by who would wear it.</summary>
    public class GearAdviceTests
    {
        private static HeroSave Of(string classId) => new HeroSave { ClassId = classId };

        [Test]
        public void A_knight_prefers_chain_mail_and_a_cleric_the_robe()
        {
            var c = Real;
            var chain = c.Item("eq_armor_chain");
            var robe = c.Item("eq_wispweave_torso");
            Assert.That(Equipment.ScoreFor(c, Of("knight"), chain), Is.GreaterThan(Equipment.ScoreFor(c, Of("knight"), robe)));
            Assert.That(Equipment.ScoreFor(c, Of("cleric"), robe), Is.GreaterThan(Equipment.ScoreFor(c, Of("cleric"), chain)));
        }

        [Test]
        public void Auto_equip_gives_the_knight_the_chain_mail()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Gear1");
            s.AddItem("eq_armor_chain", 1);
            s.AddItem("eq_wispweave_torso", 1);
            var pick = AutoEquip.Plan(c, s, Of("knight")).First(p => p.Slot == EquipmentSlot.Torso);
            Assert.That(pick.Item.Id, Is.EqualTo("eq_armor_chain"));
        }

        [Test]
        public void An_empty_slot_scores_zero()
        {
            Assert.That(Equipment.WornScoreFor(Real, Of("knight"), EquipmentSlot.Torso), Is.EqualTo(0f));
        }
    }
}
