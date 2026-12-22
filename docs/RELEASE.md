---
layer: release
status: living
---
# Convergence.Game — Release charter

> The one finish line this repo is working toward. Every open ticket in this repo sits under one of the epics
> below, and every epic is part of the milestone. Work that does not fit is out of scope until this milestone is
> reached (owner, 2026-11-27, MAT-T319).

## 1. What this is
A portrait-mobile tactics RPG (Terra Battle pincers on a Grandia II-style timeline, plus an FF-style Camp) for phone
players, built in Unity 7000 (7000.0.0b1) on a deterministic, engine-free battle core.

## 2. The milestone: Convergence 1.0 on Google Play {#milestone}
- **Milestone:** MS-27, "Convergence.Game 1.0 on Google Play"
- **Published means:** a signed Android App Bundle released to production on Google Play (staged rollout), found and
  installed from the Play Store.
- **The natural stopping point:** a new player installs the game, meets the MindAttic splash, creates their
  Commander, learns the board in five short drills, and plays the whole campaign to the ending through one coherent
  hub: the Commander story and regional lore told in crawls and beats, heroes met in scenes and bound by Trust and
  cohesion, abilities arriving steadily, heroes summoned on fair, disclosed terms, every screen on one kit, with
  complete audio and art, a lawful store and privacy story, and a build that survives a long session on a phone.
  The owner's own words: *"a polished, releasable game once the story has been established ... refine and balance
  everything that exists, cut or at least disable that which doesn't"* (RELEASE_SCOPE, GG-T392), extended by the
  owner's 2026-11-27 launch slices (GG-T1256).

This charter promotes and links the existing release docs rather than repeating them:
- [RELEASE_SCOPE.md](RELEASE_SCOPE.md): the core loop, what is kept, hidden (`Meta/Features.cs`) or cut, and the
  balance record (the postgame XP wall, decided 5b).
- [RELEASE_CHECKLIST.md](RELEASE_CHECKLIST.md): the release-candidate gates, the owner-only steps and the run order.
- [release/StoreReadiness.md](release/StoreReadiness.md): the store readiness list (GG-T1509).
- [release/ReviewCompliance.md](release/ReviewCompliance.md): the App Store Review Guidelines and Google Play policy
  audit, country rules for paid random items and the App Review notes (GG-T1534).
- [RELEASE_BUILD.md](RELEASE_BUILD.md), [STORE_LISTING.md](STORE_LISTING.md), [legal/](legal/).

## 3. Done when (acceptance checks)
Each line is also a `tickets milestone check`.
1. build — `pwsh tools/build.ps1 -Platform Android -Product <P>` writes `Build/AndroidRelease/<P>.aab`
   (`Prologue.aab`, `FallOfSomnolith.aab`) with zero `error CS` (RELEASE_CHECKLIST gates 1-2).
2. harness — the release stability check, run once on the release candidate, records no crash, hang or memory drift
   in `docs/EndlessStability.md` (GG-T1569 writes it; the file does not exist yet).
3. exists — `docs/release/StoreReadiness.md` has every Google Play row done or accepted by the owner.
4. signoff — the owner installs the production build from Google Play and plays a fresh install from the splash
   through the drills into the campaign.

## 4. Epics, in priority order
| Priority | Epic (ticket) | What it delivers | Features |
|---|---|---|---|
| 1000 | GG-T1941 The Tithe Moors, end to end | The moors region on the decorative map with its battles, quests, bounties, healing, drops, repair, a boss and an ending, winnable start to finish | GG-T1987 The moors on the world map (1090), GG-T1988 The whole loop, abbreviated (1080) |
| 900 | GG-T2343 Finished look and sound on every phone | One look on every screen, fitting every target phone, cool and frugal, the owner's art, music and sound | GG-T1986 Design system (990), GG-T1990 Every screen in the system (980), GG-T1991 Fits and runs well on every target phone (970), GG-T1568 Audio and art complete (950); built: GG-T1984, GG-T1484 |
| 800 | GG-T1258 Front door and onboarding | A new player welcomed and taught, ending in a scripted prologue | GG-T1316 Studio splash and legal (890), GG-T1989 Scripted prologue (880) |
| 700 | GG-T1270 The story told | The Commander, the lore and the convergence carried by crawls and the war council | GG-T1474 Crawls and the story arc (790), GG-T2207 War council of advisors (780), GG-T2232 Advisor full portraits (770) |
| 600 | GG-T1257 Forming the team: Trust and cohesion | Heroes met in scenes and bound by Trust and cohesion | GG-T1259 Bonds foundation (690), GG-T1265 Core cast bond content (680) |
| 500 | GG-T1289 A fair caravan hub | One hub, steady abilities, a fair Summon and Shop, one vendor menu | GG-T1410 Roster acquisition and Summon (590), GG-T1441 Shop and offers (580), GG-T2219 Vendor menu and tile dialogue (570) |
| 400 | GG-T1476 Convergence 1.0 on Google Play | Released under its own name, live on Google Play and accepted on target phones | GG-T1479 Release pipeline and versioning (490), GG-T2255 Released under the Convergence name (480), GG-T1483 Privacy, legal and player data (470), GG-T1481 Google Play release (460), GG-T1569 Release stability check at RC (450), GG-T1992 Polish and release 1.0: complete-product acceptance (440) |

## 5. Out of scope (not before this milestone)
The whole product, including what comes after this milestone, is in [SPEC.md](SPEC.md); permanent rejections are its
§2.2 **Never in the product** list (a world clock on the map, turn-mode experiments, soaks and the nightly, taming,
gambits, monster meat, the dialogue graph page, the trailer). Deferred here, planned in later milestones:
- **The caravan route and the free party** (epic GG-T2481, owner 2026-12-09): retired. The stage list and the region
  travel road (BIBLE §34, §34.10) replace it (GG-T2597, GG-T2661); nothing waits for a milestone.
- **The rest of the world** (more regions, battles for every region, hero side stories): MS-104, Convergence 1.1.
- **iOS and the App Store, cloud save** (GG-T1482, GG-T500): MS-105, Convergence 1.2.
- **Duo supports** (GG-T1280), **the Commander in battle** (GG-T1453), **the Enchantress** (switch stays off until
  then), **cosmetics and the season pass** (GG-T1452): MS-106, Convergence 1.3, the finished game.
- The bond night balance run (GG-T1281, T1312): replaced by the one RC check, GG-T1569.

## 6. Current verified state
- Core loop playable end to end: run 8 finished the main campaign through the real UI, 24/24 main stages first try
  (RELEASE_SCOPE, GG-T448/GG-T452); the postgame XP wall answered with catch-up XP (GG-T474, 5b).
- Release gates in place: Windows and Android release builds (`tools/build.ps1`), release scope switches
  (`Meta/Features.cs`), debug-option opt-in (GG-T566), crash reporter (GG-T484), release lint (`tools/release_lint.py`).
- Front-door design page (`docs/design/front-door/`, GG-T1314, `3f106fec`), tutorial drills design (GG-T1315,
  `4202c771`), hub navigation design (GG-T1328, `ba7e10d9`), bonds design BIBLE 25.20 (GG-T1290, `5f3a804a`),
  Commander canon (GG-T1305, `2ff60201`), summon design (GG-T1413, `a240235a`), monetization page (GG-T1444,
  `d44e8e38`), StoreReadiness list (GG-T1509, `38183a80`), `tools/play_upload.py` (`82de2cf5`),
  `tools/check_aab.py` (`05a1d5f6`).
- Scoped texture loading (GG-T1202..T1207, `0e4f1b0d`, `2c99f3b5`).

## 7. Decision record
- 2026-11-27 — charter drafted from README, BIBLE, RELEASE_SCOPE, RELEASE_CHECKLIST, the GG-T1256 launch slices
  and the open tickets; Legion vote: Approve, 7 of 9 (plurality quorum reached, 9 of 9 answered); dissent: two voters wanted iOS/App Store kept in 1.0 (and one the Commander battle role); kept out, since iOS needs a Mac and the battle-role spec stays in scope.
- 2026-11-27 — GridGame.Nightly: Legion "Off" (8 of 9 voters answered, all Off): it stays disabled; tests and soaks
  run on an owner /test and once at the release candidate.
- 2026-11-30 — MAT-T360 consolidation (MAT-T361): 220 open → done 2, superseded 30 (the travel-based overworld epic
  GG-T1652 against the owner's 2026-11-29 decorative-map ruling, the drills phone run, profiling and texture tasks
  folded into GG-T2018/T2104, a duplicate owner-details task), wont-do 2, kept 186; GG-T1941 put on MS-27; planned
  milestones MS-104/105/106 filed from deferred work (about 40 tickets reopened, 47 built stories filed closed); spec:
  built 34 + 14 built features in MS-27 epics, MS-27 36 open stories, MS-104/105/106 21 stories. See SPEC.md.
- Triage: 369 open → done 6, duplicate 2, wont-do 85 (incl. emptied containers merged into the kept features), kept 228 (plus this job ticket); 47 more were closed by other sessions landing their work during the triage. New: features GG-T1568 Audio and art complete and GG-T1569 Release stability check, task GG-T1570 (run the RC check once); GG-T596 reworded as the RC balance tune.
- 2026-11-30 — MAT-T462 source-to-sea pass (MAT-T471): the slice epic became an outcome (The Tithe Moors, end to end), its look-and-phone features moved to the new epic GG-T2343, the prologue joined Front door, the nested epic GG-T2198 was dissolved into E6, E8 and E11, and MS-27 was re-ranked 1000 to 400.
