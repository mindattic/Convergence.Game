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
    /// GG-T2477: the moving road never rides dead level. The ground under the wheels is a road profile (fractal noise
    /// with a 1/f fall-off), which the wagon body follows on a damped spring: a constant small bumping, and a slight
    /// lean about the screen's centre as the two wheel tracks differ (Road.Ride).
    ///
    /// Now and then, never on a beat, the moving plates take a small quick jolt upward and settle back with one small
    /// overshoot, like a wheel running over a rock (Road.Bump; near plates more than far ones). <see cref="Bumped"/>
    /// is raised as each jolt starts so sound can follow it. Nothing jolts while the plates hold still.
    ///
    /// A theme with no road entry, or whose art is missing and is not marked Placeholder, is not drawn here at all:
    /// <see cref="Show"/> returns false and the caller keeps the <see cref="LivingBackdrop"/>.
    ///
    /// GG-T2612: a second, scroll-driven mode (<see cref="ShowScrolled"/>, the region list): the plates do not move with
    /// time but with a ScrollView's vertical offset (<see cref="Follow"/>), each plate by <see cref="ScrollPace"/> times its
    /// Speed of every pixel scrolled, so far plates go by slower than near ones and the same wrap hides the join. No ride,
    /// slope or jolts: the land moves only as the player scrolls. With Reduce Motion on the plates hold still. The plate set
    /// can be changed in place (<see cref="Swap"/>), so a list that crosses into another region can change its land.
    ///
    /// GG-T2724: the Somnolith (<see cref="LivingBackdrop.Somnolith"/>) hangs over the first plate, the one that carries the
    /// sky, and behind the nearer ones, sized and placed per region from sky.json, so any road art keeps it. It does not
    /// slide with the plates: it is far beyond them.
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

        /// <summary>Raised as a jolt large enough to hear starts (the wheel meets the rock; Bump.SoundShare), only while the road is moving on screen.</summary>
        public static event System.Action Bumped;

        /// <summary>GG-T2612: in the scroll-driven mode, how many pixels a plate of Speed 1 slides per pixel scrolled
        /// (the Tithe Moors' near plate, Speed 0.1, slides half the distance the list does; its far plate, 0.04, a fifth),
        /// so the land drifts behind the rows instead of racing them.</summary>
        public const float ScrollPace = 5f;

        private readonly VisualElement bg, rig;
        private VisualElement som;
        private SkyRegionDef region;
        private readonly RoadBumpDef bump;
        private readonly RoadRideDef ride;
        private readonly bool scrolled;
        private float scrollY;
        private float pad, padX, nextBump = -1f, bumpAt = -1f;
        // GG-T2477: the wagon body on its springs: heave (share of the full jolt pad) and roll (degrees), each with its speed.
        private float heave, heaveV, roll, rollV, joltSide = 1f, joltSize = 1f, lastTick = -1f;
        private readonly List<Plate> plates = new List<Plate>();
        /// <summary>Camped (not on the road): the plates never move.</summary>
        private readonly bool parked;
        /// <summary>GG-T3199: read every tick, so turning Reduce Motion on stills a road already on screen.</summary>
        private bool still => parked || ReduceMotion;
        private Color tint = Palette.White;
        private float w, h;

        /// <summary>Paints <paramref name="bg"/> (a full-screen element) with <paramref name="theme"/>'s road plates and
        /// returns true, or returns false having touched nothing when the theme has none to show. Set the element's
        /// tint after this as for <see cref="LivingBackdrop.Show"/>; the plates pick it up.</summary>
        public static bool Show(VisualElement bg, string theme, bool onRoad)
        {
            var found = Load(theme, onRoad, out var road);
            if (found == null) return false;
            new ScrollingBackdrop(bg, theme, found, !onRoad, road.Bump, road.Ride, false);
            return true;
        }

        /// <summary>GG-T2612: paints <paramref name="bg"/> with <paramref name="theme"/>'s road plates in the scroll-driven
        /// mode and returns the backdrop (hook it to the list with <see cref="Follow"/>), or null having touched nothing
        /// when the theme has none to show (a Placeholder road shows its stand-in, as on the road).</summary>
        public static ScrollingBackdrop ShowScrolled(VisualElement bg, string theme)
        {
            var found = Load(theme, true, out _);
            return found == null ? null : new ScrollingBackdrop(bg, theme, found, false, null, null, true);
        }

        /// <summary>GG-T2612: the plates follow <paramref name="scroll"/>'s offset from now on: its horizontal one for a
        /// sideways ScrollView (GG-T2970, the road map), else its vertical one.</summary>
        public void Follow(ScrollView scroll)
        {
            if (scroll == null || !scrolled) return;
            bool sideways = scroll.mode == ScrollViewMode.Horizontal;
            scrollY = sideways ? scroll.scrollOffset.x : scroll.scrollOffset.y;
            (sideways ? scroll.horizontalScroller : scroll.verticalScroller).valueChanged += v => { scrollY = v; Tick(); };
            Tick();
        }

        /// <summary>GG-T2612: swaps in <paramref name="theme"/>'s plates in place (a list crossing into another region, GG-T2728),
        /// keeping the mode, the scroll and the tint. False, leaving the current plates, when that theme has none to show.</summary>
        public bool Swap(string theme)
        {
            var found = Load(theme, true, out _);
            if (found == null) return false;
            foreach (var p in plates) foreach (var e in p.Copies) e.RemoveFromHierarchy();
            plates.Clear();
            plates.AddRange(found);
            foreach (var p in plates) p.Aspect = (float)p.Tex.width / p.Tex.height;
            HangSomnolith(theme);
            Layout();
            return true;
        }

        private static bool ReduceMotion => GameApp.I != null && GameApp.I.Settings != null && GameApp.I.Settings.ReduceMotion;

        /// <summary><paramref name="theme"/>'s plates with their art (or, for a Placeholder road shown while
        /// <paramref name="onRoad"/>, the stand-in), or null when it has none to show.</summary>
        private static List<Plate> Load(string theme, bool onRoad, out RoadDef road)
        {
            var app = GameApp.I;
            road = app != null && app.Content != null && app.Content.Sky != null ? app.Content.Sky.Road : null;
            var def = road != null ? road.For(theme) : null;
            if (def == null || def.Plates == null || def.Plates.Count == 0) return null;
            var found = new List<Plate>();
            foreach (var p in def.Plates)
            {
                var tex = p != null && !string.IsNullOrEmpty(p.Image) ? Resources.Load<Texture2D>(p.Image) : null;
                if (tex != null) found.Add(new Plate { Tex = tex, Speed = p.Speed });
            }
            if (found.Count == 0)
            {
                // No art yet: the stand-in shows only while travelling, so the camped hub keeps its painted backdrop.
                if (!def.Placeholder || !onRoad) return null;
                for (int i = 0; i < def.Plates.Count; i++)
                    found.Add(new Plate { Tex = Placeholder(def.PlaceholderColors ?? road.PlaceholderColors, i, def.Plates.Count), Speed = def.Plates[i].Speed });
            }
            return found;
        }

        private ScrollingBackdrop(VisualElement bg, string theme, List<Plate> found, bool parked, RoadBumpDef bump, RoadRideDef ride, bool scrolled)
        {
            this.bg = bg; this.parked = parked; this.scrolled = scrolled; this.bump = !parked && bump != null && bump.Height > 0f ? bump : null;
            this.ride = !parked && ride != null && (ride.Roughness > 0f || ride.SwayDegrees > 0f || ride.SlopeDegrees > 0f) ? ride : null;
            // The plates stand in one rig, larger than the screen by the ride's reach, so the whole road can lean as one.
            rig = new VisualElement { name = "road-rig", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            rig.style.position = Position.Absolute;
            bg.Insert(0, rig);
            plates.AddRange(found);
            foreach (var p in plates) p.Aspect = (float)p.Tex.width / p.Tex.height;
            HangSomnolith(theme);
            bg.AddToClassList(LivingBackdrop.RootClass);
            bg.style.backgroundImage = StyleKeyword.None;
            bg.style.overflow = Overflow.Hidden;
            bg.RegisterCallback<GeometryChangedEvent>(_ => Layout());
            // The scroll-driven mode moves only when its list scrolls (Follow), so it runs no clock.
            if (!parked && !scrolled) bg.schedule.Execute(Tick).Every(33);
        }

        /// <summary>GG-T2724: the Somnolith as <paramref name="theme"/>'s sky holds it, alone at the rig's front until
        /// <see cref="Layout"/> puts the plates around it.</summary>
        private void HangSomnolith(string theme)
        {
            som?.RemoveFromHierarchy();
            var sky = GameApp.I.Content.Sky;
            region = sky.RegionFor(theme);
            som = LivingBackdrop.Somnolith(sky, region, sky.DebrisFor(region));
            if (som == null) return;
            som.name = "road-somnolith";
            som.style.unityBackgroundImageTintColor = tint;
            rig.Insert(0, som);
        }

        /// <summary>Each plate is as tall as the screen and as wide as its aspect makes it; enough copies stand side by
        /// side to cover the width plus one, so sliding by up to a tile never uncovers the right edge.</summary>
        private void Layout()
        {
            w = bg.resolvedStyle.width; h = bg.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0f || h <= 0f) return;
            // Taller than the screen by the jolt both ways, so a jolt never shows the plate's top or bottom edge.
            // The body can swing past the road's own reach while it settles, so the travel allows twice it; the lean
            // lifts a corner by the half-diagonal times its sine, and the rig is that much larger all round.
            float reach = (bump != null ? bump.Height : 0f) + (ride != null ? ride.Roughness : 0f);
            float lean = ride != null ? ride.SwayDegrees * (1f + ride.JoltSway) * 1.5f + ride.SlopeDegrees : 0f;
            float turn = Mathf.Ceil(Mathf.Sin(lean * Mathf.Deg2Rad) * 0.5f * Mathf.Sqrt(w * w + h * h));
            travel = Mathf.Ceil(2f * reach * h);
            pad = travel + turn; padX = turn;
            float tall = h + 2f * pad, wide = w + 2f * padX;
            rig.style.left = -padX; rig.style.top = -pad; rig.style.width = wide; rig.style.height = tall;
            int at = 0;
            foreach (var p in plates)
            {
                // Whole pixels, and each copy one pixel wider than the step, so no hairline opens between copies.
                p.Step = Mathf.Max(1f, Mathf.Round(tall * p.Aspect));
                int need = Mathf.CeilToInt(wide / p.Step) + 1;
                while (p.Copies.Count < need)
                {
                    var e = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
                    e.style.position = Position.Absolute;
                    e.style.backgroundImage = new StyleBackground(p.Tex);
                    e.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                    e.style.unityBackgroundImageTintColor = tint;
                    // In plate order inside the rig, which sits under anything added to the backdrop since.
                    rig.Insert(at + p.Copies.Count, e);
                    p.Copies.Add(e);
                }
                for (int i = 0; i < p.Copies.Count; i++)
                {
                    var e = p.Copies[i];
                    e.style.display = i < need ? DisplayStyle.Flex : DisplayStyle.None;
                    e.style.left = 0f; e.style.top = 0f;
                    e.style.width = p.Step + 1f; e.style.height = tall;
                }
                at += p.Copies.Count;
                if (som != null && p == plates[0]) at++; // it stands between the sky's plate and the next
            }
            if (som != null)
            {
                LivingBackdrop.PlaceSomnolith(som, region, region.Size, w, h, GameApp.I.Content.Sky.Road.SkyBottom * h);
                som.style.translate = new Translate(padX, pad);
            }
            Tick();
        }

        private void Tick()
        {
            if (w <= 0f) return;
            bool calm = still;
            if (!calm && !scrolled && bg.panel != null) IdleFrameRate.Stir();
            var t2 = bg.resolvedStyle.unityBackgroundImageTintColor;
            if (t2 != tint)
            {
                tint = t2;
                if (som != null) som.style.unityBackgroundImageTintColor = tint;
                foreach (var p in plates) foreach (var e in p.Copies) e.style.unityBackgroundImageTintColor = tint;
            }
            // The app's own clock, not this screen's, so the road carries on where it was when the hub is rebuilt.
            float t = calm || scrolled ? 0f : Time.realtimeSinceStartup;
            float y0 = calm ? 0f : Ride(t), slope = calm ? 0f : Slope(t);
            rig.style.rotate = new Rotate(calm ? 0f : roll + slope);
            // GG-T2529: the way travelled, in seconds at the level pace. A climb goes by slower and a descent faster
            // (Ride.SlopePace at the steepest), so it is summed tick by tick; app-wide, so the road carries on where it
            // was when the hub is rebuilt.
            if (!calm && !scrolled)
            {
                float pace = ride != null && ride.SlopeDegrees > 0f ? 1f + ride.SlopePace * slope / ride.SlopeDegrees : 1f;
                if (wayClock >= 0f) way += Mathf.Min(t - wayClock, 0.1f) * pace;
                wayClock = t;
            }
            for (int n = 0; n < plates.Count; n++)
            {
                var p = plates[n];
                // GG-T2612: scroll-driven, the way is the list's offset (ScrollPace pixels per pixel at Speed 1), not time.
                float run = calm ? 0f : scrolled ? scrollY * ScrollPace : way * h;
                float off = Mathf.Repeat(run * p.Speed, p.Step);
                // The nearest plate takes the whole jolt, the farthest FarShare of it.
                float y = -y0 * (plates.Count <= 1 || bump == null ? 1f : Mathf.Lerp(bump.FarShare, 1f, n / (plates.Count - 1f)));
                for (int i = 0; i < p.Copies.Count; i++)
                    p.Copies[i].style.translate = new Translate(i * p.Step - off, y);
            }
        }

        private float travel;
        private static float way, wayClock = -1f;

        /// <summary>GG-T2479: the lie of the land at time <paramref name="t"/>, degrees: negative climbing (the road
        /// ahead, to the right, stands higher), positive descending, 0 on the level. A slow road profile of its own,
        /// flat until it passes Ride.SlopeLevel and eased from there to the full SlopeDegrees, so the way goes up a
        /// hill, evens out and goes down one, never a steady seesaw. The sway and the jolts ride on top of it.</summary>
        private float Slope(float t)
        {
            if (ride == null || ride.SlopeDegrees <= 0f) return 0f;
            float p = Mathf.Clamp(Profile(t / ride.SlopeSeconds, 2, 9001) * 1.6f, -1f, 1f);
            return -Mathf.Sign(p) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ride.SlopeLevel, 1f, Mathf.Abs(p))) * ride.SlopeDegrees;
        }

        /// <summary>GG-T2477: the wagon's ride at time <paramref name="t"/>: how far up the road stands, in pixels,
        /// and (in <see cref="roll"/>) how far the wagon leans. The ground under each wheel track is a road profile
        /// (<see cref="Profile"/>), the two tracks different, plus the rock of a jolt under one wheel. The body does not
        /// follow the ground directly: it rides a damped spring toward the tracks' mean height (heave) and toward
        /// their difference (roll), so it lags a little, overshoots and settles, as a sprung cart does.</summary>
        private float Ride(float t)
        {
            float dt = lastTick < 0f ? 0f : Mathf.Min(t - lastTick, 0.1f);
            lastTick = t;
            float jolt = Jolt(t);
            float left = 0f, right = 0f;
            if (ride != null)
            {
                float x = t * ride.BaseHz;
                left = Profile(x, ride.Octaves, 17); right = Profile(x, ride.Octaves, 4099);
            }
            float rough = ride != null ? ride.Roughness * h : 0f, rock = bump != null ? jolt * bump.Height * h : 0f;
            float wantHeave = (left + right) * 0.5f * rough; // the rock itself is felt at once, on top of the sprung ride
            float wantRoll = ride != null ? ride.SwayDegrees * ((left - right) * 0.5f + joltSide * jolt * ride.JoltSway) : 0f;
            if (ride == null) { heave = 0f; roll = 0f; return rock; }
            // Semi-implicit Euler in steps of at most 1/120 s, stable for any spring the content allows.
            float om = 2f * Mathf.PI * ride.SpringHz, k = om * om, c = 2f * ride.Damping * om;
            for (float rest = dt; rest > 0f; rest -= 1f / 120f)
            {
                float s = Mathf.Min(rest, 1f / 120f);
                heaveV += (k * (wantHeave - heave) - c * heaveV) * s; heave += heaveV * s;
                rollV += (k * (wantRoll - roll) - c * rollV) * s; roll += rollV * s;
            }
            return Mathf.Clamp(heave + rock, -travel, travel);
        }

        /// <summary>The road's height at <paramref name="x"/>, -1..1: fractal value noise, each octave twice as fast and
        /// half as high as the last. That 1/f amplitude fall-off (power falling with the square of the frequency) is the
        /// shape road-roughness standards measure on a worn track: long slow swells with ever smaller, faster ripples on
        /// them. Smooth (quintic between lattice points), repeatable for a <paramref name="seed"/>, never periodic.</summary>
        public static float Profile(float x, int octaves, int seed)
        {
            float sum = 0f, norm = 0f, amp = 1f;
            for (int o = 0; o < octaves; o++, x *= 2f, amp *= 0.5f)
            {
                int i = Mathf.FloorToInt(x);
                float f = x - i, u = f * f * f * (f * (f * 6f - 15f) + 10f);
                sum += amp * Mathf.Lerp(Lattice(i, seed + o * 101), Lattice(i + 1, seed + o * 101), u);
                norm += amp;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static float Lattice(int i, int seed)
        {
            unchecked
            {
                uint n = (uint)(i * 374761393 + seed * 668265263);
                n = (n ^ (n >> 13)) * 1274126177u; n ^= n >> 16;
                return (n & 0xFFFFFF) / (float)0x7FFFFF - 1f;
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
                joltSide = Random.value < 0.5f ? -1f : 1f; // which wheel meets the rock
                // GG-T2478: every rock its own size, most of them small, the full jolt rare (Bump.MinShare, Skew).
                joltSize = Mathf.Lerp(bump.MinShare, 1f, Mathf.Pow(Random.value, bump.Skew));
                nextBump = t + bump.RiseSeconds + bump.SettleSeconds + Random.Range(bump.MinSeconds, bump.MaxSeconds);
                if (joltSize >= bump.SoundShare) Bumped?.Invoke();
            }
            if (bumpAt < 0f) return 0f;
            return joltSize * JoltShape(t);
        }

        private float JoltShape(float t)
        {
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
        private static readonly Dictionary<string, Texture2D> placeholders = new Dictionary<string, Texture2D>();

        /// <summary>Plate <paramref name="i"/> of <paramref name="n"/> of the stand-in: the first carries the sky, every
        /// plate a line of rolling hills (lower and darker the nearer it is), the last a row of posts so the motion
        /// reads. A striped band along the top of the sky marks it as a stand-in. Every wave runs a whole number of
        /// times across the tile, so its left and right edges match.</summary>
        private static Texture2D Placeholder(List<string> cols, int i, int n)
        {
            // GG-T2613: each region paints its own tint, so the cache keys on the colours as well as the plate.
            string key = n + "/" + i + "/" + (cols == null ? "" : string.Join(",", cols));
            if (placeholders.TryGetValue(key, out var tex) && tex != null) return tex;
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
            colors != null && i < colors.Count ? Palette.Hex(colors[i], Palette.White) : Palette.White;
    }
}
