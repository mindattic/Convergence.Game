"""Release notes (GG-T1512): writes a product's CHANGELOG.md and store "What is new" text from the commits since that
product's last release tag, v*-<Product> (all commits when it has none yet).

    python tools/release_notes.py [--product FallOfSomnolith|Prologue]              # writes the three files
    python tools/release_notes.py [--product FallOfSomnolith|Prologue] --print      # prints them, writes nothing

GG-T3081: each product (tools/build.ps1 -Product, default FallOfSomnolith) has its own tags and notes, so the free
Prologue and the paid game can ship on their own schedules. Outputs, under docs/release/<Product>/:
  CHANGELOG.md          the version.txt version, the date and one bullet per commit, newest first
  whatsnew-play.txt     Google Play "What is new", at most 500 characters
  whatsnew-appstore.txt App Store "What's New", at most 4000 characters

The ticket ID at the end of a subject is dropped; a subject's text before its first colon (the area) is kept as the
lead, and only the first sentence is used so the store text stays short.
"""
import argparse
import datetime
import os
import re
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import release_products  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PLAY_MAX = 500
APPSTORE_MAX = 4000
TICKET = re.compile(r"\s*\(?\b[A-Z]{2,}-T\d+\b\)?\s*$")
SKIP = re.compile(r"^(?:Merge\b|Revert\b)", re.I)


def git(*args):
    return subprocess.run(["git", *args], cwd=ROOT, capture_output=True, text=True, encoding="utf-8",
                          check=True).stdout.strip()


def last_tag(product):
    try:
        return git("describe", "--tags", "--abbrev=0", "--match", release_products.tag_glob(product))
    except subprocess.CalledProcessError:
        return ""


def subjects(tag):
    rng = f"{tag}..HEAD" if tag else "HEAD"
    out = []
    for line in git("log", "--no-merges", "--format=%s", rng).splitlines():
        s = TICKET.sub("", line).strip()
        if s and not SKIP.match(s):
            out.append(s)
    return out


def short(subject):
    """First sentence of a subject, so one commit is one short store line."""
    m = re.search(r"(?<=[a-z0-9\)])\.\s", subject)
    s = subject[:m.start()] if m else subject
    return s.rstrip(".")


def fit(lines, limit, width=110):
    """Bullets, newest first, each cut to width at a word boundary, while they fit in limit characters."""
    text = ""
    for ln in lines:
        if len(ln) > width:
            ln = ln[:width].rsplit(" ", 1)[0].rstrip(",;:(") + "..."
        nxt = text + (chr(10) if text else "") + "- " + ln
        if len(nxt) > limit:
            break
        text = nxt
    return text


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description="Release notes for one product (GG-T1512, GG-T3081).")
    release_products.product_arg(ap)
    ap.add_argument("--print", action="store_true", help="print the files, write nothing")
    args = ap.parse_args()
    out = release_products.notes_dir(args.product)
    version = open(os.path.join(ROOT, "version.txt"), encoding="utf-8").read().strip()
    tag = last_tag(args.product)
    subs = subjects(tag)
    lines = [short(s) for s in subs]
    since = f"since {tag}" if tag else "since the first commit"
    title = release_products.product_def(args.product)["Name"]
    changelog = f"# Changelog: {title}\n\n## {version} - {datetime.date.today().isoformat()}\n\nChanges {since}.\n\n" + \
        "".join(f"- {s}\n" for s in subs)
    play = fit(lines, PLAY_MAX)
    appstore = fit(lines, APPSTORE_MAX)
    files = {"CHANGELOG.md": changelog, "whatsnew-play.txt": play + "\n", "whatsnew-appstore.txt": appstore + "\n"}
    assert len(play) <= PLAY_MAX and len(appstore) <= APPSTORE_MAX
    if args.print:
        for name, text in files.items():
            print(f"=== {name} ({len(text)})\n{text}")
        return
    os.makedirs(out, exist_ok=True)
    for name, text in files.items():
        with open(os.path.join(out, name), "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
    print(f"{args.product} {version}: {len(subs)} commits {since}; play {len(play)}/{PLAY_MAX}, app store {len(appstore)}/{APPSTORE_MAX}")


if __name__ == "__main__":
    main()
