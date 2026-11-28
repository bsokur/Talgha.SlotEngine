import argparse
import importlib.util
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

SCRIPTS = Path(__file__).resolve().parents[2] / "scripts"
sys.path.insert(0, str(SCRIPTS))
spec = importlib.util.spec_from_file_location("prepare_release", SCRIPTS / "prepare-release.py")
release = importlib.util.module_from_spec(spec)
spec.loader.exec_module(release)


class PrepareReleaseTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="release tests with spaces ")
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        root_patch = patch.object(release, "ROOT", self.root)
        root_patch.start()
        self.addCleanup(root_patch.stop)
        for path in release.source_files():
            path.write_text("fixture", encoding="utf-8")
        (self.root / "Directory.Build.props").write_text(
            "<Project><PropertyGroup><Version>1.0.1</Version></PropertyGroup></Project>",
            encoding="utf-8",
        )
        arguments = patch.object(
            release,
            "parse_arguments",
            return_value=argparse.Namespace(workers=1, require_git=False),
        )
        arguments.start()
        self.addCleanup(arguments.stop)
        identity = patch.object(release, "git_identity", return_value=(None, False))
        identity.start()
        self.addCleanup(identity.stop)

    def test_failed_command_preserves_diagnostic_log(self):
        log = self.root / "command failure.log"
        with self.assertRaisesRegex(RuntimeError, "Command failed.*7"):
            release.run([sys.executable, "-c", "print('diagnostic'); raise SystemExit(7)"], log)
        self.assertIn("diagnostic", log.read_text(encoding="utf-8"))

    def test_failed_verification_keeps_staging_without_publishing(self):
        with patch.object(
            release, "verify_frozen_release", side_effect=RuntimeError("verification failed")
        ):
            with self.assertRaisesRegex(RuntimeError, "verification failed"):
                release.main()
        releases = self.root / "artifacts/releases"
        self.assertFalse((releases / "1.0.1").exists())
        staging = list(releases.glob(".staging-*"))
        self.assertEqual(1, len(staging))
        self.assertTrue((staging[0] / "source.zip").exists())
        self.assertFalse((staging[0] / "manifest.json").exists())

    def test_source_change_during_verification_prevents_publication(self):
        def change_source(*_):
            (self.root / "README.md").write_text("changed during verification", encoding="utf-8")
            return {}

        with patch.object(release, "verify_frozen_release", side_effect=change_source):
            with self.assertRaisesRegex(ValueError, "Source files changed"):
                release.main()
        self.assertFalse((self.root / "artifacts/releases/1.0.1").exists())

    def test_existing_release_is_rejected_before_building(self):
        destination = self.root / "artifacts/releases/1.0.1"
        destination.mkdir(parents=True)
        sentinel = destination / "manifest.json"
        sentinel.write_text("existing release", encoding="utf-8")
        with patch.object(release, "verify_frozen_release") as verify:
            with self.assertRaises(FileExistsError):
                release.main()
            verify.assert_not_called()
        self.assertEqual("existing release", sentinel.read_text(encoding="utf-8"))
