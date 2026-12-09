# Review guidelines and Play policy audit (GG-T1534)

The App Store Review Guidelines and the Google Play policies that touch this game, walked item by item against `main`
on 2026-12-07, after the Summon/monetization slice of GG-T1289 landed (banners and multi-pull GG-T1424, LootBoxPolicy
GG-T1433, age band and spend limit GG-T1437, Delete all game data GG-T1544). One row per requirement: what it asks,
what the game does (file evidence, paths under `Assets/Convergence/` unless they start with `docs/`), the verdict and
the ticket for each gap. The store checklist this feeds is [StoreReadiness](StoreReadiness.md) (row I13, S2, S3);
GG-T1510 re-runs it before submission.

Verdicts: **pass**, **gap** (a ticket in GG-T1481 fixes it), **owner** (a decision or console entry only the owner can
make; its OWNER ticket is named), **n/a** (the rule does not apply to what the game does, and why).

Gaps found: 4 fix tickets (GG-T2446, GG-T2447, GG-T2448, GG-T2449) and 1 proposal (GG-T2450).

## How the game makes money (the facts every row relies on)

- **Currency.** Mana Shards (`mat_diamond`, `ShardText`), held in the account wallet (`Meta/AccountWallet.cs`), bought
  as consumable packs (`DiamondStore.Packs` through `Meta/StoreCatalog.cs` `StoreProduct.Of`) or exchanged for gold
  (`Meta/DiamondExchange.cs`). Every Shard price can be paid in gold.
- **Real-money products.** Shard packs and the starter pack (`starter_pack`: 300 Shards, 5 Summon Tickets, a frame;
  one per account; `Resources/Content/offers.json`), all consumables, sold through Unity IAP
  (`App/Services/UnityIapDiamondStore.cs`) in the Shard Store (`App/Screens/DiamondStoreScreen.cs`) and the Shop's
  offers (`App/Screens/ShopHubScreen.cs`). `StoreCatalog` also lists a season pass and three cosmetic bundles that no
  screen sells (see GG-T2447).
- **Paid random items.** Summon banner pulls x1 and x10 (`Meta/Gacha.cs`: Standard and featured banners, featured
  share 0.5), priced in Shards or Summon Tickets (`Meta/SummonTickets.cs`); the older single draw
  (`Meta/DiamondSummon.cs`, 100 Shards or one Ticket); the lucky craft at the Blacksmith (a higher Masterwork chance for
  Shards). No pity, no complete-set bonus, no ads, no rewarded video.
- **Minors.** The age band is asked once per wallet before the first real-money purchase; under-13 and teen bands get a
  default monthly limit, under-13 purchases pass a parental gate, and Settings > Spending limit changes the limit
  behind the gate (`Meta/AccountWallet.cs` `SpendLimits`, `DiamondStoreScreen.SpendGate`,
  `App/Screens/Settings/SettingsScreen.cs`).
- **Data.** No accounts, no server, no analytics or ads SDK. Saves stay on the device, optionally in Play Games Saved
  Games or iCloud key-value storage (`App/Services/PlayGamesCloudBackend.cs`, `ICloudCloudBackend.cs`), and in the
  player's own Transfer code. Crash logs stay on the device (`App/Services/CrashReporter.cs`).

## App Store Review Guidelines

| # | Guideline | Requirement | What the game does (evidence) | Verdict | Ticket |
|---|---|---|---|---|---|
| A-2.1-a | 2.1 App completeness | Final build, no placeholder content, no crashes, demo account or full access for review | Plays to the end offline with no login. Placeholders remain in what review sees: the owner markers in `docs/legal/*.md` (`[privacy contact email]`, `[support email]`), the legal URLs in `Meta/StoreLinks.cs` are not live yet (StoreReadiness S1), and the product prices are placeholders (`StoreCatalog`, GG-T1445) | owner | GG-T1541, GG-T1542, GG-T1445 |
| A-2.1-b | 2.1 In-app purchases complete and reviewable | Every IAP visible, working in the sandbox and submitted with the build | Packs and the starter pack are wired end to end (`UnityIapDiamondStore` pending → grant → confirm, `Meta/PurchaseLedger.cs` grants each transaction once); no sandbox purchase yet (StoreReadiness I7) | owner | GG-T471, GG-T1538 |
| A-2.3 | 2.3 Accurate metadata; 2.3.1 no hidden features | Screenshots and copy show the app as it is; no hidden or undocumented features | Screenshots predate the hub, front door and Summon slices (StoreReadiness I16, GG-T1522). **Hidden feature (fixed, GG-T2446):** tapping the version line seven times unlocked Settings > Developer (Give shards, Cheats, instant turns); store builds (`ConvergenceBuild.BuildAndroidRelease`, release `BuildIOS`) now compile with `CONVERGENCE_STORE`, where `DevOptions.Available` is false and nothing unlocks; only dev and sideload builds keep it | gap (screenshots) | GG-T1522 |
| A-3.1.1-a | 3.1.1 Digital goods through IAP | Unlocking content or currency uses in-app purchase; no external payment links | Every real-money product goes through Unity IAP / StoreKit (`UnityIapDiamondStore`); no web purchase, no link to an outside store | pass | - |
| A-3.1.1-b | 3.1.1 Loot-box odds before purchase | Apps offering loot boxes or other paid random items must disclose the odds before purchase | Summon screen: the odds line under each banner (`summon-odds`, `SummonScreen.RatesLine`), a **Rates** list with every hero's chance (`summon-odds-list`), and the pull confirm repeats the odds for x1 and x10 (`SummonScreen.cs` `Confirm.Show(... RatesLine ...)`); all read from `Gacha.Odds`, the list `Gacha.Roll` draws from. Single draw: `DiamondSummon.Odds` / `OddsLine` (GG-T503). Lucky craft: the Masterwork chance is shown before paying (`App/Screens/Camp/BlacksmithScreen.cs`). Pull history: `App/Screens/Summon/SummonHistoryScreen.cs` | pass | - |
| A-3.1.1-c | 3.1.1 Restore for non-consumables; currency never expires | A non-consumable or subscription needs a Restore Purchases path; bought currency must not expire | Everything 1.0 sells is consumable. `DiamondStoreScreen` shows **Restore purchases** on iOS (`store.CanRestore`, `UnityIapDiamondStore.Restore`), and Android re-fetches owned non-consumables at connect (`OnPurchasesFetched` → `DrainRestored`). Shards never expire. `UnityIapDiamondStore` registers only `StoreCatalog.OnSale` (the Shard packs and the `offers.json` products), so `season_pass_s1` and the three cosmetic bundles 1.0 does not sell are never registered, and the pass screen offers premium for Shards only (fixed, GG-T2447) | pass | GG-T2447 |
| A-3.1.1-d | 3.1.1 Prices from the store | Show the storefront's localized price, not a hard-coded one | Pack rows and offer cards show `store.PriceOf(...)` (`localizedPriceString`, `UnityIapDiamondStore.PriceOf`). The US list price (`StoreProduct.Price`) appears only before the store answers, and the rows are disabled until it connects (`open = store.Connected`) with a note that the store sets prices | pass | - |
| A-3.1.1-e | 3.1.1 No incentivised reviews; no paid features unlocked by rating | Rewards must not depend on rating or reviewing the app | No review prompt or rating reward in the code (no `RequestReview`, `ReviewManager` or rate-us flow) | pass | - |
| A-3.1.2 | 3.1.2 Subscriptions | Subscription rules | None sold; the season pass is not in 1.0 (GG-T1445) | n/a | - |
| A-4.2 | 4.2 Minimum functionality | More than a repackaged website or a thin app | A full native game built in code (`GameApp`); no web views | pass | - |
| A-4.8 | 4.8 Login services | An app using a third-party login must also offer an equivalent privacy-focused login (Sign in with Apple) | No login on iOS: cloud save is the iCloud key-value store with no sign-in (`ICloudCloudBackend.cs`); Play Games sign-in is Android-only (`PlayGamesCloudBackend.cs`). StoreReadiness I6 | n/a | - |
| A-5.1.1-p | 5.1.1(i) Privacy policy | A privacy policy linked in App Store Connect and inside the app | Settings > About: **Privacy policy**, **Terms of service**, **Support** (`SettingsScreen.cs`, `settings-privacy`, `App/Services/Legal.cs`, URLs in `Meta/StoreLinks.cs`); text in `docs/legal/privacy-policy.md`. Pages not public yet and owner markers unfilled | owner | GG-T1541, GG-T1542 |
| A-5.1.1-v | 5.1.1(v) Account and data deletion | Apps that support account creation must let users delete the account in the app | No accounts, so the account rule does not apply. Settings > Data > **Delete all game data** erases every profile, slot, setting, the account wallet and every slot's cloud copy after two confirms (`SettingsScreen.cs`, `GameApp.DeleteAllData`, `CloudSaves.DeleteAll`; BIBLE §15.4). The privacy policy still says in-game deletion leaves cloud copies and does not name this row | gap | GG-T2448 |
| A-5.1.1-m | 5.1.1 Data minimisation, permissions | Ask only for data and permissions the app needs | No camera, microphone, location, contacts or photos; no tracking SDK (StoreReadiness I5); the privacy manifest is still missing (StoreReadiness I9) | gap (tracked) | GG-T1532 |
| A-5.1.2 | 5.1.2 Data use and sharing | No sharing with third parties without consent; ATT for tracking | Nothing leaves the device except the player's own cloud save (Apple's iCloud) and the store's purchase records; no analytics, ads or crash service (`CrashReporter` writes on the device only); `GameTelemetry` is a no-op outside telemetry builds (`App/Services/GameTelemetry.cs`). App Privacy labels: `docs/legal/app-privacy-labels.md` | pass | GG-T1545 (if a crash service is added, revisit) |
| A-5.1.4 | 5.1.4 Kids | Kids category rules | Not in the Kids category (recommended in `docs/legal/age-ratings.md`) | owner | GG-T1541 |

## Google Play policies

| # | Policy | Requirement | What the game does (evidence) | Verdict | Ticket |
|---|---|---|---|---|---|
| G-PAY-a | Payments | Digital goods and in-app currency through Google Play Billing | Unity IAP 5.4.4 drives Play Billing (`Packages/manifest.json`, `UnityIapDiamondStore`); no other payment method. The bundled Play Billing Library version is still to be confirmed against Play's minimum | gap (tracked) | GG-T1517 |
| G-PAY-b | Payments: loot boxes | Odds of randomised items bought with money or paid currency disclosed before purchase | As A-3.1.1-b: banner odds line, Rates list and pull confirm (`SummonScreen.cs`), single-draw `DiamondSummon.OddsLine`, the lucky craft's chance at the Blacksmith | pass | - |
| G-PAY-c | Payments: pending and refunded purchases | Grant only once; handle pending (deferred) purchases | Pending orders wait for the store (`UnityIapDiamondStore` `OnPurchasePending`, `Pending` answers); each transaction id is granted once and refunds are recorded (`PurchaseLedger`, `StoreCatalog.Bought` excludes refunded) | pass | - |
| G-UD-a | User Data: privacy policy | A privacy policy in Play Console and in the app, matching the Data safety form | In-app link as A-5.1.1-p; Data safety answers in `docs/legal/play-data-safety.md`; pages not public yet | owner | GG-T1541, GG-T1542, GG-T1529 |
| G-UD-b | User Data: data deletion | Apps that let users create an account must offer account deletion in the app and on the web; the Data safety form asks whether users can request deletion | No accounts. In-game erase as A-5.1.1-v covers local and Saved Games copies; `docs/legal/play-data-safety.md` still recommends answering "No" to the deletion question | gap | GG-T2448 |
| G-UD-c | User Data: permissions | Only permissions the core function needs | `INTERNET`, `ACCESS_NETWORK_STATE`, `BILLING` and AndroidX's unexported-receiver permission; `tools/check_aab.py` fails a bundle asking for more (`docs/legal/play-data-safety.md` Permissions row) | pass | - |
| G-FAM | Families | Apps targeting children follow the Families policy (certified SDKs, no personalised ads, data limits) | Recommended target 13+, not opted into Families (`docs/legal/age-ratings.md`). The game does ask an age band with an "Under 13" option before purchases (`AgeBand.Under13`) and gates their spending; that is consistent with a general audience that may include children, but the declared target audience and the privacy policy's "not directed at children under 13" must agree with it | owner | GG-T1541, GG-T1529 |
| G-DB-a | Deceptive Behavior | No hidden or misleading functionality; the app does what the listing says | The hidden Developer section (A-2.3) is compiled out of store builds (GG-T2446). Listing copy and screenshots are refreshed by GG-T1522 / GG-T1523 | pass | GG-T2446 |
| G-DB-b | Deceptive Behavior: purchases deliver what they say | A purchase grants what it is sold as | Packs and the starter pack grant their listed contents (`AccountWallets.Grant`, `Offers.ClaimOnGrant`); products 1.0 does not sell (the season pass, the cosmetic bundles) are never registered with the store (A-3.1.1-c, GG-T2447) | pass | GG-T2447 |
| G-DB-c | Deceptive Behavior: no fake urgency or system UI | No fake countdowns, fake system dialogs or misleading prompts | Offers end only at a content-set `EndUtc` (`Meta/Offers.cs`; the starter pack has none); paid waits are short real jobs (`Meta/Paywall.cs`); every dialog is the game's own `Confirm` | pass | - |
| G-DNA | Device and Network Abuse | No downloading executable code outside Play, no interference with other apps or the device, no abusive background work | No code download or asset hot-loading from a server; no background services; the automation HTTP server binds to 127.0.0.1 and is compiled only into development and editor builds (`App/Automation/AutomationServer.cs` `#if DEVELOPMENT_BUILD \|\| UNITY_EDITOR`); telemetry writes only in telemetry builds | pass | - |
| G-IARC | Content rating | Accurate questionnaire, including randomised paid items | Answers in `docs/legal/age-ratings.md`, which predate the banner pulls, bought Summon Tickets and the parental gate | gap | GG-T2449 |

## Summon slice checks (from the ticket)

| Check | Result |
|---|---|
| Odds shown before every paid random item | Yes for banner pulls (x1, x10), the single draw and the lucky craft; the confirm repeats them (A-3.1.1-b). Pulls paid wholly in earned Tickets show the same odds |
| Prices from the store, not hard-coded | Yes once the store connects; the US list price shows only while it is connecting and buying is disabled then (A-3.1.1-d) |
| Consumables only, or Restore Purchases | Everything sold is consumable; Restore exists on iOS anyway; catalogue entries for unsold non-consumables to be dropped from registration (GG-T2447) |
| No incentivised reviews | None (A-3.1.1-e) |
| Paid random items off where the law bars them | `Meta/LootBoxPolicy.cs`: Belgium and the Netherlands by default; a pull paid wholly in earned Tickets stays allowed; the country comes from the store (`App/Services/StorefrontCountry.cs`). On iOS the device region stands in until StoreKit connects (GG-T2450) |

## Age rating re-check (docs/legal/age-ratings.md)

- The IARC "randomised items" answer (Yes) and Apple's loot-box answer (Yes) still hold, but the description covers only
  the 100-Shard single draw and the lucky craft. Banner pulls x1/x10, Summon Tickets sold in the starter pack and the
  country block need adding (GG-T2449).
- Apple's "In-App Controls" is answered "Not applicable"; the game now has a parental gate and a spending limit, so the
  answer changes (GG-T2449).
- Apple's age-rating form changed in 2025 (bands 4+, 9+, 13+, 16+ and 18+, and new questions on in-app controls,
  capabilities such as messaging and user content, and age assurance). The answers must be re-walked in App Store
  Connect at submission; nothing in the game (no chat, no user content, no web access, no ads) should move it above 9+
  (GG-T2449, entered by the owner in GG-T1539).
- Australia classifies games with in-game purchases linked to random items as M (from 22 September 2024); the IARC
  outcome note should say so (GG-T2449).

## Country rules for paid random items (for O_D2)

For the owner and counsel (GG-T1439 decides the final list; GG-T1552 decides launch countries). `LootBoxPolicy.Blocked`
holds the list and can grow without a code change elsewhere.

| Country | Rule | Suggested handling |
|---|---|---|
| Belgium | The Gaming Commission treats paid loot boxes as illegal gambling | Blocked (default) |
| Netherlands | Blocked by default since earlier court rulings; the Council of State overturned the 2020 ruling in 2022, so paid loot boxes are not currently barred | Blocked by default (conservative); counsel may lift it |
| Brazil | The 2025 digital child-protection statute (ECA Digital, Law 15.211/2025) bars loot boxes in games aimed at or likely accessed by children and adolescents | Block, or block for under-18 bands, unless counsel says a 13+ general-audience game is outside it |
| China | Odds and per-draw results must be published, plus game licensing (ISBN) | Do not launch there |
| South Korea | Odds disclosure is mandatory by law (from March 2024), with stricter display rules and penalties | Allowed: odds are shown; counsel to confirm the display (per item, in-game) meets the law |
| Japan | Kompu gacha (complete-a-set prizes) is barred | Allowed: no complete-set rewards exist |
| Australia | No ban; classification M for paid random items (see above) | Allowed; reflect in the rating |

## App Review notes (O_B5)

Paste into App Store Connect > App Review Information > Notes and Play Console > App access ("All functionality is
available without special access"):

> No login is needed. The game plays offline from the first launch.
>
> Fastest path to the Summon and the Shard store: start a new game from the Title screen and play through the short
> opening; from the Camp hub, open **Summon** to see the banners, the odds line under each banner and the **Rates**
> list (the odds are repeated on the confirm before every paid pull), and open the **Shop** for the Shard Store and the
> starter pack offer. The starter offer appears after the fifth campaign stage.
>
> Purchases use the store's sandbox test account. Before the first purchase the game asks the player's age band;
> choosing "Under 13" adds a parental gate (a multiplication question) and a monthly spending limit, which Settings >
> Spending limit changes.
>
> Paid random items (Summon pulls and the lucky craft) are not sold where the storefront country bars them (Belgium,
> the Netherlands); there, pulls take only Summon Tickets earned in play.
>
> Data: Settings > Data > Delete all game data erases every save, setting and purchased item on the device and in the
> player's iCloud or Play Games cloud copy. The privacy policy, terms and support links are under Settings > About.

The note must be re-checked against the build that is submitted (paths and the starter offer's stage, `ShowsAfter` in
`Resources/Content/offers.json`), and the hidden Developer section must be gone from it (GG-T2446).
