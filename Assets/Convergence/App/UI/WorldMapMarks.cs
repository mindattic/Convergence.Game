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
    /// GG-T1726: with a party, the pin is the party marker, the party's portraits in a small cluster on a stem (no travel
    /// line); with none it is the plain teardrop.
    /// Neither takes a tap: node pins under and over them stay tappable.
    /// </summary>
    public static class WorldMapMarks
    {
        /// <summary>The road's dark casing and light core widths, in screen points.</summary>
        public const float RoadCasing = 7f, RoadCore = 3.5f;
        /// <summary>The pin's head radius and the tip-to-head-centre height, in screen points.</summary>
        public const float PinRadius = 11f, PinHeight = 28f;
        /// <summary>GG-T1726: the party marker's portrait side, how far each portrait tucks under the one before, the
        /// gold plate's rim and ink border, a portrait's ink ring, and the stem from the plate down to the point, in
        /// screen points; at most <see cref="MaxFaces"/> portraits.</summary>
        public const float FaceSize = 26f, FaceOverlap = 9f, PlateRim = 3f, PlateBorder = 2f, FaceBorder = 1.5f, StemHeight = 12f;
        public const int MaxFaces = 6;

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
            var faces = Faces(save);
            // GG-T2513: the point lives in a holder so MovePin can walk it along a computed line later.
            var held = new PinAt { At = at };
            var pin = new Layer("worldmap-here", region, faces.Count > 0
                ? (Action<Painter2D, float, float>)((p, k, s) => PaintStem(p, new Vector2(held.At.X * k, held.At.Y * k), s))
                : (p, k, s) => PaintPin(p, new Vector2(held.At.X * k, held.At.Y * k), s)) { userData = held };
            map.Add(pin);
            var party = faces.Count > 0 ? PartyPin(map, at, faces) : null;
            // Later layers (node pins, the sky's grade) are added after this call; lift the pin over them once built.
            pin.schedule.Execute(() =>
            {
                pin.BringToFront();
                party?.BringToFront();
            });
        }

        /// <summary>The pin's point, in art pixels; held so it can move.</summary>
        private sealed class PinAt { public WorldPoint At; }

        /// <summary>GG-T2513: stands the you-are-here pin and the party's portraits at <paramref name="at"/> (art pixels),
        /// such as the caravan's place along the computed line rather than along the authored road.</summary>
        public static void MovePin(VisualElement map, WorldPoint at)
        {
            if (map == null || at == null) return;
            if (map.Q("worldmap-here") is VisualElement pin && pin.userData is PinAt held)
            {
                held.At = at;
                pin.MarkDirtyRepaint();
            }
            if (map.Q("worldmap-party") is VisualElement party)
            {
                float k = WorldMapScreen.PointsPerArtPixel(map.scaledPixelsPerPoint);
                party.userData = new Rect(at.X, at.Y, 0f, 0f);
                party.style.left = at.X * k;
                party.style.top = at.Y * k;
            }
        }

        /// <summary>GG-T1726: the party's class ids for the pin's portrait cluster, in party order, at most
        /// <see cref="MaxFaces"/>.</summary>
        public static List<string> Faces(SaveData save)
        {
            var list = new List<string>();
            if (save?.Party == null) return list;
            foreach (var id in save.Party)
            {
                if (list.Count >= MaxFaces) break;
                if (!string.IsNullOrEmpty(id) && save.Hero(id) != null) list.Add(id);
            }
            return list;
        }

        /// <summary>GG-T1726 (BIBLE §28.3): the party marker, the party's portraits overlapping in a small gold plate
        /// standing on the stem over the caravan's point. A zero-size anchor at the point (the screen moves it with the
        /// art's scale) holds a zero-size scaler that undoes the world scale, so the cluster stays one size on screen.</summary>
        private static VisualElement PartyPin(VisualElement map, WorldPoint at, List<string> faces)
        {
            var anchor = new VisualElement { name = "worldmap-party", pickingMode = PickingMode.Ignore, userData = new Rect(at.X, at.Y, 0f, 0f) };
            anchor.style.position = Position.Absolute;
            anchor.style.left = at.X; anchor.style.top = at.Y;
            anchor.style.width = 0; anchor.style.height = 0;
            anchor.style.overflow = Overflow.Visible;
            var scaler = new VisualElement { pickingMode = PickingMode.Ignore };
            scaler.style.position = Position.Absolute;
            scaler.style.left = 0; scaler.style.top = 0;
            scaler.style.width = 0; scaler.style.height = 0;
            scaler.style.transformOrigin = new TransformOrigin(0, 0);
            anchor.Add(scaler);
            var plate = new VisualElement { name = "worldmap-party-plate", pickingMode = PickingMode.Ignore };
            plate.style.position = Position.Absolute;
            plate.style.left = 0; plate.style.top = -StemHeight;
            plate.style.translate = new Translate(Length.Percent(-50), Length.Percent(-100));
            plate.style.flexDirection = FlexDirection.Row;
            plate.style.flexShrink = 0;
            plate.style.backgroundColor = Palette.Gold;
            Border(plate, PlateBorder, FaceSize / 2f + PlateRim + PlateBorder);
            plate.style.paddingLeft = plate.style.paddingRight = plate.style.paddingTop = plate.style.paddingBottom = PlateRim;
            scaler.Add(plate);
            for (int i = 0; i < faces.Count; i++)
            {
                var face = new VisualElement { name = "worldmap-party-face", pickingMode = PickingMode.Ignore };
                face.style.width = face.style.height = FaceSize;
                face.style.flexShrink = 0;
                face.style.backgroundColor = Palette.Ink;
                if (i > 0) face.style.marginLeft = -FaceOverlap;
                Ui.PortraitThumb(face, faces[i]);
                Border(face, FaceBorder, FaceSize / 2f);
                plate.Add(face);
            }
            float last = -1f;
            void Fit()
            {
                var m = anchor.worldTransform;
                float s = new Vector2(m.m00, m.m10).magnitude;
                if (s <= 1e-4f || Mathf.Approximately(s, last)) return;
                last = s;
                scaler.style.scale = new Scale(new Vector3(1f / s, 1f / s, 1f));
            }
            anchor.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            anchor.schedule.Execute(Fit).Every(200);
            map.Add(anchor);
            return anchor;
        }

        private static void Border(VisualElement e, float width, float radius)
        {
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = width;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = Palette.Ink;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = radius;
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

        /// <summary>GG-T1726: the party marker's shadow and stem, a short ink-outlined gold wedge from the plate down to
        /// <paramref name="tip"/>.</summary>
        private static void PaintStem(Painter2D p, Vector2 tip, float s)
        {
            float h = Local(StemHeight + PlateBorder, s), half = Local(5f, s);
            p.fillColor = new Color(0f, 0f, 0f, 0.35f);
            p.BeginPath();
            p.Arc(tip, Local(4f, s), Angle.Degrees(0f), Angle.Degrees(360f));
            p.Fill();
            p.BeginPath();
            p.MoveTo(tip);
            p.LineTo(tip + new Vector2(half, -h));
            p.LineTo(tip + new Vector2(-half, -h));
            p.ClosePath();
            p.fillColor = Palette.Gold;
            p.Fill();
            p.strokeColor = Palette.Ink;
            p.lineWidth = Local(2f, s);
            p.lineJoin = LineJoin.Round;
            p.Stroke();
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
