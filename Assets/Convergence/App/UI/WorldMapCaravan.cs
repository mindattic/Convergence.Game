using System;
using Convergence.Core.Content;
using Convergence.Core.World;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2491 (BIBLE 28.15.1): the caravan on the region map, a wagon train of a lead wagon and two behind it, facing the
    /// next waypoint, drawn in code with the Shapes standard (BIBLE 11.6) at one on-screen size whatever the art's scale, above
    /// the sky's grade and taking no taps; with small marks at the route's ends, a ring at A and a filled stone at B.
    /// The party's portraits on their stem (<see cref="WorldMapMarks"/>) stay the heroes' own mark, so when the heroes break
    /// away (28.15.3) the two part. Q8 is open: BIBLE 28.3 says "no caravan sprite"; this is a drawn mark, flagged.
    /// </summary>
    public static class WorldMapCaravan
    {
        public const string LayerName = "worldmap-caravan";
        /// <summary>Screen points: a wagon's body width, the gap between wagons, a wheel's radius.</summary>
        public const float WagonWidth = 18f, WagonGap = 4f, WheelRadius = 2.8f, EndRadius = 7f;
        public static readonly Color Wood = new Color(0.47f, 0.31f, 0.16f, 1f);
        public static readonly Color Canvas = new Color(0.95f, 0.89f, 0.72f, 1f);
        public static readonly Color Wheel = new Color(0.18f, 0.12f, 0.07f, 1f);

        private sealed class Train
        {
            public WorldPoint At;
            /// <summary>+1 facing east (right), -1 facing west.</summary>
            public float Facing = 1f;
        }

        /// <summary>Adds the wagon train (when the caravan is in <paramref name="region"/> and on its route) and the A and B
        /// marks (whenever the region has a route).</summary>
        public static void Add(VisualElement map, RegionDef region, SaveData save)
        {
            if (map == null || region == null || region.Route == null || region.Route.Count < 2) return;
            var a = region.TryNode(region.Start);
            var b = region.TryNode(region.End);
            var w = save?.World;
            var p = WorldSaveAdapter.Progress(w, region);
            Train train = null;
            if (p != null)
            {
                var here = region.TryNode(CaravanRoute.Current(region, p));
                if (here != null)
                {
                    train = new Train { At = new WorldPoint { X = here.X, Y = here.Y } };
                    var next = region.TryNode(CaravanRoute.Next(region, p));
                    if (next != null) train.Facing = next.X >= here.X ? 1f : -1f;
                }
            }
            var layer = new WorldMapMarks.Layer(LayerName, region, (painter, k, s) =>
            {
                if (a != null) PaintEnd(painter, new Vector2(a.X * k, a.Y * k), s, false);
                if (b != null) PaintEnd(painter, new Vector2(b.X * k, b.Y * k), s, true);
                if (train?.At != null) PaintTrain(painter, new Vector2(train.At.X * k, train.At.Y * k), train.Facing, s);
            }) { userData = train ?? new Train() };
            map.Add(layer);
            layer.schedule.Execute(() =>
            {
                // Over the grade and the place pins, under the party's portraits.
                layer.BringToFront();
                map.Q("worldmap-here")?.BringToFront();
                map.Q("worldmap-party")?.BringToFront();
            });
        }

        /// <summary>Stands the wagon train at <paramref name="at"/> (art pixels), facing <paramref name="toward"/>.</summary>
        public static void Move(VisualElement map, WorldPoint at, WorldPoint toward)
        {
            if (map?.Q(LayerName) is not VisualElement layer || layer.userData is not Train train || at == null) return;
            train.At = at;
            if (toward != null && Math.Abs(toward.X - at.X) > 0.5f) train.Facing = toward.X >= at.X ? 1f : -1f;
            layer.MarkDirtyRepaint();
        }

        /// <summary>A filled body with an ink outline; <paramref name="u"/> is one screen point in local units.</summary>
        private static ShapeStyle Style(Color fill, float u) => ShapeStyle.Small.Tint(fill).Outlined(ShapeStyle.Ink, 1.4f * u);

        /// <summary>Three wagons, the lead on <paramref name="at"/> and the others trailing behind it.</summary>
        private static void PaintTrain(Painter2D p, Vector2 at, float facing, float s)
        {
            float u = WorldMapMarks.Local(1f, s);
            float step = (WagonWidth + WagonGap) * u;
            // Trailing wagons first, so the lead wagon draws over them; each a touch smaller than the one ahead.
            for (int i = 2; i >= 0; i--)
            {
                float scale = 1f - 0.12f * i;
                PaintWagon(p, at - new Vector2(facing * step * i, -2f * u * i), u * scale);
            }
        }

        /// <summary>One wagon whose wheels stand on <paramref name="ground"/>: a wooden bed, an arched canvas cover, two wheels.</summary>
        private static void PaintWagon(Painter2D p, Vector2 ground, float u)
        {
            float w = WagonWidth * u;
            var bed = new Rect(ground.x - w / 2f, ground.y - 9f * u, w, 5f * u);
            var cover = new Rect(ground.x - w / 2f + 1.5f * u, ground.y - 19f * u, w - 3f * u, 11f * u);
            Shapes.RoundedRect(p, cover, 5f * u, Style(Canvas, u), filled: true);
            Shapes.RoundedRect(p, bed, 1.5f * u, Style(Wood, u), filled: true);
            Shapes.Dot(p, new Vector2(ground.x - w * 0.28f, ground.y - 3f * u), WheelRadius * u, Style(Wheel, u));
            Shapes.Dot(p, new Vector2(ground.x + w * 0.28f, ground.y - 3f * u), WheelRadius * u, Style(Wheel, u));
        }

        /// <summary>A route end: A is an open gold ring, B a filled gold stone in a ring.</summary>
        private static void PaintEnd(Painter2D p, Vector2 at, float s, bool end)
        {
            float u = WorldMapMarks.Local(1f, s);
            var ring = ShapeStyle.Small.Tint(Palette.Gold).Thick(2.5f * u).Outlined(ShapeStyle.Ink, 1.2f * u);
            Shapes.Ring(p, at, EndRadius * u, ring);
            if (end) Shapes.Dot(p, at, EndRadius * 0.55f * u, Style(Palette.Gold, u));
        }
    }
}
