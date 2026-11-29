---
name: run
description: Launch the already-published Convergence build (C:\Apps\Convergence\Convergence.exe) — the same exe the Desktop shortcut Convergence.lnk opens. Does not rebuild; use /deploy first for a fresh build.
---

When invoked:

In one tool call: `Start-Process` `C:\Apps\Convergence\Convergence.exe`; if it is missing, fall back to the
pre-rename `C:\Apps\GridGame\GridGame.exe` (GG-T2269), and if neither exists say so and point at `/deploy`. Don't invoke the `unthrottle` skill yourself. A
self-invoked one does nothing (only a user-typed `/unthrottle` writes the context gate's marker).

This is the published build, not a dev/Editor run. For iterating on code, use `tools\test.ps1`,
`tools\build.ps1`, or the harness (`python tools\harness.py smoke|sweep|campaign`) per AGENTS.md
instead — this skill only ever opens the fixed `C:\Apps\Convergence\` copy (or the pre-rename `C:\Apps\GridGame\` one).
