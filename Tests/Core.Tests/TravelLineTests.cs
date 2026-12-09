using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.World;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2512 (BIBLE 28.2): the caravan's line follows the land: through a canyon, along a river to its crossing,
    /// onto a road where one goes its way, and never over water.</summary>
    public class TravelLineTests
    {
        const int Cell = 10;

        static WorldPoint P(float x, float y) => new WorldPoint { X = x, Y = y };

        static WorldPoint Centre(int x, int y) => P((x + 0.5f) * Cell, (y + 0.5f) * Cell);

        static bool OnWater(TerrainGrid g, WorldPoint p)
        {
            var c = g.CellAt(p.X, p.Y);
            return !g.IsLand(c.X, c.Y);
        }

        static IEnumerable<(int X, int Y)> CellsOf(TerrainGrid g, TravelLineResult r) => r.Cells.Select(i => (i % g.Width, i / g.Width));

        /// <summary>A 30x30 grid split by a ridge of costly ground at x = 15, with one cheap canyon through it at y = 25.</summary>
        static TerrainGrid Canyon()
        {
            var g = new TerrainGrid(30, 30, Cell);
            for (int y = 0; y < 30; y++) g.SetCost(15, y, y == 25 ? 1f : 200f);
            return g;
        }

        /// <summary>A 30x30 grid with a river down x = 14..15 and one bridge across it at y = 24.</summary>
        static TerrainGrid River(bool bridge = true)
        {
            var g = new TerrainGrid(30, 30, Cell);
            for (int y = 0; y < 30; y++) { g.SetCost(14, y, float.PositiveInfinity); g.SetCost(15, y, float.PositiveInfinity); }
            if (bridge) g.Crossings.Add(new TerrainCrossing(13, 24, 16, 24, 2f));
            return g;
        }

        [Test]
        public void The_line_slips_through_the_canyon_instead_of_over_the_ridge()
        {
            var g = Canyon();
            var r = TravelLine.Find(g, Centre(2, 2), Centre(27, 2));
            Assert.That(r, Is.Not.Null);
            var ridge = CellsOf(g, r).Where(c => c.X == 15).ToList();
            Assert.That(ridge, Is.EqualTo(new[] { (15, 25) }), "it crosses the ridge only by the canyon");
            Assert.That(r.Length, Is.GreaterThan(250f * 1.5f), "a circuitous line, far longer than the 250 px as the crow flies");
            Assert.That(r.Points.First().X, Is.EqualTo(Centre(2, 2).X).Within(0.01f));
            Assert.That(r.Points.Last().X, Is.EqualTo(Centre(27, 2).X).Within(0.01f));
        }

        [Test]
        public void The_line_follows_the_river_to_its_crossing_and_never_touches_water()
        {
            var g = River();
            var r = TravelLine.Find(g, Centre(3, 3), Centre(26, 3));
            Assert.That(r, Is.Not.Null);
            Assert.That(r.Crossings, Is.EqualTo(1));
            Assert.That(CellsOf(g, r), Does.Contain((13, 24)).And.Contain((16, 24)), "it goes over by the bridge");
            var land = r.Points.Where(p => p.X < 130 || p.X >= 160);
            Assert.That(land.Any(p => OnWater(g, p)), Is.False, "the smoothed line stays off the water either side");
        }

        [Test]
        public void Water_with_no_crossing_has_no_line()
        {
            Assert.That(TravelLine.Find(River(bridge: false), Centre(3, 3), Centre(26, 3)), Is.Null);
        }

        [Test]
        public void A_road_that_goes_the_same_way_is_taken()
        {
            var g = new TerrainGrid(30, 30, Cell);
            // A road that bows south: longer, but a third of the price per cell.
            var road = new List<WorldPoint> { Centre(2, 5), Centre(2, 12), Centre(27, 12), Centre(27, 5) };
            var off = TravelLine.Find(g, Centre(2, 5), Centre(27, 5));
            var on = TravelLine.Find(g, Centre(2, 5), Centre(27, 5), new[] { road });
            Assert.That(off.RoadLength, Is.EqualTo(0f));
            Assert.That(on.RoadLength, Is.GreaterThan(on.CrossLength), "most of the walk is on the road");
            Assert.That(on.Length, Is.GreaterThan(off.Length));
        }

        [Test]
        public void The_same_inputs_give_the_same_line()
        {
            var a = TravelLine.Find(Canyon(), Centre(2, 2), Centre(27, 28));
            var b = TravelLine.Find(Canyon(), Centre(2, 2), Centre(27, 28));
            Assert.That(b.Cells, Is.EqualTo(a.Cells));
            Assert.That(b.Points.Select(p => (p.X, p.Y)), Is.EqualTo(a.Points.Select(p => (p.X, p.Y))));
        }

        [Test]
        public void A_point_on_water_starts_from_the_nearest_bank()
        {
            var g = River();
            var r = TravelLine.Find(g, Centre(14, 3), Centre(3, 3));
            Assert.That(r, Is.Not.Null);
            Assert.That(OnWater(g, r.Points[0]), Is.False);
        }

        /// <summary>GG-T2511: the moors' shipped grid covers the art, and the line from the vault to the Pilgrim Stone, the
        /// whole region west to east, keeps off the water and is never shorter than the crow's line.</summary>
        [Test]
        public void The_moors_grid_covers_the_art_and_routes_west_to_east()
        {
            var region = TestKit.Real.World.Regions.First(r => r.Id == "greenvalley");
            Assert.That(region.Cost, Is.Not.Null.And.Not.Empty);
            var path = System.IO.Path.Combine(TestKit.RepoRoot, "Assets", "Convergence", "Resources", region.Cost + ".bytes");
            var g = TerrainGrid.FromBytes(System.IO.File.ReadAllBytes(path), region.CostCell);
            Assert.That(g.CoverageProblem(region), Is.Null);
            var a = region.TryNode("vault");
            var b = region.TryNode("pilgrim-stone");
            var roads = region.Edges.Where(e => e.Points.Count > 0).Select(e => (IList<WorldPoint>)e.Points);
            var r = TravelLine.Find(g, P(a.X, a.Y), P(b.X, b.Y), roads);
            Assert.That(r, Is.Not.Null, "the moors are crossable from end to end");
            Assert.That(r.Points.Any(p => OnWater(g, p)), Is.False);
            double crow = System.Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            Assert.That(r.Length, Is.GreaterThanOrEqualTo(crow * 0.99));
        }

        /// <summary>GG-T2513: a trip through the moors' waypoints is one joined line, and the caravan's share of the way
        /// lands on it: the start at 0, the end at 1, and the road ahead shrinks as it goes.</summary>
        [Test]
        public void Route_paths_join_a_trip_and_place_the_caravan_along_it()
        {
            var region = TestKit.Real.World.Regions.First(r => r.Id == "greenvalley");
            var path = System.IO.Path.Combine(TestKit.RepoRoot, "Assets", "Convergence", "Resources", region.Cost + ".bytes");
            var paths = new Convergence.Meta.RoutePaths(region, TerrainGrid.FromBytes(System.IO.File.ReadAllBytes(path), region.CostCell));
            var trip = paths.Trip(new[] { "vault", "tithe-bridge", "tithe" });
            Assert.That(trip, Is.Not.Null);
            var vault = region.TryNode("vault");
            var tithe = region.TryNode("tithe");
            Assert.That(trip[0].X, Is.EqualTo(vault.X).Within(0.01f));
            Assert.That(trip[trip.Length - 1].X, Is.EqualTo(tithe.X).Within(0.01f));
            Assert.That(Convergence.Meta.RoutePaths.PointAt(trip, 1).Y, Is.EqualTo(tithe.Y).Within(0.01f));
            float whole = Convergence.Meta.RoutePaths.LengthOf(trip);
            float half = Convergence.Meta.RoutePaths.LengthOf(Convergence.Meta.RoutePaths.Ahead(trip, 0.5));
            Assert.That(half, Is.EqualTo(whole / 2).Within(whole * 0.01f));
            Assert.That(paths.Leg("vault", "tithe-bridge"), Is.SameAs(paths.Leg("vault", "tithe-bridge")), "legs are cached");
        }

        [Test]
        public void The_grid_round_trips_its_bytes_and_checks_the_cell()
        {
            var g = River();
            g.SetCost(3, 4, 7.5f);
            var back = TerrainGrid.FromBytes(g.ToBytes(), Cell);
            Assert.That(back.Width, Is.EqualTo(30));
            Assert.That(back.Cost(3, 4), Is.EqualTo(7.5f));
            Assert.That(back.IsLand(14, 0), Is.False);
            Assert.That(back.Crossings, Has.Count.EqualTo(1));
            Assert.Throws<System.IO.InvalidDataException>(() => TerrainGrid.FromBytes(g.ToBytes(), Cell * 2));
        }
    }
}
