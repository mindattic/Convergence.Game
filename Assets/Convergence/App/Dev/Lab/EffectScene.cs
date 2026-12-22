#if CONVERGENCE_DEV || UNITY_EDITOR
namespace Convergence.App.Dev
{
    // MA:ARCH(GG-T3716 < GG-T3699) Developer Scene
    //   Purpose:   the owner looks at one ability effect alone, over and over, without playing a battle (owner 2026-12-21).
    //   Shape:     a full screen: a real board with the ability's own caster and fitting targets, the ability's name and facts,
    //              Previous / Play / Next, a loop switch, a speed (1, 1/2, 1/4), and lists to pick a hero, then one of its abilities.
    //   Flow:      Settings > Developer > Developer Scene, or a launch into "lab:effect:<abilityId>" (tools/effects.py and the
    //              Studio's Launch button) -> EffectScene -> CastCinematic.Play with that ability's recipe, nothing else.
    //   Contracts: dev builds and the editor only. Never touches the save. Automation can play an id and hold any moment of it
    //              (AutomationServer "effect" route), which is how stills and clips are made.
    //   Files:     this, ScenarioBuilder.cs and ScenarioLander.cs (the target), SettingsScreen.cs (the row),
    //              AutomationServer.Dev.cs (the route), tools/effects.py.
    //   Mockup:    [Back]        Developer Scene
    //              Red Mage  -  Fireball   Spell, Fire, one foe
    //              [ board: caster below, foes above ]
    //              [Previous] [Play] [Next]   Loop: On   Speed: 1x
    //              [Heroes v] [Fireball] [Ignite] [Frost] [Bolt]
    // MA:PLAN(GG-T3716): the screen.
}
#endif
