"""GG-T2900: the UI and road sound cues from Kenney's CC0 audio packs (kenney.nl: Interface Sounds, UI Audio, RPG Audio,
Impact Sounds, Digital Audio; CC0 1.0, public domain dedication, credit optional) -> Resources/Audio/Sfx/<stem>-NN.ogg
plus a .meta for each new file. Each source goes through tools/sfx_import.process: mono 44.1 kHz, silence trimmed, cut
to the class's max with a fade, loudness-normalized (BS.1770) under a true-peak ceiling, OGG Vorbis q4. CUES below is
the provenance record (cue -> Kenney pack and file, in variant order); the game's Audio.Sfx adds per-play pitch and
gain jitter on top. The packs are downloaded by hand from kenney.nl and unzipped, one folder per pack, under <src-root>.
Writes the SOURCES.md rows to <rows-out>.

    py -3.12 -I tools/sfx_src/ui_road_cc0.py <repo> <src-root> <rows-out>
"""
import os, sys, uuid

repo, src, rows_out = sys.argv[1], sys.argv[2], sys.argv[3]
sys.path.insert(0, os.path.join(repo, "tools"))
import sfx_import  # noqa: E402
import asset_names  # noqa: E402

UI = {"lufs": -22, "max": 0.6, "peak": -3.0}
STEP = {"lufs": -24, "max": 0.4, "peak": -3.0}
SOFT = {"lufs": -20, "max": 1.0}
STING = {"lufs": -18, "max": 1.6}

PACK = {"i": "interface-sounds", "u": "ui-audio", "r": "rpg-audio", "m": "impact-sounds", "d": "digital-audio"}
CUES = {
    "ui.click": (UI, ["u:click1", "u:click2", "u:click3", "u:click4", "u:click5"]),
    "ui.select": (UI, ["i:select_001", "i:select_002", "i:select_003", "i:select_004", "i:select_005"]),
    "ui.confirm": (UI, ["i:confirmation_001", "i:confirmation_002", "i:confirmation_003"]),
    "ui.cancel": (UI, ["i:back_001", "i:back_002", "i:back_003"]),
    "ui.menu.open": (UI, ["i:open_001", "i:open_002", "i:open_003"]),
    "ui.menu.close": (UI, ["i:close_001", "i:close_002", "i:close_003"]),
    "ui.buy": (UI, ["r:handleCoins", "r:handleCoins2"]),
    "ui.equip": (UI, ["r:beltHandle1", "r:beltHandle2", "r:clothBelt"]),
    "ui.hex.add": (UI, ["i:pluck_001", "i:pluck_002", "i:drop_001"]),
    "ui.hex.buy": (SOFT, ["i:confirmation_004", "i:maximize_004"]),
    "road.step": (STEP, ["r:footstep00", "r:footstep01", "r:footstep02", "r:footstep03", "r:footstep04"]),
    "road.arrive": (SOFT, ["m:impactSoft_medium_000", "m:impactSoft_medium_001", "m:impactSoft_medium_002"]),
    "road.camp": (SOFT, ["r:chop", "m:impactPlank_medium_000"]),
    "road.rest": (SOFT, ["r:cloth3", "r:cloth4"]),
    "item.chest": (SOFT, ["r:metalLatch", "r:doorOpen_1"]),
    "story.level_up": (STING, ["m:impactBell_heavy_000", "m:impactBell_heavy_001", "m:impactBell_heavy_002"]),
    "story.skill_find": (STING, ["i:glass_001", "i:glass_002"]),
    "battle.clutch": (STING, ["d:threeTone1", "d:threeTone2"]),
}

META = open(os.path.join(repo, "Assets/Convergence/Resources/Audio/Sfx/battle-move-03.ogg.meta"), encoding="utf-8").read()
out_dir = os.path.join(repo, "Assets", "Convergence", "Resources", "Audio", "Sfx")
rows = []
for cue, (cls, files) in CUES.items():
    stem = asset_names.stem(*cue.split("."))
    for n, f in enumerate(files):
        pk, name = f.split(":")
        path = os.path.join(src, PACK[pk], "Audio", name + ".ogg")
        out = asset_names.file(stem, n) + ".ogg"
        dest = os.path.join(out_dir, out)
        secs, lufs = sfx_import.process(path, cls, dest, 4)
        meta = dest + ".meta"
        if not os.path.exists(meta):
            with open(meta, "w", encoding="utf-8", newline="\n") as m:
                m.write(META.replace("5c33dd59311c55947abb94d671ab6b34", uuid.uuid4().hex))
        rows.append(f"| {out} | {cue} | Kenney {PACK[pk].replace('-', ' ').title()} | {name}.ogg | CC0 1.0 |")
        print(f"{out:28} {secs:5.2f}s {lufs:6.1f} LUFS  <- {PACK[pk]}/{name}")
open(rows_out, "w", encoding="utf-8").write("\n".join(rows) + "\n")
