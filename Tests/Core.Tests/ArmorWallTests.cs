using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3286 (§13.5): plate walls sit on sides relative to the facing and turn with it; a broken or open side
    /// guards nothing; a class has at most four walls of 1..6 pips on distinct sides.</summary>
    public class ArmorWallTests
    {
        // Y grows down: facing down (0,1), the unit's right hand points to -X.
        [TestCase(0, 1, PlateSide.Front, 0, 1)]
        [TestCase(0, 1, PlateSide.Back, 0, -1)]
        [TestCase(0, 1, PlateSide.Right, -1, 0)]
        [TestCase(0, 1, PlateSide.Left, 1, 0)]
        [TestCase(0, -1, PlateSide.Front, 0, -1)]
        [TestCase(0, -1, PlateSide.Back, 0, 1)]
        [TestCase(0, -1, PlateSide.Right, 1, 0)]
        [TestCase(0, -1, PlateSide.Left, -1, 0)]
        [TestCase(1, 0, PlateSide.Front, 1, 0)]
        [TestCase(1, 0, PlateSide.Back, -1, 0)]
        [TestCase(1, 0, PlateSide.Right, 0, 1)]
        [TestCase(1, 0, PlateSide.Left, 0, -1)]
        [TestCase(-1, 0, PlateSide.Front, -1, 0)]
        [TestCase(-1, 0, PlateSide.Back, 1, 0)]
        [TestCase(-1, 0, PlateSide.Right, 0, -1)]
        [TestCase(-1, 0, PlateSide.Left, 0, 1)]
        public void EdgeOf_turns_each_side_with_the_facing(int fx, int fy, PlateSide side, int ex, int ey)
        {
            var u = new Unit { Facing = new Coord(fx, fy) };
            Assert.That(u.EdgeOf(side), Is.EqualTo(new Coord(ex, ey)));
        }

        [Test]
        public void WallOn_is_null_for_an_open_or_broken_side()
        {
            var u = new Unit { Facing = new Coord(1, 0) };
            var front = u.AddWall(PlateSide.Front, 3, false);
            u.AddWall(PlateSide.Left, 2, true);
            Assert.That(u.WallOn(new Coord(1, 0)), Is.SameAs(front));
            Assert.That(u.WallOn(new Coord(0, -1)).Unyielding, Is.True);
            Assert.That(u.WallOn(new Coord(-1, 0)), Is.Null, "the back is open");
            Assert.That(u.WallOn(new Coord(0, 1)), Is.Null, "the right is open");
            front.Pips = 0;
            Assert.That(u.WallOn(new Coord(1, 0)), Is.Null, "a broken wall guards nothing");
            Assert.That(u.HasPlate, Is.True);
            Assert.That(u.PlatePips, Is.EqualTo(2));
            Assert.That(u.PlatePipsMax, Is.EqualTo(5));
        }

        [Test]
        public void Clone_copies_walls_deeply()
        {
            var u = new Unit();
            u.AddWall(PlateSide.Front, 4, false);
            var c = u.Clone();
            c.Walls[0].Pips = 1;
            c.AddWall(PlateSide.Back, 2, false);
            Assert.That(u.Walls.Count, Is.EqualTo(1));
            Assert.That(u.Walls[0].Pips, Is.EqualTo(4));
        }

        [Test]
        public void Validation_rejects_seven_pips_a_repeated_side_and_five_walls()
        {
            var db = Mini();
            var gob = db.Classes["goblin"];
            gob.Plate(7);
            Assert.That(ContentLoader.Validate(db).Any(p => p.Contains("Pips 7 out of range")), Is.True);

            gob.Plates = new() { new PlateDef { Side = PlateSide.Front, Pips = 2 }, new PlateDef { Side = PlateSide.Front, Pips = 3 } };
            Assert.That(ContentLoader.Validate(db).Any(p => p.Contains("plate side Front repeated")), Is.True);

            gob.Plates = new() { new PlateDef { Side = PlateSide.Front, Pips = 1 }, new PlateDef { Side = PlateSide.Right, Pips = 1 },
                new PlateDef { Side = PlateSide.Back, Pips = 1 }, new PlateDef { Side = PlateSide.Left, Pips = 1 },
                new PlateDef { Side = PlateSide.Front, Pips = 1 } };
            Assert.That(ContentLoader.Validate(db).Any(p => p.Contains("5 plate walls, at most 4")), Is.True);
        }
    }
}
