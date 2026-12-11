"""Compile Core, Meta and App with dotnet (no Unity) as a low-RAM check of the App code.

Core.Tests compiles only Core and Meta; the Unity player build compiles App but needs ~6 GB free. This copies the
Unity-generated Convergence.{Core,Meta,App}.csproj into an out-of-repo folder, swaps their (often stale) explicit
<Compile> lists for a glob of each assembly's folder, makes relative HintPaths/ProjectReferences absolute and runs
`dotnet build` on the App project. It needs the csproj files Unity writes (open the project in the editor once).

    py -3.12 -I tools/app_compile_check.py [--out DIR]

Exit code is dotnet's: 0 when everything compiles. Defines are the editor's (UNITY_EDITOR), so editor-only
branches compile here; the Unity build stays the final word for player-only code."""
import argparse
import os
import re
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))).replace("\\", "/") + "/"
ASSEMBLIES = {
    "Convergence.Core": "Assets/Convergence/Core",
    "Convergence.Meta": "Assets/Convergence/Meta",
    "Convergence.App": "Assets/Convergence/App",
}
# Folders inside App that belong to other assemblies (EditMode tests, editor scripts).
APP_EXCLUDE = ["Assets/Convergence/App/Tests/**", "Assets/Convergence/App/**/Editor/**"]


def rewrite(name, folder, out):
    path = ROOT + name + ".csproj"
    if not os.path.exists(path):
        sys.exit(f"missing {path}: open the project in Unity once so it writes the csproj files")
    s = open(path, encoding="utf-8").read()
    s = re.sub(r'\s*<Compile Include="[^"]*" />', "", s)

    def ref(m):
        p = m.group(2)
        return m.group(1) + (out + p if p[:-len(".csproj")] in ASSEMBLIES else ROOT + p) + '"'

    s = re.sub(r'(<ProjectReference Include=")([^"]+)"', ref, s)
    s = re.sub(r"<HintPath>(?![A-Za-z]:)([^<]+)</HintPath>", lambda m: "<HintPath>" + ROOT + m.group(1) + "</HintPath>", s)
    exclude = ";".join(ROOT + e for e in APP_EXCLUDE) if name == "Convergence.App" else ""
    item = f'<Compile Include="{ROOT}{folder}/**/*.cs"' + (f' Exclude="{exclude}"' if exclude else "") + " />"
    s = s.replace("</Project>", f"  <ItemGroup>{item}</ItemGroup>\n</Project>")
    open(out + name + ".csproj", "w", encoding="utf-8").write(s)


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--out", help="work folder (default: a temp folder); never inside the repo")
    args = ap.parse_args()
    out = (args.out or os.environ.get("ORCH_SCRATCH") or tempfile.mkdtemp(prefix="appcheck-")).replace("\\", "/").rstrip("/") + "/"
    os.makedirs(out, exist_ok=True)
    for name, folder in ASSEMBLIES.items():
        rewrite(name, folder, out)
    r = subprocess.run(["dotnet", "build", out + "Convergence.App.csproj", "-nologo", "-v", "q", "-o", out + "bin"],
                       capture_output=True, text=True)
    lines = sorted({l.split(" [")[0] for l in (r.stdout + r.stderr).splitlines() if " error " in l})
    for l in lines:
        print(l)
    print(f"{len(lines)} error(s)" if lines else "App compiles (Core, Meta, App): 0 errors")
    return r.returncode


if __name__ == "__main__":
    sys.exit(main())
