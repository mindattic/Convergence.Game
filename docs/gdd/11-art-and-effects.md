# Art and ability effects

> The look, the asset types and their specs, and the grammar that turns an ability into its own 3D effect.
>
> Part of the [game design document](../GDD.md).

## Art direction

Painted fantasy adventure on a dark, warm "Manapunk" stage. Characters and places are paintings; the interface is ink-dark
panels with brass and coloured light. Nothing is photographic, and nothing is gory: no blood, no wounds, no sexual content.
A child can read a fight and an adult is not embarrassed by it.

| Rule | Why |
|---|---|
| The unit is the brightest, sharpest thing on the board | The player reads positions first, and sliding is most of the game |
| One light source per picture, upper left | Portraits, icons and 3D props sit together |
| Colour means something: each element, side and rarity owns its colour | A colour used for decoration lies to the player |
| Every status, element and danger also has a shape or a word | Colour alone fails colour-blind players |
| Text is drawn by the game, never painted into art | It must translate and scale |

Colour roles, type, spacing and components: [DESIGN_SYSTEM.md](../DESIGN_SYSTEM.md). Icon style and palettes:
[ICONS.md](../ICONS.md). The Somnolith's own look: [SOMNOLITH_VISUAL_SPEC.md](../SOMNOLITH_VISUAL_SPEC.md).

## Asset types and specs

Every type below is signed off by the owner before it ships ([chapter 14](14-release.md), [signoff/README.md](../signoff/README.md)).
Files live under `Assets/Convergence/Resources`, named `<subject>-<two digits>`.

| Asset | Folder | Size | Rules |
|---|---|---|---|
| Portrait | `Portraits` | 1024 x 1024, transparent | Whole figure, facing the viewer, feet visible: the same art is the board tile (cropped), the dialogue figure and the 3D hologram. A recolour mask (`-mask`) where the class has breeds |
| Ability icon | `AbilityIcons` | 88 x 88 | One subject, readable at 32 px |
| Item icon | `ItemIcons` | 88 x 88 | The object alone, three-quarter view |
| Status icon | `StatusIcons` | 88 x 88 | One bold shape in the status colour |
| Interface icon | `UI/Icons` | 88 x 88 | One concept, one icon, everywhere |
| Battle and place background | `Backgrounds` | 768 x 1536 or 1536 x 3072 | Portrait; the middle stays quiet behind the board |
| Sky | `Skies` | 512 x 1024 | Behind the Somnolith and its debris |
| Road plate | `Roads` | 4096 x 2048, tiles left to right | Far, middle, near; the far plate carries the sky. Never paint the Somnolith in: the game hangs it over the far plate, per region (`sky.json`), so every road has it |
| Tile and ground art | `Tiles` | 256 x 256 | Tiles without a seam |
| Cast effect | `Content/cinematics.json` | data | This chapter |
| Hit effect | `Content/hitfx.json` | data | This chapter |
| 3D prop | `App/Battle/Cinematic/CastProps.cs` | built in code, up to about 250 triangles | Known by its silhouette alone |

New art comes from the owner. Agents list what is missing in [ART_GAPS.md](../ART_GAPS.md) and [ART_BATCH.md](../ART_BATCH.md).

## The cast cinematic

Whenever a unit uses a skill, a spell or an item, the board tips back into real 3D, the caster and everyone it touches rise
from their tiles as tall holograms of their own portraits that turn into the real characters (GG-T3859), the ability's own effect plays between them, and the board tips
back flat. It replaces the caster's cut-in and the flat projectile.

| Beat | Seconds |
|---|---|
| Board tips back 58 degrees, figures rise one after another, caster first | 0.4 |
| The effect runs | 0.6 to 1.8, set by its recipe |
| Board tips back up | 0.4 |

- **Shots.** Five cameras: push-in (over the shoulder), arc, crane (high and wide), low orbit and snap zoom. A recipe names its
  shot, or the cast's shape picks one in rotation. Every unit involved stays whole in the picture. Some casts lean the camera.
- **The floor fades.** The ground and its grid fade out as the board tips back and return as it tips up, so the units' tiles and
  the holograms stand clear over the region's painting (owner's direction; dial `cast.floor-fade`).
- **Impact.** Each recipe says when it lands. At that moment the targets flash, the damage or healing numbers appear, the
  camera shakes, the landing sound plays, and the screen may blink once in the effect's colour.
- **Tap skips it.** A tap anywhere ends it at once; the result is never delayed by waiting.
- **It can be turned off** with the `cast.cinematic` dial; it ships on.
- An ability that changes the board itself (a wall, a pull, painted ground, a push into the air) also plays its flat effect, because
  the player must see which tiles changed.

## Pincer energy and armor walls

These play inside a pincer, on the flat board, so they must read at a glance and never hold a chain of slides up.

- **Energy flows.** Each supporter that helps sends a ribbon of its energy into the attacker it helps: a solid,
  translucent band with oil-on-water colour over the support's own colour, on a gentle wave. The attacker absorbs it
  with a glow. A shard sends the same ribbon to the attackers, their supporters and the party bar. No loose particles.
- **It builds.** Supporters go one at a time, 0.24 seconds apart, each with its portrait and a charge sound two
  semitones above the last. The attackers' cut-in comes after them, then the blows. The next supporter starts as the
  last one's ribbon arrives, so the ribbons overlap.
- **Armor walls are steel.** A wall fills its whole tile edge: dark metal, a lit top edge, one riveted stud per pip. A
  lost pip is an empty socket. It draws under its owner's HP bar and stops short of the HP bar of the tile above.
- **The weakness mark sits inside the walls.** It takes the tile's top left corner, one wall thickness in, so no wall,
  status badge, weight or HP bar meets it whichever way the foe turns.
- **A wall breaks loudly.** A flash on the edge, large plates with streaks, and its own crash. The battle carries on
  under the shrapnel.
- **Reduce Motion:** the ribbon is a straight band that fades, and a broken wall throws nothing.

Dials: `aura.*`, `hit.wall-thickness` and `hit.shrapnel-*` ([FEEL_LAB.md](../FEEL_LAB.md)).

## Effect grammar

An effect is three to nine **layers**. Each has a kind, a start and end point, a time window, a count, a size and a colour.

| Kind | What is seen | Says |
|---|---|---|
| Prop | Solid 3D models: weapons, bombs, bells, chains, 50 in all | What was thrown, swung or used |
| Motes | Sparks that gather, burst, rise, fall, spiral or stream | Energy moving, and which way |
| Ring | A shockwave along the ground | Weight, reach |
| Sigil | A turning magic circle | A prepared spell |
| Crack | Glowing fractures in the ground | Force into the earth, frost, lightning |
| Cone | A fan sweeping out from the caster | Breath, roar, spray |
| Pillar | A column of light | Judgement, healing, arrival |
| Beam | A straight ray | A direct, unavoidable strike |
| Lightning | A jagged flickering ray | Lightning only |
| Tether | A swaying link with light running along it | Drain, bond, transfer |
| Slash | A crescent cut, or a flurry | Blades and claws |
| Dome | A shell of light over a unit | Protection, or a cage |
| Cloud | Smoke, gas, dust, steam | What lingers |

Points: the caster (chest, feet, above), each target (chest, feet, above) and the ground at the centre of all targets. A layer
that touches a target is drawn once for every target, up to six.

**What makes a good one**

1. It shows what the ability does. A pull drags inward, a knockback throws outward, a drain runs back to the caster.
2. It has three beats: wind-up, the act, the landing. Something new begins at the impact.
3. It has one hero: one layer is the biggest and brightest, and the rest serve it.
4. No two abilities make the same picture. The content check compares shot, layer kinds, props and paths, and ignores colour.
5. A hero's four actives belong together through a shared accent or a returning prop, and still differ at a glance.
6. Physical skills are matter: props, slashes, dust. Magic circles belong to spells. Items show the item.
7. Short beats long. A jab runs 0.7 seconds; only a boss's or a final active earns 1.4 or more.

## Effect recipe format

`Assets/Convergence/Resources/Content/cinematics.json` holds one record for each of the 367 abilities that can be cast (every
Skill, Spell and Item ability). The full field list, with limits, is the code: `Core/Content/CastEffects.cs`.

```json
{"Id": "fireball", "Brief": "A ball of fire gathers in the mage's hands, flies, and bursts over the foe.",
 "Shot": "PushIn", "Color": "#FF7A1F", "Accent": "#FFD36B", "Impact": 0.56, "Seconds": 1.2, "Shake": 0.6, "Flash": 0.4,
 "Layers": [
  {"Kind": "Motes", "Move": "gather", "To": "Caster", "Start": 0, "End": 0.3, "Count": 24, "Size": 1},
  {"Kind": "Prop", "Prop": "flame", "Move": "fly-to", "From": "Caster", "To": "Target", "Start": 0.2, "End": 0.58, "Size": 1.6},
  {"Kind": "Ring", "To": "TargetFeet", "Start": 0.55, "End": 0.95, "Size": 1.6}]}
```

All times are shares of the effect, so changing `Seconds` alone speeds it up or slows it down. `Brief` is what the owner reads
when signing it off. Content validation refuses a missing or duplicate record, an unknown name, a value out of range, a passive
ability, and two effects that make the same picture.

## Hit effects

Ordinary blows from sliding are not cinematics. They play flat on the board in a fraction of a second, from
`hitfx.json`: one profile for each weapon and attack type, with its motion (arc, thrust, crush), particles, mark, hit-stop, shake
and tint. Slides chain quickly, so a hit effect never holds up the next slide. The sounds are in [chapter 12](12-audio.md).

## Motion rules and Reduce Motion

- Every effect plays out over time; nothing simply appears.
- One screen blink per effect, at most 0.45 of full strength, tinted, falling away in under a fifth of the effect. Nothing strobes the whole screen.
- Camera shake follows the Screen shake setting, down to none.
- **Reduce Motion:** the board stays flat, the figures and each layer fade in on their middle pose and fade out. No flying props,
  no shake, no blink. The numbers and sounds stay, so nothing is lost but the movement.
- Every effect works with the sound off, and every effect has a start sound and a landing sound.
- Budget: at most 12 props and 60 motes in a layer, nine layers, six targets.

## Developer Scene

One effect at a time, without a battle. Development builds only.

- **From the game:** Settings > Developer > Developer Scene. Pick a hero or foe, then an ability. Play, loop, half or quarter speed,
  previous and next. Tap the board to replay.
- **From a command line:** `python tools/effects.py play <abilityId>` opens the game straight on that effect.
- **Clips and stills:** `python tools/effects.py shoot` films every effect whose recipe or drawing code changed and rebuilds the
  gallery `artifacts/effects/index.html`: a clip, four stills, the brief and the launch command for each ability, grouped by hero.

The scene uses the same renderer, camera, sounds and recipes as a battle, so what the owner approves is what ships.

## How to add an effect

1. Write the record in `cinematics.json`. Start from what the ability does, not its element.
2. `python tools/effects.py shoot <abilityId>` and look at the clip at full speed.
3. Compare it with the same hero's other effects in the gallery.
4. The owner signs it as `effect:<abilityId>`. Any later change to its record puts it back to unsigned.

A new kind of layer or a new prop is code: add it to `CastFx`/`CastFx.shader` or `CastProps`, to the lists in `CastEffects.cs`, and
to the table above.
