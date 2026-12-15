"""Compile Core, Meta and App with dotnet (no Unity) as a low-RAM check of the App code.

Core.Tests compiles only Core and Meta; the Unity player build compiles App but needs a few GB free. Unity 7 writes a
real MSBuild project next to each asmdef (Assets/Convergence/App/Convergence.App.gen.csproj, Sdk="Unity.Sdk",
gitignored) on every editor or batchmode run, with the engine references and the project's defines; this builds the
App one (and through it Core and Meta) with `dotnet build`. Output stays under Library/MSBuild, never in Assets.

    py -3.12 -I tools/app_compile_check.py

Exit code is dotnet's: 0 when everything compiles. The Unity build stays the final word for player-only code
(CONVERGENCE_DEV and platform branches) and for shaders (GG-T3046)."""
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))).replace("\\", "/") + "/"
PROJECT = ROOT + "Assets/Convergence/App/Convergence.App.gen.csproj"


def main():
    if not os.path.exists(PROJECT):
        sys.exit(f"missing {PROJECT}: run Unity 7 on the project once (editor or batchmode) so it writes it")
    # SolutionDir: the Unity SDK imports Library/MSBuild/UnityProps relative to it.
    r = subprocess.run(["dotnet", "build", PROJECT, "-nologo", "-v", "q", "-p:SolutionDir=" + ROOT],
                       capture_output=True, text=True)
    lines = sorted({l.split(" [")[0].strip() for l in (r.stdout + r.stderr).splitlines() if " error " in l})
    for l in lines:
        print(l)
    print(f"{len(lines)} error(s)" if lines else "App compiles (Core, Meta, App): 0 errors")
    return r.returncode


if __name__ == "__main__":
    sys.exit(main())
