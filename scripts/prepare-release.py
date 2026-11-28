#!/usr/bin/env python3
"""Build and verify an immutable local release bundle. Does not publish a package."""
import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
import zipfile
from release_evidence import (compare_distribution, extract_package, read_json,
                              require_new_release, seal_release, verify_bindings)

ROOT = Path(__file__).resolve().parents[1]


def source_files():
    files = []
    for folder in ["src", "tools", "tests", "scripts", "docs", "samples", ".github"]:
        files += [path for path in (ROOT / folder).rglob("*") if path.is_file()
                  and not {"bin", "obj", "App_Data", "__pycache__"}.intersection(path.relative_to(ROOT).parts)]
    files += [ROOT / name for name in ["Directory.Build.props", "Talgha.SlotEngine.sln", "global.json",
                                       "README.md", "LICENSE", ".editorconfig", ".gitignore", ".gitattributes"]]
    return sorted(files)


def source_snapshot():
    return {path.relative_to(ROOT).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest()
            for path in source_files()}


def run(arguments, log):
    print("Running:", " ".join(map(str, arguments)), flush=True)
    with log.open("w", encoding="utf-8") as output:
        completed = subprocess.run(list(map(str, arguments)), cwd=ROOT, stdout=output, stderr=subprocess.STDOUT)
    if completed.returncode:
        raise RuntimeError(f"Command failed ({completed.returncode}); see {log}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--workers", type=int, default=8)
    parser.add_argument("--require-git", action="store_true", help="require a clean Git revision for CI release candidates")
    args = parser.parse_args()
    if args.workers < 1:
        parser.error("workers must be positive")
    version = ET.parse(ROOT / "Directory.Build.props").findtext(".//Version")
    if not re.fullmatch(r"\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?", version or ""):
        raise ValueError("A concrete package release version is required.")
    releases = ROOT / "artifacts/releases"
    destination = releases / version
    require_new_release(destination)
    git = subprocess.run(["git", "rev-parse", "HEAD"], cwd=ROOT, capture_output=True, text=True)
    revision = git.stdout.strip() if git.returncode == 0 else None
    clean = revision is not None and not subprocess.check_output(
        ["git", "status", "--porcelain", "--untracked-files=normal"], cwd=ROOT, text=True).strip()
    if args.require_git and not clean:
        raise ValueError("CI release candidates require a clean Git checkout.")
    releases.mkdir(parents=True, exist_ok=True)
    staging = Path(tempfile.mkdtemp(prefix=f".staging-{version}-", dir=releases))
    print(f"Release work and logs: {staging}", flush=True)
    before = source_snapshot()
    (staging / "source-manifest.json").write_text(json.dumps(before, indent=2) + "\n", encoding="utf-8")
    with zipfile.ZipFile(staging / "source.zip", "x", zipfile.ZIP_DEFLATED) as archive:
        for relative in before:
            archive.write(ROOT / relative, relative)
    run(["pwsh", "-NoProfile", "-File", ROOT / "scripts/verify.ps1"], staging / "verification.log")
    package = staging / f"Talgha.SlotEngine.{version}.nupkg"
    shutil.copyfile(ROOT / "artifacts" / package.name, package)
    extract_package(package, staging, version)
    shutil.copytree(ROOT / "artifacts/verification/replay", staging / "replay")
    game, engine = staging / "GinAndSunriseGame.json", staging / "Talgha.SlotEngine.dll"
    mean = staging / "independent-mean.json"
    run([sys.executable, ROOT / "scripts/analyze-gin-and-sunrise.py", game, "--self-check", "--output", mean], staging / "independent-math.log")
    if read_json(mean) != read_json(ROOT / "docs/math/gin-and-sunrise-exact.json"):
        raise ValueError("Packaged game differs from the reviewed independent mean.")
    run(["dotnet", "build", ROOT / "tools/Talgha.SlotEngine.ReleaseMath/Talgha.SlotEngine.ReleaseMath.csproj",
         "-c", "Release", "--no-restore", f"-p:EngineAssembly={engine}", "-o", staging / "verifier"], staging / "verifier-build.log")
    distribution = staging / "distribution.json"
    run(["dotnet", staging / "verifier/Talgha.SlotEngine.ReleaseMath.dll", game, mean, distribution, args.workers], staging / "enumeration.log")
    shutil.copyfile(ROOT / "docs/math/gin-and-sunrise-distribution.json", staging / "baseline-distribution.json")
    current = read_json(distribution)
    compare_distribution(current, read_json(staging / "baseline-distribution.json"))
    verify_bindings(package, game, engine, mean, current, read_json(staging / "replay/report.json"), version)
    if source_snapshot() != before:
        raise ValueError("Source files changed during release verification; no release was sealed.")
    manifest = {
        "format": "talgha-engine-release-v1", "packageVersion": version,
        "status": "verified-candidate" if clean else "local-verification",
        "sourceRevision": revision, "sourceTreeClean": clean,
        "verifiedAtUtc": datetime.now(timezone.utc).isoformat(),
        "sdk": subprocess.check_output(["dotnet", "--version"], cwd=ROOT, text=True).strip(),
        "runtimes": subprocess.check_output(["dotnet", "--list-runtimes"], text=True).splitlines(),
        "python": sys.version, "node": subprocess.check_output(["node", "--version"], text=True).strip(),
        "engineBuildId": current["EngineBuildId"], "engineVersion": current["EngineVersion"],
        "gameId": current["GameId"], "mathVersion": current["MathVersion"],
        "gameFingerprint": current["Fingerprint"], "packageCanonicalSha256": current["PackageCanonicalSha256"],
        "moduleScope": "Built-in higher-card-v1; external modules require their own acceptance and release evidence.",
        "checks": {"repositoryVerification": "passed", "independentMean": "passed",
                   "packagedReplay": "passed", "exhaustiveDistribution": "passed",
                   "baselineComparison": "passed", "stopCombinations": current["StopCombinations"]},
        "approvals": [], "publication": "Not published; technical verification is not commercial or regulatory approval."
    }
    seal_release(staging, destination, manifest)
    print(f"Verified release bundle: {destination}", flush=True)


if __name__ == "__main__":
    main()
