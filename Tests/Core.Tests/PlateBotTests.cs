using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3232 (epic GG-T3210 decision 13): the hero bot prices plate walls in pips (<see cref="PlateValue"/>).
    /// A pincer attacker on a walled side is worth the pips its strikes take, a break, and the share of the hit that spills
    /// back onto the body; Sundering Blow is worth its strip on a yielding wall only.</summary>
    public class PlateBotTests
    {
        private static ContentDb Db(int pips, bool unyielding = false)
        {
            var db = Mini();
            var gob = db.Classes["goblin"];
            gob.Plate(pips, unyielding);
            gob.BaseStats.Vitality = 60;
            gob.DropTable = null;
            db.Weapons = new WeaponSheet { Types = { ["Dagger"] = new WeaponTypeDef { Strikes = 3 }, ["Sword"] = new WeaponTypeDef { Strikes = 1 } } };
            db.Items["dagger"] = new ItemDef { Id = "dagger", Name = "Dagger", Type = ItemType.Equipment, Slot = EquipmentSlot.Weapon, WeaponType = "Dagger", Durability = 9, BaseDamage = 3 };
            db.Items["sword"].WeaponType = "Sword";
            db.Abilities["sundering_blow"] = new AbilityDef { Id = "sundering_blow", Name = "Sundering Blow", Kind = AbilityKind.Skill, CooldownTurns = 3, BaseDamage = 6, SunderPips = 3, AdjacentOnly = true, DamageType = DamageType.Physical, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            return db;
        }

        /// <summary>The goblin stands at (2,3) with its wall facing +Y: (2,4) is its walled front, (2,2) its open back. The
        /// knight alone stands at its front, so there is no pincer and no flank to take.</summary>
        private static (BattleState s, Unit gob, Unit knight) Setup(ContentDb db)
        {
            var (s, _) = Battle(db, Stage(("goblin", 2, 3)), ("knight", 2, 4));
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            gob.Facing = new Coord(0, 1);
            return (s, gob, Hero(s, "knight"));
        }

        [Test]
        public void A_dagger_front_pincer_scores_above_a_swords()
        {
            var db = Db(5);
            var (s, gob, knight) = Setup(db);
            var front = new Coord(2, 4);
            knight.WeaponId = "dagger";
            float dagger = PlateValue.PincerAttacker(s.Content, gob, knight, front);
            knight.WeaponId = "sword";
            float sword = PlateValue.PincerAttacker(s.Content, gob, knight, front);
            Assert.That(dagger, Is.GreaterThan(sword), "three strikes take three pips, one takes one");
            Assert.That(sword, Is.LessThan(0f), "one strike into a thick wall still costs the pincer");
            Assert.That(PlateValue.PincerAttacker(s.Content, gob, knight, new Coord(2, 2)), Is.EqualTo(0f), "the open back is flesh");
        }

        [Test]
        public void A_dagger_that_empties_the_wall_earns_the_break_and_the_spill()
        {
            var (s, gob, knight) = Setup(Db(2));
            knight.WeaponId = "dagger";
            float v = PlateValue.PincerAttacker(s.Content, gob, knight, new Coord(2, 4));
            Assert.That(v, Is.EqualTo(2 * PlateValue.PincerPip + PlateValue.BreakBonus - PlateValue.BlockedHit * 2f / 3f).Within(1e-4f));
        }

        [Test]
        public void Sundering_Blow_is_chosen_on_a_thick_wall_it_cannot_flank()
        {
            var (s, gob, knight) = Setup(Db(5));
            knight.Bar[0] = new AbilitySlot { AbilityId = "sundering_blow" };
            Assert.That(PlateValue.Ability(gob, s.Content.TryAbility("sundering_blow"), new Coord(0, 1)), Is.GreaterThan(0f));
            var cmd = new HeroBot(1).Decide(s);
            Assert.That(cmd, Is.TypeOf<UseSlotCommand>());
            Assert.That(((UseSlotCommand)cmd).Slot, Is.EqualTo(0));
            Assert.That(((UseSlotCommand)cmd).Target, Is.EqualTo(gob.Pos));
        }

        [Test]
        public void Sundering_Blow_is_never_chosen_on_an_unyielding_wall()
        {
            var (s, gob, knight) = Setup(Db(5, unyielding: true));
            knight.Bar[0] = new AbilitySlot { AbilityId = "sundering_blow" };
            Assert.That(PlateValue.Ability(gob, s.Content.TryAbility("sundering_blow"), new Coord(0, 1)), Is.EqualTo(0f));
            var cmd = new HeroBot(1).Decide(s);
            Assert.That(cmd is UseSlotCommand u && u.Slot == 0, Is.False, "a physical skill into an unyielding front clangs for 0");
        }

        [Test]
        public void Sundering_Blow_has_no_plate_worth_on_a_plateless_foe()
        {
            var (s, gob, _) = Setup(Db(0));
            Assert.That(PlateValue.Ability(gob, s.Content.TryAbility("sundering_blow"), new Coord(0, 1)), Is.EqualTo(0f));
        }
    }
}
