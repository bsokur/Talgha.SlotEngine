import copy
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from release_evidence import compare_distribution, seal_release, sha256, verify_bindings


class ReleaseEvidenceTests(unittest.TestCase):
    def test_changed_histogram_rejected_even_with_same_rtp(self):
        baseline = {
            "RtpFraction": "1",
            "PayoutUnitsToStopCount": {"0": 1, "2": 1},
            "EngineBuildId": "old",
            "Fingerprint": "old-format",
        }
        current = dict(
            baseline,
            EngineBuildId="new",
            PackageCanonicalSha256="hash",
            Fingerprint="current-format",
        )
        compare_distribution(current, baseline)
        current["PayoutUnitsToStopCount"] = {"1": 2}
        with self.assertRaisesRegex(ValueError, "baseline"):
            compare_distribution(current, baseline)

    def test_existing_release_is_never_overwritten(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            staging, destination = root / "staging", root / "1.0.1"
            staging.mkdir()
            (staging / "engine.dll").write_bytes(b"original")
            seal_release(staging, destination, {"version": "1.0.1"})
            recorded = json.loads((destination / "manifest.json").read_text())
            self.assertEqual(sha256(destination / "engine.dll"), recorded["files"]["engine.dll"])
            staging.mkdir()
            (staging / "engine.dll").write_bytes(b"replacement")
            with self.assertRaises(FileExistsError):
                seal_release(staging, destination, {"version": "1.0.1"})
            self.assertEqual(b"original", (destination / "engine.dll").read_bytes())

    def test_evidence_must_bind_every_frozen_artifact_and_build(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            package, game, engine, mean = [
                root / name for name in ("release.nupkg", "game.json", "engine.dll", "mean.json")
            ]
            package.write_bytes(b"package")
            game.write_bytes(b"game")
            engine.write_bytes(b"engine")
            mean.write_text('{"packageCanonicalSha256":"canonical"}')
            distribution = {
                "EngineSha256": sha256(engine),
                "GameFileSha256": sha256(game),
                "IndependentReferenceSha256": sha256(mean),
                "PackageCanonicalSha256": "canonical",
                "EngineBuildId": "build",
                "Fingerprint": "fingerprint",
                "EngineVersion": "1.0.1+revision",
            }
            replay = {
                "passed": True,
                "packageSha256": sha256(package),
                "dllSha256": sha256(engine),
                "gameJsonSha256": sha256(game),
                "EngineBuildId": "build",
                "Fingerprint": "fingerprint",
                "EngineVersion": "1.0.1+revision",
            }
            verify_bindings(package, game, engine, mean, distribution, replay, "1.0.1")
            for key in replay:
                with self.subTest(replay_field=key):
                    altered = copy.deepcopy(replay)
                    altered[key] = False if key == "passed" else "wrong"
                    with self.assertRaises(ValueError):
                        verify_bindings(package, game, engine, mean, distribution, altered, "1.0.1")
            for key in (
                "EngineSha256",
                "GameFileSha256",
                "IndependentReferenceSha256",
                "PackageCanonicalSha256",
            ):
                with self.subTest(distribution_field=key):
                    altered = dict(distribution, **{key: "wrong"})
                    with self.assertRaises(ValueError):
                        verify_bindings(package, game, engine, mean, altered, replay, "1.0.1")
            with self.assertRaisesRegex(ValueError, "versions"):
                verify_bindings(package, game, engine, mean, distribution, replay, "1.0.2")


if __name__ == "__main__":
    unittest.main()
