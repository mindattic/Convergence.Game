"""The app icon in every style and size (GG-T3857; owner 2026-12-26: "Add embedded icons, build it in every rasonable style,
1024, 512, 256, 128, 96, 64, 32, 16").

    python tools/app_icon.py            # (re)build Assets/Convergence/AppIcon from Art/AppIcon/somnolith.png
    python tools/app_icon.py --matte    # first take Art/AppIcon/somnolith.png from artifacts/portrait-0-b.png and -w.png
    python tools/app_icon.py --sheet S  # also write a contact sheet to S

The subject is the game's own Somnolith, the bare rock (owner, GG-T3854), rendered by the game (`SomnolithShot -portrait 24`,
once on black and once on white, which gives the colour and a true alpha). A picture that reads at 1024 is mud at 16, so it
fills more of the frame as the icon shrinks, and from 64 down it is brighter and harder.

Styles, each at 1024 512 256 128 96 64 32 16 (`app-icon-<style>-<size>-00.png`):
    full      square, edge to edge (iOS, stores, anything that applies its own mask)
    rounded   square with rounded corners        round     circle
    clear     the subject alone, no background   dark      on near black (iOS dark)
    tinted    greyscale on black (iOS tinted)    mono      white silhouette on nothing (Android themed, notifications)
plus the names the builds already use: the master and store icon, Android legacy, round and adaptive layers, iOS without alpha,
and the web template's `favicon.ico` (every size from 256 down in one file) and home-screen icons.
"""
import argparse
import os
import re
import sys
import uuid

import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Convergence", "AppIcon")
WEB = os.path.join(ROOT, "Assets", "WebGLTemplates", "Convergence")
SRC = os.path.join(ROOT, "Art", "AppIcon", "somnolith.png")
SIZES = (1024, 512, 256, 128, 96, 64, 32, 16)
LEGACY = (192, 144, 96, 72, 48, 36)
ADAPTIVE = (432, 324, 216, 162, 108, 81)
IOS = (20, 29, 40, 58, 60, 76, 80, 87, 120, 152, 167, 180, 1024)
SAFE = 66 / 108  # the adaptive safe circle's diameter as a share of the layer
SS = 4           # small icons are drawn this many times larger, then reduced
# The half width of the frame, in halves of the body: large icons leave it sky, small ones let it fill the picture.
BODY, CLOSE = 1.28, 1.02
NIGHT_IN, NIGHT_OUT = (70, 48, 120), (9, 7, 24)


def matte():
    """The colour and alpha of the render from the same frame on black and on white."""
    b, w = (np.asarray(Image.open(os.path.join(ROOT, "artifacts", f"portrait-0-{k}.png")).convert("RGB"), np.float32) / 255 for k in "bw")
    a = np.clip(1 - (w - b).mean(axis=2), 0, 1)
    rgb = np.where(a[..., None] > 0.02, b / np.maximum(a[..., None], 0.02), 0)
    out = Image.fromarray((np.clip(np.dstack([rgb, a]), 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")
    os.makedirs(os.path.dirname(SRC), exist_ok=True)
    out.save(SRC, optimize=True)


def crop(img, frame, size):
    x0, y0, x1, y1 = img.getchannel("A").point(lambda v: 255 if v > 40 else 0).getbbox()
    cx, cy, half = (x0 + x1) / 2, (y0 + y1) / 2, max(x1 - x0, y1 - y0) / 2 * frame
    return img.crop(tuple(int(v) for v in (cx - half, cy - half, cx + half, cy + half))).resize((size, size), Image.LANCZOS)


def subject(src, size, frame, small):
    s = crop(src, frame, size)
    rgb, a = s.convert("RGB"), s.getchannel("A")
    rgb = ImageEnhance.Brightness(rgb).enhance(2.3 if small else 1.75)
    rgb = ImageEnhance.Contrast(rgb).enhance(1.3 if small else 1.12)
    return Image.merge("RGBA", (*rgb.split(), a))


def night(size, inner=NIGHT_IN, outer=NIGHT_OUT):
    y, x = np.mgrid[0:size, 0:size] / max(1, size - 1)
    t = np.clip(np.hypot(x - 0.5, y - 0.46) / 0.72, 0, 1)
    t = (t * t * (3 - 2 * t))[..., None]
    rgb = np.array(inner) * (1 - t) + np.array(outer) * t
    return Image.fromarray(np.dstack([rgb, np.full((size, size), 255)]).astype(np.uint8), "RGBA")


def glow(sub, color, spread, strength):
    a = sub.getchannel("A").filter(ImageFilter.GaussianBlur(sub.width * spread)).point(lambda v: int(min(255, v * strength)))
    g = Image.new("RGBA", sub.size, (*color, 0))
    g.putalpha(a)
    return g


def mask(size, radius=None):
    m = Image.new("L", (size * 4, size * 4), 0)
    d, box = ImageDraw.Draw(m), (0, 0, size * 4 - 1, size * 4 - 1)
    if radius is None:
        d.ellipse(box, fill=255)
    else:
        d.rounded_rectangle(box, radius=radius * 4, fill=255)
    return m.resize((size, size), Image.LANCZOS)


def draw(src, size, style, frame=None):
    """One finished icon."""
    small = size <= 64
    big = size * SS if size <= 512 else size
    frame = frame or (BODY if size > 128 else CLOSE)
    sub = subject(src, big, frame, small)
    if style == "mono":
        # The silhouette with the folds between its lumps cut out, so it still reads as this rock.
        lum = np.asarray(crop(src, frame, big).convert("RGB"), np.float32).max(axis=2)
        a = np.asarray(sub.getchannel("A"), np.float32) * np.clip((lum - 34) / 40, 0.12, 1)
        img = Image.new("RGBA", (big, big), (255, 255, 255, 0))
        img.putalpha(Image.fromarray(a.astype(np.uint8)).filter(ImageFilter.GaussianBlur(big / 700)))
    elif style == "clear":
        img = sub
    else:
        back = night(big) if style not in ("dark", "tinted") else night(big, (34, 12, 34), (4, 3, 8))
        img = Image.alpha_composite(back, glow(sub, (117, 144, 200), 0.045, 0.75))
        img = Image.alpha_composite(img, sub)
        if style == "tinted":
            img = Image.merge("RGBA", (*[img.convert("L")] * 3, img.getchannel("A")))
    img = img.resize((size, size), Image.LANCZOS)
    if small and style != "mono":
        a = img.getchannel("A")
        img = img.convert("RGB").filter(ImageFilter.UnsharpMask(0.6, 90, 0)).convert("RGBA")
        img.putalpha(a)
    if style in ("rounded", "round"):
        img.putalpha(mask(size, size * 0.2 if style == "rounded" else None))
    return img


def adaptive(src, size, mono=False):
    """An adaptive layer: the body inside the circle every launcher keeps."""
    return draw(src, size, "mono" if mono else "clear", 1.02 / SAFE)


def save(img, name):
    path = os.path.join(OUT, name)
    img.save(path, optimize=True)
    if not os.path.exists(path + ".meta"):
        text = open(os.path.join(OUT, "app-icon-00.png.meta"), encoding="utf-8").read()
        open(path + ".meta", "w", encoding="utf-8", newline="\n").write(
            re.sub(r"(?m)^guid: \w+", "guid: " + uuid.uuid4().hex, text, count=1))


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--matte", action="store_true")
    ap.add_argument("--sheet")
    args = ap.parse_args()
    if args.matte:
        matte()
    src = Image.open(SRC).convert("RGBA")
    styles = ("full", "rounded", "round", "clear", "dark", "tinted", "mono")
    made = {(st, s): draw(src, s, st) for st in styles for s in SIZES}
    for (st, s), img in made.items():
        save(img.convert("RGB") if st in ("full", "dark", "tinted") else img, f"app-icon-{st}-{s}-00.png")
    save(made["full", 1024].convert("RGB"), "app-icon-00.png")  # the App Store takes no alpha
    save(made["full", 512], "app-icon-store-00.png")
    for s in LEGACY:
        save(draw(src, s, "rounded"), f"app-icon-legacy-{s}-00.png")
        save(draw(src, s, "round"), f"app-icon-round-{s}-00.png")
    for s in ADAPTIVE:
        save(night(s), f"app-icon-adaptive-back-{s}-00.png")
        save(adaptive(src, s), f"app-icon-adaptive-fore-{s}-00.png")
        save(adaptive(src, s, True), f"app-icon-adaptive-mono-{s}-00.png")
    for s in IOS:
        save(draw(src, s, "full").convert("RGB"), f"app-icon-ios-{s}-00.png")
    ico = [made["rounded", s] if ("rounded", s) in made else draw(src, s, "rounded") for s in (256, 128, 96, 64, 48, 32, 24, 16)]
    # The .ico lives in the web template (Unity embeds the PNGs in the Windows exe itself), beside the home-screen icon.
    for name, img in (("favicon.ico", None), ("icon-180.png", draw(src, 180, "full").convert("RGB")),
                      ("icon-192.png", draw(src, 192, "rounded")), ("icon-512.png", made["rounded", 512])):
        if img is None:
            ico[0].save(os.path.join(WEB, name), sizes=[i.size for i in ico], append_images=ico[1:])
        else:
            img.save(os.path.join(WEB, name), optimize=True)
    if args.sheet:
        sheet = Image.new("RGBA", (sum(min(s, 256) + 12 for s in SIZES), len(styles) * 268), (120, 124, 132, 255))
        for r, st in enumerate(styles):
            x = 6
            for s in SIZES:
                i = made[st, s] if s <= 256 else made[st, s].resize((256, 256), Image.LANCZOS)
                sheet.alpha_composite(i.convert("RGBA"), (x, r * 268 + 6))
                x += i.width + 12
        sheet.convert("RGB").save(args.sheet)
    print(f"[app icon] {len(made) + 2 + 2 * len(LEGACY) + 3 * len(ADAPTIVE) + len(IOS)} icons and the web icons in {OUT}")


if __name__ == "__main__":
    sys.exit(main())
