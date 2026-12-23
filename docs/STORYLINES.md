# Storylines

Status: **Format built** (GG-T2929, commit 0b316ce3); this doc is GG-T2930. The full game as a storyline is GG-T2925, the
runner that plays any storyline is GG-T2926, the Pioneer Pack carry-over is GG-T2921. Parent: GG-T2923.

**One format for everything the player plays as a story.** Owner 2026-12-10: the free demo (`cdos-demo`), the full game
(`cdos`, GG-T2925) and every future sequel or side story are the same kind of file, read by the same loader, checked by
the same validator and (once GG-T2926 lands) played by the same runner. A new story is data plus Prose words, not code.
*Why:* the demo and the full game were growing two parallel systems (demo presets, demo gate, campaign chapters); one
format means a sequel costs a JSON file and its writing, and nothing the demo learns has to be rebuilt for the main game.
*Names:* `cdos-demo` is the free demo, Convergence: Prologue, and `cdos` the paid full game, Convergence: Fall of Somnolith
(owner 2026-12-15, GG-T3084); the ids are kept from an earlier title and are not shown to the player.

Code: `Assets/Convergence/Core/Content/Storylines.cs` (types, loader, validator). Data:
`Assets/Convergence/Resources/Content/storylines/`. A storyline plays **regions** that already exist as `campaign.json`
themes (their stages, dialogues and crawls in `Entries`); it says which regions, in what order, from where to where, with
what party, what is open, and what happens at the end.

## 1. Files

- `storylines/index.json`: a JSON array of storyline ids, in order (`ContentDb.StorylineOrder`). Unity's `Resources`
  cannot list a folder, so the index names the files, as `battles/index.json` does. A file not in the index is never
  loaded.
- `storylines/<id>.json`: one `StorylineDef`. Its `Id` must equal the file name.
- Each new file needs its Unity `.meta` beside it (let the editor generate it and commit it).

Loaded by `Storylines.Load` from `ContentLoader.Load`; checked by `Storylines.Validate` from `ContentLoader.Validate`
(so the real-content test in Core.Tests fails on a bad storyline). Read through `ContentDb.Storylines` (by id, case
ignored), `ContentDb.StorylineOrder` and `ContentDb.TryStoryline(id)`. No storylines at all is legal: every check is
skipped.

## 2. Fields

JSON field names are the C# names (Newtonsoft, `MissingMemberHandling.Error`: an unknown field is a load error; enums
are strings).

### StorylineDef (the file)

| Field | Type | Meaning |
|---|---|---|
| `Id` | string | The storyline id; equals the file name. `cdos-demo`, `cdos`, a sequel's own id. |
| `Open` | crawl key, optional | The crawl played before chapter 1 (the demo's cold open). |
| `Chapters` | list of ChapterDef | The chapters in play order. At least one. |
| `End` | StoryEndDef | What happens after the last chapter (section 4). |
| `CarryOver` | list of flag ids | Flags this storyline hands on to what follows it (section 5). |
| `Pioneer` | crawl key, optional | The Pioneer Pack thank-you words shown when the pack is claimed in this storyline; one of its own `crawl:story/<id>/` keys (section 5). `cdos` names `crawl:story/cdos/pioneer`. |

### ChapterDef

One chapter is one run through one region, from its `Start` stage to the win at its `Exit` stage.

| Field | Type | Meaning |
|---|---|---|
| `Id` | string | Unique within the storyline (`ch1-moors`). The save and the chapter select name chapters by it. |
| `Region` | theme id | A `campaign.json` theme (`greenvalley`, `bloom`, ...). |
| `Start` | stage id, optional | A Stage entry of that theme's `Entries`. Null = the region's first stage entry. |
| `Exit` | stage id, optional | The stage whose win ends the chapter. Null = the region's last stage entry. Never before `Start`. |
| `Card` | crawl key, optional | The card (crawl) played before the chapter. |
| `Preset` | StoryPresetDef, optional | A fresh save to start the chapter from. Null = carry the running save on. |
| `Opens` | list of StorySystem | The systems the chapter opens. Empty = everything. Non-empty must include `Battle`. |

`StorySystem` values: `Road`, `Battle`, `Settlement`, `Inn`, `Shop`, `Forge`, `Summon`, `Camp`. Anything a
chapter does not list stays shut for it (Camp, the world list, other regions). Today the demo enforces it:
`Demo.Allows` (App/Boot/Demo.cs) feeds `ScreenRouter` (refuses the screen) and `Meta/DemoGate` (shuts the Camp rows);
GG-T2926 moves that onto the running chapter of any storyline.

### StoryPresetDef

| Field | Type | Meaning |
|---|---|---|
| `Level` | int >= 1 | The party level. From the start stage's `LevelOverride` (its REGIONS.md band level) to 2 above it, when it has one (GG-T3783: at the stage's own level, preset parties won 0 to 59% of first tries in chapters 1 to 4). |
| `Party` | 1-6 StoryHeroDef | The heroes, in order. |
| `Gold` | int >= 0 | Gold in the purse. |
| `Bag` | item id -> count | Items in the bag; each id must exist, count >= 1. |
| `Recipes` | recipe ids | Recipes already open. |
| `SkillPoints` | int >= 0 | Skill points each hero starts with. |
| `CampKits`, `Food` | int >= 0 | Camp supplies. |
| `HpPercent` | 1-100, default 100 | The party's HP as a percent of max. |
| `FullMana` | bool | The orb bank starts full. |
| `FullBar` | bool | Every ability slot is filled, so a late kit shows. |

`StoryHeroDef`: `Class` (class id), `Weapon` (item id; null = an empty slot, e.g. a forge target), `ArmorSet` (worn in
every slot the set covers), `ArmorEnchant` (on each armor piece, optional), `TrueWounds` (>= 0).

### StoryEndDef

| Field | Type | Meaning |
|---|---|---|
| `Action` | `BuyPage` / `Credits` / `Next` | Section 4. |
| `Card` | crawl key, optional | The last card, played before the action. |
| `Next` | storyline id | Only with `Action: Next`; must be a loaded storyline. Set with any other action is an error. |

## 3. A demo chapter: one stage, a preset, and what it opens

The demo (DEMO.md) is a vertical slice: six lands, one stage each, each from its own save. In the format that is a
chapter with **`Start` = `Exit` = its one stage**, a **`Preset`** (nothing carries between segments, DEMO.md 3.1) and an
**`Opens`** list naming only the systems that segment teaches:

```json
{
  "Id": "ch2-reddenwood",
  "Region": "bloom",
  "Start": "bloom-05",
  "Exit": "bloom-05",
  "Card": "crawl:story/cdos-demo/ch2-reddenwood",
  "Preset": {
    "Level": 7,
    "Party": [ { "Class": "knight", "Weapon": "eq_sword_iron", "ArmorSet": "gutterscrap" }, ... ],
    "Gold": 600,
    "Bag": { "mat_iron_ore": 6 },
    "Recipes": [ "recipe_sword_iron" ]
  },
  "Opens": [ "Road", "Battle", "Settlement", "Inn", "Shop", "Forge" ]
}
```

`storylines/cdos-demo.json` holds all six, `Open` = `crawl:story/cdos-demo/cold-open`, `End` = `BuyPage` with
`crawl:story/cdos-demo/last-card`. The preset levels are the start stages' `LevelOverride` values, which the validator
enforces, so they can differ from DEMO.md 3.1's design table until the stages' overrides are re-banded; the JSON is what
plays. `Demo.Storyline` / `Demo.Segments` (App/Boot/Demo.cs) and the chapter select (`DemoChapters.Source`,
App/Screens/FrontDoor/DemoBuyScreen.cs) read this file.

## 4. End actions

- **`BuyPage`**: the demo's ending. After the last card the player lands on the buy page (`DemoBuyScreen`, DEMO.md 5).
- **`Credits`**: a finished game. The last card, then the credits (`CreditsScreen`). The full game `cdos` ends this way.
- **`Next`**: chaining. After the last card the runner starts storyline `End.Next` at its `Open` and chapter 1, in the
  same save, applying this storyline's `CarryOver` first. Use it for a story told in parts (a side story that leads into
  a sequel, a sequel split in acts). The validator rejects a `Next` that is not a loaded storyline. A loop (A -> B -> A)
  is not checked; do not write one.

## 5. CarryOver

`CarryOver` lists flag ids (plain non-empty strings, PascalCase by convention) that this storyline hands to whatever is
played after it: the `End.Next` storyline, or a different storyline the player starts later on the same profile (the
full game after the demo). The validator only checks that no flag is empty; the meaning of each flag is code that reads
it. The runner (GG-T2926) acts on the flags when the storyline's end is reached; the reader of each flag belongs to the
ticket that adds it.

### `PioneerPack` (GG-T2921, built in GG-T2936/GG-T2937)

`cdos-demo` lists `PioneerPack`. What it does, all in `Meta/PioneerPack.cs`:

- **Where it lives: the device wallet, not a save.** Finishing the demo calls `PioneerPack.RecordDemoCompleted`, which
  sets `AccountWallet.DemoCompletedUtc` (the date of the first completion only; a replay changes nothing). *Why the
  wallet:* demo chapters run on throwaway preset saves, so there is no save to carry; the wallet is per login on the
  device and is already where paid and earned account-wide things (Shards, cosmetics, ownership) live.
- **When it is due:** `PioneerPack.Due(wallet, demoActive)`: the demo was finished on this login, the pack is not yet
  claimed, and the demo is not what is running. The full game shows the thank-you card (the `Pioneer` crawl,
  `crawl:story/cdos/pioneer`, from Prose) and grants the pack.
- **Once only:** `PioneerPack.Claim` grants it and sets `AccountWallet.PioneerClaimed`; a second claim grants nothing,
  on any save slot. A new save slot does not get a second pack.
- **Contents** (a static def, checked against items.json by `PioneerPack.Validate`, which content validation runs at
  boot): 5 healing potions, 2 hi-potions, early crafting materials (iron ore 6, leather 4, cloth 4, wood plank 4, wolf
  pelt 2), one Camp Kit (still under the Camp Kit cap), and the **Pioneer portrait frame** (`frame_pioneer`, cosmetic
  source `pioneer`). **No gear.** Every item must be a consumable or crafting material sold by the Merchant at tier 2
  or below (what clearing region 1 opens).
- *Why a boost, not a skip:* the pack is a thank-you, not a shortcut. Potions and a Camp Kit soften the first hard
  nights of attrition, the materials buy one early forge upgrade, and the frame is a visible badge; none of it is
  power the player would not have by the end of region 1, so the full game's early balance, its first upgrades and its
  difficulty curve stay intact for everyone, pioneer or not. Gear or gold would skip the very loop the early game
  teaches.
- *Why flags, not copied saves:* a demo or a part one runs on preset saves, so its gold and gear are not the next
  story's to inherit; a named flag carries exactly the promise ("you finished the demo") and lets the reader decide
  what it is worth.

## 6. Crawl keys and the `crawl:story/<id>/<name>` namespace

Every crawl a storyline names (`Open`, each chapter's `Card`, `End.Card`, `End.Page`, `Pioneer`) must start `crawl:` and be either:

- **an existing crawl** that the game already defines in `ProseText.Keys` (`crawl:opening/<n>`, `crawl:chapter/<id>`,
  `crawl:region/<theme>`, `crawl:ending`, `crawl:dialogue/<id>`), so the full game reuses its campaign crawls as they
  are; or
- **one of its own**: `crawl:story/<storylineId>/<name>`, where `<storylineId>` is this storyline's own `Id` and
  `<name>` is any non-empty slug (`cold-open`, `ch1-moors`, `last-card`). A storyline cannot name another storyline's
  `crawl:story/` key: a shared card belongs in the campaign crawls.

`Storylines.Key(id, name)` builds one. `ProseText.Keys` and `tools/prose_keys.py` (`game_keys`) register every
`crawl:story/` key a storyline names, so the Prose conduit pulls and applies them like any crawl (PROSE.md). They are
**optional until authored** (`ProseText.IsOptional`, `OPTIONAL_PREFIXES` in prose_keys.py): a storyline can land before
its words, and a card with no text yet is skipped (GG-T2926). The words are written in Prose and pulled into
`Resources/Content/Text`, never typed into the storyline JSON or code (memory: Prose engine for all words).

## 7. The full game as storyline `cdos` (GG-T2925)

`cdos` is today's `campaign.json` campaign expressed as a storyline: one chapter per region, eight in all, in the order
of REGIONS.md, each a whole region (`Start` and `Exit` null: first stage entry to last), no `Preset` (the new-game flow
builds the party and the save carries on), `Opens` empty (everything open), `End` = `Credits`. The region's own
`Entries` (its region crawl, dialogues, settlements and stages between) keep playing inside the chapter as they do now.

`campaign.json`'s chapter crawls (`Chapters`, GG-T386/GG-T1480) each play after a region's last stage and open the next
region. That is exactly a storyline chapter's `Card`, so each one moves onto the chapter it opens, and its old `Stage`
field (always the previous chapter's exit) is gone (GG-T2932): `Storylines.ChapterCrawls` pairs each chapter's
`crawl:chapter/<id>` card with the previous chapter's exit stage (`ChapterCrawlStage` looks one up, `EndsChapter` asks
whether a stage plays one), and `Story.ChapterDue`/`MarkChapterSeen`, the summon-ticket chapter bonus and the validator
read that:

| # | Chapter `Id` | `Region` | `Card` | Was |
|---|---|---|---|---|
| 1 | `greenvalley` | greenvalley | none (`Open` and the Prologue come first) | Opening |
| 2 | `bloom` | bloom | `crawl:chapter/ch05` | ch05 after greenvalley-10 |
| 3 | `lanternroad` | lanternroad | `crawl:chapter/ch01` | ch01 after bloom-10 |
| 4 | `swamp` | swamp | `crawl:chapter/ch02` | ch02 after lanternroad-10 |
| 5 | `desert` | desert | `crawl:chapter/ch07` | ch07 after swamp's last stage |
| 6 | `morrowsshadow` | morrowsshadow | `crawl:chapter/ch08` | ch08 after desert's last stage |
| 7 | `cave` | cave | `crawl:chapter/ch03` | ch03 after morrowsshadow's last stage |
| 8 | `cityruins` | cityruins | `crawl:chapter/ch04` | ch04 after cave's last stage |

`End.Card` = `crawl:ending`. Chapter ids are the region ids: one chapter per region makes them unique and stable, and
the save already names regions by them. The crawl keys keep their ids, so no Prose text moves.

Decisions for GG-T2925 (owner delegates; each with its reason):

- **The Opening is paged** (`crawl:opening/1` .. `/N`) but `Open` holds one key. Set `Open` = `crawl:opening/1`, and the
  runner plays a key ending `/1` as a paged crawl (then `/2`, `/3` ... while they exist). *Why:* no new field, no Prose
  key renamed, and a sequel can page its own `crawl:story/<id>/open/1` the same way.
- **The Prologue and Tutorial battles stay in `campaign.json`** as world data that a new game plays between `Open` and
  chapter 1; they are not in a region, so they are not a chapter. *Why:* the format's chapter is a region run, and the
  free Prologue demo (memory: Premium + Prologue) already owns those stages.
- **`campaign.json` keeps world data only**: themes and their `Entries`, music, Tutorial, Prologue, and the crawl
  records the storyline's keys resolve to (`ContentDb.CrawlRecord`): `Opening` (title, backdrop, pages), `Ending` and
  each `Chapters` entry hold only `Id`/`Title`/`Backdrop`, no stage. No back-compat (the game is unreleased).

As built (GG-T2932, GG-T2933, GG-T2934): the runner reads `cdos` for both bookends and every chapter crawl.
`Story.OpeningCard` is `Open`'s record, played by `StoryBeats` after the party pick; `Story.EndingStage` is the last
chapter's (`cityruins`) exit stage, `cathedral-03`, while `End` is `Credits`, and its first victory rolls
`Story.EndingCard` (`End.Card`, `crawl:ending`), the rolling credits (`CreditsScreen` takes its backdrop) and Title. The
final-boss music, `ScenarioBuilder`'s final boss and the balance report read `Story.EndingStage` too. Gone:
`campaign.json` `Ending.Stage` and `Chapters[].Stage`, `SliceEnding` with `Features.Slice` and the slice-closed
roadsign, the retired `Endings`, and their `crawl:ending/slice` and `crawl:ending/<id>` keys. `CampaignValidator`: no
crawl names a `Stage` any more; only storyline chapters name stages (`Start`/`Exit`), and `ValidateFullGame` checks each
card is a campaign chapter crawl (none on the first chapter).

## 8. Making a sequel or a side story

1. **Pick the regions.** Reuse `campaign.json` themes, or add new themes and stages there first (REGIONS.md for bands,
   battles are hand-crafted). A chapter can play a whole region or a slice (`Start` / `Exit`).
2. **Write `storylines/<id>.json`** with `Id` = the file name: `Open`, the chapters in order, `End`, `CarryOver`. Give a
   chapter a `Preset` when it must start from a set point (a demo, a side story with its own party); leave it null to
   carry the save. Leave `Opens` empty unless the chapter must hide systems.
3. **Add `"<id>"` to `storylines/index.json`**, and commit the new file's `.meta`.
4. **Name its words** as `crawl:story/<id>/<name>` (`open`, one per chapter card, `last-card`) or reuse campaign crawls.
   Write them in Prose; the conduit pulls them into `Content/Text`. Until then the cards are skipped, nothing fails.
5. **Chain it** if it follows or leads into another story: set the earlier storyline's `End` to
   `{ "Action": "Next", "Next": "<id>" }` and list in its `CarryOver` the flags the later one reads (add the reader in
   code, under its own ticket).
6. **Check it**: build Core.Tests; the real-content test runs `Storylines.Validate`, which names any unknown region,
   stage out of its region or out of order, preset level off its band, unknown class/item/set/enchant/recipe, bad
   number, foreign or non-crawl key, or dangling `Next`.
