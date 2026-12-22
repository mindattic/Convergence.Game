"""Credits and licences of every shipped asset, for both products (GG-T3140).

    python tools/credits.py            # what ships and which licence record covers it, counted
    python tools/credits.py --write    # write Credits.txt, ThirdPartyNotices.txt's asset sections, docs/ASSET_LICENCES.md
    python tools/credits.py --check    # exit 1 when a shipped asset has no record or a written file is stale

MA:ARCH
  Purpose:   nothing ships without a known licence and source, and the Credits screen can never fall behind the files.
  Flow:      Assets/Convergence/Resources files -> shipped() -> cover(file, records) -> credits text / ledger / findings.
             Records: tools/asset_licences.json (one per source) + the per-file tables sound imports already write
             (tools/sfx_src/*.md, MindAttic.Assets SOURCES.md) + tools/music_sources.json (the owner's own tracks).
  Contracts: a sound, font, track and effect prefab is covered by its own name, never by a folder pattern, so a new one
             fails until it is recorded. MindAttic's own painted folders are covered by folder.
             Both products ship every file under Resources (tools/signoff.py), so one text serves both; {title} in it is
             the running product's name, filled in by the game.
  Files:     tools/credits.py (this), tools/asset_licences.json (records), docs/ASSET_LICENCES.md (generated ledger).
"""
# MA:PLAN shipped(), load_records(), cover(), credits_text(), notices_text(), ledger_text(), main()
# MA:PLAN tools/build.ps1 runs --check before a release build
