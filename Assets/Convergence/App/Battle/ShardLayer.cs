using System.Collections.Generic;
using Convergence.Core;
using Convergence.Core.Battle;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3112 (BIBLE §14.26): the Somnolith shards on the board, one <see cref="ShardView"/> per shard over the units.
    /// <see cref="Sync"/> matches the battle state; the playback (<c>BattleScreen.Shards</c>) animates the telegraph, fall,
    /// strike and dissolve on the same views. A landed shard's crystal is its <see cref="ShardRig"/> sculpture.
    /// </summary>
    public sealed class ShardLayer : VisualElement
    {
        private readonly Dictionary<int, ShardView> views = new Dictionary<int, ShardView>();
        private readonly int[] owner = new int[ShardRig.Slots];

        public ShardLayer()
        {
            name = "shards";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0;
            for (int i = 0; i < owner.Length; i++) owner[i] = -1;
        }

        public ShardView Get(int id) => views.TryGetValue(id, out var v) ? v : null;

        /// <summary>The view for shard <paramref name="id"/>, made (as a telegraph) when there is none, or made again when
        /// it has no rig slot (it found both taken) and one is free now.</summary>
        public ShardView Ensure(int id, Coord at, int seed)
        {
            if (views.TryGetValue(id, out var v))
            {
                if (v.Slot >= 0 || System.Array.IndexOf(owner, -1) < 0) return v;
                Remove(id);
            }
            int slot = System.Array.IndexOf(owner, -1);
            if (slot >= 0) owner[slot] = id;
            v = new ShardView(id, at, seed, slot);
            views[id] = v;
            Add(v);
            return v;
        }

        public void Remove(int id)
        {
            if (!views.TryGetValue(id, out var v)) return;
            views.Remove(id);
            if (v.Slot >= 0 && owner[v.Slot] == id) { owner[v.Slot] = -1; ShardRig.Hide(v.Slot); }
            v.RemoveFromHierarchy();
        }

        /// <summary>Every shard of <paramref name="s"/> drawn as it stands, and every other view removed (its rig slot freed).
        /// A sync never lands inside a playback beat (they play one at a time), so a view still <see cref="ShardView.Busy"/>
        /// here is a beat that was cut off: it is released, never left holding its slot (GG-T3125). A shard with a unit on
        /// it lets the tap through to the unit. A shard in <paramref name="ending"/> is gone from the state but its expiry
        /// or shatter has yet to play: its view stays for that beat to end it (GG-T3143).</summary>
        public void Sync(BattleState s, ICollection<int> ending)
        {
            var live = new HashSet<int>();
            foreach (var sh in s.Shards)
            {
                live.Add(sh.Id);
                var v = Ensure(sh.Id, sh.At, sh.Seed);
                v.Busy = false;
                v.Place(sh.At);
                v.SetKind(sh.Magic, sh.Charges);
                if (sh.Landed) v.SetLanded(sh.TurnsLeft); else v.SetTelegraph();
                v.pickingMode = s.UnitAt(sh.At) == null ? PickingMode.Position : PickingMode.Ignore;
            }
            foreach (var id in new List<int>(views.Keys))
                if (!live.Contains(id) && !ending.Contains(id)) Remove(id);
        }
    }

    /// <summary>
    /// GG-T3112: one shard on its tile: the telegraph (a shadow and a crack of light), then the crystal sculpture with an
    /// under-glow that pulses faster as its turns run out. Tapping it explains it (the shard, or "a shard falls here").
    /// A magic shard (GG-T3125) burns deeper and brighter, one fragment orbiting it for each charge it has left.
    /// </summary>
    public sealed class ShardView : VisualElement
    {
        private const float Tile = BoardView.Tile;
        /// <summary>The crystal element: one rig slot's 1x2 half; the sculpture fills 91% of its height. A monolith: its
        /// visible part stands nearly two tiles tall, well over a unit, its core still inside its own tile.</summary>
        public const float CrystalH = Tile * 2.9f, CrystalW = CrystalH * 0.5f;
        /// <summary>The tile's ground line, where the crystal pierces it, and how deep it is buried: about 30% of the
        /// sculpture is hidden below the line, so it reads as driven into the ground rather than standing on it.</summary>
        public const float Ground = Tile * 0.76f, Buried = CrystalH * 0.91f * 0.3f;
        /// <summary>The crystal's heart above the tile's top, where a Shard Strike's light leaves it.</summary>
        public const float Heart = Ground - (CrystalH * 0.91f - Buried) * 0.5f;
        /// <summary>The crater element, centred on the entry point; its texture is <see cref="ShardCrater.W"/> wide, 2:1.</summary>
        private const float CraterW = Tile * 1.3f, CraterH = CraterW * 0.5f;
        /// <summary>How far above the tile the fall may start; the ground clip reaches that high.</summary>
        private const float Sky = Tile * 12f;
        private const int Motes = 6;
        /// <summary>A magic shard's light (its under-glow, telegraph and Shard Combo beams).</summary>
        public static readonly Color MagicLight = new Color(0.62f, 0.48f, 1f);

        public readonly int Id, Seed, Slot;
        public readonly VisualElement Shadow, Crack, Crystal;
        private readonly VisualElement clip, crackCore, glow, crater, seams, collar;
        private readonly VisualElement[] motes = new VisualElement[Motes];
        public Coord At { get; private set; }
        public bool Landed { get; private set; }
        public int TurnsLeft { get; private set; }
        public bool Magic { get; private set; }
        public int Charges { get; private set; }
        /// <summary>A playback beat is animating this view; <see cref="ShardLayer.Sync"/> leaves it alone.</summary>
        public bool Busy;
        private readonly bool hasCrystal;

        public ShardView(int id, Coord at, int seed, int slot)
        {
            Id = id; Seed = seed; Slot = slot;
            name = "shard-" + id;
            style.position = Position.Absolute;
            style.width = style.height = Tile;
            style.overflow = Overflow.Visible;

            Shadow = Piece("shadow", Tile * 0.86f, Tile * 0.32f, Tile * 0.07f, Tile * 0.63f);
            Shadow.style.backgroundColor = new Color(0f, 0f, 0f, 0.5f);
            Round(Shadow);

            Crack = Piece("crack", Tile, Tile, 0f, 0f);
            var rng = new System.Random(seed);
            int lines = 5 + rng.Next(3);
            for (int i = 0; i < lines; i++)
            {
                float len = Tile * (0.26f + (float)rng.NextDouble() * 0.22f);
                var l = new VisualElement { pickingMode = PickingMode.Ignore };
                l.style.position = Position.Absolute;
                l.style.width = len;
                l.style.height = i % 2 == 0 ? 6f : 3.5f;
                l.style.left = Tile * 0.5f;
                l.style.top = Tile * 0.79f;
                l.style.backgroundColor = i % 3 == 0 ? Palette.White : SomnolithRig.ManaBlue;
                l.style.transformOrigin = new TransformOrigin(0, Length.Percent(50));
                // Flattened to the ground: angles spread round the circle, squashed by the tile's perspective.
                float a = i * 360f / lines + (float)rng.NextDouble() * 30f;
                float y = Mathf.Sin(a * Mathf.Deg2Rad) * 0.45f, x = Mathf.Cos(a * Mathf.Deg2Rad);
                l.style.rotate = new Rotate(Mathf.Atan2(y, x) * Mathf.Rad2Deg);
                l.style.scale = new Scale(new Vector2(Mathf.Sqrt(x * x + y * y), 1f));
                Crack.Add(l);
            }
            crackCore = Piece("crack-core", Tile * 0.6f, Tile * 0.3f, Tile * 0.2f, Tile * 0.64f);
            crackCore.style.backgroundImage = new StyleBackground(Art.Glow);
            crackCore.style.unityBackgroundImageTintColor = Palette.White;
            Crack.Add(crackCore);

            // Under the dirt, the crystal's light: it only shows where it spills out round the crater's broken rim.
            glow = Piece("glow", Tile * 1.6f, Tile * 0.8f, -Tile * 0.3f, Ground - Tile * 0.4f);
            glow.style.backgroundImage = new StyleBackground(Art.Glow);
            glow.style.unityBackgroundImageTintColor = SomnolithRig.ManaBlue;
            // The crater (ShardCrater, seeded): scorched dirt, a raised broken lip and rubble, then its glowing seams.
            var tex = ShardCrater.For(seed);
            crater = Piece("crater", CraterW, CraterH, (Tile - CraterW) * 0.5f, Ground - CraterH * 0.5f);
            crater.style.backgroundImage = new StyleBackground(tex[0]);
            seams = Piece("crater-seams", CraterW, CraterH, (Tile - CraterW) * 0.5f, Ground - CraterH * 0.5f);
            seams.style.backgroundImage = new StyleBackground(tex[1]);

            // The crystal sits in a clip that ends at the ground line: whole in the air, its buried part hidden below.
            clip = Piece("ground-clip", Tile * 2f, Sky + Ground, -Tile * 0.5f, -Sky);
            clip.style.overflow = Overflow.Hidden;
            Crystal = new VisualElement { name = "crystal", pickingMode = PickingMode.Ignore };
            Crystal.style.position = Position.Absolute;
            Crystal.style.width = CrystalW; Crystal.style.height = CrystalH;
            Crystal.style.left = Tile * 0.5f + (Tile - CrystalW) * 0.5f;
            Crystal.style.top = Sky + Ground + Buried - CrystalH * 0.91f; // the sculpture's base is 91% down its slot
            clip.Add(Crystal);
            // Rubble heaped over the entry, so the ground line never reads as a straight cut through the crystal.
            collar = Piece("crater-collar", CraterW, CraterH, (Tile - CraterW) * 0.5f, Ground - CraterH * 0.5f);
            collar.style.backgroundImage = new StyleBackground(tex[2]);
            for (int i = 0; i < Motes; i++)
            {
                var m = motes[i] = Piece("dust", 22f, 22f, 0f, 0f);
                m.style.backgroundImage = new StyleBackground(Art.Glow);
                m.style.unityBackgroundImageTintColor = new Color(0.8f, 0.76f, 0.7f);
                m.style.opacity = 0f;
            }
            hasCrystal = slot >= 0 && ShardRig.Attach(Crystal, slot);
            if (hasCrystal) ShardRig.Show(slot, seed);

            Ui.TapTip(this, () =>
            {
                var term = GameApp.I?.Content?.TryTerm(Landed ? "somnolith_shard" : "shard_telegraph");
                return Landed ? Ui.WithLive(term, Magic ? $"Party turns left: {TurnsLeft}. Combos left: {Charges}." : $"Party turns left: {TurnsLeft}.") : term;
            });
            Place(at);
            SetTelegraph();
            schedule.Execute(Tick).Every(33);
        }

        private VisualElement Piece(string n, float w, float h, float left, float top)
        {
            var e = new VisualElement { name = n, pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            e.style.width = w; e.style.height = h; e.style.left = left; e.style.top = top;
            Add(e);
            return e;
        }

        private static void Round(VisualElement e)
        {
            var r = Length.Percent(50);
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
        }

        public void Place(Coord at)
        {
            At = at;
            var p = BoardView.PosOf(at);
            style.left = p.x; style.top = p.y;
            Crystal.style.left = Tile * 0.5f + (Tile - CrystalW) * 0.5f + Inset(at);
        }

        /// <summary>GG-T3145: how far the crystal leans in from an edge column so the sculpture, wider than its tile, stays
        /// on the board (its slot's outer side flush with the tile's).</summary>
        public static float Inset(Coord at) =>
            at.X == 0 ? (CrystalW - Tile) * 0.5f : at.X == BattleConfig.Cols - 1 ? -(CrystalW - Tile) * 0.5f : 0f;

        /// <summary>GG-T3125: a common shard, or a magic one with <paramref name="charges"/> Shard Combos left: its light
        /// turns violet, its crystal deeper, and a fragment orbits it for each charge.</summary>
        public void SetKind(bool magic, int charges)
        {
            Magic = magic;
            Charges = charges;
            glow.style.unityBackgroundImageTintColor = magic ? MagicLight : SomnolithRig.ManaBlue;
            crackCore.style.unityBackgroundImageTintColor = magic ? MagicLight : Palette.White;
            if (hasCrystal) ShardRig.Kind(Slot, magic, charges);
        }

        /// <summary>The light a Shard Combo's beams and mana stream carry.</summary>
        public Color Light => Magic ? MagicLight : new Color(0.72f, 0.86f, 1f);

        /// <summary>A magic shard's inner light burns stronger.</summary>
        private float Lit(float glowStrength) => Magic ? glowStrength * 1.15f : glowStrength;

        public void SetTelegraph()
        {
            Landed = false;
            Shadow.style.display = Crack.style.display = DisplayStyle.Flex;
            ShowCrater(false);
            Crystal.style.display = DisplayStyle.None;
            Shadow.style.opacity = 1f;
            Shadow.style.scale = new Scale(Vector2.one);
            Crystal.style.translate = new Translate(0, 0);
            Crystal.style.opacity = 1f;
        }

        /// <summary>Embedded, <paramref name="turnsLeft"/> party turns to go: the sculpture breathes faster as they run out.</summary>
        public void SetLanded(int turnsLeft)
        {
            Landed = true;
            TurnsLeft = turnsLeft;
            Shadow.style.display = Crack.style.display = DisplayStyle.None;
            ShowCrater(true);
            Crystal.style.display = hasCrystal ? DisplayStyle.Flex : DisplayStyle.None;
            Crystal.style.scale = new Scale(Vector2.one);
            if (hasCrystal) ShardRig.Look(Slot, Lit(Urgent ? 1.6f : 1.1f), BreathsPerSecond, 0f);
        }

        /// <summary>Shows the falling crystal (and the shadow under it) for the fall beat.</summary>
        public void SetFalling()
        {
            Busy = true;
            Shadow.style.display = Crack.style.display = DisplayStyle.Flex;
            ShowCrater(false);
            foreach (var m in motes) m.style.opacity = 0f;
            Crystal.style.display = hasCrystal ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasCrystal) ShardRig.Look(Slot, Lit(2.2f), 1.5f, 0f);
        }

        private void ShowCrater(bool on)
        {
            var d = on ? DisplayStyle.Flex : DisplayStyle.None;
            glow.style.display = crater.style.display = seams.style.display = collar.style.display = d;
        }

        /// <summary>The impact's crater bursting open (<paramref name="k"/> 0..1): the ground thrown out to its size, the
        /// seams blazing before they settle into the breathing glow.</summary>
        public void Erupt(float k)
        {
            var sc = new Scale(Vector2.one * Mathf.Lerp(0.4f, 1f, Tween.EaseOut(k)));
            crater.style.scale = seams.style.scale = collar.style.scale = sc;
            seams.style.opacity = 1f;
            glow.style.opacity = Mathf.Lerp(1f, 0.6f, k);
        }

        /// <summary>A Shard Combo's flare (<paramref name="k"/> 0..1): the inner light swells to a blaze and settles back,
        /// the crystal swelling a little (not under Reduce Motion) and the light round the rim surging with it.</summary>
        public void Flare(float k, bool calm)
        {
            float f = Mathf.Sin(k * Mathf.PI);
            if (hasCrystal) ShardRig.Look(Slot, Lit(Mathf.Lerp(Urgent ? 1.6f : 1.1f, 3f, f)), BreathsPerSecond, 0f);
            Crystal.style.scale = new Scale(Vector2.one * (calm ? 1f : 1f + 0.07f * f));
            glow.style.opacity = Mathf.Lerp(0.6f, 1f, f);
            glow.style.scale = new Scale(Vector2.one * (calm ? 1f : 1f + 0.6f * f));
            seams.style.opacity = Mathf.Lerp(0.7f, 1f, f);
        }

        /// <summary>How far the sculpture has dissolved (0 whole, 1 gone), for the expiry and the shatter.</summary>
        public void Dissolve(float k)
        {
            if (hasCrystal) ShardRig.Look(Slot, Lit(1.4f + k * 2f), 2f, k);
            else Crystal.style.opacity = 1f - k;
            glow.style.opacity = seams.style.opacity = 1f - k;
        }

        private bool Urgent => TurnsLeft <= 1;
        private float BreathsPerSecond => TurnsLeft >= 3 ? 0.35f : TurnsLeft == 2 ? 0.8f : 1.6f;

        private void Tick()
        {
            float now = Time.unscaledTime;
            bool calm = Tween.Calm;
            if (!Landed)
            {
                // The crack of light flickers like something trying to come through.
                Crack.style.opacity = calm ? 0.9f : 0.55f + 0.45f * Mathf.PerlinNoise(now * 3f, Seed * 0.01f);
                return;
            }
            if (Busy) return;
            // A little dust keeps drifting off the crystal while it is embedded.
            for (int i = 0; i < Motes; i++)
            {
                var m = motes[i];
                if (calm) { m.style.opacity = 0f; continue; }
                float k = Mathf.Repeat(now / 2.6f + i / (float)Motes + Seed * 0.13f, 1f);
                float x = Tile * 0.5f + Mathf.Sin((i * 1.7f + k * 2.2f) * 2f) * Tile * 0.22f;
                m.style.left = x - 11f;
                m.style.top = Ground - Tile * 0.1f - k * Tile * 0.7f;
                m.style.scale = new Scale(Vector2.one * (0.6f + k * 1.2f));
                m.style.opacity = Mathf.Sin(k * Mathf.PI) * 0.45f;
            }
            float wave = calm ? 0.5f : 0.5f + 0.5f * Mathf.Sin(now * BreathsPerSecond * Mathf.PI * 2f);
            glow.style.opacity = (Urgent ? 0.55f : 0.35f) + (Urgent ? 0.45f : 0.3f) * wave;
            glow.style.scale = new Scale(Vector2.one * (0.9f + 0.15f * wave));
            seams.style.opacity = (Urgent ? 0.6f : 0.45f) + (Urgent ? 0.4f : 0.35f) * wave;
        }
    }

    /// <summary>
    /// GG-T3119 (BIBLE §14.26): a shard's crater, baked once per seed: [0] the broken ground (a scorched bowl, its far
    /// wall catching the light, a raised and torn lip, ejecta streaks and rubble), [1] the seams the crystal's light
    /// spills up through (drawn over the dirt and pulsed with the shard), [2] the rubble heaped over the entry point,
    /// drawn over the crystal. 2:1, the ellipse foreshortened by the board's tilt. A few seeds are kept.
    /// </summary>
    public static class ShardCrater
    {
        public const int W = 256, H = 128;
        private const int Keep = 8;
        private const float Rx = W * 0.5f / 1.35f, Ry = Rx * 0.42f;
        private static readonly Dictionary<int, Texture2D[]> cache = new Dictionary<int, Texture2D[]>();
        private static readonly Queue<int> order = new Queue<int>();

        public static Texture2D[] For(int seed)
        {
            if (cache.TryGetValue(seed, out var t)) return t;
            if (order.Count >= Keep && cache.Remove(order.Dequeue(), out var old))
                foreach (var o in old) Object.Destroy(o);
            t = Bake(seed);
            cache[seed] = t;
            order.Enqueue(seed);
            return t;
        }

        private static Texture2D[] Bake(int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            float s1 = R() * 100f, s2 = R() * 100f, s3 = R() * 100f;
            var dirt = new Color[W * H];
            var seam = new float[W * H];
            var pile = new Color[W * H];

            // The seams: jagged cracks from the entry out past the lip, some forking, tapering as they go.
            int cracks = 6 + rng.Next(3);
            for (int c = 0; c < cracks; c++)
            {
                float a = (c + R() * 0.6f) * Mathf.PI * 2f / cracks;
                Crack(seam, rng, 0.35f, a, 0.9f + R() * 0.45f, 3.2f, 1);
            }

            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = (x + 0.5f - W * 0.5f) / Rx, dy = (y + 0.5f - H * 0.5f) / Ry; // dy grows down the screen
                    float th = Mathf.Atan2(dy, dx);
                    float edge = 1f + 0.22f * (Mathf.PerlinNoise(s1 + Mathf.Cos(th) * 1.6f, s2 + Mathf.Sin(th) * 1.6f) - 0.5f)
                                    + 0.08f * (Mathf.PerlinNoise(s2 + Mathf.Cos(th) * 6f, s3 + Mathf.Sin(th) * 6f) - 0.5f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / edge;
                    float n = Mathf.PerlinNoise(s3 + x * 0.11f, s1 + y * 0.2f);
                    float n2 = Mathf.PerlinNoise(s1 + x * 0.035f, s2 + y * 0.07f);
                    Color col; float alpha;
                    if (r < 0.62f)
                    {
                        // The bowl: scorched near-black, deepest at the entry; its far wall faces us and catches the light.
                        float depth = 1f - r / 0.62f;
                        col = Mix(new Color(0.08f, 0.06f, 0.05f), new Color(0.13f, 0.1f, 0.08f), n);
                        float wall = Mathf.SmoothStep(0.3f, 0.62f, r) * (dy < 0f ? 1f : 0.25f);
                        col = Mix(col, new Color(0.27f, 0.2f, 0.15f), wall * (0.5f + 0.5f * n2));
                        col *= Mathf.Lerp(1f, 0.45f, depth * depth);
                        alpha = 1f;
                    }
                    else if (r < 0.88f)
                    {
                        // The lip: earth thrown up and torn, lit along its crest, shadowed on its outer foot.
                        float t = (r - 0.62f) / 0.26f, crest = Mathf.Sin(t * Mathf.PI);
                        col = Mix(new Color(0.14f, 0.1f, 0.08f), new Color(0.45f, 0.36f, 0.27f), crest * (0.45f + 0.55f * n) * (dy < 0f ? 0.8f : 1f));
                        if (t > 0.8f) col *= 0.7f;
                        alpha = 1f;
                    }
                    else if (r < 1.35f)
                    {
                        // Ejecta: dirt sprayed out in streaks, thinning to nothing.
                        float t = (r - 0.88f) / 0.47f;
                        float ray = Mathf.PerlinNoise(s2 + th * 4.5f, s3);
                        alpha = Mathf.Pow(1f - t, 1.6f) * Mathf.Clamp01(0.3f + 1.1f * ray) * (0.6f + 0.4f * n2);
                        col = Mix(new Color(0.12f, 0.09f, 0.07f), new Color(0.24f, 0.18f, 0.13f), n);
                    }
                    else { col = Color.clear; alpha = 0f; }
                    int i = (H - 1 - y) * W + x; // texture rows run bottom-up
                    float sm = seam[i];
                    col *= 1f - 0.55f * Mathf.Clamp01(sm * 2.5f); // charred either side of a seam
                    col.a = alpha;
                    dirt[i] = col;
                }

            // Rubble round the lip and out on the ground, a few of them glinting splinters of the crystal.
            int chunks = 18 + rng.Next(6);
            for (int c = 0; c < chunks; c++)
            {
                float a = R() * Mathf.PI * 2f, rr = 0.78f + R() * 0.55f;
                Chunk(dirt, a, rr, 2.5f + R() * 4f, rng, c % 6 == 0);
            }
            // The heap over the entry: chunks along the ground line across the crystal's width, under a band of dust.
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = (x + 0.5f - W * 0.5f) / Rx, dy = (y + 0.5f - H * 0.5f) / Ry;
                    float band = Mathf.Clamp01(1f - Mathf.Abs(dy - 0.04f) / 0.16f) * Mathf.Clamp01((0.78f - Mathf.Abs(dx)) / 0.12f);
                    float n = Mathf.PerlinNoise(s1 + x * 0.15f, s3 + y * 0.3f);
                    var col = Mix(new Color(0.07f, 0.055f, 0.045f), new Color(0.16f, 0.12f, 0.09f), n);
                    col.a = Mathf.Clamp01(band * (0.7f + 0.6f * n));
                    pile[(H - 1 - y) * W + x] = col;
                }
            int heap = 14 + rng.Next(5);
            for (int c = 0; c < heap; c++)
            {
                float u = (c + R()) / heap * 1.4f - 0.7f;
                Chunk(pile, 0f, 0f, 3f + R() * 4.5f, rng, c % 5 == 2, u, 0.02f + R() * 0.12f);
            }

            var glowCol = new Color[W * H];
            var blue = SomnolithRig.ManaBlue;
            for (int i = 0; i < glowCol.Length; i++)
            {
                float v = seam[i];
                var c = Mix(blue, Color.white, Mathf.Clamp01((v - 0.6f) * 2.5f));
                c.a = Mathf.Clamp01(v);
                glowCol[i] = c;
            }
            return new[] { Tex(dirt, "shard-crater"), Tex(glowCol, "shard-seams"), Tex(pile, "shard-heap") };
        }

        /// <summary>One jagged crack from radius <paramref name="r"/> at angle <paramref name="a"/> out to
        /// <paramref name="to"/>, <paramref name="width"/> pixels at its root; it may fork once more.</summary>
        private static void Crack(float[] seam, System.Random rng, float r, float a, float to, float width, int forks)
        {
            float x = Mathf.Cos(a) * r, y = Mathf.Sin(a) * r;
            while (r < to)
            {
                a += ((float)rng.NextDouble() - 0.5f) * 0.9f;
                float step = 0.07f + (float)rng.NextDouble() * 0.05f;
                float nx = x + Mathf.Cos(a) * step, ny = y + Mathf.Sin(a) * step;
                float w = Mathf.Max(0.8f, width * (1f - r / (to + 0.2f)));
                Stroke(seam, x, y, nx, ny, w);
                if (forks > 0 && rng.NextDouble() < 0.25)
                {
                    forks--;
                    Crack(seam, rng, r, a + (rng.NextDouble() < 0.5 ? -0.7f : 0.7f), to * 0.85f, w * 0.7f, 0);
                }
                x = nx; y = ny;
                r = Mathf.Sqrt(x * x + y * y);
            }
        }

        /// <summary>A glowing segment between two ellipse-space points: a hot core <paramref name="w"/> pixels wide in a
        /// soft halo, kept at its brightest where strokes cross.</summary>
        private static void Stroke(float[] seam, float ax, float ay, float bx, float by, float w)
        {
            Vector2 a = new Vector2(W * 0.5f + ax * Rx, H * 0.5f + ay * Ry), b = new Vector2(W * 0.5f + bx * Rx, H * 0.5f + by * Ry);
            float reach = w + 6f;
            int x0 = Mathf.Max(0, (int)(Mathf.Min(a.x, b.x) - reach)), x1 = Mathf.Min(W - 1, (int)(Mathf.Max(a.x, b.x) + reach));
            int y0 = Mathf.Max(0, (int)(Mathf.Min(a.y, b.y) - reach)), y1 = Mathf.Min(H - 1, (int)(Mathf.Max(a.y, b.y) + reach));
            var ab = b - a;
            float len2 = Mathf.Max(1e-4f, ab.sqrMagnitude);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    float d = Vector2.Distance(p, a + ab * t);
                    float v = d < w * 0.5f ? 1f : Mathf.Exp(-(d - w * 0.5f) * (d - w * 0.5f) / 8f) * 0.55f;
                    int i = (H - 1 - y) * W + x;
                    if (v > seam[i]) seam[i] = v;
                }
        }

        /// <summary>A faceted lump of rock (or a glinting crystal splinter) lit from above, at angle/radius on the crater's
        /// ellipse, or at (<paramref name="u"/>, <paramref name="v"/>) in its space when given.</summary>
        private static void Chunk(Color[] px, float a, float rr, float size, System.Random rng, bool crystal, float u = float.NaN, float v = 0f)
        {
            float cx = W * 0.5f + (float.IsNaN(u) ? Mathf.Cos(a) * rr : u) * Rx;
            float cy = H * 0.5f + (float.IsNaN(u) ? Mathf.Sin(a) * rr : v) * Ry;
            int facets = 3 + rng.Next(3);
            float phase = (float)rng.NextDouble() * 6.28f;
            var rock = crystal ? new Color(0.62f, 0.78f, 1f) : Mix(new Color(0.22f, 0.17f, 0.13f), new Color(0.38f, 0.31f, 0.24f), (float)rng.NextDouble());
            int r = Mathf.CeilToInt(size * 1.3f);
            for (int y = (int)cy - r; y <= (int)cy + r; y++)
                for (int x = (int)cx - r; x <= (int)cx + r; x++)
                {
                    if (x < 0 || y < 0 || x >= W || y >= H) continue;
                    float lx = x + 0.5f - cx, ly = (y + 0.5f - cy) * 1.3f;
                    float ang = Mathf.Atan2(ly, lx), d = Mathf.Sqrt(lx * lx + ly * ly);
                    float rad = size * (0.85f + 0.2f * Mathf.Cos(facets * ang + phase));
                    if (d > rad) continue;
                    float lit = 0.55f + 0.6f * Mathf.Clamp01(-ly / rad); // its top catches the light
                    var c = rock * lit;
                    if (d > rad - 1.2f) c *= 0.45f;                       // a dark edge sets it apart from the dirt
                    c.a = 1f;
                    px[(H - 1 - y) * W + x] = c;
                }
        }

        private static Color Mix(Color a, Color b, float k) => Color.Lerp(a, b, k);

        private static Texture2D Tex(Color[] px, string name)
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            t.SetPixels(px);
            t.Apply();
            return t;
        }
    }
}
