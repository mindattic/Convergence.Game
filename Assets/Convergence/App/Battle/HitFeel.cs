using Convergence.App.Dev;
using Convergence.Core.Battle;
using UnityEngine;

namespace Convergence.App
{
    /// <summary>GG-T3349: the kinds of blow the Hit Lab tunes, each with its own hit-stop and sound gain dial.</summary>
    public enum HitFeelKind { Normal, Weak, MultiHit, PipStrip, WallBreak, Kill }

    /// <summary>
    /// GG-T3349 (epic GG-T3335 decision 7, docs/FEEL_LAB.md): the hit-feel constants the Hit Lab (<c>lab:hit</c>) tunes,
    /// read through <see cref="FeelDials"/>. Each constant is its dial's shipped default and is chosen so the battle plays
    /// exactly as it did before the dials: every hit-stop extra but the weak hit's (GG-T3404) is 0 ms (the tier's and the profile's own stop still apply),
    /// every scale and gain is 1, and the damage number's pop is <see cref="Impact.StrikeScale"/>. Outside a dev build, or
    /// with no tuned value, every read is the constant. DamageAnim, the death cry, CombatText's slam, the hit-fx strokes,
    /// and the plate beats read these; the Hit Lab plays the same values.
    /// </summary>
    public static class HitFeel
    {
        /// <summary>Extra hit-stop (ms) held on the impact frame of each kind of blow, on top of the tier's and profile's.</summary>
        public const float NormalStopMs = 0f, WeakStopMs = 90f, MultiHitStepStopMs = 0f, PipStripStopMs = 0f, WallBreakStopMs = 0f, KillStopMs = 0f;
        /// <summary>Scale on a hit's screen shake (the tier's shake times the profile's).</summary>
        public const float ShakeScale = 1f;
        /// <summary>The size a plain damage number slams in at before it squashes to rest (a crit keeps its ratio over it).</summary>
        public const float PopScale = Impact.StrikeScale;
        /// <summary>Scale on how long a slammed damage number holds still before it drops away.</summary>
        public const float PopHoldScale = 1f;
        /// <summary>Scale on the gap between the strokes of a multi-hit profile (its hitfx.json Stagger).</summary>
        public const float MultiHitSpacingScale = 1f;
        /// <summary>Gain on each kind of blow's sound (1 = as mixed).</summary>
        public const float NormalGain = 1f, WeakGain = 1f, MultiHitGain = 1f, PipStripGain = 1f, WallBreakGain = 1f, KillGain = 1f;

        /// <summary>GG-T3297: an armor wall's thickness on its tile's edge (board px, a tile is 180), the scale on the size of
        /// the shrapnel it breaks into, and the seconds that shrapnel flies (it never holds the playback).</summary>
        public const float WallThickness = 36f, ShrapnelScale = 1f, ShrapnelSeconds = 0.95f;

        /// <summary>GG-T3404: the "Weak!" callout's size over its style's, and the seconds it stays up.</summary>
        public const float WeakCalloutScale = 1.3f, WeakCalloutSeconds = 1f;
        /// <summary>GG-T3404: the seconds a foe's "?" takes to flip into its weak elements once a kill has taught them, and the
        /// gain on the chime it flips with.</summary>
        public const float RevealFlipSeconds = 0.5f, RevealChimeGain = 1f;
        public const string WeakScaleDial = "hit.weak-callout-scale", WeakSecondsDial = "hit.weak-callout-seconds", FlipDial = "reveal.flip-seconds", ChimeDial = "reveal.chime-gain";

        public static string StopDial(HitFeelKind k) => "hit.stop." + Slug(k);
        public static string GainDial(HitFeelKind k) => "hit.gain." + Slug(k);
        public const string ShakeDial = "hit.shake", PopScaleDial = "hit.pop-scale", PopHoldDial = "hit.pop-hold", SpacingDial = "hit.multi-spacing",
            WallThickDial = "hit.wall-thickness", ShrapnelDial = "hit.shrapnel-size", ShrapnelLifeDial = "hit.shrapnel-seconds";

        public static string Slug(HitFeelKind k)
        {
            switch (k)
            {
                case HitFeelKind.Weak: return "weak";
                case HitFeelKind.MultiHit: return "multi-step";
                case HitFeelKind.PipStrip: return "pip-strip";
                case HitFeelKind.WallBreak: return "wall-break";
                case HitFeelKind.Kill: return "kill";
                default: return "normal";
            }
        }

        public static float ShippedStopMs(HitFeelKind k)
        {
            switch (k)
            {
                case HitFeelKind.Weak: return WeakStopMs;
                case HitFeelKind.MultiHit: return MultiHitStepStopMs;
                case HitFeelKind.PipStrip: return PipStripStopMs;
                case HitFeelKind.WallBreak: return WallBreakStopMs;
                case HitFeelKind.Kill: return KillStopMs;
                default: return NormalStopMs;
            }
        }

        public static float ShippedGain(HitFeelKind k)
        {
            switch (k)
            {
                case HitFeelKind.Weak: return WeakGain;
                case HitFeelKind.MultiHit: return MultiHitGain;
                case HitFeelKind.PipStrip: return PipStripGain;
                case HitFeelKind.WallBreak: return WallBreakGain;
                case HitFeelKind.Kill: return KillGain;
                default: return NormalGain;
            }
        }

        /// <summary>The kind a blow reads as: a kill over a weak hit over a multi-stroke blow over a plain one.</summary>
        public static HitFeelKind KindOf(bool kill, HitEffectiveness effect, int strokes) =>
            kill ? HitFeelKind.Kill : effect == HitEffectiveness.Weak ? HitFeelKind.Weak : strokes > 1 ? HitFeelKind.MultiHit : HitFeelKind.Normal;

        /// <summary>Seconds of extra hit-stop for <paramref name="kind"/>; a multi-hit holds its step once per stroke after
        /// the first. Reduce Motion callers skip it, as they skip every hit-stop.</summary>
        public static float StopSeconds(HitFeelKind kind, int strokes = 1)
        {
            float ms = FeelDials.Get(StopDial(kind), ShippedStopMs(kind));
            if (kind == HitFeelKind.MultiHit) ms *= Mathf.Max(0, strokes - 1);
            return Mathf.Max(0f, ms) / 1000f;
        }

        public static float Gain(HitFeelKind kind) => Mathf.Max(0f, FeelDials.Get(GainDial(kind), ShippedGain(kind)));
        public static float Shake => Mathf.Max(0f, FeelDials.Get(ShakeDial, ShakeScale));
        public static float Pop => Mathf.Max(1f, FeelDials.Get(PopScaleDial, PopScale));
        public static float PopHold => Mathf.Max(0f, FeelDials.Get(PopHoldDial, PopHoldScale));
        public static float WeakScale => Mathf.Max(0.5f, FeelDials.Get(WeakScaleDial, WeakCalloutScale));
        public static float WeakSeconds => Mathf.Max(0.2f, FeelDials.Get(WeakSecondsDial, WeakCalloutSeconds));
        public static float FlipSeconds => Mathf.Max(0f, FeelDials.Get(FlipDial, RevealFlipSeconds));
        public static float ChimeGain => Mathf.Max(0f, FeelDials.Get(ChimeDial, RevealChimeGain));
        public static float WallThick => FeelDials.Get(WallThickDial, WallThickness);
        public static float Shrapnel => FeelDials.Get(ShrapnelDial, ShrapnelScale);
        public static float ShrapnelLife => Mathf.Max(0.1f, FeelDials.Get(ShrapnelLifeDial, ShrapnelSeconds));
        public static float Spacing => Mathf.Max(0f, FeelDials.Get(SpacingDial, MultiHitSpacingScale));
    }
}
