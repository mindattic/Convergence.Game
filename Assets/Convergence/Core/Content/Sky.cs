using System;
using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>
    /// The staged, living backdrop's sky (GG-T576, Content/sky.json): back to front a backdrop is its sky plate, the
    /// ordinary Moon, the Somnolith (one canonical image in every scene, growing region by region), its drifting shards,
    /// then the foreground plate (the landscape with the sky cut out). Which backdrops have a sky to split is
    /// <see cref="BackdropLayerDef"/> (Content/backdroplayers.json, written by tools/set_pieces.py).
    ///
    /// Placement is in screen terms so it holds at every aspect (9:23 to 3:4): X is across the screen (0 left, 1 right);
    /// Y is down the VISIBLE sky, 0 at the top of the screen and 1 where this backdrop's sky ends on screen
    /// (<see cref="BackdropLayerDef.SkyBottom"/>), so a body never lands in the ground; Size is the body's width as a
    /// share of the screen's width, capped at 0.6 of its height on squat screens.
    /// </summary>
    public sealed class SkyDef
    {
        public SkyBodyDef Somnolith = new SkyBodyDef();
        public SkyBodyDef Moon = new SkyBodyDef();
        public ShardsDef Shards = new ShardsDef();
        /// <summary>GG-T670: the wake of debris the Somnolith drags across the sky behind it.</summary>
        public DebrisDef Debris = new DebrisDef();
        /// <summary>GG-T670: the Aetherain, the occasional fall of aether dust from that wake.</summary>
        public AetherainDef Aetherain = new AetherainDef();
        /// <summary>GG-T3126: shards that now and then streak down behind the battle board.</summary>
        public ShardRainDef ShardRain = new ShardRainDef();
        /// <summary>GG-T3858: the air of the rooms (backdrops whose layer entry says "interior"); null = none.</summary>
        public LifeDef Indoors;
        public ParallaxDef Parallax = new ParallaxDef();
        /// <summary>GG-T2469: the road plates that scroll behind the Camp hub while the party travels.</summary>
        public RoadDef Road = new RoadDef();
        /// <summary>GG-T2475: the separate clouds that drift over the world map.</summary>
        public MapCloudsDef MapClouds = new MapCloudsDef();
        /// <summary>GG-T1950: opacity 0-1 of the dark backing behind the battle board in every region, so the grid lines
        /// and the tokens read over the art (UX review X6: about 35%). A region's own <see cref="SkyRegionDef.BoardScrim"/>
        /// only ever darkens it further.</summary>
        public float BoardScrim;
        /// <summary>The Somnolith per campaign theme id (it grows as the road goes east; Halcyon, the end of the road, is
        /// the largest). A theme with no entry uses its base theme's (<see cref="Backdrops.BaseTheme"/>), then <see cref="Somnolith"/>.</summary>
        public Dictionary<string, SkyRegionDef> Regions = new Dictionary<string, SkyRegionDef>(StringComparer.OrdinalIgnoreCase);

        /// <summary>ContentLoader's ObjectCreationHandling.Replace swaps in a case-sensitive Dictionary, so re-key
        /// it case-insensitively after load (as AttackTypes does); Validate already matches keys that way (GG-T1234).</summary>
        [System.Runtime.Serialization.OnDeserialized]
        private void IgnoreRegionKeyCase(System.Runtime.Serialization.StreamingContext _)
        {
            var ci = new Dictionary<string, SkyRegionDef>(StringComparer.OrdinalIgnoreCase);
            if (Regions != null) foreach (var kv in Regions) if (!ci.ContainsKey(kv.Key)) ci[kv.Key] = kv.Value;
            Regions = ci;
        }

        /// <summary>The Somnolith's placement for <paramref name="theme"/>: its region entry, else its base theme's, else
        /// the default body's own numbers.</summary>
        public SkyRegionDef RegionFor(string theme)
        {
            if (!string.IsNullOrEmpty(theme))
            {
                if (Regions.TryGetValue(theme, out var r)) return r;
                if (Regions.TryGetValue(Backdrops.BaseTheme(theme), out r)) return r;
            }
            return new SkyRegionDef { Size = Somnolith.Size, X = Somnolith.X, Y = Somnolith.Y };
        }

        /// <summary>The wake behind <paramref name="r"/>'s Somnolith: the region's own <see cref="SkyRegionDef.Debris"/>
        /// as written, else the default <see cref="Debris"/> with its Count scaled by how large the Somnolith is there
        /// (sparse while it's far off, heavy where it hangs closest).</summary>
        public DebrisDef DebrisFor(SkyRegionDef r)
        {
            if (r?.Debris != null) return r.Debris;
            var d = Debris ?? new DebrisDef();
            float k = d.FullAtSize > 0f ? MathUtil.Clamp01((r?.Size ?? Somnolith.Size) / d.FullAtSize) : 1f;
            var scaled = d.Clone();
            scaled.Count = Math.Max(d.MinCount, (int)Math.Round(d.Count * k));
            // GG-T734: the fine grit thickens and the wake stretches further across the sky as the Somnolith closes in.
            scaled.Grit = Math.Max(d.GritMinCount, (int)Math.Round(d.Grit * k));
            scaled.Length = d.Length * (d.FarLengthShare + (1f - d.FarLengthShare) * k);
            if (r != null && r.DebrisAngle >= 0f) scaled.Angle = r.DebrisAngle;
            return scaled;
        }

        /// <summary>GG-T734: how close the Somnolith has come in region <paramref name="r"/>, 0 (far off) to 1 (at
        /// <see cref="DebrisDef.FullAtSize"/> or larger): its size there, which grows with story progress. Drives how hard
        /// it is visibly disintegrating (the 3D rig's shedding, the wake's grit and trail length).</summary>
        public float ApproachFor(SkyRegionDef r)
        {
            float full = Debris?.FullAtSize > 0f ? Debris.FullAtSize : 1f;
            return MathUtil.Clamp01((r?.Size ?? Somnolith.Size) / full);
        }

        /// <summary>The chance (0-1) that a backdrop in region <paramref name="r"/> shows a dust fall: the region's own
        /// <see cref="SkyRegionDef.AetherainChance"/> when set (0 or more), else <see cref="AetherainDef.Chance"/> scaled by
        /// the Somnolith's size there, like the wake it falls from.</summary>
        public float AetherainChanceFor(SkyRegionDef r)
        {
            if (r != null && r.AetherainChance >= 0f) return Math.Min(1f, r.AetherainChance);
            var d = Aetherain ?? new AetherainDef();
            float full = Debris?.FullAtSize > 0f ? Debris.FullAtSize : 1f;
            float k = MathUtil.Clamp01((r?.Size ?? Somnolith.Size) / full);
            return Math.Min(1f, d.Chance * k);
        }

        /// <summary>A palette must name at least one colour, each "#RRGGBB" (GG-T674).</summary>
        public static void ValidateColors(List<string> colors, string w, List<string> p)
        {
            if (colors == null || colors.Count == 0) { p.Add($"{w}: needs at least one colour"); return; }
            foreach (var c in colors)
            {
                bool ok = c != null && c.Length == 7 && c[0] == '#';
                for (int i = 1; ok && i < 7; i++) ok = Uri.IsHexDigit(c[i]);
                if (!ok) p.Add($"{w}: '{c}' is not #RRGGBB");
            }
        }

        public static void Validate(ContentDb db, List<string> p)
        {
            var s = db.Sky;
            if (s == null) return;
            if (string.IsNullOrEmpty(s.Somnolith?.Image)) p.Add("sky: Somnolith needs an Image");
            if (string.IsNullOrEmpty(s.Moon?.Image) && string.IsNullOrEmpty(s.Moon?.Model)) p.Add("sky: Moon needs a Model or an Image");
            if (s.Shards != null && s.Shards.Count > 0 && (s.Shards.Images == null || s.Shards.Images.Count == 0))
                p.Add("sky: Shards has a Count but no Images");
            if (s.Shards != null && (s.Shards.MinSize <= 0 || s.Shards.MaxSize < s.Shards.MinSize))
                p.Add("sky: Shards MinSize must be > 0 and MaxSize >= MinSize");
            if (s.Debris != null) s.Debris.Validate(s, "sky: Debris", p);
            if (s.BoardScrim < 0f || s.BoardScrim > 0.8f) p.Add($"sky: BoardScrim {s.BoardScrim} must be in [0, 0.8]");
            if (!string.IsNullOrEmpty(s.Moon?.Model) && s.Moon.Model != "procedural")
                p.Add($"sky: Moon Model '{s.Moon.Model}' must be 'procedural' (or left out for the flat image)");
            if (s.Parallax != null)
            {
                var px = s.Parallax;
                if (px.Amplitude < 0f || px.TiltAmplitude < 0f || px.Amplitude + px.TiltAmplitude > 0.08f)
                    p.Add("sky: Parallax Amplitude and TiltAmplitude must be >= 0 and add up to at most 0.08");
                if (px.TiltDegrees <= 0f || px.TiltSmoothSeconds <= 0f || px.TiltRecenterSeconds <= px.TiltSmoothSeconds)
                    p.Add("sky: Parallax TiltDegrees and TiltSmoothSeconds must be > 0, and TiltRecenterSeconds longer than TiltSmoothSeconds");
                var d = px.Depths;
                if (d != null)
                    foreach (var (name, v) in new[] { ("Sky", d.Sky), ("Moon", d.Moon), ("Somnolith", d.Somnolith),
                                 ("ShardsFar", d.ShardsFar), ("ShardsNear", d.ShardsNear), ("Foreground", d.Foreground) })
                        if (v < 0f || v > 1f) p.Add($"sky: Parallax Depths {name} {v} must be in [0, 1]");
            }
            if (s.Aetherain != null)
            {
                var d = s.Aetherain;
                if (d.Chance < 0f || d.Chance > 1f) p.Add($"sky: Aetherain Chance {d.Chance} must be in [0, 1]");
                if (d.Motes < 0 || d.Motes > AetherainDef.MaxMotes) p.Add($"sky: Aetherain Motes {d.Motes} must be in [0, {AetherainDef.MaxMotes}]");
                if (d.FallSeconds <= 0f) p.Add("sky: Aetherain FallSeconds must be > 0");
                if (d.MinSize <= 0f || d.MaxSize < d.MinSize) p.Add("sky: Aetherain MinSize must be > 0 and MaxSize >= MinSize");
                ValidateColors(d.Colors, "sky: Aetherain Colors", p);
            }
            s.Indoors?.Validate("sky: Indoors", p);
            foreach (var kv in s.Regions)
            {
                if (!db.Campaign.Themes.Exists(t => string.Equals(t.Id, kv.Key, StringComparison.OrdinalIgnoreCase)))
                    p.Add($"sky: region '{kv.Key}' is not a campaign theme");
                var r = kv.Value;
                r?.Life?.Validate($"sky: region '{kv.Key}' Life", p);
                if (r == null) { p.Add($"sky: region '{kv.Key}' is null"); continue; }
                if (r.Size <= 0f || r.Size > 1.5f) p.Add($"sky: region '{kv.Key}' Size {r.Size} must be in (0, 1.5]");
                if (r.X < 0f || r.X > 1f || r.Y < 0f || r.Y > 1.2f) p.Add($"sky: region '{kv.Key}' X/Y out of range (X 0-1, Y 0-1.2)");
                if (r.BoardScrim < 0f || r.BoardScrim > 0.8f) p.Add($"sky: region '{kv.Key}' BoardScrim {r.BoardScrim} must be in [0, 0.8]");
                if (r.AetherainChance > 1f) p.Add($"sky: region '{kv.Key}' AetherainChance {r.AetherainChance} must be at most 1 (below 0 means 'derive from Size')");
                r.Debris?.Validate(s, $"sky: region '{kv.Key}' Debris", p);
                if (r.DebrisAngle >= 360f) p.Add($"sky: region '{kv.Key}' DebrisAngle {r.DebrisAngle} must be below 360 (below 0 means 'the default')");
            }
            s.ShardRain?.Validate(s, p);
            s.Road?.Validate(db, p);
            s.MapClouds?.Validate(p);
            foreach (var kv in db.BackdropLayers)
                if (kv.Value != null && kv.Value.Sky && (kv.Value.SkyBottom <= 0f || kv.Value.SkyBottom > 1f))
                    p.Add($"backdroplayers: '{kv.Key}' SkyBottom {kv.Value.SkyBottom} must be in (0, 1]");
        }
    }

    /// <summary>A sky body: its image (a Resources key) and default placement (see <see cref="SkyDef"/>).</summary>
    public sealed class SkyBodyDef
    {
        public string Image;
        /// <summary>GG-T679: a 3D model drawn live in place of <see cref="Image"/> (the Image stays the fallback). For the
        /// Moon (GG-T681) the only model is "procedural": the code-built Moon (MoonRig, GG-T2430: its own design, not Earth's moon,
        /// and the same body in every backdrop; it loads Resources/Moon/moon-model instead when that exists). The flat
        /// Sky/moon-00 image is retired: with a Model the Moon needs no Image.</summary>
        public string Model;
        /// <summary>True while the image is stand-in art awaiting the owner's.</summary>
        public bool Placeholder;
        public float Size = 0.1f;
        public float X = 0.5f;
        public float Y = 0.3f;
        /// <summary>Degrees, clockwise.</summary>
        public float Rotation;
        /// <summary>Opacity 0-1 (atmosphere).</summary>
        public float Opacity = 1f;
    }

    /// <summary>The Somnolith in one region.</summary>
    public sealed class SkyRegionDef
    {
        public float Size;
        public float X;
        public float Y;
        public float Rotation;
        /// <summary>GG-T665: opacity 0-1 of a dark backing behind the battle board in this region, so the grid and danger
        /// tiles read where a large Somnolith sits behind the board. Below <see cref="SkyDef.BoardScrim"/> (the default 0)
        /// the sky-wide backing applies.</summary>
        public float BoardScrim;
        /// <summary>GG-T670: this region's own wake, used as written (no size scaling); null = the default scaled by Size.</summary>
        public DebrisDef Debris;
        /// <summary>GG-T670: this region's wake direction (degrees, see <see cref="DebrisDef.Angle"/>), steering the wake
        /// into visible sky where the Somnolith sits near the middle of the screen; below 0 (the default) = the default Angle.</summary>
        public float DebrisAngle = -1f;
        /// <summary>GG-T670: chance 0-1 of a dust fall here; below 0 (the default) = the default Chance scaled by Size.</summary>
        public float AetherainChance = -1f;
        /// <summary>GG-T3858: the mist, creatures and weather of this region's backdrops; null = none.</summary>
        public LifeDef Life;
    }

    /// <summary>GG-T3858 (owner 2026-12-26: "add fog and movement like animals ... to make the world feel lived in"): what moves in a
    /// place's backdrop (App BackdropLife). Sizes are shares of the reference width, speeds of the screen's width per second.</summary>
    public sealed class LifeDef
    {
        /// <summary>Upper bound on falling pieces, to keep the backdrop cheap on phones.</summary>
        public const int MaxFall = 40;
        public static readonly string[] Falls = { "leaf", "snow", "ash", "ember", "firefly", "dust" };
        /// <summary>The mist's colour, its opacity 0-1 (0 = none) and how fast it slides.</summary>
        public string Haze = "#FFFFFF";
        public float Fog, FogSpeed = 0.012f;
        /// <summary>What falls (one of <see cref="Falls"/>, or null): how many, in which colours, how long one takes, how big, how clear,
        /// and how far the wind carries it.</summary>
        public string Fall;
        public int FallCount;
        public List<string> FallColors = new List<string>();
        public float FallSeconds = 14f, FallMin = 0.003f, FallMax = 0.008f, FallOpacity = 0.7f, Wind = 0.1f;
        public List<LifeCreatureDef> Creatures = new List<LifeCreatureDef>();

        public void Validate(string w, List<string> p)
        {
            SkyDef.ValidateColors(new List<string> { Haze }, w + " Haze", p);
            if (Fog < 0f || Fog > 1f) p.Add($"{w} Fog {Fog} must be in [0, 1]");
            if (Math.Abs(FogSpeed) > 0.1f) p.Add($"{w} FogSpeed {FogSpeed} must be in [-0.1, 0.1]");
            if (FallCount < 0 || FallCount > MaxFall) p.Add($"{w} FallCount {FallCount} must be in [0, {MaxFall}]");
            if (FallCount > 0)
            {
                if (Array.IndexOf(Falls, Fall) < 0) p.Add($"{w} Fall '{Fall}' must be one of {string.Join(", ", Falls)}");
                SkyDef.ValidateColors(FallColors, w + " FallColors", p);
                if (FallSeconds < 1f || FallMin <= 0f || FallMax < FallMin || FallMax > 0.05f) p.Add($"{w} needs FallSeconds of at least 1 and 0 < FallMin <= FallMax <= 0.05");
            }
            if (Creatures == null) return;
            foreach (var c in Creatures)
            {
                if (Array.IndexOf(LifeCreatureDef.Kinds, c.Kind) < 0) p.Add($"{w} creature '{c.Kind}' must be one of {string.Join(", ", LifeCreatureDef.Kinds)}");
                if (c.Count < 1 || c.Count > LifeCreatureDef.MaxCount) p.Add($"{w} {c.Kind} Count {c.Count} must be in [1, {LifeCreatureDef.MaxCount}]");
                if (c.Size <= 0f || c.Size > 0.3f || c.Speed <= 0f || c.Speed > 0.5f || c.Every < 0f) p.Add($"{w} {c.Kind} needs Size in (0, 0.3], Speed in (0, 0.5] and Every of 0 or more");
                SkyDef.ValidateColors(new List<string> { c.Color }, $"{w} {c.Kind} Color", p);
            }
        }
    }

    /// <summary>One kind that crosses a backdrop in a group now and then.</summary>
    public sealed class LifeCreatureDef
    {
        public const int MaxCount = 9;
        /// <summary>One sheet each, Resources/Sky/life-&lt;kind&gt;-00 (tools/life_sprites.py).</summary>
        public static readonly string[] Kinds = { "bird", "goose", "bat", "stag", "doe", "wolf", "traveller" };
        public static bool Flies(string kind) => kind == "bird" || kind == "goose" || kind == "bat";
        public string Kind, Color = "#20242A";
        public int Count = 1;
        /// <summary>Y: a flyer's height down the sky 0-1; a walker's feet below the skyline, a share of the screen's height.
        /// Every: the most seconds of nothing between crossings. Beats: animation frames per second.</summary>
        public float Size = 0.05f, Y = 0.4f, Speed = 0.04f, Every = 20f, Beats = 10f;
    }

    /// <summary>GG-T670 (owner: "the Somnolith really needs to be dragging a lot of debris across the sky behind it"): a
    /// comet-like wake strung out from the Somnolith along <see cref="Angle"/>, densest and largest near the body and
    /// thinning and fading with distance, flowing slowly away from it. Pieces are the shard images at small sizes plus
    /// finer specks. Cosmetic, not deterministic.</summary>
    public sealed class DebrisDef
    {
        /// <summary>Upper bound on pieces, to keep the backdrop cheap on phones.</summary>
        public const int MaxCount = 90;
        /// <summary>Pieces at <see cref="FullAtSize"/> or larger (fewer for a smaller Somnolith).</summary>
        public int Count = 60;
        /// <summary>Fewest pieces even where the Somnolith is far off.</summary>
        public int MinCount = 12;
        /// <summary>Somnolith Size at which the wake is at its full Count.</summary>
        public float FullAtSize = 0.6f;
        /// <summary>Wake length as a share of the screen width, measured from the Somnolith's edge.</summary>
        public float Length = 0.75f;
        /// <summary>Direction of the wake from the Somnolith, degrees clockwise on screen from screen-right: 180 is
        /// straight left, a little over 180 tilts it up-left (the body coming down and in, trailing its wake behind).</summary>
        public float Angle = 192f;
        /// <summary>Half-width of the wake across its direction at its far end, as a share of the screen width; it is
        /// narrower near the body.</summary>
        public float Spread = 0.09f;
        /// <summary>Largest piece (near the body) and smallest (at the far end), widths as shares of the screen width.</summary>
        public float MaxSize = 0.05f;
        public float MinSize = 0.008f;
        /// <summary>Share of pieces drawn as fine specks (small dots) instead of shard images.</summary>
        public float SpeckShare = 0.45f;
        /// <summary>GG-T674: speck colours sampled from the Somnolith art; each speck picks one (repeat a colour to
        /// weight it).</summary>
        public List<string> SpeckColors = new List<string> { "#2D346C", "#46508E", "#6B3C6A", "#974B72" };
        /// <summary>Seconds a piece takes to drift from the body to the far end of the wake.</summary>
        public float DriftSeconds = 140f;
        public float Opacity = 0.85f;
        /// <summary>GG-T734: the wake's length while the Somnolith is far off, as a share of <see cref="Length"/>; it reaches
        /// the full Length at <see cref="FullAtSize"/> (default wake only; a region's own wake is used as written).</summary>
        public float FarLengthShare = 0.6f;

        /// <summary>GG-T734: upper bound on grit streaks, to keep the backdrop cheap on phones.</summary>
        public const int MaxGrit = 140;
        /// <summary>GG-T734: fine grit streaming off the Somnolith, each a thin streak trailing behind it so the body reads as
        /// disintegrating: this many at <see cref="FullAtSize"/> or larger (fewer while it is far off).</summary>
        public int Grit = 90;
        /// <summary>Fewest grit streaks even where the Somnolith is far off.</summary>
        public int GritMinCount = 14;
        /// <summary>A grit streak's thickness, as a share of the screen width (it thins as it drifts away).</summary>
        public float GritSize = 0.0032f;
        /// <summary>A grit streak's trail length at full approach, as a share of the screen width; a far-off Somnolith's
        /// streaks are a third as long.</summary>
        public float GritTrail = 0.045f;
        /// <summary>Seconds a grit streak takes to stream from the body to the far end of the wake (faster than the
        /// bigger pieces, so the fine stuff visibly pours off).</summary>
        public float GritDriftSeconds = 55f;
        /// <summary>Grit colours: the wake's own speck colours plus the Somnolith's glowing blue.</summary>
        public List<string> GritColors = new List<string> { "#46508E", "#46508E", "#6D6EA9", "#7590C8", "#7590C8", "#A096C7", "#974B72" };

        public DebrisDef Clone() => (DebrisDef)MemberwiseClone();

        public void Validate(SkyDef s, string w, List<string> p)
        {
            if (Count < 0 || Count > MaxCount) p.Add($"{w} Count {Count} must be in [0, {MaxCount}]");
            if (MinCount < 0 || MinCount > Count) p.Add($"{w} MinCount {MinCount} must be in [0, Count]");
            if (Length <= 0f || Length > 2f) p.Add($"{w} Length {Length} must be in (0, 2]");
            if (Spread < 0f || Spread > 0.5f) p.Add($"{w} Spread {Spread} must be in [0, 0.5]");
            if (MinSize <= 0f || MaxSize < MinSize) p.Add($"{w} MinSize must be > 0 and MaxSize >= MinSize");
            if (SpeckShare < 0f || SpeckShare > 1f) p.Add($"{w} SpeckShare {SpeckShare} must be in [0, 1]");
            if (DriftSeconds <= 0f) p.Add($"{w} DriftSeconds must be > 0");
            if (Opacity < 0f || Opacity > 1f) p.Add($"{w} Opacity {Opacity} must be in [0, 1]");
            SkyDef.ValidateColors(SpeckColors, $"{w} SpeckColors", p);
            if (FarLengthShare <= 0f || FarLengthShare > 1f) p.Add($"{w} FarLengthShare {FarLengthShare} must be in (0, 1]");
            if (Grit < 0 || Grit > MaxGrit) p.Add($"{w} Grit {Grit} must be in [0, {MaxGrit}]");
            if (GritMinCount < 0 || (Grit > 0 && GritMinCount > Grit)) p.Add($"{w} GritMinCount {GritMinCount} must be in [0, Grit]");
            if (GritSize <= 0f || GritTrail < GritSize) p.Add($"{w} GritSize must be > 0 and GritTrail >= GritSize");
            if (GritDriftSeconds <= 0f) p.Add($"{w} GritDriftSeconds must be > 0");
            if (Grit > 0) SkyDef.ValidateColors(GritColors, $"{w} GritColors", p);
            if (SpeckShare < 1f && Count > 0 && (s.Shards?.Images == null || s.Shards.Images.Count == 0))
                p.Add($"{w}: shard pieces need sky Shards Images");
        }
    }

    /// <summary>GG-T670 (owner: "that's why it sometimes rains aether dust"; "Aetherain falls"): the Aetherain. Now and
    /// then a backdrop shows sparse,
    /// slow-falling glints of aether dust shaken loose from the Somnolith's wake. Rolled once per backdrop shown, with a
    /// chance that grows with the Somnolith's size (<see cref="SkyDef.AetherainChanceFor"/>). Cosmetic.</summary>
    public sealed class AetherainDef
    {
        public const int MaxMotes = 60;
        /// <summary>Chance of a dust fall where the Somnolith is at Debris.FullAtSize or larger.</summary>
        public float Chance = 0.3f;
        public int Motes = 28;
        /// <summary>Seconds a mote takes to fall from the wake to the bottom of the screen.</summary>
        public float FallSeconds = 16f;
        /// <summary>Mote diameter as a share of the screen width.</summary>
        public float MinSize = 0.004f;
        public float MaxSize = 0.009f;
        /// <summary>GG-T674: mote colours from the Somnolith art, mostly its blue with violet and red glints; each mote
        /// picks one (repeat a colour to weight it).</summary>
        public List<string> Colors = new List<string> { "#5D64A3", "#5D64A3", "#A096C7", "#B2A4D2", "#9D6492", "#974B72" };
        public float Opacity = 0.85f;
    }

    /// <summary>GG-T3126 (owner: "sometimes shards rain down in the background behind the grid and in front of the
    /// background"): in a battle, now and then a Somnolith shard (the sky's own <see cref="ShardsDef.Images"/>) streaks
    /// down in front of the backdrop's landscape and behind the board, with a faint trail; a far one lands on the horizon
    /// in a small puff. Depth is drawn by scale, speed and tint: far is small, slow, dim and bluish, near is bigger, faster
    /// and brighter. A pool of <see cref="Streaks"/>, each waiting a gap that shortens region by region on the board
    /// shards' own curve (<see cref="GapFor"/>). Cosmetic, seeded from the battle's seed; Reduce Motion hides it.</summary>
    public sealed class ShardRainDef
    {
        public const int MaxStreaks = 8;
        /// <summary>Streaks in the pool, so at most this many fall at once; 0 turns it off.</summary>
        public int Streaks = 4;
        /// <summary>Mean seconds each streak waits between falls in the last shard region; earlier regions wait longer, by
        /// the board shards' chance there (<see cref="Battle.Shards.Chance"/>).</summary>
        public float GapSeconds = 6f;
        /// <summary>Shard width as a share of the screen width, far to near.</summary>
        public float MinSize = 0.04f;
        public float MaxSize = 0.1f;
        /// <summary>Seconds a near streak takes to cross the screen top to bottom; a far one takes FarSeconds.</summary>
        public float NearSeconds = 1.3f;
        public float FarSeconds = 3.2f;
        /// <summary>Degrees the fall leans off straight down (positive leans right, the way the wake drifts).</summary>
        public float Slant = -14f;
        /// <summary>Trail length as a share of the screen height at the nearest.</summary>
        public float Trail = 0.26f;
        /// <summary>Share of far streaks that land on the horizon in a puff instead of falling out of sight.</summary>
        public float LandShare = 0.6f;
        /// <summary>GG-T3208: share of falls rolled near (the bigger, faster, brighter half of the depth range); the rest fall far.</summary>
        public float NearShare = 0.4f;
        /// <summary>GG-T3208: the soft halo round a falling shard, as a multiple of its width, so it reads through the board's
        /// tinted tiles at phone size; 0 draws none.</summary>
        public float Glint = 3f;
        /// <summary>GG-T3208: how far the trail, halo and puff colours are lifted toward white (0-1), so they read as light
        /// through the board's tinted tiles rather than as more of the dusk.</summary>
        public float Lighten = 0.45f;
        /// <summary>GG-T3209: the dark edge behind each trail: its opacity (0-1, 0 draws none) and colour. It gives the light
        /// trail something to stand on against bright clouds, and disappears into a dark sky.</summary>
        public float Edge = 0.6f;
        public string EdgeTint = "#2A2250";
        /// <summary>Tint of the farthest shard, blended to white at the nearest.</summary>
        public string FarTint = "#A096C7";
        /// <summary>Trail and puff colours, from the Somnolith art; each streak picks one (repeat to weight). They glow, so the
        /// backdrop's dimming tint is not applied to them.</summary>
        public List<string> Colors = new List<string> { "#A096C7", "#A096C7", "#B2A4D2", "#6D6EA9", "#9D6492" };
        public float Opacity = 1f;

        /// <summary>Mean seconds a streak waits in shard region <paramref name="region"/> (0, a drill or the Crucible, uses
        /// region 1's): <see cref="GapSeconds"/> scaled by how much less often the board shards fall there than in the last region.</summary>
        public float GapFor(int region)
        {
            float top = Battle.Shards.Chance(Battle.BattleConfig.ShardRegions);
            float here = Battle.Shards.Chance(Math.Max(1, region));
            return GapSeconds * (here > 0f ? top / here : 1f);
        }

        public void Validate(SkyDef s, List<string> p)
        {
            if (Streaks < 0 || Streaks > MaxStreaks) p.Add($"sky: ShardRain Streaks {Streaks} must be in [0, {MaxStreaks}]");
            if (Streaks == 0) return;
            if (s.Shards?.Images == null || s.Shards.Images.Count == 0) p.Add("sky: ShardRain needs sky Shards Images");
            if (GapSeconds < 1f) p.Add($"sky: ShardRain GapSeconds {GapSeconds} must be at least 1 (an occasional streak)");
            if (MinSize <= 0f || MaxSize < MinSize || MaxSize > 0.15f) p.Add("sky: ShardRain MinSize must be > 0 and MaxSize in [MinSize, 0.15]");
            if (NearSeconds <= 0f || FarSeconds < NearSeconds) p.Add("sky: ShardRain NearSeconds must be > 0 and FarSeconds >= NearSeconds");
            if (Slant < -45f || Slant > 45f) p.Add($"sky: ShardRain Slant {Slant} must be in [-45, 45]");
            if (Trail < 0f || Trail > 0.4f) p.Add($"sky: ShardRain Trail {Trail} must be in [0, 0.4]");
            if (LandShare < 0f || LandShare > 1f) p.Add($"sky: ShardRain LandShare {LandShare} must be in [0, 1]");
            if (NearShare < 0f || NearShare > 1f) p.Add($"sky: ShardRain NearShare {NearShare} must be in [0, 1]");
            if (Glint < 0f || Glint > 5f) p.Add($"sky: ShardRain Glint {Glint} must be in [0, 5]");
            if (Lighten < 0f || Lighten > 1f) p.Add($"sky: ShardRain Lighten {Lighten} must be in [0, 1]");
            if (Edge < 0f || Edge > 1f) p.Add($"sky: ShardRain Edge {Edge} must be in [0, 1]");
            SkyDef.ValidateColors(new List<string> { EdgeTint }, "sky: ShardRain EdgeTint", p);
            if (Opacity < 0f || Opacity > 1f) p.Add($"sky: ShardRain Opacity {Opacity} must be in [0, 1]");
            SkyDef.ValidateColors(new List<string> { FarTint }, "sky: ShardRain FarTint", p);
            SkyDef.ValidateColors(Colors, "sky: ShardRain Colors", p);
        }
    }

    /// <summary>GG-T2475: the world map's cloud cover: separate clouds with clear map between them, each a soft puff
    /// with its shadow on the land, drifting slowly across the region. Placed from the world seed and
    /// the region, so the same world shows the same sky. Cosmetic; they sit under the markers and take no taps.</summary>
    public sealed class MapCloudsDef
    {
        public const int MaxCount = 40;
        /// <summary>The most land the clouds may cover at full cover (Count clouds of MaxSize), as a share of a square map.</summary>
        public const float MaxCover = 0.45f;
        /// <summary>Clouds over the map under a fully covered sky (storm, fog); 0 turns them off.</summary>
        public int Count = 12;
        /// <summary>Clouds left under the clearest sky. The weather's cloud cover picks a number between the two.</summary>
        public int MinCount = 3;
        /// <summary>A cloud's width as a share of the map's shorter side.</summary>
        public float MinSize = 0.14f;
        public float MaxSize = 0.26f;
        /// <summary>Opacity 0-1 of the cloud itself.</summary>
        public float Opacity = 0.5f;
        /// <summary>Opacity 0-1 of the shadow it casts on the land.</summary>
        public float ShadowOpacity = 0.28f;
        /// <summary>How far the shadow falls down and right of its cloud, as a share of the map's shorter side.</summary>
        public float ShadowOffset = 0.025f;
        /// <summary>Real seconds the average cloud takes to cross the map on its own (the world clock moves them too);
        /// 0 leaves them to the world clock alone.</summary>
        public float DriftSeconds = 260f;

        public void Validate(List<string> p)
        {
            if (Count < 0 || Count > MaxCount) p.Add($"sky: MapClouds Count {Count} must be in [0, {MaxCount}]");
            if (MinCount < 0 || MinCount > Count) p.Add($"sky: MapClouds MinCount {MinCount} must be in [0, Count]");
            if (MinSize <= 0f || MaxSize < MinSize || MaxSize > 0.6f) p.Add("sky: MapClouds MinSize must be > 0 and MaxSize in [MinSize, 0.6]");
            if (Count * MaxSize * MaxSize * 0.5f > MaxCover)
                p.Add($"sky: MapClouds Count x MaxSize is too much cloud (the map must show between them): Count * MaxSize^2 / 2 must be at most {MaxCover}");
            if (Opacity < 0f || Opacity > 0.85f) p.Add($"sky: MapClouds Opacity {Opacity} must be in [0, 0.85] (the land reads through a cloud)");
            if (ShadowOpacity < 0f || ShadowOpacity > 0.6f) p.Add($"sky: MapClouds ShadowOpacity {ShadowOpacity} must be in [0, 0.6]");
            if (ShadowOffset < 0f || ShadowOffset > MinSize * 0.25f) p.Add($"sky: MapClouds ShadowOffset {ShadowOffset} must be in [0, MinSize / 4]");
            if (DriftSeconds < 0f || (DriftSeconds > 0f && DriftSeconds < 30f)) p.Add($"sky: MapClouds DriftSeconds {DriftSeconds} must be 0 (off) or at least 30 (a slow drift)");
        }
    }

    /// <summary>Fragments of the Somnolith dragged slowly across the sky (cosmetic, not deterministic).</summary>
    public sealed class ShardsDef
    {
        public List<string> Images = new List<string>();
        public int Count = 7;
        /// <summary>Shard width as a share of the screen width.</summary>
        public float MinSize = 0.025f;
        public float MaxSize = 0.07f;
        /// <summary>Seconds the nearest (largest) shard takes to cross the screen; smaller ones are slower.</summary>
        public float CrossSeconds = 90f;
        /// <summary>Degrees per second a shard turns at most.</summary>
        public float Spin = 4f;
        public float Opacity = 0.9f;
    }

    /// <summary>The gentle idle drift that gives the layers depth: the foreground sways by Amplitude (a share of the
    /// screen width) over Seconds; farther layers move less.</summary>
    public sealed class ParallaxDef
    {
        public float Amplitude = 0.012f;
        public float Seconds = 36f;

        /// <summary>GG-T681: each stage layer's depth, the share of the foreground's movement it makes (0 = fixed at
        /// infinity, 1 = moves with the foreground). Shards spread between ShardsFar and ShardsNear by their size.</summary>
        public StageDepthsDef Depths = new StageDepthsDef();

        /// <summary>GG-T682: the most a depth-1 layer moves for a full device tilt, as a share of the screen's width (up
        /// and down by the same number of pixels).</summary>
        public float TiltAmplitude = 0.018f;
        /// <summary>Degrees of tilt away from the held pose that reach the full TiltAmplitude (clamped beyond).</summary>
        public float TiltDegrees = 14f;
        /// <summary>Low-pass time constant (seconds) on the accelerometer, so the stage glides instead of jittering.</summary>
        public float TiltSmoothSeconds = 0.35f;
        /// <summary>Time constant (seconds) of the slow drift that re-centres the stage on however the device is held.</summary>
        public float TiltRecenterSeconds = 6f;
    }

    /// <summary>GG-T681: the layered stage's depths (see <see cref="ParallaxDef.Depths"/>).</summary>
    public sealed class StageDepthsDef
    {
        public float Sky = 0.12f;
        public float Moon = 0.18f;
        public float Somnolith = 0.3f;
        public float ShardsFar = 0.4f;
        public float ShardsNear = 0.8f;
        public float Foreground = 1f;
    }

    /// <summary>GG-T2469 (BIBLE 25.9.1): the road going by behind the Camp hub. A theme's plates are listed far to near;
    /// each is one image, 4096x2048, whose left and right edges match, under Resources/Roads. The plates slide left
    /// while the party is on the road and hold still when it is camped or Reduce Motion is on.</summary>
    public sealed class RoadDef
    {
        public const int MaxPlates = 3;
        /// <summary>Every plate's Resources key starts with this (not Backgrounds/, which holds 1:2 portraits only).</summary>
        public const string Folder = "Roads/";
        /// <summary>How many <see cref="PlaceholderColors"/> the stand-in plates need: sky top, sky bottom, far hills,
        /// middle hills, near hills, the stand-in mark (stripes and post caps).</summary>
        public const int PlaceholderColorCount = 6;

        /// <summary>Per campaign theme id; a theme with no entry uses its base theme's (<see cref="Backdrops.BaseTheme"/>), and
        /// one with neither has no scrolling road.</summary>
        public Dictionary<string, RoadThemeDef> Themes = new Dictionary<string, RoadThemeDef>();
        public RoadBumpDef Bump = new RoadBumpDef();
        /// <summary>GG-T2477: the ride between jolts: the road's own roughness and the wagon's sway.</summary>
        public RoadRideDef Ride = new RoadRideDef();
        /// <summary>GG-T2724: where a road plate's sky ends, as a share of the screen's height from the top: the Somnolith hangs
        /// in the sky above it.</summary>
        public float SkyBottom = 0.4f;
        public List<string> PlaceholderColors = new List<string> { "#8FA8C8", "#D8C9A8", "#6F8A6A", "#4F6B4C", "#33492F", "#E0389A" };

        public RoadThemeDef For(string theme)
        {
            if (string.IsNullOrEmpty(theme) || Themes == null) return null;
            string baseTheme = Backdrops.BaseTheme(theme);
            RoadThemeDef fallback = null;
            foreach (var kv in Themes)
            {
                if (string.Equals(kv.Key, theme, StringComparison.OrdinalIgnoreCase)) return kv.Value;
                if (string.Equals(kv.Key, baseTheme, StringComparison.OrdinalIgnoreCase)) fallback = kv.Value;
            }
            return fallback;
        }

        public void Validate(ContentDb db, List<string> p)
        {
            SkyDef.ValidateColors(PlaceholderColors, "sky: Road PlaceholderColors", p);
            if (PlaceholderColors != null && PlaceholderColors.Count != PlaceholderColorCount)
                p.Add($"sky: Road PlaceholderColors needs exactly {PlaceholderColorCount} colours");
            var b = Bump;
            if (b == null) p.Add("sky: Road Bump is null");
            else
            {
                if (b.Height < 0f || b.Height > 0.02f) p.Add($"sky: Road Bump Height {b.Height} must be in [0, 0.02] (0 turns it off)");
                if (b.MinSeconds < 1f || b.MaxSeconds <= b.MinSeconds) p.Add("sky: Road Bump MinSeconds must be at least 1 and MaxSeconds larger (never a fixed beat)");
                if (b.RiseSeconds <= 0f || b.SettleSeconds <= 0f || b.RiseSeconds + b.SettleSeconds >= b.MinSeconds)
                    p.Add("sky: Road Bump RiseSeconds and SettleSeconds must be > 0 and together shorter than MinSeconds");
                if (b.Overshoot < 0f || b.Overshoot > 1f) p.Add($"sky: Road Bump Overshoot {b.Overshoot} must be in [0, 1]");
                if (b.FarShare < 0f || b.FarShare > 1f) p.Add($"sky: Road Bump FarShare {b.FarShare} must be in [0, 1]");
                if (b.MinShare <= 0f || b.MinShare > 1f) p.Add($"sky: Road Bump MinShare {b.MinShare} must be in (0, 1]");
                if (b.Skew < 1f || b.Skew > 6f) p.Add($"sky: Road Bump Skew {b.Skew} must be in [1, 6]");
                if (b.SoundShare < 0f || b.SoundShare > 1f) p.Add($"sky: Road Bump SoundShare {b.SoundShare} must be in [0, 1]");
            }
            var r = Ride;
            if (r == null) p.Add("sky: Road Ride is null");
            else
            {
                if (r.Roughness < 0f || r.Roughness > 0.01f) p.Add($"sky: Road Ride Roughness {r.Roughness} must be in [0, 0.01] (0 turns the constant bumping off)");
                if (r.SwayDegrees < 0f || r.SwayDegrees > 1.5f) p.Add($"sky: Road Ride SwayDegrees {r.SwayDegrees} must be in [0, 1.5] (0 turns the sway off)");
                if (r.BaseHz < 0.1f || r.BaseHz > 4f) p.Add($"sky: Road Ride BaseHz {r.BaseHz} must be in [0.1, 4]");
                if (r.Octaves < 1 || r.Octaves > 6) p.Add($"sky: Road Ride Octaves {r.Octaves} must be in [1, 6]");
                if (r.SpringHz < 0.5f || r.SpringHz > 8f) p.Add($"sky: Road Ride SpringHz {r.SpringHz} must be in [0.5, 8]");
                if (r.Damping < 0.05f || r.Damping > 1f) p.Add($"sky: Road Ride Damping {r.Damping} must be in [0.05, 1]");
                if (r.JoltSway < 0f || r.JoltSway > 3f) p.Add($"sky: Road Ride JoltSway {r.JoltSway} must be in [0, 3]");
                if (r.SlopeDegrees < 0f || r.SlopeDegrees > 5f) p.Add($"sky: Road Ride SlopeDegrees {r.SlopeDegrees} must be in [0, 5] (0 turns hills off)");
                if (r.SlopeSeconds < 3f) p.Add($"sky: Road Ride SlopeSeconds {r.SlopeSeconds} must be at least 3");
                if (r.SlopePace < 0f || r.SlopePace > 0.6f) p.Add($"sky: Road Ride SlopePace {r.SlopePace} must be in [0, 0.6]");
                if (r.SlopeLevel < 0f || r.SlopeLevel > 0.9f) p.Add($"sky: Road Ride SlopeLevel {r.SlopeLevel} must be in [0, 0.9]");
            }
            if (Themes == null) return;
            foreach (var kv in Themes)
            {
                string w = $"sky: Road theme '{kv.Key}'";
                if (!db.Campaign.Themes.Exists(t => string.Equals(t.Id, kv.Key, StringComparison.OrdinalIgnoreCase)))
                    p.Add($"{w} is not a campaign theme");
                var plates = kv.Value?.Plates;
                if (plates == null || plates.Count == 0 || plates.Count > MaxPlates) { p.Add($"{w} needs 1 to {MaxPlates} Plates, far to near"); continue; }
                if (kv.Value.PlaceholderColors != null) // GG-T2613: the region's own stand-in tint
                {
                    SkyDef.ValidateColors(kv.Value.PlaceholderColors, $"{w} PlaceholderColors", p);
                    if (kv.Value.PlaceholderColors.Count != PlaceholderColorCount) p.Add($"{w} PlaceholderColors needs exactly {PlaceholderColorCount} colours");
                }
                float last = 0f;
                foreach (var pl in plates)
                {
                    string img = pl?.Image ?? "";
                    int n = img.Length;
                    // GG-T2613: the name after the folder is lower case (the folder itself is "Roads/", capital R).
                    string stem = img.Length > Folder.Length ? img.Substring(Folder.Length) : "";
                    bool named = img.StartsWith(Folder, StringComparison.Ordinal) && n > Folder.Length + 3 && img[n - 3] == '-'
                        && char.IsDigit(img[n - 2]) && char.IsDigit(img[n - 1]) && stem == stem.ToLowerInvariant();
                    if (!named) p.Add($"{w} plate Image '{img}' must be {Folder}<words>-<two digits>, lower case, no extension");
                    float speed = pl?.Speed ?? 0f;
                    if (speed <= 0f || speed > 1f) p.Add($"{w} plate '{img}' Speed {speed} must be in (0, 1] screen heights a second");
                    if (speed < last) p.Add($"{w} plate '{img}' is slower than the plate behind it (list plates far to near)");
                    last = speed;
                }
            }
        }
    }

    /// <summary>One theme's road plates, far to near (the first is the opaque back plate; nearer ones have alpha).</summary>
    public sealed class RoadThemeDef
    {
        /// <summary>True while the theme has no art: with none of its plate files present, code-painted stand-in plates
        /// are shown in their place while the party is on the road. Real art, once present, is always used.</summary>
        public bool Placeholder;
        public List<RoadPlateDef> Plates = new List<RoadPlateDef>();
        /// <summary>GG-T2613: this region's stand-in tint (the same six slots as <see cref="RoadDef.PlaceholderColors"/>), so
        /// each region reads as its own land before its art exists; null uses the road-wide colours.</summary>
        public List<string> PlaceholderColors;
    }

    public sealed class RoadPlateDef
    {
        /// <summary>Resources key, e.g. Roads/tithe-moors-far-00.</summary>
        public string Image;
        /// <summary>How fast the plate slides, in screen heights a second (a plate is two screen heights wide).</summary>
        public float Speed;
    }

    /// <summary>GG-T2469 (owner: "a little bump in every once in a while like a wheel running over a rock"): the jolt the
    /// moving road takes at random moments.</summary>
    public sealed class RoadRideDef
    {
        /// <summary>How far the constant small bumping moves the road at its largest, as a share of the screen's height.</summary>
        public float Roughness = 0.0025f;
        /// <summary>The wagon's largest lean from the road alone, degrees either way about the screen's centre.</summary>
        public float SwayDegrees = 0.35f;
        /// <summary>The road profile's longest undulation, cycles per second of travel; each octave above it is twice as
        /// fast and half as high (a 1/f amplitude fall-off, the measured shape of a worn road).</summary>
        public float BaseHz = 0.7f;
        public int Octaves = 4;
        /// <summary>The wagon body on its springs: how fast it answers the road (its natural frequency), and how quickly
        /// it stops bouncing (damping ratio; 1 never overshoots).</summary>
        public float SpringHz = 2.2f;
        public float Damping = 0.35f;
        /// <summary>How hard a jolt tips the wagon to one side, as a multiple of SwayDegrees (the rock is under one wheel).</summary>
        public float JoltSway = 1.5f;
        /// <summary>GG-T2479: the lie of the land. The road tips at most this many degrees either way (up a hill, down
        /// one); 0 turns hills off.</summary>
        public float SlopeDegrees = 2.5f;
        /// <summary>About how long one stretch (a climb, a level, a descent) lasts, seconds.</summary>
        public float SlopeSeconds = 12f;
        /// <summary>How much of the way is level ground, 0..0.9: the slope profile reads as flat until it passes this.</summary>
        public float SlopeLevel = 0.3f;
        /// <summary>GG-T2529: how much the hills change the pace, 0..0.6: at the steepest climb the road goes by this share
        /// slower, at the steepest descent this share faster. 0 keeps a steady pace.</summary>
        public float SlopePace = 0.25f;
    }

    public sealed class RoadBumpDef
    {
        /// <summary>Shortest and longest wait between jolts, seconds; each wait is a fresh random pick between them.</summary>
        public float MinSeconds = 6f;
        public float MaxSeconds = 14f;
        /// <summary>How far up the nearest plate jolts, as a share of the screen's height.</summary>
        public float Height = 0.004f;
        public float RiseSeconds = 0.07f;
        public float SettleSeconds = 0.25f;
        /// <summary>How far past level it dips while settling, as a share of Height.</summary>
        public float Overshoot = 0.25f;
        /// <summary>The share of the jolt the farthest plate takes (the nearest takes all of it).</summary>
        public float FarShare = 0.4f;
        /// <summary>GG-T2478: every jolt has its own size, MinShare..1 of Height: MinShare + (1 - MinShare) * u^Skew for
        /// a random u in 0..1. A Skew above 1 makes most jolts small and the full one rare (at 2.5, half of them are
        /// under a fifth of the way from the smallest to the largest); 1 spreads them evenly.</summary>
        public float MinShare = 0.15f;
        public float Skew = 2.5f;
        /// <summary>Only a jolt at least this share of Height raises the bump sound.</summary>
        public float SoundShare = 0.45f;
    }

    /// <summary>One backdrop's split (tools/set_pieces.py): whether it has a sky layer and how far down it reaches.</summary>
    public sealed class BackdropLayerDef
    {
        public bool Sky;
        /// <summary>How far down the image (0-1) the sky reaches.</summary>
        public float SkyBottom;
        /// <summary>GG-T3856: how far down the image (0-1) the land begins, the skyline things walk on; 0 = not known (SkyBottom is used).</summary>
        public float Ground;
        public float SkyShare;
        /// <summary>Share of the frame the split dropped as painted moons/planets/floating rocks.</summary>
        public float Removed;
        /// <summary>Why a backdrop stays flat ("interior", a reject reason).</summary>
        public string Why;
    }
}
