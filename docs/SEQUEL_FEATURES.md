# Sequel Features

The owner's running list of features wanted for Convergence but too much work for this game. Each is shelved for a possible sequel, not dropped. When the owner shelves something, add it here with the date, why it was shelved, and where its work lives (tickets, code, docs), so a sequel can pick it up.

This game's canon loop is the stage list (BIBLE §34). Nothing here is in scope for it.

## The overworld map and the travelling caravan

*Shelved 2026-12-09 (owner, GG-T2597).* The stage list replaces it. An overworld is what lost Terra Battle 2 its players, who mostly wanted to battle.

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

## The skill hex board

*Shelved 2026-12-09 (owner, GG-T2705).* Too big for what a hero can buy (about 50 skill points by the end of the main story, around 6% of the board) and too heavy for a phone played in short sessions. Per-class growth tracks replace it.

What it is: one shared hex lattice of radius 16 (817 nodes: 546 stat passives, 222 abilities, 49 open slots) that every hero walks, in six stat families. Each class starts on its own path. Each node costs 1 skill point. It has a route planner, a pan and zoom view, and a bot that spends points.

Where it lives: BIBLE §25.6.7, `Assets/Convergence/Resources/Content/skillhex.json`, `Core/Rules/SkillHex.cs`, `App/Screens/SkillHexTab.cs`, `App/UI/SkillHexView.cs` and `tools/skillhex/`. GG-T2705 keeps it in the repo, unused.

## Cosmetic microtransactions: themed characters and alternate art styles

*Shelved 2026-12-10 (owner, GG-T2855).* This game is a one-time $4.99 purchase with a free Prologue demo: no Diamonds, no real-money summoning, no in-app purchases. Owner: *"that way I don't have to do the diamond summon bullshit that people hate; all the microtransactions can come in the sequel with like Christmas themed characters or art in another art style."*

What it would be in a sequel:
- Optional, cosmetic-only purchases: seasonal or themed characters (e.g. Christmas) and alternate art-style sets for the cast.
- Built on a swappable-art system in which every character's primary artwork can be replaced by another set. All the art is generated, so new sets are cheap to make.

What carries forward from this game: the look and art swapping that exists here (wardrobe, variant picker, cosmetic looks) stays in this game, unlocked through play and gold rather than money, so a sequel has the system ready. The Diamond store, IAP, season pass and paywall code being removed by GG-T2855 is in git history (`App/Services/UnityIapDiamondStore.cs`, `App/Screens/DiamondStoreScreen.cs`, `Meta/Offers.cs`, `Meta/SeasonPass.cs`, `Meta/Paywall.cs`, BIBLE §25.18 / §25.18.1).
