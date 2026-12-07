"""Regenerate the pages in docs/design/legal-pages/index.html from docs/legal/privacy-policy.md, terms.md and support.md.

The .md files are the source; run this after editing them so the published page cannot drift (GG-T1542):
    python tools/legal_pages.py
Only the block between the BEGIN/END markers in index.html is rewritten. Bracketed text is an owner input still to
fill (GG-T1541) and is highlighted on the page.
"""
import html
import pathlib
import re

ROOT = pathlib.Path(__file__).resolve().parent.parent
LEGAL = ROOT / "docs" / "legal"
TARGET = ROOT / "docs" / "design" / "legal-pages" / "index.html"
PAGES = [("privacy", "privacy-policy.md"), ("terms", "terms.md"), ("support", "support.md")]
LINKS = {f: "#" + pid for pid, f in PAGES}
BEGIN, END = "<!-- BEGIN pages (tools/legal_pages.py) -->", "<!-- END pages -->"
NOT_OWNER = {"your name"}  # brackets that are part of the text, not owner inputs


def inline(t):
    t = html.escape(t, quote=False)
    t = re.sub(r"`([^`]+)`", r"<code>\1</code>", t)
    t = re.sub(r"\*\*([^*]+)\*\*", r"<strong>\1</strong>", t)
    t = re.sub(r"&lt;(https?://[^&\s]+)&gt;", r'<a href="\1">\1</a>', t)
    t = re.sub(r"\[([^\]]+)\]\(([^)\s]+)\)", lambda m: f'<a href="{LINKS.get(m.group(2), m.group(2))}">{m.group(1)}</a>', t)
    return re.sub(r"\[([^\]]+)\](?!\()", lambda m: m.group(0) if m.group(1) in NOT_OWNER else f'<mark class="owner">{m.group(0)}</mark>', t)


def convert(md):
    """The small Markdown subset the legal docs use: #/## headings, > draft note, - lists, **bold**, `code`, links."""
    out, para, items, quote = [], [], [], []

    def flush():
        if para: out.append("<p>" + inline(" ".join(para)) + "</p>"); para.clear()
        if items: out.append("<ul>" + "".join("<li>" + inline(i) + "</li>" for i in items) + "</ul>"); items.clear()
        if quote: out.append('<p class="draft">' + inline(" ".join(quote)) + "</p>"); quote.clear()

    for line in md.splitlines():
        s = line.rstrip()
        if not s.strip(): flush()
        elif s.startswith("> "): quote.append(s[2:].strip())
        elif s.startswith("# "): flush(); out.append("<h1>" + inline(s[2:]) + "</h1>")
        elif s.startswith("## "): flush(); out.append("<h2>" + inline(s[3:]) + "</h2>")
        elif s.startswith("- "):
            if para: flush()
            items.append(s[2:].strip())
        elif items and line.startswith("  "): items[-1] += " " + s.strip()
        else:
            # "**Field:** value" lines stand alone, one per line.
            if para and s.startswith("**") and para[-1].startswith("**"): flush()
            para.append(s.strip())
    flush()
    return "\n".join(out)


def main():
    articles = "\n".join(
        f'<article id="{pid}" class="page" role="tabpanel" aria-labelledby="{pid}-tab">\n'
        f'{convert((LEGAL / f).read_text(encoding="utf-8"))}\n</article>' for pid, f in PAGES)
    page = TARGET.read_text(encoding="utf-8")
    start, end = page.index(BEGIN) + len(BEGIN), page.index(END)
    TARGET.write_text(page[:start] + "\n" + articles + "\n" + page[end:], encoding="utf-8", newline="\n")
    owners = articles.count('<mark class="owner">')
    print(f"{TARGET.relative_to(ROOT)}: {len(PAGES)} pages, {owners} owner markers")


if __name__ == "__main__":
    main()
