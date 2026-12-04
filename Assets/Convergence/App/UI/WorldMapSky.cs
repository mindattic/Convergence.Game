using System;
using Convergence.Core.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1729 (BIBLE §28): the world map's sky. Three things drawn over the region's relief art:
    /// <list type="bullet">
    /// <item><b>Cloud shadows</b> in art space: a tileable soft-noise layer whose cover follows
    /// <see cref="WorldWeather.CloudCoverage"/>, drifting by <see cref="WorldWeather.CloudOffset"/> plus a slow real-time roll
    /// (still under Reduce Motion). They sit under the edge haze, so they fade out with the land.</item>
    /// <item><b>The day/night grade</b> in art space over the haze: the period's <see cref="ColorGrade"/> as a shade
    /// (brightness) and a tint veil (the period's tint at its strength), so night is the jRPG purple, never black. UI Toolkit
    /// has no per-element colour matrix, so hue, saturation and contrast are not applied; <see cref="Graded"/> gives the same
    /// shade-and-tint result for flat colours (the ground beyond the art), so the art and the ground meet without a seam.</item>
    /// <item><b>Weather</b> in screen space over the viewport: rain or storm streaks, snowflakes, a mist or fog veil, an
    /// overcast gloom, all graded for the hour.</item>
    /// </list>
    /// Markers and the route line go above <see cref="ArtTop"/>, so neither the clouds nor the weather ever hide them.
    /// </summary>
    public sealed class WorldMapSky
    {
        /// <summary>One cloud-noise tile spans this many art pixels.</summary>
        public const float CloudTileArt = 640f;
        /// <summary>How far the clouds roll on their own per real second, in art pixels (the world clock adds the rest).</summary>
        public const float CloudRollPerSecond = 7f;

        private const int CloudTexSize = 128;
        private static Texture2D cloudNoise, rainTex, snowTex;
        private static float[] noiseField;

        private readonly VisualElement clouds, shade, tint, weather, veil, fall, drift;
        private readonly bool reduceMotion;
        private WorldWeather sky;
        private ColorGrade grade = ColorGrade.Neutral;
        private float k = 1f, roll, fallX, fallY, driftX, lastTime = -1f;
        private int cloudCover = -1;

        /// <summary>The layer markers and the route line belong above: the last art-space element the sky adds.</summary>
        public VisualElement ArtTop => tint;

        /// <summary>The colour grade being shown.</summary>
        public ColorGrade Grade => grade;

        /// <summary>The weather being shown.</summary>
        public WeatherKind Weather => sky?.Kind ?? WeatherKind.Clear;

        /// <param name="stage">The element framing the viewport; the weather overlay fills it.</param>
        public WorldMapSky(VisualElement stage, bool reduceMotion)
        {
            this.reduceMotion = reduceMotion;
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

            clouds.style.backgroundImage = CloudNoise;
            clouds.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
            clouds.style.unityBackgroundImageTintColor = Palette.Scene.MapCloudShadow;
            shade.style.backgroundColor = Color.black;
            drift.style.backgroundImage = CloudNoise;
            drift.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
            fall.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);

            if (!reduceMotion) stage.schedule.Execute(Tick).Every(33);
        }

        /// <summary>Adds the cloud-shadow layer to <paramref name="art"/> over <paramref name="artRect"/> (call before the haze).</summary>
        public void AddClouds(VisualElement art, Rect artRect) => Attach(art, clouds, artRect);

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
            ShowWeather(sky.Kind);
            Place();
        }

        /// <summary>A flat colour as the grade layers leave it: scaled by the brightness, then the tint mixed in.</summary>
        public static Color Graded(Color c, ColorGrade g)
        {
            float b = Mathf.Clamp01(g.Brightness), s = Mathf.Clamp01(g.TintStrength);
            var shaded = new Color(c.r * b, c.g * b, c.b * b, c.a);
            var t = new Color(g.TintR, g.TintG, g.TintB, c.a);
            return Color.Lerp(shaded, t, s);
        }

        /// <summary>UI points per art pixel, from the screen's native-resolution sizing.</summary>
        public void SetScale(float pointsPerArtPixel)
        {
            k = pointsPerArtPixel > 0f ? pointsPerArtPixel : 1f;
            float tile = CloudTileArt * k;
            clouds.style.backgroundSize = new BackgroundSize(new Length(tile), new Length(tile));
            Place();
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
                case WeatherKind.Mist: veilColor = mist; veilAlpha = 0.16f; driftAlpha = 0.35f; break;
                case WeatherKind.FogBank: veilColor = mist; veilAlpha = 0.28f; driftAlpha = 0.5f; break;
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
            roll += dt * CloudRollPerSecond;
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
            float tile = CloudTileArt * k;
            float worldShift = (sky?.CloudOffset ?? 0f) * CloudTileArt * 4f;
            float x = Mathf.Repeat((worldShift + roll) * k, tile), y = Mathf.Repeat((worldShift + roll) * 0.35f * k, tile);
            clouds.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, new Length(x));
            clouds.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, new Length(y));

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
