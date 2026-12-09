using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.World;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2513 (BIBLE 28.15.1): the computed paths on the region map. Loads a region's cost grid (<c>RegionDef.Cost</c>, a
    /// TextAsset of <see cref="TerrainGrid"/> bytes) once per run and hands it to Core, and draws a way (the trip still ahead
    /// of the caravan, or the way to a tapped place) as a dotted line that winds with the land, at a constant screen size.
    /// </summary>
    public static class WorldMapPaths
    {
        /// <summary>Screen points between dots, and a dot's radius.</summary>
        public const float DotGap = 10f, DotRadius = 2.8f, DotRim = 1.2f;
        public static readonly Color DotColor = new Color(1f, 0.86f, 0.42f, 0.95f);
        public static readonly Color DotRimColor = new Color(0.16f, 0.11f, 0.06f, 0.8f);
        public const string WayName = "worldmap-way";

        static readonly Dictionary<string, TerrainGrid> grids = new Dictionary<string, TerrainGrid>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The region's cost grid, loaded once; null when it names none or the file is missing, stale or wrong (a
        /// warning says why), and the map then keeps its authored roads.</summary>
        public static TerrainGrid Grid(RegionDef region)
        {
            if (region == null || string.IsNullOrWhiteSpace(region.Cost)) return null;
            if (grids.TryGetValue(region.Id, out var cached)) return cached;
            TerrainGrid grid = null;
            try
            {
                var asset = Resources.Load<TextAsset>(region.Cost);
                if (asset == null) Debug.LogWarning($"[WorldMapPaths] region {region.Id}: no cost grid at Resources/{region.Cost}.bytes");
                else
                {
                    grid = TerrainGrid.FromBytes(asset.bytes, region.CostCell);
                    var problem = grid.CoverageProblem(region);
                    if (problem != null) { Debug.LogWarning($"[WorldMapPaths] {problem}"); grid = null; }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[WorldMapPaths] region {region.Id}: {e.Message}");
                grid = null;
            }
            grids[region.Id] = grid;
            return grid;
        }

        /// <summary>The region's leg paths for <paramref name="save"/>, or null with no grid.</summary>
        public static RoutePaths For(RegionDef region, SaveData save)
        {
            var grid = Grid(region);
            return grid == null ? null : RoutePaths.For(region, grid, save);
        }

        /// <summary>Shows <paramref name="line"/> (art pixels) as the map's one way, over the roads and under the pins;
        /// null or a one-point line takes it down.</summary>
        public static void ShowWay(VisualElement map, RegionDef region, WorldPoint[] line)
        {
            if (map == null || region == null) return;
            ClearWay(map);
            if (line == null || line.Length < 2) return;
            var pts = new Vector2[line.Length];
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(line[i].X, line[i].Y);
            var way = new WorldMapMarks.Layer(WayName, region, (p, k, s) => PaintWay(p, pts, k, s));
            int at = map.childCount;
            for (int i = 0; i < map.childCount; i++)
                if (map[i].name == "worldmap-road") { at = i + 1; break; }
            map.Insert(Math.Min(at, map.childCount), way);
        }

        public static void ClearWay(VisualElement map) => map?.Q(WayName)?.RemoveFromHierarchy();

        /// <summary>Dots every <see cref="DotGap"/> screen points along the line, each an ink-rimmed gold bead.</summary>
        static void PaintWay(Painter2D p, Vector2[] pts, float k, float s)
        {
            if (k <= 0f) return;
            float gap = WorldMapMarks.Local(DotGap, s), r = WorldMapMarks.Local(DotRadius, s), rim = WorldMapMarks.Local(DotRim, s);
            var dots = new List<Vector2>();
            float carry = 0f;
            dots.Add(pts[0] * k);
            for (int i = 1; i < pts.Length; i++)
            {
                var a = pts[i - 1] * k;
                var b = pts[i] * k;
                float len = Vector2.Distance(a, b);
                float d = gap - carry;
                while (d <= len)
                {
                    dots.Add(Vector2.Lerp(a, b, len > 0f ? d / len : 1f));
                    d += gap;
                }
                carry = len - (d - gap);
            }
            p.fillColor = DotRimColor;
            foreach (var c in dots) { p.BeginPath(); p.Arc(c, r + rim, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill(); }
            p.fillColor = DotColor;
            foreach (var c in dots) { p.BeginPath(); p.Arc(c, r, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill(); }
        }
    }
}
