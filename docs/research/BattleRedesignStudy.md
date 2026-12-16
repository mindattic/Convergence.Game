# Battle redesign study (GG-T3327, 2026-12-16)

The owner's concern was that customization depth makes assembling a party exhausting, that abilities forfeit the
turn, and that rock-paper-scissors was ignored. The owner asked for research into similar systems, mobile ones
especially, and proof that battles get better. The owner approved the resulting plan on 2026-12-16 ("Start the plan").
The owner then changed it to one shared bar named **Momentum**, where every menu action costs Momentum and hero
cooldowns are deleted. The ticket tree is GG-T3335 (measure), GG-T3352 (Momentum), GG-T3365 (grid and targeting),
GG-T3370 (satchel and Prepare party) and GG-T3399 (weakness and combos).

Confidence marks: [S] means a source was fetched or seen in search results. [M] means from memory, not confirmed.

## How the game worked when this was written

- **Turn mode.** Mode A is the only turn mode (GG-T2445). One hero acts per party turn, and an ability, item, spell or
  Talk spends the **whole party's** turn (BIBLE §2.13). Guard banks unused seconds as charge.
- **Mana.** A party pool of 1000 points paid for spells; skills used cooldowns and items used stacks. An earlier
  measurement found 58% of minted mana overflowed (research/AbilityUsage.md).
- **Ability supply** was a 5-slot bar fed by the skill board (about 37 per wedge), Tomes, gear grants and items.
  GG-T3276 would have removed the cap.
- **Elements** form a counter table, not a cycle. Foe elements unlock only at Bestiary tier "6 defeats". The hero
  combo meter paid nothing.
- **A per-hero timeline (HeroTimeline) was soaked and rejected.** Smart bots won 20-50%, casual bots 0%, with 0.37-0.85
  hero actions per enemy turn (research/TurnModes.md:108-126). That rules out a real-time ATB.

## Precedents

- **Terra Battle** (the closest ancestor). One move per turn. Skills proc by chance on pincers and never cost the
  turn [S: TV Tropes, GameZone, GameSkinny]. Critics praised the "innate and enjoyable" slide and called it "an RPG
  stripped down to its barest bones" [S: Wikipedia].
- **Octopath Traveler / Champions of the Continent.** Boost points sit apart from the turn: +1 per turn, bank up to 5,
  spend up to 3. Shield points are stripped by weakness hits, and 0 means Break. Weaknesses are hidden until found
  [S: Nintendo Life, RPGFan].
- **Honkai: Star Rail.** A team-shared Skill Point pool, cap 5: basic attacks make SP and skills spend it. A toughness
  bar is broken only by the weakness element. The closest phone match to "one shared bar plus weakness break"
  [S: Icy Veins, Siliconera].
- **Fire Emblem Heroes.** Typed slots (weapon, assist, special, A/B/C passives), and heroes arrive with a default set
  [S: FE Wiki, Game8].
- **Darkest Dungeon.** Seven skills per hero; "equip 4 of 7" is [M]. A recruit arrives with its first skill
  equipped [S: wiki].
- **Into the Breach.** Fixed kits, perfect information and short battles. The developers said to "sacrifice cool
  ideas for the sake of clarity every time" [S: Game Developer].
- **Slay the Spire.** 3 energy per turn and visible enemy intents; cards cost energy, never the turn [S: Wikipedia].
- **Marvel Snap.** Energy equals the turn number; matches last a few minutes [S: Wikipedia].
- **Classic FF ATB.** Gauges fill in real time; one critic turned ATB off because managing it was hard [S: Wikipedia].
  **FFX CTB** gives an untimed menu with a visible turn order [S: Giant Bomb].
- **Puzzle & Dragons.** Active skills on turn cooldowns; Fire, Wood and Water form a rock-paper-scissors cycle. Team
  building overwhelms newcomers [S: Wikipedia, guides].
- **Empires & Puzzles.** Matching tiles charges each hero's special [S: official site].
- **SMT / Persona Press Turn.** Weakness hits give half-turns and misses cost turns. Critics call it "weird, complex,
  interesting", with the complexity front-loaded [S: Game Developer].
- **Final Fantasy Legend II / SaGa 2.** Eight slots each. Mutants use the first four for abilities that change
  randomly after battles; weapons show remaining uses (40-50) [S: Fantasy Anime FFL2 guide]. Monsters are fixed by
  form. "Robots recharge at inns" and "monsters use no items" are [M].
- **FF Brave Exvius and Langrisser Mobile** are thinly sourced (many pages blocked); treat them as low confidence.

## Patterns

1. No successful phone game makes a hero's special cost the whole party's move. Specials proc, charge, cool down or
   draw from a shared bank.
2. Loadout friction is solved by typed or small slot sets, automatic defaults and saved or recommended presets.
   No phone precedent shows 16 equipped actives at once, so treat the grid size as a bet to measure.
3. Weakness systems that read well show the weakness and then pay for hitting it. Penalties for missing it are the
   complexity critics cite.

## Recommendations (as approved and then amended by the owner)

- **Momentum** (the owner's amendment): one shared, segmented party bar. Every menu action costs segments: Gear moves,
  Class innates, Skills, Magic and Items. Spending never ends the turn, and the move stays free.
  - It fills from pincers, kills, weak hits and Guard. Hero cooldowns are deleted.
  - The only other limits are physical: item stacks and weapon durability.
  - "Aura" is a lore word only.
  - (The study's first draft had a separate token pool beside Aura. The owner merged the two.)
- **Owned versus equipped.** Owned abilities are uncapped; only the equipped grid reaches battle.
  - The grid has 4, 6, 9, 12 and 16 cells, growing at party-wide milestones.
  - An innate class row of 1-3 actives (Meditate, Raise Shield) never takes a cell, and gear moves are pinned.
  - Do not copy SaGa's random ability changes: they fight "prepare a counter, learn by losing".
- **Setup must not be exhausting.**
  - About 15 archetype starter profiles. Recommended/Auto mode fills the grid until the player touches a cell.
  - "Prepare party" on the stage card applies Recommended, the satchel and the loss-intel counter, 2 taps to Go.
  - Profiles: Recommended, Last used and 2 saves.
- **Party satchel.** One stack per kind with a data CarryCap of about 3; 4 kinds growing to 6; auto-restock.
- **Rock-paper-scissors made visible.**
  - Each element shows "?" until the first hit reveals it, and the preview shows "Weak x1.5".
  - A weak hit lands with bigger hit-stop and sound and refunds Momentum. There is no miss penalty.
  - Combos pay XP and gold at results.

## Measure, then feel

- Re-baseline the Mode A soak on HEAD; the 2026-11-26 numbers are stale and small.
- Run a paired A/B of T0 (today) against Momentum at 30 or more runs per cell, with Wilson confidence intervals.
- Pass bands:
  - smart-bot win rate within -5 to +10;
  - casual-bot win rate not lower, and no more cap timeouts;
  - battles inside 2-5 minutes;
  - decisions per turn at most 1.5x T0;
  - ability-use share up;
  - pincers still at least ~40% of actions;
  - early stages: brute force wins at least 80%;
  - gate stages: brute force at most 40% and prepared play at least 75%;
  - retry after a loss with intel improves by 20 points or more.
- HeroBot is not a human: it is for regressions and relative comparison. Player Telemetry decides balance.
- **Golden rule: feel is judged by playing.** A feel lab of dev rooms (Hit, Turn, Grid, Reveal) with live dials and
  side-by-side deterministic replay captures. Every player-facing task lists its dials and needs owner sign-off.
  - Presentation dials don't touch Core.
  - Rule-bearing dials (fill, cost, segments) are re-soaked after tuning.

## Sources

- https://en.wikipedia.org/wiki/Terra_Battle
- https://tvtropes.org/pmwiki/pmwiki.php/VideoGame/TerraBattle
- https://www.nintendolife.com/guides/octopath-traveler-beginners-faq-best-characters-breaks-and-boosts-and-path-actions-explained
- https://www.rpgfan.com/review/octopath-traveler-champions-of-the-continent/
- https://www.icy-veins.com/honkai-star-rail/combat-basics
- https://www.fireemblemwiki.org/wiki/List_of_skills_in_Fire_Emblem_Heroes
- https://darkestdungeon.wiki.gg/wiki/Man-at-Arms
- https://en.wikipedia.org/wiki/Into_the_Breach
- https://gamedeveloper.com/design/-i-into-the-breach-i-dev-on-ui-design-sacrifice-cool-ideas-for-the-sake-of-clarity-every-time-
- https://en.wikipedia.org/wiki/Slay_the_Spire
- https://en.wikipedia.org/wiki/Marvel_Snap
- https://en.wikipedia.org/wiki/Active_Time_Battle
- https://en.wikipedia.org/wiki/Puzzle_%26_Dragons
- https://www.empiresandpuzzles.com/about
- https://gamedeveloper.com/design/the-evolution-of-a-mechanic
- https://en.wikipedia.org/wiki/Final_Fantasy_Brave_Exvius
- https://fantasyanime.com/saga/ffl2char.htm
- https://en.wikipedia.org/wiki/SaGa_2:_Hihou_Densetsu
