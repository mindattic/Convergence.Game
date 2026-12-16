using System;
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
    /// GG-T3131 (GG-T3128 step 3): the procedural hit-FX renderer, one per BattleScreen, on its own element in
    /// <see cref="BoardView.FxLayer"/>. <see cref="Play"/> draws a <see cref="HitFxProfile"/> from an attacker point to a
    /// target point: tapered gradient strokes (white-hot core, tint body, soft glow) that sweep and trail off, an impact
    /// flash and ring, the profile's mark and a burst from a pooled particle emitter capped at hitfx.json's ParticleCap.
    /// Everything is a closed-form function of time since Play (particles too), so a frame can be held for capture
    /// (<see cref="Hold"/>). Motions dispatch through one switch onto one parameterised curve (an elliptical/spiral arc
    /// whose pivot may travel): the arc family (Arc, Chop, Reap, Sweep), the drives (Thrust, Flurry, Prongs, Jab), the
    /// flights (Projectile, Spin), the blunt blows (Crush, Swing, Pummel), the natural ones (Crack, Rake, Bite) and magic
    /// (Burst); every motion draws its own shape.
    /// GG-T3132: a stroke reads against a busy board: a dark contrast halo, a saturated tint body with a crisp edge, a
    /// white-hot core, a bright leading edge and a short smear; the impact glows round the target's portrait (a quick
    /// white frame, a halo, a shock ring and rays) instead of washing over it.
    /// </summary>
    public sealed class HitFxPlayer : VisualElement
    {
        private const int MaxHits = 8, Samples = 40;
        /// <summary>A profile's Radius 1 in board px.</summary>
        private const float Reach = BoardView.Tile * 0.95f;
        /// <summary>A profile's Thickness 1 in board px of stroke body.</summary>
        private const float Px = 3f;
        private const float Gravity = 900f;
        /// <summary>Half the target's portrait in board px: impacts glow from here outward, leaving the face clear.</summary>
        private const float Hole = BoardView.Tile * 0.46f;
        private static readonly Color Shade = new Color(0.04f, 0.05f, 0.1f, 1f);

        private struct Hit
        {
            public bool Live;
            public HitFxProfile P;
            public Vector2 From, To, Dir;
            public Color Tint, Accent;
            public float T0, Draw, Linger, Life, Scale, Impact;
            /// <summary>The share of the path at which the blow meets the target.</summary>
            public float HitU;
            public bool Calm;
            /// <summary>A vfx.json prefab carries the magic burst, so only its gathering spiral is drawn.</summary>
            public bool Bare;
        }

        private enum Bit : byte { Spark, Chip, Splinter, Dust, Ember, Mote, Drip }

        private struct Particle
        {
            public bool Live;
            public Bit Kind;
            public Vector2 P0, V0;
            public float T0, Life, Size, Rot0, Spin, Drag;
            public Color Col;
        }

        private readonly Hit[] hits = new Hit[MaxHits];
        private readonly Particle[] bits;
        private readonly HitFxMesh mesh = new HitFxMesh();
        private readonly Vector2[] pts = new Vector2[Samples], aux = new Vector2[Samples];
        private readonly float[] wid = new float[Samples], alp = new float[Samples], w2 = new float[Samples], a2 = new float[Samples];
        private readonly System.Random rng = new System.Random(3131);
        private float? held;

        public HitFxPlayer(int particleCap)
        {
            bits = new Particle[Mathf.Max(1, particleCap)];
            name = "hit-fx";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0f;
            generateVisualContent += Draw;
            schedule.Execute(Tick).Every(16);
        }

        private float Now => held ?? Tween.Clock;

        /// <summary>Freezes every live hit at <paramref name="share"/> (0..1) of the newest one's life, for a capture; a
        /// negative share lets time run again.</summary>
        public void Hold(float share)
        {
            held = null;
            int last = -1;
            for (int i = 0; i < MaxHits; i++) if (hits[i].Live && (last < 0 || hits[i].T0 >= hits[last].T0)) last = i;
            if (share >= 0f && last >= 0) held = hits[last].T0 + Mathf.Clamp01(share) * hits[last].Life;
            MarkDirtyRepaint();
        }

        /// <summary>Draws <paramref name="p"/> from <paramref name="from"/> onto <paramref name="to"/>; <paramref name="prefab"/>
        /// when the caller plays the profile's vfx.json prefab at the impact, which then stands in for a Burst's drawn burst.</summary>
        public HitFxBeat Play(HitFxProfile p, Vector2 from, Vector2 to, DamageType element, float tierScale, bool reduceMotion, bool prefab = false)
        {
            if (p == null) return default;
            if (held != null) Hold(-1f);
            float draw = Seconds(p.Duration) * (reduceMotion ? 0.75f : 1f);
            float linger = (0.14f + 0.32f * p.Trail) * (reduceMotion ? 0.5f : 1f);
            float strikes = (p.Count - 1) * p.Stagger;
            float hitU = HitShare(p, from, to, tierScale);
            float impact = draw * TimeAt(Easing(p.Ease), hitU);
            float marks = p.Mark == "none" ? 0f : reduceMotion ? 0.2f : 0.45f;
            if (Blunt(p.Motion) || p.Motion == HitFxMotion.Burst) marks = Mathf.Max(marks, reduceMotion ? 0.25f : 0.55f);
            else if (p.Motion == HitFxMotion.Bite || p.Motion == HitFxMotion.Pummel) marks = Mathf.Max(marks, 0.24f);
            float life = strikes + draw + Mathf.Max(linger, impact - draw + marks) + (p.ParticleCount > 0 ? (reduceMotion ? 0.3f : 0.6f) : 0f);
            var dir = to - from;
            dir = dir.sqrMagnitude < 1f ? Vector2.right : dir.normalized;
            var hit = new Hit
            {
                Live = true, P = p, From = from, To = to, Dir = dir,
                Tint = Tint(p.Tint, element, Palette.Vfx.Steel), T0 = Now, Draw = Mathf.Max(0.04f, draw), Linger = linger,
                Life = life, Scale = Mathf.Max(0.3f, tierScale), Impact = impact, HitU = hitU, Calm = reduceMotion,
                Bare = prefab,
            };
            hit.Accent = p.Accent != null ? Tint(p.Accent, element, hit.Tint) : Color.Lerp(hit.Tint, Color.white, 0.6f);
            int slot = 0;
            for (int i = 0; i < MaxHits; i++)
            {
                if (!hits[i].Live) { slot = i; break; }
                if (hits[i].T0 < hits[slot].T0) slot = i;
            }
            hits[slot] = hit;
            Emit(ref hit, reduceMotion ? p.ParticleCount / 2 : p.ParticleCount);
            MarkDirtyRepaint();
            return new HitFxBeat(life, impact, p.HitStop, reduceMotion ? 0f : p.Shake, hit.Accent);
        }

        public void Clear()
        {
            for (int i = 0; i < MaxHits; i++) hits[i].Live = false;
            for (int i = 0; i < bits.Length; i++) bits[i].Live = false;
            held = null;
            MarkDirtyRepaint();
        }

        private void Tick()
        {
            if (held != null) return;
            bool any = false;
            float now = Now;
            for (int i = 0; i < MaxHits; i++)
                if (hits[i].Live) { if (now - hits[i].T0 > hits[i].Life) hits[i].Live = false; else any = true; }
            for (int i = 0; i < bits.Length; i++)
                if (bits[i].Live) { if (now - bits[i].T0 > bits[i].Life) bits[i].Live = false; else any = true; }
            if (any || dirty) { dirty = any; MarkDirtyRepaint(); }
        }

        private bool dirty;

        // ---- Timing tokens --------------------------------------------------------------------------------------------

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

        /// <summary>The head's travel along the stroke. Arc (0 → 1 → 0) is a flash curve, not a travel: it travels Smooth.</summary>
        private static Func<float, float> Easing(string token)
        {
            switch (token)
            {
                case "InOut": return Ease.InOut;
                case "Smooth": case "Arc": return Ease.Smooth;
                case "Back": return Ease.Back;
                case "Snap": return Ease.Snap;
                default: return Ease.Out;
            }
        }

        /// <summary>The share of the path at which the blow meets the target: mid-swing for arcs, the bottom of a chop, the
        /// target for a drive (which runs on past it), the end of a flight, a chakram's centre crossing it.</summary>
        private static float HitShare(HitFxProfile p, Vector2 from, Vector2 to, float tierScale)
        {
            switch (p.Motion)
            {
                case HitFxMotion.Chop: return 0.92f;
                case HitFxMotion.Thrust: case HitFxMotion.Flurry: case HitFxMotion.Prongs: case HitFxMotion.Jab: return DriveHit;
                case HitFxMotion.Projectile: case HitFxMotion.Crush: case HitFxMotion.Swing: case HitFxMotion.Crack:
                case HitFxMotion.Bite: case HitFxMotion.Pummel: case HitFxMotion.Burst:
                    return 1f;
                case HitFxMotion.Spin:
                {
                    float dist = (to - from).magnitude, over = Reach * p.Radius * Mathf.Max(0.3f, tierScale) * SpinOver;
                    return dist / Mathf.Max(1f, dist + over);
                }
                default: return 0.5f;
            }
        }

        /// <summary>The share of the draw at which the head, travelling by <paramref name="ease"/>, first reaches <paramref name="u"/>.</summary>
        private static float TimeAt(Func<float, float> ease, float u)
        {
            for (int k = 1; k <= 64; k++) if (ease(k / 64f) >= u) return k / 64f;
            return 1f;
        }

        private static bool ArcFamily(HitFxMotion m) => m == HitFxMotion.Arc || m == HitFxMotion.Chop || m == HitFxMotion.Reap || m == HitFxMotion.Sweep;
        /// <summary>A head that lands rather than cuts: the crater impact (crush ring, ground shock, cracks).</summary>
        private static bool Blunt(HitFxMotion m) => m == HitFxMotion.Crush || m == HitFxMotion.Swing;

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

        // ---- Motions ----------------------------------------------------------------------------------------------------

        /// <summary>Width multiplier of a straight stroke (a drive, a flight) over an arc's.</summary>
        private const float LineBoost = 1.7f;
        /// <summary>A drive's path runs this far along before it meets the target (and on past it to 1).</summary>
        private const float DriveHit = 0.82f;
        /// <summary>A chakram's centre flies on past the target by this share of the profile's Radius, cutting through.</summary>
        private const float SpinOver = 0.35f;
        /// <summary>A flurry's stabs fan out by these shares of its spread, so the stabs scatter without randomness.</summary>
        private static readonly float[] Scatter = { 0f, 0.8f, -0.65f, 0.35f, -1f, 0.55f };

        /// <summary>The one parameterised curve every stroke rides: an elliptical arc about a pivot (radii Rx, Ry, turned by
        /// Rot) from angle A0 to A1, its radius scaling R0 → R1 along the way (a spiral hook), while the pivot travels from
        /// C to C + Drift. Radius 0 is a straight line (a thrust, a flight); a full turn or more on a travelling pivot is a
        /// thrown spinning ring.</summary>
        private struct Curve
        {
            public Vector2 C, Drift;
            public float Rx, Ry, Rot, A0, A1, R0, R1;
            /// <summary>Stroke width shape: 0 = a crescent pointed at both ends, 1 = heavy at the head (a chop's blade).</summary>
            public float Heavy;
            /// <summary>The head closes to a needle point (a blade tip, an arrowhead) instead of a blunt edge.</summary>
            public bool Point;
            /// <summary>Sweep: the near (lower) side of the half-moon draws wider, as if lying on the ground.</summary>
            public bool Ground;
            /// <summary>A cord's lash: the path waves across its travel by this many px, <see cref="Waves"/> times, still
            /// at both ends (a whip's handle and its snapping tip).</summary>
            public float Wave, Waves;

            public bool Line => R0 == 0f && R1 == 0f;
            public float Turns => Mathf.Abs(A1 - A0) / (Mathf.PI * 2f);
            public Vector2 Pivot(float u) => C + Drift * u;

            public Vector2 At(float u)
            {
                float a = Mathf.LerpUnclamped(A0, A1, u), r = Mathf.LerpUnclamped(R0, R1, u);
                var l = new Vector2(Mathf.Cos(a) * Rx * r, Mathf.Sin(a) * Ry * r);
                float cs = Mathf.Cos(Rot), sn = Mathf.Sin(Rot);
                var at = Pivot(u) + new Vector2(l.x * cs - l.y * sn, l.x * sn + l.y * cs);
                if (Wave == 0f || Drift.sqrMagnitude < 1f) return at;
                var across = new Vector2(-Drift.y, Drift.x).normalized;
                float hold = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(u))), 0.7f);
                return at + across * (Wave * hold * Mathf.Sin(Mathf.PI * 2f * Waves * u));
            }
        }

        private static Vector2 Turn(Vector2 v, float a)
        {
            float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            return new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs);
        }

        /// <summary>Strike <paramref name="i"/> of a hit (and, for Prongs, tine <paramref name="tine"/> of -1, 0, 1):
        /// alternate arc strikes swing back the other way, each a little thinner and turned, so a two-cut katana reads as
        /// two cuts; a flurry's stabs scatter; a volley's shots fly side by side.</summary>
        private static Curve Path(in Hit h, int i, int tine = 0)
        {
            var p = h.P;
            float R = Reach * p.Radius * h.Scale, A = Mathf.Max(10f, p.ArcDegrees) * Mathf.Deg2Rad;
            float side = (h.Dir.x >= 0f ? 1f : -1f) * (i % 2 == 0 ? 1f : -1f);
            float th = Mathf.Atan2(h.Dir.y, h.Dir.x);
            var nrm = new Vector2(-h.Dir.y, h.Dir.x);
            var c = new Curve { Rx = R, Ry = R, R0 = 1f, R1 = 1f };
            switch (p.Motion)
            {
                case HitFxMotion.Thrust: case HitFxMotion.Flurry: case HitFxMotion.Prongs: case HitFxMotion.Jab:
                {
                    // A straight drive along the attack line, through the target and a little past it, needle-pointed.
                    float len = R * (p.Motion == HitFxMotion.Jab ? 0.7f : p.Motion == HitFxMotion.Flurry ? 1.8f : 1.25f);
                    var d = h.Dir;
                    var off = Vector2.zero;
                    if (p.Motion == HitFxMotion.Flurry)
                    {
                        d = Turn(h.Dir, Scatter[i % Scatter.Length] * Mathf.Max(A, 0.9f) * 0.6f);
                        // Spread wide enough that each stab shows past the portrait's edge rather than buried in it.
                        off = nrm * (Scatter[(i + 3) % Scatter.Length] * BoardView.Tile * 0.45f * h.Scale);
                    }
                    else if (p.Motion == HitFxMotion.Prongs && tine != 0)
                    {
                        // Three parallel tines, the outer two set back so the middle one leads.
                        off = nrm * (tine * Mathf.Max(p.Thickness * Px * h.Scale * 1.6f, R * 0.3f * Mathf.Sin(A))) - d * (len * 0.1f);
                        len *= 0.85f;
                    }
                    var tip = h.To + off + d * (len * (1f - DriveHit));
                    c.C = tip - d * len;
                    c.Drift = d * len;
                    c.R0 = c.R1 = 0f;
                    c.Heavy = 1f; c.Point = true;
                    break;
                }
                case HitFxMotion.Projectile:
                {
                    // A flight from the attacker onto the target, a volley's shots side by side, converging as they land.
                    var lane = nrm * ((i - (p.Count - 1) * 0.5f) * 16f * h.Scale);
                    c.C = h.From + lane;
                    c.Drift = h.To + lane * 0.3f - c.C;
                    c.R0 = c.R1 = 0f;
                    c.Heavy = 1f; c.Point = true;
                    break;
                }
                case HitFxMotion.Spin:
                {
                    // A chakram: a point on a spinning ring whose centre flies from the attacker through the target and on.
                    float r = R * 0.45f;
                    var lane = nrm * (i * R * 0.3f * side);
                    c.C = h.From + lane;
                    c.Drift = h.To + lane * 0.4f + h.Dir * (R * SpinOver) - c.C;
                    float turns = Mathf.Max(1.5f, c.Drift.magnitude / (r * 2.2f)) * Mathf.Max(1f, p.ArcDegrees / 360f);
                    c.Rx = c.Ry = r;
                    c.A0 = th;
                    c.A1 = th + side * turns * Mathf.PI * 2f;
                    c.Heavy = 0.25f;
                    break;
                }
                case HitFxMotion.Chop:
                {
                    // Overhead, top-down: a near-vertical chord through the target, bowed by ArcDegrees, landing on it.
                    float half = A * 0.5f, len = R * 1.7f, rr = len * 0.5f / Mathf.Sin(half);
                    var mid = h.To + new Vector2(0f, -len * 0.5f + R * 0.15f) + new Vector2(i * R * 0.18f * side, 0f);
                    c.C = mid - new Vector2(side * rr * Mathf.Cos(half), 0f);
                    c.Rx = c.Ry = rr;
                    c.A0 = side > 0f ? -half : Mathf.PI + half;
                    c.A1 = side > 0f ? half : Mathf.PI - half;
                    c.Rot = 0.12f * side;
                    c.Heavy = 1f;
                    break;
                }
                case HitFxMotion.Reap:
                {
                    // A long hooked crescent: it wraps round behind the target and curls in toward the reaper.
                    c.C = h.To + h.Dir * (R * 0.3f) + nrm * (R * 0.12f * side);
                    float mid = th + Mathf.PI;
                    c.A0 = mid - side * A * 0.5f;
                    c.A1 = mid + side * A * 0.5f;
                    c.R0 = 1.1f; c.R1 = 0.5f;
                    c.Heavy = 0.35f;
                    break;
                }
                case HitFxMotion.Sweep:
                {
                    // A flat half-moon round the target's front, low and wide, near side drawn widest.
                    c.C = h.To + new Vector2(0f, R * 0.12f);
                    c.Rx = R * 1.2f; c.Ry = R * 0.45f;
                    c.A0 = Mathf.PI * 0.5f + side * A * 0.5f;
                    c.A1 = Mathf.PI * 0.5f - side * A * 0.5f;
                    c.Ground = true;
                    break;
                }
                case HitFxMotion.Arc:
                {
                    // A slash crescent across the target, its pivot back toward the attacker.
                    c.C = h.To - h.Dir * (R * 0.55f) + nrm * (i * R * 0.12f * side);
                    float mid = th + i * 0.35f * side;
                    c.A0 = mid - side * A * 0.5f;
                    c.A1 = mid + side * A * 0.5f;
                    break;
                }
                case HitFxMotion.Crush:
                {
                    // A heavy head brought over and down onto the crown of the portrait about a haft pivoting on the
                    // attacker's side; a second blow lands a little further along.
                    float ss = h.Dir.x >= 0f ? 1f : -1f;
                    var at = h.To + new Vector2(i * R * 0.25f * ss, -BoardView.Tile * 0.3f);
                    c.C = at - new Vector2(ss * R, 0f);
                    c.A1 = ss > 0f ? 0f : Mathf.PI;
                    c.A0 = c.A1 - ss * 1.45f;
                    c.Heavy = 1f;
                    break;
                }
                case HitFxMotion.Swing:
                {
                    // A ball on a chain whirled over the top from the attacker's side and down onto the target, the chain
                    // held at a hand between them.
                    var hand = h.To - h.Dir * (R * 0.85f) + new Vector2(0f, -R * 0.3f);
                    var reach = h.To - hand;
                    c.C = hand;
                    c.Rx = c.Ry = reach.magnitude;
                    c.A1 = Mathf.Atan2(reach.y, reach.x);
                    c.A0 = c.A1 - side * A;
                    c.Heavy = 0.6f;
                    break;
                }
                case HitFxMotion.Crack:
                {
                    // A whip's lash out from the attacker's side, waving (ArcDegrees: how many waves) and snapping at
                    // its tip on the target; a bolas's second cord waves the other way, the two crossing.
                    float len = R * 1.6f;
                    c.C = h.To - h.Dir * len;
                    c.Drift = h.Dir * len;
                    c.R0 = c.R1 = 0f;
                    c.Wave = R * 0.24f * side;
                    c.Waves = 0.75f + Mathf.Max(0f, p.ArcDegrees) / 180f;
                    c.Point = true;
                    break;
                }
                case HitFxMotion.Rake:
                {
                    // Claws raked down across the target: Count parallel gouges side by side, Spread apart, each a chord
                    // bowed by ArcDegrees, leaning away from the attacker; a Cross rake leans alternate ones back (an X).
                    float ss = (h.Dir.x >= 0f ? 1f : -1f) * (p.Cross && i % 2 == 1 ? -1f : 1f);
                    var d = Turn(new Vector2(0f, 1f), -ss * (p.Cross ? 0.7f : 0.45f));
                    var across = new Vector2(-d.y, d.x);
                    float len = R * 2.1f, half = Mathf.Max(8f, p.ArcDegrees) * 0.5f * Mathf.Deg2Rad, rr = len * 0.5f / Mathf.Sin(half);
                    float gap = Mathf.Max(p.Thickness * Px * h.Scale * 2.6f, R * 0.26f) * p.Spread;
                    var mid = h.To + across * ((i - (p.Count - 1) * 0.5f) * gap);
                    c.C = mid + across * (rr * Mathf.Cos(half));
                    float a = Mathf.Atan2(-across.y, -across.x);
                    c.Rx = c.Ry = rr;
                    c.A0 = a - half;
                    c.A1 = a + half;
                    c.Point = true;
                    break;
                }
                case HitFxMotion.Bite:
                {
                    // Jaws round the target, closed: strike 0 the upper crescent, strike 1 the lower; DrawHit opens them.
                    // More strikes are more bites, Spread walking each pair across the target (a gnaw).
                    float r = Mathf.Max(R * 0.95f, BoardView.Tile * 0.4f * h.Scale), up = i % 2 == 0 ? -1f : 1f;
                    float walk = (i / 2 - ((p.Count + 1) / 2 - 1) * 0.5f) * r * 0.9f * p.Spread;
                    c.C = h.To + new Vector2(walk, -up * r * 0.45f);
                    c.Rx = r; c.Ry = r * 0.7f;
                    c.A0 = up * Mathf.PI * 0.5f - A * 0.5f;
                    c.A1 = up * Mathf.PI * 0.5f + A * 0.5f;
                    break;
                }
                case HitFxMotion.Pummel:
                {
                    // Fists: short blunt punches onto the near side of the portrait, alternate ones high and low.
                    float len = Mathf.Max(R * 1.4f, BoardView.Tile * 0.6f);
                    var tip = h.To - h.Dir * (BoardView.Tile * 0.22f) + nrm * ((i % 2 == 0 ? -1f : 1f) * BoardView.Tile * 0.2f * h.Scale);
                    c.C = tip - h.Dir * len;
                    c.Drift = h.Dir * len;
                    c.R0 = c.R1 = 0f;
                    c.Heavy = 1f;
                    break;
                }
                case HitFxMotion.Burst:
                {
                    // Magic gathering: a spiral winding in from a wide ring onto the portrait's rim, Count spirals
                    // evenly turned (a tome's three), starting on the attacker's side.
                    c.C = h.To;
                    c.Rx = c.Ry = Mathf.Max(R, BoardView.Tile * 0.55f * h.Scale);
                    c.A0 = th + Mathf.PI + i * Mathf.PI * 2f / Mathf.Max(1, p.Count);
                    c.A1 = c.A0 + (h.Dir.x >= 0f ? 1f : -1f) * Mathf.PI * 1.3f;
                    c.R0 = 1.45f; c.R1 = 0.62f;
                    c.Heavy = 1f;
                    break;
                }
                default: throw new ArgumentOutOfRangeException(nameof(p.Motion), p.Motion, "a hit-FX motion with no drawing");
            }
            return c;
        }

        // ---- Particles --------------------------------------------------------------------------------------------------

        private float Rand(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);

        /// <summary>A free particle slot, or -1 when every pooled particle is flying (the burst is cut short).</summary>
        private int FreeBit()
        {
            float now = Now;
            for (int i = 0; i < bits.Length; i++)
                if (!bits[i].Live || now - bits[i].T0 > bits[i].Life) return i;
            return -1;
        }

        private void Emit(ref Hit h, int count)
        {
            if (count <= 0) return;
            var p = h.P;
            Bit kind;
            switch (p.Particles)
            {
                case "chips": kind = Bit.Chip; break;
                case "splinters": kind = Bit.Splinter; break;
                case "dust": kind = Bit.Dust; break;
                case "embers": kind = Bit.Ember; break;
                case "motes": kind = Bit.Mote; break;
                case "sparks": kind = Bit.Spark; break;
                case "drips": kind = Bit.Drip; break;
                default: return;
            }
            for (int n = 0; n < count; n++)
            {
                int strike = n % Mathf.Max(1, p.Count);
                var path = Path(h, strike);
                float u = h.HitU;
                var at = path.At(u);
                var tan = (path.At(u + 0.02f) - path.At(u - 0.02f)).normalized;
                int slot = FreeBit();
                if (slot < 0) return;
                float spread = kind == Bit.Spark ? 0.6f : 1.3f, ang = Mathf.Atan2(tan.y, tan.x) + Rand(-spread, spread);
                // A blunt blow throws its debris up and out of the crater; magic bursts every way.
                if (Blunt(p.Motion)) ang = -Mathf.PI * 0.5f + Rand(-1.35f, 1.35f);
                else if (kind == Bit.Drip) ang = Mathf.PI * 0.5f + Rand(-1.1f, 1.1f);
                else if (p.Motion == HitFxMotion.Burst) ang = Rand(0f, Mathf.PI * 2f);
                var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                var b = new Particle
                {
                    Live = true, Kind = kind, P0 = Vector2.Lerp(at, h.To, 0.5f) + d * Rand(0f, 10f),
                    T0 = h.T0 + strike * p.Stagger + h.Impact, Rot0 = Rand(0f, Mathf.PI * 2f), Spin = Rand(-12f, 12f),
                };
                switch (kind)
                {
                    case Bit.Spark:
                        b.V0 = d * Rand(650f, 1300f) * h.Scale; b.Life = Rand(0.28f, 0.48f); b.Size = Rand(6f, 9f); b.Drag = 5f;
                        b.Col = Color.Lerp(Palette.Vfx.Spark, h.Tint, Rand(0.35f, 0.75f)); break;
                    case Bit.Chip:
                        b.V0 = d * Rand(300f, 650f) + Vector2.up * -250f; b.Life = Rand(0.4f, 0.6f); b.Size = Rand(12f, 20f); b.Drag = 2f;
                        b.Col = Color.Lerp(h.Tint, h.Accent, Rand(0.2f, 0.7f)); break;
                    case Bit.Splinter:
                        b.V0 = d * Rand(400f, 800f) + Vector2.up * -300f; b.Life = Rand(0.35f, 0.55f); b.Size = Rand(14f, 22f); b.Drag = 2.5f;
                        b.Col = Color.Lerp(Palette.Vfx.Wood, h.Accent, Rand(0.2f, 0.7f)); break;
                    case Bit.Dust:
                        b.V0 = d * Rand(80f, 220f); b.Life = Rand(0.45f, 0.6f); b.Size = Rand(18f, 30f); b.Drag = 3f;
                        b.Col = Palette.Vfx.Dust; break;
                    case Bit.Drip:
                        // Venom: heavy drops shaken off the blow that run down and fall in the hit's accent.
                        b.V0 = d * Rand(60f, 180f); b.Life = Rand(0.55f, 0.75f); b.Size = Rand(7f, 11f); b.Drag = 3f;
                        b.Col = Color.Lerp(h.Accent, h.Tint, Rand(0f, 0.3f)); break;
                    case Bit.Ember:
                        b.V0 = d * Rand(150f, 380f) + Vector2.up * -200f; b.Life = Rand(0.45f, 0.6f); b.Size = Rand(5f, 8f); b.Drag = 2f;
                        b.Col = Color.Lerp(Palette.Vfx.Fire, Palette.Vfx.Spark, Rand(0f, 0.5f)); break;
                    default:
                        b.V0 = d * Rand(90f, 220f) + Vector2.up * -60f; b.Life = Rand(0.45f, 0.6f); b.Size = Rand(6f, 11f); b.Drag = 2.5f;
                        b.Col = Color.Lerp(h.Accent, Color.white, 0.3f); break;
                }
                if (h.Calm) b.Life *= 0.6f;
                bits[slot] = b;
            }
        }

        private void DrawParticle(in Particle b, float t)
        {
            float k = t / b.Life, fade = 1f - k * k;
            float go = (1f - Mathf.Exp(-b.Drag * t)) / b.Drag;
            float fall = b.Kind == Bit.Ember || b.Kind == Bit.Mote || b.Kind == Bit.Dust ? -0.15f : 1f;
            var pos = b.P0 + b.V0 * go + new Vector2(0f, 0.5f * Gravity * fall * t * t);
            var c = b.Col;
            switch (b.Kind)
            {
                case Bit.Spark:
                {
                    var v = b.V0 * Mathf.Exp(-b.Drag * t) + new Vector2(0f, Gravity * t);
                    float speed = v.magnitude;
                    // A dark keel, the hit's colour, then a white-hot sliver: a spark still reads as a spark on a phone.
                    var dir = speed > 1f ? v / speed : Vector2.right;
                    float len = Mathf.Clamp(speed * 0.06f, 12f, 64f), sz = b.Size * (1f - 0.45f * k);
                    mesh.Streak(pos, dir, len * 1.1f, sz * 1.9f, new Color(Shade.r, Shade.g, Shade.b, 0.45f * fade));
                    c.a = fade;
                    mesh.Streak(pos, dir, len, sz * 1.3f, c);
                    mesh.Streak(pos, dir, len * 0.6f, sz * 0.5f, new Color(1f, 1f, 1f, fade));
                    break;
                }
                case Bit.Chip: case Bit.Splinter:
                    c.a = fade;
                    mesh.Chip(pos, b.Size, b.Kind == Bit.Splinter ? 0.18f : 0.6f, b.Rot0 + b.Spin * t, c);
                    break;
                case Bit.Drip:
                {
                    // A teardrop: a dark keel and the drop's colour stretched along its fall, a bright bead at its foot.
                    var v = b.V0 * Mathf.Exp(-b.Drag * t) + new Vector2(0f, Gravity * t);
                    var dir = v.sqrMagnitude > 1f ? v.normalized : Vector2.up;
                    float len = Mathf.Clamp(v.magnitude * 0.05f, b.Size * 1.2f, b.Size * 4f);
                    mesh.Streak(pos, dir, len * 1.1f, b.Size * 1.6f, new Color(Shade.r, Shade.g, Shade.b, 0.45f * fade));
                    mesh.Streak(pos, dir, len, b.Size * 1.2f, new Color(c.r, c.g, c.b, fade));
                    mesh.Disc(pos, b.Size * 0.6f, new Color(1f, 1f, 1f, fade), new Color(c.r, c.g, c.b, 0f));
                    break;
                }
                case Bit.Dust:
                {
                    float r = b.Size * (0.6f + 1.2f * k);
                    mesh.Disc(pos, r, new Color(c.r, c.g, c.b, 0.4f * fade), new Color(c.r, c.g, c.b, 0f));
                    break;
                }
                default:
                {
                    float flick = b.Kind == Bit.Ember ? 0.75f + 0.25f * Mathf.Sin((t + b.Rot0) * 40f) : 1f;
                    mesh.Disc(pos, b.Size * 2.4f, new Color(c.r, c.g, c.b, 0.35f * fade * flick), new Color(c.r, c.g, c.b, 0f));
                    mesh.Disc(pos, b.Size * 0.7f, new Color(1f, 1f, 1f, fade * flick), new Color(c.r, c.g, c.b, 0f));
                    break;
                }
            }
        }

        // ---- Drawing ----------------------------------------------------------------------------------------------------

        private void Draw(MeshGenerationContext ctx)
        {
            mesh.Clear();
            float now = Now;
            for (int i = 0; i < MaxHits; i++)
                if (hits[i].Live && now >= hits[i].T0) DrawHit(hits[i], now - hits[i].T0);
            for (int i = 0; i < bits.Length; i++)
            {
                float t = now - bits[i].T0;
                if (bits[i].Live && t >= 0f && t <= bits[i].Life) DrawParticle(bits[i], t);
            }
            mesh.Flush(ctx);
        }

        private void DrawHit(in Hit h, float t)
        {
            var p = h.P;
            var ease = Easing(p.Ease);
            int tines = p.Motion == HitFxMotion.Prongs ? 1 : 0;
            for (int i = 0; i < p.Count; i++)
            {
                float ti = t - i * p.Stagger;
                if (ti < 0f) continue;
                float draw = Mathf.Clamp01(ti / h.Draw), fade = ti <= h.Draw ? 0f : Mathf.Clamp01((ti - h.Draw) / h.Linger);
                if (fade >= 1f) continue;
                float head = ease(draw);
                float thin = ArcFamily(p.Motion) ? (1f - 0.22f * i) * (i > 0 && p.Count == 2 ? 0.6f : 1f) : p.Motion == HitFxMotion.Rake ? 1.7f : p.Motion == HitFxMotion.Flurry ? 1.4f : 1f;
                if (p.Motion == HitFxMotion.Bite)
                {
                    // The jaws come in already whole, wide apart, and snap shut on the target.
                    var jaw = Path(h, i);
                    jaw.C.y += (i % 2 == 0 ? -1f : 1f) * jaw.Rx * 0.75f * (1f - head);
                    float shown = Mathf.Min(1f, draw * 5f) * (1f - fade);
                    Stroke(h, jaw, 0f, 1f, 1f, shown, false);
                    Fangs(h, jaw, shown);
                    continue;
                }
                for (int tine = -tines; tine <= tines; tine++)
                {
                    var c = Path(h, i, tine);
                    // A spinning ring's trail is its last turn or so; any other stroke trails a share of its whole path.
                    float span = p.Motion == HitFxMotion.Spin ? (0.35f + 0.6f * p.Trail) / Mathf.Max(1f, c.Turns) : 0.25f + 0.7f * p.Trail;
                    // A blunt head's swing always shows its arc coming down, whatever its trail.
                    if (Blunt(p.Motion)) span = Mathf.Max(span, 0.6f);
                    // A flurry's stabs are quick: each keeps most of its line so the scatter reads as several.
                    else if (p.Motion == HitFxMotion.Flurry) span = Mathf.Max(span, 0.75f);
                    float tail = Mathf.Lerp(Mathf.Max(0f, head - span), head, fade * fade);
                    float tw = tine == 0 ? thin : thin * 0.75f;
                    if (p.Motion == HitFxMotion.Projectile)
                    {
                        // A faint thin trail, then the missile itself: Radius long, so a javelin is long and a dart tiny.
                        float body = Mathf.Min(head, Reach * p.Radius * h.Scale / Mathf.Max(1f, c.Drift.magnitude));
                        Stroke(h, c, tail, head, tw * 0.55f, (1f - fade) * 0.85f, false);
                        Stroke(h, c, head - body, head, tw, 1f - fade, true);
                    }
                    else Stroke(h, c, tail, head, tw, 1f - fade, true);
                    if (p.Motion == HitFxMotion.Spin) Spinner(h, c, head, 1f - fade);
                    if (p.Motion == HitFxMotion.Swing) Chain(h, c, head, 1f - fade);
                    if (Blunt(p.Motion) || p.Motion == HitFxMotion.Pummel)
                        {
                        // The head drops away the moment it lands, so the face under it reads.
                        float landed = 1f - Mathf.Clamp01((ti - h.Impact) / 0.12f);
                        float size = p.Motion == HitFxMotion.Pummel ? Mathf.Max(p.Thickness * Px * 0.9f, BoardView.Tile * 0.14f) : Mathf.Max(p.Thickness * Px * 1.7f, BoardView.Tile * 0.16f);
                        Head(h, c.At(head), size * h.Scale, Mathf.Min(1f - fade, landed));
                    }
                }
                // Each punch of a one-two pops where it lands.
                if (p.Motion == HitFxMotion.Pummel) Pop(h, Path(h, i).At(1f), ti - h.Impact, BoardView.Tile * 0.2f * h.Scale);
            }
            DrawImpact(h, t);
        }

        /// <summary>A blunt head (a hammer's, a flail's ball, a fist): a dark backing, a solid tinted body lit from the
        /// top, a white rim.</summary>
        private void Head(in Hit h, Vector2 at, float r, float alpha)
        {
            if (alpha <= 0f || r < 2f) return;
            var tint = h.Tint;
            var lit = Color.Lerp(tint, Color.white, 0.55f);
            mesh.Disc(at, r * 1.7f, new Color(Shade.r, Shade.g, Shade.b, 0.55f * alpha), new Color(Shade.r, Shade.g, Shade.b, 0f));
            mesh.Disc(at, r * 1.9f, new Color(h.Accent.r, h.Accent.g, h.Accent.b, 0.3f * alpha), new Color(h.Accent.r, h.Accent.g, h.Accent.b, 0f));
            // A forged body: the tint darkened toward its edge so the head reads as weight, not a pale bubble.
            mesh.Disc(at, r, new Color(tint.r * 0.8f, tint.g * 0.8f, tint.b * 0.8f, alpha), new Color(tint.r * 0.35f, tint.g * 0.35f, tint.b * 0.35f, alpha));
            mesh.Disc(at - new Vector2(r * 0.3f, r * 0.35f), r * 0.45f, new Color(lit.r, lit.g, lit.b, alpha), new Color(lit.r, lit.g, lit.b, 0f));
            mesh.Ring(at, r, 2.6f * h.Scale, new Color(h.Accent.r, h.Accent.g, h.Accent.b, alpha));
            mesh.Ring(at, r - 2.6f * h.Scale, 1.2f * h.Scale, new Color(1f, 1f, 1f, 0.8f * alpha));
        }

        /// <summary>A flail's chain from the hand at the swing's pivot out to the ball: dark-backed links.</summary>
        private void Chain(in Hit h, Curve c, float u, float alpha)
        {
            if (alpha <= 0f) return;
            var ball = c.At(u);
            const int Links = 7;
            for (int n = 0; n < Links; n++)
            {
                var at = Vector2.Lerp(c.C, ball, n / (float)Links);
                mesh.Disc(at, 5.5f * h.Scale, new Color(Shade.r, Shade.g, Shade.b, 0.7f * alpha), new Color(Shade.r, Shade.g, Shade.b, 0f));
                mesh.Ring(at, 3.2f * h.Scale, 1.6f * h.Scale, new Color(h.Accent.r, h.Accent.g, h.Accent.b, alpha));
            }
        }

        /// <summary>Fangs along a jaw: three teeth pointing in toward its pivot, the middle one longest.</summary>
        private void Fangs(in Hit h, Curve c, float alpha)
        {
            if (alpha <= 0f) return;
            for (int n = 0; n < 3; n++)
            {
                float u = 0.3f + 0.2f * n, len = c.Rx * (n == 1 ? 0.2f : 0.15f), w = h.P.Thickness * Px * h.Scale * 0.8f;
                var at = c.At(u);
                var inward = (c.Pivot(u) - at).normalized;
                mesh.Streak(at + inward * len, inward, len * 1.15f, w * 1.6f, new Color(Shade.r, Shade.g, Shade.b, 0.7f * alpha));
                mesh.Streak(at + inward * len, inward, len, w, new Color(1f, 1f, 1f, alpha));
            }
        }

        /// <summary>A small hard pop <paramref name="since"/> seconds after a blow lands: a ring out, a glint, short rays.</summary>
        private void Pop(in Hit h, Vector2 at, float since, float size)
        {
            float life = h.Calm ? 0.14f : 0.24f, k = since / life;
            if (since < 0f || k >= 1f) return;
            float e = Ease.Out(k), fade = 1f - k * k;
            var hot = Color.Lerp(h.Accent, Color.white, 0.5f);
            mesh.Ring(at, size * (0.35f + 0.9f * e), (6f * (1f - k) + 2f) * h.Scale, new Color(h.Tint.r, h.Tint.g, h.Tint.b, fade));
            mesh.Star(at, size * 1.3f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 1.6f + 0.15f)), 0.4f + k, new Color(hot.r, hot.g, hot.b, fade));
            for (int n = 0; n < 5; n++)
            {
                float ang = n * Mathf.PI * 0.4f + 0.2f;
                var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                mesh.Streak(at + d * size * (0.5f + 0.7f * e), d, size * 0.5f * (1f - k), 4f * h.Scale, new Color(1f, 1f, 1f, fade));
            }
        }

        /// <summary>Copies the stroke's widths and alphas, scaled, into the scratch arrays and draws one ribbon layer.</summary>
        private void Layer(Vector2[] at, float wMul, float aMul, Color hot, Color body, float glow)
        {
            for (int k = 0; k < Samples; k++) { w2[k] = wid[k] * wMul; a2[k] = alp[k] * aMul; }
            mesh.Ribbon(at, w2, a2, Samples, hot, body, glow);
        }

        /// <summary>One tapered stroke from path share <paramref name="u0"/> to <paramref name="u1"/>, built in layers so it
        /// cuts against any board: a dark contrast halo, a broad accent afterglow, a short smear behind the head, the
        /// saturated tint body with a crisp edge, a white-hot core, a bright leading edge on its outer rim, and (while it
        /// moves, when <paramref name="flare"/>) a flare riding its head.</summary>
        private void Stroke(in Hit h, Curve c, float u0, float u1, float thin, float alpha, bool flare)
        {
            if (u1 - u0 < 0.005f || alpha <= 0f) return;
            var p = h.P;
            bool line = c.Line;
            // A jaw is whole from end to end; every other stroke fades in from its tail.
            float ramp = p.Motion == HitFxMotion.Bite ? 0f : 0.9f;
            // A straight line has no sweep to carry it: it draws fuller so a needle still reads on a phone.
            float w = p.Thickness * Px * h.Scale * thin * (line ? LineBoost : 1f);
            for (int k = 0; k < Samples; k++)
            {
                float s = k / (float)(Samples - 1), u = Mathf.Lerp(u0, u1, s);
                pts[k] = c.At(u);
                // Crescent: pointed tail and head, fullest two-thirds along. Heavy: the bulk rides the head (a blade).
                float crescent = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(s, 0.8f))), 0.85f);
                float heavy = Mathf.Pow(s, 0.55f) * (1f - (c.Point ? 1f : 0.65f) * Mathf.Pow(s, c.Point ? 12f : 8f));
                float shape = Mathf.Lerp(crescent, heavy, c.Heavy);
                if (c.Ground) shape *= 0.55f + 0.45f * Mathf.Max(0f, Mathf.Sin(Mathf.LerpUnclamped(c.A0, c.A1, u)));
                wid[k] = Mathf.Max(0.6f, w * shape);
                alp[k] = alpha * Mathf.Pow(s, ramp);
                // The outward side, away from the pivot: where the leading edge rides and away from which the smear lags.
                var away = pts[k] - c.Pivot(u);
                aux[k] = line || away.sqrMagnitude < 1f ? Vector2.zero : away.normalized;
            }
            if (c.Ground) mesh.Fan(c.C, pts, alp, Samples, new Color(h.Tint.r, h.Tint.g, h.Tint.b, 0.16f * alpha));
            var body = h.Tint;
            var hot = Color.Lerp(body, Color.white, 0.45f);
            Layer(pts, 2.1f, 0.6f, Shade, new Color(Shade.r, Shade.g, Shade.b, 0.9f), 1.5f);
            Layer(pts, 3.2f, 0.3f, h.Accent, new Color(body.r, body.g, body.b, 0.7f), 1.7f);
            // The smear: a soft band of the tint lagging inside the head third, as if the blade blurred through the air.
            for (int k = 0; k < Samples; k++) pts[k] -= aux[k] * wid[k] * 1.1f;
            for (int k = 0; k < Samples; k++) { float s = k / (float)(Samples - 1); alp[k] *= Mathf.SmoothStep(0f, 1f, (s - 0.55f) / 0.45f); }
            if (!line) Layer(pts, 2.4f, 0.35f, body, new Color(body.r, body.g, body.b, 0.8f), 1.4f);
            for (int k = 0; k < Samples; k++)
            {
                float s = k / (float)(Samples - 1);
                pts[k] += aux[k] * wid[k] * 1.1f;
                alp[k] = alpha * Mathf.Pow(s, ramp);
            }
            Layer(pts, 1f, 1f, hot, new Color(body.r, body.g, body.b, 1f), 1.15f);
            Layer(pts, 0.38f, 1f, Color.white, new Color(hot.r, hot.g, hot.b, 1f), 1.3f);
            if (!line)
            {
                // The leading edge: a crisp white line on the outer rim, brightest at the head.
                for (int k = 0; k < Samples; k++)
                {
                    float s = k / (float)(Samples - 1);
                    aux[k] = pts[k] + aux[k] * wid[k] * 0.42f;
                    w2[k] = Mathf.Min(wid[k] * 0.35f, 2.6f * h.Scale) + 0.6f;
                    a2[k] = alpha * Mathf.Pow(s, 1.6f);
                }
                mesh.Ribbon(aux, w2, a2, Samples, Color.white, new Color(1f, 1f, 1f, 1f), 1.6f);
            }
            if (flare && alpha >= 0.99f && u1 < 0.999f)
            {
                var tip = pts[Samples - 1];
                var back = (pts[Samples - 1] - pts[Samples - 4]).normalized;
                mesh.Disc(tip, w * 3.4f, new Color(h.Accent.r, h.Accent.g, h.Accent.b, 0.5f), new Color(body.r, body.g, body.b, 0f));
                mesh.Disc(tip, w * 1.2f, new Color(1f, 1f, 1f, 1f), new Color(1f, 1f, 1f, 0f));
                if (line)
                {
                    // Speed lines either side of a drive or a flight's head.
                    var nr = new Vector2(-back.y, back.x) * (w * 0.9f + 3f);
                    var col = new Color(hot.r, hot.g, hot.b, 0.8f);
                    mesh.Streak(tip - back * w + nr, back, w * 7f, 2.5f * h.Scale, col);
                    mesh.Streak(tip - back * w - nr, back, w * 7f, 2.5f * h.Scale, col);
                }
            }
        }

        /// <summary>A thrown spinning ring at its pivot: a dark backing, the tinted rim, a white edge and blades turning with it.</summary>
        private void Spinner(in Hit h, Curve c, float u, float alpha)
        {
            if (alpha <= 0f) return;
            var at = c.Pivot(u);
            float r = c.Rx * Mathf.LerpUnclamped(c.R0, c.R1, u), a = Mathf.LerpUnclamped(c.A0, c.A1, u);
            var tint = h.Tint;
            mesh.Disc(at, r * 1.5f, new Color(Shade.r, Shade.g, Shade.b, 0.45f * alpha), new Color(Shade.r, Shade.g, Shade.b, 0f));
            mesh.Ring(at, r, 2f + h.P.Thickness * h.Scale * 0.9f, new Color(tint.r, tint.g, tint.b, alpha));
            mesh.Ring(at, r, 1.6f * h.Scale, new Color(1f, 1f, 1f, alpha));
            mesh.Star(at, r * 1.25f, a, new Color(h.Accent.r, h.Accent.g, h.Accent.b, alpha));
        }

        /// <summary>The blow landing, kept off the target's portrait so it still shows who was hit: a quick white frame round
        /// the portrait, a halo glowing round (not over) it, a shock ring and rays bursting out from its edge, a small
        /// puncture where a drive or a flight goes in, then the profile's mark.</summary>
        private void DrawImpact(in Hit h, float t)
        {
            var p = h.P;
            float since = t - h.Impact;
            if (since < 0f) return;
            float R = Reach * p.Radius * h.Scale;
            var at = h.To;
            if (p.Flash > 0f)
            {
                const float FlashLife = 0.2f;
                float k = since / FlashLife;
                if (k < 1f)
                {
                    float a = p.Flash * (1f - k) * (h.Calm ? 0.6f : 1f), hard = Mathf.Min(1f, a * 2.4f), e = Ease.Out(k);
                    var tint = h.Tint;
                    float glow = BoardView.Tile * (0.08f + 0.14f * p.Flash) * h.Scale;
                    mesh.Ring(at, Hole + glow, glow, new Color(tint.r, tint.g, tint.b, hard * 0.85f));
                    if (k < 0.5f) mesh.Frame(at, Hole, (3f + 5f * p.Flash) * h.Scale, new Color(1f, 1f, 1f, hard * (1f - 2f * k)));
                    mesh.Ring(at, Hole + R * 0.55f * e, (3f + 6f * p.Flash) * h.Scale, new Color(h.Accent.r, h.Accent.g, h.Accent.b, a));
                    float th = Mathf.Atan2(h.Dir.y, h.Dir.x);
                    for (int n = 0; n < 6; n++)
                    {
                        // Rays fanning out of the portrait's far side, the way the blow pushes through.
                        float ang = th + (n - 2.5f) * 0.42f;
                        var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                        mesh.Streak(at + d * (Hole + R * 0.45f * e), d, R * 0.4f * (1f - k), 5f * h.Scale, new Color(1f, 1f, 1f, hard));
                    }
                    var first = Path(h, 0);
                    if (first.Line)
                    {
                        float pr = (5f + 9f * p.Flash) * h.Scale * (1f + 0.5f * e);
                        var hit = first.At(h.HitU);
                        mesh.Disc(hit, pr * 3f, new Color(tint.r, tint.g, tint.b, hard * 0.6f), new Color(tint.r, tint.g, tint.b, 0f));
                        mesh.Disc(hit, pr, new Color(1f, 1f, 1f, hard), new Color(1f, 1f, 1f, 0f));
                    }
                }
            }
            if (Blunt(p.Motion)) Crater(h, since, R);
            else if (p.Motion == HitFxMotion.Burst && !h.Bare) Bloom(h, since, R);
            else if (p.Motion == HitFxMotion.Bite)
            {
                // The crunch where the jaws meet, either side of the portrait.
                float r = Path(h, 0).Rx * 0.95f, size = BoardView.Tile * 0.22f * h.Scale;
                Pop(h, at + new Vector2(r, 0f), since, size);
                Pop(h, at - new Vector2(r, 0f), since, size);
            }
            DrawMark(h, since, R);
        }

        /// <summary>A blunt blow's crater: a hard crush band hugging the portrait, a flat shock running out along the
        /// ground under it, and jagged fissures out of its edge with a hot seam in each.</summary>
        private void Crater(in Hit h, float since, float R)
        {
            float life = h.Calm ? 0.25f : 0.55f, k = since / life;
            if (k >= 1f) return;
            float e = Ease.Out(k), fade = 1f - k * k;
            var hot = Color.Lerp(h.Accent, Color.white, 0.5f);
            var at = h.To;
            mesh.Ring(at, Hole + 4f + R * 0.18f * e, (6f + h.P.Thickness * 1.6f * (1f - k)) * h.Scale, new Color(h.Accent.r, h.Accent.g, h.Accent.b, fade));
            var ground = at + new Vector2(0f, Hole * 0.95f);
            mesh.Ring(ground, R * (0.2f + 0.9f * e), (22f * (1f - k) + 3f) * h.Scale, new Color(Shade.r, Shade.g, Shade.b, 0.7f * fade), 0.32f);
            mesh.Ring(ground, R * (0.35f + 1.3f * e), (8f * (1f - k) + 2f) * h.Scale, new Color(hot.r, hot.g, hot.b, 0.9f * fade), 0.32f);
            float L = R * 0.95f * Mathf.Min(1f, k * 5f);
            for (int n = 0; n < 6; n++)
            {
                float ang = n * Mathf.PI / 3f + 0.35f + 0.25f * Mathf.Sin(n * 2.3f);
                var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                var nr = new Vector2(-d.y, d.x);
                float jag = R * 0.09f * (n % 2 == 0 ? 1f : -1f);
                pts[0] = at + d * (Hole + 2f);
                pts[1] = pts[0] + d * (L * 0.4f) + nr * jag;
                pts[2] = pts[1] + d * (L * 0.35f) - nr * (jag * 1.3f);
                pts[3] = pts[2] + d * (L * 0.25f) + nr * (jag * 0.6f);
                for (int m = 0; m < 4; m++) { wid[m] = (24f - 5f * m) * h.Scale; alp[m] = fade; }
                mesh.Ribbon(pts, wid, alp, 4, Shade, new Color(Shade.r, Shade.g, Shade.b, 1f), 1.6f);
                for (int m = 0; m < 4; m++) wid[m] *= 0.55f;
                var seam = Color.Lerp(h.Accent, Color.white, 0.2f);
                mesh.Ribbon(pts, wid, alp, 4, new Color(seam.r, seam.g, seam.b, 1f), new Color(h.Accent.r, h.Accent.g, h.Accent.b, 1f), 1.4f);
            }
        }

        /// <summary>A magic burst in the hit's element: a thick soft band of it swelling round the portrait (not over it),
        /// a bright ring racing out and petals of light, more of them for a many-cast weapon.</summary>
        private void Bloom(in Hit h, float since, float R)
        {
            float life = h.Calm ? 0.25f : 0.5f, k = since / life;
            if (k >= 1f) return;
            float e = Ease.Out(k), fade = 1f - k * k;
            var tint = h.Tint;
            var hot = Color.Lerp(tint, Color.white, 0.5f);
            var at = h.To;
            mesh.Ring(at, Hole + R * (0.15f + 0.35f * e), R * 0.4f * (1f - 0.6f * k), new Color(tint.r, tint.g, tint.b, 0.75f * fade));
            mesh.Ring(at, Hole + R * (0.2f + 0.9f * e), (5f * (1f - k) + 2f) * h.Scale, new Color(hot.r, hot.g, hot.b, fade));
            int rays = 8 + 4 * (h.P.Count - 1);
            for (int n = 0; n < rays; n++)
            {
                float ang = n * Mathf.PI * 2f / rays + 0.2f, lng = n % 2 == 0 ? 1f : 0.6f;
                var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                var p0 = at + d * (Hole + R * 0.5f * e * lng);
                mesh.Streak(p0, d, R * 0.7f * lng * (1f - k), 10f * h.Scale, new Color(tint.r, tint.g, tint.b, fade));
                mesh.Streak(p0, d, R * 0.45f * lng * (1f - k), 3.5f * h.Scale, new Color(1f, 1f, 1f, fade));
            }
        }

        private void DrawMark(in Hit h, float since, float R)
        {
            var p = h.P;
            float life = h.Calm ? 0.2f : 0.45f, k = since / life;
            if (p.Mark == "none" || k >= 1f) return;
            float fade = 1f - k * k;
            var hot = Color.Lerp(h.Accent, Color.white, 0.6f);
            var path = Path(h, 0);
            switch (p.Mark)
            {
                case "split":
                {
                    // The chop's cleft: two bright lips open sideways from the cut line, a short crack either end.
                    var a = path.At(0.55f); var b = path.At(1f);
                    var along = (b - a).normalized; var across = new Vector2(-along.y, along.x);
                    float open = (h.Calm ? 4f : 4f + 14f * Ease.Out(k)) * h.Scale;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        for (int n = 0; n < Samples; n++)
                        {
                            float u = n / (float)(Samples - 1);
                            pts[n] = Vector2.Lerp(a, b + along * R * 0.2f, u) + across * (s * open * Mathf.Sin(Mathf.PI * u));
                            wid[n] = (3f + 4f * Mathf.Sin(Mathf.PI * u)) * h.Scale;
                            alp[n] = fade;
                        }
                        mesh.Ribbon(pts, wid, alp, Samples, new Color(1f, 1f, 1f, 1f), new Color(h.Tint.r, h.Tint.g, h.Tint.b, 0.9f), 2.4f);
                    }
                    mesh.Streak(h.To + across * (open + 6f), across, 26f * h.Scale, 5f, new Color(hot.r, hot.g, hot.b, fade));
                    mesh.Streak(h.To - across * (open + 6f), -across, 26f * h.Scale, 5f, new Color(hot.r, hot.g, hot.b, fade));
                    break;
                }
                case "glint":
                {
                    var at = path.At(1f);
                    float pop = Mathf.Sin(Mathf.PI * Mathf.Clamp01(k * 1.4f));
                    mesh.Star(at, R * 0.5f * pop, k * 1.2f, new Color(hot.r, hot.g, hot.b, fade));
                    break;
                }
                case "snap":
                    for (int n = 0; n < 6; n++)
                    {
                        float ang = n * Mathf.PI / 3f + 0.3f;
                        var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                        mesh.Streak(h.To + d * R * (0.2f + 0.4f * Ease.Out(k)), d, R * 0.25f, 5f, new Color(hot.r, hot.g, hot.b, fade));
                    }
                    break;
                case "shockwave":
                    mesh.Ring(h.To, R * (0.3f + 1.1f * Ease.Out(k)), 10f * (1f - k) + 2f, new Color(hot.r, hot.g, hot.b, 0.8f * fade));
                    break;
                case "crescent":
                {
                    // The whole swing left hanging as a pale crescent that drifts outward and thins away.
                    var ghost = path;
                    float grow = 1f + (h.Calm ? 0f : 0.12f * Ease.Out(k));
                    ghost.R0 *= grow; ghost.R1 *= grow;
                    for (int n = 0; n < Samples; n++)
                    {
                        float u = n / (float)(Samples - 1);
                        pts[n] = ghost.At(u);
                        wid[n] = Mathf.Max(0.6f, p.Thickness * Px * h.Scale * 1.3f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * u)), 1.2f) * (1f - 0.6f * k));
                        alp[n] = 0.55f * fade;
                    }
                    mesh.Ribbon(pts, wid, alp, Samples, new Color(hot.r, hot.g, hot.b, 1f), new Color(h.Accent.r, h.Accent.g, h.Accent.b, 0.7f), 2.6f);
                    break;
                }
            }
        }
    }
}
