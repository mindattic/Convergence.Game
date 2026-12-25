"""
The sky pieces of the staged backdrop (GG-T576): the one canonical Somnolith and the shards that drift across the sky.

    python tools/make_sky_assets.py                       # rebuild both from their sources
    python tools/make_sky_assets.py --somnolith art.png    # a new Somnolith (the shards follow it)

Writes Resources/Sky/:
  somnolith-00.png         the Somnolith, the owner's official art (2026-11-21; the blue, mana-coloured version
                          2026-11-22, GG-T674) trimmed to its alpha bounds with a small margin; never repainted. The
                          source is kept at Art/Sky/somnolith-source.png.
  somnolith-shard-00..05   fragments cut from that same image (seeded irregular polygons inside its silhouette), so the
                          drifting shards are visibly pieces of the one Somnolith.
  (The flat moon-00.png is retired, GG-T2430: the Moon is the code-built 3D body MoonRig in every backdrop.)
"""
import argparse
import os
import random
import shutil
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import asset_guard

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Sky")
ART = os.path.join(ROOT, "Art")
SOMNOLITH_SRC = os.path.join(ART, "Sky", "somnolith-source.png")
SHARDS = 6


def trim(im, margin=8):
    box = im.getchannel("A").point(lambda a: 255 if a > 2 else 0).getbbox()
    im = im.crop(box)
    out = Image.new("RGBA", (im.width + 2 * margin, im.height + 2 * margin), (0, 0, 0, 0))
    out.paste(im, (margin, margin))
    return out


def somnolith(src):
    im = Image.open(src).convert("RGBA")
    a = np.array(im)
    a[a[..., 3] <= 2] = 0  # stray near-zero alpha only; colour and silhouette untouched
    return trim(Image.fromarray(a, "RGBA"))


def shards(som, n=SHARDS, seed=576):
    """Irregular fragments of the Somnolith: a random convex-ish polygon placed where the art is solid."""
    rnd = random.Random(seed)
    a = np.array(som)[..., 3]
    ys, xs = np.nonzero(a > 250)
    out = []
    tries = 0
    while len(out) < n and tries < 500:
        tries += 1
        size = rnd.randint(int(som.width * 0.10), int(som.width * 0.20))
        i = rnd.randrange(len(xs))
        cx, cy = int(xs[i]), int(ys[i])
        k = rnd.randint(5, 7)
        angles = sorted(rnd.uniform(0, 2 * np.pi) for _ in range(k))
        pts = [(cx + np.cos(t) * size * rnd.uniform(0.35, 0.6), cy + np.sin(t) * size * rnd.uniform(0.35, 0.6)) for t in angles]
        mask = Image.new("L", som.size, 0)
        ImageDraw.Draw(mask).polygon(pts, fill=255)
        mask = mask.filter(ImageFilter.GaussianBlur(0.8))
        m = np.minimum(np.array(mask), a)
        if (m > 128).sum() < 0.97 * (np.array(mask) > 128).sum():
            continue  # keep fragments that lie wholly inside the silhouette
        frag = np.array(som).copy()
        frag[..., 3] = m
        out.append(trim(Image.fromarray(frag, "RGBA"), 2))
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--somnolith", help="a new Somnolith source image (transparent PNG)")
    args = ap.parse_args()
    record = asset_guard.recorder()
    os.makedirs(OUT, exist_ok=True)
    if args.somnolith:
        os.makedirs(os.path.dirname(SOMNOLITH_SRC), exist_ok=True)
        shutil.copyfile(args.somnolith, SOMNOLITH_SRC)
    som = somnolith(SOMNOLITH_SRC)
    path = os.path.join(OUT, "somnolith-00.png")
    som.save(path, optimize=True)
    record(path)
    print("somnolith", som.size)
    for i, s in enumerate(shards(som)):
        path = os.path.join(OUT, f"somnolith-shard-{i:02d}.png")
        s.save(path, optimize=True)
        record(path)
        print("shard", i, s.size)


if __name__ == "__main__":
    main()
