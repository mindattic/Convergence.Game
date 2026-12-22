# Build list

> Every gap between these chapters and the game as it stands.
>
> Part of the [game design document](../GDD.md).

Written 2026-12-22 from the gaps found while writing chapters 1 to 14, and from an audit of the 376 tickets open that day. The ticket
holds the detail and the live state: `tickets ticket show <ID>`. A row leaves this chapter when its ticket closes.

## Agent can close

| Ticket | What it finishes |
|---|---|
| GG-T3721 | No stamina gate; Well Rested works; Aura Casks not sold; no free full heal |
| GG-T3722 | Every reward that fed the old team bar pays Life |
| GG-T3723 | Silence, Focus, foe charge timing, the Hierarch's rise, boss tags, rest turns, grounded fliers, wards, counters for the last four foes |
| GG-T3724 | The Prologue's party and items, character select, the level 11 active, Prologue defeats |
| GG-T3725 | The Reddenwood's Guardian, unplaced foes, quest order, road battles for every region, road gold |
| GG-T3726 | Store-clean release builds, release lint, Pioneer Pack on Windows |
| GG-T3727 | Labels, icons and the "How to play" link |
| GG-T3728 | Older docs agree with these chapters |
| GG-T3729 | Player text agrees with canon and rules; the missing story scenes as drafts |
| GG-T3730 | A true card for every foe |
| GG-T3734 | The in-game keyboard, the loading veil, camera cutouts |
| GG-T3735 | Armored and agile foes named before a stage, where to find heroes, weakness in the preview |
| GG-T3736 | Corroding slimes and flame-cloaked foes |
| GG-T3737 | The support aura stream, steel walls and their hits |
| GG-T3738 | Telemetry, generated credits, music briefs |
| GG-T3688 | The camera reel of the cast cinematic, refilmed with the new effects |

**Needs a test, soak or balance run**, which only the owner starts (`/test`, or a request for a balance run): the older failing
fixtures (GG-T3447 to T3450, T3474, T3480), the suite's move to Life rules (GG-T3647), stage length and the lone-hero stall
(GG-T3675, GG-T3685), the endless soak (GG-T2384), and every "works as one" ticket. Nothing written since 2026-12-21 has been
through the test suite; the release gate requires it.

## Owner closes

| What | Where |
|---|---|
| **Sign off every asset** in Convergence.Studio: art, icons, sounds, music, words, 365 cast effects | [signoff/README.md](../signoff/README.md) |
| Read and publish the drafted story and rules text in Prose | GG-T3729, GG-T3730 |
| Play it once on a phone, with sound: the slice, performance, the listening pass | GG-T2110, GG-T2105, GG-T1141 |
| Music from Suno for the moments without a track | GG-T462, [MUSIC.md](../MUSIC.md) |
| Portraits still on the mannequin or borrowed from another character | GG-T492, GG-T1215, GG-T2235, [ART_BATCH.md](../ART_BATCH.md) |
| Whether to buy a sound library at all; the free pass covers every event | GG-T463 |
| Store accounts, app records, signing keys, agreements, the closed test | GG-T1524 to T1539 |
| Legal details, the host for the legal pages, crash reporting service | GG-T1541, GG-T1545 |
| Launch countries and languages | GG-T1552 |
| Canon: the six advisors' names; when the Blacksmith joins | [chapter 9](09-story.md) |

The order of the release steps is in [chapter 14](14-release.md).

## Open questions with a working answer

The game ships with the answer in the second column unless the owner says otherwise.

| Question | Today |
|---|---|
| Should combos pay bonus experience and gold? (GG-T3406; the owner asked for it on 2026-12-16) | No: combos are shown and recorded |
| Should a foe shoved between two heroes be pincered? (GG-T3388) | No: only swaps, vaults and teleports check |
| Should foes use their class skills? (GG-T3671) | No: foes charge, lob, burrow and command |
| Named loadout profiles? (GG-T3396) | Not built |
| Should a hero raise a shield wall on a chosen side? (GG-T3284) | Not built: the Knight's four actives are set |
| May the player rename a hero or class? (GG-T2863) | Not built |

## Not in this game

- In-app purchases, diamonds, a season pass and advertising. The code stays, switched off.
- The Skill Hex, the overworld map, the team mana bar and the shared satchel.
- Taming, generated battles outside the Crucible, multiplayer.
- What the Convergence does, and what the Somnolith holds: this story ends as it happens.
- After release: the side stories (GG-T1759 to T1762), the novella (GG-T2731), and everything in
  [SEQUEL_FEATURES.md](../SEQUEL_FEATURES.md).
