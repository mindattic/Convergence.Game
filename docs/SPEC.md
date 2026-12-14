---
layer: spec
status: living
---
# Convergence (Convergence.Game) — Product specification

> The complete product, written down before it is built (owner, 2026-11-30, MAT-T360). Every epic, feature and
> story the finished game will have is listed here, built or not. The ticket tree mirrors this file one to one:
> every ID below is a ticket. Nothing gets built unless it is here, and anything taken out of here is closed wont-do
> in the tree. [RELEASE.md](RELEASE.md) is the active milestone's charter; [BIBLE.md](BIBLE.md) holds the rules and
> canon; this file holds the scope.

## 1. Product definition
In [docs/ECOSYSTEM.md](../../docs/ECOSYSTEM.md) terms, Convergence is one of the studio's **games**: it owns no
platform concern and builds on the platform repos in §6.

*Convergence: Descent of Somnolith* is a portrait-mobile tactics RPG for phone players: Terra Battle pincer combat on a
Grandia II-style timeline that only moves when you act, a Final Fantasy-style caravan hub, and a story told by a war
council of caravan advisors while the Somnolith, the thing in the sky the world runs on, converges with the earth. It
is built in Unity 6 on a deterministic, engine-free C# battle core, with every story string sourced from Prose.

The finished product is the whole campaign on Google Play and the App Store: a scripted prologue that teaches the loop,
every region the owner has painted on a decorative world map, heroes recruited through scenes and their own side
stories and bound by Trust and cohesion, a fair Summon and Shop, cloud save across devices, Duo supports, the
Commander's advice and orders, the Enchantress, and look-only cosmetics with a season pass.

## 2. Scope boundary
### 2.1 In the product
- The pincer battle: board, slide, pincers, act-advanced timeline, cast lane, party mana, abilities, statuses, gear wear.
- The caravan hub: stations, heroes, talents and skill board, recruitment, side quests, bounties, Crucible, Codex.
- The campaign: themes and stages, crawls, story beats, the war council of advisors, final choice and endings, New Game+.
- The region travel road (owner 2026-12-10, GG-T2804; BIBLE §34.10): each region is a scrolling list of spaces between
  its stages and settlements, with ambushes that can be hunted on, treasure, gathering, set-piece battles and camps on the
  way. The overworld map and the caravan route of 2026-12-09 (GG-T2481) are retired (GG-T2597, GG-T2661).
- Trust and cohesion between the Commander and heroes, and between heroes.
- Monetization under fair-play rules: Summon with disclosed odds, Shard packs, a starter pack, later cosmetics and a
  season pass that never sell power.
- Release on Google Play, then the App Store; cloud save on both.

### 2.2 Never in the product
- **A world clock on the map.** No elapsed time, day/night or weather simulation, danger pulse or roaming threats
  (owner 2026-11-29: the Terra Battle 2 failure mode; GG-T1727, T1728, T1730, T1734, T1735, T2004, T2054, T2056).
  Point-to-point caravan travel, settlements and fog of war came back in on 2026-12-09 (owner, GG-T2485; §2.1).
- **Night and weather in battle** (GG-T1715): it needed the day/night system above.
- **Real-time play, multiplayer, roguelike runs, permadeath, deck-building** (BIBLE §3).
- **Turn-mode experiments** (GG-T762, T819..T822): the PartyWindow timeline is the game.
- **Soaks, reruns and continuous loops, and the nightly run** (GG-T61, T589, T1191, T1253, T1254, T276): one
  stability check runs at each release candidate.
- **Taming and domestication** (GG-T433): a fourth way to grow the roster with half-heroes; the switch stays off.
- **Gambits** (GG-T299), **monster meat** (GG-T304), **spell augmentation** (GG-T406).
- **A dialogue-tree graph page** (GG-T1271, T1296): an authoring nicety.
- **Skill-hex bot soaks** (GG-T1048, T1189), **the trailer** (GG-T488), **an exhaustive bughunt** (GG-T927): bugs in
  kept code are filed one by one.
- **The Commander as a visible character or battle unit** (GG-T2189): the Commander is faceless and never a unit.

## 3. Users and roles
- **The player**: a phone player in short sessions (a battle is 2-5 minutes, a session 20-30). Needs the game to be
  readable on every target phone, playable without dragging or a clock, and fair with money.
- **The owner**: decides names, prices, legal details and canon, publishes Prose texts, supplies art and music, holds
  the store accounts, and signs off each release on a phone.
- **Agents**: build bottom-up through the queue; verify by building; never run soaks except the one RC check.
- **Prose** (narrative engine, universe `gridgame`): the source of every story string, pulled at build time.
- **Convergence.Studio**: the content and art tooling repo that writes into this one.

## 4. Requirements
Status is **built** (closed ticket, with evidence) or the milestone that delivers it: **MS-27** (active, 1.0 on Google
Play), **MS-104** (1.1), **MS-105** (1.2) or **MS-106** (1.3, the finished game). Every unbuilt story is approved and
prioritised in build order; the planner splits a story into tasks when the queue reaches it.

### E1. Battle on the board — GG-T2288 — built
The deterministic pincer battle.

#### F1.1 Board and movement — GG-T2289 — built
- **S1.1.1 Drag and slide** — GG-T2290 — built. As a player, I drag a hero one tile at a time, cardinal only, and
  whoever stands in the way slides into the tile I left. Acceptance: given a hero dragged onto an occupied tile, then
  the occupant moves to the tile the hero left. Evidence: Core/Battle/BattleRunner, BIBLE §1.1.
- **S1.1.2 Diagonal slip** — GG-T2291 — built. As a player, a fast diagonal swipe slips my hero diagonally.
  Acceptance: given `-noDiagonalSlip`, then diagonal swipes do nothing. Evidence: BIBLE §25.16.
- **S1.1.3 Pincers, chains and bosses** — GG-T2292 — built. As a player, trapping enemies in an unbroken line between
  two heroes strikes them, with chains, supporters and 2x2 bosses. Acceptance: given an ally in the line, then no
  pincer fires. Evidence: Core/Rules/PincerDetector.

#### F1.2 Timeline and casts — GG-T2293 — built
- **S1.2.1 Act-advanced timeline** — GG-T2294 — built. As a player, the clock stands still while I think and runs
  while I hold a hero; pincers and Pushback shove enemy turns back. Evidence: BIBLE §2, GG-T286/T287.
- **S1.2.2 Casts ride the timeline** — GG-T2295 — built. As a player, casts are diamonds on the bar that hits stagger
  and cancel; a dying healer can Clutch. Evidence: BIBLE §13.4.

#### F1.3 Mana, abilities and effects — GG-T2296 — built
- **S1.3.1 Party mana and GUARD** — GG-T2297 — built. One thin party mana bar; GUARD trades defense for mana.
  Evidence: GG-T1915 (GG-T1924..T1936).
- **S1.3.2 Ability bar** — GG-T2298 — built. Spells, skills and items with stat requirements and cooldowns.
  Evidence: BIBLE §4, §25.6.5.
- **S1.3.3 Elements, statuses and board effects** — GG-T2299 — built. Elements, statuses, traps, knockback, blocks,
  movable and Power Amplifier tiles, pickups. Evidence: Content/elements.json, traps.json, pickups.json.

#### F1.4 Gear in battle — GG-T2300 — built
- **S1.4.1 Weapon wear and backup** — GG-T2342 — built. Weapons wear, warn before they shatter, and a backup swaps in.
  Evidence: BIBLE §24, `harness.py durability`.

#### F1.5 Bot and determinism — GG-T2304 — built
- **S1.5.1 Auto mode and hints** — GG-T2305 — built. Evidence: Core/Bot/HeroBot.
- **S1.5.2 Seeded, replayable battles** — GG-T2306 — built. As the developer, every battle replays exactly from its
  seed. Evidence: GG-LAW-9, Tests/Core.Tests.

### E2. Camp, heroes and progression — GG-T2307 — built
#### F2.1 Stations — GG-T2308 — built
- **S2.1.1 Merchant** — GG-T2309 — built (BIBLE §25.1). **S2.1.2 Blacksmith** — GG-T2310 — built (§25.2).
  **S2.1.3 Alchemist** — GG-T2311 — built (§25.3). **S2.1.4 Inn and Rested** — GG-T2312 — built (§25.3.1, §25.18).
  **S2.1.5 Caravan upgrades and barks** — GG-T2313 — built (§25.12, GG-T432).
#### F2.2 Heroes — GG-T2314 — built
- **S2.2.1 Hero screen** (Status, Equip, Abilities, Party; party of six) — GG-T2315 — built (GG-T435).
- **S2.2.2 Talents and the skill board** with respec — GG-T2316 — built (§25.6.1..25.6.7).
- **S2.2.3 Tomes and chests** — GG-T2317 — built (§25.6.4).
#### F2.3 Recruitment — GG-T2318 — built
- **S2.3.1 Summon Circle** (gold summon, Diamond draw) — GG-T2319 — built (§25.10).
- **S2.3.2 Mercenaries and guests** — GG-T2320 — built. **S2.3.3 Story recruits and wanderers** — GG-T2321 — built.
#### F2.4 Side content — GG-T2322 — built
- **S2.4.1 Side quests** (33 quests) — GG-T2323 — built (GG-T434). **S2.4.2 Bounty board** — GG-T2324 — built
  (GG-T431). **S2.4.3 The Crucible** — GG-T2325 — built (GG-T430). **S2.4.4 Bestiary and Codex** — GG-T2326 — built.
  **S2.4.5 New Game+** — GG-T2327 — built.
#### F2.5 Options and saves — GG-T2328 — built
- **S2.5.1 Difficulty dial** — GG-T2329 — built. **S2.5.2 Settings and accessibility** — GG-T2330 — built.
  **S2.5.3 Profiles and save slots** — GG-T2331 — built.

### E3. Campaign and story — GG-T2332 — built
#### F3.1 Campaign and endings — GG-T2333 — built
- **S3.1.1 Regions and stages** — GG-T2334 — built. **S3.1.2 Crawls and story beats** (Prose-sourced) — GG-T2335 —
  built. **S3.1.3 Final choice and endings** — GG-T2336 — built (GG-T2268, `90e87c96`).

### E4. Production tooling — GG-T2337 — built
#### F4.1 Build and automation — GG-T2338 — built
- **S4.1.1 One-command builds** — GG-T2339 — built. **S4.1.2 Automation and harness** — GG-T2340 — built.
  **S4.1.3 Capture** — GG-T2341 — built.

### E9. The Tithe Moors, end to end — GG-T1941 — MS-27 (1000)
The Tithe Moors played end to end: the region on the decorative world map with its battles, quests and bounties,
healing, drops, wear and repair, a boss and an ending crawl, winnable from start to finish.
- Built: F Code health — GG-T1985; the Somnolith rename GG-T2194..T2196.
#### F9.2 The moors on the world map — GG-T1987 — MS-27 (1090)
- **S9.2.1 The Tithe Moors region** — GG-T2002 — MS-27. As a player, the Tithe Moors appear on the map from the
  owner's painting. Task: GG-T1743.
- **S9.2.2 The map screen** — GG-T2003 — MS-27. As a player, I scroll the map, see nodes, a static party pin, markers
  and a legend, and a location card opens the node's battle or stage. Tasks: GG-T1722, T1724, T1725, T1726, T1729,
  T1731, T1739, T2053.
- **S9.2.3 Battles on the map** — GG-T2005 — MS-27. Ambush and hunt nodes launch library battles. Tasks: GG-T1711, T1713.
#### F9.3 The whole loop, abbreviated — GG-T1988 — MS-27 (1080)
- **S9.3.1 Quests and bounties on the moors** — GG-T2007 — MS-27. Tasks: GG-T2055, T2057.
- **S9.3.2 Wounds, healing, drops, wear and repair** — GG-T2008 — MS-27. Tasks: GG-T2058, T2059, T2060.
- **S9.3.3 Boss, ending crawl and a winnable slice** — GG-T2009 — MS-27. Tasks: GG-T2063, T2064.

### E15. Finished look and sound on every phone — GG-T2343 — MS-27 (900)
Every screen in one look, readable and fitting on every target phone, cool and frugal on battery and offline, with the
owner's own art, music and sound in place of every placeholder.
- Built: F Target phones matrix and tools — GG-T1984; F Cool, frugal and offline — GG-T1484 (stories GG-T1504, T1505,
  T1508).
#### F9.1 Design system: one look and feel — GG-T1986 — MS-27 (990)
- **S9.1.1 One complete icon set** — GG-T2001 — MS-27. Task: GG-T2052.
#### F9.5 Every screen in the system — GG-T1990 — MS-27 (980)
- **S9.5.1 Every menu screen on the kit** — GG-T2013 — MS-27. Story GG-T2084 (task T2168); tasks GG-T1973, T2086,
  T2088, T2093.
- **S9.5.2 Label and icon audit at zero findings** — GG-T2016 — MS-27. Tasks: GG-T2094..T2097, T2150.
#### F9.6 Fits and runs well on every target phone — GG-T1991 — MS-27 (970)
- **S9.6.1 Clean uiaudit on every shape** — GG-T2017 — MS-27. Tasks: GG-T2098, T2099, T2100.
- **S9.6.2 Performance budget held** — GG-T2018 — MS-27. Tasks: GG-T2103, T2104, T2105 (owner).
#### F11.5 Audio and art complete — GG-T1568 — MS-27 (950)
- Tasks: owner listening pass GG-T1141, owner art GG-T1215, owner music GG-T462, owner SFX purchase GG-T463, map the
  library GG-T464, owner gap art GG-T492.

### E5. Front door and onboarding — GG-T1258 — MS-27 (800)
A new player is welcomed and taught: the studio splash, main menu, a Commander profile on first run, start and
continue, the opening crawl and a scripted prologue that teaches the loop.
- Built: F Commander profile on first run — GG-T1336; F Start Campaign and opening crawl — GG-T1351; F Tutorial
  drills — GG-T1369; F Onboarding skip and resume — GG-T1388.
#### F5.1 Studio splash and legal — GG-T1316 — MS-27 (890)
- **S5.1.1 MindAttic splash on every launch** — GG-T1317 — MS-27. As a player, every launch opens on the MindAttic LLC
  logo and copyright line, tap to skip. Acceptance: given a launch, when I tap, then the splash ends. Tasks: owner
  picks the logo GG-T1333, swap it in GG-T1334.
#### F9.4 Scripted prologue — GG-T1989 — MS-27 (880)
- **S9.4.1 Prologue story and script** — GG-T2010 — MS-27. Tasks: GG-T2067, T2068 (owner); story GG-T2131 (task T2137).
- **S9.4.2 Coach, flow and skip: onboarding rebuilt as the prologue** — GG-T2012 — MS-27. Tasks: GG-T2077..T2083.

### E6. The story told — GG-T1270 — MS-27 (700)
The faceless Commander, the world's lore and the Somnolith's convergence, carried by crawls and by a war council of
caravan advisors, each with a portrait of their own.
- Built: F Commander canon and arc — GG-T1303; F Commander replaces the Warden — GG-T1387; F Regional lore — GG-T1469;
  F Commander faceless — GG-T2189; F Convergence premise canon — GG-T2199.
#### F6.1 Crawls and the story arc — GG-T1474 — MS-27 (790)
- **S6.1.1 Slice texts published** — GG-T1518 — MS-27. As the owner, I approve and publish the slice's crawls,
  descriptions, conversations and barks in Prose so builds pull them. Tasks: GG-T1520 (owner), GG-T1571, GG-T1602.
#### F10.1 War council of advisors — GG-T2207 — MS-27 (780)
- Task (proposed, owner to approve): device audit of the final choice GG-T2272.
#### F10.3 Advisor full portraits — GG-T2232 — MS-27 (770)
- **S10.3.1 Every advisor has a portrait** — GG-T2233 — MS-27. Tasks: owner generates GG-T2235, framing GG-T2236.

### E7. Forming the team: Trust and cohesion — GG-T1257 — MS-27 (600)
- Built: F Bonds in camp and conversation — GG-T1261; F Bonds earned in battle — GG-T1262; F Meeting the team — GG-T1264.
#### F7.1 Bonds foundation — GG-T1259 — MS-27 (690)
- **S7.1.1 Trust and cohesion rules reviewed** — GG-T1266 — MS-27. Task: owner review GG-T1291.
#### F7.2 Core cast bond content — GG-T1265 — MS-27 (680)
- **S7.2.1 Bond scenes published** — GG-T1288 — MS-27. Task: owner publishes the drafts GG-T1381.

### E8. A fair caravan hub — GG-T1289 — MS-27 (500)
One hub root reachable from every screen, abilities that keep arriving, heroes earned in play or summoned with
disclosed odds, one vendor menu, and a Shop that never sells power.
- Built: F Hub root and quick return — GG-T1320; F One look and feel — GG-T1365; F Abilities keep coming — GG-T1393.
#### F8.1 Roster acquisition and Summon — GG-T1410 — MS-27 (590)
- **S8.1.1 Summon numbers approved** — GG-T1412 — MS-27. Task: owner approves GG-T1414.
#### F8.2 Shop and offers — GG-T1441 — MS-27 (580)
- **S8.2.1 Age band, spend limit and parental gate** — GG-T1436 — MS-27. Task: owner confirms with counsel GG-T1439.
- **S8.2.2 Placement map and real prices** — GG-T1442 — MS-27. Task: owner sets prices GG-T1445.
#### F10.2 Vendor menu and tile dialogue — GG-T2219 — MS-27 (570)
- **S10.2.1 One vendor menu** — GG-T2220 — MS-27. Task: GG-T2227.
- **S10.2.2 Portrait tiles in dialogue** — GG-T2228 — MS-27. Task: GG-T2231.

### E11. Convergence 1.0 on Google Play — GG-T1476 — MS-27 (400)
Convergence 1.0 live on Google Play under its own name: versioned release builds, the Play listing and staged rollout,
public privacy and legal pages, launch languages, one stability check at the release candidate, and the whole slice
accepted on target phones.
- Built: F GridGame becomes Convergence — GG-T2237.
#### F11.1 Release pipeline and versioning — GG-T1479 — MS-27 (490)
- Tasks: deploy through run.ps1 to R: GG-T1163, then delete the old player folder GG-T1164.
- **S11.1.1 One readiness list, re-audited** — GG-T1486 — MS-27. Task: GG-T1510.
- **S11.1.2 Scripted upload to internal testing** — GG-T1488 — MS-27. Task: owner service account GG-T1528.
#### F10.4 Released under the Convergence name — GG-T2255 — MS-27 (480)
- **S10.4.1 The repo moves** — GG-T2256 — MS-27. Tasks: GG-T2258, T2259, T2260.
- **S10.4.2 Other repos follow the move** — GG-T2261 — MS-27. Tasks: GG-T2262, T2263 (Agency MAT-T358 and Capture
  M.CAPT-T250 are related; they sit in their own repos' trees).
#### F11.3 Privacy, legal and player data — GG-T1483 — MS-27 (470)
- **S11.3.1 Public privacy, terms and support pages** — GG-T1500 — MS-27. Tasks: owner details GG-T1541, publish GG-T1542.
- **S11.3.2 Legal links and data deletion in Settings** — GG-T1501 — MS-27. Task: GG-T1543.
- **S11.3.3 Consented crash reporting through MindAttic.Telemetry** — GG-T1502 — MS-27. Tasks: owner decision
  GG-T1545, GG-T1546 (requires MindAttic.Telemetry's Unity telemetry, M.TELE-T30).
#### F11.2 Google Play release — GG-T1481 — MS-27 (460)
- Task: Play policy compliance page GG-T1534.
- **S11.2.1 Play developer account, key and tracks** — GG-T1491 — MS-27. Owner tasks: GG-T1524..T1527.
- **S11.2.2 Store listing and app content** — GG-T1493 — MS-27 (requires S11.2.1 and S11.3.1). Tasks: GG-T1522,
  owner GG-T1529, GG-T1530.
- **S11.2.3 Production with staged rollout** — GG-T1494 — MS-27 (requires S11.2.2). Owner task: GG-T1531.
- **S11.2.4 Launch languages and countries** — GG-T1506 — MS-27. Owner task: GG-T1552.
#### F11.6 Release stability check, once at RC — GG-T1569 — MS-27 (450)
- Tasks: Capture crash fix GG-T1151, the one RC run GG-T1570, the RC balance tune GG-T596, capture off by default GG-T2167.
#### F9.7 Polish and release 1.0: complete-product acceptance — GG-T1992 — MS-27 (440)
- Tasks: harness slice flow GG-T2107, iPhone run GG-T2108, Galaxy run GG-T2109, owner sign-off GG-T2110.

The epic "Convergence identity" (GG-T2198) was an epic inside an epic; it is dissolved (MAT-T462) and its features live
under E6, E8 and E11 above.

### E12. The whole world — GG-T2275 — MS-104 (300; requires MS-27's closing feature GG-T1992)
#### F12.1 Every region on the map — GG-T1763 — MS-104
- **S12.1.1 Swamp and mountains regions** — GG-T1764 — MS-104. As a player, the swamp and mountain regions from the
  owner's maps join the map with their nodes and roadsigns. Tasks: GG-T1765, T1766.
- **S12.1.2 The remaining regions** — GG-T1767 — MS-104. As a player, every remaining region is on the map once the
  owner supplies its painting. Task: GG-T1768.
#### F12.2 Battles for every region — GG-T2276 — MS-104
- **S12.2.1 More moors battles** — GG-T1714 — MS-104. About 50 more Tithe Moors library battles.
- **S12.2.2 New regions get battles** — GG-T2277 — MS-104. Each region's ambush, hunt and guardian nodes open battles
  built for it. Acceptance: given a new region, when I tap an ambush node, then a battle from that region's library starts.
#### F12.3 Hero side stories — GG-T1753 — MS-104
- **S12.3.1 Side-story engine** — GG-T1754 — MS-104. Side stories are quest chains started from a hero's node.
  Tasks: objective kinds GG-T1755, hero node event GG-T1756, retire the wits quiz GG-T1757.
- **S12.3.2 Every hero has a story** — GG-T1758 — MS-104. Tasks: GG-T1759, T1760, T1761, T1762.
#### F12.4 Polish and release 1.1 — GG-T2278 — MS-104
- **S12.4.1 Ship 1.1 on Google Play** — GG-T2279 — MS-104. The owner plays a fresh install and an upgraded 1.0 save
  and signs it off; docs are current.

### E13. iOS and cloud save — GG-T2280 — MS-105 (200; requires 1.1's closing feature GG-T2278)
#### F13.1 Apple App Store release — GG-T1482 — MS-105
- **S13.1.1 Xcode export passes processing** — GG-T1495 — MS-105. Tasks: GG-T1532, T1533, T479.
- **S13.1.2 App Store Connect and TestFlight** — GG-T1496 — MS-105. Owner tasks: GG-T1535..T1538.
- **S13.1.3 Review compliance and submission** — GG-T1498 — MS-105. Owner task: GG-T1539.
#### F13.2 Cloud save on both stores — GG-T500 — MS-105
The code is built (GG-T607 transfer code, GG-T608 Play Games, GG-T609 iCloud); what remains is setup and proof.
- **S13.2.1 Play Games setup** — GG-T1115 (owner). **S13.2.2 Play Games plugin** — GG-T1116. **S13.2.3 Android cloud
  check** — GG-T1117. **S13.2.4 iCloud App ID** — GG-T1127 (owner). **S13.2.5 iCloud Xcode check** — GG-T1128 (owner).
  **S13.2.6 iCloud phone check** — GG-T1129 (owner). All MS-105.
#### F13.3 Polish and release 1.2 — GG-T2281 — MS-105
- **S13.3.1 Ship 1.2 on both stores** — GG-T2282 — MS-105. One save carried between an iPhone and an Android phone.

### E14. The finished game — GG-T2283 — MS-106 (100; requires 1.2's closing feature GG-T2281)
#### F14.1 Duo supports — GG-T1280 — MS-106
- **S14.1.1 Duo support engine** — GG-T1310. **S14.1.2 Duo supports for the core cast** — GG-T1311. Both MS-106.
#### F14.2 The Commander in battle — GG-T1453 — MS-106
- **S14.2.1 The Commander gives advice** — GG-T1459 — MS-106. Task: GG-T1461.
- **S14.2.2 The Commander issues orders** — GG-T1464 — MS-106. Tasks: GG-T1465..T1468.
#### F14.3 The Enchantress returns — GG-T2284 — MS-106
- **S14.3.1 Enchanting in the game** — GG-T2285 — MS-106. `Features.Enchanter` on, balanced and taught once.
#### F14.4 Cosmetics and season pass — GG-T1452 — MS-106
- **S14.4.1 Cosmetics** — GG-T1454 — MS-106 (catalogue built: GG-T1456). Task: GG-T1458.
- **S14.4.2 Season pass** — GG-T1460 — MS-106. Tasks: GG-T1462, T1463. Never sells power.
#### F14.5 Polish and release 1.3 — GG-T2286 — MS-106
- **S14.5.1 Ship the finished game** — GG-T2287 — MS-106. The owner plays from a fresh install to the ending and New
  Game+, and 1.3 is live on both stores.

### Filed after this spec was written (MAT-T478)
Open tickets filed after the last spec pass, listed under their parent until the spec tree is rendered from the plan (M.TIX-T535).
- Under **GG-T1495** Xcode export passes processing
  - GG-T1533 (task) iOS icon set and launch screen
  - GG-T479 (task) iOS build pipeline
- Under **GG-T1460** Season pass
  - GG-T1463 (task) Season pass screen
- Under **GG-T2005** Battles on the road
  - GG-T1713 (task) Moors battles batch 1
- Under **GG-T2003** The map you travel on
  - GG-T1724 (task) Map tiles and edge fog
  - GG-T1725 (task) Map nodes and labels
  - GG-T1726 (task) Party markers
  - GG-T1729 (task) Map clouds weather grade
  - GG-T1731 (task) Location card
  - GG-T1739 (task) Nav Campaign opens map
- Under **GG-T1758** Side story content
  - GG-T1760 (task) Street side stories
  - GG-T1761 (task) Lantern side stories
- Under **GG-T1758** Side story content
  - GG-T1762 (task) Fendark Wild Ember side stories
- Under **GG-T1764** Swamp and mountains regions
  - GG-T1766 (task) Mountains region
- Under **GG-T2003** The map you travel on
  - GG-T2053 (task) Map markers and legend
- Under **GG-T2007** Quests and bounties on the map
  - GG-T2057 (task) Slice quest and bounty content
- Under **GG-T2008** Heal, craft, repair, equip in the loop
  - GG-T2059 (task) Crafting on slice pacing
  - GG-T2060 (task) Repairing in the slice
- Under **GG-T2009** A boss and an ending
  - GG-T2064 (task) Slice balance by calculation
- Under **GG-T2010** Prologue story and script
  - GG-T2068 (task) OWNER: publish prologue texts
- Under **GG-T2013** Menu screens in the system
  - GG-T2086 (task) Heroes on the system
  - GG-T2088 (task) Journal screens on the system
  - GG-T2093 (task) World map HUD on the system
- Under **GG-T2017** Every screen fits every shape
  - GG-T2099 (task) Fit on every Galaxy shape
- Under **GG-T2017** Every screen fits every shape
  - GG-T2100 (task) Fit on the foldables
- Under **GG-T2018** Performance on the targets
  - GG-T2104 (task) Texture memory ceiling
  - GG-T2105 (task) OWNER: on-phone perf check
- Under **GG-T2131** 
  - GG-T2137 (task) Prologue place cards: Name and Lore (place: description texts via prose_text.py 
- Under **GG-T2016** Perfect labels and icons
  - GG-T2150 (task) uiaudit overlay states: capture dialogue box, coach card, Inspect card, confirm 
- Under **GG-T2084** Front door on the system
  - GG-T2168 (task) Front door uiaudit capture on iphone15pro (then galaxys25): python tools/uiaudit
- Under **GG-T2256** The repo moves
  - GG-T2259 (task) Local folder renames
  - GG-T2260 (task) Tickets registration moves
- Under **GG-T2261** Other repos follow the move
  - GG-T2263 (task) Workspace root follows the move

## 5. Non-functional requirements
- **Platforms:** Android (Google Play, AAB) first; iOS at MS-105. Windows and WebGL are development builds only.
- **Devices:** 2023 hardware and newer (iPhone 15 and later, Galaxy S21 and later, Z Flip and Fold): every shape from
  19.5:9 to 23:9 passes uiaudit (GG-T2116, docs/DEVICES).
- **Performance:** the BIBLE §30 budget on target phones; one region of map tiles resident; backdrops unload.
- **Determinism:** Core and Meta have no UnityEngine reference and replay exactly from a seed (GG-LAW-9).
- **Data:** content is JSON validated at load; every story string comes from Prose; saves migrate forward.
- **Privacy and money:** no tracking; crash reports only with consent; paid random items follow region rules, age
  bands and spend limits; odds are disclosed.
- **Accessibility:** play without dragging or a clock, colorblind options, reduced motion, 44 pt targets.
- **Verification:** build-only during work; one RC stability check per release.

## 6. Interfaces and dependencies
- **Prose** (`127.0.0.1:5900`, universe `gridgame`): narrative source; drafts pushed by agents, published by the owner.
- **Convergence.Studio**: art, audio and content tools that write into this repo.
- Platform repos, by concern ([docs/ECOSYSTEM.md](../../docs/ECOSYSTEM.md)): **engine kit** Unity.Shared (profiles,
  session mute); **media** MindAttic.Media.Capture (recording); **logging and telemetry** MindAttic.Telemetry (crash
  reports, M.TELE-T30); **shipping** MindAttic.Deploy and the shared run menu (`run.ps1` to `<Release folder>`, GG-T1163
  requires MAT-T273/T289); **automation drivers** Auto.GamePlay and Android.Emulator.Suite (device runs); **agent
  standard** MindAttic.Agency (rules, brochure); **the plan** MindAttic.Tickets. **UI controls**: MindAttic.Components
  owns shared controls and has a Unity package (M.COMP-T287); Convergence's design system (F9.1) is the game's own look
  and has not been checked against that package (open question for the owner, MAT-T471).
- **Google Play Console / Play Games Services**, later **App Store Connect / iCloud**: distribution and cloud save.

## 7. Release sequence
1. **MS-27 — Convergence 1.0 on Google Play** (active, [RELEASE.md](RELEASE.md)): epics E9, E15, E5, E6, E7, E8, E11, in that order.
2. **MS-104 — Convergence 1.1: the whole world**: E12.
3. **MS-105 — Convergence 1.2: iOS and cloud save**: E13.
4. **MS-106 — Convergence 1.3: the finished game**: E14. When it is reached, the product is finished.

## 8. Change log
| Date | Change to scope | Ticket |
|---|---|---|
| 2026-11-30 | Specification written from README, BIBLE, RELEASE_SCOPE, the charter, the commit log and the ticket history. Travel on the map moved to the Never list (owner 2026-11-29). iOS, cloud save, Duo supports, the Commander in battle, the Enchantress and cosmetics, all deferred by the 2026-11-27 reset, placed in MS-105 and MS-106. | MAT-T361 |
| 2026-11-30 | MAT-T462 single-source pass: 8 renamed (E9 to an outcome, E6, E8, E11, the moors map, cool-and-frugal, crash reporting, its task), 2 buckets dissolved (E10 Convergence identity, an epic inside an epic; E9's mixed slice split into The Tithe Moors end to end and the new E15 Finished look and sound on every phone GG-T2343), 7 requires added (1 cross-repo: GG-T1546 requires Telemetry M.TELE-T30; 3 cross-milestone), 1 platform re-point (crash reporting through MindAttic.Telemetry); GG-T1484 closed as built; priorities re-stamped 1000 to 400 for MS-27 | MAT-T471 |
| 2026-11-30 | MAT-T478 spec drift repaired: 12 open tickets filed after the spec listed in section 4 | MAT-T478 |
| 2026-12-09 | Caravan travel, settlements with bulletin boards and fog of war moved from the Never list into the product (owner 2026-12-09, epic GG-T2481); the world clock, day/night, weather, the danger pulse and roaming threats stay out. Milestone to be named. | GG-T2485 |
