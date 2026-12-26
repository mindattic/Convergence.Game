"""The small moving things in the backdrops (GG-T3858): white silhouettes in one row of frames, and the fog bank.

    python tools/life_sprites.py [--sheet S.png]

Writes Resources/Sky/life-<kind>-00.png (FRAMES frames side by side, white on nothing, tinted in the game to the region's haze)
and life-fog-00.png (tiles left to right). Every figure is drawn from a jointed skeleton walked through one stride, so a kind is a
few lengths and angles here, not a picture. Facing right.
"""
import argparse
import math
import os
import re
import uuid

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Sky")
FRAMES, SIZE, SS = 8, 96, 6


class Pen:
    def __init__(self):
        self.n = SIZE * SS
        self.img = Image.new("L", (self.n, self.n), 0)
        self.d = ImageDraw.Draw(self.img)

    def p(self, x, y):
        return x * self.n, y * self.n

    def limb(self, a, b, ra, rb):
        """A tapering limb from a to b."""
        for i in range(60):
            k = i / 59
            x, y = self.p(a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k)
            r = (ra + (rb - ra) * k) * self.n
            self.d.ellipse((x - r, y - r, x + r, y + r), fill=255)

    def poly(self, pts):
        self.d.polygon([self.p(*q) for q in pts], fill=255)

    def done(self):
        return self.img.resize((SIZE, SIZE), Image.LANCZOS)


def at(o, deg, length):
    """The point `length` from o; 0 degrees hangs straight down, positive swings forward (right)."""
    a = math.radians(deg)
    return o[0] + math.sin(a) * length, o[1] + math.cos(a) * length


def leg(pen, hip, phase, upper, lower, swing, bend, r, back):
    """One leg at `phase` of its stride: on the ground it sweeps back, in the air it folds and comes forward."""
    s = math.sin(phase * 2 * math.pi)
    lift = max(0.0, math.cos(phase * 2 * math.pi))
    knee = at(hip, swing * s + (-6 if back else 4), upper)
    foot = at(knee, swing * s * 0.8 + (bend * lift if back else -bend * lift) * (1 if back else 1), lower)
    pen.limb(hip, knee, r * 1.7, r)
    pen.limb(knee, foot, r, r * 0.62)


def quadruped(f, body, height, legs, neck, head, tail, antlers=False, swing=24, mane=0.0):
    pen = Pen()
    k = f / FRAMES
    bob = 0.006 * math.sin(k * 4 * math.pi)
    ground = 0.95
    rear, fore = (0.5 - body / 2, ground - height + bob), (0.5 + body / 2, ground - height + bob)
    u, lo = legs
    for hip, ph, back in ((rear, 0.0, True), (rear, 0.5, True), (fore, 0.25, False), (fore, 0.75, False)):
        leg(pen, (hip[0], hip[1] + 0.02), (k + ph) % 1, u, lo, swing, 38, 0.013, back)
    pen.limb((rear[0], rear[1]), (0.5, rear[1] + 0.008), 0.062, 0.058)
    pen.limb((0.5, rear[1] + 0.008), (fore[0], fore[1]), 0.058, 0.066)
    nod = 3 * math.sin(k * 4 * math.pi)
    poll = at(fore, 180 - neck[0] + nod, neck[1])
    pen.limb(fore, poll, 0.05 + mane, 0.026)
    muzzle = at(poll, head[0] + nod, head[1])
    pen.limb(poll, muzzle, 0.028, 0.013)
    pen.poly([(poll[0] - 0.012, poll[1] - 0.01), (poll[0] - 0.03, poll[1] - 0.055), (poll[0] + 0.012, poll[1] - 0.022)])
    tip = at(rear, -tail[0] + 8 * math.sin(k * 2 * math.pi), tail[1])
    pen.limb((rear[0] - 0.035, rear[1] - 0.02), tip, 0.02, tail[2])
    if antlers:
        for side in (-1, 1):
            a = at(poll, 180 + side * 16, 0.09)
            b = at(a, 180 - side * 6 + 14, 0.085)
            pen.limb(poll, a, 0.009, 0.007)
            pen.limb(a, b, 0.007, 0.004)
            for q, g in ((a, 48), (a, -38), (b, 60)):
                pen.limb(q, at(q, 180 - g, 0.05), 0.006, 0.003)
    return pen.done()


def stag(f):
    return quadruped(f, 0.30, 0.42, (0.2, 0.2), (32, 0.2), (68, 0.1), (28, 0.07, 0.012), antlers=True)


def doe(f):
    return quadruped(f, 0.28, 0.37, (0.17, 0.18), (36, 0.17), (66, 0.09), (28, 0.06, 0.012))


def wolf(f):
    return quadruped(f, 0.31, 0.30, (0.14, 0.15), (62, 0.13), (78, 0.115), (42, 0.2, 0.012), swing=27, mane=0.012)


def traveller(f):
    """A cloaked walker with a pack and a staff."""
    pen = Pen()
    k = f / FRAMES
    bob = 0.008 * math.cos(k * 4 * math.pi)
    hip, neck = (0.5, 0.62 + bob), (0.52, 0.36 + bob)
    for ph in (0.0, 0.5):
        leg(pen, hip, (k + ph) % 1, 0.17, 0.16, 23, 30, 0.02, True)
    sway = 0.02 * math.sin(k * 2 * math.pi)
    pen.poly([(neck[0] - 0.05, neck[1]), (neck[0] + 0.05, neck[1]), (0.585 + sway, 0.76), (0.40 + sway, 0.79)])
    pen.limb(neck, hip, 0.055, 0.06)
    pen.limb((neck[0] + 0.012, neck[1] - 0.075), (neck[0] + 0.012, neck[1] - 0.06), 0.042, 0.046)
    pen.poly([(neck[0] - 0.055, neck[1] - 0.03), (neck[0] + 0.03, neck[1] - 0.135), (neck[0] + 0.06, neck[1] - 0.03)])
    pen.limb((neck[0] - 0.09, neck[1] + 0.05), (neck[0] - 0.08, neck[1] + 0.15), 0.045, 0.05)
    hand = (0.63 + 0.025 * math.sin(k * 2 * math.pi), 0.52 + bob)
    pen.limb((neck[0] + 0.02, neck[1] + 0.04), hand, 0.024, 0.016)
    pen.limb((hand[0] + 0.01, 0.27 + bob), (hand[0] - 0.012, 0.95), 0.009, 0.007)
    return pen.done()


def flyer(f, span, chord, body, reach, membrane=False):
    """A bird side-on and a little from below: the wings beat down fast and up folded."""
    pen = Pen()
    k = f / FRAMES
    beat = math.cos(k * 2 * math.pi)                     # 1 wings high, -1 wings low
    fold = max(0.0, math.sin(k * 2 * math.pi)) * 0.0 + (0.32 if k > 0.5 else 0.0) * math.sin((k - 0.5) * 2 * math.pi)
    c = (0.5, 0.5 + 0.03 * beat)
    pen.limb((c[0] - body, c[1] + 0.008), (c[0] + body, c[1] - 0.004), 0.012, 0.027)
    pen.limb((c[0] + body, c[1] - 0.004), (c[0] + body + reach, c[1] - 0.012), 0.02, 0.006)
    pen.poly([(c[0] - body * 0.6, c[1]), (c[0] - body - 0.075, c[1] - 0.018), (c[0] - body - 0.075, c[1] + 0.03)])
    for side, far in ((1, 1.0), (-1, 0.82)):
        s = span * far * (1 - fold)
        el = (c[0] - 0.02 + side * 0.05, c[1] - s * 0.5 * (beat * 0.9 + 0.12))
        tip = (c[0] - 0.09 + side * 0.13, c[1] - s * (beat * (1.0 if beat < 0 else 0.86) + (0.16 if beat < 0 else 0.05)))
        w = chord * far
        if membrane:
            pen.poly([(c[0] + 0.045, c[1]), (el[0] + 0.04, el[1]), tip, (tip[0] - 0.05, (tip[1] + el[1]) / 2 + 0.02),
                      (el[0] - w * 0.9, el[1] + 0.03), (el[0] - w * 0.7, (el[1] + c[1]) / 2 + 0.03), (c[0] - 0.05, c[1])])
        else:
            pen.poly([(c[0] + 0.05, c[1]), (el[0] + 0.035, el[1]), tip, (el[0] - w, el[1] + 0.012), (c[0] - 0.06, c[1])])
    return pen.done()


def bird(f):
    return flyer(f, 0.30, 0.075, 0.075, 0.045)


def goose(f):
    return flyer(f, 0.27, 0.07, 0.085, 0.14)


def bat(f):
    return flyer(f, 0.25, 0.12, 0.045, 0.02, membrane=True)


KINDS = {"stag": stag, "doe": doe, "wolf": wolf, "traveller": traveller, "bird": bird, "goose": goose, "bat": bat}


def fog(w=1024, h=256):
    """A bank of mist: smooth noise that wraps left to right, fading out above and below."""
    rnd = np.random.default_rng(3858)
    total, amp = np.zeros((h, w)), 1.0
    for cells in (4, 8, 16, 32, 64):
        rows = max(3, cells // 3 + 2)
        g = rnd.random((rows, cells))
        g = np.hstack([g, g[:, :2]])
        x = np.arange(w) / w * cells
        y = np.arange(h) / h * (rows - 1.001)
        xi, yi = x.astype(int), y.astype(int)
        fx, fy = x - xi, (y - yi)[:, None]
        fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        top = g[yi][:, xi] * (1 - fx) + g[yi][:, xi + 1] * fx
        low = g[yi + 1][:, xi] * (1 - fx) + g[yi + 1][:, xi + 1] * fx
        total += amp * (top * (1 - fy) + low * fy)
        amp *= 0.55
    total = (total - total.min()) / (total.max() - total.min())
    v = np.linspace(-1, 1, h)[:, None]
    a = np.clip(total * 1.7 - 0.45, 0, 1) * np.clip(1 - np.abs(v) ** 2.2, 0, 1) ** 1.4
    return Image.merge("RGBA", (*[Image.new("L", (w, h), 255)] * 3, Image.fromarray((a * 255).astype(np.uint8))))


def save(img, name):
    path = os.path.join(OUT, name)
    img.save(path, optimize=True)
    if not os.path.exists(path + ".meta"):
        text = open(os.path.join(OUT, "somnolith-shard-00.png.meta"), encoding="utf-8").read()
        open(path + ".meta", "w", encoding="utf-8", newline="\n").write(
            re.sub(r"(?m)^guid: \w+", "guid: " + uuid.uuid4().hex, text, count=1))


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--sheet")
    args = ap.parse_args()
    review = Image.new("RGB", (FRAMES * SIZE, len(KINDS) * SIZE + 256), (150, 165, 170))
    for r, (kind, draw) in enumerate(KINDS.items()):
        row = Image.new("RGBA", (FRAMES * SIZE, SIZE), (255, 255, 255, 0))
        for f in range(FRAMES):
            cell = Image.new("RGBA", (SIZE, SIZE), (255, 255, 255, 0))
            cell.putalpha(draw(f))
            row.paste(cell, (f * SIZE, 0))
        save(row, f"life-{kind}-00.png")
        review.paste((40, 50, 60), (0, r * SIZE), row.getchannel("A"))
    bank = fog()
    save(bank, "life-fog-00.png")
    review.paste((235, 240, 240), (0, len(KINDS) * SIZE), bank.getchannel("A").crop((0, 0, FRAMES * SIZE, 256)))
    if args.sheet:
        review.save(args.sheet)
    print(f"[life] {len(KINDS)} kinds and the fog bank in {OUT}")


if __name__ == "__main__":
    main()
