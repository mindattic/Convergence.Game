using System.Collections.Generic;
using Convergence.Core.Content;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3858 (owner 2026-12-26: "add fog and movement like animals or other in the background where appropriate thigns to
    /// make the world feel lived in"): what moves in a backdrop besides the sky. Banks of mist slide along the land; now and
    /// then a flock crosses the sky or a few animals or a traveller walk the skyline; the region's own weather falls. All of it
    /// comes from Content/sky.json (<see cref="LifeDef"/>), is drawn from the little sheets tools/life_sprites.py makes, and is
    /// cosmetic. It sits inside the backdrop, so always behind every screen's content. Reduce Motion holds the mist and hides
    /// everything that moves.
    /// </summary>
    public sealed class BackdropLife
    {
        public const int Frames = 8;

        private sealed class Creature
        {
            public LifeCreatureDef Def;
            public bool Flies;
            public Color Color;
            public int Salt;
            public readonly List<(VisualElement cell, VisualElement strip)> Bodies = new List<(VisualElement, VisualElement)>();
        }

        private sealed class Bank
        {
            public VisualElement Row;
            public float Y, Height, Speed, Opacity;
            public readonly List<VisualElement> Copies = new List<VisualElement>();
        }

        private sealed class Flake
        {
            public VisualElement El;
            public Color Color;
            public float X0, Phase, Speed, Size, Seed, Near;
        }

        private readonly LifeDef def;
        private readonly VisualElement air, land, front;
        private readonly List<Creature> creatures = new List<Creature>();
        private readonly List<Bank> banks = new List<Bank>();
        private readonly List<Flake> flakes = new List<Flake>();
        private readonly Color haze;
        private readonly bool rises, wanders, spins;
        private Color tint = Palette.White;
        private float w, h, refW, skyBottom, ground;

        /// <summary>The life of a place: flyers go behind <paramref name="landscape"/> (null: a room, which has none), the rest
        /// in front of it.</summary>
        public BackdropLife(VisualElement bg, VisualElement landscape, LifeDef def)
        {
            this.def = def;
            haze = Palette.Hex(def.Haze, Palette.White);
            rises = def.Fall == "ember";
            wanders = def.Fall == "firefly";
            spins = def.Fall == "leaf";
            var rnd = new System.Random(); // cosmetic
            float R() => (float)rnd.NextDouble();
            air = Holder(bg);
            if (landscape != null) air.PlaceBehind(landscape);
            land = Holder(bg);
            front = Holder(bg);
            int salt = rnd.Next(1 << 20);
            if (landscape != null && def.Creatures != null)
                foreach (var c in def.Creatures)
                {
                    var tex = Resources.Load<Texture2D>("Sky/life-" + c.Kind + "-00");
                    if (tex == null) continue;
                    var k = new Creature { Def = c, Flies = LifeCreatureDef.Flies(c.Kind), Color = Palette.Hex(c.Color, Palette.Ink), Salt = salt += 7919 };
                    for (int i = 0; i < Mathf.Min(c.Count, LifeCreatureDef.MaxCount); i++)
                    {
                        // One frame shows through a cell; the strip of frames slides under it.
                        var cell = Piece(k.Flies ? air : land);
                        cell.style.overflow = Overflow.Hidden;
                        cell.style.display = DisplayStyle.None;
                        var strip = Piece(cell);
                        strip.style.backgroundImage = new StyleBackground(tex);
                        k.Bodies.Add((cell, strip));
                    }
                    creatures.Add(k);
                }
            var fog = def.Fog > 0f ? Resources.Load<Texture2D>("Sky/life-fog-00") : null;
            if (fog != null)
                foreach (var (y, height, speed, opacity) in new[] { (0f, 0.13f, 0.6f, 1f), (0.09f, 0.22f, 1f, 0.75f) })
                {
                    var b = new Bank { Row = Piece(land), Y = y, Height = height, Speed = speed, Opacity = opacity };
                    for (int i = 0; i < 4; i++)
                    {
                        var e = Piece(b.Row);
                        e.style.backgroundImage = new StyleBackground(fog);
                        b.Copies.Add(e);
                    }
                    banks.Add(b);
                }
            for (int i = 0; i < Mathf.Min(def.FallCount, LifeDef.MaxFall) && def.FallColors != null && def.FallColors.Count > 0; i++)
            {
                float near = R() * R();
                var f = new Flake
                {
                    El = Piece(front), Color = Palette.Hex(def.FallColors[rnd.Next(def.FallColors.Count)], Palette.White), X0 = R(), Phase = R(),
                    Speed = Mathf.Lerp(0.6f, 1.5f, near) * (0.85f + 0.3f * R()) / Mathf.Max(1f, def.FallSeconds), Size = Mathf.Lerp(def.FallMin, def.FallMax, near), Seed = R() * 40f, Near = near,
                };
                // A leaf is a pointed oval, everything else a round speck.
                var round = Length.Percent(50);
                f.El.style.borderTopLeftRadius = f.El.style.borderBottomRightRadius = spins ? Length.Percent(90) : round;
                f.El.style.borderTopRightRadius = f.El.style.borderBottomLeftRadius = spins ? Length.Percent(12) : round;
                f.El.style.opacity = 0f;
                flakes.Add(f);
            }
            Paint();
        }

        /// <summary>A room's air (<see cref="SkyDef.Indoors"/>): dust in the light and low mist over a flat backdrop, on its own clock.</summary>
        public static void Indoors(VisualElement bg, LifeDef def)
        {
            if (def == null) return;
            bg.AddToClassList(LivingBackdrop.RootClass);
            var life = new BackdropLife(bg, null, def);
            float start = Time.realtimeSinceStartup;
            void Fit()
            {
                float w = bg.resolvedStyle.width, h = bg.resolvedStyle.height;
                if (w > 0f && h > 0f) life.Layout(w, h, Mathf.Min(w, 0.6f * h), h * 0.5f, h * 0.72f);
            }
            bg.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            bg.schedule.Execute(() =>
            {
                bool still = GameApp.I != null && GameApp.I.Settings != null && GameApp.I.Settings.ReduceMotion;
                if (!still && bg.panel != null) IdleFrameRate.Stir();
                life.Tint(bg.resolvedStyle.unityBackgroundImageTintColor);
                life.Tick(still ? 0f : Time.realtimeSinceStartup - start, Vector2.zero, still);
            }).Every(33);
        }

        private static VisualElement Holder(VisualElement parent)
        {
            var e = Piece(parent);
            e.style.left = e.style.top = e.style.right = e.style.bottom = 0f;
            return e;
        }

        private static VisualElement Piece(VisualElement parent)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            e.style.position = Position.Absolute;
            parent.Add(e);
            return e;
        }

        /// <summary>The backdrop's own dimming, laid over every colour here.</summary>
        public void Tint(Color c)
        {
            if (c == tint) return;
            tint = c;
            Paint();
        }

        private void Paint()
        {
            foreach (var k in creatures) foreach (var (_, strip) in k.Bodies) strip.style.unityBackgroundImageTintColor = k.Color * tint;
            foreach (var b in banks) foreach (var e in b.Copies) e.style.unityBackgroundImageTintColor = haze * tint;
            foreach (var f in flakes) f.El.style.backgroundColor = f.Color * tint;
        }

        /// <summary>Sizes everything for a <paramref name="w"/> x <paramref name="h"/> screen whose sky ends at
        /// <paramref name="skyBottom"/> and whose land begins at <paramref name="ground"/>.</summary>
        public void Layout(float w, float h, float refW, float skyBottom, float ground)
        {
            this.w = w; this.h = h; this.refW = refW; this.skyBottom = skyBottom; this.ground = ground;
            foreach (var k in creatures)
                foreach (var (cell, strip) in k.Bodies)
                {
                    float s = k.Def.Size * refW;
                    cell.style.width = cell.style.height = s;
                    strip.style.width = s * Frames; strip.style.height = s;
                    strip.style.left = strip.style.top = 0f;
                }
            foreach (var b in banks)
            {
                float bh = b.Height * h, bw = bh * 4f;
                b.Row.style.left = 0f;
                b.Row.style.top = ground + b.Y * h - bh * 0.55f;
                for (int i = 0; i < b.Copies.Count; i++)
                {
                    var e = b.Copies[i];
                    e.style.left = i * bw; e.style.top = 0f;
                    e.style.width = bw + 1f; e.style.height = bh;
                }
            }
            foreach (var f in flakes)
            {
                float s = Mathf.Max(1.5f, f.Size * refW);
                f.El.style.left = f.El.style.top = 0f;
                f.El.style.width = s; f.El.style.height = spins ? s * 0.62f : s;
            }
        }

        public void Tick(float t, Vector2 shift, bool still)
        {
            if (w <= 0f) return;
            air.style.translate = new Translate(shift.x * 0.5f, shift.y * 0.5f);
            land.style.translate = new Translate(shift.x, shift.y);
            foreach (var b in banks)
            {
                float bw = b.Height * h * 4f, x = -Mathf.Repeat(t * def.FogSpeed * b.Speed * w + b.Y * 4000f, bw);
                b.Row.style.translate = new Translate(x, 0f);
                b.Row.style.opacity = Mathf.Clamp01(def.Fog * b.Opacity * (still ? 1f : 0.85f + 0.15f * Mathf.Sin(t * 0.13f + b.Y * 30f)));
            }
            foreach (var k in creatures) Cross(k, t, still);
            foreach (var f in flakes) Fall(f, t, still);
        }

        /// <summary>A number 0-1 that is always the same for crossing <paramref name="n"/> of a kind.</summary>
        private static float Roll(int salt, int n, int what)
        {
            unchecked
            {
                uint x = (uint)(salt * 73856093 ^ n * 19349663 ^ what * 83492791);
                x ^= x >> 13; x *= 0x5bd1e995; x ^= x >> 15;
                return (x & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>One kind's crossings: out of sight for a while, then across the whole width, each time at its own height and
        /// from its own side.</summary>
        private void Cross(Creature k, float t, bool still)
        {
            var d = k.Def;
            float size = d.Size * refW, room = size * (2f + k.Bodies.Count * 1.4f), pass = (w + 2f * room) / (Mathf.Max(0.004f, d.Speed) * w), cycle = pass + d.Every;
            float at = t + cycle * 0.8f * Roll(k.Salt, -1, 0); // the first is on its way at once more often than not
            int n = Mathf.FloorToInt(at / cycle);
            float gone = at - n * cycle - d.Every * Roll(k.Salt, n, 1);
            bool shown = !still && gone > 0f && gone < pass, left = Roll(k.Salt, n, 2) < 0.5f;
            for (int i = 0; i < k.Bodies.Count; i++)
            {
                var (cell, strip) = k.Bodies[i];
                cell.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (!shown) continue;
                float ra = Roll(k.Salt, i, 5), rb = Roll(k.Salt, i, 6);
                float back, side; // behind the leader, and off its line
                if (d.Kind == "goose") { back = (i + 1) / 2 * 0.75f; side = (i % 2 == 0 ? -1f : 1f) * ((i + 1) / 2) * 0.34f; }
                else if (k.Flies) { back = i * 0.55f + ra * 0.5f; side = (rb - 0.5f) * 2.2f; }
                else { back = i * (d.Kind == "traveller" ? 0.62f : 0.95f) + ra * 0.4f; side = rb * 0.12f; }
                float x = -room + gone / pass * (w + 2f * room) - back * size;
                float y;
                if (k.Flies)
                    y = Mathf.Lerp(0.1f, 0.85f, d.Y + (Roll(k.Salt, n, 3) - 0.5f) * 0.4f) * skyBottom + side * size + Mathf.Sin(t * 0.7f + i * 1.7f) * size * 0.16f;
                else
                    y = ground + (d.Y + side * 0.05f) * h - size * 0.95f; // the feet are at 95% of the frame
                float sx = left ? w - x - size : x;
                cell.style.translate = new Translate(sx, y);
                cell.style.scale = new Scale(new Vector3(left ? -1f : 1f, 1f, 1f));
                // Its legs or wings keep time with how fast it goes, each out of step with the next.
                float beat = d.Beats * t + ra * Frames;
                // A bird rests on open wings now and then.
                if (k.Flies && Mathf.Repeat(t * 0.31f + rb * 5f, 1f) > 0.72f) beat = 1.6f;
                strip.style.translate = new Translate(-Mathf.FloorToInt(Mathf.Repeat(beat, Frames)) * size, 0f);
            }
        }

        private void Fall(Flake f, float t, bool still)
        {
            if (still) { f.El.style.opacity = 0f; return; }
            float u = Mathf.Repeat(f.Phase + t * f.Speed, 1f), x, y, light = 1f;
            if (wanders)
            {
                // Fireflies: slow loops low over the land, each blinking on its own time.
                x = f.X0 * w + Mathf.Sin(t * 0.21f + f.Seed) * 0.07f * w + Mathf.Sin(t * 0.53f + f.Seed * 2f) * 0.02f * w;
                y = ground + (f.Phase * 0.34f - 0.1f) * h + Mathf.Sin(t * 0.33f + f.Seed * 3f) * 0.025f * h;
                light = Mathf.Pow(Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(t * 1.3f + f.Seed)), 2f);
            }
            else
            {
                float wind = def.Wind * w * u * (0.7f + 0.6f * f.Near);
                x = Mathf.Repeat(f.X0 * w + wind + Mathf.Sin(t * 0.9f + f.Seed) * (spins ? 0.035f : 0.012f) * w, w * 1.1f) - w * 0.05f;
                y = (rises ? 1.02f - u * 0.8f : u * 1.06f - 0.03f) * h;
                light = Mathf.Clamp01(u / 0.08f) * Mathf.Clamp01((1f - u) / (rises ? 0.5f : 0.08f));
                if (rises) light *= 0.6f + 0.4f * Mathf.Sin(t * 7f + f.Seed);
            }
            f.El.style.translate = new Translate(x, y);
            if (spins)
            {
                f.El.style.rotate = new Rotate(f.Seed * 60f + t * 70f * (f.Seed > 20f ? 1f : -1f));
                f.El.style.scale = new Scale(new Vector2(1f, 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * 1.9f + f.Seed))));
            }
            f.El.style.opacity = def.FallOpacity * light * (0.55f + 0.45f * f.Near);
        }
    }
}
