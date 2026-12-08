"""iOS app icons without alpha (GG-T1533).

    python tools/make_ios_icons.py   # writes Assets/Convergence/AppIcon/app-icon-ios-SIZE-00.png (+ .meta)

The App Store rejects an app icon with an alpha channel, and the master (app-icon-00.png, from
Convergence.Studio/tools/make_app_icon.py) is RGBA. This flattens the master onto its own background colour (the
top-left pixel) and writes an RGB PNG at every pixel size an iOS icon slot asks for; ConvergenceBuild.ApplyAppIcons
assigns them. Rerun it whenever the master changes. A new file gets a .meta copied from the master's with a fresh guid.
"""
import os, re, uuid

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ICON_DIR = os.path.join(ROOT, "Assets", "Convergence", "AppIcon")
MASTER = os.path.join(ICON_DIR, "app-icon-00.png")

# iPhone and iPad App, Spotlight, Settings and Notification slots at each scale, and the 1024 App Store icon.
SIZES = [20, 29, 40, 58, 60, 76, 80, 87, 120, 152, 167, 180, 1024]


def main():
    master = Image.open(MASTER).convert("RGBA")
    background = master.getpixel((0, 0))[:3]
    flat = Image.new("RGB", master.size, background)
    flat.paste(master, mask=master.getchannel("A"))
    for size in SIZES:
        out = os.path.join(ICON_DIR, f"app-icon-ios-{size}-00.png")
        icon = flat if size == flat.width else flat.resize((size, size), Image.LANCZOS)
        icon.save(out, optimize=True)
        if not os.path.exists(out + ".meta"):
            meta = open(MASTER + ".meta", encoding="utf-8").read()
            meta = re.sub(r"^guid: \w+", "guid: " + uuid.uuid4().hex, meta, count=1, flags=re.M)
            open(out + ".meta", "w", encoding="utf-8", newline="\n").write(meta)
        print(f"{os.path.relpath(out, ROOT)} {size}x{size} RGB on #{bytes(background).hex().upper()}")


if __name__ == "__main__":
    main()
