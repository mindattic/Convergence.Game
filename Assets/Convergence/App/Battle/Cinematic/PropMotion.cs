using System;
using System.Collections;
using System.Collections.Generic;
using Convergence.App.Dev;
using UnityEngine;

namespace Convergence.App
{
    /// <summary>GG-T3690: what a cast prop does between its "from" and "to" points (<see cref="PropMotion"/>).</summary>
    public enum PropMove { FlyTo, Orbit, Rain, Burst, HoverBob, Rise, Slam }

    /// <summary>GG-T3690: a prop's pose at one moment of a <see cref="PropMove"/>, in its parent's space; <see cref="Scale"/>
    /// multiplies the prop's own scale.</summary>
    public struct PropPose
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public float Scale, Alpha;
    }

    /// <summary>
    /// GG-T3690 (docs/FEEL_LAB.md "Prop Lab"): the motions a cast cinematic runs on a <see cref="CastProps"/> prop. Each is a
    /// pure function of its share of the run (<see cref="Evaluate"/>): the same inputs give the same pose on every device,
    /// so a replay plays alike. Distances are in board tiles times <c>tile</c>, so the same motion reads alike in the Prop
    /// Lab (a tile is 1 unit) and in the cinematic's rig (a tile is its panel size). <c>index</c> and <c>count</c> spread a
    /// volley (a rain of daggers, a burst of shards) and <c>seed</c> varies its spin and scatter.
    /// <list type="bullet">
    /// <item><c>fly-to</c>: from to to on an arc <see cref="Arc"/> tiles high, spinning end over end; fades as it lands.</item>
    /// <item><c>orbit</c>: circles to (the centre) at from's distance, the volley spaced round the ring.</item>
    /// <item><c>rain</c>: falls onto to from above (from, or 3 tiles over to), the volley scattered and staggered.</item>
    /// <item><c>burst</c>: flies outward from from, as far as to, the volley spread round it.</item>
    /// <item><c>hover-bob</c>: glides from from to to and bobs there, turning slowly.</item>
    /// <item><c>rise</c>: rises from from (or a tile under to) to to, growing in and fading out.</item>
    /// <item><c>slam</c>: lifts from from high over to, tips back, then drops onto to and squashes.</item>
    /// </list>
    /// </summary>
    public static class PropMotion
    {
        public const string SpinDial = "prop.spin", FlyDial = "prop.fly", ArcDial = "prop.arc";
        /// <summary>Degrees a second a spinning prop turns (dial <c>prop.spin</c>).</summary>
        public const float SpinDegrees = 720f;
        /// <summary>Seconds a motion runs when its caller names no duration (dial <c>prop.fly</c>).</summary>
        public const float FlySeconds = 0.6f;
        /// <summary>Tiles a fly-to arcs up at its middle (dial <c>prop.arc</c>).</summary>
        public const float ArcTiles = 0.6f;

        public static float Spin => FeelDials.Get(SpinDial, SpinDegrees);
        public static float Fly => Mathf.Max(0.05f, FeelDials.Get(FlyDial, FlySeconds));
        public static float Arc => FeelDials.Get(ArcDial, ArcTiles);

        private const float RainHeight = 3f, RainSpread = 0.45f, VolleyDelay = 0.35f, RiseDepth = 1f, SlamHeight = 1.5f;

        private static readonly string[] ids = { "fly-to", "orbit", "rain", "burst", "hover-bob", "rise", "slam" };

        /// <summary>Every motion's id, in <see cref="PropMove"/> order.</summary>
        public static readonly IReadOnlyList<string> Ids = ids;

        public static string IdOf(PropMove m) => ids[(int)m];

        public static bool TryParse(string id, out PropMove move)
        {
            move = PropMove.FlyTo;
            if (id == null) return false;
            int i = Array.FindIndex(ids, x => string.Equals(x, id.Trim(), StringComparison.OrdinalIgnoreCase));
            if (i < 0) return false;
            move = (PropMove)i;
            return true;
        }

        /// <summary>A number in [0, 1) fixed by its three inputs.</summary>
        public static float Hash(int seed, int i, int salt)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u ^ (uint)i * 0x85EBCA77u ^ (uint)salt * 0xC2B2AE3Du;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                h *= 0x297A2D39u;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>The pose of volley member <paramref name="index"/> of <paramref name="count"/> at share <paramref name="t"/>
        /// (0 to 1) of a <paramref name="duration"/>-second <paramref name="move"/>. <paramref name="up"/> defaults to +Y.</summary>
        public static PropPose Evaluate(PropMove move, Vector3 from, Vector3 to, float t, float duration, int index = 0, int count = 1,
            int seed = 0, float tile = 1f, Vector3? up = null)
        {
            t = Mathf.Clamp01(t);
            count = Mathf.Max(1, count);
            var u = (up ?? Vector3.up).normalized;
            float elapsed = t * Mathf.Max(0f, duration), spin = Spin * elapsed;
            var travel = Vector3.ProjectOnPlane(to - from, u);
            var side = travel.sqrMagnitude > 1e-6f ? Vector3.Cross(u, travel).normalized : Perpendicular(u);
            var flat = Vector3.Cross(side, u).normalized;
            var face = Quaternion.LookRotation(-side, u);
            float h0 = Hash(seed, index, 0), h1 = Hash(seed, index, 1), h2 = Hash(seed, index, 2);
            var pose = new PropPose { Position = to, Rotation = face, Scale = 1f, Alpha = 1f };
            switch (move)
            {
                case PropMove.FlyTo:
                {
                    var axis = Quaternion.AngleAxis((h0 - 0.5f) * 50f, flat) * side;
                    pose.Position = Vector3.Lerp(from, to, Ease.InOut(t)) + u * (Arc * tile * Ease.Arc(t));
                    pose.Rotation = Quaternion.AngleAxis(spin + h1 * 360f, axis) * face;
                    pose.Alpha = Fade(t, 0.08f, 0.08f);
                    break;
                }
                case PropMove.Orbit:
                {
                    var rel = Vector3.ProjectOnPlane(from - to, u);
                    if (rel.sqrMagnitude < 1e-6f) rel = side * (0.8f * tile);
                    float turn = 360f * 1.25f * t + 360f * index / count;
                    var at = Quaternion.AngleAxis(turn, u) * rel;
                    var tangent = Vector3.Cross(u, at).normalized;
                    pose.Position = to + at + u * (0.12f * tile * Mathf.Sin((2f * t * 2f + h0) * Mathf.PI));
                    pose.Rotation = Quaternion.AngleAxis(spin * 0.5f, tangent) * Quaternion.LookRotation(tangent, u);
                    pose.Scale = Ease.Out(Mathf.Clamp01(t * 5f)) * Ease.Out(Mathf.Clamp01((1f - t) * 5f));
                    break;
                }
                case PropMove.Rain:
                {
                    float lt = Volley(t, index, count);
                    var scatter = count > 1 ? (side * (h0 - 0.5f) + flat * (h1 - 0.5f)) * (2f * RainSpread * tile) : Vector3.zero;
                    var start = (from - to).sqrMagnitude > 1e-6f ? from : to + u * (RainHeight * tile);
                    pose.Position = Vector3.Lerp(start + scatter, to + scatter, lt * lt);
                    pose.Rotation = Quaternion.AngleAxis(spin * 0.6f + h2 * 360f, Quaternion.AngleAxis(h2 * 360f, u) * side) * face;
                    pose.Alpha = t <= 0f ? 0f : Fade(lt, 0.1f, 0.06f);
                    break;
                }
                case PropMove.Burst:
                {
                    float reach = travel.magnitude > 1e-3f ? (to - from).magnitude : 1.2f * tile;
                    Vector3 dir;
                    if (count > 1)
                    {
                        var round = Quaternion.AngleAxis(360f * index / count + Hash(seed, 0, 3) * 360f, u);
                        dir = (round * (flat * 0.87f) + u * 0.5f).normalized;
                    }
                    else dir = (to - from).sqrMagnitude > 1e-6f ? (to - from).normalized : u;
                    pose.Position = from + dir * (reach * Ease.Cubic(t));
                    pose.Rotation = Quaternion.AngleAxis(spin + h1 * 360f, Vector3.Cross(dir, u).sqrMagnitude > 1e-6f ? Vector3.Cross(dir, u).normalized : side) * face;
                    pose.Scale = Ease.Back(Mathf.Clamp01(t * 3f));
                    pose.Alpha = Fade(t, 0.02f, 0.4f);
                    break;
                }
                case PropMove.HoverBob:
                {
                    float glide = Ease.Cubic(Mathf.Clamp01(t / 0.25f));
                    pose.Position = Vector3.Lerp(from, to, glide) + u * (0.12f * tile * Mathf.Sin((2f * 2f * t + h0 * 2f) * Mathf.PI));
                    pose.Rotation = Quaternion.AngleAxis(spin * 0.25f, u) * face;
                    pose.Scale = Ease.Back(Mathf.Clamp01(t / 0.25f)) * Ease.Out(Mathf.Clamp01((1f - t) / 0.15f));
                    break;
                }
                case PropMove.Rise:
                {
                    var start = (from - to).sqrMagnitude > 1e-6f ? from : to - u * (RiseDepth * tile);
                    pose.Position = Vector3.Lerp(start, to, Ease.Cubic(t));
                    pose.Rotation = Quaternion.AngleAxis(spin * 0.35f, u) * face;
                    pose.Scale = Mathf.Lerp(0.3f, 1f, Ease.Out(t));
                    pose.Alpha = Fade(t, 0.15f, 0.2f);
                    break;
                }
                case PropMove.Slam:
                {
                    const float lift = 0.55f, drop = 0.7f;
                    var high = to + u * (SlamHeight * tile);
                    var pitchAxis = side;
                    if (t < lift)
                    {
                        float k = Ease.Out(t / lift);
                        pose.Position = Vector3.Lerp(from, high, k);
                        pose.Rotation = Quaternion.AngleAxis(-50f * k, pitchAxis) * face;
                    }
                    else if (t < drop)
                    {
                        float k = (t - lift) / (drop - lift);
                        pose.Position = Vector3.Lerp(high, to, k * k * k);
                        pose.Rotation = Quaternion.AngleAxis(Mathf.Lerp(-50f, 25f, k * k), pitchAxis) * face;
                    }
                    else
                    {
                        float k = (t - drop) / (1f - drop);
                        pose.Rotation = Quaternion.AngleAxis(25f * (1f - Ease.Out(k)), pitchAxis) * face;
                        pose.Scale = 1f + 0.3f * Ease.Arc(Mathf.Clamp01(k * 2.5f)) * (1f - k);
                    }
                    pose.Alpha = Fade(t, 0.06f, 0.2f);
                    break;
                }
            }
            return pose;
        }

        /// <summary>Puts <paramref name="pose"/> on <paramref name="prop"/> (local space; <paramref name="baseScale"/> is its
        /// resting scale) and its alpha on <paramref name="material"/>, when given.</summary>
        public static void Apply(Transform prop, PropPose pose, Vector3 baseScale, Material material = null)
        {
            prop.localPosition = pose.Position;
            prop.localRotation = pose.Rotation;
            prop.localScale = baseScale * Mathf.Max(0f, pose.Scale);
            if (material != null) material.SetFloat("_Alpha", Mathf.Clamp01(pose.Alpha));
        }

        /// <summary>Runs <paramref name="move"/> on <paramref name="prop"/> over <paramref name="duration"/> seconds (0 or less:
        /// <see cref="Fly"/>) on the tween clock; under <see cref="Tween.Instant"/> it jumps to the end.</summary>
        public static IEnumerator Run(Transform prop, PropMove move, Vector3 from, Vector3 to, float duration = 0f, int index = 0,
            int count = 1, int seed = 0, float tile = 1f, Vector3? up = null, Material material = null)
        {
            float d = duration > 0f ? duration : Fly;
            var baseScale = prop.localScale;
            float e = 0f;
            while (prop != null)
            {
                float t = Tween.Instant ? 1f : Mathf.Clamp01(e / d);
                Apply(prop, Evaluate(move, from, to, t, d, index, count, seed, tile, up), baseScale, material);
                if (t >= 1f) yield break;
                yield return null;
                e += Tween.Dt;
            }
        }

        private static float Volley(float t, int index, int count)
        {
            if (count <= 1) return t;
            float delay = VolleyDelay * index / (count - 1);
            return Mathf.Clamp01((t - delay) / (1f - VolleyDelay));
        }

        private static float Fade(float t, float fadeIn, float fadeOut) =>
            Mathf.Clamp01(fadeIn > 0f ? t / fadeIn : 1f) * Mathf.Clamp01(fadeOut > 0f ? (1f - t) / fadeOut : 1f);

        private static Vector3 Perpendicular(Vector3 u)
        {
            var p = Vector3.Cross(u, Vector3.right);
            if (p.sqrMagnitude < 1e-6f) p = Vector3.Cross(u, Vector3.forward);
            return p.normalized;
        }
    }
}
