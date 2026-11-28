import io
import json
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from verification_support import check_links, check_package, cleanup, save_replay


class VerificationSupportTests(unittest.TestCase):
    def test_links_ignore_fenced_examples_and_reject_missing_heading(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "docs").mkdir()
            (root / "docs/guide.md").write_text("# A heading\n", encoding="utf-8")
            readme = root / "README.md"
            readme.write_text(
                "[Guide](docs/guide.md#a-heading)\n```text\n[Example](missing.md)\n```\n",
                encoding="utf-8",
            )
            with patch("verification_support.ROOT", root):
                check_links()
                readme.write_text("[Guide](docs/guide.md#missing)\n", encoding="utf-8")
                with self.assertRaisesRegex(ValueError, "Broken heading"):
                    check_links()
                readme.write_text("[Guide](missing.md)\n", encoding="utf-8")
                with self.assertRaisesRegex(ValueError, "Broken link"):
                    check_links()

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
