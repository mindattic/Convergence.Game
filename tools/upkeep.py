"""Nightly upkeep: what in the toolchain has a newer version or a known vulnerability (GG-T3098, GG-T3099;
part of the upkeep job GG-T3073).

    python tools/upkeep.py [--out DIR] [--timeout SECONDS] [--print]

Reads only; it never builds, restores or runs a test. Checks:

  unity_packages  Packages/manifest.json against the Unity package registry (packages.unity.com); local file:
                  packages and built-in modules (com.unity.modules.*) are skipped.
  unity_editor    ProjectSettings/ProjectVersion.txt against the newest Unity editor release on the same stream
                  (the public Unity release API), and the newest release overall.
  play_target_sdk ConvergenceBuild.PlayRequiredTargetSdk against the API level Google Play's "Target API level
                  requirements" page names for new apps and updates.
  dotnet          `dotnet list package --outdated --format json` for each project under Tests/ (needs the project
                  restored already; an unrestored project is reported, not restored).
  npm             `npm outdated --json` in tools/.
  dotnet_vulnerable `dotnet list package --vulnerable --include-transitive --format json` for each project under
                  Tests/ (restored projects only, as above); one finding per package and advisory (GG-T3099).
  npm_audit       `npm audit --json` in tools/: one finding per vulnerable package (GG-T3099).
  dependabot      the repo's open Dependabot alerts via `gh api` (needs gh signed in with access to the repo's
                  security alerts); one finding per alert (GG-T3099).
  obsolete_api    the newest Unity build log (Logs/*build*.log), compile log (Logs/*compile*.log), Editor.log and
                  dotnet build output (the nightly's suite.log) for CS0618, CS0612 and SYSLIB obsolete warnings and
                  Unity's own "X is obsolete" notices; one finding per API and file, with every line it is used on
                  (GG-T3100).
  test_gaps       `tools/test_gaps.py --json` (a static scan, no test runs) compared with the newest earlier night's
                  report: one finding per gap that is new since then (an unreferenced Core/Meta method, a type the tests
                  never name, an App screen id harness/uicheck never reach); the section keeps the full gap list for
                  the next night. The first night records a baseline and reports none (GG-T3101).

Writes artifacts/upkeep/<yyyy-mm-dd>/report.json: one section per check with its findings (each finding has a
stable "signature" for the dedup in GG-T3102) and an "error" when the check could not run. A failed check never
stops the others. Exit code 0 whenever the report was written.
"""
import argparse
import datetime as dt
import glob
import json
import os
import re
import shutil
import subprocess
import sys
import urllib.error
import urllib.request

sys.stdout.reconfigure(encoding="utf-8")

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
UA = "convergence-upkeep/1.0"
UNITY_REGISTRY = "https://packages.unity.com/"
UNITY_RELEASES = "https://services.api.unity.com/unity/editor/release/v1/releases"
PLAY_TARGET_PAGE = "https://developer.android.com/google/play/requirements/target-sdk"
CMD_TIMEOUT = 240  # dotnet/npm query every feed per package: give them longer than one HTTP call
BUILD_CS = os.path.join(REPO, "Assets", "Convergence", "Editor", "ConvergenceBuild.cs")


def fetch(url, timeout, accept="application/json"):
    req = urllib.request.Request(url, headers={"User-Agent": UA, "Accept": accept})
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return r.read().decode("utf-8", errors="replace")


def fetch_json(url, timeout):
    return json.loads(fetch(url, timeout))


def run(cmd, cwd, timeout):
    """Runs a read-only command; returns (exit code, stdout, stderr). Never raises for a non-zero exit."""
    exe = shutil.which(cmd[0])
    if not exe:
        raise FileNotFoundError(f"{cmd[0]} not found on PATH")
    p = subprocess.run([exe] + cmd[1:], cwd=cwd, capture_output=True, text=True, encoding="utf-8",
                       errors="replace", timeout=timeout)
    return p.returncode, p.stdout, p.stderr


def version_key(v):
    """Sort key for Unity/semver-ish versions: 6000.2.10f1, 1.2.3-pre.4. Pre-releases sort below the release."""
    m = re.match(r"^(\d+)\.(\d+)\.(\d+)(?:([abfp]|-)(.*))?$", v or "")
    if not m:
        return (0, 0, 0, 0, v or "")
    major, minor, patch, kind, rest = m.groups()
    # Unity editor: a (alpha) < b (beta) < f (final) < p (patch); semver: "-pre" < release.
    rank = {"a": 0, "b": 1, "-": 1, None: 2, "f": 2, "p": 3}[kind]
    nums = tuple(int(n) for n in re.findall(r"\d+", rest or ""))
    return (int(major), int(minor), int(patch), rank, nums)


def is_prerelease(v):
    return bool(re.search(r"(-|\d)(a|b|alpha|beta|pre|preview|exp|rc)", v or ""))


def finding(check, signature, **fields):
    return {"check": check, "signature": f"{check}:{signature}", **fields}


# --- checks -------------------------------------------------------------------------------------------------------

def check_unity_packages(timeout):
    with open(os.path.join(REPO, "Packages", "manifest.json"), encoding="utf-8") as f:
        deps = json.load(f).get("dependencies", {})
    findings, checked, errors = [], [], []
    for name, current in sorted(deps.items()):
        if name.startswith("com.unity.modules.") or ":" in current or "/" in current:
            continue  # built-in modules ship with the editor; file:/git: packages are ours
        checked.append(name)
        try:
            doc = fetch_json(UNITY_REGISTRY + name, timeout)
        except (urllib.error.URLError, OSError, ValueError) as e:
            errors.append(f"{name}: {e}")
            continue
        versions = list((doc.get("versions") or {}).keys())
        latest = (doc.get("dist-tags") or {}).get("latest")
        stable = [v for v in versions if not is_prerelease(v)]
        newest = max(stable, key=version_key) if stable else latest
        if newest and version_key(newest) > version_key(current):
            findings.append(finding("unity_packages", f"{name}@{newest}", package=name, current=current,
                                    latest=newest, registry_latest_tag=latest))
    return {"checked": checked, "findings": findings, "error": "; ".join(errors) or None}


def read_editor_version():
    with open(os.path.join(REPO, "ProjectSettings", "ProjectVersion.txt"), encoding="utf-8") as f:
        m = re.search(r"m_EditorVersion:\s*(\S+)", f.read())
    return m.group(1) if m else None


def unity_releases(timeout, stream=None):
    q = "limit=25&order=RELEASE_DATE_DESC"
    if stream:
        q += "&stream=" + stream
    doc = fetch_json(f"{UNITY_RELEASES}?{q}", timeout)
    return [r.get("version") for r in doc.get("results", []) if r.get("version")]


def check_unity_editor(timeout):
    current = read_editor_version()
    out = {"current": current, "findings": [], "error": None}
    if not current:
        out["error"] = "no m_EditorVersion in ProjectSettings/ProjectVersion.txt"
        return out
    try:
        all_recent = unity_releases(timeout)
    except (urllib.error.URLError, OSError, ValueError) as e:
        out["error"] = f"Unity release API: {e}"
        return out
    # Same major.minor line first (a patch upgrade is cheap), then the newest release anywhere.
    line = ".".join(current.split(".")[:2]) + "."
    same_line = [v for v in all_recent if v.startswith(line)]
    try:
        for stream in ("LTS", "SUPPORTED", "TECH", "BETA"):
            same_line += [v for v in unity_releases(timeout, stream) if v.startswith(line)]
    except (urllib.error.URLError, OSError, ValueError):
        pass  # the unfiltered list is enough when the stream filter is refused
    newest_line = max(same_line, key=version_key) if same_line else None
    stable_recent = [v for v in all_recent if not is_prerelease(v)]
    newest_any = max(stable_recent, key=version_key) if stable_recent else None
    out.update(newest_on_line=newest_line, newest_release=newest_any)
    if newest_line and version_key(newest_line) > version_key(current):
        out["findings"].append(finding("unity_editor", f"line:{newest_line}", current=current, latest=newest_line,
                                       note="newer editor on the project's own version line"))
    if newest_any and version_key(newest_any) > version_key(current) and newest_any != newest_line:
        out["findings"].append(finding("unity_editor", f"release:{newest_any}", current=current, latest=newest_any,
                                       note="newer stable editor release (different line)"))
    return out


def read_build_target_sdk():
    with open(BUILD_CS, encoding="utf-8") as f:
        m = re.search(r"PlayRequiredTargetSdk\s*=\s*(\d+)", f.read())
    return int(m.group(1)) if m else None


def play_required_level(html):
    """The API level Play requires for new apps and app updates, from Google's requirements page."""
    text = re.sub(r"<[^>]+>", " ", html)
    text = re.sub(r"\s+", " ", text)
    # The page's lead sentence: "... new apps and app updates must target Android 15 (API level 35) or higher ..."
    m = re.search(r"new apps and app updates must target [^.]*?API level (\d+)", text, re.I)
    if m:
        return int(m.group(1)), "lead sentence"
    levels = [int(n) for n in re.findall(r"API level (\d+)", text)]
    return (max(levels), "highest API level named") if levels else (None, None)


def check_play_target_sdk(timeout):
    ours = read_build_target_sdk()
    out = {"ours": ours, "source": PLAY_TARGET_PAGE, "findings": [], "error": None}
    if ours is None:
        out["error"] = "PlayRequiredTargetSdk not found in ConvergenceBuild.cs"
        return out
    try:
        play, how = play_required_level(fetch(PLAY_TARGET_PAGE, timeout, accept="text/html"))
    except (urllib.error.URLError, OSError) as e:
        out["error"] = f"Play requirements page: {e}"
        return out
    out.update(play_required=play, parsed_from=how)
    if play is None:
        out["error"] = "no API level found on the Play requirements page"
    elif play > ours:
        out["findings"].append(finding("play_target_sdk", f"api{play}", current=ours, latest=play,
                                       note="raise ConvergenceBuild.PlayRequiredTargetSdk and install the platform"))
    return out


def test_projects():
    projects = []
    for root, dirs, files in os.walk(os.path.join(REPO, "Tests")):
        dirs[:] = [d for d in dirs if d not in ("bin", "obj")]
        projects += [os.path.join(root, f) for f in files if f.endswith(".csproj")]
    return sorted(projects)


def check_dotnet(timeout):
    projects = test_projects()
    out = {"projects": [os.path.relpath(p, REPO).replace("\\", "/") for p in sorted(projects)],
           "findings": [], "error": None}
    errors = []
    for proj in sorted(projects):
        rel = os.path.relpath(proj, REPO).replace("\\", "/")
        if not os.path.exists(os.path.join(os.path.dirname(proj), "obj", "project.assets.json")):
            errors.append(f"{rel}: not restored (no obj/project.assets.json); upkeep never restores")
            continue
        try:
            code, so, se = run(["dotnet", "list", proj, "package", "--outdated", "--format", "json"], REPO,
                               max(timeout, CMD_TIMEOUT))
            doc = json.loads(so)
        except (OSError, subprocess.TimeoutExpired, ValueError) as e:
            errors.append(f"{rel}: {e}")
            continue
        for p in doc.get("projects", []):
            for fw in p.get("frameworks", []):
                for pkg in fw.get("topLevelPackages", []):
                    latest = pkg.get("latestVersion")
                    if not latest or latest == pkg.get("resolvedVersion"):
                        continue
                    out["findings"].append(finding(
                        "dotnet", f"{rel}:{pkg['id']}@{latest}", project=rel, framework=fw.get("framework"),
                        package=pkg["id"], current=pkg.get("requestedVersion"),
                        resolved=pkg.get("resolvedVersion"), latest=latest))
        for prob in doc.get("problems", []) or []:
            errors.append(f"{rel}: {prob.get('text', prob)}")
    out["error"] = "; ".join(errors) or None
    return out


def check_npm(timeout):
    tools = os.path.join(REPO, "tools")
    out = {"dir": "tools", "findings": [], "error": None}
    try:
        code, so, se = run(["npm", "outdated", "--json"], tools, max(timeout, CMD_TIMEOUT))  # exits 1 when anything is outdated
        doc = json.loads(so) if so.strip() else {}
    except (OSError, subprocess.TimeoutExpired, ValueError) as e:
        out["error"] = str(e)
        return out
    if "error" in doc:
        out["error"] = json.dumps(doc["error"])
        return out
    for name, info in sorted(doc.items()):
        info = info[0] if isinstance(info, list) else info  # workspaces list one entry per dependent
        latest = info.get("latest")
        if latest and latest != info.get("current"):
            out["findings"].append(finding("npm", f"{name}@{latest}", package=name, current=info.get("current"),
                                           wanted=info.get("wanted"), latest=latest))
    return out


def check_dotnet_vulnerable(timeout):
    projects = test_projects()
    out = {"projects": [os.path.relpath(p, REPO).replace("\\", "/") for p in projects], "findings": [], "error": None}
    errors = []
    for proj in projects:
        rel = os.path.relpath(proj, REPO).replace("\\", "/")
        if not os.path.exists(os.path.join(os.path.dirname(proj), "obj", "project.assets.json")):
            errors.append(f"{rel}: not restored (no obj/project.assets.json); upkeep never restores")
            continue
        try:
            code, so, se = run(["dotnet", "list", proj, "package", "--vulnerable", "--include-transitive",
                                "--format", "json"], REPO, max(timeout, CMD_TIMEOUT))
            doc = json.loads(so)
        except (OSError, subprocess.TimeoutExpired, ValueError) as e:
            errors.append(f"{rel}: {e}")
            continue
        for p in doc.get("projects", []):
            for fw in p.get("frameworks", []):
                for kind in ("topLevelPackages", "transitivePackages"):
                    for pkg in fw.get(kind, []) or []:
                        for vuln in pkg.get("vulnerabilities", []) or []:
                            url = vuln.get("advisoryurl") or vuln.get("advisoryUrl") or ""
                            advisory = url.rstrip("/").rsplit("/", 1)[-1] or vuln.get("severity", "?")
                            out["findings"].append(finding(
                                "dotnet_vulnerable", f"{rel}:{pkg['id']}@{pkg.get('resolvedVersion')}:{advisory}",
                                project=rel, framework=fw.get("framework"), package=pkg["id"],
                                resolved=pkg.get("resolvedVersion"), transitive=(kind == "transitivePackages"),
                                severity=vuln.get("severity"), advisory=url))
        for prob in doc.get("problems", []) or []:
            errors.append(f"{rel}: {prob.get('text', prob)}")
    out["error"] = "; ".join(errors) or None
    return out


def check_npm_audit(timeout):
    tools = os.path.join(REPO, "tools")
    out = {"dir": "tools", "findings": [], "error": None}
    try:
        code, so, se = run(["npm", "audit", "--json"], tools, max(timeout, CMD_TIMEOUT))  # exits 1 when anything is found
        doc = json.loads(so) if so.strip() else {}
    except (OSError, subprocess.TimeoutExpired, ValueError) as e:
        out["error"] = str(e)
        return out
    if "error" in doc:
        out["error"] = json.dumps(doc["error"])
        return out
    out["summary"] = (doc.get("metadata") or {}).get("vulnerabilities")
    for name, info in sorted((doc.get("vulnerabilities") or {}).items()):
        # "via" holds advisory objects (the package's own) and names (vulnerable only through a dependency).
        advisories = [v for v in info.get("via", []) if isinstance(v, dict)]
        ids = sorted(str(v.get("source") or v.get("url") or v.get("title")) for v in advisories)
        fix = info.get("fixAvailable")
        out["findings"].append(finding(
            "npm_audit", f"{name}@{info.get('range')}:{','.join(ids) or 'via'}", package=name,
            severity=info.get("severity"), range=info.get("range"), direct=info.get("isDirect"),
            via=[v if isinstance(v, str) else v.get("title") for v in info.get("via", [])],
            advisories=[v.get("url") for v in advisories if v.get("url")],
            fix_available=fix if isinstance(fix, bool) else {"package": fix.get("name"), "version": fix.get("version"),
                                                             "major": fix.get("isSemVerMajor")}))
    return out


def json_values(text):
    """Every JSON value in text: `gh api --paginate` prints one array per page back to back."""
    dec, i, values = json.JSONDecoder(), 0, []
    while True:
        while i < len(text) and text[i].isspace():
            i += 1
        if i >= len(text):
            return values
        v, i = dec.raw_decode(text, i)
        values.append(v)


def check_dependabot(timeout):
    out = {"findings": [], "error": None}
    try:
        code, so, se = run(["gh", "api", "--paginate", "repos/{owner}/{repo}/dependabot/alerts?state=open&per_page=100"],
                           REPO, max(timeout, CMD_TIMEOUT))
    except (OSError, subprocess.TimeoutExpired) as e:
        out["error"] = str(e)
        return out
    if code != 0:
        out["error"] = f"gh api exit {code}: {(se or so).strip()[:500]}"
        return out
    try:
        pages = json_values(so)
    except ValueError as e:
        out["error"] = f"gh api output: {e}"
        return out
    alerts = [a for page in pages for a in (page if isinstance(page, list) else [page])]
    for a in alerts:
        dep = a.get("dependency") or {}
        pkg = dep.get("package") or {}
        adv = a.get("security_advisory") or {}
        vuln = a.get("security_vulnerability") or {}
        patched = (vuln.get("first_patched_version") or {}).get("identifier")
        out["findings"].append(finding(
            "dependabot", f"{pkg.get('ecosystem')}:{pkg.get('name')}:{adv.get('ghsa_id')}:{dep.get('manifest_path')}",
            number=a.get("number"), ecosystem=pkg.get("ecosystem"), package=pkg.get("name"),
            manifest=dep.get("manifest_path"), severity=adv.get("severity"), advisory=adv.get("ghsa_id"),
            summary=adv.get("summary"), vulnerable_range=vuln.get("vulnerable_version_range"),
            first_patched=patched, url=a.get("html_url")))
    return out


# Obsolete-API warnings (GG-T3100). Each group is one kind of log; only its newest file is read, since older logs
# describe code that has since moved on.
OBSOLETE_SOURCES = {
    "unity_build": [os.path.join(REPO, "Logs", "*build*.log")],
    "unity_compile": [os.path.join(REPO, "Logs", "*compile*.log")],
    "unity_editor": [os.path.join(os.environ.get("LOCALAPPDATA", ""), "Unity", "Editor", "Editor.log")]
                    if os.environ.get("LOCALAPPDATA") else [],
    "dotnet_build": [os.path.join(REPO, "artifacts", "nightly", "*", "suite.log")],  # tools/nightly.ps1's dotnet test
}
# path(line,col): warning CS0618: 'Api' is obsolete: 'message' [project.csproj]   (CS0612 has no message; SYSLIB
# obsoletions are .NET's own [Obsolete] diagnostics and read the same way)
COMPILER_OBSOLETE = re.compile(
    r"^(?P<path>.+?)\((?P<line>\d+),(?P<col>\d+)\): warning (?P<code>CS0618|CS0612|SYSLIB\d{4}): "
    r"'(?P<api>.+?)' is obsolete(?:: '(?P<msg>.*)')?\.?(?:\s+\[[^\]]+\])?\s*$")
# Unity's own obsolete-API notices, e.g. "MaterialLocation.External is obsolete. External Material Location is no
# longer supported. (Assets/Vfx/Mesh/Slash.FBX)"
UNITY_OBSOLETE = re.compile(
    r"^(?P<api>[A-Za-z_][\w.]*(?:\(\))?) is (?:obsolete|deprecated)\b[.:]?\s*(?P<msg>.*?)"
    r"(?:\s+\((?P<path>(?:Assets|Packages)/[^)]+)\))?\s*$")
REPO_ROOTS = ("Assets/", "Packages/", "Library/PackageCache/", "Tests/", "tools/")


def newest_file(patterns):
    files = [f for p in patterns for f in glob.glob(p) if os.path.isfile(f)]
    return max(files, key=os.path.getmtime) if files else None


def repo_path(path):
    """A warning's path as a stable repo-relative path: absolute paths, the nightly's throwaway worktree and
    PackageCache content hashes (com.unity.x@9532b49736f4) all collapse to the same key."""
    p = path.strip().replace("\\", "/")
    starts = [i for i in range(len(p)) if (i == 0 or p[i - 1] == "/") and p.startswith(REPO_ROOTS, i)]
    if starts:
        p = p[starts[0]:]
    return re.sub(r"^(Library/PackageCache/[^/@]+)@[^/]+", r"\1", p)


def check_obsolete_api(timeout):
    out = {"sources": {}, "findings": [], "error": None}
    groups, errors = {}, []
    for kind, patterns in OBSOLETE_SOURCES.items():
        path = newest_file(patterns)
        if not path:
            out["sources"][kind] = None
            continue
        out["sources"][kind] = {"path": path.replace("\\", "/"), "modified": dt.datetime.fromtimestamp(
            os.path.getmtime(path)).isoformat(timespec="seconds")}
        try:
            with open(path, encoding="utf-8", errors="replace") as f:
                lines = f.readlines()
        except OSError as e:
            errors.append(f"{kind}: {e}")
            continue
        for raw in lines:
            text = raw.strip()
            m = COMPILER_OBSOLETE.match(text)
            if m:
                code, api, msg = m["code"], m["api"], m["msg"]
                file, where = repo_path(m["path"]), f"{m['line']},{m['col']}"
            else:
                m = UNITY_OBSOLETE.match(text)
                if not m or "warning CS" in text or "error CS" in text:
                    continue
                code, api, msg = "unity", m["api"], m["msg"] or None
                file, where = (repo_path(m["path"]) if m["path"] else None), None
            g = groups.setdefault((code, api, file), {"message": msg, "where": set(), "logs": set(), "hits": 0})
            g["hits"] += 1
            g["logs"].add(kind)
            if where:
                g["where"].add(where)
            if msg and not g["message"]:
                g["message"] = msg
    for (code, api, file), g in sorted(groups.items(), key=lambda kv: (kv[0][1], kv[0][2] or "", kv[0][0])):
        out["findings"].append(finding(
            "obsolete_api", f"{code}:{api}:{file or '-'}", code=code, api=api, file=file,
            third_party=bool(file) and not file.startswith(("Assets/", "Tests/", "tools/")),
            message=g["message"], locations=sorted(g["where"], key=lambda w: tuple(int(n) for n in w.split(","))),
            hits=g["hits"], logs=sorted(g["logs"])))
    out["apis"] = len({f["api"] for f in out["findings"]})
    if not any(out["sources"].values()):
        errors.append("no Unity or dotnet build log found")
    out["error"] = "; ".join(errors) or None
    return out


def gap_entries(rep):
    """Every gap in a tools/test_gaps.py --json report as {signature tail: fields}: one per untested Core/Meta method,
    per type the tests never name, per App screen id harness/uicheck never quote, per screen with no literal id."""
    gaps = {}
    for r in rep.get("code", []):
        base = {"kind": "code", "layer": r["layer"], "type": r["type"], "file": r["file"], "line": r["line"],
                "risk": r["risk"], "weight": r["weight"]}
        if not r["named_in_tests"]:
            gaps[f"type:{r['layer']}.{r['type']}"] = {**base, "gap": "type never named in tests",
                                                      "methods": r["methods"]}
        for m in r["untested_methods"]:
            gaps[f"method:{r['layer']}.{r['type']}.{m}"] = {**base, "gap": "method unreferenced", "method": m}
    for r in rep.get("screens", []):
        if r["status"] == "covered":
            continue
        base = {"kind": "screen", "screen": r["screen"], "file": r["file"], "line": r["line"], "risk": r["risk"],
                "weight": r["weight"], "status": r["status"]}
        if r["status"] == "dynamic":
            gaps[f"screen:{r['screen']}:dynamic"] = {**base, "gap": "screen id has no literal", "expr": r["expr"]}
        for i in r["missing_ids"]:
            gaps[f"screen:{r['screen']}:{i}"] = {**base, "gap": "screen id not quoted by harness/uicheck", "id": i}
    return gaps


def previous_test_gaps(today):
    """The newest earlier nightly report (artifacts/upkeep/<date>/report.json, date before today) whose test_gaps
    check ran: (its date, its set of gap signature tails), or (None, None) when there is none yet."""
    root = os.path.join(REPO, "artifacts", "upkeep")
    days = sorted((d for d in os.listdir(root) if re.fullmatch(r"\d{4}-\d{2}-\d{2}", d) and d < today),
                  reverse=True) if os.path.isdir(root) else []
    for day in days:
        try:
            with open(os.path.join(root, day, "report.json"), encoding="utf-8") as f:
                section = (json.load(f).get("checks") or {}).get("test_gaps") or {}
        except (OSError, ValueError):
            continue
        if not section.get("error") and isinstance(section.get("gaps"), list):
            return day, set(section["gaps"])
    return None, None


def check_test_gaps(timeout):
    out = {"findings": [], "error": None}
    script = os.path.join(REPO, "tools", "test_gaps.py")
    try:  # static: reads source only, runs no test; --out - leaves docs/TEST_GAPS.md alone
        p = subprocess.run([sys.executable, "-I", script, REPO, "--out", "-", "--json", "-"], cwd=REPO,
                           capture_output=True, text=True, encoding="utf-8", errors="replace",
                           timeout=max(timeout, CMD_TIMEOUT))
        if p.returncode != 0:
            raise RuntimeError(f"test_gaps.py exited {p.returncode}: {p.stderr.strip()[-500:]}")
        rep = json.loads(p.stdout)
    except (OSError, subprocess.TimeoutExpired, ValueError, RuntimeError) as e:
        out["error"] = str(e)
        return out
    gaps = gap_entries(rep)
    out["totals"] = rep.get("totals")
    out["gaps"] = sorted(gaps)  # the full set, so tomorrow's run can tell what is new
    since, before = previous_test_gaps(dt.date.today().isoformat())
    out["since"] = since
    if before is None:
        out["baseline"] = True  # first night: everything is new, so report nothing rather than every gap at once
        return out
    new = [k for k in gaps if k not in before]
    out["closed"] = len(before - set(gaps))
    # highest risk first, then by file, so the report reads like docs/TEST_GAPS.md
    for k in sorted(new, key=lambda k: (-gaps[k]["weight"], gaps[k]["file"], k)):
        out["findings"].append(finding("test_gaps", k, **gaps[k]))
    return out


CHECKS = {
    "unity_packages": check_unity_packages,
    "unity_editor": check_unity_editor,
    "play_target_sdk": check_play_target_sdk,
    "dotnet": check_dotnet,
    "npm": check_npm,
    "dotnet_vulnerable": check_dotnet_vulnerable,
    "npm_audit": check_npm_audit,
    "dependabot": check_dependabot,
    "obsolete_api": check_obsolete_api,
    "test_gaps": check_test_gaps,
}


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--out", help="report folder (default artifacts/upkeep/<today>)")
    ap.add_argument("--timeout", type=int, default=60, help="seconds per network call or command")
    ap.add_argument("--print", action="store_true", help="also print the report to stdout")
    args = ap.parse_args()

    today = dt.date.today().isoformat()
    out_dir = args.out or os.path.join(REPO, "artifacts", "upkeep", today)
    os.makedirs(out_dir, exist_ok=True)
    report = {"date": today, "generated": dt.datetime.now().isoformat(timespec="seconds"), "checks": {}}
    for name, fn in CHECKS.items():
        start = dt.datetime.now()
        try:
            section = fn(args.timeout)
        except Exception as e:  # one broken check must not cost the night's other results
            section = {"findings": [], "error": f"{type(e).__name__}: {e}"}
        section["seconds"] = round((dt.datetime.now() - start).total_seconds(), 1)
        report["checks"][name] = section
        status = f"error: {section['error']}" if section.get("error") else "ok"
        print(f"{name}: {len(section['findings'])} finding(s), {status}")
    report["findings"] = [f for s in report["checks"].values() for f in s["findings"]]
    path = os.path.join(out_dir, "report.json")
    with open(path, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2)
    print(f"{len(report['findings'])} finding(s) -> {os.path.relpath(path, REPO)}")
    if args.print:
        print(json.dumps(report, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
