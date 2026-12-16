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
    /// <summary>GG-T3289 (GG-T3275 decision 7): a plated foe turns its standing walls toward the nearest threats at its own
    /// turn end (<see cref="PlateFacing.Best"/>), free and deterministic. The fixtures are a |_| goblin (Front 5, Left 3,
    /// Right 3, open back) and a soldier (Front only) at (2,3). Facing up, the unit's own left is x-1 and its right x+1.</summary>
    public class PlateFacingTests
    {
        private static readonly Coord Up = new Coord(0, -1), Down = new Coord(0, 1), Left = new Coord(-1, 0), Right = new Coord(1, 0);

        private static ContentDb Plated(bool cup)
        {
            var db = Mini();
            var gob = db.Classes["goblin"];
            gob.Plates = new List<PlateDef> { new PlateDef { Side = PlateSide.Front, Pips = 5 } };
            if (cup)
            {
                gob.Plates.Add(new PlateDef { Side = PlateSide.Left, Pips = 3 });
                gob.Plates.Add(new PlateDef { Side = PlateSide.Right, Pips = 3 });
            }
            gob.BaseStats.Vitality = 60;
            gob.DropTable = null;
            db.Buffs["taunting"] = Real.Buffs["taunting"];
            return db;
        }

        private static (BattleState s, Unit gob) Setup(bool cup, params (string cls, int x, int y)[] heroes)
        {
            var (s, _) = Battle(Plated(cup), Stage(("goblin", 2, 3), ("tank", 0, 0)), heroes);
            return (s, s.Units.First(u => u.Def.Id == "goblin" && u.Alive));
        }

        /// <summary>The edge of one-tile <paramref name="u"/> that <paramref name="h"/>, standing in line with it, strikes.</summary>
        private static Coord SideToward(Unit u, Unit h) =>
            new Coord(System.Math.Sign(h.Pos.X - u.Pos.X), System.Math.Sign(h.Pos.Y - u.Pos.Y));

        /// <summary>Does a standing wall of <paramref name="u"/> face <paramref name="h"/> when it faces <paramref name="facing"/>?</summary>
        private static bool Walled(Unit u, Coord facing, Unit h)
        {
            var was = u.Facing;
            u.Facing = facing;
            bool walled = u.WallOn(SideToward(u, h)) != null;
            u.Facing = was;
            return walled;
        }

        [Test]
        public void A_cup_turns_so_heroes_on_its_left_and_front_both_stand_on_walls()
        {
            var (s, gob) = Setup(true, ("knight", 2, 4), ("cleric", 3, 3));
            gob.Facing = Up; // the knight below meets its open back
            var best = PlateFacing.Best(s, gob);
            Assert.That(best, Is.Not.Null);
            Assert.That(Walled(gob, best.Value, Hero(s, "knight")), Is.True, "the knight meets a wall");
            Assert.That(Walled(gob, best.Value, Hero(s, "cleric")), Is.True, "the cleric meets a wall");
        }

        [Test]
        public void A_soldier_faces_the_hero_nearest_it()
        {
            var (s, gob) = Setup(false, ("knight", 2, 4), ("mage", 2, 0));
            gob.Facing = Up;
            Assert.That(PlateFacing.Best(s, gob), Is.EqualTo(Down), "the knight beside it outweighs the mage three tiles off");
        }

        [Test]
        public void Two_equal_threats_leave_it_facing_as_it_was()
        {
            // Facing up or down, the cup's Left and Right walls cover both flanking heroes: a tie, so it keeps its facing.
            var (s, gob) = Setup(true, ("knight", 1, 3), ("cleric", 3, 3));
            gob.Facing = Up;
            Assert.That(PlateFacing.Best(s, gob), Is.EqualTo(Up));
            gob.Facing = Down;
            Assert.That(PlateFacing.Best(s, gob), Is.EqualTo(Down));
        }

        [Test]
        public void A_taunting_hero_pulls_the_front_round()
        {
            var (s, gob) = Setup(false, ("knight", 1, 3), ("cleric", 3, 3));
            gob.Facing = Up;
            var cleric = Hero(s, "cleric");
            cleric.Buffs.Add(new BuffInstance { Def = s.Content.Buffs["taunting"], Remaining = 2, SourceId = cleric.Id });
            Assert.That(PlateFacing.Best(s, gob), Is.EqualTo(Right), "the taunter is its target: the tie goes its way");
            cleric.Buffs.Clear();
            var knight = Hero(s, "knight");
            knight.Buffs.Add(new BuffInstance { Def = s.Content.Buffs["taunting"], Remaining = 2, SourceId = knight.Id });
            Assert.That(PlateFacing.Best(s, gob), Is.EqualTo(Left));
        }

        [Test]
        public void A_broken_wall_is_ignored_so_a_flank_turns_to_the_threat()
        {
            var (s, gob) = Setup(true, ("knight", 2, 4));
            gob.Walls.Single(w => w.Side == PlateSide.Front).Pips = 0;
            gob.Facing = Down; // the broken Front faces the knight
            var best = PlateFacing.Best(s, gob);
            Assert.That(best, Is.Not.EqualTo(Down));
            gob.Facing = best.Value;
            var wall = gob.WallOn(SideToward(gob, Hero(s, "knight")));
            Assert.That(wall, Is.Not.Null, "a standing wall meets the knight");
            Assert.That(wall.Side, Is.Not.EqualTo(PlateSide.Front));
        }

        [Test]
        public void No_standing_wall_gives_no_facing()
        {
            var (s, gob) = Setup(false, ("knight", 2, 4));
            gob.Walls.ForEach(w => w.Pips = 0);
            Assert.That(PlateFacing.Best(s, gob), Is.Null);
            var (plain, _) = Battle(Mini(), Stage(("goblin", 2, 3)), ("knight", 2, 4));
            Assert.That(PlateFacing.Best(plain, plain.Units.First(u => u.Def.Id == "goblin")), Is.Null, "a foe with no plates at all");
        }

        [Test]
        public void An_asleep_foe_does_not_turn_at_its_turn_end()
        {
            var (s, gob) = Setup(false, ("knight", 2, 4), ("cleric", 5, 7));
            gob.Facing = Up; // its Front away from the knight beside it
            gob.Buffs.Add(new BuffInstance { Def = s.Content.Buffs["sleep"], Remaining = 3 });
            ActsAfterAction(s, gob);
            var ev = Turn(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((5, 6)) });
            Assert.That(ev.OfType<TurnSkippedEvent>().Any(e => e.UnitId == gob.Id), Is.True, "its turn came and was lost");
            Assert.That(ev.OfType<FacingChangedEvent>().Any(e => e.UnitId == gob.Id), Is.False);
            Assert.That(gob.Facing, Is.EqualTo(Up));
        }

        [Test]
        public void The_same_board_always_gives_the_same_facing()
        {
            List<(int, Coord)> Run()
            {
                var (s, gob) = Setup(true, ("knight", 1, 3), ("cleric", 5, 7), ("mage", 2, 0));
                ActsAfterAction(s, gob);
                var ev = Turn(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((5, 6)) });
                return ev.OfType<FacingChangedEvent>().Select(f => (f.UnitId, f.Facing)).Concat(s.Units.Select(u => (u.Id, u.Facing))).ToList();
            }
            Assert.That(Run(), Is.EqualTo(Run()));
        }
    }
}
