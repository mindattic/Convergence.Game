"""GG-T3404's elemental reads, synthesized (no samples) -> Resources/Audio/Sfx/ plus a .meta for each new file:
battle-weak-00/01.ogg, a weak hit's bright two-note ring over a low thump (a rising fifth, so it says "yes" over any
blow); battle-resist-00/01.ogg, a short dull clink with the top taken off; battle-reveal-00.ogg, the two-bell chime a
foe's "?" flips with. Seeded, so every run writes the same samples. Loudness-normalized (tools/loudness, BS.1770) under
a -1 dBFS true-peak ceiling, then OGG Vorbis q4 (tools/sfx_import.encode).

    py -3.12 -I tools/sfx_src/weakness_synth.py <repo>
"""
import os, sys, uuid

repo = sys.argv[1]
sys.path.insert(0, os.path.join(repo, "tools"))
import sfx_import  # noqa: E402  (first: it puts the user site back for numpy)
import numpy as np  # noqa: E402
import loudness  # noqa: E402

RATE = sfx_import.RATE
SFX = os.path.join(repo, "Assets", "Convergence", "Resources", "Audio", "Sfx")


def tone(n, at, hz, decay, partials, attack=0.002):
    """One struck note: (ratio, level) partials, the higher ones dying faster."""
    t = np.arange(n) / RATE - at
    on = t >= 0
    t = np.where(on, t, 0.0)
    x = sum(a * np.exp(-t * r ** 0.5 / decay) * np.sin(2 * np.pi * hz * r * t) for r, a in partials)
    return x * np.minimum(1.0, t / attack) * on


def noise(n, rng, decay, soft):
    """A burst of noise, smoothed over `soft` samples to dull it."""
    x = np.convolve(rng.standard_normal(n), np.ones(soft) / soft, "same")
    return x * np.exp(-np.arange(n) / RATE / decay)


RING = [(1, 1.0), (2.0, 0.5), (3.01, 0.3), (4.2, 0.18), (5.4, 0.1)]
DULL = [(1, 1.0), (2.32, 0.45), (3.9, 0.15)]
BELL = [(1, 1.0), (2.0, 0.35), (2.76, 0.25), (5.4, 0.08)]


def weak(root, rng):
    n = int(0.6 * RATE)
    t = np.arange(n) / RATE
    thump = np.exp(-t / 0.06) * np.sin(2 * np.pi * (70 * t + 90 * 0.03 * (1 - np.exp(-t / 0.03))))
    return 0.9 * thump + 0.5 * noise(n, rng, 0.012, 2) + 0.7 * tone(n, 0.0, root, 0.10, RING) + tone(n, 0.07, root * 1.5, 0.20, RING)


def resist(root, rng):
    n = int(0.28 * RATE)
    return tone(n, 0.0, root, 0.045, DULL) + 0.8 * noise(n, rng, 0.015, 24)


def reveal(root, rng):
    n = int(0.9 * RATE)
    return 0.8 * tone(n, 0.0, root, 0.22, BELL, 0.004) + tone(n, 0.11, root * 4 / 3, 0.32, BELL, 0.004)


# file -> (maker, root Hz, LUFS)
SOUNDS = {
    "battle-weak-00": (weak, 880.0, -15), "battle-weak-01": (weak, 932.3, -15),
    "battle-resist-00": (resist, 392.0, -19), "battle-resist-01": (resist, 349.2, -19),
    "battle-reveal-00": (reveal, 1174.7, -18),
}

for i, (name, (make, root, lufs)) in enumerate(SOUNDS.items()):
    x = make(root, np.random.default_rng(3404 + i))
    fade = int(0.05 * RATE)
    x[-fade:] *= np.linspace(1.0, 0.0, fade)
    x = np.tanh(1.2 * x / float(np.max(np.abs(x))))
    dest = os.path.join(SFX, name + ".ogg")
    sfx_import.encode(loudness.normalize(x, RATE, target=lufs, ceiling=-1.0), dest, 4)
    if not os.path.exists(dest + ".meta"):
        meta = open(os.path.join(SFX, "battle-clang-00.ogg.meta"), encoding="utf-8").read().splitlines()
        meta[1] = "guid: " + uuid.uuid4().hex
        open(dest + ".meta", "w", encoding="utf-8", newline="\n").write("\n".join(meta) + "\n")
    y = sfx_import.decode_mono(dest)
    print(f"{name}.ogg {y.size / RATE:.2f} s, peak {20 * np.log10(np.max(np.abs(y))):.1f} dBFS")
