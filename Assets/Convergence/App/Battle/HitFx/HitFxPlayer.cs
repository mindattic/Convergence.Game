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
        public HitFxBeat(float duration, float impact, float hitStop, float shake) { Duration = duration; Impact = impact; HitStop = hitStop; Shake = shake; }
    }

    /// <summary>
    /// GG-T3131 (GG-T3128 step 3): the procedural hit-FX renderer, one per BattleScreen, on its own element in
    /// <see cref="BoardView.FxLayer"/>. <see cref="Play"/> draws a <see cref="HitFxProfile"/> from an attacker point to a
    /// target point: tapered gradient strokes (white-hot core, tint body, soft glow) that sweep and trail off, an impact
    /// flash and ring, the profile's mark and a burst from a pooled particle emitter capped at <see cref="MaxParticles"/>.
    /// Everything is a closed-form function of time since Play (particles too), so a frame can be held for capture
    /// (<see cref="Hold"/>). Motions dispatch through one switch onto one parameterised curve; the arc family (Arc, Chop,
    /// Reap, Sweep) is drawn here, every other motion falls back to Arc until its own task (GG-T3132 on).
    /// </summary>
    public sealed class HitFxPlayer : VisualElement
    {
        public const int MaxParticles = 48;
        private const int MaxHits = 8, Samples = 40;
        /// <summary>A profile's Radius 1 in board px.</summary>
        private const float Reach = BoardView.Tile * 0.95f;
        /// <summary>A profile's Thickness 1 in board px of stroke body.</summary>
        private const float Px = 3f;
        private const float Gravity = 900f;
        private static readonly Color Shade = new Color(0.04f, 0.05f, 0.1f, 1f);

        private struct Hit
        {
            public bool Live;
            public HitFxProfile P;
            public Vector2 From, To, Dir;
            public Color Tint, Accent;
            public float T0, Draw, Linger, Life, Scale, Impact;
            public bool Calm;
        }

        private enum Bit : byte { Spark, Chip, Splinter, Dust, Ember, Mote }

        private struct Particle
        {
            public bool Live;
            public Bit Kind;
            public Vector2 P0, V0;
            public float T0, Life, Size, Rot0, Spin, Drag;
            public Color Col;
        }

        private readonly Hit[] hits = new Hit[MaxHits];
        private readonly Particle[] bits = new Particle[MaxParticles];
        private readonly HitFxMesh mesh = new HitFxMesh();
        private readonly Vector2[] pts = new Vector2[Samples];
        private readonly float[] wid = new float[Samples], alp = new float[Samples];
        private readonly System.Random rng = new System.Random(3131);
        private float? held;

        public HitFxPlayer()
        {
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

        public HitFxBeat Play(HitFxProfile p, Vector2 from, Vector2 to, DamageType element, float tierScale, bool reduceMotion)
        {
            if (p == null) return default;
            if (held != null) Hold(-1f);
            float draw = Seconds(p.Duration) * (reduceMotion ? 0.75f : 1f);
            float linger = (0.14f + 0.32f * p.Trail) * (reduceMotion ? 0.5f : 1f);
            float strikes = (p.Count - 1) * p.Stagger;
            float impact = draw * ImpactShare(p.Motion);
            float marks = p.Mark == "none" ? 0f : reduceMotion ? 0.2f : 0.45f;
            float life = strikes + draw + Mathf.Max(linger, impact - draw + marks) + (p.ParticleCount > 0 ? (reduceMotion ? 0.3f : 0.6f) : 0f);
            var dir = to - from;
            dir = dir.sqrMagnitude < 1f ? Vector2.right : dir.normalized;
            var hit = new Hit
            {
                Live = true, P = p, From = from, To = to, Dir = dir,
                Tint = Tint(p.Tint, element, Palette.Vfx.Steel), T0 = Now, Draw = Mathf.Max(0.04f, draw), Linger = linger,
                Life = life, Scale = Mathf.Max(0.3f, tierScale), Impact = impact, Calm = reduceMotion,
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
            return new HitFxBeat(life, impact, p.HitStop, reduceMotion ? 0f : p.Shake);
        }

        public void Clear()
        {
            for (int i = 0; i < MaxHits; i++) hits[i].Live = false;
            for (int i = 0; i < MaxParticles; i++) bits[i].Live = false;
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
            for (int i = 0; i < MaxParticles; i++)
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

        /// <summary>The share of the draw at which the blade meets the target: mid-swing for arcs, the bottom of a chop.</summary>
        private static float ImpactShare(HitFxMotion m) => m == HitFxMotion.Chop ? 0.92f : 0.5f;

        private static Color Tint(string t, DamageType element, Color fallback)
        {
            switch (t)
            {
                case "steel": return Palette.Vfx.Steel;
                case "white": return Palette.White;
                case "element": return Palette.Element(element);
            }
            return t != null && ColorUtility.TryParseHtmlString(t, out var c) ? c : fallback;
        }

        // ---- Motions ----------------------------------------------------------------------------------------------------

        /// <summary>The one parameterised curve every arc-family stroke rides: an elliptical arc about <see cref="C"/>
        /// (radii Rx, Ry, turned by Rot) from angle A0 to A1, its radius scaling R0 → R1 along the way (a spiral hook).</summary>
        private struct Curve
        {
            public Vector2 C;
            public float Rx, Ry, Rot, A0, A1, R0, R1;
            /// <summary>Stroke width shape: 0 = a crescent pointed at both ends, 1 = heavy at the head (a chop's blade).</summary>
            public float Heavy;
            /// <summary>Sweep: the near (lower) side of the half-moon draws wider, as if lying on the ground.</summary>
            public bool Ground;

            public Vector2 At(float u)
            {
                float a = Mathf.LerpUnclamped(A0, A1, u), r = Mathf.LerpUnclamped(R0, R1, u);
                var l = new Vector2(Mathf.Cos(a) * Rx * r, Mathf.Sin(a) * Ry * r);
                float cs = Mathf.Cos(Rot), sn = Mathf.Sin(Rot);
                return C + new Vector2(l.x * cs - l.y * sn, l.x * sn + l.y * cs);
            }
        }

        /// <summary>Strike <paramref name="i"/> of a hit: alternate strikes swing back the other way, each a little thinner
        /// and turned, so a two-cut katana reads as two cuts.</summary>
        private static Curve Path(in Hit h, int i)
        {
            var p = h.P;
            float R = Reach * p.Radius * h.Scale, A = Mathf.Max(10f, p.ArcDegrees) * Mathf.Deg2Rad;
            float side = (h.Dir.x >= 0f ? 1f : -1f) * (i % 2 == 0 ? 1f : -1f);
            float th = Mathf.Atan2(h.Dir.y, h.Dir.x);
            var nrm = new Vector2(-h.Dir.y, h.Dir.x);
            var c = new Curve { Rx = R, Ry = R, R0 = 1f, R1 = 1f };
            switch (p.Motion)
            {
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
                default:
                {
                    // Arc: a slash crescent across the target, its pivot back toward the attacker.
                    c.C = h.To - h.Dir * (R * 0.55f) + nrm * (i * R * 0.12f * side);
                    float mid = th + i * 0.35f * side;
                    c.A0 = mid - side * A * 0.5f;
                    c.A1 = mid + side * A * 0.5f;
                    break;
                }
            }
            return c;
        }

        // ---- Particles --------------------------------------------------------------------------------------------------

        private float Rand(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);

        /// <summary>A free particle slot, or -1 when all <see cref="MaxParticles"/> are flying (the burst is cut short).</summary>
        private int FreeBit()
        {
            float now = Now;
            for (int i = 0; i < MaxParticles; i++)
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
                default: return;
            }
            for (int n = 0; n < count; n++)
            {
                int strike = n % Mathf.Max(1, p.Count);
                var path = Path(h, strike);
                float u = ImpactShare(p.Motion);
                var at = path.At(u);
                var tan = (path.At(u + 0.02f) - path.At(u - 0.02f)).normalized;
                int slot = FreeBit();
                if (slot < 0) return;
                float spread = kind == Bit.Spark ? 0.6f : 1.3f, ang = Mathf.Atan2(tan.y, tan.x) + Rand(-spread, spread);
                var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                var b = new Particle
                {
                    Live = true, Kind = kind, P0 = Vector2.Lerp(at, h.To, 0.5f) + d * Rand(0f, 10f),
                    T0 = h.T0 + strike * p.Stagger + h.Impact, Rot0 = Rand(0f, Mathf.PI * 2f), Spin = Rand(-12f, 12f),
                };
                switch (kind)
                {
                    case Bit.Spark:
                        b.V0 = d * Rand(700f, 1400f) * h.Scale; b.Life = Rand(0.22f, 0.42f); b.Size = Rand(3f, 5.5f); b.Drag = 5f;
                        b.Col = Color.Lerp(Palette.Vfx.Spark, h.Accent, Rand(0f, 0.5f)); break;
                    case Bit.Chip:
                        b.V0 = d * Rand(300f, 650f) + Vector2.up * -250f; b.Life = Rand(0.4f, 0.6f); b.Size = Rand(9f, 15f); b.Drag = 2f;
                        b.Col = Color.Lerp(Palette.Vfx.Wood, h.Accent, Rand(0f, 0.4f)); break;
                    case Bit.Splinter:
                        b.V0 = d * Rand(400f, 800f) + Vector2.up * -300f; b.Life = Rand(0.35f, 0.55f); b.Size = Rand(14f, 22f); b.Drag = 2.5f;
                        b.Col = Color.Lerp(Palette.Vfx.Wood, h.Accent, Rand(0.2f, 0.7f)); break;
                    case Bit.Dust:
                        b.V0 = d * Rand(80f, 220f); b.Life = Rand(0.45f, 0.6f); b.Size = Rand(18f, 30f); b.Drag = 3f;
                        b.Col = Palette.Vfx.Dust; break;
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
                    c.a = fade;
                    mesh.Streak(pos, speed > 1f ? v / speed : Vector2.right, Mathf.Clamp(speed * 0.045f, 6f, 42f), b.Size * (1f - 0.5f * k), c);
                    break;
                }
                case Bit.Chip: case Bit.Splinter:
                    c.a = fade;
                    mesh.Chip(pos, b.Size, b.Kind == Bit.Splinter ? 0.18f : 0.6f, b.Rot0 + b.Spin * t, c);
                    break;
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
            for (int i = 0; i < MaxParticles; i++)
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
            float span = 0.25f + 0.7f * p.Trail;
            for (int i = 0; i < p.Count; i++)
            {
                float ti = t - i * p.Stagger;
                if (ti < 0f) continue;
                float draw = Mathf.Clamp01(ti / h.Draw), fade = ti <= h.Draw ? 0f : Mathf.Clamp01((ti - h.Draw) / h.Linger);
                if (fade >= 1f) continue;
                float head = ease(draw);
                float tail = Mathf.Max(0f, head - span);
                tail = Mathf.Lerp(tail, head, fade * fade);
                float thin = (1f - 0.22f * i) * (i > 0 && p.Count == 2 ? 0.6f : 1f);
                Stroke(h, Path(h, i), tail, head, thin, 1f - fade);
            }
            DrawImpact(h, t);
        }

        /// <summary>One tapered stroke from path share <paramref name="u0"/> to <paramref name="u1"/>: a wide, faint
        /// afterglow under a crisp tinted blade with a white-hot edge, and a flare riding its head while it moves.</summary>
        private void Stroke(in Hit h, Curve c, float u0, float u1, float thin, float alpha)
        {
            if (u1 - u0 < 0.01f || alpha <= 0f) return;
            var p = h.P;
            float w = p.Thickness * Px * h.Scale * thin;
            for (int k = 0; k < Samples; k++)
            {
                float s = k / (float)(Samples - 1), u = Mathf.Lerp(u0, u1, s);
                pts[k] = c.At(u);
                // Crescent: pointed tail and head, fullest two-thirds along. Heavy: the bulk rides the head (a blade).
                float crescent = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(s, 0.8f))), 0.85f);
                float shape = Mathf.Lerp(crescent, Mathf.Pow(s, 0.55f) * (1f - 0.65f * Mathf.Pow(s, 8f)), c.Heavy);
                if (c.Ground) shape *= 0.55f + 0.45f * Mathf.Max(0f, Mathf.Sin(Mathf.LerpUnclamped(c.A0, c.A1, u)));
                wid[k] = Mathf.Max(0.6f, w * shape);
                alp[k] = alpha * Mathf.Pow(s, 0.6f);
            }
            if (c.Ground) mesh.Fan(c.C, pts, alp, Samples, new Color(h.Tint.r, h.Tint.g, h.Tint.b, 0.16f * alpha));
            var body = h.Tint;
            var hot = Color.Lerp(h.Accent, Color.white, 0.75f);
            // A soft shade under the blade, dropped a little, so steel and white still cut against a pale tile.
            var drop = new Vector2(0f, w * 0.35f + 2f);
            for (int k = 0; k < Samples; k++) { pts[k] += drop; wid[k] *= 1.5f; alp[k] *= 0.4f; }
            mesh.Ribbon(pts, wid, alp, Samples, Shade, new Color(Shade.r, Shade.g, Shade.b, 0.8f), 1.8f);
            // Afterglow: broad, faint, the accent's colour.
            for (int k = 0; k < Samples; k++) { pts[k] -= drop; wid[k] *= 2.6f / 1.5f; alp[k] *= 0.75f; }
            mesh.Ribbon(pts, wid, alp, Samples, new Color(h.Accent.r, h.Accent.g, h.Accent.b, 1f), new Color(body.r, body.g, body.b, 0.6f), 1.6f);
            for (int k = 0; k < Samples; k++) { wid[k] /= 2.6f; alp[k] /= 0.3f; }
            mesh.Ribbon(pts, wid, alp, Samples, hot, new Color(body.r, body.g, body.b, 0.95f), 2.2f);
            if (alpha >= 0.99f && u1 < 0.999f)
            {
                var tip = pts[Samples - 1];
                mesh.Disc(tip, w * 2.2f, new Color(1f, 1f, 1f, 0.85f), new Color(h.Accent.r, h.Accent.g, h.Accent.b, 0f));
            }
        }

        /// <summary>The blow landing: a flash and a fast ring at the target, then the profile's mark.</summary>
        private void DrawImpact(in Hit h, float t)
        {
            var p = h.P;
            float since = t - h.Impact;
            if (since < 0f) return;
            float R = Reach * p.Radius * h.Scale;
            var at = h.To;
            if (p.Flash > 0f)
            {
                const float FlashLife = 0.16f;
                float k = since / FlashLife;
                if (k < 1f)
                {
                    float a = p.Flash * (1f - k) * (h.Calm ? 0.6f : 1f);
                    mesh.Disc(at, R * (0.35f + 0.45f * Ease.Out(k)) * (0.6f + p.Flash),
                        new Color(1f, 1f, 1f, Mathf.Min(1f, a * 1.8f)), new Color(h.Accent.r, h.Accent.g, h.Accent.b, 0f));
                    mesh.Ring(at, R * (0.2f + 0.7f * Ease.Out(k)), 6f + 10f * p.Flash, new Color(h.Accent.r, h.Accent.g, h.Accent.b, a));
                }
            }
            DrawMark(h, since, R);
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
