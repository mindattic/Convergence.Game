"""Release gate for a built .aab (GG-T1516): every native library is arm64-v8a only with 16 KB aligned ELF LOAD
segments (Play's page-size rule for apps targeting Android 15+), and the merged manifest asks only for permissions
listed in docs/legal/play-data-safety.md (the backticked names in its Permissions row are the allowlist).
GG-T2027: also reports the screen values the device matrix needs (max aspect, resizeable activity, display cutout mode)
and fails when the max aspect is below --min-aspect (default 2.6, the Galaxy Z Fold cover's 23.1:9) on an activity that
isn't resizeable.
GG-T3081: --product FallOfSomnolith|Prologue (tools/build.ps1 -Product) picks Build/AndroidRelease/<Product>.aab and
fails when the manifest package is not that product's AndroidPackage in products.json, so a bundle can't ship under
the other product's id. With only a path, the product is read from the file name (<Product>.aab) when it names one.
Usage: python tools/check_aab.py [AAB] [--product FallOfSomnolith|Prologue] [--bundletool JAR] [--java EXE]
Without --bundletool/--java, uses the newest Unity Hub editor's AndroidPlayer tools.
GG-T3586: lib*.dat.so files (Unity's IL2CPP data, e.g. libil2cpp-global-metadata.dat.so) are metadata packed under a
.so name, not code, so they are exempt from the ELF/16 KB check by name; every other .so is still checked."""
import argparse, glob, os, re, struct, subprocess, sys, zipfile
import xml.etree.ElementTree as ET

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import release_products  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DOC = os.path.join(ROOT, "docs", "legal", "play-data-safety.md")
PAGE = 16384
ANDROID_NS = "{http://schemas.android.com/apk/res/android}"


def allowed_permissions(doc=DOC):
    with open(doc, encoding="utf-8") as f:
        row = next((l for l in f if l.startswith("| Permissions |")), None)
    if row is None:
        raise SystemExit(f"no '| Permissions |' row in {doc}")
    names = re.findall(r"`([A-Za-z0-9_.]+)`", row)
    return {n if "." in n else "android.permission." + n for n in names}


def load_segment_aligns(data):
    if data[:4] != b"\x7fELF":
        return None
    is64 = data[4] == 2
    le = "<" if data[5] == 1 else ">"
    if is64:
        phoff, = struct.unpack_from(le + "Q", data, 0x20)
        phentsize, phnum = struct.unpack_from(le + "HH", data, 0x36)
    else:
        phoff, = struct.unpack_from(le + "I", data, 0x1C)
        phentsize, phnum = struct.unpack_from(le + "HH", data, 0x2A)
    aligns = []
    for i in range(phnum):
        o = phoff + i * phentsize
        if struct.unpack_from(le + "I", data, o)[0] != 1:
            continue
        aligns.append(struct.unpack_from(le + "Q", data, o + 0x30)[0] if is64 else struct.unpack_from(le + "I", data, o + 0x1C)[0])
    return aligns


def check_libs(aab):
    problems, count = [], 0
    with zipfile.ZipFile(aab) as z:
        for name in z.namelist():
            m = re.match(r"[^/]+/lib/([^/]+)/(.+)$", name)
            if not m or name.endswith("/"):
                continue
            abi, lib = m.groups()
            count += 1
            if abi != "arm64-v8a":
                problems.append(f"{name}: ABI {abi}, only arm64-v8a is allowed")
                continue
            if not lib.endswith(".so"):
                continue
            if re.fullmatch(r"lib[^/]*\.dat\.so", os.path.basename(lib)):
                continue  # GG-T3586: Unity IL2CPP data (libil2cpp-*.dat.so, e.g. global metadata) packed as .so, not code
            aligns = load_segment_aligns(z.read(name))
            if aligns is None:
                problems.append(f"{name}: not an ELF file")
            elif not aligns or any(a < PAGE or a % PAGE for a in aligns):
                problems.append(f"{name}: LOAD segment alignment {[hex(a) for a in aligns]}, need a multiple of 0x{PAGE:x}")
    if count == 0:
        problems.append("no native libraries found under */lib/")
    return problems, count


def find_unity_tools():
    pat = r"C:\Program Files\Unity\Hub\Editor\*\Editor\Data\PlaybackEngines\AndroidPlayer"
    for t in sorted(glob.glob(pat), reverse=True):
        jars = sorted(glob.glob(os.path.join(t, "Tools", "bundletool-all-*.jar")))
        java = os.path.join(t, "OpenJDK", "bin", "java.exe")
        if jars and os.path.exists(java):
            return java, jars[-1]
    return "java", None


def dump_manifest(aab, java, jar):
    out = subprocess.run([java, "-jar", jar, "dump", "manifest", "--bundle=" + aab],
                         capture_output=True, text=True)
    if out.returncode:
        raise SystemExit("bundletool dump manifest failed:\n" + out.stderr)
    return ET.fromstring(out.stdout)


def manifest_screen(root, min_aspect):
    """Prints the launcher activity's screen values; returns problems."""
    app = root.find("application")
    acts = [] if app is None else app.findall("activity")
    act = next((a for a in acts if any(c.get(ANDROID_NS + "name") == "android.intent.category.LAUNCHER"
                                       for c in a.iter("category"))), acts[0] if acts else None)
    if act is None:
        return ["no activity in the manifest"]
    meta = {m.get(ANDROID_NS + "name"): m.get(ANDROID_NS + "value") for m in root.iter("meta-data")}
    aspect = act.get(ANDROID_NS + "maxAspectRatio") or meta.get("android.max_aspect")
    resizeable = act.get(ANDROID_NS + "resizeableActivity") or app.get(ANDROID_NS + "resizeableActivity")
    print("activity", act.get(ANDROID_NS + "name"))
    print("max aspect", aspect or "(none: Android's default)")
    print("resizeableActivity", resizeable or "(unset)")
    print("screenOrientation", act.get(ANDROID_NS + "screenOrientation") or "(unset)")
    print("display cutout", act.get(ANDROID_NS + "windowLayoutInDisplayCutoutMode")
          or "(in the theme or set at runtime by Unity's render outside safe area)")
    for k, v in sorted((k, v) for k, v in meta.items() if k):
        if re.search(r"aspect|cutout|safe|notch|resiz", k, re.I):
            print("meta-data", k, "=", v)
    if resizeable != "true" and aspect is not None and float(aspect) < min_aspect:
        return [f"max aspect {aspect} is below {min_aspect} and the activity isn't resizeable (tools/devices.json)"]
    return []


def manifest_permissions(root):
    return sorted({e.get(ANDROID_NS + "name") for tag in ("uses-permission", "uses-permission-sdk-23")
                   for e in root.iter(tag)} - {None})


def is_androidx_internal(perm, package):
    """AndroidX core merges <package>.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION into every app targeting API 33+ and
    needs it at runtime for non-exported dynamic receivers. It is signature-level and never shown to users, so it is
    not a Data safety entry (GG-T2126)."""
    return bool(package) and perm == package + ".DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("aab", nargs="?", help="default Build/AndroidRelease/<Product>.aab")
    release_products.product_arg(ap, default=None, help_extra="; default from the AAB name, else "
                                 + release_products.DEFAULT)
    ap.add_argument("--bundletool")
    ap.add_argument("--java")
    ap.add_argument("--min-aspect", type=float, default=2.6)
    a = ap.parse_args()
    if a.product is None:
        stem = os.path.splitext(os.path.basename(a.aab))[0] if a.aab else release_products.DEFAULT
        try:
            a.product = release_products.build_name(stem)
        except ValueError:
            a.product = None  # a bundle named for no product: no package check
    a.aab = a.aab or release_products.aab_path(a.product)
    if not os.path.exists(a.aab):
        raise SystemExit(f"no such bundle: {a.aab}")
    java, jar = find_unity_tools()
    java, jar = a.java or java, a.bundletool or jar
    if not jar:
        raise SystemExit("bundletool jar not found; pass --bundletool")
    problems, count = check_libs(a.aab)
    print(f"{count} native files checked (arm64-v8a only, {PAGE // 1024} KB aligned)")
    root = dump_manifest(a.aab, java, jar)
    problems += manifest_screen(root, a.min_aspect)
    perms, allowed = manifest_permissions(root), allowed_permissions()
    package = root.get("package")
    if a.product:
        want = release_products.package(a.product)
        print("product", a.product, "package", package, "" if package == want else "WRONG (expected %s)" % want)
        if package != want:
            problems.append(f"manifest package {package} is not {a.product}'s {want} (products.json)")
    else:
        print("package", package, "(no product named, package not checked)")
    allowed |= {p for p in perms if is_androidx_internal(p, package)}
    for p in perms:
        print("permission", p, "" if p in allowed else "NOT ALLOWED")
    problems += [f"manifest permission {p} is not in {os.path.relpath(DOC, ROOT)}" for p in perms if p not in allowed]
    for p in problems:
        print("FAIL", p)
    print("check_aab: " + ("FAILED" if problems else "OK"))
    sys.exit(1 if problems else 0)


if __name__ == "__main__":
    main()
