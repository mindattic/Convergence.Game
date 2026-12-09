using System;
using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Core.World
{
    /// <summary>Where the caravan is on its region's <see cref="RegionDef.Route"/> (GG-T2489): the waypoint it stands at
    /// (or left), the waypoints it has reached, and how far along the leg to the next one it is while moving.</summary>
    public sealed class RouteProgress
    {
        /// <summary>The waypoint the caravan stands at, or set out from while <see cref="LegDistance"/> is above 0.</summary>
        public int WaypointIndex;
        public HashSet<string> Visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Art pixels along the leg to the next waypoint; 0 is standing at <see cref="WaypointIndex"/>.</summary>
        public double LegDistance;
    }

    /// <summary>What reaching a waypoint sets off; other systems act on the ones they care about.</summary>
    public enum ArrivalKind
    {
        /// <summary>Every arrival: quests listening for "reach this place" (Quests.RecordArrival).</summary>
        Arrived,
        /// <summary>A Stage waypoint: its battle is revealed on the map (GG-T2523).</summary>
        StageRevealed,
        /// <summary>A Settlement waypoint: its shops restock (GG-T2559).</summary>
        Restock,
        /// <summary>The route's last waypoint (B): the onward roadsign is in reach.</summary>
        RouteEnd,
    }

    public readonly struct Arrival
    {
        public readonly string Node;
        public readonly ArrivalKind Kind;
        public Arrival(string node, ArrivalKind kind) { Node = node; Kind = kind; }
        public override string ToString() => Kind + " " + Node;
    }

    /// <summary>
    /// The caravan's route rules (GG-T2489, BIBLE 28.15.1): pure, no world clock and no randomness (Q1). The caravan moves
    /// only along its region's route, one waypoint at a time, west to east; the leg's path is <see cref="TravelLine"/>'s
    /// (GG-T2513). Arriving marks the waypoint visited and says what the arrival sets off.
    /// </summary>
    public static class CaravanRoute
    {
        /// <summary>Q2 default (GG-T2492): the caravan may move on while the heroes are away from it; the owner separates
        /// "the caravan reaches a destination" from "the heroes have returned". False makes Move on wait for the party.</summary>
        public const bool MovesWithoutParty = true;

        /// <summary>Q-default: the caravan does not leave a Stage waypoint until that stage is cleared, so the story's
        /// battles stay in order along the road.</summary>
        public const bool StageHoldsTheCaravan = true;

        /// <summary>A progress standing at the route's start with only it visited; null with no route.</summary>
        public static RouteProgress AtStart(RegionDef region)
        {
            if (region?.Start == null) return null;
            var p = new RouteProgress();
            p.Visited.Add(region.Start);
            return p;
        }

        /// <summary>A progress standing at <paramref name="nodeId"/> with every waypoint up to it visited; null when it is not
        /// a waypoint (older saves are placed on the route this way, GG-T2490).</summary>
        public static RouteProgress At(RegionDef region, string nodeId)
        {
            int at = region?.WaypointIndex(nodeId) ?? -1;
            if (at < 0) return null;
            var p = new RouteProgress { WaypointIndex = at };
            for (int i = 0; i <= at; i++) p.Visited.Add(region.Route[i]);
            return p;
        }

        /// <summary>The waypoint the caravan stands at or set out from.</summary>
        public static string Current(RegionDef region, RouteProgress p)
        {
            if (region?.Route == null || p == null || p.WaypointIndex < 0 || p.WaypointIndex >= region.Route.Count) return null;
            return region.Route[p.WaypointIndex];
        }

        /// <summary>The next waypoint along the route; null at its end.</summary>
        public static string Next(RegionDef region, RouteProgress p)
        {
            if (region?.Route == null || p == null) return null;
            int i = p.WaypointIndex + 1;
            return i >= 0 && i < region.Route.Count ? region.Route[i] : null;
        }

        public static bool IsVisited(RouteProgress p, string nodeId) => p != null && nodeId != null && p.Visited.Contains(nodeId);

        public static bool IsMoving(RouteProgress p) => p != null && p.LegDistance > 0;

        /// <summary>Null when the caravan may set out for the next waypoint, else why not, in words for the player.</summary>
        /// <param name="stageCleared">Whether a stage id is cleared; null treats every stage as cleared.</param>
        /// <param name="partyWithCaravan">Whether the heroes are with the wagons (only read when <see cref="MovesWithoutParty"/> is false).</param>
        public static string CanAdvance(RegionDef region, RouteProgress p, Func<string, bool> stageCleared = null, bool partyWithCaravan = true)
        {
            if (region?.Route == null || region.Route.Count < 2) return "This land has no road for the caravan.";
            if (p == null) return "The caravan isn't on this road.";
            var next = Next(region, p);
            if (next == null) return "The caravan is at the end of this road.";
            if (!MovesWithoutParty && !partyWithCaravan) return "Wait for the heroes to rejoin the caravan.";
            if (StageHoldsTheCaravan && stageCleared != null)
            {
                var here = region.TryNode(Current(region, p));
                if (here != null && here.Kind == NodeKind.Stage && !string.IsNullOrEmpty(here.StageId) && !stageCleared(here.StageId))
                    return $"The way on is held. Win the fight at {here.Name ?? here.Id} first.";
            }
            return null;
        }

        /// <summary>Moves the caravan onto the next waypoint: it now stands there, it is visited, and the leg is done. Returns
        /// what the arrival sets off (empty when there was no next waypoint). Does not check <see cref="CanAdvance"/>.</summary>
        public static List<Arrival> Arrive(RegionDef region, RouteProgress p)
        {
            var events = new List<Arrival>();
            var next = Next(region, p);
            if (next == null) return events;
            p.WaypointIndex++;
            p.LegDistance = 0;
            bool first = p.Visited.Add(next);
            events.Add(new Arrival(next, ArrivalKind.Arrived));
            var node = region.TryNode(next);
            if (node != null && node.Kind == NodeKind.Stage && first) events.Add(new Arrival(next, ArrivalKind.StageRevealed));
            if (node != null && node.Kind == NodeKind.Settlement) events.Add(new Arrival(next, ArrivalKind.Restock));
            if (string.Equals(next, region.End, StringComparison.OrdinalIgnoreCase)) events.Add(new Arrival(next, ArrivalKind.RouteEnd));
            return events;
        }
    }
}
