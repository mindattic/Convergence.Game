# Economy, items and the caravan

> Every currency, source and sink, item type, vendor, craft and side activity.
>
> Part of the [game design document](../GDD.md).

Full records: [items](catalog/items.md), [quests](catalog/quests.md), [regions](catalog/regions.md). Paths below are under `Assets/Convergence/`; content files are under `Resources/Content/`. Nothing is sold for real money (`Features.Monetized` is false in both products).

## Currencies

| Currency | Comes from | Goes to |
|---|---|---|
| Gold (start 200, `StartingGold`) | Foe kills, chests, road treasure and caches, dialogue, quests, bounties, Crucible waves, selling, stacks over `MaxStack` (auto-sold) | Gear, consumables, recipes, repairs, facilities, hires |
| Aura Shard (`mat_diamond`) | 3 per region milestone, refined from Dust | Lucky craft, summon pulls. A Shard price can always be paid in gold at 6 per Shard (`GoldPerDiamond`) |
| Aura Dust (`mat_aetherite_dust`) | 1 per victory, +4 on a first clear (`DustPerVictory`, `FirstClearDustBonus`), ruin finds (15), or 2 gold each (`GoldPerDust`) | 10 Dust refine into 1 Shard at the Aetherist (`DustPerShard`) |
| Summon Ticket | 10 to start, 1 per first clear, 5 per chapter, 1 per 5 wins, 1 for the first win of a day, 1 per 5 more best Crucible waves (`Meta/SummonTickets.cs`); 10 fragments make 1 | Summon pulls |
| Food (start 10) | Meat from game animals (`ClassDef.Meat`) | Meals: 1 per party hero per camp rest |
| Camp Kit (cap 3) | See [camps](07-world.md#settlements-and-camps) | Making a new camp |

**Gold from a kill** is the foe's drop-table coins when it has any; no foe table does, so it is `max(1, round(max(1, XP x 0.5) x random 0.8 to 1.2))`. The chain bonus raises XP and so gold. Difficulty scales it (`RewardGold`), and New Game+ multiplies it by `1 + 0.5 x cycle`.

## Items and stacks

| Type | Count in `items.json` | Rule |
|---|---|---|
| Equipment | 1,198 | 4 slots: Head, Torso, Gloves, Boots. Only the 111 pieces in those slots are live. The other 1,087 are retired gear: never worn, sold or crafted. |
| CraftingMaterial | 74 | Recipe, enchant and quest inputs. |
| Consumable | 28 | A stack with uses. |
| Tome | 11 | Teaches a passive or skill and is used up. Uncommon 400, rare 700, epic 1,200 gold. |
| Chest | 4 | Wooden, iron, gilded, tithe. Opening rolls its drop table (at least one item), coins and an XP find chance. |
| RecipeScroll | 3 | Discovers a recipe. |

**Consumable stacks.**

- A stack has 3 uses by default (`Uses`); Revival Charm and Smoke Bomb have 1.
- Stacks never merge or refill. `MaxStack` caps the number of stacks held.
- A battle slot `item:<id>` draws from the most-used stack first. An empty stack is removed and the slot clears.
- A new hero's item slot starts with one owned stack.
- Outside battle, a healing consumable uses one use of a stack. A Tent heals the whole roster.

The 4 loadout slots and their battle rules are in [battle actions](04-battle-actions.md); equipping is in [heroes](05-heroes.md).

**Armor sets** (`armorsets.json`): 20 sets of 4 pieces, levels 1 to 40, with bonuses at 2 and 4 pieces. A hero has 2 passive slots, plus 1 at level 10 and 1 at level 20.

**Selling.** A sale pays the item's `SellValue`, or `max(1, BaseCost / 2)` when it has none. Retired gear sells at `BaseCost`. Worn gear pays its share of durability left, and a used stack its share of uses left (minimum 1). Quest items cannot be sold.

**Durability and repair** (`Meta/Economy/Repair.cs`). Armor wears. Repair only at camp.

- Cost: `ceil(missing x BaseCost / Durability x 0.15 x 1.6^repairs)`, minimum 1 (`RepairRate`), then less the Armory discount.
- Each repair lowers the piece's maximum by 1. Masterwork pieces have a higher maximum.
- Broken gear can only be salvaged.

## Vendors and stations

The camp's vendors, crafting and caravan are closed until the party makes camp.

**The Merchant** (`Meta/Economy/Shop.cs`) sells 82 items (48 materials, 19 consumables, 15 armor pieces) at `BaseCost`. An empty bottle costs 4 gold.

- Stock opens in 8 tiers, at the start and after stages `greenvalley-03`, `bloom-04`, `lanternroad-04`, `swamp-06`, `desert-06`, `morrowsshadow-04` and `cave-03` (`VendorTiers.OpensAfter`).
- Anything bought once stays listed. A counter a reachable stage needs is listed early.
- **Bargains:** 4 armor pieces at 35% to 60% of `BaseCost`, with 10% to 40% durability, never below their resale price. The shelf rotates after each battle.

**Settlement vendors** sell a fixed list at `BaseCost`, with no tiers, only while camped there.

**Restocks.** Visiting a settlement adds its materials to the Blacksmith, Alchemist or Enchantress shelf for good, and opens the recipes that use them.

| Settlement | Vendors | Restocks |
|---|---|---|
| Tithe | Herbwife, Weaver | Forge, Alchemy |
| Harrowmere | Quartermaster, Copyist | Forge, Enchant |
| Blackwick | Charcoal Market, Bowyer | Enchant, Alchemy |
| Sevenfold Gate | Lanternwright, Iron Stair Armoury | cyclops eye, dragon scale, essence spark |
| Keelmoot | Reed Binder, Hag-Wise | ectoplasm, shadow essence, mistress veil, naga scale |
| Cinderhall | Trial Forge, Apothecary | demon shard, flame and poison essence |
| Glassdelve | Glasscutter, Exiles' Remedies | dragon scale, shadow essence, reaper shroud |
| Whitefold | Furrier, Hearthnight Fair | frost core, frost essence, cyclops eye |
| Spire Market | Tapwright, Night Market | cyber core, vampire fang, holy essence |

**The caravan** (`caravan.json`) holds upgrades bought at camp.

| Upgrade | Cost by level | Effect |
|---|---|---|
| Medic Wagon | 600, 1,400 | After a victory, heals 25% or 40% of missing HP, up to 50% of max HP |
| Armory | 350, 800, 1,500 | Repairs 20%, 35%, 50% cheaper |
| Scouts | 300 | The Journey screen shows foes |
| Enchanter's Wagon | 250, 350 | Armor enchants 20% or 40% cheaper |
| Quartermaster's Ledger | 450, 1,100 | Salvage yields 25% or 50% more |
| Forge | 600, 2,500, 6,000 | Copper (up to Uncommon) to Iron (Rare), Steel (Epic), Mythril (Legendary) |
| Alembic | 500, 3,000 | Clay Still (Common) to Glass (Uncommon), Silver (Rare and finer) |

Aura Casks (400, 900, 1,800) adds to the team ability bar, which is switched off. It is not offered for sale while the bar is off (`Features.OffersCaravan`); a save that owns it keeps it, with no effect.

## Crafting, forging and enchanting

**Stations** (`Meta/Economy/Crafting.cs`): the Blacksmith forges and the Alchemist brews. Each has a rank: Apprentice, Journeyman at 150 XP, Master at 450 (`VendorTiers.RankXp`). A craft gives 15 XP, a salvage or repair 8. A recipe's `Tier` needs the matching rank.

**A recipe is open** when its tier is at or below the Merchant tier reached, or it has been crafted before, discovered, or opened by a restock. Result rarity sets a floor tier (Uncommon 2, Rare 3, Epic 5, Legendary 7). A recipe scroll, or first picking up its rarest input, discovers it. The live set is 63 Forge recipes (56 gear, 7 materials; 2 to 610 gold) and 32 Alchemy recipes (22 consumables, 10 materials; 0 to 200 gold).

**Potency.** Two recipes take a stronger input for a stronger result. Example: 2 slime gel and 10 gold brew 2 Healing Potions; 1 pure slime gel and 1 slime gel brew 1 Greater Healing Potion.

**Masterwork** (forged gear, single results).

- Chance: `0.05 + party Luck x 0.002 + (smith level - 1) x 0.05`, at most 0.35.
- A masterwork has stats x 1.10 to 1.20 and more durability.
- **Lucky craft** costs 50 Shards (`LuckyDiamondCost`, or 300 gold): +0.40 chance, at most 0.75, stats at least x 1.15. It is offered only where `LootBoxPolicy` allows paid random results.

**Salvage** returns half the Forge recipe's inputs (minimum 1), or materials by rarity when there is no recipe, scaled by durability with at least 1 of the cheapest. It gives smith XP.

**Armor enchants** (`armorenchants.json`). The Enchantress binds a passive into a worn armor piece. One per piece; a new one replaces it. There are 6: four at tier 1 (40 gold) and two at tier 3 (150 gold), each with Arcane Dust and a second material. The Alchemist's rank must reach the enchant's tier. The first one is free of gold.

**Onboarding.** The first armor forge is guided, the first enchant is free, and the first skill is taught in the Prologue.

## Meals and rest

A camp rest heals everyone and serves the chosen meal when Food covers the party (1 per hero). An inn serves it free. The meal is picked on the camp screen; the default is Camp Stew. It lasts 3 battles (`FedBattles`). After 6 battles unfed (`MalnourishedAfter`) every stat drops by 2.

| Meal | Effect while fed |
|---|---|
| Camp Stew | +1 Vitality |
| Chili Pepper Cake | Hits have 30% to burn |
| Bitterroot Broth | Poison damage halved |
| Warm Oat Porridge | Ice damage x 0.6 |
| Honey Bread | Regenerates 2 HP each turn |
| Hunter's Skewers | +2 Strength |
| Sage Tea Cakes | +2 Intelligence, +1 Wisdom |
| Viper Jerky | Hits have 30% to poison |
| Ember Tea | Fire damage x 0.6 |

**Well Rested** comes only from a night at an inn. It lasts 3 stages fought (`WellRestedStages`), won or lost, and raises max HP by 10% (`WellRestedHpBonus`). The Crucible and drills neither use nor spend it. Its other effect (team ability points) is switched off. Resting at camp never grants it, nor does a settlement with no inn. The camp menu's Inn row is a camp rest: free at a camp, settlement or road checkpoint, otherwise 1 Camp Kit.

**Rested points** (Stamina) are switched off in both products (`Features.Stamina` false): no fight is gated or charged, and no meter, cost or refill shows. The kept code (`Meta/RestedPool.cs`, `App/UI/PaywallUi.cs`), when on, limits launches: 10 points, 1 per launch, 1 back every 10 minutes. A refill costs `100 + 15 x (highest cleared stage index + 1)` gold, or 25 Shards. The demo, test mode and automation are unlimited.

## Recruitment economy

The party holds 6 (`MaxPartySize`). A new game starts with the Knight, Barbarian and Cleric. Recruits arrive at the roster's average XP.

| Route | Cost and rule |
|---|---|
| Story joins, guests, recruitables, quest rewards | Free. See [story](09-story.md) and [heroes](05-heroes.md). |
| Summon pull (`Meta/Gacha.cs`, `banners.json`) | 1 Ticket, or 100 Shards. A Standard pull picks evenly among summonable heroes. A Featured banner gives its heroes 50%, rotates every 14 days, and has a spark at 25 pulls. |
| Chosen hero | 1,500 gold (`SummonGoldPrice`). |
| Duplicate | An Echo: 1 XP point, up to 5 per hero. Later duplicates give 2 Ticket fragments. |
| Trust | A road wanderer (25% of battles) joins at 6 Trust; a pincer with them gives 2, a heal 1. |
| Request (`requests.json`) | Bring an item: Druid Brawler (heartwood), Swordmaster (oni horn). |
| Mercenary (`Meta/Mercenaries.cs`) | Temporary, see below. |

A hero of a switched-off feature is not offered: while Taming is off the Monster Tamer is in no pool and its Featured banner leaves the rotation.

**Mercenaries** (`mercenaries.json`) open with bounties.

- The board offers 3. Daily rate per battle: Myrmidon 60, Prizefighter 55, Raider 50, Ritualist 65, Doctor 70, Courier 45 gold.
- Terms are 3, 5 or 10 battles. Price is rate x term, with 10% off per term step.
- One haggle per offer: -20%, hold, +15%, or they walk. The odds depend on temperament.
- Every battle, won or not, counts down all contracts and refreshes the board.
- At 1 battle left the mercenary offers renewal, 10% off per renewal up to 30%. A departing mercenary returns gear.

## Quests, bounties and requests

**Quests** (`quests.json`, 40). Kinds: defeat a foe or family, bring items, clear a stage (with party or no-fall terms), reach a level, learn a skill, recruit, set a flag, pay gold. A quest opens when its `Unlock` stage is cleared and its `Requires` quest is done. Progress counts only on a victory. Rewards are gold (up to 2,500), an item, XP points, Tickets, a hero or a story flag.

Two authoring rules:

- A `LearnSkill` quest naming a hero asks only for one of that hero's own actives. Not yet built: `q_ronin_guard` asks the Ronin for `duelist_guardstance`, which only the Swordmaster has.
- `Requires` never names a quest from a later region. Not yet built: `q_hags_hand` (Arkgrave) requires `q_antivenom` (Ember Reach).

**Bounties** (`bounties.json`, 12; `Meta/Bounties.cs`). The board holds 3 and refreshes every 3 battles. A bounty marks a foe at a stage and wave. It pays `150 + 50 x campaign stage index` gold, sometimes with an item, XP points or a rule break (TwinTurn, Undying, AxisWard). Claim at the board.

**Requests** are the two bring-an-item recruit offers above.

## The Crucible

An endless seeded arena (`Meta/Crucible.cs`). It needs a camp, a party and at least one met foe family. It opens with the Crucible station, and is always open in New Game+.

| Rule | Value |
|---|---|
| Waves | Up to 99 |
| Level | Party level + wave number |
| Enemies | `min(5, 2 + wave / 3)` |
| Elites | From the 5th wave: `min(3, 1 + (wave index - 4) / 5)`, at +3 levels |
| Gold per cleared wave | `10 + 5 x (wave index + 1)`; the first wave pays 15 |
| Groups | Authored groups from `encounters.json`, each used once before any repeats; no family twice in a row |
| Arena | Blocks and theme of a random stage already reached |
| After a run | Party healed; gold, items and XP kept (no catch-up XP) |

Every 5-wave rise of the best run pays a Ticket. Records are kept per turn mode.

## Prices and pay targets

Prices are content fields (`BaseCost` in `items.json`, `Gold` in recipes, costs in `caravan.json`).

| Item | Gold |
|---|---|
| Healing Potion (heals 50) | 25 |
| Antidote | 20 |
| Second Wind | 30 |
| Rally Draught | 50 |
| Smoke Bomb | 50 |
| Greater Healing Potion | 55 |
| Hi-Potion | 75 |
| Remedy | 250 |
| Tent | 300 |
| Revival Charm | 450 |
| X-Potion | 500 |
| Armor pieces | 30 to 1,520 |

Targets ([BALANCE_TARGETS](../BALANCE_TARGETS.md) sections 6 and 7):

- Gold is never the wall: at most 10% of skipped purchases are for lack of gold.
- At every stage start the bank covers repairing the party and one potion per hero, also after a wipe.
- At each region's boss the bank is 0.5 to 3 times the cost of the region's newest set piece.
- At most 15% of a region's gold comes from replays.
- The first piece of a newly opened set is bought or forged within 3 stages; a full 4-piece set within 8.
- One hire per region is affordable by its last stage.

## Switched-off systems

| System | Switch |
|---|---|
| Real-money packs, purchases, offers, season pass | `Features.Monetized` false. The code stays. |
| Taming and domestication | `Features.Taming` false |
| Stamina (Rested points) and its refills | `Features.Stamina` false. The code stays. |
| Renaming a hero and its class title | `Features.HeroRename` false until GG-T3756 shows the name on every screen |
| Team ability bar, its Dust conversion and Casks | `BattleConfig.AbilityCurrencyEnabled` false |
| Weapon, legs and jewelry gear, and weapon enchants (`enchants.json`, the Enchant-station recipes) | No slot exists |
