---
name: run
description: Launch the already-deployed Convergence build (<Release folder>\Convergence.Game\Convergence.exe) - the same exe run.bat's Run Release opens. Does not rebuild; use /release first for a fresh build.
---

When invoked:

In one tool call: dot-source `..\mindattic-agent-standard\shared\paths.ps1` (from the repo root) and `Start-Process`
`(Join-Path (Get-MindAtticRelease) 'Convergence.Game\Convergence.exe')`; if it is missing, say so and point at
`/release`. Don't invoke the `unthrottle` skill yourself. A self-invoked one does nothing (only a user-typed
`/unthrottle` writes the context gate's marker).

This is the deployed build, not a dev/Editor run. For iterating on code, use `tools\test.ps1`,
`tools\build.ps1`, or the harness (`python tools\harness.py smoke|sweep|campaign`) per AGENTS.md
instead - this skill only ever opens the one deployed copy in `<Release folder>\Convergence.Game\` (MAT-T550).
