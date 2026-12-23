# Interface

> Every screen, its one job, its states and its way out; the battle HUD; onboarding; accessibility.
>
> Part of the [game design document](../GDD.md).

## Principles

The full kit is [DESIGN_SYSTEM.md](../DESIGN_SYSTEM.md). These rules bind every screen.

| Rule | What it means | Built by |
|---|---|---|
| Hamburger top-left, gold top-right | On the hub and in battle | `RowIcon.HamburgerButton`, `Ui.Currencies` |
| Back top-left on every sub-page | No hamburger there. Home appears beside Back when the page is more than one step above the hub | `Ui.Header` |
| Select, then confirm | First tap selects and shows pressed in; a tap on the selection runs it. Navigation, steppers and a dialog's answer take one tap | `Ui.MenuRow`, `Ui.ConfirmTap` |
| Thumb zone | Primary actions sit in the bottom 45% of the safe area; one primary button per screen | `Kit`, `Space` |
| Targets | At least 132 x 132 design px (`Size.Target`), grown to 48 dp or 44 pt (`TapTarget.Current`), 24 px apart. A button draws at half that height; its hit area stays full | `TapTarget`, `KitButton` |
| Text | One size (`TypeScale.Base`, 40 to 56 design px), floor 30 (`TypeFloor.ShrinkMin`). No ellipsis: a single line marquees (scroll, hold 1 s, blink 3 times, snap left) | `TextFit`, `Marquee` |
| Art | Heroes show as thumbnails; full art only on tap. The exceptions are vendor portraits and summon banners | `Ui.Thumb`, `ArtPreview` |
| Everything explains itself | Every icon, stat, badge and gauge opens a card on tap, or on long-press where tap already acts. Never on hover; no hand cursor | `Ui.TapTip` |
| Safe area | Every control stays inside it; veils and art bleed to the screen edges. A camera hole the phone leaves inside its safe area is taken out too | `Ui.SafeArea`, `Cutouts`, `BleedBackdrops` |
| Interruptible | Losing focus on a phone pauses the battle (`OnAppSuspended`); no screen needs a fast reaction | play-anywhere pillar |

Screens are stacked (`ScreenRouter`): one is mounted at a time and a change fades through black (`Timing.ScreenFade`,
0.2 s). Android Back and Escape pop one screen. A screen that fails to build is dropped and the one under it shows. A
menu screen rebuilds when the window changes size. A change that stays black longer than `Timing.LoadingDelay` (0.15 s)
shows the loading spinner, three nested crescents, for at least `Timing.LoadingMin` (0.3 s); Reduce Motion turns it slowly
(`LoadingVeil`).

## Screen map

- Launch: Splash, then Create Profile (first run only), then Title.
- Title: Continue (into the campaign), Start Campaign, Load, Profile, Settings, About, Credits.
- Start Campaign: save slot, party pick, look pick, "play the prologue or skip", then the story and first battles.
- Hub (the camp), with the bottom nav: Home, Journey, Heroes, Recruit, Shop.
  - Journey: region road, then a stage confirm or a fight, then level-up, then results.
  - Heroes: Status, Equip, Abilities, Party tabs. Party ends with rumours of heroes still to find.
  - Recruit: banners and Mercenaries.
  - Shop: the Merchant at camp, else the Shop hub.
  - Craft group: Items, Blacksmith, Alchemist, Aetherist, Enchantress, Caravan.
  - Journal group: Quests, Bounties, Talk, Codex, Bestiary.
  - Hamburger: Settings, Save & Quit.

The nav tab opens one step above a fresh hub, so Back from it lands on the hub. On the road the hub's camp services are
shut: a nav tab puts the region road under the page it opens, so Back returns to the road. A tab that is not yet open is
dimmed with a padlock and toasts why. A `!` badge marks news.

## Screens

The id in brackets is the screen's `Id`. "Back" means the header button, Android Back and Escape.

### Front door

| Screen | Reached by | One job | On it and its states | Leaves by |
|---|---|---|---|---|
| Splash (`splash`) | Launch | Show the studio logo | 3 s (`SplashScreen.Seconds`) with a fade; steady under Reduce Motion | Time or Back: Create Profile on a first run, else Title |
| Create Profile (`create-profile`) | First run; Profiles, New | Name the Commander | Name field, typed on the in-game keyboard; two notes; Create | Create: Title. Back only if it can be cancelled |
| Title (`title`) | Launch; Save & Quit; story endings | Get into the game | Tagline, Continue card (stage, play time, date, party) when a save exists, then Start Campaign, Load, Profile, Settings, About, Credits, version tag. Load is off with no save and no cloud. The demo build shows Play and the full-game row instead | A row |
| Save slots (`newgame`, `load`) | Start Campaign (when a slot is taken) or Load | Choose one of 3 slots (`ProfileStore.Slots`) | Each slot: name, stage, gold, hero count, play time, date; or Empty; or Damaged (red). Load also offers Restore from cloud when a cloud is available. Overwriting asks first | Pick, or Back |
| Profiles (`profiles`) | Title, Profile | Switch, rename, delete or add a profile | One row per profile, the active one marked. Deleting asks, with an extra line for the last one | Pick or Back |
| Profile name (`profile-name`) | Profiles, New or Rename | Name a profile | Field, Cancel, Create or Rename; refuses empty, invalid and taken names | Submit, Cancel |
| Party pick (`charselect`) | New campaign | Pick 3 heroes (`Progression.StartingPartySize`) | Every hero as a tile, a reveal panel for the highlighted one, Lock in. The hint says what to do next | Third lock-in; Back |
| Look pick (overlay, `VariantPicker`) | A hero joins | Choose female or male art | Two portraits side by side. No effect on rules or story. Never opens over a battle, story scene or crawl | A choice |
| Pioneer card (`pioneer-card`) | First campaign start or load after finishing the demo | Thank the player and grant the Pioneer Pack | Words, each item with its count, the Camp Kit, the Pioneer frame with Equip | Continue (Back does the same) |
| Demo buy (`demo-buy`) | Demo ending; Title, full-game row | Point to the full game | Title art, one store button (hidden with no store URL), Replay a chapter. No timer | Back to title |
| Demo chapters (`demo-chapters`) | Demo buy, Replay a chapter | Replay one demo chapter | One row per chapter | Pick or Back |
| About (`about`) | Title; Settings, Credits | Legal and version | Version, engine version, Privacy, Terms, Third-party notices | Back |
| Notices (`notices`) | About | Show third-party notices | Scrolling text | Back |
| Credits (`credits`, `credits-roll`) | Title; story ending | Credit the makers | From Title, a page. After the ending, a roll with Skip | Back; roll end or Skip goes to the next screen |

### Camp

| Screen | Reached by | One job | On it and its states | Leaves by |
|---|---|---|---|---|
| Hub (`hub`) | Continue, nav Home, results | Say what to do next | See below | Nav, tiles, Continue, hamburger |
| Craft and Journal groups (`camp-group-craft`, `camp-group-journal`) | Hub tiles | List one group's services | A tile per service; a keeper not yet met is absent | Tile or Back |
| Items (`items`) | Craft, Items | Look through the bag | Tabs All, Consumables, Gear, Materials. A detail pane: rarity, what gear grants, where to farm it | Back |
| Merchant (`merchant`) | Shop tab or Craft, once the Merchant joined, camped | Menu: Buy, Sell, Talk, Exit | Vendor layout (below) | Exit or Back |
| Blacksmith (`smith`) | Craft | Menu: Forge, Repair, Talk, Exit; Buy leads once a settlement restocks ore | Forge is dimmed until the Alchemist joins | Exit |
| Alchemist (`alchemy`) | Craft | Menu: Brew, Talk, Exit; Buy after restock | Vendor layout | Exit |
| Aetherist (`manasmith`) | Craft | Menu: Buy, Refine, Talk, Exit | Vendor layout | Exit |
| Enchantress (`enchant`) | Craft | Menu: Enchant, Talk, Exit; Buy after restock | Vendor layout | Exit |
| Settlement vendor (`settlement-vendor-<id>`) | Hub settlement window | Menu: Buy, Exit | Items sold only in that town | Exit |
| Shop list (`shop`, `shop-sell`, `shop-settlement`, `shop-restock`) | A vendor's Buy or Sell | Buy or sell | Tabs; the Bargain shelf is Buy's first section; settlement and restock shelves have no tabs | Back |
| Smith forge and repair (`smith-forge`, `blacksmith`) | Blacksmith menu | Forge and Upgrade; or Repair and Salvage | Recipes over a detail pane; locked next-tier preview; Repair all; salvage warnings | Back |
| Brew (`alchemist`) | Alchemist menu | Brew a recipe | Recipe list and detail; ready recipes chip first | Back |
| Aetherist counter (`aetherist`, `aetherist-refining`) | Aetherist menu | Buy dust, or refine it | Currency exchange | Back |
| Enchant (`enchantress`) | Enchantress menu | Enchant worn armor | Pick a piece, then a sheet of enchants with Needs and Enchant | Back closes the sheet, then the page |
| Caravan (`caravan`) | Craft | Buy upgrades and facility levels | Upgrade rows, one crew bark. Closed on the road | Back |
| Quests (`quests`) | Journal | Track side quests | Ready, Active, Heard, Ask around, Done; a go-there button where it applies | Back |
| Bounties (`bounties`) | Journal | Take and claim hunts | Claim, hunted, new posters with portrait, clue and reward; a paid Tome can be taught at once | Back |
| Talk (`talk`) | Journal, Talk | Talk to a party member or keeper | A row each with a New badge; a Together section for pair scenes | Row or Back |
| Hero talk (`talk-partner`) | Talk, a hero with bond scenes | List that hero's scenes | Topic, open scenes, locked ones with the tier needed | Row or Back |
| Dialogue (`dialogue`) | Talk, vendor Talk, story beats | Play a conversation | See Text and copy | Ends to the next beat, else Back; Skip |
| Codex (`codex`) | Journal | Read the encyclopedia | A tab per kind with counts; `???` for locked, where a hero not met yet opens a rumour of where to look, with Go to when the place is open (a story join is only hinted at); New badges; linked entries. The Foes tab is the Bestiary | Back |
| Bestiary (`bestiary`) | Journal; Codex Foes | Show what is known about foes | Grid grouped by region ("3/12 met"), one `?` card for a region's unmet foes; detail unlocks by defeats (elements first) | Back |
| Crucible (`crucible`) | Hub card | Start an endless run | Rules, pay, record, team with Change team, Enter | Enter or Back |

The vendor layout: the keeper in full portrait behind, a speech window with the greeting or the selected row's caption,
and a command menu at the bottom. Talk and Exit are the same for every vendor. At most five rows.

**The hub**, top to bottom: hamburger and currencies; a row of party thumbnails with HP rings and levels (a tap opens
Status); a banner saying camped or on the road, with Set up camp or Rest and, when camped, Break camp; the current
objective (tap to see it on the road); crew gossip once the Caravan is open; the camp cast and settlement windows when
camped; the season pass row when a season runs; the Crucible card; the Next stage card with Fight or Journey; Craft and
Journal tiles; the bottom nav. Setting up camp is dimmed with a note when there is no Camp Kit. The hamburger opens a
veil with Settings, Save & Quit (asks first) and Resume.

### Heroes

One screen with a roster strip (party first) and four tabs. It opens on Abilities when a free skill is waiting, on
Equip when new gear would upgrade someone, else on Status.

| Tab (id) | One job | On it | Leaves by |
|---|---|---|---|
| Status (`status`) | Read a hero | Level, XP, HP, stats, equipment, bonds, lore | Tabs, Back |
| Rename hero (`hero-name`) | Status, the Rename row (switched off, `Features.HeroRename`) | Give a hero your own name and, once it knows 3 Tome abilities, your own class title | Two text boxes, the title locked with its progress; Save, Reset to default | Save, Reset or Back |
| Equip (`equip`) | Change gear | The 4 slots, stat comparison, Auto-equip best | Tabs, Back |
| Abilities (`abilities`) | Fill the 4 loadout slots | The bar, then sub-tabs Known, Items, Passives, Locked (locked entries say where they come from); the guided first skill heads the tab during its lesson; a sheet editor arranges the battle tree | Tabs, Back |
| Party (`party`) | Choose who fights | Active party, reserve, cohesion pairs; tap to select, tap again to swap | Tabs, Back |

### Recruit and Shop

| Screen | Reached by | One job | On it and its states | Leaves by |
|---|---|---|---|---|
| Recruit (`summon`) | Recruit tab | Summon heroes | Summon/Mercenaries switch; a tab per open banner plus Recruit (pick a hero with gold). Banner: art, odds line, countdown, Rates, History, x1 and multi pull | Tabs, History, Back |
| Summon reveal (overlay) | A pull | Show each result | One at a time (tap to finish, tap for next), Skip, then a summary grid | Continue |
| Summon history (`summon-history`) | Banner, History | List past pulls | Cards, newest first | Back |
| Mercenaries (`mercenaries`) | Recruit switch | Hire for a few battles | Rows with price per contract length; refused when unaffordable | Back |
| Renewal (`merc-renewal`) | Hub, on a contract's last battle | Renew, finish or part ways | One hero | A choice |
| Shop hub (`shop-hub`) | Shop tab without the Merchant; the currency strip | Spend Shards and earned currency | Tabs Shard Store and Cosmetics. Offers and Pass tabs are switched off (`Features.Monetized` false) | Back |
| Shard Store (body of `DiamondStoreScreen`) | Shop hub tab; a price you cannot pay | Exchange gold for Shards | Exchange stepper. Real-money packs are switched off | Back |
| Season pass (`season-pass`) | Switched off (`Features.Monetized`) | | | |
| Wardrobe (`wardrobe`) | Settings; Shop hub Cosmetics | Equip frames, window themes, hub backdrops | Preview, equip, or buy with Shards, or how to get it | Back |

### Journey and results

| Screen | Reached by | One job | On it and its states | Leaves by |
|---|---|---|---|---|
| Region road (`region`) | Journey tab, hub Continue, objective | Walk one region to its boss | See below | Back (previous region's road), nav, a fight |
| Stage select (`stages`) | Journey, when no region is left | Revisit cleared ground | Step 1 regions with progress; step 2 stages, Cleared or New | Stage, Back |
| Stage confirm (`stage-confirm`) | A road bar's Enter; stage select | Confirm who goes in | Stage, waves, enemy level, state, travel line, hunted bounty, known armored and Agile foes, party with Change party | Enter (replaces itself), Back |
| Story crawl (`crawl`) | Story beats | Scroll story text | Backdrop per page; hold to speed up; Skip asks twice on a first viewing; Back skips | Always to what follows it |
| Level up (`levelup`) | A battle that levelled someone | Celebrate each level | One hero at a time: XP bar, stat gains, unlocked ability, and its swap for one of the four slots when they are full; Skip | Results. Back skips |
| Results (`postbattle`) | Every battle | Show what happened and offer the next step | See below | To Camp or Continue (left), Next or Retry (right); Back equals Continue |

**The region road** is a top-to-bottom list of full-width buttons, one per space: a stage or settlement (with a Boss,
Town or Cleared tag), a wild space where foes may spring, or a quiet space. The party's space is ringed and scrolled to
the middle. Walk on and Back a space under the list move one space; a walk animates and a tap skips it (Reduce Motion:
instant). Tapping a space opens a sheet: Step here, Fight, Play, Explore, Make camp (a Camp Kit), Rest, Arrive, Enter or
Replay, with level, waves, drops and open requests. Spaces past the next one show as unknown. A wounds flag at the top
lists true wounds and the next town that heals them. The last button leads to the next region and is locked until this
boss is beaten. A lost road fight returns the party where it stood before.

**Results**, top to bottom: VICTORY, DEFEAT, RETREATED or ESCAPED; stage; a summary row (gold, XP each, best combo or
battle length); on the road a "Carried to next battle" box; a scrolling list (unlocks, loot, recruit and tame offers,
Tomes to teach, bounty and quest progress, wounds and falls, and on a defeat the last hits your heroes took); the
footer. A road encounter can offer Keep hunting. A drill shows only its drill card.

### Settings and dev screens

| Screen | Reached by | One job | Notes |
|---|---|---|---|
| Settings (`settings`) | Title, hub hamburger, pause menu | Change options | See Settings and accessibility |
| Windows (`windows`) | Settings, Windows (dev builds and editor) | Edit the window theme | Presets, Colors, Texture, Frame, Tone tabs |
| Export save (`save-export`) | Settings, Transfer save | Copy a save code | Pick a slot, Copy code |
| Import save (`save-import`) | Settings, Import save | Paste a save code into an empty slot | Refuses a used slot or bad code |
| Drill picker (`drill-picker`) | Settings, How to play, Play a drill | Replay a drill for practice | Writes nothing to the save; its Back returns to Settings |
| Components, Breed gallery, Lab (`components`, `breedgallery`, lab rooms) | Developer, automation and scenarios | Test art, kit and feel | Never part of play |

Modals share one builder (`Ui.Modal`, `Confirm.Show`): a window on a veil; Back answers Cancel. Toasts take one lane
under the header, last 1.8 s and never cover a control. The age question and parental gate (`SpendGate`) sit in front of
real-money products, which are switched off.

## Battle HUD

Screen id is the battle (`BattleScreen`). Its one job is to slide heroes and use abilities against the clock of the
timeline. Rows from top to bottom:

| Row | Contents |
|---|---|
| Top bar | Hamburger top-left; stage name, taking turns with the goal when the goal is not "Defeat every foe"; wave `n/N`; a named boss HP bar replaces the stage name while a boss stands; gold top-right |
| Announcement row | Fading banner lines. Takes no input |
| Board | The grid. Cut-ins, combat text, intent arrows and damage pills, drag previews |
| Magnifier row | The Info mode button, right-aligned |
| Action row | Four loadout cells (`slot0` to `slot3`), then the FOCUS button (the Guard action; its name is `ui:lore/*`) |
| Timeline | Turn and cast icons flowing toward the acting end; a large NOW/YOU diamond; a recovery tray; drag timer seconds |
| Description panel | The selected unit, the aimed ability and confirm card, hints, lessons, the Commander card |

The team mana strip is switched off (`BattleConfig.AbilityCurrencyEnabled` false) and hidden.

**Action row.** A cell is the selected hero's bar slot: an ability, spell or item stack, icon only, with a recharge ring
or stack count. A ready one aims on tap (or acts at once); one that is not ready is greyed and a tap shows why. Locked
and empty slots are dim. Long-press or hover shows its card; while armed, its tip stays pinned until the cast resolves
or is cancelled.

**Moving.** Press a hero and drag tile by tile; the preview shows who gets pushed and what pincers form. Release off the
board, or on the start tile with nothing shoved, to cancel. Or tap an empty tile to preview the route, then press Go.

**Aiming.** Tap a slot. Legal tiles glow gold, the panel prompts ("tap a highlighted foe"), a tap picks the target and a
confirm card shows who is hit and the outcome, with Cancel and Cast (Perform, Cast or Use by kind). A second tap on the
same tile also commits. Multi-picks toggle units; direction aims draw four arrows. With Confirm actions off, the pick
commits at once.

**States.** Enemy playback (input waits); aiming; tap-move picked; drag; Info mode; lesson or coach marks; paused;
results. A refusal shows its reason in the panel until the next input. An idle player gets a hint.

**Commander card:** Ask for advice (free, no time, not a command) and, on stages that offer them, the
order buttons.

**Pause menu** (hamburger, Back, or losing focus on a phone): Resume, Auto battle ON/OFF, Battle log, Settings, How to
play (Settings, opened at its How to Play section), and Retreat (asks; keeps 50%, `BattleConfig.RetreatKeepFraction`) or Leave the Crucible (asks; keeps all). Dev
builds add Note. The pause stops the battle clock, animations, hints and auto battle and holds ringing effects; music
plays on. Settings pushed from here holds playback until you return.

## Info mode, tap-tips and glossary

**Info mode.** Tap the magnifier to turn it on (it lights gold). While on:

- A tap on any tile opens a modal (90% of the safe area) and never moves or acts. The hero-turn clock holds.
- The modal lists, in order: the unit on the tile; everything on the ground (traps, then queued hazards, Somnolith
  shard, pickup, Power Amplifier, region mark); the terrain and its one-line rule, last. A bare tile says it is empty.
- A unit shows portrait, role, HP, stats, statuses with time left, abilities with recharge and Life cost, and elements.
  A foe shows its card (what it does and what beats it) under its next action, then only what the Bestiary knows, and says
  how many more defeats reveal the rest. Weaknesses appear after the
  first kill. A trap shows damage, status, when it springs, who laid it and how to clear it.
- Closing the modal keeps Info mode on. The magnifier or FOCUS turns it off. A tap on the timeline shows an arrow to the
  icon's owner and its turn or cast.

**Holding** a unit or timeline icon outside Info mode opens its inspect card (`InspectCard`); release closes it.

**Tap-tips.** `Ui.TapTip(element, term or card)` is the one entry point; `Ui.NoTip` marks a deliberate exception, such as
pips drawn over the board so they never swallow a tap. `python tools/harness.py taptip` is the gate
([TAPTIP_AUDIT.md](../TAPTIP_AUDIT.md)).

**Glossary.** Words written `[like this]` are tappable terms (`GlossaryText`) that open a card; definitions live in
Prose (`Resources/Content/Text/glossary.json`).

## Onboarding and tutorials

A new campaign asks once whether to play the prologue or skip it (Skip is the default once this profile has finished
the drills). The prologue's steps (`OnboardingStep`), in order: Wake, First fight, Crawl, Road, Hamlet, Shop, Equip,
Bridge, Withdraw, Learn, Rematch, Stone. Each step saves itself as it starts, so Continue resumes there. A battle is
never saved mid-fight: it restarts.

| Prologue battle | Lessons (`stages.json` `Lessons`) |
|---|---|
| `prologue-vault` | pincer, chain, timeline |
| `prologue-ambush` | hold, guard |
| `prologue-bridge-skirmish` | pickup, spell, read |
| `prologue-bridge-a`, `prologue-bridge-b` | plate |
| `prologue-ward` | immune, bolt |

Skip grants the prologue's outcome (the Barbarian and the Red Mage join, Sunder and Bolt learned, a Healing Potion on a bar, the chest opened, the Medic
Wagon, the road passed) and opens a camped hub. Content without a `Prologue` uses `campaign.json` `Tutorial` instead
(`tutorial-01` to `tutorial-03`): drill 1, opening crawl, Founding scene, drill 2. These drills are also what Settings
replays.

- A lesson is a popup, then **coach marks**: the stage dims except one target; a move is a dotted route the drag is held
  to; it completes when the player does it. Its full text also sits in the description panel with Next and Skip.
- A lesson waits for its situation (and its wave); the game stages it if needed, and drops it if it cannot happen.
- A drill earns nothing and wears nothing; prologue battles pay gold, loot and XP. Before the "hold" drill, turns are
  untimed.
- Skip tutorial (confirmed) turns every lesson off for the save.
- In later stages, a system is taught the first time it appears, at most one per battle: Guard, combo, reinforcements,
  Heavy foes, tactical tiles, hidden mines, potions, and Sunder then a front pincer in the rematch.
- Camp teaches once each: a graduation card, the Journey row, the road, each keeper who joins, repair, potion, equip,
  Codex, and a first-visit tip for each station (`CampTips`). Settings, Replay tutorials, brings them all back.

## Text and copy

[COPY_STYLE.md](../COPY_STYLE.md) is the rule for interface words.

- Second person, present tense. The player is the Commander. No exclamation marks outside combat callouts.
- Titles in Title Case; buttons, rows and toasts in sentence case; YOU, NOW, BOSS in capitals.
- The commit button names the move: Perform (skill), Cast (spell), Use (item).
- UI words come from Prose `ui:*` keys through `UiText.Get`; lore names (Essence, Focus, Life) only through
  `ui:lore/*`. Story text also comes from Prose, never hard-coded.
- All typing uses the in-game keyboard (`Ui.Input`, `OnScreenKeyboard`): digits, letters or symbols, Shift, Delete, Clear and
  Done along the foot of the screen, the box raised above it. A hardware keyboard types too.
- No "..." anywhere.

**Dialogue** uses one box at the bottom with a name plate each side. Lines type out; a tap finishes or advances. One
portrait tile shows the last speaker with art, lit while they talk and dimmed while the Commander answers. The Commander
has a plate and no portrait. Choices appear in the same box.

## Settings and accessibility

Settings are per profile (`Profiles/<name>/settings.json`, `SettingsSave`) and apply at once.

| Section | Row | Choices (default in bold) |
|---|---|---|
| Accessibility | Text size | **100**, 115, 130% |
| | Colorblind palette | on, **off**: swaps team, next-actor and icon colors |
| | Reduce Motion | on, **off**: no shakes, wobble or marquee scroll; instant walk |
| | Untimed turns | on, **off** |
| | Windows, Font, Text wrapping | `Features.LookPresets`; the theme editor is dev only |
| | Wardrobe | opens it |
| Gameplay | Difficulty | 1 to **10** (`DifficultyTable`), from the next battle |
| | Battle speed | 0.5, **1**, 1.5, 2, 3 |
| | Drag timer (4 s, `BattleConfig.DragTimerSeconds`) | on, **off** |
| | Confirm actions | **on**, off |
| | Pincer close-ups | **on**, off |
| | Board grid | **on**, off (a faint grid still shows while a hero is held) |
| Sound | Master volume | 0 to **100%** in steps of 20 |
| | Music volume | 0, 20, 40, **60**, 80, 100% |
| | Sound volume | 0, 25, 50, **70**, 85, 100% |
| | Mute music, Mute sound, Mute when unfocused | **off** |
| Graphics | Quality | **project default**, then each level |
| | VSync (not on phones) | **off** |
| | Screen shake, Effects amount | 0, 50, **100%** |
| Display | Frame rate | **60**, 120 where supported |
| | Window mode, Resolution (desktop) | **as launched** |
| | Thumb margin (phones) | **off**, 24, 48, 72, 96 px |
| | UI scale | 80, 90, **100%** |
| Data | Transfer save, Import save, Delete all data (two confirmations) | Spending limit is hidden while real money is off |
| About | Privacy, Terms, Support, Share crash reports (**hidden** until there is somewhere to send them, GG-T3771), Credits, version | |
| How to play | The rules text, Replay tutorials, Play a drill | |

Seven taps on the version line unlock a Developer section.

Accessibility rules that need no setting: state is never shown by color alone; body text is above 6:1 on every pane and dim captions at least 3:1;
Info mode and untimed turns let a player take as long as they like. The game has no screen reader support.

## Device fit

- The stage is designed at 1170 x 2532 design px (`GameApp.DesignWidth`, `DesignHeight`), stretching from about 9:23 to
  9:16. It scales uniformly. The layout is portrait.
- Safe insets (`GameApp.SafeTop`, `SafeBottom`, `SafeLeft`, `SafeRight`) come off all four sides.
- The reference phone is the iPhone 15 Pro. The device list, shapes and tap sizes are in
  [DEVICES.md](../devices/DEVICES.md) and `tools/devices.json`.
- On narrow Android shapes 132 design px is under 44 pt, so `TapTarget` grows rows and buttons.
- Phones get an idle frame-rate cap and a thermal step-down (`IdleFrameRate`, `ThermalStepDown`).
