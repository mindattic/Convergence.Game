using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// The staged, living backdrop (GG-T576; owner: "the Somnolith needs to be the same in every picture ... a living
    /// backdrop (imagine slowly moving shards of Somnolith being dragged across the sky)"). Back to front: the backdrop's
    /// sky plate (Resources/Skies), the ordinary Moon, the one canonical Somnolith (sized and placed per region from
    /// Content/sky.json, growing as the campaign goes on), its shards drifting across the sky, then the foreground plate
    /// (the backdrop with its sky cut out, under the backdrop's own resource key). A gentle idle sway moves the near layers
    /// more than the far ones. Reduce Motion keeps every layer still.
    ///
    /// GG-T670: behind the Somnolith runs the wake of debris it drags across the sky (<see cref="DebrisDef"/>), and now
    /// and then the Aetherain falls from it, glints of aether dust drifting down over the landscape
    /// (<see cref="AetherainDef"/>). Reduce Motion holds the wake still and hides the Aetherain.
    ///
    /// GG-T3126: in a battle, now and then a shard streaks down in front of the landscape and behind the board
    /// (<see cref="ShardRainDef"/>), the same small generated crystals as the sky's (<see cref="ShardBits"/>, GG-T3845); Reduce Motion hides it too.
    ///
    /// GG-T3858: mist, animals, travellers and weather move through it (<see cref="BackdropLife"/>).
    ///
    /// GG-T681: a stage of separate layers, each with a depth (Content/sky.json Parallax.Depths): the sky plate, the Moon
    /// (a live 3D body, <see cref="MoonRig"/>), the Somnolith and its debris (<see cref="SomnolithRig"/>), the drifting shards
    /// and the foreground plate. Every layer moves by its depth times one shared shift, as if one camera moved.
    ///
    /// The plates cover the screen at the art's own aspect (cropping, never stretching, so 9:23 to 3:4 all fill), with a
    /// small margin so the sway never shows an edge. The bodies are placed in screen terms (see <see cref="SkyDef"/>), so
    /// the Somnolith stays in the visible sky at every aspect. A backdrop that isn't split (an interior, a rejected split)
    /// is drawn flat exactly as before.
    /// </summary>
    public sealed class LivingBackdrop
    {
        /// <summary>Marks a living backdrop's root so <see cref="GameScreen.BleedBackdrops"/> still bleeds it under the
        /// safe-area insets although it holds layer children (GG-T663).</summary>
        public const string RootClass = "living-backdrop";

        /// <summary>GG-T3525: the backdrop image a screen just painted (the tour's pillarbox sides show it).</summary>
        public static event Action<Texture2D> Painted;

        /// <summary>The front door's backdrop (title, save slots, profiles, character select, about, the demo pages): the city
        /// ruins on a new full-screen layer of <paramref name="root"/>, dimmed unless the screen lays its own shade
        /// (<paramref name="dim"/> false).</summary>
        public static VisualElement FrontDoor(VisualElement root, bool dim = true)
        {
            var bg = Ui.El("fill", root);
            Show(bg, "cityruins", 0);
            if (dim) bg.style.unityBackgroundImageTintColor = Palette.BackdropDim;
            return bg;
        }

        /// <summary>Paints <paramref name="bg"/> (a full-screen element) with <paramref name="theme"/>'s
        /// <paramref name="index"/>th backdrop: living when it is split, the flat image otherwise. Set the element's
        /// tint after this as before; the layers pick it up. GG-T2798: a stage's own <paramref name="stageSet"/> is tried first.
        /// GG-T3126: a battle passes its <paramref name="shardRegion"/> (0 or more) and <paramref name="seed"/> for the shard
        /// rain; the default (below 0) has none.</summary>
        public static void Show(VisualElement bg, string theme, int index = 0, string stageSet = null, int shardRegion = -1, int seed = 0)
        {
            var app = GameApp.I;
            var key = Art.BackgroundKey(theme, index, stageSet);
            var tex = Art.Background(theme, index, stageSet);
            if (tex != null) Painted?.Invoke(tex);
            var content = app != null ? app.Content : null;
            var stem = key.Substring(key.LastIndexOf('/') + 1);
            Texture2D skyTex = null;
            if (content != null && content.BackdropLayers.TryGetValue(stem, out var layer) && layer != null && layer.Sky)
                skyTex = Resources.Load<Texture2D>("Skies/" + stem);
            if (skyTex == null || tex == null)
            {
                bg.style.backgroundImage = new StyleBackground(tex);
                if (tex != null && content != null && content.BackdropLayers.TryGetValue(stem, out var room) && room?.Why == "interior")
                    BackdropLife.Indoors(bg, content.Sky?.Indoors);
                return;
            }
            new LivingBackdrop(bg, theme, tex, skyTex, content.BackdropLayers[stem], content.Sky, shardRegion, seed);
        }

        /// <summary>GG-T3856: <paramref name="theme"/>'s first backdrop as a still picture filling <paramref name="e"/> (Stage
        /// select's region strips): its sky, then its cut-out foreground over it. The two plates share one shape, so both
        /// cover the element alike.</summary>
        public static void StillArt(VisualElement e, string theme)
        {
            var key = Art.BackgroundKey(theme);
            var stem = key.Substring(key.LastIndexOf('/') + 1);
            var sky = Resources.Load<Texture2D>("Skies/" + stem);
            var cover = new BackgroundSize(BackgroundSizeType.Cover);
            e.style.backgroundSize = cover;
            e.style.backgroundImage = new StyleBackground(sky != null ? sky : Art.Background(theme));
            if (sky == null) return;
            var front = new VisualElement { pickingMode = PickingMode.Ignore };
            front.style.position = Position.Absolute;
            front.style.left = front.style.right = front.style.top = front.style.bottom = 0;
            front.style.backgroundSize = cover;
            front.style.backgroundImage = new StyleBackground(Art.Background(theme));
            e.Add(front);
        }

        private sealed class Shard
        {
            public VisualElement El;
            public float X0, Y, Size, Speed, Spin, Angle0, Opacity, Aspect;
        }

        /// <summary>One piece of the Somnolith's wake (GG-T670). U0 is where it starts along the wake (0 at the body, 1 at
        /// the far end), Across its offset across the wake (-1..1), Jitter its size wobble; it is sized once at its largest
        /// and scaled down as it drifts away.</summary>
        private sealed class Debris
        {
            public VisualElement El;
            public float U0, Across, Jitter, Spin, Angle0, Opacity, Aspect;
            public bool Speck;
        }

        /// <summary>GG-T734: one fine grit streak pouring off the Somnolith: a thin rounded bar laid along the wake, its
        /// length the trail it leaves. U0 is where it starts along the wake, Across its offset across it, Jitter its
        /// size wobble, Speed its share of the base drift rate.</summary>
        private sealed class Grit
        {
            public VisualElement El;
            public float U0, Across, Jitter, Speed, Opacity, Width, Height;
        }

        /// <summary>GG-T3126: one streak of the shard rain: the shard, its faint trail and brighter glow behind it, and the
        /// puff where a far one lands. Rolled afresh each fall; Depth is 0 far to 1 near.</summary>
        private sealed class Streak
        {
            public VisualElement Shard, Trail, Glow, Puff, Edge; // Edge: GG-T3209, the dark one behind the trail
            public float Start, Seconds, X0, Land, Depth, Size, Aspect, Spin, Angle0, Opacity;
            public bool Lands, Shown;
            public Color Tint, Color;
        }

        /// <summary>One falling glint of the Aetherain (GG-T670).</summary>
        private sealed class Mote
        {
            public VisualElement El;
            public float X0, Phase, Speed, Size, Drift, DriftHz, Twinkle, Seed;
        }

        private readonly VisualElement bg, sky, moon, som, fg;
        private readonly BackdropLife life;
        private readonly List<Shard> shards = new List<Shard>();
        private readonly List<Debris> debris = new List<Debris>();
        private readonly List<Mote> motes = new List<Mote>();
        private readonly List<Grit> grit = new List<Grit>();
        private readonly List<Streak> streaks = new List<Streak>();
        private readonly ShardRainDef shardRain;
        private readonly float rainGap;
        private System.Random rainRnd;
        /// <summary>GG-T734: how close the Somnolith is here (0 far off, 1 at its fullest), from story progress.</summary>
        private readonly float approach;
        /// <summary>Round pieces (specks, motes) are coloured, not textured, so the backdrop tint is applied to them by hand.</summary>
        private readonly List<(VisualElement el, Color c)> tinted = new List<(VisualElement, Color)>();
        private readonly DebrisDef wake;
        private readonly AetherainDef rain;
        private readonly SkyDef def;
        private readonly SkyRegionDef region;
        private readonly BackdropLayerDef layer;
        private readonly StageDepthsDef depth;
        private readonly float aspect, moonAspect, somSize, start;
        private readonly bool liveMoon;
        /// <summary>GG-T3199: Reduce Motion as the stage was last laid out and posed; the setting is read every tick, so
        /// turning it on stills a backdrop already on screen (the title is built before any setting changes).</summary>
        private bool laidStill, posedStill;
        private Color tint = Palette.White;
        private float w, h, skyBottom, refW;
        private float somX, somY, somR, rainTop;
        private Vector2 wakeDir, wakeAcross;

        private LivingBackdrop(VisualElement bg, string theme, Texture2D fgTex, Texture2D skyTex, BackdropLayerDef layer, SkyDef def,
            int shardRegion, int seed)
        {
            this.bg = bg; this.layer = layer; this.def = def;
            laidStill = Still;
            bg.AddToClassList(RootClass);
            region = def.RegionFor(theme);
            // GG-T2949: no save keeps woken waystones any more, so the Somnolith stands at its full size.
            somSize = Core.World.WaystoneDust.SomnolithSize(region.Size, 0);
            aspect = (float)fgTex.width / fgTex.height;
            start = Time.realtimeSinceStartup;
            bg.style.backgroundImage = StyleKeyword.None;
            bg.style.overflow = Overflow.Hidden;

            depth = def.Parallax?.Depths ?? new StageDepthsDef();
            sky = Layer(skyTex);
            // GG-T681: the Moon is a live 3D body (MoonRig, on the Somnolith's render path) when asked for, else its image.
            if (def.Moon?.Model == "procedural")
            {
                moon = Layer(null);
                if (MoonRig.Attach(moon)) liveMoon = true;
                else { bg.Remove(moon); moon = null; }
            }
            if (moon == null)
            {
                var moonTex = Load(def.Moon?.Image);
                moon = moonTex != null ? Layer(moonTex) : null;
                moonAspect = moonTex != null ? (float)moonTex.height / moonTex.width : 1f;
            }
            else moonAspect = 1f;
            var rnd = new System.Random(); // cosmetic: a fresh wake and a fresh roll for the Aetherain every time
            wake = def.DebrisFor(region);
            approach = def.ApproachFor(region);
            BuildDebris(rnd); // behind the body: it sits in front of its own wake
            BuildGrit(rnd);
            som = Somnolith(def, region, wake);
            if (som != null) bg.Add(som);
            if (moon != null) moon.style.opacity = def.Moon.Opacity;
            BuildShards();
            fg = Layer(fgTex);
            if (shardRegion >= 0 && def.ShardRain != null && def.ShardRain.Streaks > 0)
            {
                shardRain = def.ShardRain;
                rainGap = shardRain.GapFor(shardRegion);
                BuildShardRain(seed);
            }
            // The Aetherain falls in front of the landscape (still inside this backdrop, so behind every screen's content).
            rain = def.Aetherain;
            if (rain != null && rnd.NextDouble() < def.AetherainChanceFor(region)) BuildAetherain(rnd);

            if (region.Life != null) life = new BackdropLife(bg, fg, region.Life);

            bg.RegisterCallback<GeometryChangedEvent>(_ => Layout());
            bg.schedule.Execute(Tick).Every(33);
        }

        private static bool Still => GameApp.I != null && GameApp.I.Settings != null && GameApp.I.Settings.ReduceMotion;

        private static Texture2D Load(string key) => string.IsNullOrEmpty(key) ? null : Resources.Load<Texture2D>(key);

        private VisualElement Layer(Texture2D tex)
        {
            var e = Piece(tex);
            bg.Add(e);
            return e;
        }

        /// <summary>GG-T3845: loose shard <paramref name="i"/>, a small crystal from the Somnolith's own generator
        /// (<see cref="ShardBits"/>), or the flat cut-out <paramref name="images"/> hold when the crystal shader is missing;
        /// null when there is neither. <paramref name="aspect"/> is its height over its width.</summary>
        private VisualElement LooseShard(int i, System.Collections.Generic.List<string> images, out float aspect)
        {
            aspect = 1f;
            var e = Piece(null);
            if (!ShardBits.Attach(e, i))
            {
                var tex = images == null || images.Count == 0 ? null : Load(images[i % images.Count]);
                if (tex == null) return null;
                e.style.backgroundImage = new StyleBackground(tex);
                aspect = (float)tex.height / tex.width;
            }
            bg.Add(e);
            return e;
        }

        private static VisualElement Piece(Texture2D tex)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            e.style.position = Position.Absolute;
            e.style.backgroundImage = new StyleBackground(tex);
            e.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            return e;
        }

        /// <summary>GG-T679, GG-T2724: the Somnolith as <paramref name="region"/>'s sky holds it, for any backdrop to lay over its
        /// sky (this one and <see cref="ScrollingBackdrop"/>): the live 3D satellite (<see cref="SomnolithRig"/>) when its model
        /// loads, else the flat art, else null. Not yet in a tree; size it with <see cref="PlaceSomnolith"/>.</summary>
        internal static VisualElement Somnolith(SkyDef def, SkyRegionDef region, DebrisDef wake)
        {
            var e = Piece(null);
            if (!string.IsNullOrEmpty(def.Somnolith?.Model) && SomnolithRig.Attach(e))
            {
                // GG-T734: the closer it has come, the harder it sheds, its fine dust streaming off along the wake.
                SomnolithRig.SetApproach(def.ApproachFor(region), wake?.Angle ?? new DebrisDef().Angle);
            }
            else
            {
                var tex = Load(def.Somnolith?.Image);
                if (tex == null) return null;
                e.style.backgroundImage = new StyleBackground(tex);
                e.userData = tex; // the flat art keeps its own aspect and tilt (PlaceSomnolith)
            }
            e.style.opacity = def.Somnolith.Opacity;
            return e;
        }

        /// <summary>Sizes and places a <see cref="Somnolith"/> of <paramref name="size"/> (a share of the reference width) in the sky
        /// of a <paramref name="w"/> x <paramref name="h"/> screen whose sky ends at <paramref name="skyBottom"/>.</summary>
        internal static void PlaceSomnolith(VisualElement e, SkyRegionDef region, float size, float w, float h, float skyBottom)
        {
            // The live satellite fills FillHeight of its square frame, so the frame is enlarged to keep the body the
            // size the flat art was; it tumbles on its own, so no fixed rotation.
            if (e.userData is Texture2D flat) Place(e, size, (float)flat.height / flat.width, region.X, region.Y, region.Rotation, w, skyBottom, RefWidth(w, h));
            else Place(e, size / SomnolithRig.FillHeight, 1f, region.X, region.Y, 0f, w, skyBottom, RefWidth(w, h));
        }

        private static float RefWidth(float w, float h) => Mathf.Min(w, 0.6f * h);

        private void BuildShards()
        {
            var s = def.Shards;
            if (s == null || s.Count <= 0) return;
            var rnd = new System.Random(); // cosmetic: a fresh drift every time
            for (int i = 0; i < s.Count; i++)
            {
                var el = LooseShard(i, s.Images, out float aspect);
                if (el == null) continue;
                float depth = (float)(rnd.NextDouble() * rnd.NextDouble()); // most shards far and small, a few near
                var sh = new Shard
                {
                    El = el,
                    X0 = (float)rnd.NextDouble(),
                    Y = 0.08f + 0.8f * (float)rnd.NextDouble(),
                    Size = Mathf.Lerp(s.MinSize, s.MaxSize, depth),
                    Speed = (0.35f + 0.65f * depth) / Mathf.Max(1f, s.CrossSeconds),
                    Spin = s.Spin * (float)(rnd.NextDouble() * 2 - 1),
                    Angle0 = (float)(rnd.NextDouble() * 360),
                    Opacity = s.Opacity * (0.55f + 0.45f * depth),
                    Aspect = aspect,
                };
                sh.El.style.opacity = sh.Opacity;
                shards.Add(sh);
            }
        }

        /// <summary>A round coloured piece; <paramref name="dimmed"/> false keeps a glow at full strength under the backdrop's tint.</summary>
        private VisualElement Dot(Color c, bool dimmed = true)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            e.style.position = Position.Absolute;
            var round = Length.Percent(50);
            e.style.borderTopLeftRadius = round; e.style.borderTopRightRadius = round;
            e.style.borderBottomLeftRadius = round; e.style.borderBottomRightRadius = round;
            e.style.backgroundColor = c;
            bg.Add(e);
            if (dimmed) tinted.Add((e, c));
            return e;
        }

        /// <summary>GG-T674: one colour from a palette sampled from the Somnolith art (repeats weight it).</summary>
        private static Color PickColor(System.Collections.Generic.List<string> palette, System.Random rnd, Color fallback) =>
            palette == null || palette.Count == 0 ? fallback : Palette.Hex(palette[rnd.Next(palette.Count)], fallback);

        /// <summary>The Somnolith art's deep blue (GG-T674), for a palette that is missing.</summary>
        private static readonly Color SomnolithBlue = Palette.Scene.SomnolithBlue;

        private void BuildDebris(System.Random rnd)
        {
            var d = wake;
            if (d == null || d.Count <= 0) return;
            var images = def.Shards?.Images;
            int count = Mathf.Min(d.Count, DebrisDef.MaxCount);
            for (int i = 0; i < count; i++)
            {
                float aspect = 1f;
                var el = rnd.NextDouble() < d.SpeckShare ? null : LooseShard(rnd.Next(ShardBits.Count), images, out aspect);
                bool speck = el == null;
                // Two uniform draws averaged lean the offset toward the wake's centre line; the power leans pieces
                // toward the body, so the wake is densest where it leaves the Somnolith.
                float across = (float)(rnd.NextDouble() + rnd.NextDouble() - 1.0);
                var piece = new Debris
                {
                    El = speck ? Dot(PickColor(d.SpeckColors, rnd, SomnolithBlue)) : el,
                    U0 = Mathf.Pow((float)rnd.NextDouble(), 1.6f),
                    Across = across,
                    Jitter = 0.6f + 0.6f * (float)rnd.NextDouble(),
                    Spin = (def.Shards?.Spin ?? 3f) * (float)(rnd.NextDouble() * 2 - 1),
                    Angle0 = (float)(rnd.NextDouble() * 360),
                    Opacity = d.Opacity * (speck ? 0.7f : 1f) * (0.6f + 0.4f * (float)rnd.NextDouble()),
                    Aspect = aspect,
                    Speck = speck,
                };
                piece.El.style.opacity = 0f;
                debris.Add(piece);
            }
        }

        /// <summary>GG-T734: the fine grit streaming off the Somnolith, many more and much smaller than the wake's pieces,
        /// each a streak whose trail grows as the Somnolith closes in.</summary>
        private void BuildGrit(System.Random rnd)
        {
            var d = wake;
            if (d == null || d.Grit <= 0) return;
            int count = Mathf.Min(d.Grit, DebrisDef.MaxGrit);
            for (int i = 0; i < count; i++)
            {
                var g = new Grit
                {
                    El = Dot(PickColor(d.GritColors, rnd, SomnolithRig.ManaBlue)),
                    // Leaned toward the body, like the wake: densest where it pours off.
                    U0 = Mathf.Pow((float)rnd.NextDouble(), 1.3f),
                    Across = (float)(rnd.NextDouble() + rnd.NextDouble() - 1.0),
                    Jitter = 0.6f + 0.8f * (float)rnd.NextDouble(),
                    Speed = 0.7f + 0.6f * (float)rnd.NextDouble(),
                    Opacity = d.Opacity * (0.5f + 0.5f * (float)rnd.NextDouble()),
                };
                g.El.style.opacity = 0f;
                grit.Add(g);
            }
        }

        private void BuildAetherain(System.Random rnd)
        {
            int n = Mathf.Min(rain.Motes, AetherainDef.MaxMotes);
            for (int i = 0; i < n; i++)
            {
                var m = new Mote
                {
                    El = Dot(PickColor(rain.Colors, rnd, SomnolithBlue)),
                    X0 = (float)rnd.NextDouble(),
                    Phase = (float)rnd.NextDouble(),
                    Speed = (0.8f + 0.4f * (float)rnd.NextDouble()) / Mathf.Max(1f, rain.FallSeconds),
                    Size = Mathf.Lerp(rain.MinSize, rain.MaxSize, (float)rnd.NextDouble()),
                    Drift = 0.006f + 0.01f * (float)rnd.NextDouble(),
                    DriftHz = 0.08f + 0.12f * (float)rnd.NextDouble(),
                    Twinkle = 0.6f + 1.4f * (float)rnd.NextDouble(),
                    Seed = (float)(rnd.NextDouble() * 6.283),
                };
                m.El.style.opacity = 0f;
                motes.Add(m);
            }
        }

        private void Layout()
        {
            w = bg.resolvedStyle.width; h = bg.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0f || h <= 0f) return;
            float margin = laidStill ? 0f : MaxShift() * 1.5f;
            posedStill = false;
            float coverW = Mathf.Max(w, h * aspect) * (1f + 2f * margin), coverH = coverW / aspect;
            float left = (w - coverW) / 2f, top = (h - coverH) / 2f;
            foreach (var plate in new[] { sky, fg })
            {
                plate.style.left = left; plate.style.top = top;
                plate.style.width = coverW; plate.style.height = coverH;
            }
            // Where this backdrop's sky ends on screen; bodies sit in the sky above it.
            skyBottom = Mathf.Clamp(top + layer.SkyBottom * coverH, h * 0.15f, h);
            refW = RefWidth(w, h);
            if (moon != null && liveMoon) Place(moon, def.Moon.Size / MoonRig.FillHeight, 1f, def.Moon.X, def.Moon.Y, 0f);
            else if (moon != null) Place(moon, def.Moon.Size, moonAspect, def.Moon.X, def.Moon.Y, def.Moon.Rotation);
            if (som != null) PlaceSomnolith(som, region, somSize, w, h, skyBottom);
            foreach (var sh in shards)
            {
                float sw = sh.Size * refW;
                sh.El.style.width = sw; sh.El.style.height = sw * sh.Aspect;
                sh.El.style.left = Space.S0; sh.El.style.top = sh.Y * skyBottom - sw * sh.Aspect / 2f;
            }
            // The wake leaves the Somnolith's centre along Angle; each piece is sized once at its largest and scaled in Tick.
            somX = region.X * w; somY = region.Y * skyBottom; somR = somSize * refW / 2f;
            if (wake != null)
            {
                float a = wake.Angle * Mathf.Deg2Rad;
                wakeDir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                wakeAcross = new Vector2(-wakeDir.y, wakeDir.x);
                foreach (var p in debris)
                {
                    float pw = (p.Speck ? wake.MinSize * 2.5f : wake.MaxSize) * p.Jitter * refW;
                    p.El.style.width = pw; p.El.style.height = pw * p.Aspect;
                    p.El.style.left = Space.S0; p.El.style.top = Space.S0;
                }
                // GG-T734: each grit streak is laid along the wake at its full trail and scaled in TickGrit.
                float trail = wake.GritTrail * Mathf.Lerp(1f / 3f, 1f, approach);
                foreach (var g in grit)
                {
                    g.Width = Mathf.Max(wake.GritSize, trail) * g.Jitter * refW;
                    g.Height = wake.GritSize * g.Jitter * refW;
                    g.El.style.width = g.Width; g.El.style.height = g.Height;
                    g.El.style.left = Space.S0; g.El.style.top = Space.S0;
                    g.El.style.rotate = new Rotate(wake.Angle);
                }
            }
            life?.Layout(w, h, refW, skyBottom, layer.Ground > 0f ? top + layer.Ground * coverH : skyBottom);
            rainTop = Mathf.Max(0f, somY - somR);
            foreach (var s in streaks) Fit(s);
            foreach (var m in motes)
            {
                float mw = m.Size * refW;
                m.El.style.width = mw; m.El.style.height = mw;
                m.El.style.left = Space.S0; m.El.style.top = Space.S0;
            }
            Tick();
        }

        private void Place(VisualElement e, float size, float imgAspect, float x, float y, float rotation) =>
            Place(e, size, imgAspect, x, y, rotation, w, skyBottom, refW);

        private static void Place(VisualElement e, float size, float imgAspect, float x, float y, float rotation, float w, float skyBottom, float refW)
        {
            float bw = size * refW, bh = bw * imgAspect;
            e.style.width = bw; e.style.height = bh;
            e.style.left = x * w - bw / 2f; e.style.top = y * skyBottom - bh / 2f;
            e.style.rotate = new Rotate(rotation);
        }

        private void Tick()
        {
            if (w <= 0f) return;
            bool still = Still;
            if (still != laidStill) { laidStill = still; Layout(); return; }
            if (!still && bg.panel != null) IdleFrameRate.Stir();
            var t2 = bg.resolvedStyle.unityBackgroundImageTintColor;
            if (t2 != tint)
            {
                tint = t2;
                foreach (var child in bg.Children()) child.style.unityBackgroundImageTintColor = tint;
                life?.Tint(tint);
                foreach (var (el, c) in tinted) el.style.backgroundColor = (c * tint).WithA(c.a);
                foreach (var s in streaks) Glow(s);
            }
            if (still && posedStill) return;
            posedStill = still;
            float t = still ? 0f : Time.realtimeSinceStartup - start;
            // The whole stage moves as one camera: a depth-1 layer shifts by `shift`, a depth-d layer by d x shift.
            var shift = still ? Vector2.zero : Shift(t);
            sky.style.translate = Move(shift, depth.Sky);
            if (moon != null) moon.style.translate = Move(shift, depth.Moon);
            float bob = still ? 0f : Mathf.Sin(t * 0.11f) * 0.004f * h;
            var somShift = shift * depth.Somnolith + new Vector2(0f, bob);
            if (som != null) som.style.translate = new Translate(somShift.x, somShift.y);
            TickWake(t, somShift.x, somShift.y, still);
            TickGrit(t, somShift.x, somShift.y, still);
            TickShardRain(t, shift * depth.Foreground, still);
            TickAetherain(t, shift * depth.Foreground, still);
            foreach (var sh in shards)
            {
                float sw = sh.Size * refW, span = w + 2f * sw;
                float x = Mathf.Repeat(sh.X0 * span + t * sh.Speed * w, span) - sw;
                float d = Mathf.Lerp(depth.ShardsFar, depth.ShardsNear, sh.Size / Mathf.Max(0.001f, def.Shards.MaxSize));
                sh.El.style.translate = new Translate(x + shift.x * d, shift.y * d);
                sh.El.style.rotate = new Rotate(sh.Angle0 + t * sh.Spin);
            }
            fg.style.translate = Move(shift, depth.Foreground);
            life?.Tick(t, shift * depth.Foreground, still);
        }

        private static Translate Move(Vector2 shift, float d) => new Translate(shift.x * d, shift.y * d);

        /// <summary>How far a depth-1 layer is moved at time <paramref name="t"/>, in pixels: the idle sway plus the device's
        /// tilt (GG-T682), the layers sliding the way gravity pulls, near ones more than far ones.</summary>
        private Vector2 Shift(float t)
        {
            var p = def.Parallax;
            var tilt = StageTilt.Read(p) * (p.TiltAmplitude * w);
            return new Vector2(Mathf.Sin(2f * Mathf.PI * t / Mathf.Max(1f, p.Seconds)) * p.Amplitude * w + tilt.x, -tilt.y);
        }

        /// <summary>The most a depth-1 layer can move, as a share of the width (the plates are enlarged to hide edges).</summary>
        private float MaxShift() => def.Parallax.Amplitude + def.Parallax.TiltAmplitude;

        /// <summary>The wake follows the Somnolith (its sway and bob); each piece drifts from the body to the far end and
        /// starts again near the body, shrinking and fading as it goes. Reduce Motion holds every piece where it began.</summary>
        private void TickWake(float t, float followX, float followY, bool still)
        {
            if (wake == null || debris.Count == 0) return;
            float length = wake.Length * w, spread = wake.Spread * w;
            float baseX = somX + followX, baseY = somY + followY;
            foreach (var p in debris)
            {
                float u = still ? p.U0 : Mathf.Repeat(p.U0 + t / Mathf.Max(1f, wake.DriftSeconds), 1f);
                float dist = somR * 0.8f + u * length; // starts at the body's rim, which is irregular, so a little inside
                float across = p.Across * spread * (0.25f + 0.75f * u);
                float x = baseX + wakeDir.x * dist + wakeAcross.x * across;
                float y = baseY + wakeDir.y * dist + wakeAcross.y * across;
                // Largest at the body, down to MinSize at the far end (specks start at 2.5x MinSize).
                float big = p.Speck ? wake.MinSize * 2.5f : wake.MaxSize;
                float k = Mathf.Lerp(1f, wake.MinSize / Mathf.Max(0.0001f, big), Mathf.Pow(u, 0.7f));
                float pw = big * p.Jitter * refW;
                p.El.style.translate = new Translate(x - pw / 2f, y - pw * p.Aspect / 2f);
                p.El.style.scale = new Scale(new Vector2(k, k));
                if (!p.Speck) p.El.style.rotate = new Rotate(p.Angle0 + t * p.Spin);
                float fadeIn = Mathf.Clamp01(u / 0.04f), fadeOut = Mathf.Pow(1f - u, 0.8f);
                p.El.style.opacity = p.Opacity * fadeIn * fadeOut;
            }
        }

        /// <summary>GG-T734: the grit pours off the body's rim and streams down the wake faster than the bigger pieces, its
        /// trail stretching out as it goes and its streak thinning and fading toward the far end. Reduce Motion holds it.</summary>
        private void TickGrit(float t, float followX, float followY, bool still)
        {
            if (wake == null || grit.Count == 0) return;
            float length = wake.Length * w, spread = wake.Spread * w;
            float baseX = somX + followX, baseY = somY + followY;
            float rate = 1f / Mathf.Max(1f, wake.GritDriftSeconds);
            foreach (var g in grit)
            {
                float u = still ? g.U0 : Mathf.Repeat(g.U0 + t * rate * g.Speed, 1f);
                // Starts just inside the irregular rim and spreads wider than the wake's core as it goes.
                float dist = somR * 0.7f + u * length;
                float across = g.Across * spread * (0.15f + 1.05f * u);
                float x = baseX + wakeDir.x * dist + wakeAcross.x * across;
                float y = baseY + wakeDir.y * dist + wakeAcross.y * across;
                g.El.style.translate = new Translate(x - g.Width / 2f, y - g.Height / 2f);
                // A short fleck at the rim, drawn out into its full trail, then thinning toward the far end.
                float stretch = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(u / 0.3f));
                float thin = Mathf.Lerp(1f, 0.45f, u);
                g.El.style.scale = new Scale(new Vector2(stretch, thin));
                float fadeIn = Mathf.Clamp01(u / 0.03f), fadeOut = Mathf.Pow(1f - u, 1.2f);
                g.El.style.opacity = g.Opacity * fadeIn * fadeOut;
            }
        }

        /// <summary>The Aetherain: glints fall from the wake's band to the bottom of the screen, drifting and twinkling;
        /// Reduce Motion hides them.</summary>
        private void TickAetherain(float t, Vector2 follow, bool still)
        {
            float sway = follow.x;
            if (motes.Count == 0) return;
            if (still)
            {
                foreach (var m in motes) m.El.style.opacity = 0f;
                return;
            }
            float fallTo = h;
            foreach (var m in motes)
            {
                float f = Mathf.Repeat(m.Phase + t * m.Speed, 1f);
                float mw = m.Size * refW;
                float y = Mathf.Lerp(rainTop, fallTo + mw, f);
                float x = m.X0 * w + Mathf.Sin(t * 2f * Mathf.PI * m.DriftHz + m.Seed) * m.Drift * w + sway;
                m.El.style.translate = new Translate(x - mw / 2f, y + follow.y - mw / 2f);
                float twinkle = 0.55f + 0.45f * Mathf.Sin(t * m.Twinkle * 2f * Mathf.PI + m.Seed);
                float edge = Mathf.Clamp01(f / 0.08f) * Mathf.Clamp01((1f - f) / 0.08f);
                m.El.style.opacity = rain.Opacity * twinkle * edge;
            }
        }

        /// <summary>GG-T3126: the pool of streaks, seeded from the battle, each first falling somewhere within one gap.</summary>
        private void BuildShardRain(int seed)
        {
            var images = def.Shards?.Images;
            rainRnd = new System.Random(seed ^ 0x3126);
            int n = Mathf.Min(shardRain.Streaks, ShardRainDef.MaxStreaks);
            for (int i = 0; i < n; i++)
            {
                VisualElement edge = Layer(Comet), trail = Layer(Comet), glow = Layer(Halo); // behind the shard
                var el = LooseShard(i, images, out float aspect);
                if (el == null) { edge.RemoveFromHierarchy(); trail.RemoveFromHierarchy(); glow.RemoveFromHierarchy(); continue; }
                var c = PickColor(shardRain.Colors, rainRnd, SomnolithBlue);
                var s = new Streak { Edge = edge, Trail = trail, Glow = glow, Shard = el, Puff = Layer(Halo), Color = Color.Lerp(c, Palette.White, shardRain.Lighten), Aspect = aspect, Shown = true };
                Reveal(s, false);
                Roll(s, 0f);
                s.Start = (float)rainRnd.NextDouble() * rainGap;
                streaks.Add(s);
            }
        }

        /// <summary>Rolls a streak's next fall, starting after a gap around <see cref="rainGap"/>: most fall far (small, slow,
        /// dim and bluish), a few near (bigger, faster, brighter).</summary>
        private void Roll(Streak s, float t)
        {
            var d = shardRain;
            var r = rainRnd;
            float k = r.NextDouble() < d.NearShare ? 0.5f + 0.5f * (float)r.NextDouble() : 0.5f * (float)r.NextDouble();
            s.Depth = k;
            s.Start = t + rainGap * (0.4f + 1.2f * (float)r.NextDouble());
            s.Seconds = Mathf.Lerp(d.FarSeconds, d.NearSeconds, k) * (0.85f + 0.3f * (float)r.NextDouble());
            s.Size = Mathf.Lerp(d.MinSize, d.MaxSize, k);
            s.X0 = -0.1f + 1.2f * (float)r.NextDouble();
            s.Lands = k < 0.5f && r.NextDouble() < d.LandShare;
            s.Land = (float)r.NextDouble();
            s.Spin = 90f * (float)(r.NextDouble() * 2 - 1);
            s.Angle0 = (float)(r.NextDouble() * 360);
            s.Opacity = d.Opacity * Mathf.Lerp(0.7f, 1f, k);
            s.Tint = Color.Lerp(Palette.Hex(d.FarTint, SomnolithBlue), Palette.White, k);
            Glow(s);
            Fit(s);
        }

        /// <summary>GG-T3208: a streak glows, so the backdrop's dimming tint (laid on every layer) is put back off its pieces.</summary>
        private void Glow(Streak s)
        {
            s.Edge.style.unityBackgroundImageTintColor = Palette.Hex(shardRain.EdgeTint, Palette.Ink);
            s.Shard.style.unityBackgroundImageTintColor = s.Tint;
            s.Trail.style.unityBackgroundImageTintColor = s.Color;
            s.Glow.style.unityBackgroundImageTintColor = s.Color;
            s.Puff.style.unityBackgroundImageTintColor = s.Color;
        }

        /// <summary>GG-T3208: a trail that fades from nothing at its tail to full at its head (the texture's right edge) and is
        /// soft across, and a round soft halo; both white, tinted per streak.</summary>
        private static Texture2D comet, halo;
        private static Texture2D Comet => comet ??= Soft(64, 16, (u, v) => Mathf.Pow(u, 1.3f) * (1f - v * v) * (1f - v * v));
        private static Texture2D Halo => halo ??= Soft(32, 32, (u, v) => Mathf.Pow(Mathf.Clamp01(1.4f * (1f - Mathf.Sqrt(u * u + v * v))), 1.5f));

        /// <summary>A white texture whose alpha is <paramref name="alpha"/>(u, v): u runs 0-1 along it, v -1-1 across, or
        /// both -1-1 when it is square.</summary>
        private static Texture2D Soft(int tw, int th, System.Func<float, float, float> alpha)
        {
            var t = new Texture2D(tw, th, TextureFormat.RGBA32, false) { name = "shard-rain", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < th; y++)
                for (int x = 0; x < tw; x++)
                {
                    float u = (x + 0.5f) / tw, v = (y + 0.5f) / th * 2f - 1f;
                    if (tw == th) u = u * 2f - 1f;
                    t.SetPixel(x, y, Palette.White.WithA(Mathf.Clamp01(alpha(u, v))));
                }
            t.Apply();
            return t;
        }

        /// <summary>Sizes a streak's pieces for its roll and the current screen (again on every layout).</summary>
        private void Fit(Streak s)
        {
            if (refW <= 0f) return;
            float sw = s.Size * refW;
            Span(s.Shard, sw, sw * s.Aspect);
            float trail = shardRain.Trail * h * Mathf.Lerp(0.35f, 1f, s.Depth);
            Span(s.Trail, trail, sw * 0.8f);
            Span(s.Edge, trail, sw * EdgeWidth);
            float glint = sw * shardRain.Glint;
            Span(s.Glow, glint, glint);
            Span(s.Puff, sw * 3f, sw * 1.2f);
        }

        /// <summary>The dark edge's thickness in shard widths; the light trail over it is 0.8.</summary>
        private const float EdgeWidth = 1.7f;

        private static void Span(VisualElement e, float width, float height)
        {
            e.style.width = width; e.style.height = height;
            e.style.left = Space.S0; e.style.top = Space.S0;
        }

        private static void Reveal(Streak s, bool on)
        {
            if (s.Shown == on) return;
            s.Shown = on;
            var shown = on ? DisplayStyle.Flex : DisplayStyle.None;
            s.Shard.style.display = shown; s.Trail.style.display = shown; s.Glow.style.display = shown; s.Puff.style.display = shown; s.Edge.style.display = shown;
        }

        /// <summary>GG-T3126: each waiting streak stays hidden; a falling one streaks down its slant from above the screen
        /// with its trail behind it, a far one landing on the horizon in a puff, and once gone it rolls its next fall.
        /// Reduce Motion hides every streak.</summary>
        private void TickShardRain(float t, Vector2 follow, bool still)
        {
            if (streaks.Count == 0) return;
            const float PuffSeconds = 0.7f;
            float lean = Mathf.Tan(shardRain.Slant * Mathf.Deg2Rad);
            var dir = new Vector2(lean, 1f).normalized;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            foreach (var s in streaks)
            {
                float age = t - s.Start;
                if (still || age < 0f) { Reveal(s, false); continue; }
                float sw = s.Size * refW, sh = sw * s.Aspect, speed = h / s.Seconds;
                float trailLen = shardRain.Trail * h * Mathf.Lerp(0.35f, 1f, s.Depth);
                float top = -sh - trailLen;
                float bottom = s.Lands ? Mathf.Min(h, skyBottom + s.Land * 0.12f * h) : h + sh;
                float y = top + age * speed;
                float landed = (y - bottom) / speed;
                if (landed > (s.Lands ? PuffSeconds : 0f)) { Reveal(s, false); Roll(s, t); continue; }
                Reveal(s, true);
                float x0 = s.X0 * w + follow.x;
                if (landed > 0f)
                {
                    float p = landed / PuffSeconds;
                    float px = x0 + (bottom - top) * lean;
                    s.Shard.style.opacity = 0f; s.Trail.style.opacity = 0f; s.Glow.style.opacity = 0f; s.Edge.style.opacity = 0f;
                    s.Puff.style.translate = new Translate(px - sw * 1.5f, bottom + follow.y - sw * 0.6f);
                    float grow = Mathf.Lerp(0.4f, 1.3f, Ease.Out(p));
                    s.Puff.style.scale = new Scale(new Vector2(grow, grow));
                    s.Puff.style.opacity = s.Opacity * (1f - p);
                    continue;
                }
                float x = x0 + (y - top) * lean, cy = y + follow.y;
                s.Puff.style.opacity = 0f;
                s.Shard.style.translate = new Translate(x - sw / 2f, cy - sh / 2f);
                s.Shard.style.rotate = new Rotate(s.Angle0 + age * s.Spin);
                s.Shard.style.opacity = s.Opacity;
                Behind(s.Edge, x, cy, dir, angle, trailLen, sw * EdgeWidth, s.Opacity * shardRain.Edge);
                Behind(s.Trail, x, cy, dir, angle, trailLen, sw * 0.8f, s.Opacity);
                float glint = sw * shardRain.Glint;
                s.Glow.style.translate = new Translate(x - glint / 2f, cy - glint / 2f);
                s.Glow.style.opacity = s.Opacity;
            }
        }

        /// <summary>Lays a trail piece of <paramref name="length"/> along <paramref name="dir"/> ending at the shard's centre.</summary>
        private static void Behind(VisualElement e, float x, float y, Vector2 dir, float angle, float length, float thick, float opacity)
        {
            float cx = x - dir.x * length / 2f, cy = y - dir.y * length / 2f;
            e.style.translate = new Translate(cx - length / 2f, cy - thick / 2f);
            e.style.rotate = new Rotate(angle);
            e.style.opacity = opacity;
        }
    }
}
