"""Validation shared by the release gate and its regression tests."""

import hashlib
import json
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path
from typing import Any


def sha256(path: Path | str) -> str:
    with Path(path).open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest().upper()


def read_json(path: Path | str) -> dict[str, Any]:
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def compare_distribution(current: dict[str, Any], baseline: dict[str, Any]) -> None:
    # Only release identity/provenance may change without an intentional math-baseline change.
    metadata = {
        "EngineVersion",
        "EngineBuildId",
        "EngineSha256",
        "GameFileSha256",
        "Fingerprint",
        "PackageCanonicalSha256",
        "IndependentReferenceSha256",
    }
    expected = {key: value for key, value in baseline.items() if key not in metadata}
    actual = {key: value for key, value in current.items() if key not in metadata}
    if actual != expected:
        raise ValueError("Exhaustive distribution differs from the reviewed mathematical baseline.")


def require_field(report: dict[str, Any], field: str, expected: Any, context: str) -> None:
    if report.get(field) != expected:
        raise ValueError(f"{context}: {field} does not match the frozen release.")


def verify_bindings(
    package: Path,
    game: Path,
    engine: Path,
    mean: Path,
    distribution: dict[str, Any],
    replay: dict[str, Any],
    version: str,
) -> None:
    require_field(distribution, "EngineSha256", sha256(engine), "Distribution")
    require_field(distribution, "GameFileSha256", sha256(game), "Distribution")
    require_field(distribution, "IndependentReferenceSha256", sha256(mean), "Distribution")
    require_field(
        distribution,
        "PackageCanonicalSha256",
        read_json(mean)["packageCanonicalSha256"],
        "Distribution",
    )

    if replay.get("passed") is not True:
        raise ValueError("Replay evidence: recovery did not pass.")
    require_field(replay, "packageSha256", sha256(package), "Replay evidence")
    require_field(replay, "dllSha256", sha256(engine), "Replay evidence")
    require_field(replay, "gameJsonSha256", sha256(game), "Replay evidence")
    for field in ("EngineBuildId", "Fingerprint", "EngineVersion"):
        require_field(replay, field, distribution[field], "Replay evidence")
    if distribution["EngineVersion"].split("+", 1)[0] != version:
        raise ValueError("Engine and package release versions differ.")


def extract_package(package: Path, destination: Path, version: str) -> None:
    with zipfile.ZipFile(package) as archive:
        names = archive.namelist()
        if len(names) != len(set(names)):
            raise ValueError("Duplicate package entries are not accepted.")
        nuspecs = [name for name in names if name.endswith(".nuspec")]
        if len(nuspecs) != 1:
            raise ValueError("Expected one package manifest.")
        metadata = ET.fromstring(archive.read(nuspecs[0])).find("{*}metadata")
        if (
            metadata.find("{*}id").text != "Talgha.SlotEngine"
            or metadata.find("{*}version").text != version
        ):
            raise ValueError("NuGet package identity differs from the release.")
        for entry, target in [
            ("lib/net10.0/Talgha.SlotEngine.dll", "Talgha.SlotEngine.dll"),
            ("samples/GinAndSunriseGame.json", "GinAndSunriseGame.json"),
        ]:
            # Extract explicit entries only; never trust ZIP paths as filesystem destinations.
            (destination / target).write_bytes(archive.read(entry))


def require_new_release(destination: Path) -> None:
    if destination.exists():
        raise FileExistsError(
            f"Release {destination.name} already exists; select a new version, never overwrite it."
        )


def seal_release(staging: Path, destination: Path, manifest: dict[str, Any]) -> None:
    require_new_release(destination)
    manifest["files"] = {
        path.relative_to(staging).as_posix(): sha256(path)
        for path in sorted(staging.rglob("*"))
        if path.is_file()
    }
    (staging / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    # Same-parent rename publishes the entire successful bundle, and fails if the version exists.
    staging.rename(destination)
