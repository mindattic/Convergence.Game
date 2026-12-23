# Convergence: Apple App Privacy answers

> **DRAFT for the owner's review and approval (GG-T3760, 2026-12-22).** The answers to enter in App Store Connect > App
> Privacy, from what the iPhone code does today. **There is no iPhone release yet** (it is a later milestone in
> [RELEASE.md](../RELEASE.md)), so check this again before the first submission. Enter the same answers for both apps:
> **Convergence: Fall of Somnolith** (`com.mindattic.convergence`) and **Convergence: Prologue**
> (`com.mindattic.convergence.prologue`).

## What the iPhone build does

| Area | iPhone build behaviour |
|---|---|
| Purchases | None. `Monetized` is false for both products, so StoreKit is never started by the game and nothing is sold inside it. |
| Accounts and sign-in | None. |
| Cloud save | **Different from Android and Windows, which have none.** The iCloud backend is compiled into every iPhone build, and the Xcode export adds the iCloud key-value entitlement (`Editor/ICloudEntitlements`). Once the app is signed with iCloud enabled and the player has iCloud on, each save slot is copied to the player's own iCloud. We can't read it. |
| Ads and tracking | None. No ad SDK, no advertising id, no tracking prompt. |
| Telemetry | None in release builds; local files only in development builds. |
| Network | The game's code opens no connection. iOS syncs the iCloud store. |
| Error log | Written on the device only (`CrashReporter`), never uploaded. The **Share crash reports** switch does nothing. Apple may share crash logs from users who opted in, through Xcode. |
| Transfer save | Text the player copies and pastes. The game sends it nowhere. |
| Delete all game data | Erases profiles, slots, settings and the wallet on the device, and the iCloud copies of the profiles then on it when iCloud is available. It leaves the error log. |
| Permissions | iCloud key-value storage only. No location, camera, microphone, contacts, photos, tracking or push. |

## Questionnaire answers

**Do you or your third-party partners collect data from this app?** **No, we do not collect data from this app.**
Nothing reaches us or a partner, and the player's own iCloud storage is not collection by the developer.

Before submitting, record the network traffic of a release build, for the reasons in
[play-data-safety.md](play-data-safety.md): Unity's hardware-statistics setting is on, and Unity IAP is in the build.

**Tracking:** no.

## Fix before the first submission

The game's privacy manifest, `Assets/Convergence/Plugins/iOS/PrivacyInfo.xcprivacy`, still declares **Purchase history** and
**Other diagnostic data** as collected. That contradicts the answer above while nothing is sold. Remove both entries, or
answer Yes and declare them here. The rest of the manifest (no tracking, required-reason APIs) doesn't conflict.

The privacy policy covers Android and Windows only. Add the iPhone's iCloud save to it before an iPhone release.

## Other App Store Connect fields

- **Privacy policy URL:** required: [PRIVACY POLICY URL]
- **User privacy choices URL:** not needed.
- **Age rating and Kids category:** see [age-ratings.md](age-ratings.md).
- **Export compliance:** the build sets `ITSAppUsesNonExemptEncryption` to false. The game's own code uses only SHA-256
  hashing.

## When something is switched on

| Change | What to declare |
|---|---|
| In-app purchases (`Monetized` on) | **Purchase history** for app functionality; **Other diagnostic data** and **Device ID** if Unity IAP sends its purchase events, which read the vendor id. |
| A crash-reporting service (GG-T1546) | **Crash data** and **Other diagnostic data**, as the service's terms say. |
