"""The owner's sign-off of every shipped asset, and the gate that keeps an unsigned one from being published (GG-T3718).

    python tools/signoff.py status                              # counts per kind and state
    python tools/signoff.py list [--kind portraits] [--state pending] [--json]
    python tools/signoff.py approve <id...> --by <name> [--note "..."]     # the owner's act only, never an agent's
    python tools/signoff.py reject <id...> --by <name> [--note "..."]
    python tools/signoff.py check [--product prologue|fall-of-somnolith] [--json]   # exit 1 when anything is unsigned

--root <checkout> points every command at a copy. docs/signoff/README.md is the full contract.

MA:ARCH
  Purpose:   one ledger the Studio (or this CLI) writes and the release build reads, so nothing ships that the owner
             has not judged in the form it ships.
  Flow:      Assets/Convergence/Resources files + Content/cinematics.json -> scan() -> {asset id: Asset(files, hash)}
             docs/signoff/signoff.json -> load_ledger() -> state_of(asset, entry): pending | approved | changed | rejected
             approve/reject -> save_ledger(); check -> exit code -> tools/build.ps1 (release builds) -> tools/release.ps1.
  Contracts: an asset is what the owner judges as one thing; its id is '<kind>:<name>', kind and name being the Studio
             asset manifest's (Convergence.Studio.Core AssetManifest.KindOf / IdOf) so both sides name it alike.
             Absent from the ledger = pending. Approved with another hash = changed = unsigned.
             approve/reject name each asset, never a pattern, and nothing here approves on its own.
  Files:     tools/signoff.py (this), docs/signoff/signoff.json (ledger), docs/signoff/README.md (contract).
"""
import argparse
import sys


# MA:PLAN(GG-T3718) scan(root): walk Resources, group files into assets by the kind table, read the effect records.
def scan(root):
    raise NotImplementedError


# MA:PLAN(GG-T3718) digest(files): SHA-256 of the contents in path order, CRLF -> LF for text files.
def digest(files):
    raise NotImplementedError


# MA:PLAN(GG-T3718) ledger: sorted ids, one asset per line, LF, replaced atomically.
def load_ledger(root):
    raise NotImplementedError


def save_ledger(root, ledger):
    raise NotImplementedError


# MA:PLAN(GG-T3718) list, status, approve, reject, check; then the gate in build.ps1 (-AllowUnsigned) and release.ps1.
def main():
    argparse.ArgumentParser(description=__doc__.split("\n")[0]).parse_args()
    print("signoff: not built yet (GG-T3718)")
    return 1


if __name__ == "__main__":
    sys.exit(main())
