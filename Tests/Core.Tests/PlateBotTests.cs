using System.Collections.Generic;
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
    /// back onto the body; Sundering Blow is worth its strip on a yielding wall only. GG-T3294: each wall on its own side,
    /// no drag into a wall, setups judged against the foe's next facing.</summary>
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
        public void A_dagger_that_empties_the_wall_earns_the_break_the_spill_and_what_it_opens()
        {
            var (s, gob, knight) = Setup(Db(2));
            knight.WeaponId = "dagger";
            float v = PlateValue.PincerAttacker(s.Content, gob, knight, new Coord(2, 4));
            Assert.That(v, Is.EqualTo(2 * PlateValue.PincerPip + PlateValue.BreakBonus - PlateValue.BlockedHit * 2f / 3f + PlateValue.OpensPincer + PlateValue.OpensLane).Within(1e-4f));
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

        // ── GG-T3294: the bot reads walls ──

        /// <summary>A |_| goblin: 3-pip walls on its Front, Left and Right, its back open.</summary>
        private static ContentDb ThreeWalls()
        {
            var db = Db(0);
            db.Classes["goblin"].Plates = new List<PlateDef>
            {
                new PlateDef { Side = PlateSide.Front, Pips = 3 },
                new PlateDef { Side = PlateSide.Left, Pips = 3 },
                new PlateDef { Side = PlateSide.Right, Pips = 3 },
            };
            return db;
        }

        [Test]
        public void A_back_pincer_is_preferred_over_one_across_the_walls()
        {
            // Facing +Y: Front (2,4), Back (2,2), Right edge (-1,0) at (1,3), Left edge (1,0) at (3,3).
            var (s, gob, knight) = Setup(ThreeWalls());
            float At(Unit u, int x, int y) => PlateValue.PincerAttacker(s.Content, gob, u, new Coord(x, y));
            Assert.That(At(knight, 2, 2), Is.EqualTo(0f), "the open back is flesh");
            Assert.That(At(knight, 2, 2) + At(knight, 2, 4), Is.GreaterThan(At(knight, 1, 3) + At(knight, 3, 3)), "one wall on the back-front axis, two across");
            knight.WeaponId = "dagger";
            Assert.That(At(knight, 1, 3), Is.GreaterThan(0f), "a dagger empties a 3-pip flank");
        }

        [Test]
        public void A_path_a_wall_refuses_is_never_chosen()
        {
            var (s, gob, knight) = Setup(Db(3));
            Assert.That(PlateValue.Refused(s, knight, P((2, 3))), Is.True, "from (2,4) into the goblin's walled front");
            knight.Pos = new Coord(2, 1);
            Assert.That(PlateValue.Refused(s, knight, P((2, 2), (2, 3))), Is.False, "through its open back");
            knight.Pos = new Coord(2, 4);
            var cmd = new HeroBot(1).Decide(s);
            if (cmd is MoveCommand m) Assert.That(PlateValue.Refused(s, knight, m.Path), Is.False);
        }

        [Test]
        public void Sundering_Blow_has_no_worth_from_the_open_side()
        {
            var (s, gob, _) = Setup(Db(5));
            var sb = s.Content.TryAbility("sundering_blow");
            Assert.That(PlateValue.Ability(gob, sb, new Coord(0, -1)), Is.EqualTo(0f), "the open back");
            Assert.That(PlateValue.Ability(gob, sb, new Coord(1, 0)), Is.EqualTo(0f), "an open flank");
            Assert.That(PlateValue.Ability(gob, sb, new Coord(0, 1)), Is.GreaterThan(0f), "the walled front");
        }

        [Test]
        public void A_setup_is_valued_against_the_foes_next_facing()
        {
            // The goblin's one 3-pip wall faces east now. The knight walks to its south side, the mage (the only partner)
            // is far off to the south too, so at its turn end the goblin turns its wall south onto the knight.
            var (s, _) = Battle(Db(3), Stage(("goblin", 2, 3)), ("knight", 2, 6), ("mage", 5, 7));
            var gob = s.Units.Single(u => u.Def.Id == "goblin");
            gob.Facing = new Coord(1, 0);
            var knight = Hero(s, "knight");
            var pv = BattleEngine.PreviewMove(s, knight.Id, P((2, 5), (2, 4)));
            Assert.That(pv.Positions[knight.Id], Is.EqualTo(new Coord(2, 4)));
            Assert.That(PlateValue.NextFacing(s, pv, gob), Is.EqualTo(new Coord(0, 1)));
            Assert.That(knight.Pos, Is.EqualTo(new Coord(2, 6)), "the question puts the units back");
            float now = PlateValue.Setup(s, pv, gob, new Coord(0, 1), knight, Hero(s, "mage"), closesFirst: true);
            float next = PlateValue.Setup(s, pv, gob, new Coord(0, 1), knight, Hero(s, "mage"), closesFirst: false);
            Assert.That(now, Is.EqualTo(0f), "both pincer sides open while it still faces east");
            Assert.That(next, Is.LessThan(now), "after its turn the knight's side is walled");
        }
    }
}
