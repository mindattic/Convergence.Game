# Convergence.Game standing goal

The standing goal lives in the repo so a crash, a `/clear` or a new CLI can't lose it (golden rule MAT-T744, Layer 4).

## Active goal, set 2026-12-19 in session 3d1a74b3 (word for word)

> clean up the game so that its streamlined with each character having just 4 special abilities to unlock so that players will want to swap out characters alot because certain stages are going to have things liek Poison casting frogs which needs a party with Antidote or immunity; or lightning spells because amphibians are weak to lightning (something the new info view will show you once you've killed one, which also adds that enemy entry to the beastiary; info mode on a tile shows you everything on that tile, first the actor, then the traps or other ground things, then the terrain type (no special terrain types now but put in the enum for future slowing or lava or w/e)

## Requests in flight when the 2026-12-20 crash hit

- **"perform camera rotations and zooms and cinematic variety"**, plus the six filmed problems (GG-T3688). The code is done (42762480, 354533e0); the refilm and close are left. See the `MA:PLAN` markers in `tools/cast_film.py`.
- **"yes, keep cinematic its awesom! game changer!"**: the cast cinematic ships on.
- **Next after GG-T3688:**
  - GG-T3689: a unique cinematic per ability, the first feature built under the golden rule (skeleton first).
  - GGS-T160: the Studio preview of those cinematics.

## Earlier goals (history)

- 2026-12-17, session c7accd4c: migrate Convergence.Game to Unity 7 (7000.0.0b1), work until flawless, review and clean up all the code, no duplicate logic.
- 2026-12-11, session d174d9ae: work tirelessly to finalize gameplay and streamline it for mobile; tooltips on tap for everything; keep streamlining the UI.
