"""The UI font (GG-T3850): Proza Libre (SIL OFL 1.1, no reserved name) with two changes for a game's interface.

    python tools/make_ui_font.py [SOURCE_FOLDER]   # default R:/Assets/Free/GoogleFonts

The typewriter double quote draws as straight marks (the font draws a closing curl, wrong before a line of speech), and the
ten digits share one width, so a countdown doesn't shake. Writes Resources/Fonts/ProzaLibre.ttf and ProzaLibreHeavy.ttf and
records them with the Studio's asset record."""
import os
import sys

from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.pens.transformPen import TransformPen
from fontTools.ttLib import TTFont

import asset_guard

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Fonts")
CUTS = {"ProzaLibre-SemiBold.ttf": ("ProzaLibre.ttf", 250), "ProzaLibre-ExtraBold.ttf": ("ProzaLibreHeavy.ttf", 330)}
DIGIT_ROOM = 70  # font units left and right of the widest digit, together


def straight_quote(font, stroke):
    """Two wedges, wide at cap height and narrower below, in the font's own weight."""
    top, bottom, side, gap, taper = 1500, 960, 120, 130, stroke // 5
    pen = TTGlyphPen(None)
    for x in (side, side + stroke + gap):
        pen.moveTo((x, top)); pen.lineTo((x + stroke, top))
        pen.lineTo((x + stroke - taper, bottom)); pen.lineTo((x + taper, bottom)); pen.closePath()
    font["glyf"]["quotedbl"] = pen.glyph()
    font["hmtx"]["quotedbl"] = (2 * side + 2 * stroke + gap, side)


def even_digits(font):
    cmap, glyphs, glyf = font.getBestCmap(), font.getGlyphSet(), font["glyf"]
    names = [cmap[ord(d)] for d in "0123456789"]
    boxes = {n: (glyf[n].xMin, glyf[n].xMax) for n in names}
    width = max(b - a for a, b in boxes.values()) + DIGIT_ROOM
    drawn = {}
    for n, (a, b) in boxes.items():
        pen = TTGlyphPen(None)
        glyphs[n].draw(TransformPen(pen, (1, 0, 0, 1, round((width - (b - a)) / 2) - a, 0)))
        drawn[n] = pen.glyph()
    for n, g in drawn.items():
        glyf[n] = g
        g.recalcBounds(glyf)
        font["hmtx"][n] = (width, g.xMin)


def main():
    src = sys.argv[1] if len(sys.argv) > 1 else "R:/Assets/Free/GoogleFonts"
    record = asset_guard.recorder()
    for name, (out, stroke) in CUTS.items():
        font = TTFont(os.path.join(src, name))
        straight_quote(font, stroke)
        even_digits(font)
        for table in ("GPOS", "kern", "fpgm", "prep", "cvt ", "gasp"):  # kerning would undo the even digits; the hints are for the old outlines
            if table in font:
                del font[table]
        for g in font["glyf"].glyphs.values():
            g.expand(font["glyf"]) if hasattr(g, "data") else None
            if hasattr(g, "program"):
                g.removeHinting()
        dst = os.path.join(OUT, out)
        font.save(dst)
        record(dst)
        print(out, os.path.getsize(dst))


if __name__ == "__main__":
    main()
