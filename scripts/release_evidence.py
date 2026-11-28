"""Validation shared by the release gate and its regression tests."""
import hashlib
import json
from pathlib import Path
import xml.etree.ElementTree as ET
import zipfile


def sha256(path):
    with Path(path).open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest().upper()


def read_json(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def compare_distribution(current, baseline):
    # Only release identity/provenance may change without an intentional math-baseline change.
    metadata = {"EngineVersion", "EngineBuildId", "EngineSha256", "GameFileSha256", "Fingerprint",
                "PackageCanonicalSha256", "IndependentReferenceSha256"}
    expected = {key: value for key, value in baseline.items() if key not in metadata}
    actual = {key: value for key, value in current.items() if key not in metadata}
    if actual != expected:
        raise ValueError("Exhaustive distribution differs from the reviewed mathematical baseline.")


def verify_bindings(package, game, engine, mean, distribution, replay, version):
    if distribution["EngineSha256"] != sha256(engine) or distribution["GameFileSha256"] != sha256(game):
        raise ValueError("Distribution does not identify the frozen engine and game bytes.")
    if (distribution["IndependentReferenceSha256"] != sha256(mean)
            or distribution["PackageCanonicalSha256"] != read_json(mean)["packageCanonicalSha256"]):
        raise ValueError("Distribution does not identify the independent reference.")
    if (not replay["passed"] or replay["packageSha256"] != sha256(package)
            or replay["dllSha256"] != sha256(engine) or replay["gameJsonSha256"] != sha256(game)
            or replay["EngineBuildId"] != distribution["EngineBuildId"]
            or replay["Fingerprint"] != distribution["Fingerprint"]
            or replay["EngineVersion"] != distribution["EngineVersion"]):
        raise ValueError("Replay evidence does not identify this package, engine, and game.")
    if distribution["EngineVersion"].split("+", 1)[0] != version:
        raise ValueError("Engine and package release versions differ.")


def extract_package(package, destination, version):
    with zipfile.ZipFile(package) as archive:
        names = archive.namelist()
        if len(names) != len(set(names)):
            raise ValueError("Duplicate package entries are not accepted.")
        nuspecs = [name for name in names if name.endswith(".nuspec")]
        if len(nuspecs) != 1:
            raise ValueError("Expected one package manifest.")
        metadata = ET.fromstring(archive.read(nuspecs[0])).find("{*}metadata")
        if metadata.find("{*}id").text != "Talgha.SlotEngine" or metadata.find("{*}version").text != version:
            raise ValueError("NuGet package identity differs from the release.")
        for entry, target in [("lib/net10.0/Talgha.SlotEngine.dll", "Talgha.SlotEngine.dll"),
                              ("samples/GinAndSunriseGame.json", "GinAndSunriseGame.json")]:
            # Extract explicit entries only; never trust ZIP paths as filesystem destinations.
            (destination / target).write_bytes(archive.read(entry))


def require_new_release(destination):
    if destination.exists():
        raise FileExistsError(f"Release {destination.name} already exists; select a new version, never overwrite it.")


def seal_release(staging, destination, manifest):
    require_new_release(destination)
    manifest["files"] = {path.relative_to(staging).as_posix(): sha256(path)
                         for path in sorted(staging.rglob("*")) if path.is_file()}
    (staging / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    # Same-parent rename publishes the entire successful bundle, and fails if the version exists.
    staging.rename(destination)
