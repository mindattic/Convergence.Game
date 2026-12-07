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
    /// GG-T1722 (BIBLE §28.3): the region map's static, decorative road path and the you-are-here pin. Both are painted
    /// over the art in art-pixel positions but at a constant on-screen width and size, whatever the art's points-per-pixel
    /// (native resolution differs per device) or the view's scale: the drawing divides its widths by the layer's world
    /// scale, so the road never thins to a hair or swells to a band, and the caravan is always plain to find.
    /// The road is every open road of the region (no RevealedBy, or opened by a woken waystone or a cleared stage, or
    /// already drawn in the save); the pin stands where the caravan is, along its route when travelling, else at its node.
    /// Neither takes a tap: node pins under and over them stay tappable.
    /// </summary>
    public static class WorldMapMarks
    {
        /// <summary>The road's dark casing and light core widths, in screen points.</summary>
        public const float RoadCasing = 7f, RoadCore = 3.5f;
        /// <summary>The pin's head radius and the tip-to-head-centre height, in screen points.</summary>
        public const float PinRadius = 11f, PinHeight = 28f;

        public static readonly Color RoadCasingColor = new Color(0.16f, 0.11f, 0.06f, 0.55f);
        public static readonly Color RoadCoreColor = new Color(0.93f, 0.84f, 0.62f, 0.85f);

        /// <summary>Adds the road layer (over the art, under the edge haze) and the pin layer (kept above everything the
        /// map holds) to the region map's art element.</summary>
        public static void Add(VisualElement map, RegionDef region, SaveData save)
        {
            if (map == null || region == null || region.Width <= 0 || region.Height <= 0) return;
            var w = save?.World;
            bool here = w != null && string.Equals(w.RegionId, region.Id, StringComparison.OrdinalIgnoreCase);
            RegionSave progress = null;
            if (here) w.Regions?.TryGetValue(region.Id, out progress);
            var roads = Roads(region, progress, save?.ClearedStages);
            var road = new Layer("worldmap-road", region, (p, k, s) => PaintRoads(p, roads, k, s));
            // Under the edge haze, so a road fades out with the land toward the scroll limits.
            int under = map.childCount;
            for (int i = 0; i < map.childCount; i++) if (map[i].name == "worldmap-haze") { under = i; break; }
            map.Insert(under, road);
            var at = here ? Caravan(region, w) : null;
            if (at == null) return;
            var pin = new Layer("worldmap-here", region, (p, k, s) => PaintPin(p, new Vector2(at.X * k, at.Y * k), s));
            map.Add(pin);
            // Later layers (node pins, the sky's grade) are added after this call; lift the pin over them once built.
            pin.schedule.Execute(() => pin.BringToFront());
        }

        /// <summary>The polylines of the region's open roads, in art pixels: an edge with no points runs straight
        /// between its nodes.</summary>
        public static List<Vector2[]> Roads(RegionDef region, RegionSave progress, IEnumerable<string> clearedStages)
        {
            var open = WorldGraph.Unlocked(progress?.Woken, clearedStages);
            var drawn = new HashSet<string>(progress?.RevealedEdges ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var list = new List<Vector2[]>();
            foreach (var e in region.Edges)
            {
                if (e == null) continue;
                if (!open(e) && !drawn.Contains(e.A + "-" + e.B) && !drawn.Contains(e.B + "-" + e.A)) continue;
                var pts = Polyline(region, e);
                if (pts != null) list.Add(pts);
            }
            return list;
        }

        /// <summary>An edge's road in art pixels; null when it has no points and an end node is missing.</summary>
        public static Vector2[] Polyline(RegionDef region, EdgeDef e)
        {
            if (e.Points != null && e.Points.Count >= 2)
            {
                var pts = new Vector2[e.Points.Count];
                for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(e.Points[i]?.X ?? 0f, e.Points[i]?.Y ?? 0f);
                return pts;
            }
            var a = region.TryNode(e.A);
            var b = region.TryNode(e.B);
            return a == null || b == null ? null : new[] { new Vector2(a.X, a.Y), new Vector2(b.X, b.Y) };
        }

        /// <summary>Where the caravan is, in art pixels: along its route when travelling, else at its node; null when
        /// neither is known in this region.</summary>
        public static WorldPoint Caravan(RegionDef region, WorldSave w)
        {
            if (region == null || w == null) return null;
            var travel = WorldSaveAdapter.Travel(w, region);
            if (travel != null && travel.LegCount > 0) return travel.Position;
            var n = region.TryNode(w.NodeId);
            return n == null ? null : new WorldPoint { X = n.X, Y = n.Y };
        }

        /// <summary>A width of <paramref name="screen"/> points drawn inside an element whose world scale is
        /// <paramref name="worldScale"/>: the local width that lands at that screen width.</summary>
        public static float Local(float screen, float worldScale) => worldScale > 1e-4f ? screen / worldScale : screen;

        private static void PaintRoads(Painter2D p, List<Vector2[]> roads, float k, float s)
        {
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            Pass(RoadCasingColor, RoadCasing);
            Pass(RoadCoreColor, RoadCore);

            void Pass(Color c, float width)
            {
                p.strokeColor = c;
                p.lineWidth = Local(width, s);
                foreach (var pts in roads)
                {
                    p.BeginPath();
                    p.MoveTo(pts[0] * k);
                    for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i] * k);
                    p.Stroke();
                }
            }
        }

        /// <summary>A teardrop pin whose tip sits on <paramref name="tip"/>: a gold head with an ink eye, outlined in ink.</summary>
        private static void PaintPin(Painter2D p, Vector2 tip, float s)
        {
            float r = Local(PinRadius, s), h = Local(PinHeight, s);
            var c = tip + new Vector2(0f, -h);
            float a = Mathf.Acos(Mathf.Clamp(r / h, -1f, 1f)) * Mathf.Rad2Deg;
            // Shadow under the tip, then the drop: tip, up the right tangent, over the top, down the left tangent.
            p.fillColor = new Color(0f, 0f, 0f, 0.35f);
            p.BeginPath();
            p.Arc(tip, Local(4f, s), Angle.Degrees(0f), Angle.Degrees(360f));
            p.Fill();
            p.BeginPath();
            p.MoveTo(tip);
            p.Arc(c, r, Angle.Degrees(90f - a), Angle.Degrees(90f + a), ArcDirection.CounterClockwise);
            p.ClosePath();
            p.fillColor = Palette.Gold;
            p.Fill();
            p.strokeColor = Palette.Ink;
            p.lineWidth = Local(2f, s);
            p.lineJoin = LineJoin.Round;
            p.Stroke();
            p.fillColor = Palette.Ink;
            p.BeginPath();
            p.Arc(c, r * 0.4f, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Fill();
        }

        /// <summary>A full-size, untappable layer over the art that repaints when its size or world scale changes.</summary>
        private sealed class Layer : VisualElement
        {
            private readonly RegionDef region;
            private readonly Action<Painter2D, float, float> paint;
            private float lastScale = -1f;

            public Layer(string name, RegionDef region, Action<Painter2D, float, float> paint)
            {
                this.name = name;
                this.region = region;
                this.paint = paint;
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = 0; style.top = 0;
                style.width = Length.Percent(100); style.height = Length.Percent(100);
                generateVisualContent += Draw;
                RegisterCallback<GeometryChangedEvent>(_ => MarkDirtyRepaint());
                // A pinch or a panel rescale changes the world scale without a geometry change of our own.
                schedule.Execute(() =>
                {
                    float s = WorldScale();
                    if (!Mathf.Approximately(s, lastScale)) MarkDirtyRepaint();
                }).Every(200);
            }

            private float WorldScale()
            {
                var m = worldTransform;
                return new Vector2(m.m00, m.m10).magnitude;
            }

            private void Draw(MeshGenerationContext ctx)
            {
                var rect = contentRect;
                if (rect.width <= 0f || region.Width <= 0) return;
                lastScale = WorldScale();
                paint(ctx.painter2D, rect.width / region.Width, lastScale);
            }
        }
    }
}
