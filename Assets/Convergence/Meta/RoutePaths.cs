using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.World;

namespace Convergence.Meta
{
    /// <summary>One leg's paths (GG-T2513): the authored road between its ends, if roads join them, and the line computed
    /// over the land, which is the one the caravan and the heroes follow.</summary>
    public sealed class LegPath
    {
        public string From, To;
        /// <summary>The open authored roads joining the ends (<see cref="WorldGraph"/>); null when none do.</summary>
        public Route Road;
        /// <summary>The line over the land (<see cref="TravelLine"/>), keeping to the roads where they go its way; null when
        /// water cuts the ends apart with no crossing.</summary>
        public TravelLineResult Line;

        /// <summary>The path walked and drawn: the computed line, else the road, else nothing.</summary>
        public WorldPoint[] Points => Line?.Points ?? Road?.Points;
    }

    /// <summary>
    /// A region's leg paths (GG-T2513, BIBLE 28.15.1, owner 2026-12-09: the caravan's and the heroes' icons "move across the
    /// land ... slip through canyons and fjord rivers ... a circuitous route"). Built over the region's
    /// <see cref="TerrainGrid"/> with the roads open to this save; each leg is computed once and cached, so build one per
    /// map visit and ask it as often as needed. Deterministic, no UnityEngine.
    /// </summary>
    public sealed class RoutePaths
    {
        public readonly RegionDef Region;
        public readonly TerrainGrid Grid;
        readonly Func<EdgeDef, bool> open;
        readonly List<IList<WorldPoint>> roads = new List<IList<WorldPoint>>();
        readonly Dictionary<string, LegPath> legs = new Dictionary<string, LegPath>(StringComparer.OrdinalIgnoreCase);
        WorldGraph graph;

        /// <param name="open">Which roads the save has open; null is every road with no RevealedBy.</param>
        public RoutePaths(RegionDef region, TerrainGrid grid, Func<EdgeDef, bool> open = null)
        {
            Region = region ?? throw new ArgumentNullException(nameof(region));
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            this.open = open ?? (e => e.RevealedBy == null);
            foreach (var e in region.Edges)
            {
                if (e == null || !this.open(e)) continue;
                if (e.Points != null && e.Points.Count >= 2) { roads.Add(e.Points); continue; }
                var a = region.TryNode(e.A);
                var b = region.TryNode(e.B);
                if (a != null && b != null) roads.Add(new[] { new WorldPoint { X = a.X, Y = a.Y }, new WorldPoint { X = b.X, Y = b.Y } });
            }
        }

        /// <summary>The paths for this save: its region progress's woken waystones and its cleared stages open roads.</summary>
        public static RoutePaths For(RegionDef region, TerrainGrid grid, SaveData save)
        {
            RegionSave progress = null;
            save?.World?.Regions?.TryGetValue(region.Id, out progress);
            return new RoutePaths(region, grid, WorldGraph.Unlocked(progress?.Woken, save?.ClearedStages));
        }

        /// <summary>The leg between two nodes; null when a node is unknown. Cached.</summary>
        public LegPath Leg(string from, string to)
        {
            var a = Region.TryNode(from);
            var b = Region.TryNode(to);
            if (a == null || b == null) return null;
            string key = a.Id + "\n" + b.Id;
            if (legs.TryGetValue(key, out var leg)) return leg;
            graph ??= new WorldGraph(Region, open);
            leg = new LegPath
            {
                From = a.Id,
                To = b.Id,
                Road = graph.Find(a.Id, b.Id),
                Line = TravelLine.Find(Grid, new WorldPoint { X = a.X, Y = a.Y }, new WorldPoint { X = b.X, Y = b.Y }, roads),
            };
            legs[key] = leg;
            return leg;
        }

        /// <summary>The line from a point anywhere on the map (the caravan mid-road, a hero off it) to a node. Not cached.</summary>
        public TravelLineResult From(WorldPoint at, string to)
        {
            var b = Region.TryNode(to);
            return at == null || b == null ? null : TravelLine.Find(Grid, at, new WorldPoint { X = b.X, Y = b.Y }, roads);
        }

        /// <summary>A trip through <paramref name="nodes"/> in order, as one line: each leg's <see cref="LegPath.Points"/>
        /// joined end to end, or the straight line between two nodes where a leg has neither. Null with fewer than two.</summary>
        public WorldPoint[] Trip(IList<string> nodes)
        {
            if (nodes == null || nodes.Count < 2) return null;
            var line = new List<WorldPoint>();
            for (int i = 1; i < nodes.Count; i++)
            {
                var pts = Leg(nodes[i - 1], nodes[i])?.Points;
                if (pts == null || pts.Length == 0)
                {
                    var a = Region.TryNode(nodes[i - 1]);
                    var b = Region.TryNode(nodes[i]);
                    if (a == null || b == null) continue;
                    pts = new[] { new WorldPoint { X = a.X, Y = a.Y }, new WorldPoint { X = b.X, Y = b.Y } };
                }
                for (int k = 0; k < pts.Length; k++)
                    if (line.Count == 0 || k > 0) line.Add(pts[k]);
            }
            return line.Count >= 2 ? line.ToArray() : null;
        }

        public static float LengthOf(WorldPoint[] line)
        {
            if (line == null) return 0f;
            double d = 0;
            for (int i = 1; i < line.Length; i++) d += Math.Sqrt(Sq(line[i].X - line[i - 1].X) + Sq(line[i].Y - line[i - 1].Y));
            return (float)d;
        }

        /// <summary>The point <paramref name="fraction"/> (0..1, clamped) of the way along <paramref name="line"/>.</summary>
        public static WorldPoint PointAt(WorldPoint[] line, double fraction)
        {
            if (line == null || line.Length == 0) return null;
            if (line.Length == 1) return new WorldPoint { X = line[0].X, Y = line[0].Y };
            double along = Math.Max(0, Math.Min(1, fraction)) * LengthOf(line);
            for (int i = 1; i < line.Length; i++)
            {
                double seg = Math.Sqrt(Sq(line[i].X - line[i - 1].X) + Sq(line[i].Y - line[i - 1].Y));
                if (along <= seg || i == line.Length - 1)
                {
                    double t = seg > 0 ? Math.Min(1, along / seg) : 1;
                    return new WorldPoint { X = (float)(line[i - 1].X + (line[i].X - line[i - 1].X) * t), Y = (float)(line[i - 1].Y + (line[i].Y - line[i - 1].Y) * t) };
                }
                along -= seg;
            }
            var end = line[line.Length - 1];
            return new WorldPoint { X = end.X, Y = end.Y };
        }

        /// <summary>The part of <paramref name="line"/> from <paramref name="fraction"/> of the way along to its end: the road
        /// still ahead of the caravan.</summary>
        public static WorldPoint[] Ahead(WorldPoint[] line, double fraction)
        {
            if (line == null || line.Length < 2) return line;
            double along = Math.Max(0, Math.Min(1, fraction)) * LengthOf(line);
            var ahead = new List<WorldPoint>();
            for (int i = 1; i < line.Length; i++)
            {
                double seg = Math.Sqrt(Sq(line[i].X - line[i - 1].X) + Sq(line[i].Y - line[i - 1].Y));
                if (ahead.Count == 0)
                {
                    if (along > seg && i < line.Length - 1) { along -= seg; continue; }
                    double t = seg > 0 ? Math.Min(1, along / seg) : 1;
                    ahead.Add(new WorldPoint { X = (float)(line[i - 1].X + (line[i].X - line[i - 1].X) * t), Y = (float)(line[i - 1].Y + (line[i].Y - line[i - 1].Y) * t) });
                }
                ahead.Add(line[i]);
            }
            return ahead.ToArray();
        }

        static double Sq(double v) => v * v;
    }
}
