# Products: Convergence: Prologue and Convergence: Fall of Somnolith

Status: **Decided**, GG-T3077 (story GG-T3053, GG-T3057). Owner 2026-12-15: two products from one engine and one
codebase, a free **Convergence: Prologue** and a paid **Convergence: Fall of Somnolith** at **$4.99 up front**, with no
microtransactions turned on in either (memory: two products, no IAP). Owner delegates design calls: every row below says
why. The data file that carries these values is GG-T3078 (`Resources/Content/products.json`, `Product.Current`); the
build commands and Play Console steps per product are GG-T3082 (RELEASE_BUILD.md); the player-facing rename from
"Descent of Somnolith" across docs, store and legal pages is GG-T3065. This page is the one place the per-product values
are decided; those tickets copy from it.

## 1. The two products

| Field | Prologue | Fall of Somnolith (full game) | Why |
|---|---|---|---|
| Product id (data) | `prologue` | `fall-of-somnolith` | Plain kebab-case ids like the rest of `Resources/Content`; never shown to players. |
| Display name (store, title, credits, About) | **Convergence: Prologue** (21 chars) | **Convergence: Fall of Somnolith** (30 chars) | Series name first, so both list together in a store search; both fit the 30-character Play and App Store name limit, the full title exactly. "Prologue", not "Demo", "Lite" or "Trial" (Apple 2.2, section 3). |
| Price | Free | **$4.99**, paid up front | Owner decision. Paid up front is the only model with no in-app purchase at all: no billing permission, no unlock, no restore flow. |
| Android package | `com.mindattic.convergence.prologue` | `com.mindattic.convergence` (kept) | The full game keeps the id already in the code (`ConvergenceBuild.AndroidPackage`, `Demo.StoreUrl`), the tools (`adb` paths in AGENTS.md and RELEASE_BUILD.md), the legal pages and the Play Games / iCloud cloud-save setup (GG-T608, GG-T609); nothing is uploaded yet, but every one of those would have to move. The Prologue takes the suffix: same family, sorts next to it, and a package id is permanent once uploaded, so the free product gets the new one. |
| iOS bundle id | `com.mindattic.convergence.prologue` | `com.mindattic.convergence` (kept) | Same as the Android id, as today (`ConvergenceBuild.IosBundleId` = `AndroidPackage`): one id per product to remember, and the App Store Connect record and the iCloud capability (RELEASE_BUILD.md "Cloud save: iCloud") already name the full game's. |
| Launcher label (Android `app_name`, iOS `CFBundleDisplayName`) | **Prologue** | **Convergence** (unchanged) | A home screen shows about 12 characters; "Convergence Prologue" would cut to "Convergence..." and read the same as the full game beside it. "Prologue" is whole on every launcher, and the icon (the Convergence art with a Prologue band) names the series. The full game keeps today's label. |
| Unity `productName` | `Convergence Prologue` | `Convergence` (unchanged) | No colon: Windows forbids one in folder names (RELEASE_BUILD.md "Product name"). It names the window title and `CFBundleName`. |
| Windows data folder (`persistentDataPath`) | `%USERPROFILE%\AppData\LocalLow\MindAttic\Convergence Prologue` | `...\LocalLow\MindAttic\Convergence` (unchanged) | Separate folders, so the Prologue's throwaway preset saves never show up in the full game's profile list, uninstalling one never touches the other, and both can be installed at once. The full game keeps its folder, so `tools/import_feedback.py`, Telemetry and the registry key stay as they are. On Android and iOS the folder already follows the package / bundle id. |
| Storyline | `cdos-demo` | `cdos` | The data ids stay as they are (GG-T3065: ids and Prose keys never rename); `Demo.StorylineId` already names `cdos-demo`. |
| Store link shown in the product | Fall of Somnolith's own page per platform (section 2) | none | The Prologue's buy page (DEMO.md 5) opens the platform's own store page for the full game; the full game sells nothing, so it links nowhere. |
| `Monetized` | **false** | **false** | Read by GG-T3055's per-product switch: Diamonds, IAP, season pass, offers and paywalls stay in the code but are hidden and never granted, and the store build carries no billing permission. Owner 2026-12-15: monetization is on the back burner, kept, never deleted (memory: two products, no IAP). A field per product, not one global flag, so a later product can turn it on without touching these two. |

## 2. The store link from the Prologue

| Platform | Link (the buy page's one button) | Why |
|---|---|---|
| Android | `https://play.google.com/store/apps/details?id=com.mindattic.convergence` | Already in `Demo.StoreUrl`; Play opens it in the Play Store app. |
| iOS | `https://apps.apple.com/app/id<App Store id of Fall of Somnolith>` | Apple's numeric app id exists only once the App Store Connect record is made (RELEASE_BUILD.md, GG-T1127); until then the link is null and the buy page hides its button, as it does today. |
| Steam (PC) | `https://store.steampowered.com/app/<Steam app id>` | Same rule: null until the listing is live. |

One link per platform, always the platform's own store, never a web checkout: Apple and Google both require the
platform's own purchase flow for digital goods, and a store page is the one link a player already trusts.

## 3. Apple guideline 2.2 and why the Prologue is its own complete game

Apple's App Review Guideline **2.2** says demos, betas and trial versions do not belong on the App Store as apps
(TestFlight is for betas), and 3.1.1's answer for trials is a free app with an in-app unlock. A free app that exists only
to sell another app is the case review rejects.

The Prologue is built so it is not that case:
- **It is a complete story of its own**: a parallel story in the last year before the waking, with its own cast, six
  lands, a beginning and an ending (DEMO.md 1-3), not the full game's opening cut short.
- **Its name and listing never say demo, trial or lite**: "Convergence: Prologue", described as a standalone prequel.
  The store copy (GG-T3065) follows this.
- **It never locks content it shows**: nothing in the Prologue is greyed out behind the purchase; the buy page is a
  closing page after the last chapter and from the title, never a wall mid-play (DEMO.md 5).

*Fallback if App Review still rejects it:* ship only Fall of Somnolith on iOS and keep the Prologue on Google Play and
Steam (Steam lists demos as their own apps by design, and Play has no such rule). The one-app free-trial-plus-unlock
route (3.1.1) is **not** the fallback without the owner's say-so, because it is an in-app purchase.

*Why this is acceptable:* the risk lands on one platform's free product only; the paid game, which is what earns, ships
on every store either way.

## 4. The Pioneer Pack across two apps

Finishing the Prologue earns the Pioneer Pack in the full game (DEMO.md 7.5, STORYLINES.md 5): `PioneerPack.RecordDemoCompleted`
sets `AccountWallet.DemoCompletedUtc` and `PioneerPack.Due` and `Claim` grant it once on a full-game launch. With two apps the two
installs cannot read each other's storage, so the flag travels through the cloud-save layer the game already has
(`CloudSaves`, BIBLE 15.2), under the player's store login (the wallet is per login, `AccountWalletStore.KeyOf`):

- **Android: one Play Games Services project, both apps linked.** The full game's Play Games Services project
  (RELEASE_BUILD.md "Cloud save: Play Games Saved Games", GG-T608) gets the Prologue as a second linked Android app (its
  own OAuth credential for `com.mindattic.convergence.prologue` and its signing key's SHA-1). Saved games belong to the
  Play Games project, not the package, so a snapshot the Prologue writes is readable by the full game under the same
  Google account. *Why:* it reuses the setup already planned for the full game; a second project would give the two
  apps separate, unreadable saved games.
- **iOS: one shared iCloud key-value store.** Both apps' `com.apple.developer.ubiquity-kvstore-identifier` entitlement
  is set to the full game's, `$(TeamIdentifierPrefix)com.mindattic.convergence` (Apple allows apps of one team to share
  a key-value store this way; `Editor/ICloudEntitlements` writes the entitlement). *Why:* the game already uses the
  key-value store (no CloudKit, no container id to register), so sharing it is one entitlement value, not a new service.
- **Windows / Steam: the sibling folder.** The full game also looks, read-only, in
  `LocalLow\MindAttic\Convergence Prologue` for a wallet with `DemoCompletedUtc` set. Built (GG-T3726): at launch
  `GameApp.CarryPrologueOver` reads `Profiles\.account` there and marks the pack due in its own wallet, once. *Why:* same user, same machine,
  no cloud round trip; Steam demos are separate app ids by design, so the folder is the only link they need.

Only the completion flag crosses over: no heroes, gear or saves (presets; DEMO.md 7.5). A player who finishes the
Prologue signed out of Play Games or iCloud gets the pack on Windows only, or not at all on mobile; *why that is
acceptable:* the pack is a thank-you of potions, a few materials, a Camp Kit and a frame, never progress the full game
needs.

**What the owner must set up before the phones can do it** (the code that sends the flag through the cloud waits for it):

| Platform | Owner step | Ticket |
|---|---|---|
| Android | In Play Console, one Play Games Services project on Fall of Somnolith with Saved Games on; link the Prologue to that same project with its own OAuth credential (`com.mindattic.convergence.prologue` and its app signing SHA-1). Send an agent the 12-digit application id. | GG-T1115 |
| iOS | In the Apple developer account, register both app ids under one team and tick **iCloud** (key-value storage) on both. Nothing to send: the shared store's name comes from the team. | GG-T1127 |

An agent then writes the completion flag to the shared store when the Prologue ends, reads it in the full game, and gives
the Prologue's Xcode export the full game's key-value identifier.
