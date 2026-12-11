using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2971 (owner, GG-T2969: the road slides over the map with its clouds): the region's world-map relief drawn behind
    /// the sideways road strip, with the world map's separate drifting clouds and the hour's grade over it
    /// (<see cref="WorldMapSky"/>), so the road reads as a path across the land. The art is scaled to cover the strip
    /// (whichever of its width or height needs more) and centred, and rides inside the strip's content, so it slides with
    /// the road as the player swipes. A region with no relief art (world.json Art without tiles) draws nothing here and the
    /// screen keeps its road plates. No layer takes a tap.
    /// </summary>
    public static class RoadRelief
    {
        /// <summary>Lays <paramref name="regionId"/>'s relief, clouds and grade under the stops of <paramref name="strip"/>
        /// (weather in screen space over <paramref name="stage"/>). False, touching nothing, when the region has no art.</summary>
        public static bool Add(VisualElement strip, VisualElement stage, ContentDb c, SaveData s, string regionId)
        {
            var region = c?.Region(regionId);
            if (region == null || string.IsNullOrEmpty(region.Art) || region.Width <= 0 || region.Height <= 0) return false;
            if (Resources.Load<TextAsset>(region.Art + "/tiles") == null) return false;

            var art = new VisualElement { name = "travel-relief", pickingMode = PickingMode.Ignore };
            art.style.position = Position.Absolute;
            art.style.overflow = Overflow.Hidden;
            strip.Insert(0, art);
            WorldMapScreen.BuildTiles(art, region);
            if (art.childCount == 0) { art.RemoveFromHierarchy(); return false; }

            var whole = new Rect(0, 0, region.Width, region.Height);
            var sky = new WorldMapSky(stage, GameApp.I?.Settings?.ReduceMotion ?? true, c.Sky?.MapClouds);
            sky.AddClouds(art, whole);
            sky.AddGrade(art, whole);
            sky.Show(CampRestService.Clock(s), 0, region.Id);
            foreach (var e in art.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;

            void Fit()
            {
                float w = strip.layout.width, h = strip.layout.height;
                if (float.IsNaN(w) || float.IsNaN(h) || w <= 0f || h <= 0f) return;
                float k = Mathf.Max(w / region.Width, h / region.Height);
                art.style.width = region.Width * k;
                art.style.height = region.Height * k;
                art.style.left = (w - region.Width * k) / 2f;
                art.style.top = (h - region.Height * k) / 2f;
                foreach (var child in art.Children())
                    if (child.userData is Rect r)
                    {
                        child.style.left = r.x * k; child.style.top = r.y * k;
                        child.style.width = r.width * k; child.style.height = r.height * k;
                    }
            }
            strip.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            return true;
        }
    }
}
