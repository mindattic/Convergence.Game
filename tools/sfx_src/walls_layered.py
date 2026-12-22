"""GG-T3297: the armor wall's own hit and break sounds, layered from sounds already in Resources/Audio/Sfx (MindAttic's
own synthesized files and the CC0 ones SOURCES.md lists) -> battle-wall-hit-NN.ogg and battle-wall-break-NN.ogg plus a
.meta for each new file. A hit is one short ring of an anvil over a dull body thud; a break is a slam, a deep plate ring
and loose steel tumbling after it. Mixed mono at 44.1 kHz, loudness-normalized (BS.1770), OGG Vorbis q4.
LAYERS below is the provenance record. Writes the SOURCES.md rows to stdout.

    py -3.12 tools/sfx_src/walls_layered.py
"""
import os, sys, uuid

import numpy as np

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(REPO, "tools"))
import loudness  # noqa: E402
import sfx_import  # noqa: E402

SFX = os.path.join(REPO, "Assets", "Convergence", "Resources", "Audio", "Sfx")
RATE = sfx_import.RATE
ANVIL = ("camp-repair-00", 0.395)  # the third, ringing tap of the anvil

# output -> (seconds, LUFS, [(file or (file, start seconds), pitch, gain dB, delay seconds)])
LAYERS = {
    "battle-wall-hit-00": (0.4, -16, [(ANVIL, 1.2, 0, 0), ("battle-hit-blunt-02", 0.85, -7, 0)]),
    "battle-wall-hit-01": (0.4, -16, [(ANVIL, 1.1, 0, 0), ("battle-hit-blunt-00", 0.85, -7, 0)]),
    "battle-wall-hit-02": (0.4, -16, [(ANVIL, 1.32, 0, 0), ("battle-hit-blunt-01", 0.80, -7, 0)]),
    "battle-wall-break-00": (1.1, -14, [("battle-ko-00", 0.85, -2, 0), ("battle-crit-03", 0.55, -2, 0.01), ("battle-turn-03", 0.6, -4, 0.01), (ANVIL, 1.1, -5, 0.03), (ANVIL, 0.5, -5, 0.02),
                                        ("battle-turn-03", 0.7, -7, 0.16), (ANVIL, 1.25, -9, 0.27), ("battle-turn-03", 0.85, -10, 0.41), (ANVIL, 1.5, -13, 0.55)]),
    "battle-wall-break-01": (1.1, -14, [("battle-ko-01", 0.85, -2, 0), ("battle-crit-03", 0.60, -2, 0.01), ("battle-turn-03", 0.6, -4, 0.01), (ANVIL, 1.1, -5, 0.03), (ANVIL, 0.46, -5, 0.02),
                                        (ANVIL, 1.35, -8, 0.14), ("battle-turn-03", 0.75, -8, 0.30), (ANVIL, 1.15, -11, 0.38), ("battle-turn-03", 0.9, -12, 0.58)]),
}

# The CC0 pack behind each one's borrowed files, by "is it a hit"
PACKS = {True: '"150 Combat Sound Effects" by untamedpixels (https://opengameart.org/content/150-combat-sound-effects)',
         False: '"100 CC0 SFX" by rubberduck (https://opengameart.org/content/100-cc0-sfx)'}


def layer(src, pitch):
    name, start = src if isinstance(src, tuple) else (src, 0.0)
    x = sfx_import.decode_mono(os.path.join(SFX, name + ".ogg"))[int(start * RATE):]
    n = int(x.size / pitch)
    y = np.interp(np.arange(n) * pitch, np.arange(x.size), x)
    return y / max(1e-6, float(np.max(np.abs(y))))


for out, (seconds, lufs, parts) in LAYERS.items():
    mix = np.zeros(int(seconds * RATE))
    for src, pitch, db, delay in parts:
        y, at = layer(src, pitch), int(delay * RATE)
        n = min(y.size, mix.size - at)
        mix[at:at + n] += y[:n] * 10 ** (db / 20)
    fade = int(0.08 * RATE)
    mix[-fade:] *= np.linspace(1.0, 0.0, fade)
    mix = np.tanh(1.2 * mix / float(np.max(np.abs(mix))))  # rounds the first peak so the ring carries the loudness
    dest = os.path.join(SFX, out + ".ogg")
    sfx_import.encode(loudness.normalize(mix, RATE, target=lufs, ceiling=-1.0), dest, 4)
    if not os.path.exists(dest + ".meta"):
        meta = open(os.path.join(SFX, "battle-clang-00.ogg.meta"), encoding="utf-8").read().splitlines()
        meta[1] = "guid: " + uuid.uuid4().hex
        open(dest + ".meta", "w", encoding="utf-8", newline="\n").write("\n".join(meta) + "\n")
    files = ", ".join(sorted({(s[0] if isinstance(s, tuple) else s) + ".ogg" for s, *_ in parts}))
    print(f"| {out}.ogg | {files} | {PACKS['hit' in out]} | CC0 1.0 | layered, pitched, loudness-normalized by tools/sfx_src/walls_layered.py; camp-repair is MindAttic's own |")
