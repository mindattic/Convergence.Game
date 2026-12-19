"""The release tools' view of Assets/Convergence/Resources/Content/products.json (GG-T3081).

A product is named as tools/build.ps1 -Product names it (FallOfSomnolith, Prologue: the .aab file name), or by its
products.json Id (fall-of-somnolith, prologue); case and hyphens are ignored, as ConvergenceBuild.CurrentBuildProduct
does. Every per-product release file is derived here so release.ps1, check_aab.py, play_upload.py and release_notes.py
agree:

    Build/AndroidRelease/<Product>.aab             the bundle (tools/build.ps1)
    Build/AndroidRelease/<Product>.release.json    what tools/release.ps1 writes and tools/play_upload.py reads
    docs/release/<Product>/                        tools/release_notes.py's changelog and store text
    v<version>+<build>-<Product>                   the release tag

    python tools/release_products.py <product> [--field package|name|aab|release-json|notes-dir|tag-glob]
prints the product's build name (or the one field) and exits 1 on an unknown product.
"""
import argparse
import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PRODUCTS_FILE = os.path.join(ROOT, "Assets", "Convergence", "Resources", "Content", "products.json")
OUT = os.path.join(ROOT, "Build", "AndroidRelease")
NOTES_ROOT = os.path.join(ROOT, "docs", "release")
# tools/build.ps1 -Product's ValidateSet; the first is its default.
BUILD_NAMES = ("FallOfSomnolith", "Prologue")
DEFAULT = BUILD_NAMES[0]


def _key(name):
    return str(name).strip().replace("-", "").lower()


def build_name(product):
    """FallOfSomnolith or Prologue for any accepted spelling; ValueError otherwise."""
    for n in BUILD_NAMES:
        if _key(n) == _key(product):
            return n
    raise ValueError("unknown product '%s': use %s" % (product, " or ".join(BUILD_NAMES)))


def product_def(product):
    """The product's products.json row (a dict); ValueError when it or its AndroidPackage is missing."""
    name = build_name(product)
    with open(PRODUCTS_FILE, encoding="utf-8-sig") as f:
        rows = json.load(f).get("Products") or []
    row = next((r for r in rows if _key(r.get("Id", "")) == _key(name)), None)
    if row is None or not row.get("AndroidPackage"):
        raise ValueError("%s has no row with an AndroidPackage in %s" % (name, os.path.relpath(PRODUCTS_FILE, ROOT)))
    return row


def package(product):
    return product_def(product)["AndroidPackage"]


def aab_path(product):
    return os.path.join(OUT, build_name(product) + ".aab")


def release_json_path(product):
    return os.path.join(OUT, build_name(product) + ".release.json")


def notes_dir(product):
    return os.path.join(NOTES_ROOT, build_name(product))


def tag(version, build, product):
    return "v%s+%s-%s" % (version, build, build_name(product))


def tag_glob(product):
    return "v*-" + build_name(product)


def product_arg(parser, default=DEFAULT, help_extra=""):
    """Adds --product to an argparse parser (values normalised by build_name)."""
    def conv(v):
        try:
            return build_name(v)
        except ValueError as e:
            raise argparse.ArgumentTypeError(str(e))
    parser.add_argument("--product", type=conv, default=default,
                        help="FallOfSomnolith or Prologue (tools/build.ps1 -Product)%s" % help_extra
                        + ("; default %s" % default if default else ""))


def main():
    ap = argparse.ArgumentParser(description="Per-product release names (GG-T3081).")
    ap.add_argument("product")
    ap.add_argument("--field", choices=["package", "name", "aab", "release-json", "notes-dir", "tag-glob"])
    a = ap.parse_args()
    try:
        value = {
            None: lambda p: build_name(p),
            "name": lambda p: product_def(p)["Name"],
            "package": package,
            "aab": aab_path,
            "release-json": release_json_path,
            "notes-dir": notes_dir,
            "tag-glob": tag_glob,
        }[a.field](a.product)
    except ValueError as e:
        print("release_products: %s" % e, file=sys.stderr)
        sys.exit(1)
    print(value)


if __name__ == "__main__":
    main()
