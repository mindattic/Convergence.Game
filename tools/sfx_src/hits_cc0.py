"""CC0 attack-type hit sounds (GG-T2898): builds the 36 battle-hit-<type>-NN.ogg that Content/attacktypes.json names
(docs/AUDIO_ATTACK_TYPES.md) from CC0 packs on opengameart.org. Each variant is one or more layers (a short whoosh in
front of a thunk, three quick cloth tears for a claw rake, ...), each optionally windowed and resampled (pitch and speed
together); the mix is trimmed, cut to 0.6 s, loudness-normalized to -16 LUFS under -1 dBTP (tools/loudness) and written
as mono 44.1 kHz OGG Vorbis q4. Every pack below is CC0 1.0, so the output is committed to this public repo; each
file's sources are rows of tools/sfx_src/hits_cc0_sources.md (this tool prints them to <out>/sources.md).

Download the packs (PACKS: each zip unpacked into its own folder named by the key) into a folder outside the repo,
then, the downloads being untrusted data, run with paths as arguments:

    py -3.12 tools/sfx_src/hits_cc0.py <download dir> <out dir>

and copy <out>/*.ogg into Assets/Convergence/Resources/Audio/Sfx. Needs ffmpeg, numpy, scipy.
"""
import os, sys, json
TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, TOOLS)
import numpy as np
import sfx_import as si, loudness
RATE = si.RATE
OGA = "https://opengameart.org/content/"
# key -> (pack, author, page); combat150 files carry their original source in the _sNN suffix (its LICENSES.txt).
PACKS = {
 "combat150": ("150 Combat Sound Effects", "untamedpixels", OGA + "150-combat-sound-effects"),
 "rpg": ("50 RPG Sound Effects (RPG Audio)", "Kenney", OGA + "50-rpg-sound-effects"),
 "rpg80": ("80 CC0 RPG SFX", "rubberduck", OGA + "80-cc0-rpg-sfx"),
 "bfh": ("75 CC0 breaking/falling/hit SFX", "rubberduck", OGA + "75-cc0-breaking-falling-hit-sfx"),
 "creature80": ("80 CC0 creature SFX", "rubberduck", OGA + "80-cc0-creature-sfx"),
 "sword": ("20 Sword Sound Effects (Attacks and Clashes)", "StarNinjas", OGA + "20-sword-sound-effects-attacks-and-clashes"),
 "swish": ("Swishes Sound Pack", "artisticdude", OGA + "swishes-sound-pack"),
 "asp": ("RPG Sound Pack", "artisticdude", OGA + "rpg-sound-pack"),
 "thwack": ("Thwack Sounds", "Antum Deluge", OGA + "thwack-sounds"),
 "bite": ("Crunchy Bite", "fvcalderan", OGA + "crunchy-bite"),
}
ORIGIN = {"_s01": "CoMiGo, Bleeps and Bloops", "_s02": "Kenney, Impact Sounds", "_s03": "Kenney, RPG Audio",
          "_s05": "Kronbits, 200 Free SFX", "_s08": "lentikula, Healing Spell Impacts"}
DL = sys.argv[1]; OUT = sys.argv[2]
C = "combat150/01_combat_melee/"; M = "combat150/04_magic_spells/"
KS2 = C + "knife_slice2_48kHz_16bit_0.56s_d1b73212_s03.wav"; KS = C + "knife_slice_48kHz_16bit_0.51s_9438a1db_s03.wav"
def PM(n): return C + {0:"impact_punch_medium_000_48kHz_16bit_0.36s_bd322da3_s02.wav",1:"impact_punch_medium_001_48kHz_16bit_0.35s_bfeb7339_s02.wav",2:"impact_punch_medium_002_48kHz_16bit_0.42s_212c5895_s02.wav",3:"impact_punch_medium_003_48kHz_16bit_0.36s_a434f34d_s02.wav",4:"impact_punch_medium_004_48kHz_16bit_0.44s_0fa50bbe_s02.wav"}[n]
def PH(n): return C + {0:"impact_punch_heavy_000_48kHz_16bit_0.65s_8fb58ba7_s02.wav",1:"impact_punch_heavy_001_48kHz_16bit_0.54s_fb104b0a_s02.wav",2:"impact_punch_heavy_002_48kHz_16bit_0.46s_565485a1_s02.wav",4:"impact_punch_heavy_004_48kHz_16bit_0.54s_b437d453_s02.wav"}[n]
SW = lambda n: f"swish/swishes/swish-{n}.wav"
BEE = "asp/RPG Sound Pack/NPC/beetle/"
SWD = "sword/sword - StarNinjas/"
# layer = (source, at seconds, gain dB, rate factor (>1 higher and shorter), source start s, source length s or None)
V = {
 "slash": [[(KS2,0,0,1,0,None)],
           [(KS,0,0,1,0.15,None)],
           [(SWD+"sword.6.ogg",0,0,1,0,None)],
           [(SWD+"sword.3.ogg",0,0,1,0.17,None),(f"rpg/OGG/chop.ogg",0.04,-6,1.1,0.03,None)]],
 "pierce": [[(SW(13),0,-4,1.2,0,None),(PM(2),0.04,0,1.3,0.02,None)],
            [(SW(12),0,-4,1.2,0,None),(PM(4),0.04,0,1.25,0.02,None),("rpg80/blade_01.ogg",0.05,-8,1,0.07,None)],
            [(SW(11),0,-4,1.1,0,None),("rpg/OGG/chop.ogg",0.04,0,1.2,0.04,None)],
            [(SW(10),0,-4,1.2,0,None),(C+"Impact_01_s01.wav",0.04,-2,1.3,0,None),("rpg/OGG/drawKnife1.ogg",0.06,-10,1.2,0.15,0.2)]],
 "blunt": [[(PM(1),0,0,1,0,None)],
           [(PM(3),0,0,1,0,None)],
           [(PH(2),0,0,1.1,0,None)],
           [(PM(0),0,0,1,0,None),("bfh/bfh1_wood_hit_03.ogg",0,-6,1,0,None)]],
 "slam": [[(PH(0),0,0,0.7,0,None),("bfh/bfh1_falling_01.ogg",0,-4,1,0,None)],
          [(PH(4),0,0,0.65,0,None),("bfh/bfh1_hit_02.ogg",0,-4,0.8,0.03,None)],
          [(PH(1),0,0,0.7,0,None),("bfh/bfh1_falling_03.ogg",0,-4,0.9,0,None)]],
 "claw": [[("rpg/OGG/cloth2.ogg",0,0,1.3,0.07,0.09),("rpg/OGG/cloth3.ogg",0.06,-2,1.3,0.13,0.09),("rpg/OGG/cloth4.ogg",0.12,-4,1.3,0.06,0.12),(KS2,0,-12,1.2,0,0.2)],
          [("rpg/OGG/cloth4.ogg",0,0,1.4,0.06,0.09),("rpg/OGG/cloth1.ogg",0.055,-2,1.4,0.1,0.09),("rpg/OGG/cloth2.ogg",0.11,-4,1.4,0.07,0.12)],
          [("rpg/OGG/cloth3.ogg",0,0,1.25,0.13,0.09),("rpg/OGG/cloth4.ogg",0.06,-2,1.25,0.06,0.09),("rpg/OGG/cloth1.ogg",0.12,-4,1.25,0.1,0.13),(PM(3),0,-12,1.2,0,None)],
          [("rpg/OGG/cloth1.ogg",0,0,1.35,0.1,0.08),("rpg/OGG/cloth3.ogg",0.05,-2,1.35,0.13,0.08),("rpg/OGG/cloth2.ogg",0.10,-3,1.35,0.07,0.08),("rpg/OGG/cloth4.ogg",0.15,-5,1.35,0.06,0.12)]],
 "bite": [[("creature80/grunt_01.ogg",0,-9,1.1,0.30,0.08),("bite/crunchybite.ogg",0.06,0,1,0,None)],
          [("creature80/eat_04.ogg",0,0,1,0.10,None),(PM(1),0.05,-10,0.9,0,None)],
          [("creature80/grunt_01.ogg",0,-10,1.2,0.30,0.07),("creature80/eat_02.ogg",0.05,0,1,0.08,None)]],
 "sting": [[(BEE+"bite-small.wav",0,0,1.1,0,None),("creature80/spit_03.ogg",0.05,-10,1.3,0.01,None)],
           [(BEE+"bite-small2.wav",0,0,1.1,0.09,None),("creature80/spit_03.ogg",0.05,-12,1.5,0.01,None)],
           [(BEE+"bite-small3.wav",0,0,1.2,0.03,None),("creature80/spit_01.ogg",0.06,-12,1.4,0.08,0.2)]],
 "lash": [[(SW(1),0,-2,1.1,0,None),("thwack/PCM/thwack-02.wav",0.045,0,1.2,0,None)],
          [(SW(5),0,-2,1.15,0,None),("thwack/PCM/thwack-03.wav",0.04,0,1.1,0,None)],
          [(SW(7),0,-2,1.1,0,None),("thwack/PCM/thwack-05.wav",0.045,0,1.15,0,None)]],
 "projectile": [[(SW(10),0,-6,1.4,0,None),("bfh/bfh1_wood_hit_02.ogg",0.035,0,1,0.03,None)],
                [(SW(13),0,-6,1.5,0,None),("bfh/bfh1_wood_hit_01.ogg",0.03,0,1.05,0.01,None)],
                [(SW(2),0,-6,1.4,0,None),("bfh/bfh1_wood_hit_03.ogg",0.035,0,1,0,None)],
                [(SW(11),0,-6,1.4,0,None),("thwack/PCM/thwack-06.wav",0.035,-2,1.3,0,None),("bfh/bfh1_wood_hit_02.ogg",0.035,-4,0.85,0.03,None)]],
 "magic": [[(M+"EnergyZap_s01.wav",0,0,1,0,None)],
           [(M+"ElectroZap_s01.wav",0,0,1,0,None),(M+"Retro Charge Magic 11_s05.wav",0.05,-10,1.2,0.5,0.5)],
           [(M+"HeavyZap_s01.wav",0,0,1.1,0,None)],
           [(M+"EnergyZap_s01.wav",0,0,0.85,0,None),(M+"Healing Spell Impact 1_s08.wav",0.02,-6,1,0.62,0.5)]],
}
def load(src, rate, start, length):
    x = si.decode_mono(os.path.join(DL, src))
    x = x[int(start*RATE):]
    if length: x = x[:int(length*RATE)]
    if rate != 1:
        n = int(len(x)/rate); x = np.interp(np.arange(n)*rate, np.arange(len(x)), x)
    f = min(len(x), int(0.004*RATE))
    if f > 1: x[:f] *= np.linspace(0,1,f); x[-f:] *= np.linspace(1,0,f)
    return x
rows, lines = [], []
for t, vs in V.items():
    for i, layers in enumerate(vs):
        parts = [(int(at*RATE), load(s, r, st, ln)*10**(g/20)) for s, at, g, r, st, ln in layers]
        n = max(a+len(p) for a, p in parts); y = np.zeros(n)
        for a, p in parts: y[a:a+len(p)] += p
        y = si.trim_silence(y, 45.0, pre=0.003, post=0.04)
        y = si.cut(y, 0.6)
        y = loudness.normalize(y, RATE, target=-16.0, ceiling=-1.0)
        name = f"battle-hit-{t}-{i:02d}"
        si.encode(y, os.path.join(OUT, name + ".ogg"), 4)
        rows.append({"file": name, "seconds": round(len(y)/RATE,3), "lufs": round(loudness.loudness(y, RATE),1),
                     "sources": [s for s, *_ in layers]})
        print(name, rows[-1]["seconds"], rows[-1]["lufs"], [os.path.basename(s) for s, *_ in layers])
        srcs, pages = [], []
        for s, at, g, r, st, ln in layers:
            pack, author, page = PACKS[s.split("/")[0]]
            origin = next((o for k, o in ORIGIN.items() if k in s), None)
            srcs.append(os.path.basename(s) + (f" ({origin})" if origin else "") + (f" pitch x{r}" if r != 1 else "")
                        + (f" {g:+d} dB" if g else "") + (f" at {int(at * 1000)} ms" if at else ""))
            pages.append(f"\"{pack}\" by {author} ({page})")
        lines.append(f"| {name}.ogg | {'; '.join(srcs)} | {'; '.join(dict.fromkeys(pages))} | CC0 1.0 | "
                     f"layered, trimmed, mono, -16 LUFS |")
open(os.path.join(OUT, "sources.md"), "w", encoding="utf-8").write("\n".join(lines) + "\n")
