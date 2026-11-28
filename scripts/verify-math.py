#!/usr/bin/env python3
"""Fast independent math and release-tool contract checks used by normal verification."""
import copy
import importlib.util
import json
from pathlib import Path
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("independent_math", ROOT / "scripts/analyze-gin-and-sunrise.py")
math = importlib.util.module_from_spec(spec)
spec.loader.exec_module(math)


def main():
    math.self_check()
    result = math.analyze(math.read_package(ROOT / "samples/GinAndSunriseGame.json"))
    expected = math.read_package(ROOT / "docs/math/gin-and-sunrise-exact.json")
    if result != expected:
        raise ValueError("Independent mean or package identity differs from the checked-in reference; review the math release.")
    output = ROOT / "artifacts/verification/math"
    output.mkdir(parents=True, exist_ok=True)
    (output / "independent-mean.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    executable = ROOT / "tools/Talgha.SlotEngine.ReleaseMath/bin/Release/net10.0/Talgha.SlotEngine.ReleaseMath.dll"
    with tempfile.TemporaryDirectory(prefix="reference-check-", dir=output) as directory:
        work = Path(directory)
        package = math.read_package(ROOT / "samples/PaylineGame.json")
        for variant in [package, dict(package, gameId="unicode-🍒-<>&\n\u007f")]:
            (work / "game.json").write_text(json.dumps(variant), encoding="utf-8")
            reference = math.analyze(variant)
            (work / "reference.json").write_text(json.dumps(reference), encoding="utf-8")
            subprocess.run(["dotnet", str(executable), str(work / "game.json"),
                            str(work / "reference.json"), str(work / "result.json"), "1"], check=True)
            distribution = math.read_package(work / "result.json")
            if distribution["RtpFraction"] != "7/8" or distribution["PayoutUnitsToStopCount"] != {"0": 54, "400": 2, "600": 8}:
                raise ValueError("Tiny exact distribution changed.")
        changed = copy.deepcopy(variant)
        changed["reels"][0] = changed["reels"][0][1:] + changed["reels"][0][:1]
        if math.analyze(changed)["rtpFraction"] != reference["rtpFraction"]:
            raise AssertionError("Regression fixture must retain RTP while changing package contents.")
        (work / "game.json").write_text(json.dumps(changed), encoding="utf-8")
        rejected = subprocess.run(["dotnet", str(executable), str(work / "game.json"),
                                   str(work / "reference.json"), str(work / "must-not-exist.json"), "1"],
                                  capture_output=True, text=True)
        if (rejected.returncode == 0 or "packageCanonicalSha256" not in rejected.stdout + rejected.stderr
                or "stops in" in rejected.stdout or (work / "must-not-exist.json").exists()):
            raise AssertionError("Mismatched reference must fail before enumeration or report creation.")
    print("Math verification passed: independent self-check, exact reference identity, Unicode canonical hashing, tiny distribution, and mismatched-package rejection.")


if __name__ == "__main__":
    main()
