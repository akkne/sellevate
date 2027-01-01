import json
import os
from pathlib import Path
import tempfile
import unittest
from unittest.mock import Mock, patch

from scripts.monolith_migration.commands import MigrationError
from scripts.monolith_migration.migration import digest, locked_run, save, verified_run, verify_transfer
from scripts.monolith_migration.postgres import MODULES


def receipt_folder(folder, *, target="sellevate_monolith", system="123", oid="456", writes=None, source=None):
    """The same closed v1 layout as an older completed transfer. There is no initial receipt."""
    hashes = {}
    folder.mkdir(mode=0o700)
    for name in MODULES:
        path = folder / f"{name}.dump"
        path.write_bytes(b"fixture")
        hashes[name] = digest(path)
    save(folder / "run.json", {"stage": "sellevate_build_123", "target": target, "system": system})
    save(folder / "manifest.json", {
        "version": 1, "system": system, "target": target, "sha256": hashes,
        "source": source or {name: {} for name in [*MODULES, "hangfire"]}, "kafka": {},
    })
    save(folder / "complete.json", {"manifest_sha256": digest(folder / "manifest.json"), "database_oid": oid})
    mock = Mock()
    mock.verify_snapshot.return_value = writes or {name: [0, 0, 0, None] for name in MODULES}
    return mock


class ReceiptTests(unittest.TestCase):
    def setUp(self):
        root = tempfile.TemporaryDirectory()
        self.addCleanup(root.cleanup)
        self.folder = Path(root.name) / "backup"
        self.path = self.folder / "verified.json"
        self.job = receipt_folder(self.folder)
        printer = patch("builtins.print")
        printer.start()
        self.addCleanup(printer.stop)

    def verify(self):
        verify_transfer(self.folder, lambda: self.job)

    def test_v1_completion_needs_a_successful_repeat_check(self):
        with self.assertRaises(FileNotFoundError):
            verified_run(self.folder)
        self.verify()
        self.verify()
        report = verified_run(self.folder)
        self.assertEqual(report["database_oid"], "456")
        self.assertEqual(report["system"], "123")
        self.assertEqual(report["source_writes"], self.job.verify_snapshot.return_value)
        self.assertEqual(len(list(self.folder.glob("*.dump"))), 7)

    def test_retry_invalidates_earlier_success_even_before_compose_lookup(self):
        self.verify()
        with self.assertRaises(MigrationError):
            verify_transfer(self.folder, Mock(side_effect=MigrationError("unavailable")))
        self.assertFalse(self.path.exists())
        self.verify()
        self.job.verify_snapshot.side_effect = KeyboardInterrupt
        with self.assertRaises(KeyboardInterrupt):
            self.verify()
        self.assertFalse(self.path.exists())

    def test_lock_excludes_verifiers_and_the_installer(self):
        self.verify()
        old = self.path.read_bytes()
        with locked_run(self.folder), self.assertRaises(MigrationError):
            self.verify()
        self.assertEqual(self.path.read_bytes(), old)

    def test_changed_manifest_archive_and_oid_are_rejected(self):
        self.verify()
        for name in ["manifest.json", "company.dump", "complete.json"]:
            path = self.folder / name
            original = path.read_bytes()
            with self.subTest(name=name):
                path.write_bytes(original.replace(b'"456"', b'"457"') if name == "complete.json" else original + b" ")
                with self.assertRaises(MigrationError):
                    verified_run(self.folder)
                path.write_bytes(original)

    def test_no_public_folder_links_foreign_files_or_hardlinks_are_overwritten(self):
        self.folder.chmod(0o755)
        with self.assertRaises(MigrationError):
            self.verify()
        self.folder.chmod(0o700)
        link = self.folder.parent / "redirect"
        link.symlink_to(self.folder, target_is_directory=True)
        with self.assertRaises(OSError):
            verify_transfer(link, lambda: self.job)

        content = json.dumps({"operator": "untouched"})
        other = self.folder.parent / "other.json"
        other.write_text(content)
        for link_type in ("file", "symlink", "hardlink"):
            with self.subTest(link_type=link_type):
                if link_type == "file":
                    self.path.write_text(content)
                elif link_type == "symlink":
                    self.path.symlink_to(other)
                else:
                    os.link(other, self.path)
                with self.assertRaises((MigrationError, OSError)):
                    self.verify()
                self.assertEqual(self.path.read_text(), content)
                self.assertEqual(other.read_text(), content)
                self.path.unlink()

    def test_metadata_symlink_or_changed_report_cannot_issue_receipt(self):
        path = self.folder / "manifest.json"
        real = path.rename(self.folder.parent / "manifest.json")
        path.symlink_to(real)
        with self.assertRaises(OSError):
            self.verify()
        self.assertFalse(self.path.exists())
        path.unlink()
        real.rename(path)
        self.job.verify_snapshot.side_effect = lambda *_: path.write_bytes(path.read_bytes() + b"\n")
        with self.assertRaises(MigrationError):
            self.verify()
        self.assertFalse(self.path.exists())

    def test_receipt_from_another_cluster_is_never_replaced_or_accepted(self):
        self.verify()
        data = json.loads(self.path.read_text())
        data["system"] = "6543"
        self.path.write_text(json.dumps(data))
        with self.assertRaises(MigrationError):
            self.verify()
        with self.assertRaises(MigrationError):
            verified_run(self.folder)
        self.assertEqual(json.loads(self.path.read_text()), data)
