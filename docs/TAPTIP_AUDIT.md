# Tap-tip audit (GG-T2766, for GG-T2708)

Every icon, stat, badge, gauge and resource a player sees should explain itself on a tap (or a long-press where the
tap already acts), never on hover. This file lists, per screen, where that is still missing.

## The one entry point

`Ui.TapTip(el, glossaryKey | GlossaryEntry | Func<GlossaryEntry>, acts: bool?)` (`App/UI/Kit/Ui.TapTip.cs`):

- opens the glossary card (`InspectCard.Term`) for the entry; a `Func` is read when the card opens, so live numbers stay current;
- a plain tap opens it sticky (`InspectCard.ShowTerm`) and the tap goes no further; when the element's tap already
  acts (`acts: true`, or unset and the element is a `Button`) it opens on a long-press instead (`InspectCard.Attach`)
  and that press doesn't also act;
- never on hover, no pointing-hand cursor;
- marks the element with the `tappable-tip` class (`Ui.TapTipClass`); an unknown glossary key leaves it inert and unmarked.

Migrated as proof: `HubScreen.TermTip` (Well Rested on the banner and the Inn line) and `TrueWoundUi.Tip`
(the true-wound pip and the post-battle wound row). The rest moves over in GG-T2767 (hub/region), GG-T2768 (battle)
and GG-T2769 (heroes/items/shop), using the gap list below.

Built tipped (GG-T3754, `Features.HeroRename`, on since GG-T3806): a renamed hero's name line and its **Custom class** badge
(`hero-full-name`, on Status and the Rename page) are one tap target reading "Romina, The Cold Blooded Killer - began as an
Arbalist"; the locked class title's line (`hero-title-gate`) explains what opens it. Live gate run by GG-T3804: 0 gaps
on the Rename page and a renamed hero's Status.

## The gate and the exceptions (GG-T2770)

`python tools/harness.py taptip [SCREEN ...]` is a gate: it prints `TAPTIP OK` and exits 0 only when no audited screen
(and the battle) shows a tracked element with neither `Ui.TapTip` (`tappable-tip`) nor `Ui.NoTip` (`no-tip`) on it or an
ancestor; otherwise `TAPTIP FAIL: N` and exit 1. It runs on a dev player (it needs the Unity player, so it is not part
of `tools/test.ps1`); run it before closing any ticket that adds or changes UI. The allowlist is the `Ui.NoTip(el,
reason)` marker in code (`App/UI/Kit/Ui.TapTip.cs`), one per deliberate exception, each listed here:

| Where | Why no tip |
|---|---|
| `BattleScreen.EnemyIntent.IntentChip` (intent damage, KO odds) | unpickable over the board so a board tap is never swallowed; the threatened hero's hold card names the hit |
| `BoardView.ShowStatus` (the unit's status pip) | same; the unit hold card lists each status with its turns left |
| `PaywallUi.Run` (the job gauge) | a paid job's transient progress bar under its own label |
| `InspectCard.Buff`, `InspectCard.Unit` (status pips) | inside the card that is itself the explanation: the name, kind and effect lines beside them (GG-T2789) |
| `InspectCard.TameSection`, `TrustSection` (Bond/Trust gauges) | same: the Bond/Trust label and the note under each gauge (GG-T2789) |
| `BattleScreen.Timeline` (the `tl-status` pip) | unpickable over the timeline: the turn icon's own tap card names the status (GG-T2791) |
| `BoardView` (the unit card's HP gauge) | unpickable over the board so a board tap is never swallowed; the unit hold card shows its HP (GG-T2792) |
| `WeaknessBadge` (a foe tile's weak elements or "?") | unpickable over the board so a board tap is never swallowed; the element row on the unit's hold card explains it (GG-T3745) |
| `LoadingVeil` (the loading spinner) | says only that the game is loading, over the word Loading (GG-T2872) |
| `OnScreenKeyboard.Key` (every key) | the key's own label says what it types or does, and a hold on Delete repeats (GG-T2864) |
| `ProfilePicker.Row` (Save 1 and Save 2) | a long-press opens the save's page; the "Profile:" line above them tips what a profile is and says so (GG-T3397) |
| `Ui.NavBar` (the tab's `!` badge) | only flags news on the tab's screen, whose own New badges tip; the tab's tap goes there (GG-T2792) |
| `RowIcon.Line` (the `icon-line` row) | its leading icon carries the tip (GG-T2792) |
| `RowIcon` icons with no `TermFor` term (lock, tick, equipment slot) | name nothing to explain; the label beside them says what they are (GG-T2792) |

Tipped by GG-T2789: `Ui.RoleBadge` explains itself everywhere (`Ui.RoleEntry`: the role's glossary term when Prose has
one, else `Ui.RoleBlurb`; long-press on Party cards and the Mercenary board rows, whose tap acts), the LevelUp XP bar
(`xp`), the PostBattle wanderer Trust gauge (`trust` plus "Ended at N / M.", replacing its hover `tooltip`), the ShopHub
offer cosmetics chip (new seeded term `cosmetic`).

**Done in GG-T2791:** the static source-scan test `Tests/Core.Tests/TapTipSourceScanTests.cs` flags any tracked
construction in App (a non-button `Ui.Chip`, `Ui.Badge`/`Gauge`/`ProgressBar`/`StatusPip`, a term-less `RowIcon.Badge`,
`order-pips`, `kind-icon__badge`, `true-wound-pip`) with no `TapTip`/`NoTip` in the same statement or the few lines
after it. Its allowlist names each site tipped another way, with the reason: `IntentChip` (NoTips both intent chips),
the Hud `StatusRow`, the vanished pip (inside its own tapped chip); an allowlist entry no site uses fails too. Wired at
the same time: the Timeline `tl-status` pip (NoTip), the Bestiary New badge (`bestiary-new`) and the Blacksmith
ReadyChip (`recipe-ready`, both new seeded terms), RegionScreen's stage and settlement badges (`cleared`/`new`/`locked`,
beat badges `beat-seen`/`beat-new`) and `TrueWoundUi.Gauge`'s unwounded HP bar (`hp` with a live line).

**Live gate, GG-T2792:** the first full `python tools/harness.py taptip` run (dev player built from main) found 52
untipped elements: the nav tab `!` badge on 12 screens, the world-map roadsign icon, every `icon-line` row (Party
facts, Status HP/Level/XP/Skill points and stat column, Equip compare: their icons were tipped, the rows were not), 11
term-less icons on Status (equipment slot prefixes, proficiency ticks) and the 5 unit HP gauges on the board. Fixed
with the `NoTip` exceptions listed in the table above, plus the Status enchanted-gear mark tipping `enchanted`. The
re-run printed `TAPTIP OK`: 0 gaps on all 17 screens and the battle.

## How to re-run it

- **Live (the real gap list):** `python tools/harness.py taptip [SCREEN ...]` walks each screen (default: hub, region,
  party, status, equip, items, shop, smith, alchemy, manasmith, enchant, caravan, bounties, quests, bestiary,
  results, then a battle) and prints every shown element carrying one of the audited classes (`kit-chip` but not
  `kit-chip--tap`, `kit-badge`, `role-badge`, `gauge` / `kit-progress`, `icon-line`, `icon-inline` outside a button or
  menu row, `order-pips`, `kind-icon__badge`, `true-wound-pip`) with no `tappable-tip` on it or an ancestor. The route is
  `taptipaudit` (dev builds only); the walker is `App/Dev/TapTipAudit.cs`.
- **Static (how this table was produced):** the player was not run for this ticket (memory budget). The table below
  comes from a grep of `Assets/Convergence/App/**.cs` (comments stripped; Dev, Tests and Automation skipped): per file,
  the count of target constructions (`Ui.Chip`, `Ui.Badge`, `RowIcon.Badge`, `"role-badge"`, `WorldMapMarkers.Badge`,
  `Ui.Gauge`, `Ui.ProgressBar`, `TrueWoundUi.Gauge`, `RowIcon.Line`, `RowIcon.Prefix`, `Ui.StatusPip`, `"order-pips"`,
  `"pip"`) against the count of tip wirings (`Ui.TapTip`, `InspectCard.Attach/ShowTerm/Tap`, `TermTip`,
  `TrueWoundUi.Tip/Pip`). Gap = constructions minus wirings, floored at 0, so it is an estimate: a wiring may cover a
  different element, and one construction in a loop is many on screen. Re-run the live audit before closing a migration ticket.

Static totals: 97 constructions, 23 wirings, about 78 gaps.

## Gaps by screen (static estimate)

*Historical (re-checked 2026-12-10):* the Gap columns below are the estimate taken **before** each wiring ticket; every
table's *Done* note records the fix. A static re-check found every badge on the Hub and region rows tipped through
`RowIcon.Badge(..., term)` (StageSelect 3, StageConfirm 1, Codex 3, Dialogue 1, TalkPartner 2; RegionScreen no longer
shows badges). The live gate is `tools/harness.py taptip` (exits 1 on any untipped audited element).

### Hub and region (GG-T2767)

| File | Targets | Tips | Gap | What |
|---|---|---|---|---|
| Screens/Hub/StageSelectScreen.cs | 5 | 0 | 5 | badge 3, icon-line 2 |
| Screens/Hub/HubScreen.cs | 5 | 4 | 1 | badge 5 |
| Screens/Hub/RegionScreen.cs | 4 | 3 | 1 | badge 3, icon-line 1 |
| Screens/Hub/StageConfirmScreen.cs | 1 | 0 | 1 | badge 1 |
| Screens/WorldMapScreen.cs | 1 | 0 | 1 | chip 1 (history: the screen was deleted, GG-T2659) |
| Screens/CodexScreen.cs | 3 | 0 | 3 | badge 3 |
| Screens/DialogueScreen.cs | 1 | 0 | 1 | badge 1 |
| Screens/TalkPartnerScreen.cs | 2 | 0 | 2 | badge 2 |
| Screens/SeasonPassScreen.cs | 1 | 0 | 1 | gauge 1 |
| Screens/Camp/BestiaryScreen.cs | 1 | 1 | 0 | badge 1 |

*Done (GG-T2767):* every row above is wired. `RowIcon.Badge(icon, kind, term, acts?)` tips a Cleared/New/Locked badge
(long-press under a row, tile or tab that acts): StageSelect region badges (`region-cleared`/`region-new`) and stage
badges (`cleared`/`new`/`locked`), the bounty prefix (`RowIcon.TermFor("map-bounty")` = `bounty`); Hub tiles, group
buttons and the Season Pass row (`locked`/`camp-new`); Region stage icon now says `locked` when locked, beat badges
(`beat-new`/`beat-seen`); StageConfirm (`cleared`/`new`); Codex rows, links and tabs (`codex-new`); Dialogue and
TalkPartner (`talk-new`/`locked`); WorldMap card kind chip (`place-battleground` ... `place-ruin`; Pass has no term);
SeasonPass XP bar (`pass-xp`). Shared helpers: `Ui` nav tab Locked badge (`locked`), PaywallUi Stamina gauge
(`rested`); the paywall job gauge is a transient progress bar (no tip needed).

### Battle (GG-T2768)

**Done in GG-T2768:** `Ui.TapTip` gains a card overload (`Func<VisualElement, bool>`, for cards richer than a term) and
`Ui.WithLive` (a term with a live line). The battle panel's status pips now go through it (the buff card, its turns left
read when it opens), and the Stunned row tips `stun`. Left for the split-off: the HP gauge in the info modal, the order
pips (needs an order-charges term), the party mana bar (live `mana_bar`), the resting and vanished tray chips, enemy
intent chips (kept unpickable over the board: the hero's hold card explains them) and BoardView's status pip (the
unit hold card lists statuses).

**Done in GG-T2787:** the info modal's HP gauge tips `hp` with the unit's HP now, the Commander order pips tip the new
seed term `order-charges` with the charges left this wave, and the party mana bar tips `mana_bar` with the pool it
holds now. The resting and vanished tray chips already open their own cards on a tap (RestingCard, VanishedCard; the
panel in Examine mode), so they are marked `Ui.TapTipClass` rather than wrapped (the vanished pip sits inside its chip).
Decision (owner delegates): enemy intent chips and BoardView's status pip stay unpickable over the board, so a board
tap (select, move, target) is never swallowed; the unit's hold card covers them: `InspectCard.Unit` lists each status
with its turns left, and a threatened hero's sheet names the incoming hit in words (`IntentSheetLine`: "Next hit: N
damage from Foe", with KO odds), so no `intent` term was needed. Battle has no open gaps left.

| File | Targets | Tips | Gap | What |
|---|---|---|---|---|
| Battle/BattleScreen.EnemyIntent.cs | 2 | 2 | 0 | chip 2 (intent, KO odds): hero hold card |
| Battle/BattleScreen.Vanish.cs | 2 | 2 | 0 | chip 1, pip 1 (own card) |
| Battle/BattleScreen.InfoModal.cs | 1 | 1 | 0 | gauge 1 |
| Battle/BattleScreen.Orders.cs | 1 | 1 | 0 | order pips |
| Battle/BattleScreen.Resting.cs | 1 | 1 | 0 | chip 1 (own card) |
| Battle/BoardView.cs | 1 | 1 | 0 | status pip: unit hold card |
| Battle/BattleScreen.Hud.cs | 2 | 2 | 0 | pip 1, mana bar 1 |
| Battle/BattleScreen.Timeline.cs | 1 | 1 | 0 | pip 1 |
| Screens/PostBattleScreen.cs | 3 | 3 | 0 | badge 1, gauge 1, icon-line 1 |
| Screens/LevelUpScreen.cs | 1 | 0 | 1 | gauge 1 |

### Heroes, items and shops (GG-T2769)

**Done in GG-T2769 (shared, so every screen below gains it):** `RowIcon.Line` and `RowIcon.Prefix` tap-tip their set
icon through `RowIcon.TermFor` (a long-press when a button, menu row or tappable card is around it): the stat icons
(STR...LCK via the existing terms, HP), Level, XP, Skill points, Masterwork, Gold, Mana Shards, Summon Tickets and
Enchanted. That covers StatusTab's stat column and HP/Level/XP/Skill-point lines, PartyTab's level and HP lines,
EquipItemPage's stat compare and enchant line, SkillHexTab and TalentScreens' skill-point lines, and every Masterwork
star (Blacksmith, Items, Status). The currency chips on ShopHub (Shards, Tickets), the Aetherist wallet (Mana Dust,
Shards) and the lucky-craft Shard count are tipped too. New seed terms: `hp`, `level`, `xp`, `skill-points`,
`masterwork`, `enchanted`. Left for the split-off: element chips (`Ui.ElementChips`, needs element terms), rarity
(ItemsScreen caption, needs a rarity term), durability gauge (ShopScreen bargain), Trust gauge/pips (BondsUi, needs a
bonds Trust term: `trust` is the Wanderer's), gold/material have-lines in the crafting stations, HeroScreen's level and
New badges, VendorPage's New badge, and the Summon screen. Lock and tick icons (`chrome-locked`, `chrome-cleared`) and
the ability-tree tool chips (Pin, destinations) need no tip.

**Done in GG-T2786:** `Ui.ElementChips` tips each chip with its element (`element-physical` ... `element-arcane`;
Poison's is `element-poison`, termed "Poison damage" so it never takes the Poisoned status's `Poison` alias), the
ItemsScreen detail caption tips `rarity`, the ShopScreen bargain's durability caption and gauge tip `durability`,
BondsUi's Trust tier line, pips and meter tip `hero-trust` with the hero's tier and Trust now, and the crafting
stations' have-lines tip (`RowIcon.HaveLine` overloads): gold lines tip `gold`, material lines open the item's card
(Blacksmith build/craft/potency/undiscovered, Enchantress). New seed terms: the eight `element-*`, `rarity`,
`durability`, `hero-trust`. Still open (split off): HeroScreen's level and New badges, VendorPage's New badge (both
"New"s need their own terms: glossary `new` is a stage's), and the Summon screen's header balances.

**Done in GG-T2788:** HeroScreen's hero cards tip the level badge (`level`) and the New badge (`new-ability`, shown
while `NextAbility.Ready`), both on a long-press since the card's tap picks the hero; VendorPage's New badge on Talk
tips `vendor-new` (a long-press: the row acts). The header's currency strip (`Ui.Currencies`, so the Summon screen and
every other header) tips its balances: the Tickets chip `summon_ticket` on a tap, the Shards button `aetherite_shard`
(a long-press when its tap opens the Shard Store). New seed terms: `new-ability`, `vendor-new`. Nothing left open here.

| File | Targets | Tips | Gap | What |
|---|---|---|---|---|
| Screens/Camp/BlacksmithScreen.cs | 8 | 0 | 8 | chip 1, icon-line 7 (costs, odds) |
| Screens/Heroes/StatusTab.cs | 8 | 2 | 6 | gauge 1, icon-line 7 (stats) |
| Screens/Camp/EnchantressScreen.cs | 3 | 0 | 3 | icon-line 3 |
| Screens/HeroScreen.cs | 3 | 2 | 1 | badge 2 (tipped, GG-T2788), icon-line 1 |
| Screens/ShopHubScreen.cs | 3 | 0 | 3 | chip 3 |
| Screens/Camp/AetheristScreen.cs | 2 | 0 | 2 | chip 2 (shard wallet) |
| Screens/Heroes/AbilitiesTab.Tree.cs | 2 | 0 | 2 | chip 2 |
| Screens/Heroes/BondsUi.cs | 2 | 0 | 2 | gauge 1, pip 1 |
| Screens/Heroes/EquipItemPage.cs | 2 | 0 | 2 | icon-line 2 |
| Screens/SkillHexTab.cs | 2 | 0 | 2 | icon-line 2 |
| Screens/Heroes/PartyTab.cs | 2 | 1 | 1 | icon-line 2 |
| Screens/Items/ItemsScreen.cs | 2 | 1 | 1 | icon-line 2 |
| Screens/Camp/ShopScreen.cs | 1 | 0 | 1 | gauge 1 |
| Screens/Camp/VendorPage.cs | 1 | 1 | 0 | badge 1 (tipped, GG-T2788) |
| Screens/TalentScreens.cs | 1 | 0 | 1 | icon-line 1 |
| UI/LuckyCraftUi.cs | 1 | 0 | 1 | chip 1 |
| Screens/Heroes/AbilitiesTab.cs | 1 | 5 | 0 | icon-line 1 |

### Shared helpers (fix once, every screen gains it)

| File | Targets | Tips | Gap | What |
|---|---|---|---|---|
| UI/Ui.cs | 5 | 0 | 5 | badge 3, status pip 2 (the helpers themselves) |
| UI/InspectCard.cs | 4 | 0 | 4 | gauge 2, pip 2 (inside the card: no tip needed) |
| UI/PaywallUi.cs | 2 | 0 | 2 | gauge 2 |
| UI/ThemeChrome.cs | 2 | 0 | 2 | role-badge (styling sweep only: no tip needed) |
| UI/TrueWoundUi.cs | 2 | 1 | 1 | gauge 2 |
