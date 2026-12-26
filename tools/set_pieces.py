"""Backdrops built from stand-alone set pieces (GG-T3856; owner 2026-12-26: "the background images need cleaner cut outs or
regeneration as stand alone layers ... stand alone set pieces which can be accumulated together").

    python tools/set_pieces.py --key                       # cut every raw picture to a transparent piece
    python tools/set_pieces.py --build [set ...]           # compose the sets into the game
    python tools/set_pieces.py --build --dry --sheet S.png # only a contact sheet

The raw pictures (R:/Assets/Generated/Midjourney/setpieces/raw, prompts in its jobs.py) each show ONE thing on a flat key
colour, so the cut is measured, not guessed: the key colour is read from the border, every edge pixel is unmixed into how much
of it is key and what colour the rest is, and nothing further than a few pixels from the key is touched.

A backdrop is five layers, back to front: sky | far range | side piece (left) and landmark | ground, with haze between them
that thickens with distance. The ground hides the feet of everything behind it, so nothing floats and no seam shows. The
Somnolith always hangs right of centre (Content/sky.json Regions), so the tall framing stands on the left and the right of the
sky stays open. The sky is written to Resources/Skies/<name>.jpg, all the rest as one plate to Resources/Backgrounds/<name>.png,
under the same names as before, and Content/backdroplayers.json gets where each sky ends.

Which pictures a set may use is in PICKS (1-4 of each job; a bad one is left out). Backdrop n of a set takes the nth choice of
each piece, each list stepped at its own rate, so four of each make many different places.
"""
import argparse
import json
import os
import re
import sys
import uuid
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RES = os.path.join(ROOT, "Assets", "Convergence", "Resources")
WORK = "R:/Assets/Generated/Midjourney/setpieces"
RAW, CUT = WORK + "/raw", WORK + "/pieces"
W, H = 1536, 3072
SKY = (1024, 2048)
COUNT = {"tithe-moors": 5, "bloom": 8, "lantern-road": 4, "arkgrave": 5, "shardfall": 5, "morrows-shadow": 10,
         "anchor-wastes": 4, "halcyon": 14, "free-holds": 7, "underspire": 9, "still": 6, "cathedral": 4}
ALL = (1, 2, 3, 4)
WHITE = ("w1", "w2", "w3", "w4")          # the re-order on plain white
# set -> piece -> usable pictures (default: all four)
PICKS = {
    "tithe-moors": {"far": "far2", "verge": (1, 4, "w2", "w4")},
    "bloom": {"ground": (4, *WHITE), "verge": ("w2", "w3")},
    "lantern-road": {"far": WHITE, "ground": ("w2", "w4"), "side": ("w1", "w3", "w4"), "verge": ("w1", "w4")},
    "anchor-wastes": {"verge": ()},
    "still": {"side": (2, 3, 4)},
    "arkgrave": {"ground": (1, 2, 3), "verge": (1, 2, 3)},       # 4 has a person standing in it
    "halcyon": {"verge": (), "sky": (1, 2, 3, 4, "b1", "b2", "b3", "b4"), "ground": (1, 2, 3, 4, "b1", "b3"),
                "mark": (1, 2, 3, 4, "b1", "b2", "b3", "b4"), "side": (1, 2, 3, 4, "b1", "b2", "b3", "b4")},
}
INTERIOR = ("still", "cathedral")
GREENERY = ("bloom", "tithe-moors", "free-holds", "lantern-road")   # sets whose own art is green
# road plates: set -> the name its files carry (Content/sky.json Road)
ROADS = {"tithe-moors": "tithe-moors", "bloom": "reddenwood", "lantern-road": "lantern-road", "arkgrave": "arkgrave",
         "shardfall": "ember-reach", "morrows-shadow": "ashfells", "anchor-wastes": "hoarfrost", "halcyon": "halcyon"}
RW, RH = 4096, 2048


def load(path):
    return np.asarray(Image.open(path).convert("RGB"), np.float32) / 255


def key_colour(im):
    """The flat colour round the picture's border (its top and upper sides: the foot may run off the frame)."""
    h, w, _ = im.shape
    edge = np.concatenate([im[:6].reshape(-1, 3), im[: h // 2, :6].reshape(-1, 3), im[: h // 2, -6:].reshape(-1, 3)])
    # the commonest colour, not the average: a piece may cover part of the border
    q = (edge * 24).astype(int)
    codes, n = np.unique(q[:, 0] * 10000 + q[:, 1] * 100 + q[:, 2], return_counts=True)
    best = codes[n.argmax()]
    return np.median(edge[(q[:, 0] * 10000 + q[:, 1] * 100 + q[:, 2]) == best], axis=0)


def raw(name, kind, i):
    """The raw picture of a pick: 3 is the third of the first job, "b3" the third of the second, "w3" the third of the one on white."""
    stem = PICKS.get(name, {}).get(kind)
    stem = stem if isinstance(stem, str) else kind
    return f"{RAW}/{name}-{stem}{i[0]}-{i[1:]}.png" if isinstance(i, str) else f"{RAW}/{name}-{stem}-{i}.png"


def cut_plain(im, key):
    """A piece on white or grey: there is no hue to go by, so the key is the smooth field that reaches the picture's border."""
    dist = np.linalg.norm(im - key, axis=2)
    lum = im.mean(axis=2)
    rough = np.sqrt(np.maximum(ndimage.uniform_filter(lum * lum, 5) - ndimage.uniform_filter(lum, 5) ** 2, 0))
    sure = (dist < 0.07) | ((dist < 0.2) & (rough < 0.008))
    lab, _ = ndimage.label(ndimage.binary_opening(sure))
    size = np.bincount(lab.ravel())
    rim = np.concatenate([lab[0], lab[: lab.shape[0] // 2, 0], lab[: lab.shape[0] // 2, -1]])
    held = np.zeros(len(size), bool)
    held[np.unique(rim)] = True
    held |= (size > 60) & (ndimage.mean(dist, lab, np.arange(len(size))) < 0.045)   # sky seen through branches
    held[0] = False
    sure = held[lab]
    weight = ndimage.gaussian_filter(sure.astype(np.float32), 14) + 1e-5
    local = np.dstack([ndimage.gaussian_filter(im[..., c] * sure, 14) / weight for c in range(3)])
    near = np.clip(weight * 50, 0, 1)[..., None]
    local = local * near + key * (1 - near)
    zone = ndimage.binary_dilation(sure, iterations=4)
    a = np.clip((np.linalg.norm(im - local, axis=2) - 0.04) / 0.42, 0, 1)
    a = np.where(sure, 0, np.where(zone, a, 1)).astype(np.float32)
    a = np.minimum(a, ndimage.gaussian_filter(a, 0.7) * 1.1)
    rgb = np.where(a[..., None] > 0.05, (im - (1 - a[..., None]) * local) / np.maximum(a[..., None], 0.05), im)
    # the white it was lit by clings to leaves and grass: near the edge nothing is much brighter than the piece just inside
    inner = (~ndimage.binary_dilation(sure, iterations=9)).astype(np.float32)
    body = ndimage.gaussian_filter(rgb.mean(axis=2) * inner, 22) / (ndimage.gaussian_filter(inner, 22) + 1e-3)
    top = np.clip(body * 1.35 + 0.04, 0.05, 1)
    lum = rgb.mean(axis=2)
    tame = np.where((ndimage.distance_transform_edt(~sure) < 14) & (lum > top), top / np.maximum(lum, 1e-3), 1)
    rgb = rgb * tame[..., None]
    return np.dstack([np.clip(rgb, 0, 1), a]), min(1.0, float(sure.mean()) / 0.08)


def cut(path, greenery=True):
    """(RGBA float, how clean the key was 0-1)."""
    im = load(path)
    key = key_colour(im)
    chroma = key - key.mean()
    sat = float(np.linalg.norm(chroma))
    if sat < 0.13:
        return cut_plain(im, key)
    dist = np.linalg.norm(im - key, axis=2)
    # The key often drifts from light to dark across the picture, so it is known by its hue and its flatness, not one colour.
    grey = im.mean(axis=2, keepdims=True)
    mine = im - grey
    along = (mine @ chroma) / max(sat, 1e-4)
    hue = along / np.maximum(np.linalg.norm(mine, axis=2), 1e-4)
    lum = grey[..., 0]
    rough = np.sqrt(np.maximum(ndimage.uniform_filter(lum * lum, 5) - ndimage.uniform_filter(lum, 5) ** 2, 0))
    sure = (dist < 0.06) | ((hue > 0.965) & (along > 0.42 * sat) & (rough < 0.016))
    sure = ndimage.binary_opening(sure, iterations=1)
    # A key can slide in hue as well (magenta into violet): the flat field that grows out of the sure part is key too.
    drift = (hue > 0.72) & (along > 0.3 * sat) & (rough < 0.012)
    lab, _ = ndimage.label(drift | sure)
    held = np.bincount(lab.ravel(), weights=(sure & drift).ravel())
    held[0] = 0
    sure |= (held[lab] > 2000) & drift
    reach = 14
    weight = ndimage.gaussian_filter(sure.astype(np.float32), reach) + 1e-5
    local = np.dstack([ndimage.gaussian_filter(im[..., c] * sure, reach) / weight for c in range(3)])
    near = np.clip(weight * 50, 0, 1)[..., None]
    local = local * near + key * (1 - near)
    sure |= np.linalg.norm(im - local, axis=2) < 0.05
    lab, _ = ndimage.label(sure)
    size = np.bincount(lab.ravel())
    size[0] = 0
    sure = size[lab] > 24                     # specks of key-like colour inside a piece stay solid
    zone = ndimage.binary_dilation(sure, iterations=5)
    # how much of each edge pixel is key: along the key's own chroma, the part neutral light can't explain
    d = local - local.mean(axis=2, keepdims=True)
    amount = ((im - im.mean(axis=2, keepdims=True)) * d).sum(axis=2) / np.maximum((d * d).sum(axis=2), 1e-4)
    a = 1 - np.clip((amount - 0.12) / 0.74, 0, 1)
    a = np.where(sure, 0, np.where(zone, a, 1)).astype(np.float32)
    a = np.minimum(a, ndimage.gaussian_filter(a, 0.7) * 1.15)
    rgb = np.where(a[..., None] > 0.05, (im - (1 - a[..., None]) * local) / np.maximum(a[..., None], 0.05), im)
    # spill: what is left of the key's tint near the edge goes to grey
    pink = key[0] > key[1] and key[2] > key[1]   # nothing we paint is magenta, so its light is cleaned from much deeper in
    deep = pink or not greenery
    rim = np.clip(1.4 - ndimage.distance_transform_edt(~sure) / (90 if deep else 10), 0, 1)
    if deep and not pink:
        rim = np.maximum(rim, 0.85)
    if pink:
        over = np.maximum(np.minimum(rgb[..., 0], rgb[..., 2]) - rgb[..., 1], 0) * rim
        rgb[..., 0] -= over
        rgb[..., 2] -= over
    else:
        rgb[..., 1] -= np.maximum(rgb[..., 1] - np.maximum(rgb[..., 0], rgb[..., 2]), 0) * rim
    rgb = np.clip(rgb, 0, 1)
    # islands: keep the piece, drop crumbs floating off it
    lab, n = ndimage.label(a > 0.4)
    if n > 1:
        size = np.bincount(lab.ravel())
        size[0] = 0
        crumbs = (size[lab] < size.max() * 0.004) & (lab > 0)
        a = np.where(ndimage.binary_dilation(crumbs, iterations=3) & (size[lab] < size.max() * 0.004), 0, a)
    return np.dstack([rgb, a]), min(1.0, sat / 0.35) * min(1.0, float(sure.mean()) / 0.08)


def key_one(job):
    name, kind, i = job
    src = raw(name, kind, i)
    if not os.path.exists(src):
        return f"missing {src}"
    out, clean = cut(src, name in GREENERY)
    if kind == "ground" and name != "halcyon":                       # the land itself is never see-through: a puddle may mirror the key
        full = (out[..., 3] > 0.5).mean(axis=1) > 0.8
        y = int(np.argmax(full)) + int(out.shape[0] * 0.03)
        hole = out[y:, :, 3] < 1
        was = load(src)[y:]
        grey = np.repeat(was.mean(axis=2, keepdims=True) * 0.8, 3, axis=2)
        out[y:, :, :3] = np.where(hole[..., None], grey, out[y:, :, :3])
        out[y:, :, 3] = 1
    Image.fromarray((out * 255 + 0.5).astype(np.uint8), "RGBA").save(f"{CUT}/{name}-{kind}-{i}.png")
    a = out[..., 3]
    return f"{name}-{kind}-{i}: key {clean:.2f} covers {a.mean():.0%}" + ("   <-- weak" if clean < 0.3 or a.mean() > 0.97 else "")


def picks(name, kind):
    allowed = PICKS.get(name, {}).get(kind, ALL)
    return ALL if isinstance(allowed, str) else allowed


def key_all(names):
    os.makedirs(CUT, exist_ok=True)
    jobs = [(n, k, i) for n in names for k in ("far", "ground", "mark", "side", "verge") for i in picks(n, k)
            if not (k != "side" and n in INTERIOR) and not (k == "verge" and n not in ROADS)]
    with ProcessPoolExecutor(8) as pool:
        for line in pool.map(key_one, jobs):
            print(line, flush=True)


def pick(name, piece, n, step):
    allowed = picks(name, piece)
    return allowed[(n * step + n // len(allowed)) % len(allowed)] if allowed else None


def piece(name, kind, i, flip=False):
    img = Image.open(f"{CUT}/{name}-{kind}-{i}.png")
    solid = np.asarray(img.getchannel("A")) > 128
    rows = np.flatnonzero(solid.mean(axis=1) > 0.004)
    cols = np.flatnonzero(solid.mean(axis=0) > 0.004)
    top = max(0, rows[0] - 2)
    img = img.crop((cols[0], top, cols[-1] + 1, rows[-1] + 1))
    return img.transpose(Image.FLIP_LEFT_RIGHT) if flip else img


def lip(img):
    """How far down a ground piece (a share of its height) it closes across the frame: what stands above that is trees and walls."""
    solid = (np.asarray(img.getchannel("A")) > 128).mean(axis=1)
    return float(np.argmax(solid > 0.8)) / img.height


def graded(img, air, haze, light=0.22):
    """The piece in this sky's light, and thinned into its haze by distance."""
    px = np.asarray(img, np.float32) / 255
    rgb = px[..., :3] * (1 - light + light * air / max(0.05, float(air.mean())))
    rgb = rgb * (1 - haze) + air * haze
    return Image.fromarray((np.clip(np.dstack([rgb, px[..., 3]]), 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")


def scaled(img, w):
    return img.resize((int(w), int(img.height * w / img.width)), Image.LANCZOS)


def mist(canvas, air, y, reach, strength):
    """A soft band of haze lying at height y."""
    rows = np.arange(H, dtype=np.float32)
    a = strength * np.exp(-((rows - y) / reach) ** 2)
    band = np.zeros((H, W, 4), np.uint8)
    band[..., :3] = (np.clip(air, 0, 1) * 255).astype(np.uint8)
    band[..., 3] = (a * 255).astype(np.uint8)[:, None]
    # only over what is already painted: the sky stays its own plate
    band[..., 3] = (band[..., 3].astype(np.float32) * np.asarray(canvas.getchannel("A"), np.float32) / 255).astype(np.uint8)
    canvas.alpha_composite(Image.fromarray(band, "RGBA"))


def room(name, n):
    """A hall is painted whole; one near pillar at the left, running off the top and the foot of the frame, gives it depth."""
    i = pick(name, "sky", n, 1)
    back = Image.open(raw(name, "sky", i)).convert("RGB").resize((W, H), Image.LANCZOS)
    if n >= 4:
        back = back.transpose(Image.FLIP_LEFT_RIGHT)
    back = back.filter(ImageFilter.UnsharpMask(1.6, 60, 2)).convert("RGBA")
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    p = piece(name, "side", pick(name, "side", n, 3))
    p = scaled(p, p.width * H * 1.12 / p.height)
    px = np.asarray(p, np.float32).copy()
    px[..., :3] *= 0.5                         # nearer than the light
    lay(out, Image.fromarray(px.astype(np.uint8), "RGBA").filter(ImageFilter.GaussianBlur(1.2)), int(W * 0.17 - p.width), -int(H * 0.05))
    return back.convert("RGB"), out, {}


def compose(name, n):
    if name in INTERIOR:
        return room(name, n)
    rnd = np.random.default_rng(3856 + n * 101 + sum(map(ord, name)))
    sky = Image.open(raw(name, "sky", pick(name, "sky", n, 1))).convert("RGB")
    if (n // 4) % 2:
        sky = sky.transpose(Image.FLIP_LEFT_RIGHT)
    s = max(SKY[0] / sky.width, SKY[1] / sky.height)
    sky = sky.resize((int(sky.width * s + 0.5), int(sky.height * s + 0.5)), Image.LANCZOS).crop((0, 0, *SKY))
    low = np.asarray(sky, np.float32)[int(SKY[1] * 0.35):int(SKY[1] * 0.6)] / 255
    air = np.percentile(low.reshape(-1, 3), 62, axis=0)

    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    horizon = int(H * (0.555 + 0.03 * rnd.random()))
    g = pick(name, "ground", n, 1)
    if g:
        ground = scaled(piece(name, "ground", g, bool((n + 1) % 2)), W * 1.04)
        closes = lip(ground)
        need = (H - horizon + 40) / (1 - closes)
        if ground.height < need:               # tall enough to reach the foot of the frame
            ground = scaled(ground, ground.width * need / ground.height)
        land = horizon - int(ground.height * closes)
        # what shows through a gap in the ground is the haze of the land beyond, never a hole
        beyond = Image.new("RGBA", (W, H - horizon + 40), tuple(int(v * 255) for v in np.clip(air * 0.8, 0, 1)) + (255,))
        out.paste(beyond, (0, horizon - 40))
    f = pick(name, "far", n, 3)
    if f:
        far = scaled(piece(name, "far", f, bool(n % 2)), W * (1.08 + 0.2 * rnd.random()))
        up = min(far.height * 0.72, H * 0.2)
        out.alpha_composite(graded(far, air, 0.5, 0.35), (int((W - far.width) * rnd.random()), int(horizon - up))) if far.width <= W else \
            out.alpha_composite(graded(far.crop((o := int((far.width - W) * rnd.random()), 0, o + W, far.height)), air, 0.5, 0.35), (0, int(horizon - up)))
        mist(out, air, horizon - 20, 170, 0.5)
    m = pick(name, "mark", n, 1)
    if m:
        mark = scaled(piece(name, "mark", m, bool((n // 2) % 2)), W * (0.46 + 0.16 * rnd.random()))
        mark = graded(mark, air, 0.2, 0.28)
        x = int(W * (0.40 + 0.24 * rnd.random()))
        lay(out, mark, x, int(horizon - mark.height * 0.8))
        mist(out, air, horizon + 30, 90, 0.28)
    d = pick(name, "side", n, 3)
    if d:
        side = piece(name, "side", d)
        a = np.asarray(side.getchannel("A"), np.float32)
        if a[:, -4:].mean() > a[:, :4].mean():   # it grew out of the right edge: turn it to the left
            side = side.transpose(Image.FLIP_LEFT_RIGHT)
        tall = H * (0.50 + 0.1 * rnd.random())
        if a[:3].mean() > 12:                    # cut off by the top of its picture: it runs out of the top of ours too
            tall = horizon + H * 0.055 + 30
        side = scaled(side, side.width * tall / side.height)
        side = graded(side, air, 0.07, 0.2)
        lay(out, side, int(W * (0.34 + 0.1 * rnd.random()) - side.width), int(horizon + H * 0.055 - side.height))
    if g:
        ground = graded(ground, air, 0.02, 0.18)
        x = -int((ground.width - W) / 2)
        # its far edge sits a little in the haze
        px = np.asarray(ground, np.float32).copy()
        rows = np.arange(ground.height, dtype=np.float32)
        thin = (0.34 * np.exp(-np.maximum(rows - (horizon - land), 0) / 150))[:, None, None]
        px[..., :3] = px[..., :3] * (1 - thin) + air * 255 * thin
        lay(out, Image.fromarray(np.clip(px, 0, 255).astype(np.uint8), "RGBA"), x, land)
    # Where the open sky ends: the first row, right of centre, that is mostly land.
    a = np.asarray(out.getchannel("A"), np.float32)[:, W // 2:] / 255
    bottom = int(np.argmax(a.mean(axis=1) > 0.6)) / H
    return sky, out, {"Sky": True, "SkyBottom": round(bottom, 3), "SkyShare": round(float(1 - np.asarray(out.getchannel("A")).mean() / 255), 3), "Removed": 0.0, "Ground": round(horizon / H, 3)}


def wrapped(canvas, img, x, y):
    """Lays a piece on a plate whose left and right edges meet."""
    x %= RW
    for off in (0, -RW):
        x0, x1 = max(0, -(x + off)), min(img.width, RW - (x + off))
        y0, y1 = max(0, -y), min(img.height, RH - y)
        if x1 > x0 and y1 > y0:
            canvas.alpha_composite(img.crop((x0, y0, x1, y1)), (x + off + x0, y + y0))


def strip(imgs, height, blend=300):
    """Pieces of the same height side by side round the whole plate, each fading into the next."""
    imgs = [i.resize((int(i.width * height / i.height), height), Image.LANCZOS) for i in imgs]
    k = (RW / len(imgs) + blend) / min(i.width for i in imgs)
    if k > 1:
        imgs = [scaled(i, i.width * k) for i in imgs]
        height = max(i.height for i in imgs)
    out = Image.new("RGBA", (RW, height), (0, 0, 0, 0))
    each = RW // len(imgs)
    acc, wsum = np.zeros((height, RW, 4), np.float32), np.zeros((1, RW, 1), np.float32)
    for n, i in enumerate(imgs):
        wide = each + blend
        o = (i.width - wide) // 2
        px = np.asarray(i.crop((o, 0, o + wide, i.height)), np.float32) / 255
        px[..., :3] *= px[..., 3:]
        ramp = np.clip(np.minimum(np.arange(wide), wide - 1 - np.arange(wide)) / blend, 0.001, 1)[None, :, None]
        cols = (np.arange(wide) + n * each - blend // 2) % RW
        acc[: px.shape[0], cols] += px * ramp
        wsum[:, cols] += ramp
    acc /= wsum
    acc[..., :3] /= np.maximum(acc[..., 3:], 1e-3)
    return Image.fromarray((np.clip(acc, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")


def footed(img):
    """A verge whose foot is cut to a straight, solid, lit line, and whose top never ends in the edge of its picture."""
    px = np.asarray(img, np.float32).copy()
    full = (px[..., 3] > 200).mean(axis=1) > 0.97
    lit = px[..., :3].mean(axis=(1, 2)) > 14
    good = np.flatnonzero(full & lit)
    px = px[: good[-1] - 6]
    if (px[:3, :, 3] > 40).mean() > 0.05:
        n = int(px.shape[0] * 0.4)
        px[:n, :, 3] *= (np.linspace(0, 1, n) ** 1.5)[:, None]
    return Image.fromarray(px.astype(np.uint8), "RGBA")


def shelf(img, under, over):
    """A ground piece scaled so its land is `under` tall, with up to `over` of the walls and trees that stand above its lip."""
    closes = lip(img)
    k = under / (img.height * (1 - closes))
    img = scaled(img, img.width * k)
    y = int(img.height * closes)
    out = Image.new("RGBA", (img.width, under + over), (0, 0, 0, 0))
    top = max(0, y - over)
    out.alpha_composite(img.crop((0, top, img.width, min(img.height, y + under))), (0, over - (y - top)))
    fade = np.ones(under + over, np.float32)
    fade[: over // 2] = np.linspace(0, 1, over // 2) ** 1.4
    out.putalpha(Image.fromarray((np.asarray(out.getchannel("A"), np.float32) * fade[:, None]).astype(np.uint8)))
    return out


def whole(name, kind):
    """The picks of a kind that stand clear of both sides of their picture, so they can stand anywhere."""
    def clear(i):
        a = np.asarray(Image.open(f"{CUT}/{name}-{kind}-{i}.png").getchannel("A"), np.float32) / 255
        return a[:, :3].mean() < 0.04 and a[:, -3:].mean() < 0.04
    return [i for i in picks(name, kind) if clear(i)]


def road(name, seed=0):
    """The three plates that go by behind the camp: far (sky and range), mid (the land and its landmarks), near (the verge)."""
    rnd = np.random.default_rng(3856 + sum(map(ord, name)))
    horizon = int(RH * 0.5)
    far = strip([Image.open(raw(name, "roadsky", i)).convert("RGBA") for i in (1, 2)], RH, 500).resize((RW, RH), Image.LANCZOS)
    band = np.asarray(far.convert("RGB"), np.float32)[int(RH * 0.3):int(RH * 0.5)] / 255
    air = np.percentile(band.reshape(-1, 3), 62, axis=0)
    x = 0
    for i in range(5):
        p = piece(name, "far", ALL[i % 4], bool(i % 2))
        p = graded(scaled(p, 900 + 500 * rnd.random()), air, 0.5, 0.35)
        wrapped(far, p, int(x), int(horizon - min(p.height * 0.7, RH * 0.24)))
        x += RW / 5
    px = np.asarray(far, np.float32).copy()
    rows = np.arange(RH, dtype=np.float32)
    a = np.where(rows > horizon, np.clip(0.55 + (rows - horizon) / 160, 0, 1), 0.55 * np.exp(-((rows - horizon) / 150) ** 2))[:, None, None]
    px[..., :3] = px[..., :3] * (1 - a) + air * 255 * 0.85 * a
    far = Image.fromarray(np.clip(px, 0, 255).astype(np.uint8), "RGBA").convert("RGB")
    mid = Image.new("RGBA", (RW, RH), (0, 0, 0, 0))
    for i, kind in enumerate(("mark", "side", "mark", "side", "mark")):
        got = whole(name, kind) or whole(name, "mark") or picks(name, "mark")
        p = piece(name, kind if whole(name, kind) else "mark", got[i % len(got)], bool(i % 2))
        p = scaled(p, p.width * (560 if kind == "mark" else 980) / p.height * (0.8 + 0.4 * rnd.random()))
        wrapped(mid, graded(p, air, 0.16, 0.25), int(RW * (i + 0.4 * rnd.random()) / 5), int(horizon + 70 - p.height * (0.86 if kind == "mark" else 0.95)))
    over = 330
    lands = [shelf(piece(name, "ground", i), RH - horizon + 30, over) for i in picks(name, "ground")[:4]]
    land = graded(strip(lands, RH - horizon + 30 + over, 420), air, 0.06, 0.2)
    wrapped(mid, land, 0, horizon - 30 - over)
    if not picks(name, "verge"):
        return far, mid, None
    near = Image.new("RGBA", (RW, RH), (0, 0, 0, 0))
    got = [footed(piece(name, "verge", i)) for i in picks(name, "verge")]
    while len(got) < 3:                        # few to choose from: they come round again, turned about
        got += [g.transpose(Image.FLIP_LEFT_RIGHT) for g in got]
    # every one stands on the foot of the frame
    tall = max(int(g.height * 1500 / g.width) for g in got)
    feet = []
    for g in got:
        g = scaled(g, 1500)
        f = Image.new("RGBA", (1500, tall), (0, 0, 0, 0))
        f.alpha_composite(g, (0, tall - g.height))
        feet.append(f)
    verge = graded(strip(feet, tall, 260), air, 0.0, 0.12)
    wrapped(near, verge, 0, RH - verge.height)
    return far, mid, near


def install_road(name):
    folder = os.path.join(RES, "Roads")
    os.makedirs(folder, exist_ok=True)
    first = os.path.join(folder, "tithe-moors-far-00.jpg.meta")
    for layer, img in zip(("far", "mid", "near"), road(name)):
        if img is None:
            continue
        path = os.path.join(folder, f"{ROADS[name]}-{layer}-00" + (".jpg" if layer == "far" else ".png"))
        img.save(path, **({"quality": 92} if layer == "far" else {"optimize": True}))
        if not os.path.exists(path + ".meta"):
            text = open(first, encoding="utf-8").read()
            with open(path + ".meta", "w", encoding="utf-8", newline="\n") as f:
                f.write(re.sub(r"(?m)^guid: \w+", "guid: " + uuid.uuid4().hex, text, count=1))
    return name


def lay(canvas, img, x, y):
    """alpha_composite that lets a piece hang off the canvas."""
    x0, y0 = max(0, -x), max(0, -y)
    x1, y1 = min(img.width, W - x), min(img.height, H - y)
    if x1 > x0 and y1 > y0:
        canvas.alpha_composite(img.crop((x0, y0, x1, y1)), (x + x0, y + y0))


def install(name, sky, plate):
    """Writes both plates over the old ones; the .meta moves with the file so its GUID and settings hold."""
    for folder, ext, img in (("Backgrounds", ".png", plate), ("Skies", ".jpg", sky)):
        base = os.path.join(RES, folder, name)
        for old in (".png", ".jpg"):
            if old != ext and os.path.exists(base + old):
                os.remove(base + old)
                if os.path.exists(base + old + ".meta"):
                    os.replace(base + old + ".meta", base + ext + ".meta")
        img.save(base + ext, **({"optimize": True} if ext == ".png" else {"quality": 92}))


def build_one(job):
    name, n, dry = job
    sky, plate, info = compose(name, n)
    whole = Image.alpha_composite(sky.resize((W, H), Image.LANCZOS).convert("RGBA"), plate)
    if name in INTERIOR:                       # a hall has no sky for the Somnolith to hang in: one flat picture
        info = {"Sky": False, "Why": "interior"}
        if not dry:
            whole.convert("RGB").save(os.path.join(RES, "Backgrounds", f"{name}-{n:02d}.jpg"), quality=92)
    elif not dry:
        install(f"{name}-{n:02d}", sky, plate)
    return whole.resize((192, 384), Image.LANCZOS), info


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("sets", nargs="*")
    ap.add_argument("--key", action="store_true")
    ap.add_argument("--build", action="store_true")
    ap.add_argument("--roads", action="store_true", help="also write the camp road's plates")
    ap.add_argument("--dry", action="store_true")
    ap.add_argument("--sheet")
    ap.add_argument("--per", type=int, help="only the first N of each set (with --dry)")
    args = ap.parse_args()
    names = args.sets or list(COUNT)
    if args.key:
        key_all(names)
    if args.roads:
        with ProcessPoolExecutor(4) as pool:
            for name in pool.map(install_road, [n for n in names if n in ROADS]):
                print("road", name, flush=True)
    if not args.build:
        return 0
    path = os.path.join(RES, "Content", "backdroplayers.json")
    layers = json.load(open(path, encoding="utf-8-sig"))
    rows = []
    for name in names:
        row = []
        with ProcessPoolExecutor(8) as pool:
            for n, (thumb, info) in enumerate(pool.map(build_one, [(name, n, args.dry) for n in range(min(COUNT[name], args.per or 99))])):
                row.append(thumb)
                if not args.dry:
                    layers[f"{name}-{n:02d}"] = info
        rows.append(row)
        print(name, len(row))
    if not args.dry:
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            json.dump(layers, f, indent=2)
            f.write("\n")
    if args.sheet:
        sheet = Image.new("RGB", (max(map(len, rows)) * 196, len(rows) * 388), (255, 0, 255))
        for r, row in enumerate(rows):
            for c, i in enumerate(row):
                sheet.paste(i.convert("RGB"), (c * 196 + 2, r * 388 + 2))
        sheet.save(args.sheet)
    return 0


if __name__ == "__main__":
    sys.exit(main())
