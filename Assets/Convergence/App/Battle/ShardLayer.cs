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

        /// <summary>The view for shard <paramref name="id"/>, made (as a telegraph) when there is none.</summary>
        public ShardView Ensure(int id, Coord at, int seed)
        {
            if (views.TryGetValue(id, out var v)) return v;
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

        /// <summary>Every shard of <paramref name="s"/> drawn as it stands; views a playback beat holds
        /// (<see cref="ShardView.Busy"/>) are left to it. A shard with a unit on it lets the tap through to the unit.</summary>
        public void Sync(BattleState s)
        {
            var live = new HashSet<int>();
            foreach (var sh in s.Shards)
            {
                live.Add(sh.Id);
                var v = Ensure(sh.Id, sh.At, sh.Seed);
                if (v.Busy) continue;
                v.Place(sh.At);
                if (sh.Landed) v.SetLanded(sh.TurnsLeft); else v.SetTelegraph();
                v.pickingMode = s.UnitAt(sh.At) == null ? PickingMode.Position : PickingMode.Ignore;
            }
            foreach (var id in new List<int>(views.Keys))
                if (!live.Contains(id) && !views[id].Busy) Remove(id);
        }
    }

    /// <summary>
    /// GG-T3112: one shard on its tile: the telegraph (a shadow and a crack of light), then the crystal sculpture with an
    /// under-glow that pulses faster as its turns run out. Tapping it explains it (the shard, or "a shard falls here").
    /// </summary>
    public sealed class ShardView : VisualElement
    {
        private const float Tile = BoardView.Tile;
        /// <summary>The crystal element: one rig slot's 1x2 half, a tile wide; the sculpture fills 91% of its height.</summary>
        public const float CrystalH = Tile * 2f, CrystalW = CrystalH * 0.5f;
        /// <summary>The tile's ground line, where the crystal pierces it, and how deep it is buried: about 30% of the
        /// sculpture is hidden below the line, so it reads as driven into the ground rather than standing on it.</summary>
        public const float Ground = Tile * 0.76f, Buried = CrystalH * 0.91f * 0.3f;
        /// <summary>How far above the tile the fall may start; the ground clip reaches that high.</summary>
        private const float Sky = Tile * 12f;
        private const int Motes = 6;

        public readonly int Id, Seed, Slot;
        public readonly VisualElement Shadow, Crack, Crystal, Glow, Crater, Lip;
        private readonly VisualElement clip, crackCore;
        private readonly VisualElement[] motes = new VisualElement[Motes];
        public Coord At { get; private set; }
        public bool Landed { get; private set; }
        public int TurnsLeft { get; private set; }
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

            // The crater: a scorched dirt bowl round the entry point behind the crystal, and its near rim in front.
            Crater = Piece("crater", Tile * 0.9f, Tile * 0.34f, Tile * 0.05f, Ground - Tile * 0.17f);
            Crater.style.backgroundColor = Dirt(0.85f);
            Round(Crater);
            Edge(Crater, 5f, Dirt(1f, 1.6f));

            Glow = Piece("glow", Tile, Tile * 0.42f, 0f, Tile * 0.58f);
            Glow.style.backgroundImage = new StyleBackground(Art.Glow);
            Glow.style.unityBackgroundImageTintColor = SomnolithRig.ManaBlue;

            // The crystal sits in a clip that ends at the ground line: whole in the air, its buried part hidden below.
            clip = Piece("ground-clip", Tile * 2f, Sky + Ground, -Tile * 0.5f, -Sky);
            clip.style.overflow = Overflow.Hidden;
            Crystal = new VisualElement { name = "crystal", pickingMode = PickingMode.Ignore };
            Crystal.style.position = Position.Absolute;
            Crystal.style.width = CrystalW; Crystal.style.height = CrystalH;
            Crystal.style.left = Tile * 0.5f + (Tile - CrystalW) * 0.5f;
            Crystal.style.top = Sky + Ground + Buried - CrystalH * 0.91f; // the sculpture's base is 91% down its slot
            clip.Add(Crystal);
            Lip = Piece("crater-lip", Tile * 0.9f, Tile * 0.34f, Tile * 0.05f, Ground - Tile * 0.17f);
            Round(Lip);
            Lip.style.borderBottomWidth = 7f;
            Lip.style.borderBottomColor = Dirt(1f, 0.7f);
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
                return Landed ? Ui.WithLive(term, $"Party turns left: {TurnsLeft}.") : term;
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

        /// <summary>Scorched earth, <paramref name="alpha"/> opaque and <paramref name="light"/> times as bright.</summary>
        private static Color Dirt(float alpha, float light = 1f) => new Color(0.17f * light, 0.12f * light, 0.09f * light, alpha);

        private static void Edge(VisualElement e, float w, Color c)
        {
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = w;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = c;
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
        }

        public void SetTelegraph()
        {
            Landed = false;
            Shadow.style.display = Crack.style.display = DisplayStyle.Flex;
            Glow.style.display = Crystal.style.display = Crater.style.display = Lip.style.display = DisplayStyle.None;
            Scorch(false);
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
            Shadow.style.display = DisplayStyle.None;
            Glow.style.display = Crack.style.display = Crater.style.display = Lip.style.display = DisplayStyle.Flex;
            Scorch(true);
            Crystal.style.display = hasCrystal ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasCrystal) ShardRig.Look(Slot, Urgent ? 1.6f : 1.1f, BreathsPerSecond, 0f);
        }

        /// <summary>Shows the falling crystal (and the shadow under it) for the fall beat.</summary>
        public void SetFalling()
        {
            Busy = true;
            Shadow.style.display = Crack.style.display = DisplayStyle.Flex;
            Crater.style.display = Lip.style.display = DisplayStyle.None;
            Scorch(false);
            foreach (var m in motes) m.style.opacity = 0f;
            Crystal.style.display = hasCrystal ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasCrystal) ShardRig.Look(Slot, 2.2f, 1.5f, 0f);
        }

        /// <summary>The cracks as the telegraph's light (false) or, once it struck, scorched into the ground (true).</summary>
        public void Scorch(bool on)
        {
            int i = 0;
            foreach (var l in Crack.Children())
            {
                if (l == crackCore) continue;
                l.style.backgroundColor = on ? Dirt(0.9f, 0.5f) : i % 3 == 0 ? Palette.White : SomnolithRig.ManaBlue;
                i++;
            }
            crackCore.style.unityBackgroundImageTintColor = on ? new Color(0.25f, 0.5f, 0.9f, 0.6f) : Palette.White;
            Crack.style.opacity = 1f;
        }

        /// <summary>How far the sculpture has dissolved (0 whole, 1 gone), for the expiry and the strike.</summary>
        public void Dissolve(float k)
        {
            if (hasCrystal) ShardRig.Look(Slot, 1.4f + k * 2f, 2f, k);
            else Crystal.style.opacity = 1f - k;
            Glow.style.opacity = 1f - k;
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
            Glow.style.opacity = (Urgent ? 0.55f : 0.35f) + (Urgent ? 0.45f : 0.3f) * wave;
            Glow.style.scale = new Scale(Vector2.one * (0.9f + 0.15f * wave));
        }
    }
}
