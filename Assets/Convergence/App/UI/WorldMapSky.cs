using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1729 (BIBLE §28): the world map's sky. Three things drawn over the region's relief art:
    /// <list type="bullet">
    /// <item><b>Clouds</b> in art space (GG-T2475): separate clouds, each a soft puff with its shadow on the land and
    /// clear map between them, tuned by <see cref="MapCloudsDef"/>. How many show follows
    /// <see cref="WorldWeather.CloudCoverage"/>; they drift by <see cref="WorldWeather.CloudOffset"/> plus a slow real-time
    /// roll (still under Reduce Motion), placed from the world seed and the region. They sit under the edge haze, so
    /// they fade out with the land.</item>
    /// <item><b>The day/night grade</b> in art space over the haze: the period's <see cref="ColorGrade"/> as a shade
    /// (brightness) and a tint veil (the period's tint at its strength), so night is the jRPG purple, never black. UI Toolkit
    /// has no per-element colour matrix, so hue, saturation and contrast are not applied; <see cref="Graded"/> gives the same
    /// shade-and-tint result for flat colours (the ground beyond the art), so the art and the ground meet without a seam.</item>
    /// <item><b>Weather</b> in screen space over the viewport: rain or storm streaks, snowflakes (mist and fog are more clouds, GG-T2476), an
    /// overcast gloom, all graded for the hour.</item>
    /// </list>
    /// Markers and the route line go above <see cref="ArtTop"/>, so neither the clouds nor the weather ever hide them,
    /// and no sky layer takes a tap.
    /// </summary>
    public sealed class WorldMapSky
    {
        /// <summary>How many cloud shapes there are; each cloud wears one.</summary>
        public const int PuffShapes = 4;
        /// <summary>A cloud's height as a share of its width.</summary>
        public const float PuffAspect = 0.625f;
        /// <summary>How many times the average cloud crosses the map in one turn of <see cref="WorldWeather.CloudOffset"/>.</summary>
        public const int CloudLaps = 4;

        private const int CloudTexSize = 128;
        private static Texture2D cloudNoise, rainTex, snowTex;
        private static readonly Texture2D[] puffs = new Texture2D[PuffShapes];
        private static float[] noiseField;

        private sealed class Cloud
        {
            public VisualElement Element;
            public float Start, Y, Width;
            public int Laps;
        }

        private readonly VisualElement clouds, shade, tint, weather, veil, fall, drift;
        private readonly bool reduceMotion;
        private readonly MapCloudsDef cloudDef;
        private readonly List<Cloud> cloudList = new List<Cloud>();
        private Rect cloudArt;
        private int cloudSeed;
        private string cloudRegion;
        private WorldWeather sky;
        private ColorGrade grade = ColorGrade.Neutral;
        private float roll, fallX, fallY, driftX, lastTime = -1f;
        private int cloudCover = -1;

        /// <summary>The layer markers and the route line belong above: the last art-space element the sky adds.</summary>
        public VisualElement ArtTop => tint;

        /// <summary>The colour grade being shown.</summary>
        public ColorGrade Grade => grade;

        /// <summary>The weather being shown.</summary>
        public WeatherKind Weather => sky?.Kind ?? WeatherKind.Clear;

        /// <param name="stage">The element framing the viewport; the weather overlay fills it.</param>
        /// <param name="cloudDef">The cloud tuning from Content/sky.json (<see cref="SkyDef.MapClouds"/>).</param>
        public WorldMapSky(VisualElement stage, bool reduceMotion, MapCloudsDef cloudDef = null)
        {
            this.reduceMotion = reduceMotion;
            this.cloudDef = cloudDef ?? new MapCloudsDef();
            clouds = Layer("worldmap-clouds");
            shade = Layer("worldmap-shade");
            tint = Layer("worldmap-tint");

            weather = Layer("worldmap-weather");
            weather.style.left = 0; weather.style.top = 0;
            weather.style.width = Length.Percent(100); weather.style.height = Length.Percent(100);
            veil = Layer("worldmap-weather-veil", weather, fill: true);
            drift = Layer("worldmap-weather-drift", weather, fill: true);
            fall = Layer("worldmap-weather-fall", weather, fill: true);
            stage.Add(weather);

            clouds.style.overflow = Overflow.Hidden;
            shade.style.backgroundColor = Color.black;
            drift.style.backgroundImage = CloudNoise;
            drift.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
            fall.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);

            if (!reduceMotion) stage.schedule.Execute(Tick).Every(33);
        }

        /// <summary>Adds the cloud layer to <paramref name="art"/> over <paramref name="artRect"/> (call before the haze).</summary>
        public void AddClouds(VisualElement art, Rect artRect)
        {
            cloudArt = artRect;
            cloudRegion = null;
            Attach(art, clouds, artRect);
        }

        /// <summary>Adds the grade layers to <paramref name="art"/> over <paramref name="artRect"/> (call after the haze).</summary>
        public void AddGrade(VisualElement art, Rect artRect)
        {
            Attach(art, shade, artRect);
            Attach(art, tint, artRect);
        }

        /// <summary>Shows the sky at a world minute in a region: the clock's grade and the region's weather then.</summary>
        public void Show(WorldClock clock, int seed, string regionId)
        {
            if (sky == null || sky.RegionId != (regionId ?? "")) sky = new WorldWeather(seed, regionId);
            sky.Update(clock.Minutes);
            grade = clock.CurrentGrade;

            float b = Mathf.Clamp01(grade.Brightness);
            shade.style.opacity = 1f - b;
            tint.style.backgroundColor = new Color(grade.TintR, grade.TintG, grade.TintB);
            tint.style.opacity = Mathf.Clamp01(grade.TintStrength);

            int cover = Mathf.RoundToInt(sky.CloudCoverage * 20f);
            if (cover != cloudCover)
            {
                cloudCover = cover;
                RefreshCloudAlpha(cover / 20f);
            }
            if (cloudRegion != sky.RegionId || cloudSeed != seed) BuildClouds(seed, sky.RegionId);
            // GG-T2476: mist brings most of the clouds out and a fog bank all of them, whatever the cover reads.
            float showing = CloudsShowing(cloudDef, Mathf.Max(sky.CloudCoverage, sky.Kind == WeatherKind.FogBank ? 1f : sky.Kind == WeatherKind.Mist ? 0.8f : 0f));
            for (int i = 0; i < cloudList.Count; i++)
            {
                float a = Mathf.Clamp01(showing - i);
                cloudList[i].Element.style.opacity = a;
                cloudList[i].Element.style.display = a > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            }
            ShowWeather(sky.Kind);
            Place();
        }

        /// <summary>How many clouds show under a sky <paramref name="coverage"/> covered (0 clear .. 1 full); the
        /// fraction is the next cloud fading in.</summary>
        public static float CloudsShowing(MapCloudsDef def, float coverage) =>
            Mathf.Lerp(Mathf.Min(def.MinCount, def.Count), def.Count, Mathf.Clamp01(coverage));

        /// <summary>Lays out the region's clouds from the world seed: each on its own row band so they stay apart,
        /// spread along the map, with its own size, shape and pace. The first ones are the ones a clear sky keeps.</summary>
        private void BuildClouds(int seed, string regionId)
        {
            cloudSeed = seed;
            cloudRegion = regionId;
            clouds.Clear();
            cloudList.Clear();
            int n = Mathf.Clamp(cloudDef.Count, 0, MapCloudsDef.MaxCount);
            if (n == 0 || cloudArt.width <= 0f || cloudArt.height <= 0f) return;

            int h = seed;
            foreach (char ch in regionId ?? "") h = unchecked(h * 31 + ch);
            var rng = new System.Random(unchecked(h * 486187739 + 2475));
            var rows = new int[n];
            for (int i = 0; i < n; i++) rows[i] = i;
            for (int i = n - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (rows[i], rows[j]) = (rows[j], rows[i]);
            }

            float side = Mathf.Min(cloudArt.width, cloudArt.height);
            float shadow = side * cloudDef.ShadowOffset;
            Color body = Palette.Scene.MapMist, under = Palette.Scene.MapCloudShadow;
            body.a = Mathf.Clamp01(cloudDef.Opacity);
            under.a = Mathf.Clamp01(cloudDef.ShadowOpacity);
            float start = (float)rng.NextDouble();
            for (int i = 0; i < n; i++)
            {
                float w = side * Mathf.Lerp(cloudDef.MinSize, cloudDef.MaxSize, (float)rng.NextDouble());
                float ht = w * PuffAspect;
                var tex = Puff(rng.Next(PuffShapes));
                var c = new Cloud
                {
                    Element = Layer("worldmap-cloud", clouds),
                    Width = w,
                    Start = Mathf.Repeat(start + i * 0.618034f, 1f),
                    Y = (rows[i] + (float)rng.NextDouble()) / n * Mathf.Max(0f, cloudArt.height - ht),
                    Laps = CloudLaps - 1 + rng.Next(3),
                };
                c.Element.usageHints = UsageHints.DynamicTransform;
                c.Element.style.left = 0;
                c.Element.style.top = Length.Percent(c.Y / cloudArt.height * 100f);
                c.Element.style.width = Length.Percent(w / cloudArt.width * 100f);
                c.Element.style.height = Length.Percent(ht / cloudArt.height * 100f);

                var s = Layer("worldmap-cloud-shadow", c.Element, fill: true);
                s.style.backgroundImage = tex;
                s.style.unityBackgroundImageTintColor = under;
                s.style.translate = new Translate(Length.Percent(shadow / w * 100f), Length.Percent(shadow / ht * 100f));
                var b = Layer("worldmap-cloud-body", c.Element, fill: true);
                b.style.backgroundImage = tex;
                b.style.unityBackgroundImageTintColor = body;
                cloudList.Add(c);
            }
        }

        /// <summary>A flat colour as the grade layers leave it: scaled by the brightness, then the tint mixed in.</summary>
        public static Color Graded(Color c, ColorGrade g)
        {
            float b = Mathf.Clamp01(g.Brightness), s = Mathf.Clamp01(g.TintStrength);
            var shaded = new Color(c.r * b, c.g * b, c.b * b, c.a);
            var t = new Color(g.TintR, g.TintG, g.TintB, c.a);
            return Color.Lerp(shaded, t, s);
        }

        // --- weather -------------------------------------------------------------------------------------------------

        private void ShowWeather(WeatherKind kind)
        {
            Color gloom = Palette.Scene.MapGloom, mist = Palette.Scene.MapMist;
            float veilAlpha = 0f, driftAlpha = 0f;
            Color veilColor = gloom;
            Texture2D fallTex = null;
            Color fallColor = Color.clear;
            float fallTile = 96f;
            switch (kind)
            {
                case WeatherKind.Overcast: veilAlpha = 0.10f; break;
                case WeatherKind.Rain: veilAlpha = 0.14f; fallTex = RainTex; fallColor = Palette.Scene.MapRain; break;
                case WeatherKind.Storm:
                    veilAlpha = 0.24f; fallTex = RainTex; fallColor = Palette.Scene.MapRain; fallTile = 72f; break;
                case WeatherKind.Snow:
                    veilColor = mist; veilAlpha = 0.10f; fallTex = SnowTex; fallColor = Palette.Scene.MapSnow; fallTile = 160f; break;
                // GG-T2476: mist and fog are more of the separate clouds (Sync raises the count), never a sheet over the map.
                case WeatherKind.Mist: case WeatherKind.FogBank: break;
            }
            veil.style.backgroundColor = Graded(veilColor, grade);
            veil.style.opacity = veilAlpha;
            veil.style.display = veilAlpha > 0f ? DisplayStyle.Flex : DisplayStyle.None;

            var driftColor = Graded(mist, grade);
            driftColor.a = driftAlpha;
            drift.style.unityBackgroundImageTintColor = driftColor;
            drift.style.backgroundSize = new BackgroundSize(new Length(420f), new Length(420f));
            drift.style.display = driftAlpha > 0f ? DisplayStyle.Flex : DisplayStyle.None;

            fall.style.display = fallTex != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (fallTex == null) return;
            fall.style.backgroundImage = fallTex;
            var fc = Graded(fallColor, grade);
            fc.a = fallColor.a;
            fall.style.unityBackgroundImageTintColor = fc;
            fall.style.backgroundSize = new BackgroundSize(new Length(fallTile), new Length(fallTile));
            fall.userData = fallTile;
        }

        // --- motion --------------------------------------------------------------------------------------------------

        private void Tick()
        {
            float now = Time.realtimeSinceStartup;
            float dt = lastTime < 0f ? 0f : Mathf.Min(now - lastTime, 0.25f);
            lastTime = now;
            if (cloudDef.DriftSeconds > 0f) roll += dt / cloudDef.DriftSeconds;
            switch (Weather)
            {
                case WeatherKind.Rain: fallX -= 140f * dt; fallY += 520f * dt; break;
                case WeatherKind.Storm: fallX -= 260f * dt; fallY += 760f * dt; break;
                case WeatherKind.Snow: fallX = 10f * Mathf.Sin(now * 0.7f); fallY += 34f * dt; break;
                case WeatherKind.Mist: case WeatherKind.FogBank: driftX += 9f * dt; break;
            }
            Place();
        }

        private void Place()
        {
            float offset = sky?.CloudOffset ?? 0f;
            foreach (var c in cloudList)
            {
                float travel = cloudArt.width + c.Width * 1.5f;
                float lap = Mathf.Repeat(c.Start + offset * c.Laps + roll * c.Laps / CloudLaps, 1f);
                c.Element.style.translate = new Translate(Length.Percent((lap * travel - c.Width * 1.25f) / c.Width * 100f), 0);
            }

            float ft = fall.userData is float f ? f : 96f;
            fall.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, new Length(Mathf.Repeat(fallX, ft)));
            fall.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, new Length(Mathf.Repeat(fallY, ft)));
            drift.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, new Length(Mathf.Repeat(driftX, 420f)));
        }

        // --- layers --------------------------------------------------------------------------------------------------

        private static VisualElement Layer(string name, VisualElement parent = null, bool fill = false)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            if (fill)
            {
                e.style.left = 0; e.style.top = 0;
                e.style.width = Length.Percent(100); e.style.height = Length.Percent(100);
            }
            parent?.Add(e);
            return e;
        }

        /// <summary>Puts a layer on the art at an art-pixel rect; the screen's sizing pass rescales any child carrying a Rect.</summary>
        private static void Attach(VisualElement art, VisualElement layer, Rect artRect)
        {
            layer.userData = artRect;
            layer.style.left = artRect.x; layer.style.top = artRect.y;
            layer.style.width = artRect.width; layer.style.height = artRect.height;
            art.Add(layer);
        }

        // --- textures ------------------------------------------------------------------------------------------------

        /// <summary>Cloud density 0..1 at a texel of the tileable noise field (three wrapping octaves of value noise).</summary>
        public static float CloudDensity(int x, int y)
        {
            var f = NoiseField;
            return f[(((y % CloudTexSize) + CloudTexSize) % CloudTexSize) * CloudTexSize + ((x % CloudTexSize) + CloudTexSize) % CloudTexSize];
        }

        /// <summary>A cloud's opacity (0..1) where the noise reads <paramref name="density"/> under a sky
        /// <paramref name="coverage"/> covered (0 clear .. 1 full): soft-edged, more of the field over the threshold as
        /// coverage rises.</summary>
        public static float CloudAlpha(float density, float coverage)
        {
            float threshold = Mathf.Lerp(0.78f, 0.22f, Mathf.Clamp01(coverage));
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(threshold - 0.14f, threshold + 0.14f, density));
        }

        private void RefreshCloudAlpha(float coverage)
        {
            var tex = CloudNoise;
            var px = new Color32[CloudTexSize * CloudTexSize];
            for (int i = 0; i < px.Length; i++)
                px[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(CloudAlpha(NoiseField[i], coverage) * 255f));
            tex.SetPixels32(px);
            tex.Apply();
        }

        private static float[] NoiseField
        {
            get
            {
                if (noiseField != null) return noiseField;
                var f = new float[CloudTexSize * CloudTexSize];
                var rng = new System.Random(1729);
                float total = 0f, amp = 1f;
                for (int cells = 4; cells <= 16; cells *= 2, amp *= 0.5f)
                {
                    var lattice = new float[cells * cells];
                    for (int i = 0; i < lattice.Length; i++) lattice[i] = (float)rng.NextDouble();
                    float step = CloudTexSize / (float)cells;
                    for (int y = 0; y < CloudTexSize; y++)
                    for (int x = 0; x < CloudTexSize; x++)
                    {
                        float gx = x / step, gy = y / step;
                        int x0 = (int)gx, y0 = (int)gy;
                        float tx = Smooth(gx - x0), ty = Smooth(gy - y0);
                        float a = lattice[(y0 % cells) * cells + x0 % cells], b = lattice[(y0 % cells) * cells + (x0 + 1) % cells];
                        float c = lattice[((y0 + 1) % cells) * cells + x0 % cells], d = lattice[((y0 + 1) % cells) * cells + (x0 + 1) % cells];
                        f[y * CloudTexSize + x] += amp * Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
                    }
                    total += amp;
                }
                for (int i = 0; i < f.Length; i++) f[i] /= total;
                return noiseField = f;
            }
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>A cloud shape's opacity (0..1) at a point of its sprite, <paramref name="u"/> across and
        /// <paramref name="v"/> down, both in widths (so v runs 0..<see cref="PuffAspect"/>): a few overlapping soft
        /// lobes along a flat base, their edges broken by the noise field; clear at the sprite's edges.</summary>
        public static float PuffAlpha(int shape, float u, float v)
        {
            var rng = new System.Random(2475 + shape * 101);
            int lobes = 5 + rng.Next(3);
            float field = 0f;
            for (int i = 0; i < lobes; i++)
            {
                float cx = 0.26f + 0.48f * (i + (float)rng.NextDouble()) / lobes;
                float r = 0.12f + 0.09f * (float)rng.NextDouble();
                float cy = 0.38f - r * 0.5f + 0.05f * (float)rng.NextDouble();
                float dx = u - cx, dy = (v - cy) * 1.25f;
                float d = 1f - (dx * dx + dy * dy) / (r * r);
                if (d > 0f) field += d * d;
            }
            float n = CloudDensity((int)(u * CloudTexSize) + shape * 37, (int)(v * CloudTexSize) + shape * 53);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.6f, field * (0.6f + 0.8f * n)));
        }

        private static Texture2D Puff(int shape)
        {
            shape = ((shape % PuffShapes) + PuffShapes) % PuffShapes;
            if (puffs[shape] != null) return puffs[shape];
            const int w = 128;
            int h = Mathf.RoundToInt(w * PuffAspect);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "worldmap-cloud-" + shape, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[(h - 1 - y) * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(PuffAlpha(shape, (x + 0.5f) / w, (y + 0.5f) / w) * 255f));
            t.SetPixels32(px);
            t.Apply();
            return puffs[shape] = t;
        }

        private static Texture2D CloudNoise => cloudNoise != null ? cloudNoise : cloudNoise = NewTex("worldmap-clouds", CloudTexSize, true);

        /// <summary>Thin diagonal streaks on a clear 64-pixel tile, wrapping at the edges so the tile repeats seamlessly.</summary>
        private static Texture2D RainTex
        {
            get
            {
                if (rainTex != null) return rainTex;
                const int n = 64;
                var t = NewTex("worldmap-rain", n, false);
                var px = new Color32[n * n];
                var rng = new System.Random(29);
                for (int s = 0; s < 9; s++)
                {
                    int x0 = rng.Next(n), y0 = rng.Next(n), len = 7 + rng.Next(6);
                    for (int i = 0; i < len; i++)
                    {
                        int x = ((x0 - i / 3) % n + n) % n, y = (y0 + i) % n;
                        byte a = (byte)(255 * (1f - i / (float)len));
                        px[y * n + x] = new Color32(255, 255, 255, a);
                    }
                }
                t.SetPixels32(px);
                t.Apply();
                return rainTex = t;
            }
        }

        /// <summary>Soft round flakes on a clear 128-pixel tile, wrapping at the edges.</summary>
        private static Texture2D SnowTex
        {
            get
            {
                if (snowTex != null) return snowTex;
                const int n = 128;
                var t = NewTex("worldmap-snow", n, true);
                var px = new Color32[n * n];
                var rng = new System.Random(1213);
                for (int s = 0; s < 16; s++)
                {
                    int cx = rng.Next(n), cy = rng.Next(n);
                    float r = 1.2f + (float)rng.NextDouble() * 1.6f;
                    for (int dy = -3; dy <= 3; dy++)
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / r);
                        if (a <= 0f) continue;
                        int i = ((cy + dy + n) % n) * n + (cx + dx + n) % n;
                        px[i] = new Color32(255, 255, 255, (byte)Mathf.Max(px[i].a, a * 255f));
                    }
                }
                t.SetPixels32(px);
                t.Apply();
                return snowTex = t;
            }
        }

        private static Texture2D NewTex(string name, int n, bool smooth) =>
            new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontSave,
                filterMode = smooth ? FilterMode.Bilinear : FilterMode.Point,
            };
    }
}
