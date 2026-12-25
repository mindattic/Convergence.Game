using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Convergence.Core.Battle;
using UnityEngine;

namespace Convergence.App.Dev
{
    /// <summary>GG-T3348: what a <see cref="FeelDial"/> drives. A Presentation dial is read by App code through
    /// <see cref="FeelDials.Get(string)"/>; a Core dial stands for a tunable <see cref="BattleConfig"/> static field and only
    /// reaches the engine while a lab room is open (<see cref="FeelDials.ApplyCore"/>).</summary>
    public enum FeelDialKind { Presentation, Core }

    /// <summary>GG-T3348: one named feel dial: its range, its step, the shipped constant it stands in for
    /// (<see cref="Default"/>, written at <see cref="Constant"/>) and a line on what it drives (the dial panel's tap-tip).</summary>
    public sealed class FeelDial
    {
        public string Id, Label, Drives;
        /// <summary>Where the shipped value lives in code ("LabTiming.ResponseFlashSeconds", "BattleConfig.PincerPushbackSeconds"):
        /// the left-hand side of the Copy values snippet.</summary>
        public string Constant;
        public float Min, Max, Step, Default;
        public FeelDialKind Kind;
        /// <summary>Core dials: the <see cref="BattleConfig"/> static field the lab sets (static, not const or readonly).</summary>
        public string CoreField;

        /// <summary><paramref name="v"/> inside [<see cref="Min"/>, <see cref="Max"/>], on the nearest <see cref="Step"/> from
        /// <see cref="Min"/>; NaN or infinity reads as <see cref="Default"/>.</summary>
        public float Clamp(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) v = Default;
            v = Mathf.Clamp(v, Min, Max);
            if (Step > 0f)
            {
                v = Min + Mathf.Round((v - Min) / Step) * Step;
                v = Mathf.Clamp(v, Min, Max);
            }
            // Trim float noise from the step sum (0.1 + 0.2), so stored and copied values read cleanly.
            return (float)Math.Round(v, 4);
        }

        /// <summary>Whole-number dial (every value an integer): the snippet writes it without the f suffix.</summary>
        public bool Whole => Step >= 1f && Mathf.Approximately(Step, Mathf.Round(Step)) && Mathf.Approximately(Min, Mathf.Round(Min));
    }

    /// <summary>GG-T3348: the lab room frame's shipped feel constants (the room frame itself is dev builds only).</summary>
    public static class LabTiming
    {
        /// <summary>Seconds a lab tile stays lit after a tap (dial <c>lab.response-flash</c>).</summary>
        public const float ResponseFlashSeconds = 0.12f;
    }

    /// <summary>GG-T3348: where tuned dial values live. <see cref="FeelDials"/> uses this device's PlayerPrefs; tests swap in
    /// <see cref="MemoryFeelDialStore"/>.</summary>
    public interface IFeelDialStore
    {
        bool TryGet(string id, out float value);
        void Set(string id, float value);
        void Clear(string id);
    }

    /// <summary>GG-T3348: dev prefs per device (PlayerPrefs, never a save): <c>convergence.dev.dial.&lt;id&gt;</c>.</summary>
    public sealed class PlayerPrefsFeelDialStore : IFeelDialStore
    {
        public const string Prefix = "convergence.dev.dial.";

        public bool TryGet(string id, out float value)
        {
            value = 0f;
            if (!PlayerPrefs.HasKey(Prefix + id)) return false;
            value = PlayerPrefs.GetFloat(Prefix + id);
            return true;
        }

        public void Set(string id, float value) { PlayerPrefs.SetFloat(Prefix + id, value); PlayerPrefs.Save(); }
        public void Clear(string id) { PlayerPrefs.DeleteKey(Prefix + id); PlayerPrefs.Save(); }
    }

    /// <summary>GG-T3348: an in-memory store, for tests.</summary>
    public sealed class MemoryFeelDialStore : IFeelDialStore
    {
        private readonly Dictionary<string, float> values = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        public bool TryGet(string id, out float value) => values.TryGetValue(id, out value);
        public void Set(string id, float value) => values[id] = value;
        public void Clear(string id) => values.Remove(id);
    }

    /// <summary>
    /// GG-T3348 (epic GG-T3335 decision 7, GOLDEN RULE: feel is hand-tuned in test rooms): the one table of feel dials.
    /// Presentation code reads <see cref="Get(string)"/> where it used to read its constant; with no tuned value, or in a
    /// build where the dials are off (<see cref="Live"/>: never a release build, never a store build), that is the shipped
    /// constant (<see cref="FeelDial.Default"/>). The lab's dial panel (<see cref="FeelDialPanel"/>) sets values, kept in
    /// this device's dev prefs, and Copy values (<see cref="Snippet"/>) hands the set back as C# to paste into the constants.
    /// <para>Core dials (BattleConfig numbers such as Momentum fill and costs) take the dev-only override route, not
    /// CONVERGENCE_TUNE (a test-runner env var the player never reads): <see cref="ApplyCore"/> writes the tuned values into
    /// BattleConfig's static fields when a lab room opens and <see cref="RestoreCore"/> puts the shipped values back when it
    /// closes, so the engine outside a lab always plays the shipped numbers. A BattleConfig const has to become a static field
    /// before a dial can drive it (docs/FEEL_LAB.md).</para>
    /// Add a dial: one line in <see cref="All"/>, then read it with <see cref="Get(string)"/>.
    /// </summary>
    public static class FeelDials
    {
        public static readonly IReadOnlyList<FeelDial> All = new List<FeelDial>
        {
            Presentation("lab.response-flash", "Tap flash", "LabTiming.ResponseFlashSeconds", LabTiming.ResponseFlashSeconds, 0.02f, 0.5f, 0.01f,
                "Seconds a lab tile stays lit after a tap: the room frame's own visible response, the one its latency readout times."),
            Core("core.pincer-pushback", "Pincer pushback", nameof(BattleConfig.PincerPushbackSeconds), 0f, 4f, 0.1f,
                "Seconds a pincer shoves every foe it hits back on the bar (BattleConfig, in lab rooms only)."),
            // GG-T3351: the Turn Lab's Momentum dials (lab:turn). Core ones reach BattleConfig only while a lab is open and
            // move the Momentum arm (ActionEconomy.SharedBar) only; the momentum.* ones are MomentumTiming's presentation.
            Core("core.momentum-segments", "Momentum segments", nameof(BattleConfig.AbilityCurrencySegments), 4f, 24f, 1f,
                "Segments in the Momentum bar (100 points each). Also the most one ability may cost."),
            Core("core.momentum-start", "Start segments", nameof(BattleConfig.AbilityCurrencyStartSegments), 0f, 12f, 1f,
                "Segments the Momentum bar opens a battle with."),
            Core("core.momentum-pincer", "Fill: pincer", nameof(BattleConfig.AbilityCurrencyPincerChargeScale), 0f, 4f, 0.1f,
                "Scale on what a pincer pays into Momentum (its HP-share charge; 1 = as Today)."),
            Core("core.momentum-kill", "Fill: kill", nameof(BattleConfig.AbilityCurrencyKillCharge), 0f, 200f, 5f,
                "Points a hero's kill pays into Momentum (100 = a segment)."),
            Core("core.momentum-weak-hit", "Fill: weak hit", nameof(BattleConfig.WeakHitCharge), 0f, 200f, 5f,
                "Points a hero's blow on a weakness pays into Momentum (100 = a segment)."),
            Core("core.momentum-guard", "Fill: Guard", nameof(BattleConfig.AbilityCurrencyGuardChargeScale), 0f, 5f, 0.1f,
                "Scale on what Guard banks into Momentum from the turn it gives up (1 = as Today)."),
            Core("core.momentum-cost-skill", "Cost: skill", nameof(BattleConfig.AbilityCurrencyCostSkill), 0f, 12f, 1f,
                "Segments every skill (and gear move, innate) costs under Momentum; 0 = each ability's own content price."),
            Core("core.momentum-cost-spell", "Cost: spell", nameof(BattleConfig.AbilityCurrencyCostSpell), 0f, 12f, 1f,
                "Segments every spell costs under Momentum; 0 = each spell's own content price."),
            Core("core.momentum-cost-item", "Cost: item", nameof(BattleConfig.AbilityCurrencyCostItem), 0f, 12f, 1f,
                "Segments every item costs under Momentum; 0 = each item's own price (1)."),
            Core("core.momentum-whole-bar", "Whole-bar casts", nameof(BattleConfig.AbilityCostsWholeBar), 0f, 1f, 1f,
                "1 = every skill or spell costs the whole Momentum bar: one cast per full bar, which empties it (GG-T3493). 0 = the cost dials and content prices above."),
            // GG-T3627: the resource rework's dials (RESOURCE_REWORK.md); they apply while the team bar is off.
            Core("core.team-bar", "Team bar", nameof(BattleConfig.AbilityCurrencyEnabled), 0f, 1f, 1f,
                "1 = the team bar and its rules are back; 0 (shipped) = skills recharge, spells cost Life."),
            Core("core.recharge-base", "Recharge: base", nameof(BattleConfig.SkillRechargeBase), 0f, 180f, 5f,
                "Seconds of battle time every skill's recharge starts from (plus the per-tier seconds x its power tier)."),
            Core("core.recharge-tier", "Recharge: per tier", nameof(BattleConfig.SkillRechargePerTier), 0f, 90f, 5f,
                "Seconds each power tier (1-3) adds to a skill's recharge."),
            Core("core.recharge-start", "Recharge: start", nameof(BattleConfig.SkillStartCharge), 0f, 1f, 0.05f,
                "Share of its recharge a skill starts each battle with (0.5 = half charged)."),
            Core("core.spell-recharge-base", "Spell recharge: base", nameof(BattleConfig.SpellRechargeBase), 0f, 240f, 5f,
                "Seconds of battle time every spell's recharge starts from (plus the per-tier seconds x its power tier), on top of its Life cost."),
            Core("core.spell-recharge-tier", "Spell recharge: per tier", nameof(BattleConfig.SpellRechargePerTier), 0f, 90f, 5f,
                "Seconds each power tier (1-3) adds to a spell's recharge."),
            Core("core.hero-casts-max", "Hero casts a battle", nameof(BattleConfig.HeroCastsPerBattle), 0f, 12f, 1f,
                "Most skills plus spells one hero may use in a battle (an Echo's copy does not count; foes are not capped). 0 = no ceiling."),
            Core("core.lone-tire-seconds", "Lone hero: tires after", nameof(BattleConfig.LoneHeroTireSeconds), 0f, 600f, 10f,
                "Seconds of battle time a lone hero may go without harming a foe before it starts to tire (0 = never)."),
            Core("core.lone-futile-seconds", "Lone hero: futile after", nameof(BattleConfig.LoneHeroFutileSeconds), 60f, 1800f, 30f,
                "Seconds a lone hero may trade harm a foe heals back, with no foe brought to a new low, before it starts to tire."),
            Core("core.lone-tire-share", "Lone hero: tire step", nameof(BattleConfig.LoneHeroTireShare), 0f, 0.25f, 0.01f,
                "Share of max Life the first tired turn costs; every tired turn after costs one step more."),
            Core("core.spell-life-base", "Spell Life: base", nameof(BattleConfig.SpellLifeBase), 0f, 0.5f, 0.01f,
                "Share of the caster's max Life every spell costs (plus the per-tier share x its power tier)."),
            Core("core.spell-life-tier", "Spell Life: per tier", nameof(BattleConfig.SpellLifePerTier), 0f, 0.2f, 0.01f,
                "Share of max Life each power tier adds to a spell's cost."),
            Core("core.life-on-strike", "Life: pincer", nameof(BattleConfig.LifeOnStrike), 0f, 0.2f, 0.005f,
                "Share of max Life a landed pincer blow gives its attacker, once per action."),
            Core("core.life-on-hit", "Life: hit taken", nameof(BattleConfig.LifeOnHitTaken), 0f, 0.5f, 0.01f,
                "Share of the Life a hit took that the unit hit regains."),
            Core("core.spell-restore", "Spell restore cap", nameof(BattleConfig.SpellRestoreShare), 0f, 2f, 0.05f,
                "Most Life a spell returns to its own party, as a share of what it cost (1 = never more than it cost)."),
            Core("core.passive-life", "Passive Life divisor", nameof(BattleConfig.PassiveChargeLifeDivisor), 50f, 2000f, 10f,
                "A passive's mana charge of N heals N / this of max Life."),
            Core("core.life-charge-cap", "Life: charges per action", nameof(BattleConfig.LifeChargeCap), 0f, 200f, 5f,
                "Most points of kill, crit, stagger, Clutch, amplifier, shard and support charge a hero turns into Life in one action."),
            Core("core.armored-share", "Armored share", nameof(BattleConfig.ArmoredDamageShare), 0f, 1f, 0.05f,
                "Share of a blow an armored coiler segment takes while a later segment lives (0 = no harm at all)."),
            Core("core.focus-life", "Focus Life", nameof(BattleConfig.FocusLifeShare), 0f, 0.25f, 0.01f,
                "Share of max Life Focus draws."),
            Core("core.focus-ceiling", "Focus ceiling", nameof(BattleConfig.FocusLifeCeiling), 0f, 1f, 0.05f,
                "Focus never raises Life past this share of max."),
            Presentation("momentum.turn-continues", "Turn continues cue", "MomentumTiming.TurnContinuesCueSeconds", MomentumTiming.TurnContinuesCueSeconds, 0.1f, 2f, 0.05f,
                "Seconds the 'turn continues' cue holds after a Momentum spend keeps the party's turn open."),
            Presentation("momentum.segment-fill", "Segment fill", "MomentumTiming.SegmentFillSeconds", MomentumTiming.SegmentFillSeconds, 0.05f, 1.5f, 0.05f,
                "Seconds a Momentum gain takes to fill into the bar's readout."),
            Presentation("momentum.segment-drain", "Segment drain", "MomentumTiming.SegmentDrainSeconds", MomentumTiming.SegmentDrainSeconds, 0.05f, 1.5f, 0.05f,
                "Seconds a Momentum spend takes to drain out of the bar's readout."),
            // GG-T3690: the cast props (lab:prop) and their motions.
            Presentation(CastProps.ScaleDial, "Prop scale", "CastProps.PropScale", CastProps.PropScale, 0.25f, 3f, 0.05f,
                "Scale on every cast prop's size (a dagger is 0.6 of a tile at 1)."),
            Presentation(CastProps.RimDial, "Prop rim", "CastProps.RimStrength", CastProps.RimStrength, 0f, 3f, 0.05f,
                "Strength of a cast prop's glowing edge (its fresnel rim). 0 = none."),
            Presentation(PropMotion.SpinDial, "Prop spin", "PropMotion.SpinDegrees", PropMotion.SpinDegrees, 0f, 1800f, 30f,
                "Degrees a second a spinning cast prop turns (a thrown dagger end over end; orbit, hover and rise turn slower)."),
            Presentation(PropMotion.FlyDial, "Prop fly time", "PropMotion.FlySeconds", PropMotion.FlySeconds, 0.1f, 3f, 0.05f,
                "Seconds a cast prop's motion runs when the cast names no time of its own."),
            Presentation(PropMotion.ArcDial, "Prop arc", "PropMotion.ArcTiles", PropMotion.ArcTiles, 0f, 3f, 0.05f,
                "Tiles a thrown cast prop (fly-to) arcs up at the middle of its flight."),
            // GG-T3349: the Hit Lab's dials (lab:hit). Hit-stop extras sit on top of the tier's and the profile's own stop.
            HitStop(HitFeelKind.Normal, "Hit-stop: normal", "HitFeel.NormalStopMs", "a plain blow"),
            HitStop(HitFeelKind.Weak, "Hit-stop: weak", "HitFeel.WeakStopMs", "a blow the target is weak to"),
            HitStop(HitFeelKind.MultiHit, "Hit-stop: multi-hit step", "HitFeel.MultiHitStepStopMs", "a multi-stroke blow, once per stroke after the first"),
            HitStop(HitFeelKind.PipStrip, "Hit-stop: pip strip", "HitFeel.PipStripStopMs", "a blow that knocks studs off a plate wall"),
            HitStop(HitFeelKind.WallBreak, "Hit-stop: wall break", "HitFeel.WallBreakStopMs", "a plate wall breaking"),
            HitStop(HitFeelKind.Kill, "Hit-stop: kill", "HitFeel.KillStopMs", "a killing blow"),
            Presentation(HitFeel.ShakeDial, "Screen shake", "HitFeel.ShakeScale", HitFeel.ShakeScale, 0f, 3f, 0.05f,
                "Scale on a hit's screen shake (its tier's shake times its hit-fx profile's). 0 turns it off."),
            Presentation(HitFeel.PopScaleDial, "Number pop scale", "HitFeel.PopScale", HitFeel.PopScale, 1f, 3f, 0.05f,
                "How big a damage number slams in before it squashes to rest; a crit keeps its ratio over it."),
            Presentation(HitFeel.PopHoldDial, "Number hold", "HitFeel.PopHoldScale", HitFeel.PopHoldScale, 0f, 3f, 0.05f,
                "Scale on how long a slammed damage number holds still before it drops away."),
            Presentation(HitFeel.SpacingDial, "Multi-hit spacing", "HitFeel.MultiHitSpacingScale", HitFeel.MultiHitSpacingScale, 0f, 3f, 0.05f,
                "Scale on the gap between a multi-hit's strokes (its hitfx.json Stagger) and between the studs a pip strip knocks off."),
            HitGain(HitFeelKind.Normal, "Gain: normal", "HitFeel.NormalGain", "a plain blow's hit sound"),
            HitGain(HitFeelKind.Weak, "Gain: weak", "HitFeel.WeakGain", "a weak hit's blow and the ring over it"),
            HitGain(HitFeelKind.MultiHit, "Gain: multi-hit", "HitFeel.MultiHitGain", "a multi-stroke blow's hit sound"),
            HitGain(HitFeelKind.PipStrip, "Gain: pip strip", "HitFeel.PipStripGain", "each stud's clink as a plate wall is stripped"),
            HitGain(HitFeelKind.WallBreak, "Gain: wall break", "HitFeel.WallBreakGain", "the crash of a plate wall breaking"),
            HitGain(HitFeelKind.Kill, "Gain: kill", "HitFeel.KillGain", "the killing blow's sound and the death cry"),
            // GG-T3404: the "Weak!" callout, and the flip that answers a foe's "?".
            Presentation(HitFeel.WeakScaleDial, "Weak! size", "HitFeel.WeakCalloutScale", HitFeel.WeakCalloutScale, 0.5f, 2.5f, 0.05f,
                "Scale on the 'Weak!' callout's size, over its style's own."),
            Presentation(HitFeel.WeakSecondsDial, "Weak! time", "HitFeel.WeakCalloutSeconds", HitFeel.WeakCalloutSeconds, 0.3f, 2.5f, 0.05f,
                "Seconds the 'Weak!' callout stays up. It never holds the battle."),
            Presentation(HitFeel.FlipDial, "Reveal flip", "HitFeel.RevealFlipSeconds", HitFeel.RevealFlipSeconds, 0f, 2f, 0.05f,
                "Seconds a foe's '?' takes to flip into its weak elements after the first kill of its kind."),
            Presentation(HitFeel.ChimeDial, "Gain: reveal", "HitFeel.RevealChimeGain", HitFeel.RevealChimeGain, 0f, 2f, 0.05f,
                "Gain on the chime a '?' flips with (1 = as mixed)."),
            // GG-T3297: the armor walls, their break and (GG-T3240) the aura ribbons a pincer's supporters and shards send.
            Presentation(HitFeel.WallThickDial, "Wall thickness", "HitFeel.WallThickness", HitFeel.WallThickness, 24f, 56f, 1f,
                "Thickness of a foe's armor wall on its tile's edge (a tile is 180). Walls redraw at the next hit or battle."),
            // GG-T3388: a pincer a push set off.
            Presentation(PushPincerTiming.CalloutDial, "Push pincer callout", "PushPincerTiming.CalloutSeconds", PushPincerTiming.CalloutSeconds, 0f, 2f, 0.05f,
                "Seconds the callout stands when a push, pull or swap drops a foe between two heroes, before the beat goes on."),
            Presentation(PushPincerTiming.PauseDial, "Push pincer pause", "PushPincerTiming.PauseSeconds", PushPincerTiming.PauseSeconds, 0f, 2f, 0.05f,
                "Seconds held after that callout, before the chained pincer draws. Reduce Motion skips it."),
            Presentation(HitFeel.ShrapnelDial, "Shrapnel size", "HitFeel.ShrapnelScale", HitFeel.ShrapnelScale, 0.5f, 2.5f, 0.05f,
                "Scale on the plates an armor wall breaks into."),
            Presentation(HitFeel.ShrapnelLifeDial, "Shrapnel time", "HitFeel.ShrapnelSeconds", HitFeel.ShrapnelSeconds, 0.3f, 2f, 0.05f,
                "Seconds a broken wall's shrapnel flies. The battle carries on under it."),
            Presentation(AuraRibbon.WidthDial, "Aura width", "AuraRibbon.BandWidth", AuraRibbon.BandWidth, 16f, 100f, 2f,
                "Width of the ribbon of energy from a supporter or a shard to an attacker (a tile is 180)."),
            Presentation(AuraRibbon.WaveDial, "Aura wave", "AuraRibbon.WaveSwing", AuraRibbon.WaveSwing, 0f, 50f, 2f,
                "How far the aura ribbon's wave swings to each side. 0 = straight."),
            Presentation(AuraRibbon.OpacityDial, "Aura opacity", "AuraRibbon.BandOpacity", AuraRibbon.BandOpacity, 0.2f, 1f, 0.02f,
                "How solid the aura ribbon is; 1 hides what is under it."),
            Presentation(AuraRibbon.StepDial, "Aura step", "AuraRibbon.StepSeconds", AuraRibbon.StepSeconds, 0.08f, 0.8f, 0.02f,
                "Seconds each supporter's ribbon takes to arrive, which is when the next supporter starts. Lower = a quicker stack."),
            Presentation(AuraRibbon.PitchDial, "Aura pitch step", "AuraRibbon.PitchSemitones", AuraRibbon.PitchSemitones, 0f, 5f, 0.5f,
                "Semitones each supporter's charge sound climbs over the one before it."),
            // GG-T3407: the results screen's combo bonus line; the Hit Lab's Combo bonus button plays it.
            Presentation(ComboBonusLine.RevealDial, "Combo bonus reveal", "ComboBonusLine.RevealSeconds", ComboBonusLine.RevealSeconds, 0f, 2f, 0.05f,
                "Seconds after the results open before the combo bonus line appears."),
            Presentation(ComboBonusLine.CountUpDial, "Combo bonus count-up", "ComboBonusLine.CountUpSeconds", ComboBonusLine.CountUpSeconds, 0f, 2f, 0.05f,
                "Seconds the combo bonus line takes to count up to its percents. 0 = no count."),
            // GG-T3397: putting on a loadout profile from the hero page.
            Presentation(ProfileTiming.PopDial, "Profile pop", "ProfileTiming.ApplyPopSeconds", ProfileTiming.ApplyPopSeconds, 0f, 1f, 0.05f,
                "Seconds a loadout profile's button pops for as it is put on. Reduce Motion skips it."),
            Presentation(ProfileTiming.ToastDial, "Profile toast", "ProfileTiming.ToastSeconds", ProfileTiming.ToastSeconds, 0.5f, 6f, 0.1f,
                "Seconds the toast naming the applied profile stays up when nothing was left out."),
            Presentation(ProfileTiming.SkipDial, "Profile toast: per skip", "ProfileTiming.ToastPerSkipSeconds", ProfileTiming.ToastPerSkipSeconds, 0f, 3f, 0.1f,
                "Seconds each thing left out adds to that toast, so a longer list can be read."),
            // GG-T3633, GG-T3688: the cast cinematic (lab:cast), on in battle.
            Presentation(CastCinematic.OnDial, "Cast cinematic", "CastCinematic.Enabled", CastCinematic.Enabled, 0f, 1f, 1f,
                "1 = every skill, spell and item in battle tips the board back in 3D, flies a camera shot and stands the caster and its targets up as holograms, as shipped. 0 = off."),
            Presentation(CastCinematic.TipDial, "Cast tip", "CastCinematic.TipDegrees", CastCinematic.TipDegrees, 0f, 80f, 1f,
                "Degrees the board tips back from facing the player during the cast cinematic."),
            Presentation(CastCinematic.HoldDial, "Cast hold", "CastCinematic.HoldSeconds", CastCinematic.HoldSeconds, 0.2f, 2f, 0.05f,
                "Seconds the cast cinematic holds on the standing holograms between the camera's move in and its move out."),
            Presentation(CastCinematic.ShotDial, "Cast shot", "CastCinematic.ShotChoice", CastCinematic.ShotChoice, 0f, 5f, 1f,
                "0 = pick the camera shot from the cast's shape. 1 push-in, 2 arc, 3 crane, 4 low orbit, 5 snap zoom forces that shot on every cast."),
            Presentation(CastCinematic.ZoomDial, "Cast zoom", "CastCinematic.ZoomStrength", CastCinematic.ZoomStrength, 0.5f, 2f, 0.05f,
                "How close the cast shot frames its units: 1 fits them all with a margin, higher is closer."),
            Presentation(CastCinematic.OrbitDial, "Cast orbit", "CastCinematic.OrbitDegrees", CastCinematic.OrbitDegrees, 0f, 90f, 1f,
                "Degrees an orbiting cast shot (arc, low orbit) swings round the action."),
            Presentation(CastCinematic.StaggerDial, "Cast rise stagger", "CastCinematic.RiseStagger", CastCinematic.RiseStagger, 0f, 0.15f, 0.01f,
                "Seconds between one hologram's rise and the next; the caster rises first."),
            Presentation(CastCinematic.DutchDial, "Cast dutch tilt", "CastCinematic.DutchDegrees", CastCinematic.DutchDegrees, 0f, 20f, 1f,
                "Degrees of camera roll on a Dutch-tilted cast shot (about one cast in three). 0 = never tilt."),
            Presentation(CastCinematic.FloorDial, "Cast floor fade", "CastCinematic.FloorFade", CastCinematic.FloorFade, 0f, 1f, 0.05f,
                "How much of the board's floor and grid fades out as a cast tips the board, returning as it tips back. 1 = all of it, 0 = none."),
            Presentation(CastCinematic.WindUpDial, "Cast wind-up skip", "CastCinematic.WindUpSkip", CastCinematic.WindUpSkip, 0f, 1f, 1f,
                "1 = a cast that plays the cinematic skips the caster's portrait cut-in. 0 = both play."),
        };

        private static FeelDial HitStop(HitFeelKind k, string label, string constant, string what) =>
            Presentation(HitFeel.StopDial(k), label, constant, HitFeel.ShippedStopMs(k), 0f, 250f, 5f,
                $"Extra ms the frame holds on {what}, on top of the tier's and the hit-fx profile's own hit-stop. Reduce Motion skips it.");

        private static FeelDial HitGain(HitFeelKind k, string label, string constant, string what) =>
            Presentation(HitFeel.GainDial(k), label, constant, HitFeel.ShippedGain(k), 0f, 2f, 0.05f,
                $"Gain on {what} (1 = as mixed).");

        /// <summary>Where values live; tests set a <see cref="MemoryFeelDialStore"/>.</summary>
        public static IFeelDialStore Store = new PlayerPrefsFeelDialStore();

        /// <summary>Tests force the dials on or off; null follows the build (<see cref="Live"/>).</summary>
        public static bool? LiveOverride;

        /// <summary>Tuned values are read at all: editor and dev builds only, never a store build (<see cref="DevOptions.Available"/>).
        /// Elsewhere every <see cref="Get(string)"/> is the shipped constant.</summary>
        public static bool Live
        {
            get
            {
                if (LiveOverride.HasValue) return LiveOverride.Value;
#if CONVERGENCE_DEV || UNITY_EDITOR
                return DevOptions.Available;
#else
                return false;
#endif
            }
        }

        /// <summary>A dial changed (its id), for readouts that follow it live.</summary>
        public static event Action<string> Changed;

        private static readonly HashSet<string> warned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, object> coreShipped;

        public static FeelDial Find(string id) =>
            id == null ? null : All.FirstOrDefault(d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase));

        /// <summary>The dial's value now: the tuned one (clamped to the dial) while <see cref="Live"/>, else the shipped
        /// constant. An unknown id logs once and reads 0; use <see cref="Get(string, float)"/> to name a fallback.</summary>
        public static float Get(string id)
        {
            var d = Find(id);
            if (d != null) return Value(d);
            if (warned.Add(id ?? "")) Debug.LogWarning($"[FeelDials] no dial '{id}'");
            return 0f;
        }

        /// <summary>The dial's value, or <paramref name="shipped"/> when no dial has that id.</summary>
        public static float Get(string id, float shipped)
        {
            var d = Find(id);
            return d == null ? shipped : Value(d);
        }

        public static int GetInt(string id) => Mathf.RoundToInt(Get(id));

        public static float Value(FeelDial d)
        {
            if (d == null) return 0f;
            return Live && Store.TryGet(d.Id, out var v) ? d.Clamp(v) : d.Default;
        }

        /// <summary>The dial holds a tuned value that differs from the shipped one.</summary>
        public static bool Tuned(FeelDial d) => d != null && !Mathf.Approximately(Value(d), d.Default);

        /// <summary>Tunes <paramref name="id"/> to <paramref name="value"/> (clamped and stepped); the shipped value clears
        /// the stored one. Returns the value kept. Unknown ids throw.</summary>
        public static float Set(string id, float value)
        {
            var d = Find(id) ?? throw new ArgumentException($"no feel dial '{id}'");
            float v = d.Clamp(value);
            if (Mathf.Approximately(v, d.Default)) Store.Clear(d.Id);
            else Store.Set(d.Id, v);
            if (d.Kind == FeelDialKind.Core && coreShipped != null) WriteCore(d, v);
            Changed?.Invoke(d.Id);
            return v;
        }

        /// <summary>Every dial back to its shipped value.</summary>
        public static void ResetAll()
        {
            foreach (var d in All) Set(d.Id, d.Default);
        }

        /// <summary>Copy values: the current set as C# to paste over the constants, one line per dial, the tuned ones first
        /// with their shipped value in the comment.</summary>
        public static string Snippet(string room = null)
        {
            var sb = new StringBuilder();
            sb.Append("// Feel dials").Append(room != null ? $" from lab:{room}" : "").Append(", ")
              .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append(" (GG-T3348 Copy values)\n");
            foreach (var d in All.OrderBy(x => Tuned(x) ? 0 : 1))
            {
                float v = Value(d);
                sb.Append(d.Constant).Append(" = ").Append(Literal(d, v)).Append("; // ").Append(d.Id)
                  .Append(Tuned(d) ? $" (shipped {Literal(d, d.Default)})" : " (shipped)").Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Puts <see cref="Snippet"/> on the clipboard and in the log; returns it.</summary>
        public static string CopyValues(string room = null)
        {
            var s = Snippet(room);
            GUIUtility.systemCopyBuffer = s;
            Debug.Log("[FeelDials] Copy values\n" + s);
            return s;
        }

        public static string Literal(FeelDial d, float v) =>
            d.Whole ? Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture) : v.ToString("0.####", CultureInfo.InvariantCulture) + "f";

        /// <summary>A lab room opened: write each Core dial's value into its BattleConfig field, keeping the shipped one to
        /// put back. Nothing while the dials are off.</summary>
        public static void ApplyCore()
        {
            if (!Live) return;
            if (coreShipped == null)
            {
                coreShipped = new Dictionary<string, object>();
                foreach (var d in All.Where(x => x.Kind == FeelDialKind.Core))
                    if (CoreFieldOf(d) is FieldInfo f) coreShipped[d.Id] = f.GetValue(null);
            }
            foreach (var d in All.Where(x => x.Kind == FeelDialKind.Core)) WriteCore(d, Value(d));
        }

        /// <summary>The lab room closed: every Core field back to what it held before <see cref="ApplyCore"/>.</summary>
        public static void RestoreCore()
        {
            if (coreShipped == null) return;
            foreach (var d in All.Where(x => x.Kind == FeelDialKind.Core))
                if (coreShipped.TryGetValue(d.Id, out var v) && CoreFieldOf(d) is FieldInfo f) f.SetValue(null, v);
            coreShipped = null;
        }

        private static void WriteCore(FeelDial d, float v)
        {
            var f = CoreFieldOf(d);
            if (f == null) return;
            f.SetValue(null, f.FieldType == typeof(int) ? (object)Mathf.RoundToInt(v) : f.FieldType == typeof(bool) ? (object)(v >= 0.5f) : v);
        }

        /// <summary>The tunable BattleConfig field a Core dial names (static, not const or readonly, float, int or bool).</summary>
        public static FieldInfo CoreFieldOf(FeelDial d)
        {
            if (d?.CoreField == null) return null;
            var f = typeof(BattleConfig).GetField(d.CoreField, BindingFlags.Public | BindingFlags.Static);
            return f != null && !f.IsLiteral && !f.IsInitOnly && (f.FieldType == typeof(float) || f.FieldType == typeof(int) || f.FieldType == typeof(bool)) ? f : null;
        }

        private static FeelDial Presentation(string id, string label, string constant, float shipped, float min, float max, float step, string drives) =>
            new FeelDial { Id = id, Label = label, Constant = constant, Default = shipped, Min = min, Max = max, Step = step, Drives = drives, Kind = FeelDialKind.Presentation };

        /// <summary>A Core dial over BattleConfig.<paramref name="field"/>; its shipped value is the field's value at load,
        /// before any lab has written it.</summary>
        private static FeelDial Core(string id, string label, string field, float min, float max, float step, string drives)
        {
            var d = new FeelDial { Id = id, Label = label, Constant = "BattleConfig." + field, CoreField = field, Min = min, Max = max, Step = step, Drives = drives, Kind = FeelDialKind.Core };
            var f = CoreFieldOf(d);
            d.Default = f == null ? min : Convert.ToSingle(f.GetValue(null), CultureInfo.InvariantCulture);
            return d;
        }
    }
}
