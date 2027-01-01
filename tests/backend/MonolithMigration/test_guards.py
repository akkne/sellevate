"""Контракт старой установки и проверки, которые должны останавливать перенос."""
from collections import defaultdict
import json
from pathlib import Path
import re
import subprocess
import tempfile
import unittest
from unittest.mock import Mock, patch

from scripts.monolith_migration.__main__ import project_lock
from scripts.monolith_migration.broker import SUBSCRIPTIONS, TOPICS, parse_offsets, pending_consumers
from scripts.monolith_migration.commands import Compose, MigrationError, ROOT
from scripts.monolith_migration.migration import Migration, check_archives, digest, expected_target
from scripts.monolith_migration.postgres import MODULES, OUTBOX_MODULES, Postgres


class ContractTests(unittest.TestCase):
    def test_source_matches_ef_and_migrations(self):
        for db, baseline in MODULES.items():
            sql = (ROOT / f"docs/contracts/database/{db}.sql").read_text(encoding="utf-8-sig")
            tables = re.findall('^CREATE TABLE "(\\w+)"', sql, re.MULTILINE)
            self.assertEqual(sorted(tables), baseline["tables"], db)
            self.assertEqual(db in OUTBOX_MODULES, "OutboxMessages" in tables)
            files = (ROOT / f"backend/{db}-service").glob("*/Infrastructure/Data/Migrations/*.cs")
            ids = [name for f in files for name in re.findall(r'\[Migration\("([^"]+)"\)\]', f.read_text())]
            self.assertEqual(sorted(ids), baseline["migrations"], db)

    def test_every_consumer_is_checked(self):
        source = (ROOT / "backend/building-blocks/BuildingBlocks/Eventing/Topics.cs").read_text()
        names = dict(re.findall(r'public const string (\w+) = "([^"]+)"', source))
        self.assertEqual(names.pop("DeadLetterSuffix"), ".dlt")
        self.assertEqual(set(names.values()), TOPICS)
        actual = defaultdict(set)
        for path in (ROOT / "backend").glob("*-service/*/**/*Consumer.cs"):
            code = path.read_text()
            if ": KafkaConsumerBackgroundService" not in code:
                continue
            project = path.relative_to(ROOT).parts[:3]
            group = json.loads(ROOT.joinpath(*project, "appsettings.json").read_text())["Kafka"]["ConsumerGroupId"]
            declared = code.split(" Topics =>", 1)[1].split(";", 1)[0]
            topics = re.findall(r"\bTopics\.(\w+)", declared)
            self.assertTrue(topics, path)
            actual[group].update(names[t] for t in topics)
        self.assertEqual(actual, SUBSCRIPTIONS)

    def test_target_is_only_existing_stores(self):
        for site in (False, True):
            args = ["docker", "compose", "--env-file", ".env.example", "-p", "migrationcheck",
                    "-f", "docker-compose.monolith.yml"]
            if site:
                args += ["-f", "docker-compose.monolith.site.yml"]
            config = json.loads(subprocess.check_output([*args, "config", "--format", "json"], cwd=ROOT))
            self.assertEqual(set(config["services"]), {"postgres", "mongo", "redis", "analytics-redis", "minio"})
            self.assertEqual(len(config["volumes"]), 5)
            for key, volume in config["volumes"].items():
                self.assertTrue(volume["external"])
                self.assertEqual(volume["name"], "migrationcheck_" + key)
            self.assertNotIn("kafka", json.dumps(config).lower())


class BrokerTests(unittest.TestCase):
    def test_missing_topic_duplicate_partition_and_unknown_format(self):
        valid = "\n".join(f"{topic}:0:0" for topic in TOPICS)
        self.assertEqual(len(parse_offsets(valid)), len(TOPICS))
        for broken in ("", "user.registered:0:1", valid + "\n?", valid + "\nxp.granted:0:1"):
            with self.assertRaises(MigrationError):
                parse_offsets(broken)

    def test_all_groups_all_partitions_and_dead_letters(self):
        start = {("user.registered", "0"): 0, ("user.registered", "1"): 0, ("user.registered.dlt", "0"): 7}
        end = {**start, ("user.registered", "1"): 9}
        groups = [f"{name} user.registered 1 9 9 0 - - -" for name, topics in SUBSCRIPTIONS.items()
                  if "user.registered" in topics]
        self.assertGreater(len(groups), 1)
        full = "\n".join(groups)
        self.assertEqual(pending_consumers(start, end, full), [])
        self.assertTrue(pending_consumers(start, end, "\n".join(groups[1:])))
        self.assertTrue(pending_consumers(start, end, full.replace(" 9 9 ", " 8 9 ")))
        self.assertTrue(pending_consumers(start, {**end, ("user.registered.dlt", "0"): 8}, full))
        with self.assertRaises(MigrationError):
            pending_consumers(start, end, full.replace(" - - -", " live - -"))
        with self.assertRaises(MigrationError):
            pending_consumers(start, {**end, ("user.registered", "2"): 0}, full)


class SafetyTests(unittest.TestCase):
    def test_lock_covers_all_extractions_for_the_same_installation(self):
        with tempfile.TemporaryDirectory() as project, project_lock(project):
            result = subprocess.run([ROOT / "scripts/migrate-services-to-monolith.sh",
                                     "--project-dir", project, "--plan"], capture_output=True, text=True)
            self.assertEqual(result.returncode, 1)
            self.assertIn("Уже идёт", result.stderr)
            self.assertFalse(list(Path(project).iterdir()))

    def test_apply_cannot_be_abbreviated_or_combined_with_verify(self):
        for args in (["--a"], ["--plan", "--apply"], ["--verify", "/tmp", "--target", "anything"]):
            result = subprocess.run([ROOT / "scripts/migrate-services-to-monolith.sh", *args],
                                    capture_output=True, text=True)
            self.assertEqual(result.returncode, 2, args)
            self.assertNotIn("Исходный проект", result.stdout)

    def test_source_writes_and_wrong_names_forbidden(self):
        compose = Mock()
        pg = Postgres(compose)
        for db in MODULES:
            with self.assertRaises(MigrationError):
                pg._write(db, "SELECT 1")
        for target in ["identity", "postgres", "sellevate_build_1", "sellevate_monolith;--", "sellevate_monolith_" + "a" * 50]:
            with self.assertRaises(MigrationError):
                pg.cluster(target)
            with self.assertRaises(MigrationError):
                pg.publish(target)
        compose.postgres_command.assert_not_called()

    def test_default_is_read_only_even_for_admin(self):
        with patch.object(Compose, "container", return_value="isolated"), \
                patch("scripts.monolith_migration.commands.execute", return_value="") as run:
            Compose().postgres_command("pg_dump", ["-d", "learning"], description="test")
            self.assertIn("default_transaction_read_only=on", " ".join(run.call_args.args[0]))

    def test_original_inventory_keeps_dispatched_messages(self):
        original = {db: {"table:OutboxMessages": "ddl", "rows:OutboxMessages": [8, "hash"],
                         "rows:Other": [7, "data"]} for db in OUTBOX_MODULES}
        new = expected_target(original)
        for db in OUTBOX_MODULES:
            self.assertEqual(new[db], {"rows:Other": [7, "data"]})
            self.assertIn("rows:OutboxMessages", original[db])

    def test_archive_missing_modified_or_incomplete(self):
        with tempfile.TemporaryDirectory() as root:
            folder = Path(root)
            hashes = {}
            for name in MODULES:
                path = folder / f"{name}.dump"
                path.write_bytes(b"fixture")
                hashes[name] = digest(path)
            check_archives(folder, hashes)
            with self.assertRaises(MigrationError):
                check_archives(folder, {})
            path.write_bytes(b"changed")
            with self.assertRaises(MigrationError):
                check_archives(folder, hashes)
            path.unlink()
            with self.assertRaises(MigrationError):
                check_archives(folder, hashes)

    def test_apply_stops_before_dump(self):
        for reason in ("exists", "sessions", "prepared", "active", "space", "pending", "repo"):
            with self.subTest(reason=reason):
                compose = Mock()
                compose.data_space.return_value = 0 if reason == "space" else 10**12
                compose.running_writers.return_value = ["identity"] if reason == "active" else []
                job = Migration(compose)
                job.pg = Mock()
                job.pg.cluster.return_value = dict(size=1, system="1", exists=reason == "exists",
                                                   sessions=reason == "sessions", prepared=reason == "prepared")
                job.pg.inspect_source.return_value = dict(tables=1, migrations=1, pending=int(reason == "pending"))
                with patch("builtins.print"), self.assertRaises(MigrationError):
                    job.prepare("sellevate_monolith", ROOT if reason == "repo" else Path(tempfile.gettempdir()))
                job.pg.dump.assert_not_called()
                job.pg.create_stage.assert_not_called()
