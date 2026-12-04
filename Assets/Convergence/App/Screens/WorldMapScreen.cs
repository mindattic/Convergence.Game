using System;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1724 (BIBLE §28): the overworld region map. The region's painted relief art, cut by tools/world_map.py into
    /// scroll tiles (Resources/&lt;RegionDef.Art&gt;/tiles.json + one PNG per tile), laid out at native resolution (one art
    /// pixel on one device pixel, never upscaled) inside a zoom-off <see cref="PanZoomView"/>, so it scrolls and flings
    /// like the Skill Hex. The edges never show as a border: a haze falloff fades the land into the haze colour that also
    /// fills the screen behind the art, so the region never visibly ends at the scroll limits. GG-T1729: <see cref="WorldMapSky"/>
    /// adds drifting cloud shadows, the hour's day/night grade and the region's weather. Nodes, roadsigns, markers
    /// and the route line come later (GG-T1725 on).
    /// </summary>
    public sealed class WorldMapScreen : GameScreen
    {
        public override string Id => "worldmap";

        /// <summary>How deep the haze reaches in from each edge, as a fraction of the art's shorter side.</summary>
        public const float HazeDepth = 0.16f;

        private static readonly PanZoomState State = new PanZoomState();
        private static Texture2D hazeRamp;

        private readonly string regionId;
        private VisualElement map;
        private RegionDef region;
        private WorldMapSky sky;

        /// <summary><paramref name="regionId"/> null shows the caravan's region (<c>SaveData.World.RegionId</c>), else
        /// the first region in world.json.</summary>
        public WorldMapScreen(string regionId = null) { this.regionId = regionId; }

        protected override void Build(VisualElement root)
        {
            var c = App.Content;
            region = c?.Region(regionId ?? App.Save?.World?.RegionId) ?? (c?.World?.Regions.Count > 0 ? c.World.Regions[0] : null);

            var col = Ui.El("fill col", root);
            col.style.backgroundColor = Palette.Scene.MapHaze;
            Ui.Header(region != null ? Title(region.Id) : "Map", () => App.Router.Back(), col, out _);
            if (region == null) { Ui.Para("No map yet.", Ui.PageBody(col)); return; }

            // GG-T1729: the stage frames the viewport so the weather overlay sits over it in screen space.
            var stage = new VisualElement { name = "worldmap-stage" };
            stage.style.flexGrow = 1;
            col.Add(stage);
            var view = new PanZoomView(State, zoomOff: true) { name = "worldmap-view" };
            view.style.flexGrow = 1;
            stage.Add(view);
            map = new VisualElement { name = "worldmap-art", pickingMode = PickingMode.Position };
            view.Add(map);
            sky = new WorldMapSky(stage, App.Settings.ReduceMotion);
            var whole = new Rect(0, 0, region.Width, region.Height);
            BuildTiles(map, region);
            sky.AddClouds(map, whole);
            BuildHaze(map, region);
            sky.AddGrade(map, whole);
            var w = App.Save?.World;
            sky.Show(w != null ? WorldSaveAdapter.Clock(w) : new Convergence.Core.World.WorldClock(), w?.WildSeed ?? 0, region.Id);
            // The ground beyond the art wears the hour's grade too, so the graded art meets it without a seam.
            var ground = WorldMapSky.Graded(Palette.Scene.MapHaze, sky.Grade);
            col.style.backgroundColor = ground;
            view.style.backgroundColor = ground;
            // Native resolution: the art's pixels map 1:1 onto the device's, whatever the panel's scaling.
            map.RegisterCallback<AttachToPanelEvent>(_ => Size());
            view.RegisterCallback<GeometryChangedEvent>(_ => Size());
        }

        /// <summary>UI points per art pixel: one art pixel on one device pixel.</summary>
        public static float PointsPerArtPixel(float scaledPixelsPerPoint) => scaledPixelsPerPoint > 0f ? 1f / scaledPixelsPerPoint : 1f;

        private void Size()
        {
            if (map == null || region == null) return;
            float k = PointsPerArtPixel(map.scaledPixelsPerPoint);
            sky?.SetScale(k);
            float w = region.Width * k, h = region.Height * k;
            if (Mathf.Approximately(map.resolvedStyle.width, w) && Mathf.Approximately(map.resolvedStyle.height, h)) return;
            map.style.width = w;
            map.style.height = h;
            foreach (var child in map.Children())
                if (child.userData is Rect r)
                {
                    child.style.left = r.x * k; child.style.top = r.y * k;
                    child.style.width = r.width * k; child.style.height = r.height * k;
                }
        }

        [Serializable] private sealed class TileSet { public int Width, Height; public TileDef[] Tiles; }
        [Serializable] private sealed class TileDef { public int X, Y, W, H; public string File; }

        private static void BuildTiles(VisualElement map, RegionDef r)
        {
            var json = Resources.Load<TextAsset>(r.Art + "/tiles");
            var set = json != null ? JsonUtility.FromJson<TileSet>(json.text) : null;
            if (set?.Tiles == null) return;
            foreach (var t in set.Tiles)
            {
                if (t == null || string.IsNullOrEmpty(t.File)) continue;
                var tex = Resources.Load<Texture2D>(r.Art + "/" + System.IO.Path.GetFileNameWithoutExtension(t.File));
                if (tex == null) continue;
                var tile = Place(map, "worldmap-tile", new Rect(t.X, t.Y, t.W, t.H));
                tile.style.backgroundImage = tex;
            }
        }

        /// <summary>Four edge strips, each the haze colour fading from solid at the art's edge to clear inward.</summary>
        private static void BuildHaze(VisualElement map, RegionDef r)
        {
            float d = Mathf.Max(32f, Mathf.Min(r.Width, r.Height) * HazeDepth);
            var ramp = HazeRamp;
            Strip(new Rect(0, 0, r.Width, d), 180f);              // top: solid at the top edge
            Strip(new Rect(0, r.Height - d, r.Width, d), 0f);     // bottom
            Strip(new Rect(0, 0, d, r.Height), 90f);              // left
            Strip(new Rect(r.Width - d, 0, d, r.Height), -90f);   // right

            void Strip(Rect rect, float angle)
            {
                // The ramp runs solid (bottom row) to clear (top row); rotate a square holder so its solid side faces out.
                var s = Place(map, "worldmap-haze", rect);
                s.pickingMode = PickingMode.Ignore;
                var img = new VisualElement { pickingMode = PickingMode.Ignore };
                img.style.position = Position.Absolute;
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                img.style.left = 0; img.style.top = 0;
                img.style.backgroundImage = ramp;
                img.style.unityBackgroundImageTintColor = Palette.Scene.MapHaze;
                if (Mathf.Abs(angle) == 90f)
                {
                    // Sideways: laid out unrotated with swapped extents, then turned about its centre (+90 puts the
                    // ramp's solid bottom on the left, -90 on the right).
                    s.RegisterCallback<GeometryChangedEvent>(_ =>
                    {
                        float w = s.resolvedStyle.width, h = s.resolvedStyle.height;
                        img.style.width = h; img.style.height = w;
                        img.style.left = (w - h) / 2f; img.style.top = (h - w) / 2f;
                    });
                }
                img.style.rotate = new Rotate(angle);
                s.Add(img);
            }
        }

        private static VisualElement Place(VisualElement parent, string name, Rect artRect)
        {
            var e = new VisualElement { name = name, userData = artRect };
            e.style.position = Position.Absolute;
            e.style.left = artRect.x; e.style.top = artRect.y;
            e.style.width = artRect.width; e.style.height = artRect.height;
            parent.Add(e);
            return e;
        }

        /// <summary>A white vertical ramp: alpha 1 at the bottom row easing (smoothstep) to 0 at the top.</summary>
        private static Texture2D HazeRamp
        {
            get
            {
                if (hazeRamp != null) return hazeRamp;
                const int n = 64;
                var t = new Texture2D(1, n, TextureFormat.RGBA32, false) { name = "worldmap-haze", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                for (int y = 0; y < n; y++) t.SetPixel(0, y, new Color(1f, 1f, 1f, HazeAlpha(y / (float)(n - 1))));
                t.Apply();
                return hazeRamp = t;
            }
        }

        /// <summary>Haze opacity at <paramref name="inward"/> (0 at the art's edge, 1 at the haze's inner limit): solid at
        /// the edge, gone by the inner limit, eased so no band shows.</summary>
        public static float HazeAlpha(float inward)
        {
            float u = 1f - Mathf.Clamp01(inward);
            return u * u * (3f - 2f * u);
        }

        private static string Title(string id) => string.IsNullOrEmpty(id) ? "Map" : char.ToUpperInvariant(id[0]) + id.Substring(1);
    }
}
