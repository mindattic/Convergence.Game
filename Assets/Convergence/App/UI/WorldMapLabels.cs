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
    /// GG-T1725 (BIBLE §28.3): the region map's lettering and its small furniture. Lore names sit on the land like a
    /// painted map's (the region's name in large spaced serif capitals, each open road's name along it), never as a border;
    /// every location carries its name on an italic serif plate under its pin; each roadsign is a little board saying where
    /// its road leads (a sign the Commander can't read yet until its stage is cleared); each waystone wears a glint, faint
    /// and slowly breathing while dormant, a steady mana-blue once woken.
    /// Everything is placed at art-pixel anchors (zero-size children of the art element whose <c>userData</c> is their art
    /// rect, so <see cref="WorldMapScreen"/>'s native-resolution sizing moves them) while the text keeps its own screen size.
    /// None of it takes a tap: the node pins under it stay tappable.
    /// </summary>
    public static class WorldMapLabels
    {
        /// <summary>How far under a node's centre its name plate starts, and above it its roadsign stands, in art pixels.</summary>
        public const float PlateDrop = 14f, SignRise = 16f;
        /// <summary>How far a road's name sits off the road's centre line, in art pixels.</summary>
        public const float RoadOffset = 16f;
        /// <summary>A waystone glint's size and its offset up and right of the node's centre, in art pixels.</summary>
        public const float Glint = 14f, GlintOffset = 11f;
        /// <summary>A dormant glint breathes between these opacities over <see cref="BreathSeconds"/>.</summary>
        public const float DormantMin = 0.25f, DormantMax = 0.8f, BreathSeconds = 2.6f;
        /// <summary>A node this close to the art's left or right side (fraction of the width) has its plate and sign
        /// aligned inward, so the text stays over the land.</summary>
        public const float EdgeBand = 0.12f;

        /// <summary>The land lettering: a dark ink that reads as painted onto the relief.</summary>
        public static readonly Color LandInk = new Color(0.13f, 0.09f, 0.05f, 0.62f);
        public static readonly Color RoadInk = new Color(0.16f, 0.11f, 0.06f, 0.8f);
        public static readonly Color PlateFill = new Color(0.07f, 0.06f, 0.05f, 0.74f);
        public static readonly Color PlateText = new Color(0.98f, 0.94f, 0.84f);
        public static readonly Color SignBoard = new Color(0.36f, 0.24f, 0.13f, 0.95f);
        public static readonly Color SignPost = new Color(0.22f, 0.14f, 0.07f, 0.95f);
        public static readonly Color GlintDormant = new Color(0.86f, 0.92f, 1f);
        public static readonly Color GlintWoken = new Color(0.45f, 0.8f, 1f);

        /// <summary>The lettering on the land (call before the sky's grade, so the hour's light falls on it too).</summary>
        public static void AddLand(VisualElement map, RegionDef region, ContentDb content, SaveData save)
        {
            if (map == null || region == null) return;
            string regionName = RegionName(content, region);
            if (!string.IsNullOrWhiteSpace(regionName))
            {
                var at = region.NameAt;
                var anchor = Anchor(map, "worldmap-region-name", at?.X ?? region.Width / 2f, at?.Y ?? region.Height / 2f);
                var l = Ui.Text(regionName.ToUpperInvariant(), null, anchor);
                Fonts.UseDisplay(l);
                l.style.unityTextOutlineWidth = 0;
                l.style.fontSize = TypeScale.Celebration;
                l.style.letterSpacing = TypeScale.Celebration * 0.35f;
                l.style.color = LandInk;
                Float(l);
                l.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            }

            var progress = Progress(region, save);
            var open = WorldGraph.Unlocked(progress?.Woken, save?.ClearedStages);
            var drawn = new HashSet<string>(progress?.RevealedEdges ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            foreach (var e in region.Edges)
            {
                if (e == null || string.IsNullOrWhiteSpace(e.Name)) continue;
                if (!open(e) && !drawn.Contains(e.A + "-" + e.B) && !drawn.Contains(e.B + "-" + e.A)) continue;
                var pts = Polyline(region, e);
                if (pts == null) continue;
                var (mid, angle) = Midpoint(pts);
                // Off the road on the side its upright text faces away from, so the letters never sit on the road itself.
                float rad = angle * Mathf.Deg2Rad;
                var normal = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad));
                var p = mid + normal * RoadOffset;
                var anchor = Anchor(map, "worldmap-road-name", p.x, p.y);
                var l = Ui.Text(e.Name.Trim(), null, anchor);
                Fonts.UseDisplay(l);
                l.style.unityTextOutlineWidth = 0;
                l.style.fontSize = TypeScale.Caption;
                l.style.unityFontStyleAndWeight = FontStyle.Italic;
                l.style.letterSpacing = TypeScale.Caption * 0.08f;
                l.style.color = RoadInk;
                Float(l);
                l.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
                l.style.rotate = new Rotate(angle);
            }
        }

        /// <summary>The name plates, roadsigns and waystone glints (call after the sky's grade, so they stay legible and a
        /// woken stone glows through the night).</summary>
        public static void AddMarks(VisualElement map, RegionDef region, ContentDb content, SaveData save, bool reduceMotion)
        {
            if (map == null || region == null) return;
            var progress = Progress(region, save);
            var woken = new HashSet<string>(progress?.Woken ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var breathing = new List<VisualElement>();

            foreach (var n in region.Nodes)
            {
                if (n == null || string.IsNullOrEmpty(n.Id)) continue;
                var stage = n.Kind == NodeKind.Stage ? content?.TryStage(n.StageId) : null;
                string name = WorldMapScreen.LocationName(n, stage);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    var anchor = Anchor(map, "worldmap-plate-" + n.Id, n.X, n.Y + PlateDrop);
                    var plate = Ui.Text(name, null, anchor);
                    plate.name = "worldmap-plate";
                    Fonts.UseDisplay(plate);
                    plate.style.unityTextOutlineWidth = 0;
                    plate.style.fontSize = TypeScale.Caption;
                    plate.style.unityFontStyleAndWeight = FontStyle.Italic;
                    plate.style.color = PlateText;
                    plate.style.backgroundColor = PlateFill;
                    Ui.Pad(plate, Space.S8, Space.S2, Space.S8, Space.S2);
                    Round(plate, Space.S4);
                    Float(plate);
                    plate.style.translate = new Translate(Length.Percent(Inward(region, n.X)), 0);
                }

                if (n.Kind == NodeKind.Waystone)
                {
                    bool lit = woken.Contains(n.Id);
                    var g = GlintAt(map, n, lit);
                    if (!lit) breathing.Add(g);
                }
            }

            foreach (var s in region.Roadsigns)
                if (s != null && !string.IsNullOrEmpty(s.Id)) Sign(map, region, content, save, s);

            if (breathing.Count > 0 && !reduceMotion)
                map.schedule.Execute(() =>
                {
                    float a = Breath(Time.realtimeSinceStartup);
                    foreach (var g in breathing) g.style.opacity = a;
                }).Every(50);
        }

        /// <summary>A dormant glint's opacity at time <paramref name="seconds"/>: a slow, eased breath between
        /// <see cref="DormantMin"/> and <see cref="DormantMax"/>.</summary>
        public static float Breath(float seconds)
        {
            float u = 0.5f - 0.5f * Mathf.Cos(seconds * Mathf.PI * 2f / BreathSeconds);
            return Mathf.Lerp(DormantMin, DormantMax, u);
        }

        /// <summary>What a roadsign says: where it leads once it can be read, else that it can't be read yet.</summary>
        public static string SignText(ContentDb content, SaveData save, RoadsignDef s) =>
            Readable(save, s) ? "To " + Lower(RegionName(content, content?.World?.TryRegion(s.Leads)) ?? s.Leads) : "An old sign, unreadable";

        /// <summary>A sign with no RequiresStage is readable from the start; else once that stage is cleared.</summary>
        public static bool Readable(SaveData save, RoadsignDef s) =>
            s.RequiresStage == null || (save?.ClearedStages != null && save.ClearedStages.Contains(s.RequiresStage));

        /// <summary>The region's lore name: its campaign theme's name, else null.</summary>
        public static string RegionName(ContentDb content, RegionDef region)
        {
            if (region == null || content?.Campaign?.Themes == null) return null;
            var t = content.Campaign.Themes.Find(x => x != null && string.Equals(x.Id, region.Id, StringComparison.OrdinalIgnoreCase));
            return string.IsNullOrWhiteSpace(t?.Name) ? null : t.Name.Trim();
        }

        /// <summary>The horizontal shift (percent of its own width) that keeps a plate or sign over the land: centred,
        /// or aligned inward near the art's left or right side.</summary>
        public static float Inward(RegionDef region, float x)
        {
            if (region.Width <= 0) return -50f;
            float f = x / region.Width;
            return f < EdgeBand ? -15f : f > 1f - EdgeBand ? -85f : -50f;
        }

        /// <summary>The point halfway along the polyline by length, and the angle (degrees, kept between -90 and 90 so the
        /// text stays upright) of the segment it falls on.</summary>
        public static (Vector2 point, float angle) Midpoint(IReadOnlyList<Vector2> pts)
        {
            float total = 0f;
            for (int i = 1; i < pts.Count; i++) total += Vector2.Distance(pts[i - 1], pts[i]);
            float left = total / 2f;
            for (int i = 1; i < pts.Count; i++)
            {
                float seg = Vector2.Distance(pts[i - 1], pts[i]);
                if (seg <= 0f) continue;
                if (left <= seg || i == pts.Count - 1)
                {
                    var d = pts[i] - pts[i - 1];
                    float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                    if (angle > 90f) angle -= 180f;
                    else if (angle < -90f) angle += 180f;
                    // Read along a gentle stretch rather than a single kink: average the direction over the neighbours.
                    return (Vector2.Lerp(pts[i - 1], pts[i], Mathf.Clamp01(left / seg)), Smooth(pts, i, angle));
                }
                left -= seg;
            }
            return (pts.Count > 0 ? pts[0] : Vector2.zero, 0f);
        }

        private static float Smooth(IReadOnlyList<Vector2> pts, int i, float fallback)
        {
            int a = Mathf.Max(0, i - 3), b = Mathf.Min(pts.Count - 1, i + 2);
            var d = pts[b] - pts[a];
            if (d.sqrMagnitude < 1e-4f) return fallback;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            if (angle > 90f) angle -= 180f;
            else if (angle < -90f) angle += 180f;
            return angle;
        }

        private static List<Vector2> Polyline(RegionDef region, EdgeDef e)
        {
            var pts = new List<Vector2>();
            if (e.Points != null && e.Points.Count >= 2)
            {
                foreach (var p in e.Points) if (p != null) pts.Add(new Vector2(p.X, p.Y));
            }
            else
            {
                var a = region.TryNode(e.A);
                var b = region.TryNode(e.B);
                if (a == null || b == null) return null;
                pts.Add(new Vector2(a.X, a.Y));
                pts.Add(new Vector2(b.X, b.Y));
            }
            return pts.Count >= 2 ? pts : null;
        }

        private static VisualElement GlintAt(VisualElement map, NodeDef n, bool lit)
        {
            float size = lit ? Glint * 1.4f : Glint;
            var cx = n.X + GlintOffset;
            var cy = n.Y - GlintOffset;
            var holder = new VisualElement { name = lit ? "worldmap-glint-woken" : "worldmap-glint", pickingMode = PickingMode.Ignore, userData = new Rect(cx - size, cy - size, size * 2f, size * 2f) };
            holder.style.position = Position.Absolute;
            holder.style.left = cx - size; holder.style.top = cy - size;
            holder.style.width = size * 2f; holder.style.height = size * 2f;
            holder.style.alignItems = Align.Center;
            holder.style.justifyContent = Justify.Center;
            var color = lit ? GlintWoken : GlintDormant;
            // A soft round halo, then the waystone set icon (map-waystone, GG-T2052) at its heart, as the legend shows it.
            var halo = new VisualElement { pickingMode = PickingMode.Ignore };
            halo.style.position = Position.Absolute;
            halo.style.width = Length.Percent(100); halo.style.height = Length.Percent(100);
            halo.style.backgroundColor = color.WithA(lit ? 0.32f : 0.18f);
            Round(halo, Length.Percent(50));
            holder.Add(halo);
            var stone = RowIcon.SetIcon(WorldMapMarkers.Icon(MapMarker.Waystone), null);
            stone.name = "worldmap-glint-icon";
            stone.style.position = Position.Absolute;
            stone.style.width = stone.style.height = Length.Percent(80);
            holder.Add(stone);
            holder.style.opacity = lit ? 1f : DormantMax;
            map.Add(holder);
            return holder;
        }

        private static void Sign(VisualElement map, RegionDef region, ContentDb content, SaveData save, RoadsignDef s)
        {
            bool readable = Readable(save, s);
            var anchor = Anchor(map, "worldmap-roadsign-" + s.Id, s.X, s.Y - SignRise);
            var sign = new VisualElement { name = "worldmap-roadsign", pickingMode = PickingMode.Ignore };
            sign.style.position = Position.Absolute;
            sign.style.alignItems = Align.Center;
            sign.style.translate = new Translate(Length.Percent(Inward(region, s.X)), Length.Percent(-100));
            anchor.Add(sign);
            var face = Ui.El("row", sign);
            face.style.alignItems = Align.Center;
            var icon = RowIcon.SetIcon(WorldMapMarkers.Icon(MapMarker.Roadsign), RowIcon.InlineClass);
            icon.name = "worldmap-roadsign-icon";
            Ui.NoTip(icon, "map decoration, unpickable so the map pans; the sign's board names where the road goes"); // GG-T2792
            icon.style.marginRight = Space.S4;
            if (!readable) icon.style.opacity = 0.6f;
            face.Add(icon);
            var board = Ui.Text(SignText(content, save, s), null, face);
            board.name = readable ? "worldmap-roadsign-board" : "worldmap-roadsign-board-unread";
            Fonts.UseDisplay(board);
            board.style.unityTextOutlineWidth = 0;
            board.style.fontSize = TypeScale.Caption;
            board.style.unityFontStyleAndWeight = readable ? FontStyle.Normal : FontStyle.Italic;
            board.style.color = readable ? PlateText : PlateText.WithA(0.6f);
            board.style.backgroundColor = SignBoard;
            board.style.whiteSpace = WhiteSpace.NoWrap;
            Ui.Pad(board, Space.S8, Space.S2, Space.S8, Space.S2);
            Round(board, Space.S2);
            board.style.borderTopWidth = board.style.borderBottomWidth = board.style.borderLeftWidth = board.style.borderRightWidth = Space.S2;
            board.style.borderTopColor = board.style.borderBottomColor = board.style.borderLeftColor = board.style.borderRightColor = SignPost;
            var post = new VisualElement { pickingMode = PickingMode.Ignore };
            post.style.width = Space.S4;
            post.style.height = Space.S16;
            post.style.backgroundColor = SignPost;
            sign.Add(post);
        }

        private static RegionSave Progress(RegionDef region, SaveData save)
        {
            var w = save?.World;
            if (w?.Regions == null) return null;
            return w.Regions.TryGetValue(region.Id, out var r) ? r : null;
        }

        /// <summary>A zero-size anchor at an art-pixel point; <see cref="WorldMapScreen"/> moves it with the art's scale.</summary>
        private static VisualElement Anchor(VisualElement map, string name, float x, float y)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore, userData = new Rect(x, y, 0f, 0f) };
            e.style.position = Position.Absolute;
            e.style.left = x; e.style.top = y;
            e.style.width = 0; e.style.height = 0;
            e.style.overflow = Overflow.Visible;
            map.Add(e);
            return e;
        }

        /// <summary>Lifts a label out of its zero-size anchor's flow: one line, its own width, positioned from the anchor.</summary>
        private static void Float(Label l)
        {
            l.style.position = Position.Absolute;
            l.style.left = 0; l.style.top = 0;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.flexShrink = 0;
        }

        private static void Round(VisualElement e, StyleLength r) =>
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;

        private static string Lower(string name) =>
            name != null && name.StartsWith("The ", StringComparison.Ordinal) ? "the " + name.Substring(4) : name;
    }
}
