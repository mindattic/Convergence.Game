using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3287 (GG-T3275, owner: "the whole point of armor is that it protects a side"): every hit, Shredded's chip
    /// and Sunder act only on the wall on the side they come from; from an open side they reach the body. The fixture is a
    /// |_| goblin (Front 5, Left 3, Right 3, open back) at (2,3) facing down: the knight at (2,4) strikes its front, the
    /// mage at (2,0) its open back, the cleric at (5,3) its left (the unit's own left, x+1 while it faces down).</summary>
    public class PlateSideTests
    {
        private static ContentDb Cup(bool unyieldingFront = false)
        {
            var db = Mini();
            var gob = db.Classes["goblin"];
            gob.Plates = new List<PlateDef>
            {
                new PlateDef { Side = PlateSide.Front, Pips = 5, Unyielding = unyieldingFront },
                new PlateDef { Side = PlateSide.Left, Pips = 3 },
                new PlateDef { Side = PlateSide.Right, Pips = 3 },
            };
            gob.BaseStats.Vitality = 60;
            gob.DropTable = null;
            db.Buffs["shredded"] = Real.Buffs["shredded"];
            db.Abilities["jab"] = new AbilityDef { Id = "jab", Name = "Jab", Kind = AbilityKind.Skill, BaseDamage = 4, DamageType = DamageType.Physical, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            db.Abilities["split"] = new AbilityDef { Id = "split", Name = "Split", Kind = AbilityKind.Skill, BaseDamage = 4, DamageType = DamageType.Physical, ShattersPlate = true, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            db.Abilities["shred_dart"] = new AbilityDef { Id = "shred_dart", Name = "Shred Dart", Kind = AbilityKind.Skill, BaseDamage = 1, DamageType = DamageType.Fire, ApplyBuff = "shredded", Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly };
            return db;
        }

        private static (BattleState s, Unit gob) Setup(bool unyieldingFront = false)
        {
            var (s, _) = Battle(Cup(unyieldingFront), Stage(("goblin", 2, 3), ("tank", 0, 0)), ("knight", 2, 4), ("mage", 2, 0), ("cleric", 5, 3));
            var gob = s.Units.First(u => u.Def.Id == "goblin" && u.Alive);
            gob.Facing = new Coord(0, 1); // walls are read against facing: front (0,1), left (1,0)
            return (s, gob);
        }

        private static List<BattleEvent> Use(BattleState s, Unit gob, string hero, string ability)
        {
            var h = Hero(s, hero);
            gob.Facing = new Coord(0, 1);
            h.Bar[0] = new AbilitySlot { AbilityId = ability };
            h.ActedThisWindow = false; // one action a window (GG-T308); these tests are about the plate
            return BattleEngine.Apply(s, new UseSlotCommand { HeroId = h.Id, Slot = 0, Target = gob.Pos });
        }

        private static ArmorWall Wall(Unit u, PlateSide side) => u.Walls.Single(w => w.Side == side);

        [Test]
        public void The_cup_has_its_walls_on_front_left_and_right()
        {
            var (_, gob) = Setup();
            gob.Facing = new Coord(0, 1);
            Assert.That(gob.WallOn(new Coord(0, 1)), Is.SameAs(Wall(gob, PlateSide.Front)));
            Assert.That(gob.WallOn(new Coord(1, 0)), Is.SameAs(Wall(gob, PlateSide.Left)));
            Assert.That(gob.WallOn(new Coord(-1, 0)), Is.SameAs(Wall(gob, PlateSide.Right)));
            Assert.That(gob.WallOn(new Coord(0, -1)), Is.Null, "the back is open");
        }

        [Test]
        public void A_hit_from_the_open_back_lands_on_the_body_and_takes_no_pip()
        {
            var (s, gob) = Setup();
            int hp = gob.Hp, pips = gob.PlatePips;
            var ev = Use(s, gob, "mage", "jab");
            Assert.That(ev.OfType<PlateHitEvent>().Any(), Is.False);
            Assert.That(gob.Hp, Is.LessThan(hp));
            Assert.That(gob.PlatePips, Is.EqualTo(pips));
        }

        [Test]
        public void A_hit_from_the_left_strips_the_left_wall_only()
        {
            var (s, gob) = Setup();
            int hp = gob.Hp;
            var ev = Use(s, gob, "cleric", "jab");
            var hit = ev.OfType<PlateHitEvent>().Single();
            Assert.That(hit.Side, Is.EqualTo(PlateSide.Left));
            Assert.That(hit.Edge, Is.EqualTo(new Coord(1, 0)));
            Assert.That(Wall(gob, PlateSide.Left).Pips, Is.EqualTo(2));
            Assert.That(Wall(gob, PlateSide.Front).Pips, Is.EqualTo(5));
            Assert.That(Wall(gob, PlateSide.Right).Pips, Is.EqualTo(3));
            Assert.That(gob.Hp, Is.EqualTo(hp), "the left wall took the hit");
        }

        [Test]
        public void Sunder_from_the_left_breaks_the_left_wall_and_leaves_front_and_right()
        {
            var (s, gob) = Setup();
            var ev = Use(s, gob, "cleric", "split");
            Assert.That(ev.OfType<PlateBrokenEvent>().Single().Side, Is.EqualTo(PlateSide.Left));
            Assert.That(Wall(gob, PlateSide.Left).Standing, Is.False);
            Assert.That(Wall(gob, PlateSide.Front).Pips, Is.EqualTo(5));
            Assert.That(Wall(gob, PlateSide.Right).Pips, Is.EqualTo(3));
            Assert.That(gob.HasPlate, Is.True);
        }

        [Test]
        public void Shredded_from_the_open_back_chips_nothing()
        {
            var (s, gob) = Setup();
            int pips = gob.PlatePips;
            var ev = Use(s, gob, "mage", "shred_dart");
            Assert.That(gob.HasBuff("shredded"), Is.True);
            Assert.That(ev.OfType<PlateHitEvent>().Any(), Is.False);
            Assert.That(gob.PlatePips, Is.EqualTo(pips));
        }

        [Test]
        public void Shredded_from_the_left_chips_the_left_wall()
        {
            var (s, gob) = Setup();
            int chip = Real.Buffs["shredded"].PlateChip;
            var ev = Use(s, gob, "cleric", "shred_dart");
            var shred = ev.OfType<PlateHitEvent>().Single(p => p.Source == PlateSource.Shred);
            Assert.That(shred.Side, Is.EqualTo(PlateSide.Left));
            Assert.That(shred.Amount, Is.EqualTo(chip));
            Assert.That(Wall(gob, PlateSide.Left).Pips, Is.EqualTo(3 - 1 - chip), "the dart dents it, then Shredded bites the same wall");
            Assert.That(Wall(gob, PlateSide.Front).Pips, Is.EqualTo(5));
            Assert.That(Wall(gob, PlateSide.Right).Pips, Is.EqualTo(3));
        }

        [Test]
        public void An_unyielding_front_clangs_while_a_plain_left_strips()
        {
            var (s, gob) = Setup(unyieldingFront: true);
            Assert.That(gob.WallOn(new Coord(0, 1)).Unyielding, Is.True);
            Assert.That(gob.WallOn(new Coord(1, 0)).Unyielding, Is.False);

            var left = Use(s, gob, "cleric", "jab");
            Assert.That(left.OfType<PlateHitEvent>().Single().Amount, Is.EqualTo(1));
            Assert.That(Wall(gob, PlateSide.Left).Pips, Is.EqualTo(2));

            int clangs = s.Results.PlateClangs;
            var front = Use(s, gob, "knight", "jab");
            var hit = front.OfType<PlateHitEvent>().Single();
            Assert.That(hit.Side, Is.EqualTo(PlateSide.Front));
            Assert.That(hit.Amount, Is.EqualTo(0), "a clang");
            Assert.That(Wall(gob, PlateSide.Front).Pips, Is.EqualTo(5));
            Assert.That(s.Results.PlateClangs, Is.EqualTo(clangs + 1));
        }
    }
}
