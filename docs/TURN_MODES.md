# Turn modes: how they are compared

> **Stub (GG-T765, 2026-11-23).** The rules live in [BIBLE §2.13](BIBLE.md#213-turn-modes-gg-t762). This file says
> how the four turn modes are measured against each other. The verdict (which mode is most fun, for what and why) is
> written here by GG-T822 once every mode is built and soaked. Raw tables go in
> [`research/TurnModes.md`](research/TurnModes.md) (GG-T778 baseline, GG-T821 full run).

Owner, 2026-11-23: "… tested headlessly and figure out which works better for what and why and report back to me which
is the most fun, I can see all of them being viable game modes."

## The modes

| Mode | `TurnMode` | Rule in one line | Status |
|---|---|---|---|
| Party window | `PartyWindow` | Every able hero acts once per window (until the next enemy reaches the left edge). Default and baseline. | Built (GG-T308) |
| Any hero every turn | `AnyHeroEveryTurn` | One hero acts per party turn, any hero, repeats allowed. | ⬜ GG-T779 |
| Any hero who hasn't moved this round | `UnmovedThisRound` | One hero acts per party turn, each hero once per round. | ⬜ GG-T792 |
| Heroes on the timeline | `HeroTimeline` | Each hero has its own icon on the bar and acts when it reaches the left edge. | ⬜ GG-T805 |

## Method

- **Headless only.** The comparison runs on bot soaks, not game players. `tools/turn_modes.py` (GG-T778) runs the soak
  (`HeldTurnSoakReport` via `dotnet test --filter`) once per mode, with `CONVERGENCE_TURN_MODE` set to that mode, and
  once per action economy (`--economies Today,SharedBar`, `CONVERGENCE_ACTION_ECONOMY`, GG-T3339). It gathers the
  per-arm JSONs (`turn-mode-<mode>-<economy>-<bot>.json`) into `artifacts/turn-modes/<date>/` as
  `turn-mode-<mode>-<economy>-<bot>-d<n>.json` and prints one markdown table with an economy column.
- **Equal terms.** Every mode gets the same inputs:
  - the same fixed stage list: every region, early, mid and late campaign, and at least one boss;
  - the same seed set, plus three extra seed sets to measure variance;
  - both bots (smart and casual);
  - difficulty 5 and difficulty 10;
  - the same content and the same general `BattleConfig`.
  The only numbers allowed to differ are a mode's own per-mode `BattleConfig` constants, and each one is listed next to
  the results.
- **Baseline first.** PartyWindow is measured before any other mode lands and must replay identically through the
  `TurnRules` seam. A later mode is judged against that baseline, not against an earlier run of itself.
- **Bots must be fair to each mode.** A mode is only judged once `HeroBot` plays it competently (its "bots and enemy
  AI" story). A result that comes from the bot's weakness, not from the mode, is called out as that, not as the
  mode's verdict.

## Metrics (per stage, per bot, per difficulty)

| Metric | What it tells us |
|---|---|
| Win rate | Is the mode beatable, and is it trivial? Compare against the target band from the balance loop (GG-T276). |
| Battle length (hero actions, enemy turns, seconds) | Pacing against the 2–5 minute battle target (BIBLE §0.3). |
| Decisions per player turn (heroes able to act × their legal actions) | How much choice each turn offers: richness versus paralysis. |
| Hero actions per enemy turn | How much the player gets to do between enemy hits. |
| Downtime (longest run of enemy turns with no hero action; enemy-only seconds) | How long the player sits watching. |
| Pincers and chains | Whether the core verb (pincers) still happens, and how often it is a combo. |
| Guards (forced and chosen) | Whether the player is locked out, or chooses to wait. |
| Ability, spell and item uses | Whether the AbilityBar stays relevant. |
| Mana by source | Whether the party mana pool economy (BIBLE §3.1) holds in the mode. |
| Bot refusals | Rule friction: commands the engine refused. |

### Mode A re-baseline metrics (GG-T3337)

Kept by `SoakMetrics` (Tests/Core.Tests/SoakMetrics.cs) beside the metrics above, in every row (`all` and each stage) of
`turn-mode-<mode>-<economy>-<bot>.json`, for the A/B against today's rules (epic GG-T3335).

| Metric | JSON keys | What it tells us |
|---|---|---|
| Party turns per battle | `partyTurns`, `partyTurnsPerBattle` | Battle length in the unit the rules count (`BattleResults.PartyTurns`). |
| Ability uses per kind and per party turn | `usesByKind` (`Skill`, `Spell`, `Item`, `Gear` for a gear move), `abilityUses`, `abilitiesPerPartyTurn`, `usesPerPartyTurn` | Whether the bar and gear moves get used, and how often per turn. |
| Abilities used in the same party turn as a move | `abilitiesWithMove` | 0 under today's rules (a move ends the party turn); the check that the Momentum arm works. |
| Foe damage by pincers vs abilities | `foeDamage` (`pincer`, `ability`, `other`), `foeDamagePincerPct`, `foeDamageAbilityPct`, `foeKills` | Whether pincers stay the core verb. Damage after a hero pincer forms is the pincer's, after a hero's ability begins or resolves the ability's, anything else (burns, hazards, foes' own blows) `other`. |
| Pips stripped and walls broken | `pipsStripped`, `wallsBroken` | How much of the armor game (GG-T3210, GG-T3275) is played. Foes' plates only. |
| Weak, resist and immune hits | `weakHits`, `resistHits`, `immuneHits` | Whether the party reads elements. Blows that landed on foes. |
| Combo ranks reached | `comboRanks` (rank → party turns that ended on it) | How deep combos go. |
| Mana by source | `manaBySource` (`pincer`, `kill`, `guard`, `weak`, `other`) | Where the party pool's points come from (grants included, siphons not). |

## The A/B: Today vs Momentum (GG-T3344)

Epic GG-T3335 decision 6. The owner runs it (agents never run soaks); the report task GG-T3345 reads it.

```
python tools/turn_modes.py --ab Today,SharedBar --label ab               # the paired runs, the report and the bands
python tools/turn_modes.py --ab Today,SharedBar --dry-run                # lists the paired dotnet commands, runs nothing
python tools/turn_modes.py --table artifacts/turn-modes/<date>-ab       # re-prints the table and the bands
```

- **Paired runs.** Both arms play the same fixed stages, seeds 1-30 (`--seeds` overrides), bots (smart, casual) and
  difficulties (5, 10). A cell is stage x bot x difficulty. `CONVERGENCE_SOAK_PAIRED=on` fixes each battle's seed by
  seed, stage and attempt, and tallies only a stage's first attempt (later attempts still play, so the campaign reaches
  the next stage). The arms pair on (stage, seed, attempt); every tallied battle is listed under `battles` in
  `turn-mode-<mode>-<economy>-<bot>.json` (win, capped, party turns, seconds, ability uses, pincer and total foe damage).
- **Prep-off arm.** The boss stages (cave-03, cathedral-03) are played again in both arms with
  `CONVERGENCE_SOAK_PREP=off`: the soak calls `CampRoutine.Run(..., counters: false)`, so the camp buys and slots no
  stage counters. The JSONs go to `<out>/prep-off/`. A seed that cannot clear cave-03 in four attempts never reaches
  cathedral-03, in either prep arm.
- **The report** (`<out>/ab-<date>.md`), per cell and pooled per mode x bot x difficulty: win % per arm with a Wilson 95%
  CI, and paired differences (arm minus base, mean and 95% t interval) of party turns per battle, seconds per battle,
  ability uses per party turn and pincer damage share.
- **Pass bands** are one data table, `AB_BANDS` at the top of `tools/turn_modes.py`. Each is judged per mode x bot x
  difficulty and passes only when every group does (NO DATA when a group has nothing to judge):

| Band | Passes when |
|---|---|
| (a) Ability use goes up | Momentum's ability uses per party turn (all stages) have a 95% CI low end above Today's mean. |
| (b) Pincers still win early stages | On each of greenvalley-01, lanternroad-02 and desert-02: Momentum's pincer damage share is at least 60%, and its win % is not below the low end of Today's Wilson CI. |
| (c) Gate stages reward preparing | On each boss stage: Momentum's win % prep-on minus prep-off is at least 15 points, and not smaller than Today's gap. |
| (d) Battles are not longer | The mean paired difference in party turns per battle (all stages) is at most +10% of Today's mean. |

A band that fails because HeroBot plays Momentum badly is the bot's weakness, not a verdict (decision 5).

**Before the owner runs it: abilities are switched off.** Since GG-T3490 (2026-12-18) `BattleConfig.AbilitiesEnabled`
is `false`, and the soaks read the same flag: no hero, item, foe or trigger ability is used. Momentum changes only when
abilities can be used, so with the flag off both arms play the same pincer-only battles. Band (a) would fail at 0 uses
in both arms, and (b), (c) and (d) would compare two identical arms. Run the baseline and the A/B only with
`AbilitiesEnabled = true` (on a local build or a soak override), and note the flag's value in the run notes.

### Verdict (GG-T3345)

⬜ **No verdict yet.** As of 2026-12-19 neither the Mode A re-baseline (`--label baseline`) nor the A/B (`--label ab`)
has been run: `artifacts/turn-modes/` holds only the 2026-11-26 four-mode run. GG-T3345 writes the verdict here once
both runs exist: which bands pass and why, what is the bot's weakness rather than the arm's, the effect on session length
(play-anywhere), the dial changes it recommends (segments, fill, costs), and one call (adopt Momentum, tune and re-run,
or drop). The owner gate GG-T3346 waits on it.

## Reading the numbers ("fun" is a judgement, not a metric)

No single number is "fun". The report reads the metrics together and says, for each mode:
- **what it is best at** (for example: a puzzle feel, tempo pressure, planning across a round, reading the timeline);
- **what it costs** (downtime, choice overload, a broken economy, a weak bot);
- **who it suits** (a short session, a careful planner, a Terra Battle or Grandia player).

It ends with one recommendation and the reasons for it.

## Results

⬜ Not yet run. GG-T778 commits the PartyWindow baseline, GG-T821 the four-mode table, and GG-T822 the verdict.
