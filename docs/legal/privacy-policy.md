# Convergence: Privacy Policy

> **DRAFT for the owner's review and approval (GG-T3760, GG-T3771, 2026-12-22). Not legal advice, and not published.** Written
> from what the code does today. Fill in the capitalised brackets, have it reviewed, then host it at a public URL.
> Check it again whenever a package, SDK, network feature, cloud save or purchase is added or switched on.

**Effective date:** [RELEASE DATE]
**Developer:** [COMPANY NAME], [POSTAL ADDRESS] ("we", "us")
**Privacy contact:** [PRIVACY EMAIL]
**Games:** Convergence: Fall of Somnolith (the full game, paid once up front) and Convergence: Prologue (free), on Android phones and Windows PCs. Where the two platforms differ, this policy says so.

## The short version

Convergence is a single-player game that plays offline. It has **no accounts, no ads, no analytics, no online play and
nothing for sale inside the game.** Your progress is saved on your own device. The game doesn't send it, or anything
else about you, to us or to anyone else.

## What the game keeps on your device

- **Saves.** Your save slots: heroes, items, progress, play time, dates, gold and Summon Tickets. A save also
  holds your Commander's name.
- **Profiles and settings.** The profile names you type, and each profile's settings.
- **A game wallet.** A small file with your Aura Shards and cosmetics, and whether you finished the Prologue. It holds
  no payment details, because nothing is sold in the game.
- **An error log.** If something goes wrong, the game writes down the time, the game version, the platform, the system
  version, the device model and the technical text of the error. It is written to leave out your home folder and your
  profile name. It never includes your save, an account or a device id. The game does not upload it.
- **Battle records.** The game keeps a file for each of your last 50 battles: when it was, the stage, the heroes and their
  gear, and every move. It holds no name you typed. The game does not upload these.

**On Android** these files are in the app's own folder and are removed when you uninstall. If Android's backup is on,
Google may copy them into your own device backup under your Google account. We can't see that backup.

**On Windows** they are in `AppData\LocalLow\MindAttic\Convergence` (or `Convergence Prologue`) in your user folder, and
other programs you run can read them. Three things differ from the phone:

- Uninstalling or deleting the game may leave that folder behind. The game makes no backup of it.
- The game engine also writes its own log there (`Player.log`), with your graphics card, driver and file paths, which can
  include your Windows user name. After a serious crash it may leave a crash report in your temporary files folder,
  under `MindAttic`. The game sends neither anywhere.
- When Fall of Somnolith starts, it looks in the Prologue's folder on the same PC to see whether you finished the
  Prologue, so it can give you a thank-you gift. It only reads that folder.

## Cloud save

There is no cloud save in this version. The Android game does not sign in to Google Play Games, the Windows game has no
cloud save, and no save is uploaded. If we add it, we will update this policy first.

An iPhone version is not out yet. It is being built to keep save slots in the player's own iCloud, and we will add it to
this policy before it is released.

## Transfer save

Settings > Data > **Transfer save** shows a save slot as text (a code starting `GGS1.`). The game copies it to your
clipboard only when you tap copy, and **Import save** reads the clipboard only when you paste. The code holds the whole
save, including your Commander's name, and it isn't encrypted, so share it only with people you'd give the save to. The
game doesn't send it anywhere.

## Buying the game

Fall of Somnolith is bought from a store, and the Prologue is downloaded from one. The store handles any payment under
its own privacy policy, and we never see your card or bank details. Nothing is sold inside either game.

Stores may also give developers sales figures and crash reports from their own systems, depending on your device
settings. On Android, that is Google Play, under [Google's privacy policy](https://policies.google.com/privacy).

## Links and permissions

- Links in the game (this policy, the terms, support, and the Prologue's link to the full game) open your browser or
  store app. The page you open has its own privacy policy.
- The game doesn't ask for your location, camera, microphone, contacts or photos, and doesn't read an advertising id.
- The Android app lists internet, network state, keep-awake and start-up permissions. They come from the engine and
  Google libraries built into the app. The game's own code doesn't use them to send your data.
- On phones, the game reads the region set on your device, because some random in-game items are switched off in some
  countries. It uses the region while it runs and doesn't send it.

## Children

The game is intended for this age group: [TARGET AGE GROUP]. We don't collect personal information from anyone,
including children.

## Deleting your data

We hold no copy of your data, so there is nothing for us to look up, export or delete. You can delete it yourself:

- **Everything in one game:** Settings > Data > **Delete all game data** erases every profile, save slot, setting and
  the game wallet on that device, with the error log and the battle records. It can't be undone.
- **On Windows, that also covers** the engine's crash reports and older log. The engine keeps its current log open while the
  game runs, so the game erases that one the next time you start it. If you don't plan to start it again, delete the folder
  by hand.
- **One profile:** deleting a profile takes it out of the game but keeps its files in a hidden folder (`.trash`) until
  you use Delete all game data.
- **Android backups:** if Android backed up the game's files, delete that backup in your Google account.
- **By hand, on Windows:** close the game and delete its folder in `AppData\LocalLow\MindAttic`.

The two games are separate: deleting data in one leaves the other's alone. Transfer save codes you copied elsewhere are
yours to delete. For any question, write to the privacy contact above.

## Changes

If the game starts collecting or sending anything, we will update this policy and the store listings before that version
is released, and change the date at the top.
