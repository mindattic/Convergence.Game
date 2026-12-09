using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.World;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2489 (BIBLE 28.15.1): the caravan moves along its route one waypoint at a time, west to east.</summary>
    public class CaravanRouteTests
    {
        static RegionDef Moors() => TestKit.Real.Region("greenvalley");

        [Test]
        public void The_caravan_starts_at_A_and_steps_one_waypoint_at_a_time()
        {
            var r = Moors();
            var p = CaravanRoute.AtStart(r);
            Assert.That(CaravanRoute.Current(r, p), Is.EqualTo("vault"));
            Assert.That(CaravanRoute.Next(r, p), Is.EqualTo("tithe-bridge"));
            Assert.That(CaravanRoute.CanAdvance(r, p), Is.Null);
            var events = CaravanRoute.Arrive(r, p);
            Assert.That(CaravanRoute.Current(r, p), Is.EqualTo("tithe-bridge"));
            Assert.That(CaravanRoute.IsVisited(p, "tithe-bridge"), Is.True);
            Assert.That(events.Select(e => e.Kind), Is.EqualTo(new[] { ArrivalKind.Arrived }));
        }

        [Test]
        public void A_settlement_restocks_a_stage_is_revealed_once_and_B_ends_the_road()
        {
            var r = Moors();
            var p = CaravanRoute.At(r, "tithe-bridge");
            Assert.That(CaravanRoute.Arrive(r, p).Select(e => e.Kind), Does.Contain(ArrivalKind.Restock), "Tithe is a settlement");
            Assert.That(CaravanRoute.Arrive(r, p).Select(e => e.Kind), Does.Contain(ArrivalKind.StageRevealed), "moors-1 is a stage");
            p = CaravanRoute.At(r, "moors-3");
            var end = CaravanRoute.Arrive(r, p);
            Assert.That(end.Select(e => e.Kind), Does.Contain(ArrivalKind.RouteEnd));
            Assert.That(CaravanRoute.Next(r, p), Is.Null);
            Assert.That(CaravanRoute.CanAdvance(r, p), Does.Contain("end of this road"));
            Assert.That(CaravanRoute.Arrive(r, p), Is.Empty);
        }

        [Test]
        public void An_uncleared_stage_holds_the_caravan()
        {
            var r = Moors();
            var p = CaravanRoute.At(r, "moors-1");
            Assert.That(CaravanRoute.CanAdvance(r, p, _ => false), Does.Contain("first"));
            Assert.That(CaravanRoute.CanAdvance(r, p, id => id == "greenvalley-01"), Is.Null);
        }

        [Test]
        public void Placing_on_a_waypoint_visits_everything_before_it_and_off_route_is_null()
        {
            var r = Moors();
            var p = CaravanRoute.At(r, "moors-1");
            Assert.That(p.Visited, Is.EquivalentTo(new[] { "vault", "tithe-bridge", "tithe", "moors-1" }));
            Assert.That(CaravanRoute.At(r, "tithe-barn"), Is.Null);
        }
    }
}
