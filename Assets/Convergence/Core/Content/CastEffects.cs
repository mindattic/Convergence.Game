using System;
using System.Collections.Generic;
using System.Linq;

namespace Convergence.Core.Content
{
    // MA:ARCH(GG-T3715 < GG-T3699) Cast effect recipes
    //   Purpose:   each castable ability's own 3D effect, as data, so an effect is authored, reviewed and signed off as one record.
    //   Shape:     cinematics.json { "Effects": [ CastEffectDef ] }; a CastEffectDef is a shot, two colours, an impact moment and
    //              a list of CastLayerDef. A layer is one drawn thing (a prop volley, a ring on the ground, a beam...).
    //   Flow:      cinematics.json -> ContentDb.CastEffects -> CastCinematic.Play(effect) -> CastFx draws the layers in the 3D rig.
    //   Contracts: Core knows no Unity type. Time inside an effect is a share 0..1 of its run, so Seconds rescales all of it.
    //              Every Skill, Spell and Item ability has a recipe and no two recipes are the same picture (Validate).
    //   Files:     Core/Content/CastEffects.cs, App/Battle/Cinematic/CastFx.cs, Resources/Shaders/CastFx.shader,
    //              App/Battle/CastCinematic.cs (plays it), App/Dev/Lab/EffectScene.cs (shows one alone),
    //              Resources/Content/cinematics.json (the recipes).

    /// <summary>What a <see cref="CastLayerDef"/> draws (docs/gdd/11-art-and-effects.md "Effect grammar").</summary>
    public enum CastLayerKind { Prop, Motes, Ring, Sigil, Crack, Cone, Pillar, Beam, Lightning, Tether, Slash, Dome, Cloud }

    /// <summary>One drawn part of a cast effect.</summary>
    public sealed class CastLayerDef
    {
        public CastLayerKind Kind;
        // MA:PLAN(GG-T3715): fields Prop, Move, From, To, Start, End, Count, Size, Color with their docs.
    }

    /// <summary>One ability's 3D cast effect.</summary>
    public sealed class CastEffectDef
    {
        /// <summary>The ability's id in abilities.json.</summary>
        public string Id;
        // MA:PLAN(GG-T3715): fields Shot, Color, Accent, Impact, Seconds, Shake, Flash, Layers with their docs.
    }

    /// <summary>cinematics.json.</summary>
    public sealed class CastEffectSheet
    {
        public List<CastEffectDef> Effects = new List<CastEffectDef>();

        // MA:PLAN(GG-T3715): Find(id), Picture(effect) and Validate(db, problems): every castable ability has one, ranges, known names, no two alike.
    }
}
