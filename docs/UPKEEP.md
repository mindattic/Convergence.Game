# Nightly upkeep

The upkeep job keeps the toolchain under Convergence current and safe without anyone having to look: each night it
asks what has a newer version, what has a known vulnerability, what uses an obsolete API and which code the tests
never name, and files each **new** finding once as a proposed ticket. It is part of GG-T3053 (ship the two products
from one engine with a nightly upkeep job) and GG-T3073 (the job itself).

**It never runs tests.** It never builds, restores or runs a test either: every check reads files, calls a registry or
asks a package manager. Tests run only in `tools\nightly.ps1` (owner-asked nightly suite) or an owner `/test` turn.

## Running it

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\upkeep.ps1 [-DryRun] [-NoTickets] [-Minutes 45] [-Timeout 60] [-MaxTickets 25]
```

| Switch | Effect |
| --- | --- |
| `-DryRun` | Runs every check and lists the tickets it **would** file; files none and leaves `seen.json` untouched. |
| `-NoTickets` | Runs every check and writes the report and summary only; no filing step at all. |
| `-Minutes` | Time box for the whole run (default 45). Past it the job is stopped with its child processes, the log says so and the exit code is 124, so a hung feed never blocks the next night. |
| `-Timeout` | Seconds per network call or command inside a check (default 60; dotnet/npm get longer). |
| `-MaxTickets` | Most tickets filed in one run (default 25); the rest stay unseen and file the next night. |

`tools\upkeep.ps1` is the time-boxed, logging wrapper; the checks and filing live in `tools\upkeep.py`, which can be
run directly (`python tools\upkeep.py --help`), including `--report FILE` to file from an earlier night's report.

The job is meant to run nightly as the MindAttic.Scheduler job **Convergence.Upkeep** (registration: GG-T3062/GG-T3073).

## What it checks

| Check | What it reads | A finding is |
| --- | --- | --- |
| `unity_packages` | `Packages/manifest.json` against the Unity package registry | a package with a newer version (local and built-in modules skipped) |
| `unity_editor` | `ProjectSettings/ProjectVersion.txt` against the Unity release API | a newer editor on the same stream, and the newest overall |
| `play_target_sdk` | `ConvergenceBuild.PlayRequiredTargetSdk` against Google Play's target API page | Play requiring a higher target SDK than the build sets |
| `dotnet` | `dotnet list package --outdated` for each project under `Tests/` | an outdated NuGet package (unrestored projects are reported, not restored) |
| `npm` | `npm outdated` in `tools/` | an outdated npm package |
| `dotnet_vulnerable` | `dotnet list package --vulnerable --include-transitive` | a package with a known advisory |
| `npm_audit` | `npm audit` in `tools/` | a vulnerable npm package |
| `dependabot` | the repo's open Dependabot alerts (`gh api`) | an open alert |
| `obsolete_api` | the newest Unity build/compile log, `Editor.log` and the nightly's dotnet build output | a CS0618/CS0612/SYSLIB or Unity "is obsolete" use, per API and file |
| `test_gaps` | `tools/test_gaps.py --json` (static scan) against the previous night's report | a gap new since last night (the first night records a baseline) |

A check that cannot run (offline, `gh` not signed in, project not restored) records an `error` in its section; it
never stops the other checks.

## Where findings go

Everything for one night lands in `artifacts\upkeep\<yyyy-mm-dd>\` (git-ignored):

| File | Contents |
| --- | --- |
| `upkeep.log` | the wrapper's timeline: mode, time box, upkeep.py's output, exit code, timeout if any |
| `upkeep.py.log`, `upkeep.py.log.err` | upkeep.py's raw stdout and stderr |
| `report.json` | one section per check: its findings (each with a stable `signature`), `error`, `seconds` |
| `summary.md` | per check its count and error, then what was filed (or would be) and any filing failure |

**Tickets.** Each finding not seen before becomes one proposed ticket, filed with
`tickets ticket new --source auto --level task --parent GG-T2397` (part of Intake, so a person approves it before
anyone works it). Vulnerabilities are filed as `fix`, everything else as `chore`. Every summary ends with
`[upkeep <signature>]`.

**Filed once.** A finding counts as seen when its signature is in `artifacts\upkeep\seen.json` or an open ticket's
summary carries its tag. Filed and matched signatures are added to `seen.json`, so a finding that stays for many
nights is filed only the first time. `-DryRun` and `-NoTickets` change neither the tickets nor `seen.json`.
