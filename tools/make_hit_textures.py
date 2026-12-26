"""GG-T3846: the attack effects' textures (Resources/Vfx/Hit), cut from Kenney's CC0 Particle Pack; the jaws are drawn here.

  python tools/make_hit_textures.py [PACK_DIR]     default R:/Assets/Free/Kenney/particle-pack/transparent

Every stroke lies along +x (its cut runs left to right), so HitFxPlayer turns it to the blow's angle.
"""
import math, os, sys
from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Vfx", "Hit")
PACK = sys.argv[1] if len(sys.argv) > 1 else "R:/Assets/Free/Kenney/particle-pack/transparent"

# name: (source, degrees counter-clockwise, width, height)
CUTS = {
    "slash": ("slash_02", 0, 256, 128),       # a crescent with a soft wake
    "cut": ("trace_06", 90, 256, 32),         # a thin straight streak: a thrust, a whip, a wound
    "scratch": ("scratch_01", -45, 256, 96),  # three parallel gouges
    "spark": ("trace_01", 90, 96, 16),        # one flying spark
    "glint": ("star_06", 0, 128, 128),
    "chips": ("dirt_01", 0, 192, 192),
    "ring": ("smoke_10", 0, 256, 256),        # a ring of kicked-up dust
    "puff-a": ("smoke_07", 0, 192, 192),
    "puff-b": ("smoke_04", 0, 192, 192),
    "bolt": ("trace_07", 90, 128, 16),        # an arrow or bolt in flight
}


def cut(src, turn, w, h):
    im = Image.open(os.path.join(PACK, src + ".png")).convert("RGBA").rotate(turn, Image.BICUBIC, expand=True)
    im = im.crop(im.getchannel("A").point(lambda a: 255 if a > 6 else 0).getbbox())
    return im.resize((w, h), Image.LANCZOS)


def jaw():
    """The upper jaw seen from the front: a curved row of teeth on a dark gum line, fangs longest, lit from above.
    The lower one is the same picture turned over."""
    k, w, h = 4, 256, 128
    im = Image.new("RGBA", (w * k, h * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    lengths = [30, 40, 78, 44, 36, 34, 36, 44, 78, 40, 30]
    n = len(lengths)
    gum = lambda x: 16 + 34 * ((x - w / 2) / (w / 2)) ** 2  # the arch: the sides sit lower than the front teeth
    pts = [(x * k, (gum(x) - 9) * k) for x in range(10, w - 9, 4)] + [(x * k, (gum(x) + 7) * k) for x in range(w - 10, 9, -4)]
    d.polygon(pts, fill=(58, 20, 26, 235))
    for i, ln in enumerate(lengths):
        cx = 22 + i * (w - 44) / (n - 1)
        half = (w - 44) / (n - 1) * 0.47
        lean = (w / 2 - cx) * 0.06
        top = gum(cx)
        for s in range(ln):
            u = s / ln
            r = half * (1 - u) ** 0.62 * (1.0 if u > 0.12 else 0.86 + u)
            x = cx + lean * u * u * 2
            for side, tone in ((-1, 1.0), (1, 0.8)):  # the far side of each tooth in shade
                shade = tone * (0.72 + 0.28 * min(1, u * 3)) * (1 - 0.12 * u)
                c = (int(250 * shade), int(240 * shade), int(214 * shade), 255)
                d.rectangle([min(x, x + side * r) * k, (top + s) * k, max(x, x + side * r) * k, (top + s + 1) * k], fill=c)
    im = im.resize((w, h), Image.LANCZOS)
    dark = Image.new("RGBA", (w, h), (14, 8, 12, 0))
    dark.putalpha(im.getchannel("A").filter(ImageFilter.GaussianBlur(3)).point(lambda a: int(a * 0.75)))
    return Image.alpha_composite(dark, im)


def main():
    os.makedirs(OUT, exist_ok=True)
    made = []
    for name, spec in CUTS.items():
        made.append(("hit-" + name, cut(*spec)))
    made.append(("hit-jaw", jaw()))
    for name, im in made:
        im.save(os.path.join(OUT, name + "-00.png"), optimize=True)
        print(name, im.size)


if __name__ == "__main__":
    main()
