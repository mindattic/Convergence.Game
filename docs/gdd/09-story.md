# Story and lore

> The world, its history, the cast, the plot beat by beat, both products' endings, the tone.
>
> Part of the [game design document](../GDD.md).

Two products tell two stories in one world. **Convergence: Fall of Somnolith** (storyline `cdos`) is the main story.
**Convergence: Prologue** (storyline `cdos-demo`) is the free, separate story set in the year before it. "The opening
prologue" below means the first scripted stretch of Fall of Somnolith, not the free product.

A beat marked **(build list)** is canon that the shipped text or code does not yet carry.

## Premise

For ten thousand years the Somnolith has circled the world, and now it is coming down. No one knows whether it will end
the world or save it. This age runs on its power all the same.

Halcyon, the empire that stopped it in the sky and fell soon after, knew it would not stay stopped. On the night it fell
it laid one of its commanders down to sleep, to wake when the Somnolith came back. That sleeper is the player, **the
Commander**. The Commander knows one thing whole, the plan: gather the warriors of this age, wake Halcyon's
**Ward-Engines** one by one, and bring everyone to one place at one hour. What happens there, only the Commander knows.
The story never says.

The road there runs east through eight regions. The Choir's leader, **the Hierarch**, is the villain.

## Life goes on (prose rule)

Owner direction, 2026-12-09; audit GG-T2701, 2026-12-24. The Somnolith is this world's Moon, not its sun
([Data/Prose/canon/08-world.md](../../Data/Prose/canon/08-world.md)). It and the tithe belong to the main story: the road
crawls, chapter scenes, boss scenes, the Choir's quests and the few heroes whose past turns on them. Everything else
(camp chat, side quests, hero lore, region blurbs, barks) is about trade, feuds, harvests, tolls, families and work.
No place is named for the Somnolith: Shardfall, the Anchor Wastes and "past the last road" are retired for the Ember
Reach, the Hoarfrost and the Ashfells. The audit's rewrites are a Prose draft (batch `gg-t2701`) awaiting the owner.

## The Somnolith

| Fact | Rule |
|---|---|
| What it is | A living thing that came in from the dark about ten thousand years ago. It is not a moon. |
| Name | "The sleep-stone" (*somnus* and *lithos*). Text says "the Somnolith" in full. Never "Morrow", never "the moon". |
| The other body | One ordinary Moon hangs beside it: round, pale, always the same size. Nothing happens to it. |
| Look | A lumpy, potato-shaped mass of grown stone: blade-like crystals, bubbled blue and violet lumps flushed red, pale tufts, light leaking from the gaps. It trails a wake of debris. |
| State | Stopped mid-arrival and held asleep. It is coming closer and swells in the sky as the road goes east. |
| Character | A force, not a person. It never speaks, bargains or explains. Every motive belongs to people. |
| Purpose | Unknown. Enemy or saviour is never answered. No text calls it an angel or a demon. |

Exact shape, material, tumble and debris values are in [SOMNOLITH_VISUAL_SPEC.md](../SOMNOLITH_VISUAL_SPEC.md) and
[chapter 11](11-art-and-effects.md).

### Aura, the thing it gives off

**Aura** is the Somnolith's energy, and it is also part of every living person. Player text never says "mana".

- It lights Halcyon tech, Choir lamps and Underspire neon. All magic is Aura gathered and shaped.
- Its debris grinds apart in the air and settles as **Aura Dust**. A heavy fall is the **Aurafall**. The Aurasmith
  refines dust into **Aura Shards**, which hold their charge.
- Halcyon bound the Somnolith through its own people: their Aura into its sleep, its Aura into them. If it dies, the
  Aura in everyone goes out. If it wakes, its Aura flows back to it. If people stop feeding it, it wakes.
- Drawing Aura down also pulls the Somnolith closer.
- A person drained too far goes white and empty. These are the **Hollow**. The art rule follows: white is hollowed,
  colour is alive.
- In battle it shows as **Life**, the one resource ([chapter 4](04-battle-actions.md)).

**Halcyon's key.** Halcyon keyed its machines to its own people's Aura. Everyone born since carries a thinned thread, so
the orbs, doors and archives lie dead. The Commander's Aura is whole. Near the Commander, Halcyon tech wakes. It answers
the Commander's presence, not the Commander's will. That is why capable people follow a stranger, and why the Choir
hunts that stranger.

**Author-only.** The Somnolith may be a piece of a larger living organism shared with other MindAttic settings, hidden
under accreted rock. No text, character or scene ever says so.

## History of the world

| When | What happened |
|---|---|
| About 10,000 years ago | The Somnolith arrives. Halcyon's singers sing the first Lullaby and stop it in the sky. |
| Within one lifetime | Halcyon draws on its Aura and builds the towers, the Anchors, the Still, the Ward-Engines, the Arks and the waystone roads. |
| The same lifetime: the night Halcyon fell | The pull is growing and Halcyon tries to flee in the Arks. Lifting them breaks the Somnolith's sleep for one night. Aura surges back up every line, the tides throw the Arks inland, the Anchors crack and the city falls. |
| That night | Halcyon's last engineers lay the Commander down with the plan. A remnant keeps singing and becomes the Choir. |
| The long forgetting | Halcyon's archives ran on Aura, so its memory went dark with it. Survivors keep drawing, and the truth becomes myth. |
| Later realms | The Barrow Kings raise the cairns and standing stones. The Road Builders pave a road over Halcyon's and set milestones no one can read. |
| About 600 years ago | The hill lords swear the oaths the Free Holds still keep. |
| About 200 years ago | The Ember Wars, Cinderhall's raids west, end in a treaty at Sevenfold Gate. |
| Now | A long peace. The Choir takes its tithe. The Somnolith is visibly larger than anyone's grandparents saw it. |

One clue survives: art older than about ten thousand years shows the Moon alone.

## Factions, peoples and places

### The world is wider than the sky

The Somnolith is this world's Moon, not its sun. Most people, on most days, think about harvests, prices, weddings,
boundary stones, taxes and floods. Test any new line: would it still make sense if the Somnolith were only a bright
moon? Most quests, songs, place names and quarrels should pass. No region, stage, settlement or landmark is named for
it, and eastern regions are not more about it than western ones.

### Six peoples

| People | Rule and seat | What they argue about | Heroes |
|---|---|---|---|
| The Free Holds | Hold-lords under old oaths elect a High Seat at Harrowmere. | Succession: House Marrow holds the chair, House Drennick is buying votes, House Tallow guards whoever wins. | Moor and hill knights and militia |
| The Lantern Road | The Lantern Council of sword-schools and shrines, at Sevenfold Gate. | The tolls. | Ronin, monks, ninja |
| The Street | Guild-gangs under Halcyon's ruins (Redline, the Lamplighters, the Copper Hands). | Turf and the old Aura taps. | Couriers, fighters, thieves |
| The Fen-dark | No rulers. Kin-circles led by their eldest women meet at moots on grounded Arks. | Whether to shelter a Choir runaway. | Witches, healers, runaways |
| The Ember | A Flame-Throne won by trial at Cinderhall. | Trade with the west or raid it. | Red-and-black knights |
| The Wild | Herding clans bound by marriage, meeting at the great fairs. | Grazing, and the young who leave. | Tamers, wild children, the Reddenwood-touched |

Which class belongs to which people is in `factions.json` and [heroes.md](catalog/heroes.md).

### Powers

- **Halcyon** is gone. Its city is still lived in.
- **The Choir** is a church, not a crown. It is strong where it tithes: the moors, the holds, the Still, the Cathedral.
  Once a year its white collectors take Aura, "the colour", from each hold, and the Lullaby sings it up to keep the
  Somnolith asleep. The Lullaby takes more than it needs. The surplus, **the skim**, fills the Cathedral organ, and the
  Hierarch drinks it. Its forces are the Red Seal (tithe wardens), the Bulwark (soldiers in white power armour) and the
  Kiln Guard (porcelain Hollow knights). Most of the Choir believes sincerely.
- **The Watch** are Halcyon's Anchor guard, still at their posts.
- **The Infernalists** are Ember heretics who want the Somnolith down, living in exile in the Ashfells.
- **The Lettered House** of Harrowmere measures old ruins. The Choir buys up and locks away old script.

### Monsters

| Kind | What it is |
|---|---|
| The Hollow | Drained people: porcelain knights, white-sheeted crowds, mannequins, mocking echoes. Red in the cracks means some Aura is left. |
| Fallen with the shell | Cyclopes, sandmaws, skelepedes: things from the Somnolith's crust. |
| Halcyon's failures | Prototypes, cyber-zombies, heavy troopers, mecha armour, tech gremlins. |
| Too much red | Hellspawn, infernalists, the Demon Lord: bodies that took more Aura than they could hold. |
| Natural | Wolves, bats, frogs, slimes, trolls, yetis, nagas. Tree golems are moss over old bone. |

### The Long Road, west to east

Full region rules are in [chapter 7](07-world.md) and [regions.md](catalog/regions.md).

| # | Region | Settlements | Country and custom | Ward-Engine sleeps | Guardian |
|---|---|---|---|---|---|
| 1 | The Tithe Moors | Tithe, Harrowmere | Sheep, barrows, hill-forts, barley ale. The Ladders are scorch-arcs where Arks fell back. | Under the Sleeping Stone | The engine itself, then the Holdwright of the Inner Wall |
| 2 | The Reddenwood | Blackwick | Red-leaved forest over Road Builder ruins; charcoal burners; the Reaping. | Under the chapterhouse on the oldest bridge | The Rooted Templar |
| 3 | The Lantern Road | Sevenfold Gate | Gorge stairs, sword-school tolls, ash kept in lanterns. | In the shrine at the pass | The Oni of the Pass |
| 4 | The Arkgrave | Keelmoot | Fen, grounded Arks, smoked eel, the dead given to the water. | In a sunk Ark's engine room | The Drowner |
| 5 | The Ember Reach | Cinderhall | Red canyons, trial-fires that burn without wood, red-pepper bread. | Under fused glass | The Crystal Brute |
| 6 | The Ashfells | Glassdelve | Black glass, ash, miners in debt to the Choir. | In the deepest delve | The Demon Lord |
| 7 | The Hoarfrost | Whitefold | Blue Anchor arches, herding clans, the Hearthnight fair, the Still. | Between the arches | The Chain Warden |
| 8 | Halcyon | Spire Market | The old city: night markets, guild-gangs, the white spire and Cathedral. | Below the organ loft | The Hierarch |

The year turns on Lambing Fair, Long Day, Reaping and Hearthnight. Stoneset, the last night of the year, is the one
feast the Somnolith gives everyone. A caravan's guest is under its protection; harming one is the worst crime on the road.

### Ward-Engines and Aura Waystones

A **Ward-Engine** is a machine the size of a hill, one per region. A sleeping one leaks Aura, and whatever grew fat on
the leak is its **Guardian**. A woken one hums, warms the ground and brightens its region's waystones. It does nothing
else until the last one wakes. An **Aura Waystone** is an outlying stone of the engine. It slows the Somnolith's fall.
Only the Commander can see or wake one.

The war council argues about what the engines are for. No text picks a reading.

| Reading | Held by |
|---|---|
| A wall that pushes the Somnolith back up | The Blacksmith |
| A beacon that chooses where it lands | The Alchemist |
| More taps, like the Anchors | The Aurasmith |
| A house lit for a guest (Halcyon's word "ward" also means a guest in your keeping) | The Enchantress |
| No opinion; the Merchant keeps the tally and the Innkeeper keeps the table | The Merchant, the Innkeeper |

## The Commander

- The player. A person of Halcyon, one of its commanders, laid down asleep on purpose and woken on time after ten
  thousand years in an outlying Halcyon tank-house under the Tithe Moors. The Commander did not die. The Choir's tithe,
  running through the tanks, kept the sleeper alive.
- No one else was laid down. No hero is a sleeper.
- Leads and advises; never fights and never takes a tile. Battle orders and advice are in
  [chapter 4](04-battle-actions.md).
- Remembers the plan, how some Halcyon things work, and other commanders' faces. Does not remember why Halcyon fell or
  what the Somnolith is.
- Never drawn and has no portrait. Scenes address the Commander and offer replies.
- Text says "the Commander". The player's name (`{commander}`, falling back to "Commander") is used only in direct
  address. Text never assumes a gender; the pronoun tokens default to they/them.
- Only the Commander sees the old roads and waystones, so the caravan goes where the Commander says.

**What the road gives back.** The Commander's arc is learning what Halcyon did and that they were part of it: Halcyon
chose to feed the sleeper and drink the spill, and the Commander's face is among those who chose.

## The cast

Heroes are named by role with the article ("the Cleric"), never by a personal name. Every hero class has a female and a
male look with identical story. All heroes are present-day people.

### The war council

The caravan's vendors are the Commander's war council. **They carry the plot; heroes do not.** Each knows one piece and
keeps one thing back. Shipped text calls them by role. The personal names are working names awaiting the owner.

| Role (NPC id) | Working name | Joins | Knows | Keeps back |
|---|---|---|---|---|
| The Merchant (`merchant`) | Nell Coppergate | At the wake | Prices, debts, the Choir's ledgers. Calls the Commander "partner" and keeps the tally. | On the first night she meant to sell the Commander to the Collector. |
| The Blacksmith (`blacksmith`) | Edric Vane | After The Tithe Moors I | Metal. The Captain's pressed smith, who forged the Collector's plate. | He left a seam in that plate on purpose. |
| The Alchemist (`alchemist`) | Sen Arakawa | After The Tithe Moors II | Aura in bodies; flux for Halcyon metal. | The Commander's light brightens as the Somnolith nears. |
| The Enchantress (`enchantress`) | Isolde Wray | After The Arkgrave I | Halcyon script. | She has found the Commander's name on an Ark roll. |
| The Aurasmith (`aetherist`) | Quint Halder | After The Ember Reach IV | Twenty years weighing Aura in the Choir's mines. | His own shards are in the organ. |

**The Innkeeper** (Sorrel Ashby of Tithe, `innkeeper`) joins after The Tithe Moors II, feeds the council and takes no
side.

### The caravan

The wagon is the Tithe Collector's white tithe wagon, taken at Tithe's toll bridge. It never goes back. Its crew speak in
barks only and are not advisors.

| Name | Wagon |
|---|---|
| Brannoc | Aura Casks |
| Old Hask | Armory Wagon |
| Lio | Enchanter's Wagon |
| Sister Ilsabet | Medic Wagon |
| Wren and Dace | Scouts |
| Osk | Quartermaster's Ledger |

### Heroes with a story thread

Six heroes have three private scenes each with the Commander (Trust tiers 1, 3 and 5), and every pair among them has a
scene together (Cohesion). The threads are personal and never deliver the main plot.

| Hero | Thread |
|---|---|
| The Barbarian | A brother tithed grey. The Barbarian broke the collector's arm and fled, and fights a battle rage called "the red". |
| The Cleric | A book of the names of those steadied at the tithe tables who came back Hollow anyway, among them a girl named Wren (not the scout). The last page turns from the lost to the kept. |
| The Red Mage | A live coal kept nine years. Burned hands from trying to warm a Hollow aunt, who one day asks after the Red Mage. |
| The Engineer | A debt to Redline over Tap Seven, a Halcyon seal that shut itself, and a notebook of questions about the Commander. |
| The Knight | A hold oath cut into a shield, a sister who carries water, and the Captain's levy. |
| The Sage | A cord of knots, the first for Wick, an apprentice who climbed to the Cathedral to be made whole. |

Other heroes have an advice conversation at Camp. A new recruit gets a greeting written for their people.

### Heroes who join through the story

| Beat | Joins |
|---|---|
| The opening prologue | The Knight, the Barbarian and the Cleric, three Moorfolk the Merchant hired (a party picked without the Barbarian is joined by them at the ford camp; the Knight and the Cleric then stay with the caravan and may join on the road); then the Red Mage, freed at the toll bridge |
| After The Tithe Moors I | A Mage: the Hexer, from the fens (the Red Mage in a save that has not met her) |
| Start of the Ember Reach | A Support, by default the Engineer, stranded after the Choir's dig |
| Start of the Hoarfrost | A Tank, a hold guard on the Anchor ice: the Knight if not yet in the roster, else the Paladin |
| Start of Halcyon | A Healer, by default the Sage, under the spire |
| Requests | The Druid Brawler (an oath-staff needing heartwood) and the Swordmaster (a school needing an oni's horn) |
| Field recruits | The Ronin (Tithe Moors III) and the Sellsword |

If the named hero is already owned, `Summon.StoryPick` gives the beat's second choice, then another free hero of the same
role.

### Antagonists

| Name | Who |
|---|---|
| The Hierarch | The Choir's human leader, always "the Hierarch". Alone knows the whole truth. Has drunk the skim for two hundred years and does not stay down while the Choir sings. Wants the Commander as Halcyon's key. |
| The Captain | The Free Holds' militia captain who sold the holds' tithe to the Choir and calls it keeping the quota. The story's pursuer: beaten on the moor, last seen at the Ember Reach's Guardian battle. |
| The Tithe Collector | The Captain's man who bleeds Tithe. |
| Regional foes | The Holdwright, the Rooted Templar, the Oni of the Pass, the Swamp Mistress (a grounded Ark's pilot), the Lich (an Ark's captain who would not let his ship die), the Drowner, the Hollow Suit, the Crystal Brute, the Demon Lord, the Cyclops of the Thaw, the Chronomancer, the Chain Warden, the Kiln Captain, the Herd Boss. |

All bosses and their counters are in [chapter 6](06-enemies.md) and [enemies.md](catalog/enemies.md).

### Settlement people

They talk about ordinary life: debts, votes, pickles, feuds, herds.

| Settlement | People |
|---|---|
| Tithe | Wat Ashby (keeps the beds), Hesketh the Shepherd, Maudlin the Cairn-Keeper |
| Harrowmere | Ines of the Lettered House, Osric the Wool Factor, Sergeant Brask of House Tallow |
| Blackwick | Garrow the Collier, Pell of the Lettered House |
| Sevenfold Gate | Kaede the Toll-Warden, Hiro Arakawa |
| Cinderhall | Varra of the Trial-Fires, Joss Redhand, Oma the Breadwife |
| Keelmoot | Eldest Brannagh, Tobin the Eel-Smoker |
| Whitefold | Ulla Greyhorn, Kettil the Fur-Trader |
| Glassdelve | Foreman Durst, Cael the Exile |
| Spire Market | Vix of the Lamplighters, Old Ama |

## Plot of Fall of Somnolith, beat by beat

### Rules of the arc

- The game is battles, repairs and crafting; the story is the frame. Beats are short.
- Each region is one leg: an entry crawl, the road, a Guardian, a waking engine, then a chapter crawl into the next.
- One revelation per region at most, with one carrier.
- Talking to an advisor is always optional. Nothing the player needs is behind it.
- Heroes bark and bond; they do not deliver plot.

### The opening prologue

It plays in this order. The battle detail is in [chapter 2](02-core-loop.md) and
[STORY_SLICE.md](../STORY_SLICE.md).

| # | Where | What happens | Text |
|---|---|---|---|
| 1 | The vault | A heartbeat, frost on glass, voices. The Merchant's dead family lantern lights in the Commander's hand. | `prologue_wake` |
| 2 | The vault | Slimes come after the leaking Aura. The three Moorfolk's dead orbs light. | `prologue_vault_barks`, battle `prologue-vault` |
| 3 | Crawl | The five pages of the opening crawl, "Tithe Day". | `crawl:opening/1` to `/5` |
| 4 | The vault door | A boarding manifest, one name struck out and re-stamped VAULT. The Commander: "I had a seat." **(build list)** "Whatever you are, our orbs work near you. Come with us." | `prologue_vault_door` |
| 5 | The road | Wolves in the heather. The Ladders overhead: "nothing climbs the Ladders twice." **(build list)** | `prologue_road`, `prologue-ambush` |
| 6 | Tithe | Grey paint where colour was. A salvage family is short for this year's tithe. **(build list)** The Collector holds a Red Mage who would not pay. The Merchant gives her last Healing Potion, which goes on the first free slot. | `prologue_tithe` |
| 7 | Toll bridge | His men fall, but every blow rings off his plate. The party falls back. | `prologue_bridge`, `prologue_bridge_barks` |
| 8 | Camp at the ford | The Barbarian decides to go through the plate and learns Sunder, joining first if not in the party. | `prologue_camp` |
| 9 | Rematch | The plate shatters. The Red Mage is freed and joins. The chest holds a Tome of Bolt; the white wagon is theirs. | `prologue-bridge-b`, then `prologue_rematch` |
| 10 | The road | A dropped coin rolls uphill toward the Somnolith, and nobody names it. **(build list)** Only the Commander sees a glint on a bare hilltop. | `prologue_glint` |
| 11 | The Sleeping Stone | The hill unfolds into a Ward-Engine that only Lightning hurts. | `prologue_waystone`, `prologue-ward` |
| 12 | The stone wakes | The engine and the first waystone wake, and the Somnolith eases a hair. Far off, every grounded Ark lights, one by one, and something answers. **(build list)** The Merchant asks how many more. The Commander does not say. | `prologue_stone_wakes` |

**The fallen Arks** are up front from here: Tithe is an Ark-salvage town, the Hullpickers are its rival crew (one
optional road meeting), and road finds are Ark relics and ark-tin **(build list)**. The tithe itself stays colour, never
salvage. No scene or find here says when or why the Arks flew: that is the Arkgrave's revelation. What was chosen and
why: [STORY_OUTLINE.md](../STORY_OUTLINE.md), Prologue.

The scenes speak as the three Moorfolk whoever the player fields: they are the Merchant's hands, there from the vault on.

**Skip** leaves what playing leaves: the same party, Sunder and Bolt known, the Merchant's potion, the foes' XP, the
Collector's sure drops and his chest (the Storm Flask, 150 gold, the Tome read). Only chance drops and foes' coins are the
fights' own.

### Region by region

Stage numbers are the region's stage-list positions. Every region opens with its entry crawl
(`crawl:region/<theme>`). Scenes not listed (talks, quests, bonds) are optional.

#### 1. The Tithe Moors (`greenvalley`)

**Revelation:** none yet, only questions. Why does Halcyon tech wake for this stranger, and how does the stranger know
where the next engine is? **Commander:** gains a crew, a caravan and the first engine.

| At | Beat |
|---|---|
| Entry | The Commander asks why they walk these hills. The Merchant notes the tithe is triple the quota. |
| After I | The Merchant admits the vault job was never about scrap. The Blacksmith walks out on the Captain and joins. |
| After II | The Innkeeper catches up and joins. The Alchemist joins: everyone's light dims a little each year, the Commander's has not. |
| III | The Captain: "I sold it at quota." Beaten, he says the colour goes up the old road to the Still and past it. |
| IV to X | The hill holds, walled up in a succession quarrel. The Captain's colours stay on the gates. The Holdwright keeps the only way east. |

#### 2. The Reddenwood (`bloom`), chapter "Into the Reddenwood"

**Revelation (the Merchant):** the Long Road is older than the Road Builders. They paved over Halcyon's road, and the
waystones are its milestones (`bloom_milestones`, after IV). **Commander:** knows the way without a map, and does not know how.

Beats: woodcutters and charcoal burners, Lettered House digs, the Reaping, werewolves and flying monkeys, a forest order
that has guarded its chapterhouse so long it has taken root. The Rooted Templar holds the engine.

#### 3. The Lantern Road (`lanternroad`), chapter "Over the Pass"

**Revelation (the Alchemist):** a shrine mural, lit when the engine wakes, shows Halcyon's commanders climbing the pass
with lit orbs under a sky with no Somnolith. **Commander:** recognises the procession; learns their Aura is unlike anyone
else's. The shipped scene plays on entering the region.

Beats: the pilgrim road and its tolls. A calling circle opens summoning (after II). The oni chief at the climb's peak
takes the white wagon as his toll and gets back up while his raiders stand. The shrine boards open bounties. The Oni of
the Pass holds the engine.

#### 4. The Arkgrave (`swamp`), chapter "The Grounded Arks"

**Revelation (the Enchantress):** the manifest says the Arks sailed the night the city fell. Halcyon tried to run.
**Commander:** remembers boarding orders, and that they were sent to the vault instead. An Ark door opens for them, and
from here the Choir hunts the Commander, not only the caravan.

The manifest from the vault pays off here: it says what the Commander's struck-out seat was **(build list)**.

Beats: the Enchantress joins after I and reads the manifest before II; wreck fittings open the caravan's wagons after II; the Swamp Mistress claims a
hull and trades places with her coven; the Drowner holds the engine.

**Who answers the Enchantress (`swamp_enchantress`, decided 2026-12-22, GG-T3773; the owner may change it):** the
Merchant. The Aurasmith joins a region later, so he can't be there. The Merchant has been on the wagon since the wake,
and Halcyon coin is her subject. The Enchantress still says she pays a refiner in it, which sets up the Aurasmith's
question when he joins in the Ember Reach. The Alchemist was the other choice, but she already wrote to that refiner and
would have to say so. The new words are a Prose draft awaiting the owner.

#### 5. The Ember Reach (`desert`), chapter "Into the Ember Reach"

**Revelation (the Blacksmith, the Aurasmith):** the Hollow Suit is a Halcyon war-frame with no one inside. Halcyon
armed itself before it fell (`boss_intro_desert` and `council_desert`, drafts awaiting the owner **(build list)**).
The Captain is selling tithe-glass to Cinderhall's forges. **Commander:** remembers drilling with such a frame, and
sees the Captain fall for the last time.

Beats: the Engineer joins on arrival; shard-glass opens the Crucible after I; the Aurasmith joins after IV, asking who
paid for his shards in Halcyon coin; the walker at the dig; the Crystal Brute holds the engine while the Captain
collects.

#### 6. The Ashfells (`morrowsshadow`), chapter "Into the Ashfells"

**Revelation (the Enchantress):** a warning in Halcyon script over a sealed door. The Demon Lord was something smaller
and fed on an engine's leak until it became this. Halcyon knew the engines could be drunk from, and buried them
(`morrowsshadow_warning`, after the stage before the Guardian). **Commander:** begins to ask who else has been drinking.

Beats: miners paying the Halders' old debts to the Choir, Infernalists in exile, ash that hides anything more than two
tiles away. The Demon Lord holds the engine.

#### 7. The Hoarfrost (`cave`), chapter "Into the Hoarfrost"

**Revelation (the Merchant's ledgers, the Aurasmith):** the arches are taps, not supports. The Still's tanks hold far
more tithe than the Lullaby needs, the rest goes up the spire, and the tithe is what kept the Commander alive.
**Commander:** gains the Anchors, and learns their life was paid for with other people's.

Beats: the Watch salute one of Halcyon's and fight anyway. Their last captain hands over the chains, which only
Halcyon's Aura can work. The Keeper of the Great Anchor stamps and drags. In the Still the Innkeeper finds Tithe's own
tank. The Chronomancer keeps the clocks. The Chain Warden means to open the engine the Ember's way.

#### 8. Halcyon (`cityruins`), chapter "The Spire Stair"

**Revelation (the Enchantress, then the Hierarch):** a woken archive shows a council, a vote and the Commander's face.
Halcyon could not stop the Somnolith for good, so it fed it to sleep and drank what spilled. All Aura in people is the
Somnolith's. At the top the organ is the reservoir and the Hierarch drinks the skim. **Commander:** learns what Halcyon
did and that they helped do it.

Beats: guild-gangs and taps in the rain; the Sage joins; the Kiln Captain on the spire stair; three crews want the empty
spire and ask for the Commander by name; the organ plays the Lullaby the Commander once sang; the Hierarch at stage X:
"The Anchors keep it there. What do you keep?" "The rest."

### Chapter crawls

A chapter crawl plays once, after the first victory on the previous region's last stage. Titles come from
`campaign.json`, words from Prose. When a chapter crawl and a region crawl fall at one stop they play as one scroll,
chapter first. Two scrolls never play back to back.

| Key | Title | Opens |
|---|---|---|
| `crawl:chapter/ch05` | Into the Reddenwood | Region 2 |
| `crawl:chapter/ch01` | Over the Pass | Region 3 |
| `crawl:chapter/ch02` | The Grounded Arks | Region 4 |
| `crawl:chapter/ch07` | Into the Ember Reach | Region 5 |
| `crawl:chapter/ch08` | Into the Ashfells | Region 6 |
| `crawl:chapter/ch03` | Into the Hoarfrost | Region 7 |
| `crawl:chapter/ch04` | The Spire Stair | Region 8 |

The ids are not in road order. They are stable save keys.

## Plot of the Prologue, beat by beat

**Setting:** the last year before the waking. The Choir says the people have grown mean with their tithe, doubles it, and
sends an unnamed inquisitor east with the spring caravan to read the **Edict of the Fuller Tithe** in every land. The
Commander never appears and is never mentioned. The Prologue must not reveal the engines, Halcyon's choice, the Still's
tanks, the skim or what the Somnolith is; the Hierarch is only a seal on the Edict.

Six chapters, six lands, each a day the Edict arrives, each seen by someone who lives there. Each is one card and one
stage from its own preset party; nothing carries between them. The viewpoint characters appear on the cards.

| # | Card title | Stage | What happens | System shown |
|---|---|---|---|---|
| Open | The Last Year | none | The cold open sets the Edict on the road. | |
| 1 | Lambing Fair: the Tithe Moors | `greenvalley-04` | The Red Seal come for the doubled tithe and the hold's militia will not open. Sergeant Bram Tallow has until dark to choose a side of the gate. | Road, battle |
| 2 | Reaping: the Reddenwood | `bloom-05` | The inquisitor buys and burns old-script rubbings. Wenna of the Lettered House has forty sewn into her coat. | Settlement, inn, shop, forge |
| 3 | First Snow: the Lantern Road | `lanternroad-03` | The Council splits over letting Choir soldiers through toll-free. Daisuke of the Third Lantern carries his school's vote to close the gate, and the old mask walks the peak. | Summon |
| 4 | The Solstice Moot: the Arkgrave | `swamp-06` | A runaway asks for guest law. The kin-circles vote to keep her; Marra Wray takes her deeper into the reeds. | Camp |
| 5 | Hearthnight: the Ember Reach | `desert-05` | The Flame-Throne decides by trial whether to march on the Choir. Ysolt Cinderborn enters the pit to win it and say no. | Boss battle |
| 6 | Stoneset: Halcyon | `cityruins-04` | The Bulwark close the old taps. Pip Redline steals the Edict's last copy to show the gangs the Hierarch's seal. | Endgame battle |

## Endings

**Fall of Somnolith has one ending.** There is no choice and no postgame.

1. First victory over `cathedral-03`, the Hierarch. The Choir goes quiet, the organ breaks and the skim ends.
2. The eighth engine wakes and every engine answers at once. Each council voice speaks for its reading and for what it
   would keep. The Commander says nothing they have not said before (`convergence`).
3. The **Convergence** comes. The game shows that it has come, never what it is or what follows (the last line
   of `convergence`).
4. The `crawl:ending` crawl, "Still Here", then the credits, then the title. The words that match this chapter
   are a Prose draft awaiting the owner; until then the older approved crawl plays **(build list)**.

The save flag `story:ending` stops it replaying; New Game+ clears it. Every stage stays open for replay.

**The Prologue ends** on one card, "Stoneset": "Far to the west, on the moors, something old opened its eyes." Then,
across the land, the grounded Arks light one by one and something answers **(build list)**. Then the
buy page (`crawl:story/cdos-demo/buy`): the waking is where the full game begins. Finishing records the **Pioneer Pack**,
which the full game grants once with a thank-you card (`crawl:story/cdos/pioneer`). Only that flag crosses over.

## Tone and writing rules

- **Bittersweet.** Real losses and no clean wins, with warmth and hope between people.
- **Keep it simple.** It is a video game. No lore the game does not need.
- **Plain people first.** Ordinary life outweighs the sky ([above](#the-world-is-wider-than-the-sky)).
- **Keep the mystery.** Never say what the Somnolith is for, what the engines do when all are awake, or what follows the
  Convergence.
- **Spread the knowledge.** Nobody holds every answer. Truths come in pieces, each from one person.
- **One villain.** The Hierarch. Everyone else has reasons.
- **Words.** "Aura", never "mana" or "essence" for the lore. Shared game terms are tokens (`{Life}`,
  `{ForfeitTurnForAbilityCurrency}` for Focus) so a rename is one line.
- **Do not use:** angels, celestials or a sky war; "the moon" or "Morrow" for the Somnolith; sleepers other than the
  Commander; the Warden as the lead (the Warden is an ordinary present-day Lantern Road Tank).
- **Never gender** a hero or the Commander.
- **Voices.** The Merchant is quick and counts everything. The Blacksmith is terse and explains by fixing. The Alchemist
  is curious and clinical. The Enchantress asks questions. The Aurasmith wants receipts. The Innkeeper feeds first.
- **Interface text** follows [COPY_STYLE.md](../COPY_STYLE.md): second person, no ellipsis, verb-first buttons.

## Where the words live

Code owns rules; the Prose narrative engine (universe `gridgame`) owns every word a player reads as story. Agents draft
in Prose; only the owner approves and publishes. Flow, keys and commands: [PROSE.md](../PROSE.md).

| What | File |
|---|---|
| Canon staging copy | `Data/Prose/canon/01-08` |
| Conversations, crawls, descriptions and codex, glossary, barks, quests | `Assets/Convergence/Resources/Content/Text/*.json` (pulled from Prose; never hand-written into code) |
| Scene structure: triggers, speakers, choices, effects | `Resources/Content/dialogues.json`; authoring files in `Data/Dialogue/*.tree` |
| Regions, their entry order, crawl titles, prologue battles | `Resources/Content/campaign.json` |
| Storylines | `Resources/Content/storylines/cdos.json`, `cdos-demo.json` ([STORYLINES.md](../STORYLINES.md)) |
| Settlements, factions, caravan crew, codex links | `settlements.json`, `factions.json`, `caravan.json`, `codex.json` |

### When a scene plays

| Trigger | Rule |
|---|---|
| `Prologue` | At its opening-prologue step. |
| `ThemeStart`, `StageStart` | Before the battle on entering that region or stage. |
| `StageCleared` | Once the stage is cleared, at the next launch or on the way to Camp for a vendor's join. |
| `LevelReached` | On the way to Camp. The level 10 scene "Why We Ran" asks why the Commander's crew ran. |
| `Talk`, `Recruit` | When the player asks for it. |
| `Trust`, `Cohesion`, `Joined` | When a bond reaches its tier or a hero joins. |

A scene that a region lists as its own entry in `campaign.json` plays from that row, in list order, never early or twice.
Each region's stage-10 Guardian has a `StageStart` introduction (`boss_intro_*`). Each story beat plays once per save. Test Mode saves and bots see no story.
