using System.Collections.Generic;
using Convergence.Core.Content;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// The road going by behind the Camp hub (GG-T2469, BIBLE 25.9.1): a theme's road plates (Content/sky.json Road),
    /// each one image that tiles left to right, drawn at the full screen height at the art's own aspect and repeated
    /// side by side so it covers every screen from 9:23 to 3:4. While the party is on the road each plate slides left at
    /// its own speed (far plates slower than near ones), wrapping by one tile so the join never shows. Camped, or with
    /// Reduce Motion on, the plates hold still.
    ///
    /// Now and then, never on a beat, the moving plates take a small quick jolt upward and settle back with one small
    /// overshoot, like a wheel running over a rock (Road.Bump; near plates more than far ones). <see cref="Bumped"/>
    /// is raised as each jolt starts so sound can follow it. Nothing jolts while the plates hold still.
    ///
    /// A theme with no road entry, or whose art is missing and is not marked Placeholder, is not drawn here at all:
    /// <see cref="Show"/> returns false and the caller keeps the <see cref="LivingBackdrop"/>.
    /// </summary>
    public sealed class ScrollingBackdrop
    {
        private sealed class Plate
        {
            public Texture2D Tex;
            public float Speed, Aspect;
            public readonly List<VisualElement> Copies = new List<VisualElement>();
            public float Step;
        }

        /// <summary>Raised as a jolt starts (the wheel meets the rock), only while the road is moving on screen.</summary>
        public static event System.Action Bumped;

        private readonly VisualElement bg;
        private readonly RoadBumpDef bump;
        private float pad, nextBump = -1f, bumpAt = -1f;
        private readonly List<Plate> plates = new List<Plate>();
        private readonly bool still;
        private Color tint = Palette.White;
        private float w, h;

        /// <summary>Paints <paramref name="bg"/> (a full-screen element) with <paramref name="theme"/>'s road plates and
        /// returns true, or returns false having touched nothing when the theme has none to show. Set the element's
        /// tint after this as for <see cref="LivingBackdrop.Show"/>; the plates pick it up.</summary>
        public static bool Show(VisualElement bg, string theme, bool onRoad)
        {
            var app = GameApp.I;
            var road = app != null && app.Content != null && app.Content.Sky != null ? app.Content.Sky.Road : null;
            var def = road != null ? road.For(theme) : null;
            if (def == null || def.Plates == null || def.Plates.Count == 0) return false;
            var found = new List<Plate>();
            foreach (var p in def.Plates)
            {
                var tex = p != null && !string.IsNullOrEmpty(p.Image) ? Resources.Load<Texture2D>(p.Image) : null;
                if (tex != null) found.Add(new Plate { Tex = tex, Speed = p.Speed });
            }
            if (found.Count == 0)
            {
                // No art yet: the stand-in shows only while travelling, so the camped hub keeps its painted backdrop.
                if (!def.Placeholder || !onRoad) return false;
                for (int i = 0; i < def.Plates.Count; i++)
                    found.Add(new Plate { Tex = Placeholder(road, i, def.Plates.Count), Speed = def.Plates[i].Speed });
            }
            bool reduce = app.Settings != null && app.Settings.ReduceMotion;
            new ScrollingBackdrop(bg, found, !onRoad || reduce, road.Bump);
            return true;
        }

        private ScrollingBackdrop(VisualElement bg, List<Plate> found, bool still, RoadBumpDef bump)
        {
            this.bg = bg; this.still = still; this.bump = !still && bump != null && bump.Height > 0f ? bump : null;
            plates.AddRange(found);
            foreach (var p in plates) p.Aspect = (float)p.Tex.width / p.Tex.height;
            bg.AddToClassList(LivingBackdrop.RootClass);
            bg.style.backgroundImage = StyleKeyword.None;
            bg.style.overflow = Overflow.Hidden;
            bg.RegisterCallback<GeometryChangedEvent>(_ => Layout());
            if (!still) bg.schedule.Execute(Tick).Every(33);
        }

        /// <summary>Each plate is as tall as the screen and as wide as its aspect makes it; enough copies stand side by
        /// side to cover the width plus one, so sliding by up to a tile never uncovers the right edge.</summary>
        private void Layout()
        {
            w = bg.resolvedStyle.width; h = bg.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0f || h <= 0f) return;
            // Taller than the screen by the jolt both ways, so a jolt never shows the plate's top or bottom edge.
            pad = bump != null ? Mathf.Ceil(bump.Height * h) : 0f;
            float tall = h + 2f * pad;
            int at = 0;
            foreach (var p in plates)
            {
                // Whole pixels, and each copy one pixel wider than the step, so no hairline opens between copies.
                p.Step = Mathf.Max(1f, Mathf.Round(tall * p.Aspect));
                int need = Mathf.CeilToInt(w / p.Step) + 1;
                while (p.Copies.Count < need)
                {
                    var e = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
                    e.style.position = Position.Absolute;
                    e.style.backgroundImage = new StyleBackground(p.Tex);
                    e.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                    e.style.unityBackgroundImageTintColor = tint;
                    // Under anything added to the backdrop since (the hub's cosmetic backdrop), in plate order.
                    bg.Insert(at + p.Copies.Count, e);
                    p.Copies.Add(e);
                }
                for (int i = 0; i < p.Copies.Count; i++)
                {
                    var e = p.Copies[i];
                    e.style.display = i < need ? DisplayStyle.Flex : DisplayStyle.None;
                    e.style.left = 0f; e.style.top = -pad;
                    e.style.width = p.Step + 1f; e.style.height = tall;
                }
                at += p.Copies.Count;
            }
            Tick();
        }

        private void Tick()
        {
            if (w <= 0f) return;
            if (!still && bg.panel != null) IdleFrameRate.Stir();
            var t2 = bg.resolvedStyle.unityBackgroundImageTintColor;
            if (t2 != tint)
            {
                tint = t2;
                foreach (var p in plates) foreach (var e in p.Copies) e.style.unityBackgroundImageTintColor = tint;
            }
            // The app's own clock, not this screen's, so the road carries on where it was when the hub is rebuilt.
            float t = still ? 0f : Time.realtimeSinceStartup;
            float jolt = Jolt(t) * pad;
            for (int n = 0; n < plates.Count; n++)
            {
                var p = plates[n];
                float off = Mathf.Repeat(t * p.Speed * h, p.Step);
                // The nearest plate takes the whole jolt, the farthest FarShare of it.
                float y = -jolt * (plates.Count <= 1 || bump == null ? 1f : Mathf.Lerp(bump.FarShare, 1f, n / (plates.Count - 1f)));
                for (int i = 0; i < p.Copies.Count; i++)
                    p.Copies[i].style.translate = new Translate(i * p.Step - off, y);
            }
        }

        /// <summary>How far up the road is jolted at time <paramref name="t"/>, 1 = the full height: 0 between jolts; in a
        /// jolt it eases up over RiseSeconds, then over SettleSeconds falls back through level, dips by Overshoot and
        /// comes to rest. Starts the next jolt when its moment comes, a random wait away each time.</summary>
        private float Jolt(float t)
        {
            if (bump == null || bg.panel == null) return 0f;
            if (nextBump < 0f) nextBump = t + Random.Range(bump.MinSeconds, bump.MaxSeconds);
            if (t >= nextBump)
            {
                bumpAt = t;
                nextBump = t + bump.RiseSeconds + bump.SettleSeconds + Random.Range(bump.MinSeconds, bump.MaxSeconds);
                Bumped?.Invoke();
            }
            if (bumpAt < 0f) return 0f;
            float since = t - bumpAt;
            if (since < bump.RiseSeconds) return Mathf.SmoothStep(0f, 1f, since / bump.RiseSeconds);
            float u = (since - bump.RiseSeconds) / bump.SettleSeconds;
            if (u >= 1f) { bumpAt = -1f; return 0f; }
            if (u < 0.5f) return (1f - u) * Mathf.Cos(Mathf.PI * u);
            float v = 2f * u - 1f;
            return -bump.Overshoot * Mathf.Sin(Mathf.PI * v) * (1f - v);
        }

        // ---- The stand-in plates, painted in code until a theme's road art exists ----

        private const int PlaceW = 512, PlaceH = 256;
        /// <summary>Divides <see cref="PlaceW"/>, so the posts and the stripes meet themselves at the tile's edge.</summary>
        private const int PostEvery = 64, StripeEvery = 32;
        private static readonly Dictionary<int, Texture2D> placeholders = new Dictionary<int, Texture2D>();

        /// <summary>Plate <paramref name="i"/> of <paramref name="n"/> of the stand-in: the first carries the sky, every
        /// plate a line of rolling hills (lower and darker the nearer it is), the last a row of posts so the motion
        /// reads. A striped band along the top of the sky marks it as a stand-in. Every wave runs a whole number of
        /// times across the tile, so its left and right edges match.</summary>
        private static Texture2D Placeholder(RoadDef road, int i, int n)
        {
            int key = n * 8 + i;
            if (placeholders.TryGetValue(key, out var tex) && tex != null) return tex;
            var cols = road.PlaceholderColors;
            Color skyTop = Pick(cols, 0), skyLow = Pick(cols, 1), mark = Pick(cols, 5);
            int depth = n <= 1 ? 2 : i * 2 / (n - 1); // 0 far, 1 mid, 2 near
            Color hill = Pick(cols, 2 + depth);
            bool first = i == 0, last = i == n - 1;
            float ridge = Mathf.Lerp(0.55f, 0.25f, depth / 2f) * PlaceH, swell = 0.07f * PlaceH;
            int k1 = 2 + depth, k2 = 5 + 2 * depth;
            var px = new Color32[PlaceW * PlaceH];
            Color32 clear = new Color(hill.r, hill.g, hill.b, 0f);
            for (int x = 0; x < PlaceW; x++)
            {
                float u = 2f * Mathf.PI * x / PlaceW;
                float top = ridge + swell * (0.6f * Mathf.Sin(k1 * u + i) + 0.4f * Mathf.Sin(k2 * u + 2f * i));
                bool post = last && x % PostEvery < 4;
                float postTop = top + 0.12f * PlaceH;
                for (int y = 0; y < PlaceH; y++) // row 0 is the bottom of the image
                {
                    Color32 c;
                    if (y <= top) c = hill;
                    else if (post && y <= postTop) c = y > postTop - 6f ? mark : hill;
                    else if (!first) c = clear;
                    else if (y >= PlaceH - 12) c = (x + y) / (StripeEvery / 2) % 2 == 0 ? mark : hill;
                    else c = Color.Lerp(skyLow, skyTop, (float)y / PlaceH);
                    px[y * PlaceW + x] = c;
                }
            }
            tex = WindowThemes.NewTexture(PlaceW, PlaceH, "road-placeholder-" + i);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            placeholders[key] = tex;
            return tex;
        }

        private static Color Pick(List<string> colors, int i) =>
            colors != null && i < colors.Count && ColorUtility.TryParseHtmlString(colors[i], out var c) ? c : Palette.White;
    }
}
