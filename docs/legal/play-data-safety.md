# Convergence: Google Play Data safety answers

> **DRAFT for the owner's review and approval (GG-T3760, GG-T3771, 2026-12-22).** The answers to enter in Play Console > App
> content > Data safety, from what the Android release build does today. Enter the same answers for both apps:
> **Convergence: Fall of Somnolith** (`com.mindattic.convergence`) and **Convergence: Prologue**
> (`com.mindattic.convergence.prologue`). Google holds the developer responsible for what SDKs send, so finish the check
> below first. The Windows build isn't covered by this form; where it differs, the table says so.

## Check before submitting

The game's own code sends nothing. Two parts of the engine are not proven silent by reading the code:

- **Unity's hardware statistics.** The switch Unity documents for this version, Analytics, is off, and no installed package
  asks Unity to add device statistics to a build. An older setting, `submitAnalytics`, is still 1 in
  `ProjectSettings/ProjectSettings.asset`. Unity 7000.0.0b1 has no documentation or editor control for it, and we found no
  current Unity page saying whether our licence may turn it off, so it was left alone (GG-T3771). The player still contains
  Unity's statistics code and its server address, so only a recording can settle it.
- Unity IAP 5.4.4 and Unity Services Core are in the build. The game never starts them while `Monetized` is off.

Record the network traffic of the release candidate on a phone and on Windows, as below. If anything is sent, change the
answer below, the Apple answers and the privacy policy.

### Recording the traffic

Unity's older documentation tied hardware statistics to a new install, so the game's data must be fresh each time.

**Android** (the build under test, on a phone with USB debugging on; use `com.mindattic.convergence.prologue` for the
Prologue):

1. Install PCAPdroid from Google Play. In it, choose the **PCAP file** dump mode and set the target app to the game.
2. Uninstall the game, then install the candidate from Play's internal testing track. Don't open it yet.
3. Run `adb shell pm list packages -U com.mindattic.convergence` and note the `uid:` number.
4. Start the capture in PCAPdroid. Open the game, play one battle, open Settings, leave it on the title for five minutes, then
   close it. Open it once more for a minute. Don't tap Privacy, Terms, Support or a store link.
5. Stop the capture. The Connections list shows each host. Save the file and a screenshot of the list.
6. As a second check, run `adb shell dumpsys netstats detail` and look for that `uid=`. No entry with bytes means the game used
   no network.

**Windows** (admin PowerShell; the game closed; the candidate unzipped to a new folder):

1. Set aside the old data: rename `%USERPROFILE%\AppData\LocalLow\MindAttic\Convergence`, export the registry key
   `HKCU\Software\MindAttic\Convergence` and delete it. The Prologue's are named `Convergence Prologue`.
2. Turn on the DNS log: `wevtutil sl Microsoft-Windows-DNS-Client/Operational /e:true`
3. Start a full capture: `pktmon start --capture --pkt-size 0 --file-name C:\Temp\convergence.etl`
4. Start the game, note its process id, and play it as in Android step 4. While it runs, repeat
   `Get-NetTCPConnection -OwningProcess <id>` every second and keep the output.
5. Close the game. Run `pktmon stop`, then `pktmon etl2pcap C:\Temp\convergence.etl --out C:\Temp\convergence.pcapng`
6. List the names the game looked up: `Get-WinEvent -LogName Microsoft-Windows-DNS-Client/Operational | Where-Object ProcessId -eq
   <id>`
7. Put the old folder and registry key back.

**Pass:** no connection and no lookup from the game. **Fail:** any, above all `cdp.cloud.unity3d.com` or
`config.uca.cloud.unity3d.com`, Unity's statistics servers. The pcapng holds the whole PC's traffic, so search it for
those names rather than expecting it to be empty.

## What the release build does

| Area | Release build behaviour |
|---|---|
| Purchases | None. `Monetized` is false for both products in `products.json`, so no pack, offer or restore button shows, Unity IAP never starts and the build removes the billing permission (GG-T3726). Fall of Somnolith is paid for in the store. |
| Accounts and sign-in | None. Play Games sign-in compiles only with the `GG_PLAY_GAMES` define and its plugin; the project has neither. |
| Cloud save | None on Android or Windows (`CloudSaves.PlatformBackend` returns nothing). |
| Ads | None (no ad SDK, no advertising id). |
| Telemetry | None in release builds. `GameTelemetry` and `BalanceTelemetry` run only in the editor, Unity development builds and players built with `MINDATTIC_TELEMETRY`, and write local files only. Never ship a player built with that define. |
| Network | The game's code opens no connection. Its links (policy, terms, support, and the full game's store page) open the browser or store app. The automation server is compiled only into development builds. |
| Error log | `CrashReporter` writes `Diagnostics/errors.jsonl` on the device: time, version, platform, OS, device model and scrubbed error text. Never uploaded, so not "collected". Settings hides the **Share crash reports** switch while there is nowhere to send reports (`CrashReporter.CanShare`). Google Play collects Android vitals itself; the developer doesn't declare it. |
| Battle records | `battle-records` keeps one file for each of the last 50 battles: time, stage, party, gear and moves, no typed name. Never uploaded. |
| Saves | Profiles, save slots, settings and the account wallet, in the app's own folder. Android's own backup may copy them to the user's Google account. On Windows they are in `AppData\LocalLow\MindAttic`. |
| Transfer save | Text the player copies and pastes. The game sends it nowhere. |
| Device region | Read at launch on phones to switch off some random items in Belgium and the Netherlands (`StorefrontCountry`). Not saved to the game's files or sent; it appears in the system log. |
| Delete all game data | Erases every profile, deleted profile, save slot, setting and the wallet, plus the error log, battle records and PlayerPrefs (`GameDataErase`). On Windows also Unity's crash reports and previous log; the current `Player.log` is erased at the next start, because Unity holds it open. |
| Permissions | `INTERNET` and `ACCESS_NETWORK_STATE` and the app's own `com.mindattic.convergence.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` (Fall of Somnolith) or `com.mindattic.convergence.prologue.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` (Prologue) (AndroidX, unexported receivers), and `WAKE_LOCK` and `RECEIVE_BOOT_COMPLETED` (GG-T3586: added by AndroidX WorkManager 2.9.1, which Play Asset Delivery `com.google.android.play:asset-delivery` 2.3.0 pulls in to download the game's asset pack in the background; WAKE_LOCK keeps the phone awake while a queued download runs and RECEIVE_BOOT_COMPLETED lets WorkManager reschedule queued work after a restart. Neither reads or sends user data). No location, camera, microphone, contacts or storage permissions. `tools/check_aab.py` reads the backticked names in this row as its allowlist and fails a build whose merged manifest asks for anything else. |

## Questionnaire answers

**Does your app collect or share any of the required user data types?** **No**, once the check above passes. Play counts
data as collected when it leaves the device, and nothing does. Android's backup and store payments are Google's own.

With "No", Play asks nothing about data types, encryption in transit or deletion. If it does ask about deletion: we hold
no user data, and players can erase the game's data with Settings > Data > **Delete all game data**, or by uninstalling.

## Other Play Console declarations

- **Privacy policy URL:** required: [PRIVACY POLICY URL]
- **Target audience and content:** [TARGET AGE GROUP]. Any group under 13 brings in the Families policy (see
  [age-ratings.md](age-ratings.md)).
- **Ads:** no.
- **In-app purchases:** none.
- **App access:** all functionality is available without special access.
- **Financial features, government, news, health:** none.

## When something is switched on

Change these answers and the privacy policy before a build with any of these is uploaded:

| Change | What to declare |
|---|---|
| Play Games cloud save (`GG_PLAY_GAMES`) | Answer Yes. **User IDs** (Play Games player id) and **Other user-generated content** (the save, with the Commander's and profile name): collected, not shared, optional, for app functionality. Check Google's guidance for Play Games Services. |
| In-app purchases (`Monetized` on) | Answer Yes. **Purchase history** for app functionality, and **Diagnostics** and **Device or other IDs** if Unity IAP sends them. The billing permission returns, so add it to the Permissions row. |
| A crash-reporting service (GG-T1546) | Answer Yes. **Crash logs** and **Diagnostics**: collected, optional while the Settings switch is off by default. |
