using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>What a played hit asks of its caller: how long it runs, when its blow lands (seconds after Play) and the
    /// profile's hit-stop and shake scales (shake 0 under Reduce Motion). The player never freezes or shakes anything itself.</summary>
    public readonly struct HitFxBeat
    {
        public readonly float Duration, Impact, HitStop, Shake;
        /// <summary>The blow's resolved accent colour, which tints the target's frame as it lands (GG-T3206).</summary>
        public readonly Color Accent;
        public HitFxBeat(float duration, float impact, float hitStop, float shake, Color accent) { Duration = duration; Impact = impact; HitStop = hitStop; Shake = shake; Accent = accent; }
    }

    /// <summary>
    /// GG-T3846 (owner 2026-12-26: "more variety of attack fx; jaws biting, claws scratching ... slashes, blunt, piercing,
    /// sparks flying, puffs of dust ... understated but more realistic than the same red slash for every attack"): draws a
    /// <see cref="HitFxProfile"/> with real textures (<c>Resources/Vfx/Hit</c>, cut from Kenney's CC0 Particle Pack by
    /// tools/make_hit_textures.py). A blade leaves one pale crescent, a point one thin streak, a blunt blow kicks up dust and
    /// grit, claws open three gouges, jaws snap shut, a whip cracks, a shot flies in. Everything is small, quick and near its
    /// natural colour; the profile's own tint only leans it. One per BattleScreen, on its own element in
    /// <see cref="BoardView.FxLayer"/>. Every piece is a closed-form function of time since <see cref="Play"/>, so a frame
    /// can be held for a capture (<see cref="Hold"/>).
    /// </summary>
    public sealed class HitFxPlayer : VisualElement
    {
        private const float Tile = BoardView.Tile;
        /// <summary>How far a profile's own tint pulls a stroke from white.</summary>
        private const float TintShare = 0.22f;
        private static readonly Color Dust = new Color(0.78f, 0.72f, 0.63f), Grit = new Color(0.55f, 0.48f, 0.4f), Wood = new Color(0.76f, 0.6f, 0.4f),
            Wound = new Color(0.32f, 0.05f, 0.06f), SparkHot = new Color(1f, 0.88f, 0.62f), Ember = new Color(1f, 0.58f, 0.25f);

        /// <summary>One moving picture: hidden until <see cref="At"/>, posed by its share of <see cref="Life"/>, then removed.</summary>
        private sealed class Piece
        {
            public VisualElement El;
            public float At, Life;
            public Action<float> Pose;
        }

        private readonly List<Piece> pieces = new List<Piece>();
        private readonly System.Random rng = new System.Random(3846);
        private readonly int particleCap;
        private float? held;
        private float lastStart, lastLife;

        public HitFxPlayer(int particleCap)
        {
            this.particleCap = Mathf.Max(1, particleCap);
            name = "hit-fx";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0f;
            schedule.Execute(Tick).Every(16);
        }

        private float Now => held ?? Tween.Clock;

        /// <summary>Freezes the board's hits at <paramref name="share"/> (0..1) of the newest one's life, for a capture; a
        /// negative share lets time run again.</summary>
        public void Hold(float share)
        {
            held = share >= 0f ? lastStart + Mathf.Clamp01(share) * lastLife : (float?)null;
            Step();
        }

        /// <summary>GG-T3349: seconds between <paramref name="p"/>'s strokes, its Stagger scaled by the multi-hit spacing dial.</summary>
        public static float Stagger(HitFxProfile p) => p.Stagger * HitFeel.Spacing;

        /// <summary>Draws <paramref name="p"/> from <paramref name="from"/> onto <paramref name="to"/>; <paramref name="prefab"/>
        /// when the caller plays the profile's vfx.json prefab at the impact, which then stands in for a Burst's own flash.</summary>
        public HitFxBeat Play(HitFxProfile p, Vector2 from, Vector2 to, DamageType element, float tierScale, bool reduceMotion, bool prefab = false)
        {
            if (p == null) return default;
            if (held != null) Hold(-1f);
            float t0 = Now, draw = Mathf.Max(0.06f, Seconds(p.Duration) * (reduceMotion ? 0.75f : 1f));
            var dir = to - from;
            dir = dir.sqrMagnitude < 1f ? Vector2.right : dir.normalized;
            var own = Tint(p.Tint, element, Palette.Vfx.Steel);
            var accent = p.Accent != null ? Tint(p.Accent, element, own) : Color.Lerp(own, Color.white, 0.6f);
            var hit = new Blow
            {
                P = p, From = from, To = to, Dir = dir, Angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, T0 = t0, Draw = draw,
                // The biggest weapons still stay near the tile they hit: size reads, but the board is never covered.
                Size = Tile * Mathf.Clamp(0.55f + 0.45f * p.Radius, 0.6f, 1.25f) * Mathf.Clamp(tierScale, 0.6f, 1.3f),
                Steel = Color.Lerp(Palette.White, own, TintShare), Own = own, Calm = reduceMotion, Prefab = prefab,
            };
            float gap = Stagger(p);
            int strokes = Mathf.Clamp(p.Count, 1, 6);
            for (int i = 0; i < strokes; i++) Stroke(hit, i, t0 + i * gap);
            float impact = draw * HitShare(p.Motion);
            Particles(hit, t0 + impact);
            float end = t0 + impact;
            foreach (var x in pieces) if (x.At >= t0) end = Mathf.Max(end, x.At + x.Life);
            lastStart = t0;
            lastLife = end - t0;
            Step();
            return new HitFxBeat(lastLife, impact, p.HitStop, reduceMotion ? 0f : p.Shake, accent);
        }

        private struct Blow
        {
            public HitFxProfile P;
            public Vector2 From, To, Dir;
            public float Angle, T0, Draw, Size;
            public Color Steel, Own;
            public bool Calm, Prefab;
        }

        /// <summary>The share of the draw at which the blow meets the target.</summary>
        private static float HitShare(HitFxMotion m)
        {
            switch (m)
            {
                case HitFxMotion.Projectile: case HitFxMotion.Spin: case HitFxMotion.Bite: return 0.85f;
                case HitFxMotion.Crush: case HitFxMotion.Swing: case HitFxMotion.Pummel: return 0.35f;
                case HitFxMotion.Crack: return 0.7f;
                default: return 0.5f;
            }
        }

        // ---- The strokes ------------------------------------------------------------------------------------------------

        private void Stroke(in Blow h, int i, float at)
        {
            bool back = i % 2 == 1;
            float side = h.Dir.x >= 0f ? 1f : -1f;
            float hitAt = at + h.Draw * HitShare(h.P.Motion);
            switch (h.P.Motion)
            {
                case HitFxMotion.Thrust: case HitFxMotion.Jab: Pierce(h, at, h.To, h.Angle, 1f); break;
                case HitFxMotion.Flurry:
                    Pierce(h, at, h.To + Off(h, (i - 1) * 0.17f), h.Angle + (i - 1) * -14f, 0.8f);
                    break;
                case HitFxMotion.Prongs:
                    for (int k = -1; k <= 1; k++) Pierce(h, at, h.To + Off(h, k * 0.17f), h.Angle, k == 0 ? 1f : 0.85f, k == 0);
                    break;
                case HitFxMotion.Projectile: Shot(h, i, at); break;
                case HitFxMotion.Spin: Shot(h, i, at, spin: true); break;
                case HitFxMotion.Crush: Thud(h, hitAt, h.To, 1f); break;
                case HitFxMotion.Swing: Cut(h, at, h.Angle - 90f + 20f * side, back, 0.85f, 0.45f); Thud(h, hitAt, h.To, 0.8f); break;
                case HitFxMotion.Pummel: Thud(h, hitAt, h.To + Off(h, back ? 0.18f : -0.18f), 0.55f); break;
                case HitFxMotion.Crack:
                    Wipe("cut", at, h.Draw * 0.7f, 0.14f, h.From + h.Dir * Tile * 0.4f, (h.To - h.From).magnitude - Tile * 0.3f, Tile * 0.16f, h.Angle, false, h.Steel, 0.9f);
                    Glint(h, hitAt, h.To + Off(h, back ? 0.15f : -0.05f), 0.4f);
                    Puff(hitAt, h.To, Tile * 0.4f, Dust, 0.35f, 0.3f);
                    break;
                case HitFxMotion.Rake: Rake(h, i, at, side); break;
                case HitFxMotion.Bite: if (!back) Bite(h, at + (i / 2) * h.Draw * 0.5f, i / 2); break; // two strokes are one bite: upper and lower jaw
                case HitFxMotion.Burst: Flash(h, hitAt); break;
                case HitFxMotion.Chop: Cut(h, at, 70f * side + (back ? 40f * side : 0f), false, 1f, 0.9f); break;
                case HitFxMotion.Sweep: Cut(h, at, back ? 172f : -8f, back, 1.15f, 0.8f); break;
                default: Cut(h, at, h.Angle - 90f + (back ? -38f : 32f) * side, back, 1f, 0.9f); break; // Arc, Reap
            }
        }

        private static Vector2 Off(in Blow h, float tiles) => new Vector2(-h.Dir.y, h.Dir.x) * (tiles * Tile);

        /// <summary>A blade: a pale crescent drawn along its cut, and the thin dark line it leaves for a moment.</summary>
        private void Cut(in Blow h, float at, float angle, bool back, float size, float alpha)
        {
            float w = h.Size * 1.25f * size, thick = Mathf.Lerp(0.42f, 0.62f, Mathf.InverseLerp(4f, 14f, h.P.Thickness));
            var d = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            float from = back ? 1f : -1f;
            Wipe("slash", at, h.Draw * 0.7f, 0.2f, h.To + d * (from * w * 0.5f), w, w * thick, angle, back, h.Steel, alpha);
            Wipe("cut", at + h.Draw * 0.35f, h.Draw * 0.6f, 0.26f, h.To + d * (from * w * 0.34f), w * 0.68f, Tile * 0.07f, angle, back, Wound, 0.75f * alpha);
        }

        /// <summary>A point: one thin streak through the target, and a glint where it went in.</summary>
        private void Pierce(in Blow h, float at, Vector2 to, float angle, float size, bool glint = true)
        {
            float w = h.Size * 1.5f * size;
            var d = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            Wipe("cut", at, h.Draw * 0.6f, 0.13f, to - d * (w * 0.68f), w, Tile * 0.2f * size, angle, false, h.Steel, 1f);
            if (glint) Glint(h, at + h.Draw * 0.5f, to, 0.5f * size);
        }

        /// <summary>A shot: a bolt (or a spinning blade) from the attacker, then a small glint and dust where it lands.</summary>
        private void Shot(in Blow h, int i, float at, bool spin = false)
        {
            var lane = Off(h, (i - (h.P.Count - 1) * 0.5f) * 0.14f);
            Vector2 a = h.From + lane + h.Dir * Tile * 0.4f, b = h.To + lane * 0.4f;
            float turn = h.Angle, fly = h.Draw * 0.85f;
            float w = spin ? Tile * 0.5f : Tile * Mathf.Lerp(0.35f, 0.75f, h.P.Radius), high = spin ? Tile * 0.28f : Tile * 0.15f;
            var e = Picture(spin ? "slash" : "bolt", w, high, spin ? h.Steel : Color.Lerp(h.Steel, Wood, 0.35f));
            Add(e, at, fly, k =>
            {
                Put(e, Vector2.Lerp(a, b, k), w, high);
                e.style.rotate = new Rotate(spin ? turn + k * 900f : turn);
                e.style.opacity = Mathf.Clamp01(k * 8f);
            });
            Glint(h, at + fly, b, 0.35f);
            Puff(at + fly, b, Tile * 0.35f, Dust, 0.3f, 0.28f);
        }

        /// <summary>A blunt blow: a low ring of dust pushed out along the ground, one puff over it, and grit.</summary>
        private void Thud(in Blow h, float at, Vector2 to, float size)
        {
            float w = h.Size * 1.7f * size, spin = Rand(0f, 360f);
            var ring = Picture("ring", w, w, Dust);
            Add(ring, at, h.Calm ? 0.25f : 0.42f, k =>
            {
                Put(ring, to + new Vector2(0f, Tile * 0.12f), w, w);
                float s = Mathf.Lerp(0.45f, 1f, Ease.Out(k));
                ring.style.scale = new Scale(new Vector2(s, s * 0.72f)); // lying on the ground
                ring.style.opacity = 0.95f * (1f - k * k);
            });
            float gw = w * 0.85f;
            var grit = Picture("chips", gw, gw, Grit);
            Add(grit, at, h.Calm ? 0.2f : 0.34f, k =>
            {
                Put(grit, to + new Vector2(0f, Tile * 0.18f * k * k), gw, gw);
                float s = Mathf.Lerp(0.35f, 1f, Ease.Out(k));
                grit.style.scale = new Scale(new Vector2(s, s));
                grit.style.rotate = new Rotate(spin);
                grit.style.opacity = 0.85f * (1f - k * k);
            });
            Puff(at, to, w * 0.5f, Dust, 0.6f, 0.4f);
        }

        /// <summary>Claws: three gouges torn across the target, pale as they open and dark as they fade.</summary>
        private void Rake(in Blow h, int i, float at, float side)
        {
            float angle = (i % 2 == 0 ? 52f : 128f) + (i / 2) * 17f;
            if (side < 0f) angle = 180f - angle;
            float w = h.Size * 1.2f, high = w * 0.42f;
            var to = h.To + Off(h, h.P.Count > 1 ? (i - (h.P.Count - 1) * 0.5f) * 0.11f : 0f);
            var d = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            Wipe("scratch", at + h.Draw * 0.1f, h.Draw * 0.75f, 0.34f, to - d * (w * 0.5f) + new Vector2(1.5f, 2.5f), w, high, angle, false, Wound, 0.95f);
            Wipe("scratch", at, h.Draw * 0.7f, 0.12f, to - d * (w * 0.5f), w, high, angle, false, h.Steel, 1f);
        }

        /// <summary>A bite: two rows of teeth snap shut over the target, hold for an instant and are gone.</summary>
        private void Bite(in Blow h, float at, int n)
        {
            float w = h.Size * Mathf.Clamp(0.8f + 0.25f * h.P.Radius, 0.85f, 1.15f), high = w * 0.5f;
            float shut = h.Draw * 0.85f, hold = h.Calm ? 0.05f : 0.09f, open = 0.16f, life = shut + hold + open;
            var to = h.To + (n == 0 ? Vector2.zero : Off(h, n % 2 == 1 ? 0.2f : -0.2f));
            float lean = n == 0 ? 0f : (n % 2 == 1 ? 14f : -14f);
            for (int j = 0; j < 2; j++)
            {
                float up = j == 0 ? -1f : 1f;
                var jaw = Picture("jaw", w, high, Color.white);
                Add(jaw, at, life, k =>
                {
                    float s = k * life;
                    // Closing speeds up into the snap; the teeth end meshed across the middle.
                    float gap = s < shut ? Mathf.Lerp(0.62f, 0.13f, Mathf.Pow(s / shut, 2.2f)) : s < shut + hold ? 0.13f : Mathf.Lerp(0.13f, 0.24f, (s - shut - hold) / open);
                    Put(jaw, to + new Vector2(0f, up * gap * w), w, high);
                    jaw.style.scale = new Scale(new Vector2(j == 0 ? 1f : 0.92f, -up));
                    jaw.style.rotate = new Rotate(lean);
                    jaw.style.opacity = s < shut ? Mathf.Clamp01(s / shut * 2.5f) * 0.95f : s < shut + hold ? 0.95f : 0.95f * (1f - (s - shut - hold) / open);
                });
            }
        }

        /// <summary>Magic from a staff, wand or orb: a soft bloom of its element and one bright glint.</summary>
        private void Flash(in Blow h, float at)
        {
            if (h.Prefab) return;
            float w = h.Size * 1.3f;
            var tint = h.Own;
            var to = h.To;
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            Dress(e, App.Art.Glow, w, w, tint);
            Add(e, at, 0.32f, k =>
            {
                Put(e, to, w, w);
                float s = Mathf.Lerp(0.5f, 1.1f, Ease.Out(k));
                e.style.scale = new Scale(new Vector2(s, s));
                e.style.opacity = 0.8f * (1f - k);
            });
            Glint(h, at, h.To, 0.75f, Color.Lerp(tint, Color.white, 0.6f));
        }

        private void Glint(in Blow h, float at, Vector2 to, float tiles, Color? tint = null)
        {
            float w = Tile * tiles, spin = Rand(-20f, 20f);
            var e = Picture("glint", w, w, tint ?? Color.Lerp(h.Steel, Color.white, 0.5f));
            Add(e, at, 0.14f, k =>
            {
                Put(e, to, w, w);
                float s = 0.5f + 0.7f * Mathf.Sin(Mathf.PI * Mathf.Sqrt(k));
                e.style.scale = new Scale(new Vector2(s, s));
                e.style.rotate = new Rotate(spin);
                e.style.opacity = 1f - k * k;
            });
        }

        private void Puff(float at, Vector2 to, float size, Color tint, float alpha, float life)
        {
            float turn = Rand(0f, 360f), drift = Rand(-0.08f, 0.08f) * Tile;
            var e = Picture(rng.Next(2) == 0 ? "puff-a" : "puff-b", size, size, tint);
            Add(e, at, life, k =>
            {
                Put(e, to + new Vector2(drift * k, -Tile * 0.14f * k), size, size);
                float s = Mathf.Lerp(0.5f, 1.25f, Ease.Out(k));
                e.style.scale = new Scale(new Vector2(s, s));
                e.style.rotate = new Rotate(turn + 25f * k);
                e.style.opacity = alpha * (1f - k);
            });
        }

        // ---- What flies off ---------------------------------------------------------------------------------------------

        /// <summary>The profile's particles, few and small: sparks off metal, chips and splinters, puffs of dust, and motes of
        /// the hit's own colour for magic, venom and embers.</summary>
        private void Particles(in Blow h, float at)
        {
            int n = Mathf.Min(h.P.ParticleCount, 12, particleCap);
            if (h.Calm) n /= 2;
            string kind = h.P.Particles;
            if (n <= 0 || string.IsNullOrEmpty(kind) || kind == "none") return;
            if (kind == "dust")
            {
                for (int i = 0; i < Mathf.Max(1, n / 4); i++) Puff(at, h.To + new Vector2(Rand(-0.3f, 0.3f), Rand(0f, 0.3f)) * Tile, Tile * Rand(0.5f, 0.8f), Dust, 0.75f, 0.45f);
                return;
            }
            bool spark = kind == "sparks", ember = kind == "embers", solid = kind == "chips" || kind == "splinters";
            for (int i = 0; i < n; i++)
            {
                // Sparks and chips spray on past the target; the rest scatter all round.
                float a = (solid || spark ? h.Angle + Rand(-65f, 65f) : Rand(0f, 360f)) * Mathf.Deg2Rad;
                var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Tile * Rand(1.2f, 3f);
                float life = Rand(0.18f, 0.34f), w = spark ? Tile * Rand(0.18f, 0.32f) : solid ? Tile * Rand(0.04f, 0.09f) : Tile * Rand(0.08f, 0.14f);
                float high = spark ? Tile * 0.06f : kind == "splinters" ? w * 0.35f : w, turn = Rand(0f, 360f);
                var tint = spark ? SparkHot : ember ? Ember : kind == "splinters" ? Wood : solid ? Grit : h.Own;
                VisualElement e;
                if (solid)
                {
                    e = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
                    Dress(e, null, w, high, tint);
                    e.style.backgroundColor = tint * new Color(Rand(0.8f, 1.1f), Rand(0.8f, 1.1f), Rand(0.8f, 1.1f), 1f);
                }
                else if (spark) e = Picture("spark", w, high, tint);
                else { e = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform }; Dress(e, App.Art.Glow, w, high, tint); }
                var to = h.To;
                float fall = Tile * (spark || solid ? 4.5f : ember ? -0.8f : kind == "drips" ? 3f : -0.3f);
                Add(e, at, life, k =>
                {
                    float s = k * life;
                    var vel = v * (1f - 0.5f * k) + new Vector2(0f, 2f * fall * s);
                    Put(e, to + v * (s * (1f - 0.35f * k)) + new Vector2(0f, fall * s * s), w, high);
                    e.style.rotate = new Rotate(spark ? Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg : turn + 500f * s);
                    e.style.opacity = 1f - k * k;
                });
            }
        }

        // ---- Pieces -----------------------------------------------------------------------------------------------------

        /// <summary>A stroke revealed along its own length from <paramref name="start"/>, then faded.</summary>
        private void Wipe(string art, float at, float draw, float fade, Vector2 start, float w, float high, float angle, bool back, Color tint, float alpha)
        {
            var clip = new VisualElement { pickingMode = PickingMode.Ignore };
            clip.style.position = Position.Absolute;
            clip.style.overflow = Overflow.Hidden;
            clip.style.height = high;
            clip.style.left = start.x;
            clip.style.top = start.y - high * 0.5f;
            clip.style.transformOrigin = new TransformOrigin(0f, Length.Percent(50f));
            clip.style.rotate = new Rotate(angle);
            if (back) clip.style.scale = new Scale(new Vector2(-1f, 1f)); // the return stroke runs from the far end
            clip.Add(Picture(art, w, high, tint));
            float life = draw + fade;
            Add(clip, at, life, k =>
            {
                float s = k * life;
                clip.style.width = w * Ease.Out(Mathf.Clamp01(s / draw));
                clip.style.opacity = alpha * (s < draw ? 1f : 1f - (s - draw) / fade);
            });
        }

        private static readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();

        private static VisualElement Picture(string name, float w, float h, Color tint)
        {
            if (!art.TryGetValue(name, out var tex) || tex == null) art[name] = tex = Resources.Load<Texture2D>("Vfx/Hit/hit-" + name + "-00");
            var e = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            Dress(e, tex, w, h, tint);
            return e;
        }

        private static void Dress(VisualElement e, Texture2D tex, float w, float h, Color tint)
        {
            e.style.position = Position.Absolute;
            e.style.width = w;
            e.style.height = h;
            if (tex == null) return;
            e.style.backgroundImage = new StyleBackground(tex);
            e.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            e.style.unityBackgroundImageTintColor = tint;
        }

        private static void Put(VisualElement e, Vector2 centre, float w, float h) => e.style.translate = new Translate(centre.x - w * 0.5f, centre.y - h * 0.5f);

        private void Add(VisualElement e, float at, float life, Action<float> pose)
        {
            e.style.display = DisplayStyle.None;
            Add(e);
            pieces.Add(new Piece { El = e, At = at, Life = Mathf.Max(0.02f, life), Pose = pose });
        }

        private void Tick()
        {
            if (held == null && pieces.Count > 0) Step();
        }

        private void Step()
        {
            float now = Now;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var p = pieces[i];
                float k = (now - p.At) / p.Life;
                if (k > 1f && held == null) { p.El.RemoveFromHierarchy(); pieces.RemoveAt(i); continue; }
                bool show = k >= 0f && k <= 1f;
                p.El.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (show) p.Pose(k);
            }
        }

        private float Rand(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

        // ---- Tokens -----------------------------------------------------------------------------------------------------

        private static float Seconds(string token)
        {
            switch (token)
            {
                case "Instant": return Timing.Instant;
                case "Standard": return Timing.Standard;
                case "Emphasis": return Timing.Emphasis;
                case "Dramatic": return Timing.Dramatic;
                case "Cinematic": return Timing.Cinematic;
                default: return Timing.Quick;
            }
        }

        private static Color Tint(string t, DamageType element, Color fallback)
        {
            switch (t)
            {
                case "steel": return Palette.Vfx.Steel;
                case "white": return Palette.White;
                case "element": return Palette.Element(element);
            }
            return Palette.Hex(t, fallback);
        }
    }
}
