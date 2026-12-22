"""Show one ability's 3D effect alone, or film every one of them.

MA:ARCH(GG-T3717 < GG-T3699) Effect launcher and gallery
  Purpose:   the owner sees each ability effect outside a battle: launched live in the Developer Scene, or as a clip and stills.
  Shape:     play <abilityId>: start the deployed game straight into the Developer Scene on that effect.
             shoot [ids...]:   drive the Developer Scene through the automation server; per effect write
                               artifacts/effects/<id>.png (four moments side by side) and <id>.mp4.
             index:            artifacts/effects/index.html, every effect by hero, playable from disk, with its launch command.
  Contracts: one game player at a time, muted, never touching the owner's mouse. A recipe whose hash is unchanged is not refilmed.
  Files:     this, tools/harness.py (launch, call), tools/scenario.py (window size), App/Dev/Lab/EffectScene.cs.
"""
# MA:PLAN(GG-T3717 < GG-T3699): play, shoot, index.
