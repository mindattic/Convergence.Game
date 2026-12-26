# Balance targets

Status: **Adopted design**, GG-T3091 (with GG-T3086 to GG-T3093, the balance loop). The owner delegates design calls:
each target below says why. This file says what "balanced" means as numbers that can be checked. It does not change
any content. `tools/balance_report.py` (GG-T3092) computes every metric here from BalanceSim runs (GG-T3089, GG-T3090)
and player Telemetry sessions, and marks each one in or out of band; `tools/balance_fit.py` (GG-T3093) proposes
content changes that bring the out-of-band ones back in. The events the metrics are built from are in
[BALANCE_DATA.md](BALANCE_DATA.md) (GG-T3086).

The golden rule still stands: good gameplay is hand-tuned feel in test rooms. These targets catch drift across the
whole campaign (a region that over-levels the party, a gold wall, a Guardian that wins nine times in ten). They do not
replace playing the fight. When a target and the feel of a fight disagree, the fight wins, and this file is amended
with the reason.

## 1. Conditions every target is measured under

| Condition | Value | Why |
|---|---|---|
| Monetization | **Off.** The product's monetization switch (GG-T3055) is off; until that switch lands, `Features.DiamondStore = false`. No Diamond pack, IAP, offer, season pass or paywall is bought or granted. A Diamond price paid with gold counts as gold spent. | Both products ship with monetization off (owner 2026-12-15). The game must balance fully without it, so no metric may lean on a real-money path. |
| Difficulty | **10 (Intended)** for every target. Level 5 is a spot check only: it must be at least as easy on every metric. | Level 10 is the designed game (BIBLE 22.9); lower levels only soften it. |
| Storyline | `cdos` (Fall of Somnolith) from a fresh save; `cdos-demo` (Prologue) from each chapter's preset. | The two products are balanced separately: the full game on a carried save, the Prologue on presets (DEMO.md 3.1). |
| Profiles | `steady` is the designed player. `casual` (spends late, retries less) and `greedy` (spends everything, retries more) bound it (GG-T3090). | One target band, tested from both sides: the casual floor must still progress, the greedy ceiling must not run away. |
| Sample | At least 20 seeds per profile for sim runs; a band's win rate needs at least 100 battles before it is marked. Fewer, and the report marks it "too few" rather than in or out. | Enough samples that one unlucky seed cannot move a verdict. |
| Sources | Sim runs (`source=sim`) for every metric but minutes. Minutes come from player and playtest sessions (`source=player`). Bot runs (`source=bot`) are reported but never decide a verdict. | A sim has no wall clock and plays without reading; a bot plays the real build but not like a person. |

**Shared terms.** *Party level* is the active party's average hero level, rounded (`Progression.PartyLevel`). *Band
start* of region *n* is `5(n-1)+1` (REGIONS.md rule 7: 1, 6, 11, 16, 21, 26, 31, 36). A *first try* is the first
`stage.result` for a stage on that save. A *replay* is any battle on a stage already won, or a road grind space fought
again after its first clear.

## 2. Arrival level per region

| Metric | Target (steady) | Casual / greedy | Why |
|---|---|---|---|
| Party level on the first `stage.result` of a region's stage 1 | band start, within **-1 / +1** | casual no lower than band start -2; greedy no higher than band start +2 | Every campaign stage's foes are fixed at `LevelOverride` = region start + list position / 2 (GG-T2915). Foe stats scale by about 1.07 per level of difference, so -2 is about 13% harder and +2 about 13% easier: past that the fight the stage was tuned for is not the one being played. |
| Party level when the region's stage 10 is won | band end (band start + 4), within **-1 / +1** | same as above | The Guardian sits at band end. A party that reaches it under-levelled hits a wall; one well over it skips the region's hardest fight. |
| Final party level (after `cathedral-03`) | **38 to 42** | casual 36+; greedy 43 at most | REGIONS.md rule 7: the game ends near level 40. |

The XP curve, not the stage list, is what moves these: XP per kill, `XpToNext` and the road's grind spaces. Region 1
counts from the vault (level 1) and has no arrival check.

**Measured** (GG-T3787, GG-T3825, 2026-12-26; 1,008 steady campaigns at difficulty 10, all finished; the runs every
"1,008 campaigns" note in this file means): median party level arriving in regions 2 to 8 was 6.2, 10.2, 16.2, 21.7, 26.7, 32.3
and 40.8 at the Cathedral, within a level of the band. The end level, 42.7, is just over the target of 42.

## 3. First-try win rate per stage band

Bands follow REGIONS.md's layout: every region has an opening, a middle with a mid-region boss (a named stage, e.g.
`swamp-03`), and a Guardian at stage 10.

| Band | Stages | First-try win rate (steady) | Why |
|---|---|---|---|
| Opening | stages 1 to 4 of each region | **85% to 95%** | The player is meeting a new biome and new foes; losing here teaches nothing yet. Not 100%: a fight that can never be lost is not a fight. |
| Middle | stages 5 to 9, not a boss | **75% to 90%** | The region's foes are known now; some losses come from not preparing. |
| Mid-region boss | the stages REGIONS.md names as mid-region | **60% to 80%** | A boss tests what the region taught (prepare or brute force: every foe has a preparable counter). |
| Guardian | stage 10 of each region | **50% to 70%** | The region's exam. A first loss is expected often enough that the counter is worth finding; a second try with the counter, or a level more, should win (section 5). |
| Final battle | `cathedral-03` | **45% to 65%** | The game's hardest fight, at the top of the curve. |

Casual may sit up to 10 points under each band and greedy up to 10 points over it. A band whose win rate is above its
top is out of band too: the fight is not asking anything. Region 1's opening is also held to **no wipe on stages 1 and
2** for every profile, since the tutorial runs there.

**Retry check:** for every Guardian and boss, at least **90%** of first-try losses are won within two more tries by
the same profile, without a replay of another stage in between. *Why:* losing should teach, and gear is fixed at
battle start, so the second try's change is the player's preparation, not grinding.

**Measured** (GG-T3788, 2026-12-26, 1,008 campaigns): each region's boss was won on the first try 62% (greenvalley-10), 65%
(bloom-10), 59% (lanternroad-10), 64% (swamp-05), 66% (desert-05), 58% (morrowsshadow-03) and 67% (cave-05) of the time; the final
battle 67%, two points over its band. Other stages ran 76% to 99%; about half the openings sit 1 to 4 points over 95%, left so on purpose:
a region's first steps are a rest after its boss. `swamp-10`, `desert-10` and `morrowsshadow-10` (85% to 94%) are over the Guardian band
because the region's hard fight is its story boss, not its last stage. Of first losses to a boss, 86% to 97% were won within two more tries,
except `bloom-10` at 73%.

## 4. Minutes

Battles are 2 to 5 minutes and sessions 20 to 30 (SPEC.md, the play-anywhere pillar). Minutes are wall clock from
player sessions, from the first event of a stage (or chapter) to its `stage.result` win, including road spaces,
settlements, camp and story between them; menus left idle for more than 2 minutes do not count.

| Metric | Target | Why |
|---|---|---|
| One stage battle (median) | **2 to 5 min**, median about 3.5 | SPEC.md's session shape: one battle fits a bus stop. |
| One region, stage 1 to the Guardian win (median) | **60 to 90 min**; region 1 up to **100** | Ten battles plus the road, a settlement and two camps: two to four sessions per region. Region 1 carries the tutorial. |
| Whole campaign (median) | **8 to 12 hours** | Eight regions at the band above. Long enough to earn a one-time price, short enough to finish in a few weeks of sessions. |
| No region | more than **1.5x** the median region | One slow region (too many grind spaces, too long a road) is a pacing hole even if the total is fine. |

**Measured** (2026-12-26, 1,008 campaigns): the median won battle took 62 party turns and the campaign 9,900. At a guessed 6 seconds a
turn that is 16 hours, over the target; real seconds a turn come only from players (Telemetry), so no stage was cut on the guess.
Lanternroad (1,600 turns) and the cave with the ruins (1,700) are the longest regions.

### Prologue chapters

| Chapter (DEMO.md 3) | Minutes (median) | First-try win rate | Why |
|---|---|---|---|
| 1 The Tithe Moors | **3 to 5** | 90%+ | First contact. |
| 2 The Reddenwood | **3 to 5** | 90%+ | Opens the town, shop and forge. |
| 3 The Lantern Road | **4 to 6** | 70% to 85% | Five heroes against an Oni that rises again (three won 15 of 4,241 tries: GG-T3783, 2026-12-23). |
| 4 The Arkgrave | **3 to 5** | 75% to 90% | The Camp Kit is the point: skipping it should lose. |
| 5 The Ember Reach | **4 to 6** | 55% to 75% | The demo's hardest fight, by design. |
| 6 Halcyon | **3 to 5** | 90%+ | The power fantasy ending. |
| **Total**, cards and buy page included | **22 to 28** | | About 22 for a player who skips every card. Inside the 30-minute promise with room for one retry. |

**Measured** (GG-T3790, 2026-12-26, 96 Prologues, all finished): first try won 98%, 100%, 80%, 82%, 65% and 97% for chapters 1 to 6,
all in band; median won battle 52, 65, 95, 63, 86 and 67 party turns. After the Power Amplifier
learned to work down a line (GG-T3847), 96 more: 100%, 99%, 80%, 80%, 55% and 99%, all finished; chapter 5 sits on the
edge of its band and is worth watching in playtests.

A lost Prologue battle costs nothing and is retried (DEMO.md 4), so a chapter's minutes include its retries.

## 4a. Ability casts per battle

Abilities are used only a few times in a tough battle and are never spammable; 95% of play is sliding (RESOURCE_REWORK.md,
GG-T3622). Counted **per hero**: a skill cast (its recharge emptied) plus a spell cast (its Life price paid). Per hero, not
per party, because every limiter is per hero (a skill's own recharge, the caster's own Life), so a party of five would
otherwise get five times the budget and the target would move with party size.

| Battle | Casts per hero (median) | Worst hero | Why |
|---|---|---|---|
| Tough (boss, Guardian, a 3-5 min stage) | **2 to 4** | at most **6** | A few deliberate uses: decision 1's recharge gives P1 skills 2-3 uses in 180-240 s. |
| Easy (a road ambush, under a minute) | **0 to 1** | at most **2** | A short fight is won by sliding; the opening half charge and one spell are the ceiling. |

Measured with `BalanceSim --casts file.tsv` (one line per battle: battle seconds, hero and foe skill and spell casts, the
busiest hero, the most-cast hero spell). HeroBot casts whenever a slot is ready and scores well, so it is the ceiling a
player could reach, not the typical player.

**Before tuning** (GG-T3622, seed 1, full game, steady, difficulty 10, abilities on, dials at RESOURCE_REWORK's plan):

| Battle | Battles | Seconds | Party skills | Party spells | Per hero | Busiest hero (median / max) |
|---|---|---|---|---|---|---|
| Boss stage | 30 | 202 | 12.5 | 15.5 | 4.9 | 12 / 40 |
| Other campaign stage | 54 | 213 | 11.5 | 13.5 | 4.5 | 11 / 23 |
| Road battle (easy) | 67 | 31 | 0 | 3 | 0.8 | 3 / 11 |

Skills sit near decision 1's arithmetic; spells are the overshoot: the busiest hero is a caster spending Life again and again
(one Green Valley Guardian hero cast 18 times). Spells have no recharge, and Life comes back from pincers, hits taken and
heals, so Life alone does not cap them. Tuning (the `core.recharge-*` and `core.spell-life-*` Feel Lab dials, LifeRules) and
the spell spam fix follow in GG-T3622's split tasks.

**After the spell recharge** (GG-T3668, GG-T3670: spells recharge 60 + 30 x P s on top of their Life cost; same settings,
dials otherwise unchanged; the stuck bloom-06 dropped from the before run, none stuck after; the run took fewer road
battles, 57 against 67):

| Battle | Battles | Seconds | Party skills | Party spells | Per hero | Busiest hero (median / max) | Over the worst-hero cap |
|---|---|---|---|---|---|---|---|
| Boss stage | 30 | 153 | 8.5 | 2 | 2.0 | 4 / 15 | 7 of 30 (before 26) |
| Other campaign stage | 50 | 153 | 7 | 2 | 1.7 | 4 / 18 | 8 of 50 (before 45) |
| Road battle (easy) | 57 | 25 | 0 | 0 | 0.0 | 0 / 4 | 3 of 57 (before 41) |

Spells fell from 13-15 a tough battle to 2, and the per hero median is inside the targets (tough 1.7-2.0, at the low edge;
easy 0). Every tough battle over the cap of 6 is a long one: 196-879 s, ten of them over 350 s (cave-05 879 s, busiest
hero 15; bloom-09 505 s, 18), and their busiest hero is a skill user, because recharge is per second. Raising the recharge
dials would push the median under 2, so the dials stay; the lever left is those stages' length (GG-T3667). The three
road battles over 2 are the long ones too (`gv-defend-farm-tithe` 94 s, `gv-wildboss-barrow-king` 102 s, `gv-defend-bridge-town` 145 s).

**Why the long battles are long** (GG-T3667, same settings; the tally now writes party `turns` and `kills`): the clock is
game time that follows turns, so these are long for a player, not a slow bot. Tough battles median 58-62 turns (2.5-2.8
clock s a turn, about 3 turns a kill); the long ones 87-193 turns (3-4.3 s a turn, 6-9 turns a kill), 9-19 modelled
minutes against section 4's 2-5. 5 of 30 boss and 10 of 52 other stages still had a hero over 6 (busiest 13 and 15). The fix is a
per-hero cast ceiling of 6 a battle (`core.hero-casts-max`, RESOURCE_REWORK "Spell recharge"), so the cap holds by
design whatever the length (built in GG-T3672); stage length itself stays a pacing finding.

**After the cast ceiling** (GG-T3672, `core.hero-casts-max` 6, same settings; before is GG-T3667's run):

| Battle | Battles | Seconds | Party skills | Party spells | Per hero | Busiest hero (median / max) | Over the worst-hero cap |
|---|---|---|---|---|---|---|---|
| Boss stage | 31 | 169 (154) | 11 (8) | 2 (2) | 2.5 (1.8) | 5 / 6 (5 / 13) | 0 of 31 (5 of 30) |
| Other campaign stage | 52 | 168 (160) | 10 (9) | 2 (2) | 2.4 (1.8) | 4.5 / 6 (4 / 15) | 0 of 52 (10 of 52) |
| Road battle (easy) | 70 | 28 (29) | 0 (0) | 0 (0) | 0.0 (0.0) | 0 / 5 (0 / 3) | 6 of 70 (4 of 69) |

No tough battle has a hero over 6, and the per hero median moved to the middle of the 2-4 target. The run won 146 of 153
battles against 150 of 151: the ceiling diverges the seeded run, so party skills and seconds shift too. Road battles are
under a 6 ceiling, not their 2 target; the six over 2 are the long ones, as before.

**The three long stages shortened** (GG-T3675, 2026-12-22). Measured alone, not in a campaign run: the same 12 seeds a stage
before and after, on rules that include the tiring lone hero (75f3b228f), HeroBot, difficulty 10, a party built at the level the
campaign runs above brought (17, 25 and 37; four heroes in bloom-09, six in the others), best armor set for the level. Battles
stop at 450 turns. Minutes are modelled at 6 s a party turn, not timed with players.

The bot sometimes shuffles: heroes swap tiles and never set up a pincer, which a player would not do. So turns are counted twice.
A turn is **shuffling** when the foes' HP and plate have reached no new low for more than three turns.

| Stage | All turns, median | Without shuffling, median | Minutes without shuffling | Share spent shuffling | Wins of 12 |
|---|---|---|---|---|---|
| `bloom-09` | 67 -> 50.5 | 65.5 -> 50 | 6.6 -> 5.0 | 23% -> 9% | 12 -> 12 |
| `swamp-04` | 109.5 -> 51.5 | 102.5 -> 49.5 | 10.3 -> 5.0 | 16% -> 4% | 12 -> 12 |
| `cave-05` | 124 -> 50 | 111.5 -> 49 | 11.2 -> 4.9 | 38% -> 11% | 9 -> 12 |

- **What made them long.** swamp-04: two Nagas, whose coils and eggs took over half its turns. cave-05: the Skelepede's six
  segments with four escorts around it. bloom-09: five Rooted Templars, walled on three sides. The bot's shuffling made the worst
  seeds (250 turns and up) but not the medians: all three were over 5 minutes without it.
- **What changed.** Fewer foes (16 to 14, 18 to 14, 22 to 14): the Nagas are gone (six other Arkgrave stages field them), two
  Templars give way to Onis, and cave-05 ends on the Chain Warden and the Skelepede alone, the coil cut from 6 segments to 3 (no
  other stage fields it). With 6 segments the new roster still ran 72.5 turns without shuffling. A lighter Skelepede was tried
  and dropped: it helped only the seeds that shuffled. Stage `XpMultiplier` and wave `ClearCoins` pay what the cut foes paid.
- **Still open.** All three sit at the top edge of section 4's 2 to 5 minutes, and a median here moves by about 4 turns from
  sample to sample. Trimming bloom-09 or swamp-04 more takes them under `region_waves.py`'s 90% rise floor.

## 5. Replays to keep level

| Metric | Target | Why |
|---|---|---|
| Replays per region needed to meet the next region's arrival level (section 2) | **at most 1** for steady and casual; **0** expected for greedy | The road and the ten stages should carry the party through the band on their own. One replay (or one extra grind space) is fine for a player who fell behind; needing more is grinding, which the play-anywhere pillar rules out. |
| Replays before a Guardian win | **at most 1** | The counter, not levels, should win a Guardian (prepare or brute force). |
| Whole campaign | **at most 8** replays for steady | One per region at most, and most regions need none. |

Replays a profile chooses for loot (greedy) are counted but do not fail the target; only the replays the profile
needed to reach the arrival level do. BalanceSim's profiles tag which replays were for level (GG-T3090).

**Measured** (2026-12-26, 1,008 campaigns): 16 replays a campaign, over the target of 8. They are the simulated player's own habit:
after three losses in a row it always replays a cleared stage (`TestLoop.LossesBeforeStepBack`), needed or not.

## 6. Gear tier affordable

A *gear tier* is the armor set ladder in `armorsets.json` (twenty sets of four pieces: Head, Torso, Gloves, Boots; each with a
`Level`, 1 to 40). There is no weapon slot (GG-T3632): Gloves carry the attack line. A tier
*opens* when the party level reaches its set's `Level` and its recipe is open (BIBLE 25.0.6 and 25.12.2).

| Metric | Target (steady) | Why |
|---|---|---|
| Stages from a tier opening to the first piece of it bought or forged | **at most 3** | New gear is the reward for a new level; waiting a whole region for it breaks the climb. |
| Stages from a tier opening to a full four-piece set for one hero | **at most 8** | One full set per tier gives the set bonus inside the region it belongs to. |
| Gold short at the moment a tier opens | none: the bank holds the first piece's **gold** cost (forge gold or Merchant price) at most **2 stages** after it opens | When a piece is late, it should be late for its materials (an enemy to hunt), never for gold. |

Casual may take up to 2 more stages on each count; greedy should be inside steady's numbers.

## 7. Gold is never the wall

Gold is a sink and a choice, never what stops progress. Materials, levels and preparation are the gates.

| Metric | Target | Why |
|---|---|---|
| Purchases and crafts the profile wanted but skipped, by reason | gold-blocked skips are **at most 10%** of all skips; the rest are materials, tier or bag | If gold is the reason most of the time, gold is the wall. |
| Gold at every stage start, after repairs | always covers **repairing the party and one potion per hero** | A player must never enter a fight under-repaired or with no potion because the bank is empty. |
| Gold after a wipe | the next try's repairs and potions are still affordable (wipe, then `gold.spent`) | Losing teaches; it must not also bankrupt. |
| Gold bank at each Guardian | between **0.5x and 3x** the cost of the region's newest set piece | Under 0.5x is a wall; over 3x means gold has stopped being a choice (nothing worth buying). |
| Share of gold from replays | **at most 15%** of gold earned per region | Gold should come from the road and first clears, not farming. |
| Summon Circle | one hire per region is affordable by its last stage without skipping a tier piece | Hiring is a real choice, not one that costs the party its gear. |

Diamond prices paid in gold (Features.DiamondStore off) are part of gold spent and count against these numbers like
any other price.

**Measured** (GG-T3789, 2026-12-26, 1,008 campaigns): the bank at each region's boss held 7.5 times the dearest piece the party could wear in
regions 1 and 2, then 2.3 to 3.3 times (20 to 54 times before armor's new prices). A campaign ended with 13,400 gold (67,000 before).
Repairs were about half of all spending, bargains a fifth. The first two regions stay over the band: the shop is small there and
a new player's purse should forgive a mistake. The other rows of sections 6 and 7 were not measured.

## 8. How the report reads these

`balance_report.py` writes one row per metric per profile per region (and per Prologue chapter): the measured value,
the band, and **in**, **out** (with the side: low or high) or **too few**. A run passes when every steady row is in
band and no casual or greedy row is outside its wider band. Out-of-band rows are what `balance_fit.py` works on; the
knobs it may turn are BalanceSim's overrides (enemy HP and strike, gold rewards, XP rewards and `XpToNext`, shop price
tiers, GG-T3090), never these targets.

Changing a target is a design change: amend this file with the new number, the date and why.
