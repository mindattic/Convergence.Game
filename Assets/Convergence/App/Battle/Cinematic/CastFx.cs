using Convergence.Core.Content;
using UnityEngine;

namespace Convergence.App
{
    // MA:ARCH(GG-T3715 < GG-T3699) Cast effect renderer
    //   Purpose:   draws one CastEffectDef inside CastCinematic's 3D rig: ground marks, light, volleys of props, motes.
    //   Shape:     CastFx owns the objects it spawns. A layer whose From or To is a target is drawn once per target.
    //   Flow:      CastCinematic builds the rig and the holograms -> new CastFx(...) -> Tick(u, clock) every frame with u the
    //              share 0..1 of the effect -> Dispose with the rig.
    //   Contracts: every pose is a pure function of (u, seed), so a replay, a still at a chosen moment and slow motion all agree.
    //              Reduce Motion (calm): each layer holds its middle pose and only fades; props, shake and flash are not drawn.
    //              Draw order: board < ground layers < holograms < props < light in front.
    //   Files:     this, CastProps.cs (meshes), PropMotion.cs (prop paths), Resources/Shaders/CastFx.shader (every flat layer).
    public sealed class CastFx
    {
        // MA:PLAN(GG-T3715): Body (feet, height, caster), constructor, Tick, ShakeAt, FlashAt, Dispose; one builder and one pose per CastLayerKind.
    }
}
