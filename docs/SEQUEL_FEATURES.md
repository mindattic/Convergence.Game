# Sequel Features

The owner's running list of features wanted for Convergence but too much work for this game. Each is shelved for a possible sequel, not dropped. When the owner shelves something, add it here with the date, why it was shelved, and where its work lives (tickets, code, docs), so a sequel can pick it up.

This game's canon loop is the stage list (BIBLE §34). Nothing here is in scope for it.

How a sequel is built (what is engine and what is title, engine tags, the UPM package a sequel pins, fixes-only on a shipped title, each title's own save format): [ENGINE.md](ENGINE.md).

## The overworld map and the travelling caravan

*Shelved 2026-12-09 (owner, GG-T2597).* The stage list replaces it. A sideways road over the map's relief and clouds was tried on 2026-12-11 (GG-T2969) and put back on the backburner the same day (owner, GG-T2978): a region is a plain top-to-bottom list of spaces ending at its boss. An overworld is what lost Terra Battle 2 its players, who mostly wanted to battle.

What it was going to be:
- A decorative, owner-painted map per region, with places to tap and location cards.
- The caravan travelling a winding route worked out from the terrain, through canyons and along fjords and rivers, with the route ahead drawn dotted (TravelLine, the terrain cost grid, RoutePaths).
- The party leaving the caravan to travel faster, off-road into the wilderness, and coming back to it.
- Road against cross-country speed, with caravan condition and repairs paid in wood, cloth, fibre, food and water.
- Gathering resources in the wilderness, with yields and regrowth.
- Random encounters while travelling; lairs with a marked mini boss.
- Stages revealed only as the caravan arrives; waypoints you can't pass with a stage uncleared.
- Quest givers, targets and roaming bounties drawn as marks on the map.
- Vendors restocking on arrival at a settlement, with shelf counts.
- A world sim: danger, predators, wild events, waystones, camp sites, a clock and weather.

Where it lives: epic GG-T2481 (caravan route and free-roaming heroes) and its children, GG-T1941, GG-T2275, GG-T1763 to GG-T1768, GG-T2007, GG-T2055 and GG-T2057, all closed won't-do on 2026-12-09. The map code and data are removed from this game under GG-T2656. Recover them from git history before that removal (for example commit a56c52f7).

## Cosmetic microtransactions: themed characters and alternate art styles

*Shelved 2026-12-10 (owner, GG-T2855).* This game is a one-time $4.99 purchase with a free Prologue demo: no Diamonds, no real-money summoning, no in-app purchases. Owner: *"that way I don't have to do the diamond summon bullshit that people hate; all the microtransactions can come in the sequel with like Christmas themed characters or art in another art style."*

What it would be in a sequel:
- Optional, cosmetic-only purchases: seasonal or themed characters (e.g. Christmas) and alternate art-style sets for the cast.
- Built on a swappable-art system in which every character's primary artwork can be replaced by another set. All the art is generated, so new sets are cheap to make.

What carries forward from this game: the look and art swapping that exists here (wardrobe, variant picker, cosmetic looks) stays in this game, unlocked through play and gold rather than money, so a sequel has the system ready. The Diamond store, IAP, season pass and paywall code being removed by GG-T2855 is in git history (`App/Services/UnityIapDiamondStore.cs`, `App/Screens/DiamondStoreScreen.cs`, `Meta/Offers.cs`, `Meta/SeasonPass.cs`, `Meta/Paywall.cs`, BIBLE §25.18 / §25.18.1).

## The Skill Hex: one shared hexagon board as the whole character system

*Shelved 2026-12-19 (owner, GG-T3631, plan in [design/RESOURCE_REWORK.md](design/RESOURCE_REWORK.md) section 9).* Owner: *"Skill Hex is out; save its idea but remove the code; simpler character assignment: 4 equipment slots: Head, Torso, Gloves, Boots, then 4 ability assignments from Skills, Spells, and Items."*

Why it was cut: with Skills on a real-time recharge, Spells paid in Life, item stacks and four ability cells per hero, a second build system on top made character assignment heavy for a play-anywhere game. Each hero needed a long board walk to read and plan, and the board's stat nodes were most of a hero's growth, so the power curve lived in a screen most players would skip. Four gear slots and four ability cells say the same thing in one glance.

What it was (signed off 2026-11-24, "this is it, perfect"; built GG-T1031 to GG-T3597):
- **Board shape.** One axial hexagonal lattice shared by every hero: radius 19, 1141 points (radius 16 and 817 points until GG-T3581 added three outer rings of Open slots for the ability roster). Six identity stats round the corners clockwise from the top: VIT, STR, AGI, SPD, WIS, INT. Six wedges, each from one stat to the next, were the families: Martial (VIT to STR), Brawn (STR to AGI), Shadow (AGI to SPD), Wild (SPD to WIS), Brains (WIS to INT), Grace (INT to VIT).
- **Nodes.** Points with (Q - R) mod 3 = 0 were ability slots, every other point a stat passive, so every ability sat in a ring of six passives. *Passive* nodes gave +2 of the nearest stat, or +1/+1 between two stats, stored per node so they could be hand-tuned; the outer rings copied their inward neighbour. *Ability* nodes taught one ability each (each ability placed at most once; after GG-T3520 only passives and reactives). *Open* slots were empty, kept for future content or DLC (63 at the end). Each hero had one *Signature*, the move only it started with.
- **Heroes and Start paths.** Each hero was a 4-point Recipe (its spot on the stat hexagon, e.g. WIS 3 / AGI 1) plus a Signature plus a connected Start path of 12 to 47 nodes it joined with, free (`SkillHexProgress.Join`). 66 heroes were placed; Basher, Operative, Technician and Tinkerer were cut; one Wild druid-brawler was added.
- **Capacity rules.** A hero owned a connected set of nodes and could buy any node next to one it owned: Passive 4 SP, Ability 10 SP (the planner priced passing through an ability at 16). Any hero could reach any ability; distance was the price. Skill points came from levels (reaching level L paid L, so L(L+1)/2 - 1 by level L), clutch plays (1, at most 3 a battle), found points on the road and in chests, and bounties. Respec cost 100 + 50 x level gold and refunded bought nodes, keeping the Start path. Passives learned off the board took a passive slot (2, a 3rd at Lv 10, a 4th at Lv 20).
- **The game around it.** HeroBoard (owned nodes, board stats, board abilities), SkillHexProgress (join, buy, buy a route or a cart, respec), SkillHexCart (a planned list bought in order), BoardBot (the camp routine's spender), NextAbility (the cheapest route to the next ability), the Training board lesson (`Training.Teach`, a route bought free), SkillHexScreen and SkillHexView (pan, zoom, plan, buy), and the Hero screen's Talents column.
- **Tools and pages.** `tools/skillhex` (sync.py wrote the page's copy, validate.py checked schema, ids, Recipes, Signatures and connected Start paths, cadence.py simulated when each hero gained each ability, capacity.py and regenerate.py rebuilt rings and slots), the editor at `docs/design/skill-hexagon/index.html` (plan a build, edit the board, edit a hero's path) with PLAN.md, DECISIONS-2.md, GAPS.md and SIGNATURES.md, and `docs/design/ability-cadence`.

What this game kept: each class's Recipe moved into `classes.json`, and its Start path's stats and the hex's stat gain went into the class's `BaseStats`, `Growth` and Lv 20 milestone along the Recipe (GG-T3631, numbers in BIBLE section 3.0). Each class's own passives and reactives are innate from Lv 1; actives come from the Lv 1/3/6/11 roster and Tomes.

Where it lives: `Assets/Convergence/Resources/Content/skillhex.json`, the code and pages named above, and their tests (SkillHex*Tests), in git history before their removal under GG-T3631 (for example commit e57fa88c).
