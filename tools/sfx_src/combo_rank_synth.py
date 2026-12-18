"""GG-T852's combo rank stabs, synthesized (no samples): combo.rank.d .. combo.rank.sss -> Resources/Audio/Sfx/
combo-rank-<rank>-00.ogg plus a .meta for each new file. Each rank is a short brass-like chord stab, hotter from D up
to SSS: higher root, more chord tones, brighter partials, a longer ring, and from S up a shimmer on top. Seeded, so
every run writes the same samples. Loudness-normalized (tools/loudness, BS.1770) under a -3 dBFS true-peak ceiling,
quieter at D and louder at SSS, then OGG Vorbis q4 (tools/sfx_import.encode).

    py -3.12 -I tools/sfx_src/combo_rank_synth.py <repo>
"""
import os, sys, uuid

repo = sys.argv[1]
sys.path.insert(0, os.path.join(repo, "tools"))
import sfx_import  # noqa: E402  (first: it puts the user site back for numpy)
import numpy as np  # noqa: E402
import loudness  # noqa: E402
import asset_names  # noqa: E402

RATE = sfx_import.RATE

# rank -> (root Hz, chord semitones, partials, seconds, LUFS target, shimmer)
RANKS = {
    "d": (196.0, [0, 7], 3, 0.45, -22, False),
    "c": (220.0, [0, 4, 7], 4, 0.50, -21, False),
    "b": (246.9, [0, 4, 7], 5, 0.55, -20, False),
    "a": (261.6, [0, 4, 7, 12], 6, 0.65, -19, False),
    "s": (293.7, [0, 4, 7, 12], 7, 0.80, -18, True),
    "ss": (329.6, [0, 4, 7, 11, 14], 8, 0.95, -17, True),
    "sss": (392.0, [0, 4, 7, 12, 16, 19], 9, 1.15, -16, True),
}


def stab(root, chord, partials, seconds, shimmer, rng):
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    attack = np.minimum(1.0, t / 0.012)
    body = np.exp(-t * (3.2 / seconds))
    x = np.zeros(n)
    for i, semi in enumerate(chord):
        f = root * 2 ** (semi / 12)
        detune = 1 + (rng.random() - 0.5) * 0.004
        for k in range(1, partials + 1):
            # Brass-ish: odd and even partials, rolling off, each higher one dying faster.
            amp = 1.0 / k ** 1.3
            x += amp * np.exp(-t * k * 0.9 / seconds) * np.sin(2 * np.pi * f * detune * k * t + rng.random() * 6.28)
    # A short pitch blip at the onset gives it the "hit" of an announcer stab.
    blip = np.exp(-t / 0.03) * np.sin(2 * np.pi * root * 4 * t)
    x = (x / len(chord) + 0.35 * blip) * attack * body
    if shimmer:
        sh = np.zeros(n)
        for semi in (24, 28, 31):
            f = root * 2 ** (semi / 12)
            sh += np.sin(2 * np.pi * f * t) * (0.5 + 0.5 * np.sin(2 * np.pi * 9 * t + rng.random() * 6.28))
        x += 0.18 * sh * np.minimum(1.0, t / 0.05) * np.exp(-t * (2.0 / seconds))
    f = int(0.03 * RATE)
    x[-f:] *= np.linspace(1.0, 0.0, f)
    return x


META = open(os.path.join(repo, "Assets/Convergence/Resources/Audio/Sfx/battle-move-03.ogg.meta"), encoding="utf-8").read()
out_dir = os.path.join(repo, "Assets", "Convergence", "Resources", "Audio", "Sfx")
rng = np.random.default_rng(852)
for rank, (root, chord, partials, seconds, lufs, shimmer) in RANKS.items():
    x = stab(root, chord, partials, seconds, shimmer, rng)
    y = loudness.normalize(x, RATE, target=float(lufs), ceiling=-3.0)
    dest = os.path.join(out_dir, asset_names.file(asset_names.stem("combo", "rank", rank), 0) + ".ogg")
    sfx_import.encode(y, dest, 4)
    meta = dest + ".meta"
    if not os.path.exists(meta):
        with open(meta, "w", encoding="utf-8", newline="\n") as m:
            m.write(META.replace("5c33dd59311c55947abb94d671ab6b34", uuid.uuid4().hex))
    print(f"{os.path.basename(dest):24} {y.size / RATE:5.2f}s {loudness.loudness(y, RATE):6.1f} LUFS")
