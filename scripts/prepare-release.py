#!/usr/bin/env python3
"""Build and verify an immutable local release bundle. Does not publish a package."""

import argparse
import hashlib
import json
import re
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
import zipfile
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

from release_evidence import (
    compare_distribution,
    extract_package,
    read_json,
    require_new_release,
    seal_release,
    verify_bindings,
)

ROOT = Path(__file__).resolve().parents[1]


def source_files() -> list[Path]:
    files = []
    excluded_directories = {"bin", "obj", "App_Data", "__pycache__"}
    for folder in ["src", "tools", "tests", "scripts", "docs", "samples", ".github"]:
        for path in (ROOT / folder).rglob("*"):
            if path.is_file() and not excluded_directories.intersection(
                path.relative_to(ROOT).parts
            ):
                files.append(path)
    files += [
        ROOT / name
        for name in [
            "Directory.Build.props",
            "Talgha.SlotEngine.sln",
            "global.json",
            "README.md",
            "LICENSE",
            ".editorconfig",
            ".gitignore",
            ".gitattributes",
            "pyproject.toml",
        ]
    ]
    return sorted(files)


def source_snapshot() -> dict[str, str]:
    return {
        path.relative_to(ROOT).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest()
        for path in source_files()
    }


def run(arguments: list[str | Path | int], log: Path) -> None:
    print("Running:", " ".join(map(str, arguments)), flush=True)
    with log.open("w", encoding="utf-8") as output:
        completed = subprocess.run(
            list(map(str, arguments)), cwd=ROOT, stdout=output, stderr=subprocess.STDOUT
        )
    if completed.returncode:
        raise RuntimeError(f"Command failed ({completed.returncode}); see {log}")


def parse_arguments() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--workers", type=int, default=8)
    parser.add_argument(
        "--require-git",
        action="store_true",
        help="require a clean Git revision for CI release candidates",
    )
    args = parser.parse_args()
    if args.workers < 1:
        parser.error("workers must be positive")
    return args


def git_identity(require_git: bool) -> tuple[str | None, bool]:
    git = subprocess.run(["git", "rev-parse", "HEAD"], cwd=ROOT, capture_output=True, text=True)
    revision = git.stdout.strip() if git.returncode == 0 else None
    clean = (
        revision is not None
        and not subprocess.check_output(
            ["git", "status", "--porcelain", "--untracked-files=normal"], cwd=ROOT, text=True
        ).strip()
    )
    if require_git and not clean:
        raise ValueError("CI release candidates require a clean Git checkout.")
    return revision, clean


def archive_sources(staging: Path) -> dict[str, str]:
    before = source_snapshot()
    (staging / "source-manifest.json").write_text(
        json.dumps(before, indent=2) + "\n", encoding="utf-8"
    )
    with zipfile.ZipFile(staging / "source.zip", "x", zipfile.ZIP_DEFLATED) as archive:
        for relative in before:
            archive.write(ROOT / relative, relative)
    return before


def verify_frozen_release(staging: Path, version: str, workers: int) -> dict[str, Any]:
    run(["bash", "scripts/verify.sh"], staging / "verification.log")
    package = staging / f"Talgha.SlotEngine.{version}.nupkg"
    shutil.copyfile(ROOT / "artifacts" / package.name, package)
    extract_package(package, staging, version)
    shutil.copytree(ROOT / "artifacts/verification/replay", staging / "replay")
    game = staging / "GinAndSunriseGame.json"
    engine = staging / "Talgha.SlotEngine.dll"
    mean = staging / "independent-mean.json"
    run(
        [
            sys.executable,
            ROOT / "scripts/analyze-gin-and-sunrise.py",
            game,
            "--self-check",
            "--output",
            mean,
        ],
        staging / "independent-math.log",
    )
    if read_json(mean) != read_json(ROOT / "docs/math/gin-and-sunrise-exact.json"):
        raise ValueError("Packaged game differs from the reviewed independent mean.")
    verifier_project = (
        ROOT / "tools/Talgha.SlotEngine.ReleaseMath/Talgha.SlotEngine.ReleaseMath.csproj"
    )
    run(
        [
            "dotnet",
            "build",
            verifier_project,
            "-c",
            "Release",
            "--no-restore",
            f"-p:EngineAssembly={engine}",
            "-o",
            staging / "verifier",
        ],
        staging / "verifier-build.log",
    )
    distribution = staging / "distribution.json"
    run(
        [
            "dotnet",
            staging / "verifier/Talgha.SlotEngine.ReleaseMath.dll",
            game,
            mean,
            distribution,
            workers,
        ],
        staging / "enumeration.log",
    )
    shutil.copyfile(
        ROOT / "docs/math/gin-and-sunrise-distribution.json", staging / "baseline-distribution.json"
    )
    current = read_json(distribution)
    compare_distribution(current, read_json(staging / "baseline-distribution.json"))
    verify_bindings(
        package, game, engine, mean, current, read_json(staging / "replay/report.json"), version
    )
    return current


def release_manifest(
    version: str, revision: str | None, clean: bool, current: dict[str, Any]
) -> dict[str, Any]:
    return {
        "format": "talgha-engine-release-v1",
        "packageVersion": version,
        "status": "verified-candidate" if clean else "local-verification",
        "sourceRevision": revision,
        "sourceTreeClean": clean,
        "verifiedAtUtc": datetime.now(timezone.utc).isoformat(),
        "sdk": subprocess.check_output(["dotnet", "--version"], cwd=ROOT, text=True).strip(),
        "runtimes": subprocess.check_output(["dotnet", "--list-runtimes"], text=True).splitlines(),
        "python": sys.version,
        "engineBuildId": current["EngineBuildId"],
        "engineVersion": current["EngineVersion"],
        "gameId": current["GameId"],
        "mathVersion": current["MathVersion"],
        "gameFingerprint": current["Fingerprint"],
        "packageCanonicalSha256": current["PackageCanonicalSha256"],
        "moduleScope": "Built-in higher-card-v1; external modules require their own acceptance and release evidence.",
        "checks": {
            "repositoryVerification": "passed",
            "independentMean": "passed",
            "packagedReplay": "passed",
            "exhaustiveDistribution": "passed",
            "baselineComparison": "passed",
            "stopCombinations": current["StopCombinations"],
        },
        "approvals": [],
        "publication": "Not published; technical verification is not commercial or regulatory approval.",
    }


def main() -> None:
    args = parse_arguments()
    version = ET.parse(ROOT / "Directory.Build.props").findtext(".//Version")
    if not re.fullmatch(r"\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?", version or ""):
        raise ValueError("A concrete package release version is required.")
    releases = ROOT / "artifacts/releases"
    destination = releases / version
    require_new_release(destination)
    revision, clean = git_identity(args.require_git)
    releases.mkdir(parents=True, exist_ok=True)
    staging = Path(tempfile.mkdtemp(prefix=f".staging-{version}-", dir=releases))
    print(f"Release work and logs: {staging}", flush=True)
    before = archive_sources(staging)
    current = verify_frozen_release(staging, version, args.workers)
    if source_snapshot() != before:
        raise ValueError("Source files changed during release verification; no release was sealed.")
    manifest = release_manifest(version, revision, clean, current)
    seal_release(staging, destination, manifest)
    print(f"Verified release bundle: {destination}", flush=True)


if __name__ == "__main__":
    main()
