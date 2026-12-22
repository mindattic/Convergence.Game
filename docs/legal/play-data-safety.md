# Convergence: Google Play Data safety answers

> **DRAFT for the owner's review (GG-T472, 2026-11-20; refreshed GG-T1540, 2026-11-27).** The answers to enter in Play Console > App content > Data
> safety, based on what the release build does at the commit that adds this file. Google holds the developer
> responsible for SDK behaviour too: before submitting, confirm the Unity IAP item below against the project's Unity
> Dashboard Developer Data settings and Unity's own Data safety guidance for the IAP package version in
> `Packages/manifest.json` (com.unity.purchasing 5.4.4).

> **Amended 2026-12-17 (GG-T3085):** this document covers both apps: **Convergence: Fall of Somnolith** (the full game,
> US$4.99 up front, Android package and iOS bundle id `com.mindattic.convergence`) and **Convergence: Prologue** (the
> free demo, `com.mindattic.convergence.prologue`). Both are built from the same code and do the same things with data.
> In-app purchases are switched off in both at launch (GG-T3055): the Mana Shard and purchase passages describe the
> game with that switch on, and apply only once it is.
> Enter the same answers for both app records.

## What the release build does

| Area | Release build behaviour |
|---|---|
| Accounts / sign-in | No account of our own. Google Play Games sign-in (v2 plugin, silent at launch, the Google account on the phone) for Saved Games only (GG-T608); inert until the plugin and Play Console app id are in. |
| Ads | None (no ad SDK, no advertising id) |
| Analytics / crash reporting | None of ours at present (crash-reporting choice O_C2 is open; see the declarations below). Unity Analytics, Cloud Diagnostics and performance reporting are off. MindAttic.Telemetry and MindAttic.Media.Capture are inert in release builds (editor/development only, local files only). |
| Network | Google Play Games (sign-in, Saved Games upload and download). Unity IAP is in the build but never starts while the product sells nothing (`Monetized` off in products.json, both products). No other network code and no server of ours. |
| Error log | Unhandled exceptions written to an on-device file (GG-T484 `CrashReporter`: time, version, platform, OS, device model, scrubbed error text). Not uploaded, so not "collected". Android vitals crash/ANR data is collected by Google Play itself, not declared by the developer. |
| Saves | On device (app-private storage), included in Android Auto Backup. Also uploaded to Google Play Games Saved Games when signed in: one snapshot per slot holding the Transfer save code (hero, item, progress and Shard data, purchase transaction ids, profile name), play time and a description. |
| Transfer save code | Settings > Transfer save / Import save: text the user copies and pastes; the game sends it nowhere. |
| Permissions | `INTERNET` and `ACCESS_NETWORK_STATE` and the app's own `com.mindattic.convergence.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` (Fall of Somnolith) or `com.mindattic.convergence.prologue.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` (Prologue) (AndroidX, unexported receivers), and `WAKE_LOCK` and `RECEIVE_BOOT_COMPLETED` (GG-T3586: added by AndroidX WorkManager 2.9.1, which Play Asset Delivery `com.google.android.play:asset-delivery` 2.3.0 pulls in to download the game's asset pack in the background; WAKE_LOCK keeps the phone awake while a queued download runs and RECEIVE_BOOT_COMPLETED lets WorkManager reschedule queued work after a restart. Neither reads or sends user data). No location, camera, microphone, contacts or storage permissions. `tools/check_aab.py` reads the backticked names in this row as its allowlist and fails a build whose merged manifest asks for anything else. |

## Questionnaire answers

> The purchase and Unity IAP answers below are for a product with `Monetized` on. Both products ship with it off: no
> billing permission, Unity IAP never starts, so purchase history and IAP diagnostics are **not** collected.

**Does your app collect or share any of the required user data types?**
Answer **Yes**: the Play Games cloud save sends save data and the player id off the device, and, conservatively, Unity
IAP's purchase diagnostics. If, after checking Unity's guidance and
the Developer Data settings, Unity IAP sends nothing off-device beyond the Google Play Billing transaction itself,
"No" is defensible: payment data handled by Google Play Billing on Google's behalf doesn't need to be declared by the
developer.

**Is all of the user data collected by your app encrypted in transit?** Yes (Google Play Billing and Unity endpoints
use HTTPS/TLS).

**Do you provide a way for users to request that their data be deleted?** We hold no user data on our side, but the game
has an in-app way: Settings > Data > **Delete all game data** erases every profile, save slot and setting on the device
and every slot's Saved Games copy (GG-T1544, GG-T1580). Answer **"Yes"** (in-app deletion). If Play asks for a web
deletion link, point to the support page's "Deleting your data" section and give the privacy contact email from the
privacy policy (placeholder, GG-T1558) as the request channel.

### Data types (only if answering "Yes" above)

| Data type | Collected | Shared | Purpose | Optional? | Notes |
|---|---|---|---|---|---|
| Personal info > User IDs (Play Games player id) | Yes | No | App functionality (cloud save sign-in) | Yes, the user can decline sign-in | Handled by Google Play Games Services; never stored or read by us. Declare conservatively; confirm against Google's Play Games Services Data safety guidance. |
| App activity > Other user-generated content (save data) | Yes | No | App functionality (cloud save) | Yes | Slot contents uploaded to Saved Games, held by Google for the user. A transfer to Google as the user's cloud host is not "sharing". |
| Financial info > Purchase history | Yes | No | App functionality (granting purchases); Analytics, only if Unity IAP diagnostics are on | Required to buy | The products bought and transaction ids. Processed on device; may reach Unity via IAP diagnostics. |
| App info and performance > Diagnostics | Only if Unity IAP diagnostics are on | No | Analytics | No | IAP library diagnostics. |
| Device or other IDs | No | No | | | No advertising id, no Android id read by game code. [Confirm Unity IAP doesn't send one with your settings.] |
| Personal info, Location, Messages, Photos/videos, Audio, Files, Calendar, Contacts, App activity, Web browsing, Health | No | No | | | |

"Shared" means transferred to a third party for their own use; a service provider processing data on our behalf
(Unity as IAP provider) is not "sharing" under Play's definitions.

## Other Play Console declarations

- **Ads:** "No, my app does not contain ads."
- **Crash reporting (open, O_C2):** the answers above assume none. If the owner adopts a service (GG-T1546: opt-in, off
  by default, scrubbed like the local log), add **App info and performance > Crash logs** and **Diagnostics** (collected,
  not shared, purpose Analytics, optional) and update the privacy policy and `app-privacy-labels.md` first. Android
  vitals alone needs no declaration.
- **Target audience and content:** [owner's choice; see age-ratings.md]. If you include children under 13, Families
  policy requirements apply (and the IAP diagnostics must be checked against them).
- **Financial features:** none.
- **Government app / news app / health:** no.
- **In-app purchases:** no (both products have `Monetized` off and no billing permission).
- **Privacy policy URL:** required, host `privacy-policy.md` at the URL chosen in GG-T1558 (placeholder until then).
