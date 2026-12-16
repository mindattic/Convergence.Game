using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3417: the shared geometry helpers that replaced hand-written copies.</summary>
    public class GeometryHelperTests
    {
        [Test]
        public void Steps_toward_try_the_longer_axis_first_and_x_on_a_tie()
        {
            var at = new Coord(2, 2);
            Assert.That(at.StepsToward(new Coord(5, 3)), Is.EqualTo((new Coord(3, 2), new Coord(2, 3))));
            Assert.That(at.StepsToward(new Coord(3, 6)), Is.EqualTo((new Coord(2, 3), new Coord(3, 2))));
            Assert.That(at.StepsToward(new Coord(0, 0)), Is.EqualTo((new Coord(1, 2), new Coord(2, 1))), "a tie goes to x");
        }

        [Test]
        public void Nearest_breaks_ties_by_the_lowest_id_whatever_the_list_order()
        {
            var (s, _) = Battle(Mini(), Stage(("wolf", 2, 2), ("wolf", 4, 2)), ("knight", 3, 2), ("cleric", 5, 7));
            var k = Hero(s, "knight");
            var wolves = s.Units.Where(u => u.Def.Id == "wolf").OrderBy(u => u.Id).ToList();
            Assert.That(s.Nearest(o => o.Def.Id == "wolf", k.DistanceTo), Is.SameAs(wolves[0]));
            s.Units.Reverse();
            Assert.That(s.Nearest(o => o.Def.Id == "wolf", k.DistanceTo), Is.SameAs(wolves[0]), "list order never decides");
            Assert.That(s.Nearest(o => false, k.DistanceTo), Is.Null);
        }

        [Test]
        public void Covers_from_matches_occupies_at_the_units_own_anchor()
        {
            var (s, _) = Battle(Mini(), Stage(("wolf", 2, 2)), ("knight", 0, 0), ("cleric", 5, 7));
            var w = s.Units.First(u => u.Def.Id == "wolf");
            foreach (var c in new[] { new Coord(2, 2), new Coord(3, 2), new Coord(2, 3) })
                Assert.That(w.CoversFrom(w.Pos, c), Is.EqualTo(w.Occupies(c)), c.ToString());
        }
    }
}
