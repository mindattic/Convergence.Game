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
    /// GG-T1722 (BIBLE §28.3): the region map's static, decorative road path, painted over the art in art-pixel
    /// positions but at a constant on-screen width, whatever the art's points-per-pixel (native resolution differs per
    /// device) or the view's scale: the drawing divides its widths by the layer's world scale, so the road never thins
    /// to a hair or swells to a band. The road is every open road of the region (no RevealedBy, or opened by a cleared
    /// stage). It takes no tap: node pins over it stay tappable.
    /// </summary>
    public static class WorldMapMarks
    {
        /// <summary>The road's dark casing and light core widths, in screen points.</summary>
        public const float RoadCasing = 7f, RoadCore = 3.5f;

        public static readonly Color RoadCasingColor = new Color(0.16f, 0.11f, 0.06f, 0.55f);
        public static readonly Color RoadCoreColor = new Color(0.93f, 0.84f, 0.62f, 0.85f);

        /// <summary>Adds the road layer (over the art, under the edge haze) to the region map's art element.</summary>
        public static void Add(VisualElement map, RegionDef region, SaveData save)
        {
            if (map == null || region == null || region.Width <= 0 || region.Height <= 0) return;
            var roads = Roads(region, save?.ClearedStages);
            var road = new Layer("worldmap-road", region, (p, k, s) => PaintRoads(p, roads, k, s));
            // Under the edge haze, so a road fades out with the land toward the scroll limits.
            int under = map.childCount;
            for (int i = 0; i < map.childCount; i++) if (map[i].name == "worldmap-haze") { under = i; break; }
            map.Insert(under, road);
        }

        /// <summary>The polylines of the region's open roads, in art pixels: an edge with no points runs straight
        /// between its nodes.</summary>
        public static List<Vector2[]> Roads(RegionDef region, IEnumerable<string> clearedStages)
        {
            var open = WorldGraph.Unlocked(null, clearedStages);
            var list = new List<Vector2[]>();
            foreach (var e in region.Edges)
            {
                if (e == null || !open(e)) continue;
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

        /// <summary>A full-size, untappable layer over the art that repaints when its size or world scale changes.</summary>
        internal sealed class Layer : VisualElement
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
