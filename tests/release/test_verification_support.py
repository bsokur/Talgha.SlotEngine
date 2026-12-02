import io
import json
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from verification_support import check_package, cleanup, save_replay


class VerificationSupportTests(unittest.TestCase):
    def test_incomplete_package_is_rejected(self):
        with zipfile.ZipFile(io.BytesIO(), "w") as archive:
            with self.assertRaisesRegex(ValueError, "missing or has empty"):
                check_package(archive)

    def test_failed_recovery_does_not_publish_evidence(self):
        with tempfile.TemporaryDirectory() as directory:
            work = Path(directory)
            (work / "recovery.json").write_text(json.dumps({"passed": False}), encoding="utf-8")
            evidence = work / "evidence"
            with self.assertRaisesRegex(ValueError, "successful report"):
                save_replay(work / "package.nupkg", work, evidence)
            self.assertFalse(evidence.exists())

    def test_cleanup_rejects_unowned_directory(self):
        with tempfile.TemporaryDirectory() as directory:
            work = Path(directory)
            with self.assertRaisesRegex(ValueError, "Refusing to clean"):
                cleanup(work, "talgha-package.")
            self.assertTrue(work.exists())
