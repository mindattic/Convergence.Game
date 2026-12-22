# Asset sign-off

The owner signs off every shipped asset before a build is published. `signoff.json` is the ledger, `tools/signoff.py`
reads and writes it, and the release build refuses while anything is unsigned.

<!-- MA:PLAN(GG-T3718) asset ids and kinds, ledger format, hash rule, commands, release gate -->
