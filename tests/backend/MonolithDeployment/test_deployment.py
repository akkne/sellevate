"""Exercise the real deployment flow with simulated Docker, Git, HTTP and role commands."""
from __future__ import annotations

import importlib.util
import io
import json
import os
import subprocess
import sys
import tempfile
import unittest
import uuid
from argparse import Namespace
from datetime import datetime, timezone
from pathlib import Path
from unittest.mock import Mock, patch

SCRIPTS = Path(__file__).resolve().parents[3] / "scripts"
sys.path[:0] = [str(SCRIPTS), str(SCRIPTS.parent)]
from monolith_deployment import compose, local, production  # noqa: E402
from scripts.monolith_migration.commands import MigrationError  # noqa: E402
from scripts.monolith_migration.migration import digest, locked_run, save, verify_transfer  # noqa: E402

SPEC = importlib.util.spec_from_file_location("seed_demo_data", SCRIPTS / "seed-demo-data.py")
seed = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(seed)

SHA = "a" * 40
DB = "sellevate_monolith_trial"
PASSWORD = 'a;"sensitive;password'
CONTAINERS = {name: f"{i:012x}" for i, name in enumerate(compose.STORES)}
DEFAULT_TRANSFER = object()
SECRET_TEMPLATES = (None, "", " " * 40, "CHANGE_ME", "  Change_Me_at_least_32_chars_long_secret ",
                    " REPLACE_WITH_" + "x" * 32, "  injected_from_env" + "x" * 32)


def configuration():
    api = {"Database__RequireRestrictedRole": "true", "BackgroundJobs__Enabled": "true", "Jwt__Key": "x" * 36,
           "ConnectionStrings__PostgresPassword": PASSWORD, "OpenAI__Provider": "OpenAi"}
    services = {
        "api": {"environment": api, "image": "test-api", "ports": [
            {"target": 8080, "host_ip": "127.0.0.1", "published": "5001"}]},
        "frontend": {"image": "test-frontend", "ports": [
            {"target": 3000, "host_ip": "127.0.0.1", "published": "3000"}],
            "environment": {"NEXT_PUBLIC_API_URL": "https://api.example.test"},
            "build": {"args": {"NEXT_PUBLIC_GOOGLE_CLIENT_ID": "public"}}},
        "migrate": {"environment": {"ConnectionStrings__PostgresPassword": PASSWORD,
                                    "ConnectionStrings__Postgres": f"Host=postgres;Port=5432;Database={DB};Username=st"},
                    "image": "test-api", "command": ["--migrate-only"]},
        "codex": {"image": "test-codex", "deploy": {"replicas": 0}},
        "traefik": {},
    }
    volumes = {}
    for service, target in compose.STORES.items():
        services[service] = {"volumes": [{"source": service, "target": target, "type": "volume"}]}
        volumes[service] = {"name": service + "_data", "external": True}
    services["postgres"]["environment"] = {"POSTGRES_USER": "st", "POSTGRES_DB": DB}
    return {"name": "example", "services": services, "volumes": volumes}


class DeploymentTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        root = Path(directory.name)
        (root / "scripts").mkdir()
        (root / ".env").touch()
        self.marker = root / ".local-run" / "monolith-active.json"
        for module in (production, compose):
            self.replace(module, "ROOT", root)
            self.replace(module, "ACTIVE", self.marker)
        self.replace(local, "RUNTIME", root / "dev")
        self.replace(sys, "stdout", io.StringIO())
        self.replace(subprocess, "run", self.command)
        self.replace(production, "probe", self.probe)
        self.replace(compose, "probe", self.probe)
        self.replace(local, "probe", self.probe)
        self.config = configuration()
        self.calls = []
        self.failure = ""
        self.services = ""
        self.identity = "123456789|16587"
        self.clients_gone = "t"
        self.revision = SHA
        self.seed_state = "imported"
        self.source_names = set(json.loads((SCRIPTS / "monolith_migration" / "source.json").read_text()))
        self.transfer = root / "transfer"
        self.legacy_counts = {name: [1, 2, 3, None] for name in self.source_names}
        self.snapshots = []
        self.freeze_changes = {}

    def prepare_transfer(self, *, target=DB, system="123456789", oid="16587"):
        folder = self.transfer
        folder.mkdir(mode=0o700)
        hashes = {}
        for name in self.source_names:
            path = folder / f"{name}.dump"
            path.write_bytes(name.encode())
            hashes[name] = digest(path)
        save(folder / "run.json", {"stage": "sellevate_build_123", "target": target, "system": system})
        save(folder / "manifest.json", {"version": 1, "system": system, "target": target, "sha256": hashes,
                                        "source": {name: {} for name in self.source_names}, "kafka": {}})
        save(folder / "complete.json", {"manifest_sha256": digest(folder / "manifest.json"), "database_oid": oid})
        # Generate the real receipt and check all seven archives on activation. Only the live
        # comparison on the old installation is simulated, before these counters may change.
        job = Mock()
        job.verify_snapshot.return_value = self.legacy_counts
        verify_transfer(folder, lambda: job)

    def replace(self, module, key, value):
        patcher = patch.object(module, key, value)
        patcher.start()
        self.addCleanup(patcher.stop)

    def probe(self, host, port, path, **options):
        self.calls.append(f"probe {host}{path}")
        if self.failure == self.calls[-1]:
            raise compose.DeploymentError("probe failed")

    def command(self, command, **options):
        program, *args = command
        program = Path(program).name
        self.assertNotIn(PASSWORD, str(command))
        output = ""
        if program == "git":
            if args[0] == "rev-parse":
                output = SHA
            else:
                self.assertIn(args[0], ("diff", "ls-files"))
        elif program == "prepare-monolith-access.sh":
            self.calls.append(args[0])
        elif program == "tenancy-verify.sh":
            self.calls.append(" ".join([program, *args]))
        else:
            self.assertEqual(program, "docker")
            self.assertEqual(options["env"]["COMPOSE_REMOVE_ORPHANS"], "false")
            if args[0] == "ps":
                output = self.services
            elif args[0] == "inspect":
                name = next(key for key, value in CONTAINERS.items() if value == args[-1])
                output = json.dumps([{"Name": name + "_data", "Destination": compose.STORES[name], "Type": "volume"}])
            elif args[0] == "volume":
                output = "2026-07-01"
            elif args[0] == "image":
                output = self.revision
            elif args[0] == "compose":
                args.pop(0)
                while args[0] in ("-f", "--profile"):
                    args = args[2:]
                if args[0] == "config":
                    output = "" if "--environment" in args else json.dumps(self.config)
                elif args[0] == "ps":
                    output = CONTAINERS[args[-1]]
                elif args[0] == "exec":
                    query = options["input"]
                    if "pg_stat_database" in query:
                        output = self.snapshot(query)
                    else:
                        output = self.identity if "pg_control_system()" in query else self.clients_gone
                else:
                    self.assertIn(args[0], ("up", "stop", "build", "run"))
                    self.calls.append(" ".join(args))
            else:
                self.fail(f"unexpected Docker operation {args[0]}")
        failed = bool(self.failure and self.calls and self.calls[-1] == self.failure)
        return subprocess.CompletedProcess(command, int(failed), output, PASSWORD)

    def snapshot(self, query):
        for name in self.source_names:
            self.assertIn(f"'{name}'", query)
        self.assertIn("pg_stat_activity", query)
        self.assertIn("pg_prepared_xacts", query)
        self.assertIn("pid<>pg_backend_pid()", query)
        self.assertIn("backend_type IN ('client backend', 'logical replication worker')", query)
        self.assertNotIn("autovacuum worker", query)
        self.snapshots.append(query)
        databases = self.source_names.copy() if self.seed_state == "imported" else set()
        if "current_database()" in query:
            databases.add(DB)
        writes = {name: [i, *self.legacy_counts.get(name, [0, 0, 0, None])]
                  for i, name in enumerate(sorted(self.source_names | {DB}))
                  if name in databases}
        status = {"clients": False, "prepared": False, "seed": self.seed_state, "tracking": True, "writes": writes}
        change = self.freeze_changes.get(len(self.snapshots))
        if change:
            change(status)
        return json.dumps(status)

    def release(self, *services, activate=False, from_transfer=DEFAULT_TRANSFER):
        if from_transfer is DEFAULT_TRANSFER:
            from_transfer = self.transfer if activate and self.seed_state == "imported" else None
            if from_transfer and not from_transfer.exists():
                self.prepare_transfer()
        production.deploy(Namespace(checked_revision=SHA, services=services, activate=activate,
                                     from_transfer=from_transfer))

    def activate(self):
        self.release(activate=True)
        self.assertTrue(self.marker.is_file())
        self.assertNotIn(PASSWORD, self.marker.read_text())
        self.assertNotIn("run --rm --no-deps -T migrate", self.calls)
        self.assertFalse(any(c.startswith("build") for c in self.calls))
        for operation in (c for c in self.calls if c.startswith("up ")):
            self.assertIn("--no-deps", operation)
            self.assertFalse(set(operation.split()).intersection(compose.STORES))
        self.assertEqual(self.calls[:2], ["--check-existing", "tenancy-verify.sh --check-data"])
        self.assertNotIn("--verify", self.calls)
        self.assertEqual(["current_database()" in query for query in self.snapshots], [True, True, True, False])
        ingress = self.calls.index(next(c for c in self.calls if c.endswith(" traefik")))
        self.assertLess(self.calls.index("probe 127.0.0.1/readyz"), ingress)
        self.assertGreater(self.calls.index("probe api.example.test/readyz"), ingress)
        self.assertIn("без сверки и обратного переноса", sys.stdout.getvalue())
        self.calls.clear()

    def test_legacy_installation_refuses_automatic_update_before_git_or_docker(self):
        with patch.object(subprocess, "run", side_effect=AssertionError):
            with self.assertRaises(compose.DeploymentError):
                production.deploy(Namespace(checked_revision=None, services=[], activate=False, from_transfer=None))

    def test_activation_then_release_requires_checks_before_maintenance_and_after_ddl(self):
        self.activate()
        self.release()
        self.assertEqual(self.calls[:7], ["--check-existing", "build api frontend", "stop traefik",
                                         "stop --timeout 120 api", "run --rm --no-deps -T migrate",
                                         "--refresh", "tenancy-verify.sh"])
        self.assertTrue(self.calls[7].startswith("up --no-build --no-deps"))
        self.assertFalse(any("AllowCreate" in c or "Seed" in c for c in self.calls))
        self.assertIn("probe api.example.test/healthz", self.calls)

    def test_partial_frontend_release_never_stops_or_migrates_api(self):
        self.activate()
        self.release("frontend")
        self.assertNotIn("stop traefik", self.calls)
        self.assertNotIn("--refresh", self.calls)
        self.assertEqual(self.calls[:2], ["--check-existing", "--verify"])
        self.assertNotIn("tenancy-verify.sh", self.calls)
        self.assertEqual([c.split()[-1] for c in self.calls if c.startswith("up ")], ["frontend"])

    def test_explicit_clean_activation_does_not_require_legacy_sources(self):
        self.seed_state = "complete"
        self.activate()

    def test_import_needs_the_verified_folder_even_if_roles_are_ready(self):
        with self.assertRaisesRegex(compose.DeploymentError, "--from-transfer"):
            self.release(activate=True, from_transfer=None)
        self.assertEqual(self.calls, ["--check-existing"])

    def test_transfer_flag_forbidden_for_clean_installations_and_later_updates(self):
        self.seed_state = "complete"
        with self.assertRaisesRegex(compose.DeploymentError, "--from-transfer"):
            self.release(activate=True, from_transfer=self.transfer)
        self.calls.clear()
        self.snapshots.clear()
        self.activate()
        with self.assertRaisesRegex(compose.DeploymentError, "--from-transfer"):
            self.release(from_transfer=self.transfer)
        self.assertFalse(self.calls)

    def test_valid_receipt_for_another_database_oid_is_refused(self):
        self.prepare_transfer(oid="77777")
        with self.assertRaisesRegex(compose.DeploymentError, "OID"):
            self.release(activate=True)
        self.assertEqual(self.calls, ["--check-existing"])

    def test_valid_receipt_for_another_cluster_is_refused(self):
        self.prepare_transfer(system="987654321")
        with self.assertRaisesRegex(compose.DeploymentError, "кластер"):
            self.release(activate=True)
        self.assertEqual(self.calls, ["--check-existing"])

    def test_valid_receipt_for_another_target_is_refused(self):
        self.prepare_transfer(target="sellevate_monolith_other")
        with self.assertRaisesRegex(compose.DeploymentError, "имени"):
            self.release(activate=True)
        self.assertEqual(self.calls, ["--check-existing"])

    def test_missing_receipt_or_a_corrupted_archive_prevents_activation(self):
        self.prepare_transfer()
        receipt = self.transfer / "verified.json"
        original = receipt.read_bytes()
        receipt.unlink()
        with self.assertRaisesRegex(compose.DeploymentError, "verified.json"):
            self.release(activate=True)
        receipt.write_bytes(original)
        (self.transfer / "company.dump").write_bytes(b"damaged")
        with self.assertRaisesRegex(compose.DeploymentError, "архива company"):
            self.release(activate=True)
        self.assertEqual(self.calls, ["--check-existing", "--check-existing"])
        self.assertFalse(self.marker.exists())

    def test_concurrent_verification_cannot_be_ignored(self):
        self.prepare_transfer()
        with locked_run(self.transfer), self.assertRaises(compose.DeploymentError):
            self.release(activate=True)
        self.assertEqual(self.calls, ["--check-existing"])

    def test_receipt_must_match_the_manifest(self):
        self.prepare_transfer()
        path = self.transfer / "verified.json"
        receipt = json.loads(path.read_text())
        receipt["manifest_sha256"] = "0" * 64
        path.write_text(json.dumps(receipt))
        with self.assertRaisesRegex(compose.DeploymentError, "Квитанция"):
            self.release(activate=True)
        self.assertEqual(self.calls, ["--check-existing"])

    def test_transfer_stays_locked_until_marker_publication(self):
        publish = production.record_activation

        def guarded_publish(installation):
            with self.assertRaises(MigrationError), locked_run(self.transfer):
                self.fail("Concurrent verification could replace the receipt during activation")
            publish(installation)

        with patch.object(production, "record_activation", guarded_publish):
            self.activate()
        with locked_run(self.transfer):
            self.assertTrue(self.marker.is_file())

    def test_finished_write_in_the_gap_between_grants_and_activation_is_not_a_new_baseline(self):
        self.prepare_transfer()
        # No client is left and all future snapshots are stable, but a legacy row changed.
        self.legacy_counts["social"][1] += 1
        with self.assertRaisesRegex(compose.DeploymentError, "изменились исходные базы"):
            self.release(activate=True)
        self.assertEqual(len(self.snapshots), 1)
        self.assertEqual(self.calls, ["--check-existing"])
        self.assertFalse(self.marker.exists())

    def test_probe_configuration_cannot_activate_or_update_a_production_installation(self):
        api = self.config["services"]["api"]["environment"]
        api["BackgroundJobs__Enabled"] = "false"
        with self.assertRaisesRegex(compose.DeploymentError, "MONOLITH_BACKGROUND"):
            self.release(activate=True)
        self.assertFalse(self.calls)
        api["BackgroundJobs__Enabled"] = "true"
        self.activate()
        api["BackgroundJobs__Enabled"] = "False"
        with self.assertRaisesRegex(compose.DeploymentError, "MONOLITH_BACKGROUND"):
            self.release()
        self.assertFalse(self.calls)

    def test_default_and_legacy_templates_cannot_sign_jwt_even_at_32_bytes(self):
        api = self.config["services"]["api"]["environment"]
        for key in (*SECRET_TEMPLATES, "x" * 31):
            with self.subTest(key=key):
                api["Jwt__Key"] = key
                with self.assertRaisesRegex(compose.DeploymentError, "JWT_KEY"):
                    self.release(activate=True)
                self.assertFalse(self.calls)
        api["Jwt__Key"] = "я" * 16  # Exactly 32 UTF-8 bytes.
        self.activate()

    def test_codex_rejects_empty_and_public_service_secrets(self):
        self.config["services"]["codex"]["deploy"]["replicas"] = 1
        api = self.config["services"]["api"]["environment"]
        api["OpenAI__Provider"] = " openai_codex "
        for secret in SECRET_TEMPLATES:
            with self.subTest(secret=secret):
                api["InternalAuth__ServiceSecret"] = secret
                with self.assertRaisesRegex(compose.DeploymentError, "INTERNAL_SERVICE_SECRET"):
                    self.release(activate=True)
                self.assertFalse(self.calls)
        api["InternalAuth__ServiceSecret"] = "x" * 40
        self.activate()

    def test_first_activation_checks_tenant_links_before_starting_any_service(self):
        self.failure = "tenancy-verify.sh --check-data"
        with self.assertRaises(compose.DeploymentError):
            self.release(activate=True)
        self.assertEqual(self.calls, ["--check-existing", self.failure])
        self.assertFalse(self.marker.exists())

    def test_post_migration_tenancy_failure_keeps_traffic_and_workers_off(self):
        self.activate()
        self.failure = "tenancy-verify.sh"
        with self.assertRaises(compose.DeploymentError):
            self.release()
        self.assertEqual(self.calls[-2:], ["--refresh", self.failure])
        self.assertFalse(any(c.startswith("up ") for c in self.calls))

    def test_activation_rejects_external_sessions_prepared_xacts_and_missing_sources(self):
        for change in (lambda s: s.update(clients=True), lambda s: s.update(prepared=True),
                       lambda s: s.update(tracking=False), lambda s: s["writes"].pop("learning"),
                       lambda s: s["writes"].pop(DB)):
            self.snapshots.clear()
            self.calls.clear()
            self.freeze_changes = {1: change}
            with self.assertRaises(compose.DeploymentError):
                self.release(activate=True)
            self.assertEqual(self.calls, ["--check-existing"])
            self.assertFalse(self.marker.exists())

    def test_activation_detects_brief_changes_during_data_checks(self):
        for name in ("identity", DB):
            self.snapshots.clear()
            self.calls.clear()
            self.freeze_changes = {2: lambda status: status["writes"][name].__setitem__(1, 9)}
            with self.assertRaisesRegex(compose.DeploymentError, "статистика"):
                self.release(activate=True)
            self.assertFalse(any(c.startswith("up ") for c in self.calls))
            self.assertFalse(self.marker.exists())

    def test_external_writer_returning_during_dependencies_blocks_first_api_start(self):
        self.freeze_changes = {3: lambda status: status.update(clients=True)}
        with self.assertRaises(compose.DeploymentError):
            self.release(activate=True)
        self.assertTrue(any("prometheus" in c for c in self.calls))
        self.assertFalse(any(c.endswith(" api") or c.endswith(" traefik") for c in self.calls))

    def test_legacy_write_after_first_api_start_stops_workers_without_opening_traffic(self):
        self.freeze_changes = {4: lambda status: status["writes"]["social"].__setitem__(3, 10)}
        with self.assertRaises(compose.DeploymentError):
            self.release(activate=True)
        self.assertIn("probe 127.0.0.1/readyz", self.calls)
        self.assertEqual(self.calls[-1], "stop --timeout 120 api")
        self.assertFalse(any(c.endswith(" traefik") for c in self.calls))
        self.assertFalse(self.marker.exists())

    def test_changed_cluster_or_recreated_database_prevents_build(self):
        self.activate()
        self.identity = "123456789|96666"
        with self.assertRaises(compose.DeploymentError):
            self.release()
        self.assertFalse(self.calls)

    def test_environment_changes_after_check_block_migrations(self):
        stack = compose.Stack()
        (compose.ROOT / ".env").write_text("COMPOSE_PROJECT_NAME=changed\n")
        with self.assertRaises(compose.DeploymentError):
            stack.migrate()
        self.assertFalse(self.calls)

    def test_marker_from_other_project_is_not_accepted(self):
        self.activate()
        self.config["name"] = "different"
        with self.assertRaises(compose.DeploymentError):
            self.release()
        self.assertFalse(self.calls)

    def test_database_changes_do_not_reuse_prior_activation(self):
        self.activate()
        services = self.config["services"]
        services["postgres"]["environment"]["POSTGRES_DB"] = "sellevate_monolith_other"
        services["migrate"]["environment"]["ConnectionStrings__Postgres"] = (
            "Host=postgres;Port=5432;Database=sellevate_monolith_other;Username=st")
        with self.assertRaises(compose.DeploymentError):
            self.release()
        self.assertFalse(self.calls)

    def test_old_profile_or_wrong_migration_target_never_starts_or_stops_any_service(self):
        self.config["services"]["migrate"]["environment"]["ConnectionStrings__Postgres"] = (
            "Host=postgres;Port=5432;Database=identity;Username=st")
        with self.assertRaises(compose.DeploymentError):
            self.release(activate=True)
        self.config = configuration()
        self.config["services"]["api"]["environment"]["Database__RequireRestrictedRole"] = "false"
        with self.assertRaises(compose.DeploymentError):
            self.release(activate=True)
        self.assertFalse(self.calls)

    def test_closed_local_readiness_keeps_the_proxy_stopped(self):
        self.failure = "probe 127.0.0.1/readyz"
        with self.assertRaises(compose.DeploymentError):
            self.release(activate=True)
        self.assertFalse(any(c.endswith(" traefik") for c in self.calls))
        self.assertEqual(self.calls[-1], "stop --timeout 120 api")
        self.assertFalse(self.marker.exists())

    def test_changed_mount_cannot_switch_to_another_volume(self):
        self.config["volumes"]["mongo"]["name"] = "elsewhere"
        with self.assertRaises(compose.DeploymentError):
            self.release(activate=True)
        self.assertFalse(self.calls)

    def test_orphaned_legacy_processes_block_activation(self):
        for state in ("restarting", "running", "paused"):
            self.services = f"identity {state}"
            with self.assertRaises(compose.DeploymentError):
                self.release(activate=True)
            self.assertFalse(self.calls)

    def test_stale_image_cannot_activate(self):
        self.revision = "b" * 40
        with self.assertRaises(compose.DeploymentError):
            self.release(activate=True)
        self.assertFalse(self.marker.exists())
        self.assertFalse(any(c.startswith("up ") for c in self.calls))

    def test_access_denied_blocks_shutdown_and_does_not_log_credentials(self):
        self.activate()
        self.failure = "--check-existing"
        with self.assertRaises(compose.DeploymentError) as caught:
            self.release()
        self.assertNotIn(PASSWORD, str(caught.exception))
        self.assertEqual(self.calls, ["--check-existing"])

    def test_grant_failure_after_migration_never_opens_traffic(self):
        self.activate()
        self.failure = "--refresh"
        with self.assertRaises(compose.DeploymentError):
            self.release()
        self.assertIn("stop traefik", self.calls)
        self.assertFalse(any(c.startswith("up ") for c in self.calls))

    def test_unknown_clients_block_ddl(self):
        self.activate()
        self.clients_gone = "f"
        with self.assertRaises(compose.DeploymentError):
            self.release()
        self.assertFalse(any(c.startswith("run ") for c in self.calls))

    def test_failed_public_probe_closes_ingress_and_leaves_no_activation(self):
        self.failure = "probe api.example.test/readyz"
        with self.assertRaises(compose.DeploymentError):
            self.release(activate=True)
        self.assertEqual(self.calls[-2:], ["stop traefik", "stop --timeout 120 api"])
        self.assertFalse(self.marker.exists())

    def test_only_build_missing_local_minio_image(self):
        with patch.object(compose.subprocess, "run") as run:
            compose.prepare_local_minio("sellevate-live/minio:2025-09-07")
            run.assert_not_called()
            run.return_value.returncode = 0
            compose.prepare_local_minio(compose.LOCAL_MINIO)
            self.assertEqual(run.call_count, 1)
            self.assertEqual(run.call_args.args[0][1:3], ["image", "inspect"])
            run.return_value.returncode = 1
            compose.prepare_local_minio(compose.LOCAL_MINIO)
            self.assertEqual(run.call_count, 3)
            self.assertEqual(run.call_args.args[0], ["docker", "build", "--file", "infra/site/minio.Dockerfile",
                                                     "--tag", compose.LOCAL_MINIO, "infra/site"])

    def test_local_application_and_migration_have_separate_settings(self):
        stack = compose.Stack(local=True)
        _, _, env = local.host_command(stack, "api")
        self.assertIn("Database=" + DB, env["ConnectionStrings__Postgres"])
        self.assertNotIn(PASSWORD, env["ConnectionStrings__Postgres"])
        self.assertEqual(env["ConnectionStrings__PostgresPassword"], PASSWORD)
        self.assertNotEqual(env["ConnectionStrings__AnalyticsRedis"], env["ConnectionStrings__Redis"])
        self.assertEqual(env["Database__Initialize"], "false")
        _, command, env = local.host_command(stack, "migrate", initialize=True)
        self.assertEqual(command[-2:], ["--", "--migrate-only"])
        self.assertEqual(env["Database__Seed"], "true")

    def test_host_metrics_use_loopback_unless_explicitly_configured(self):
        stack = compose.Stack(local=True)
        with patch.dict(os.environ, {"LOCAL_METRICS_HOSTNAME": ""}):
            self.assertEqual(local.host_command(stack, "api")[2]["Metrics__Hostname"], "localhost")
        with patch.dict(os.environ, {"LOCAL_METRICS_HOSTNAME": "+"}):
            self.assertEqual(local.host_command(stack, "api")[2]["Metrics__Hostname"], "+")

    def test_local_docker_bootstrap_is_opt_in(self):
        for initialize in (False, True):
            self.calls.clear()
            local.docker_up(compose.Stack(local=True), initialize)
            migration = next(c for c in self.calls if c.startswith("run "))
            self.assertEqual("Database__AllowCreate=true" in migration, initialize)
            self.assertEqual("Database__Seed=true" in migration, initialize)
            self.assertLess(self.calls.index(migration), self.calls.index("probe 127.0.0.1/healthz"))
            self.assertNotIn("build codex", self.calls)

    def test_local_profile_refuses_production_even_if_proxy_was_stopped(self):
        self.services = "traefik exited"
        with self.assertRaises(compose.DeploymentError):
            compose.Stack(local=True)

    def test_demo_seed_only_runs_on_initialized_installations(self):
        stack = Mock()
        stack.running_container.return_value = "postgres"
        stack.docker.return_value = "imported"
        with self.assertRaises(seed.SeedError):
            seed.LocalDatabase(stack)

    def test_demo_sql_uses_one_transaction_and_tenant_schema_allowlist(self):
        database = Mock()
        seed.run_postgres_script(database, [("identity", ["a"]), ("learning", ["b"])])
        database.sql.assert_called_once()
        statement, option = database.sql.call_args.args
        self.assertEqual(option, "--single-transaction")
        self.assertIn('SET LOCAL search_path TO "identity";\na\nSET LOCAL search_path TO "learning";\nb', statement)
        with self.assertRaises(seed.SeedError):
            seed.select_schema("public")

    def test_demo_never_deletes_an_inbox(self):
        people = seed.build_demo_people(str(uuid.uuid4()), "Владелец", "test@example.test")
        commands = seed.build_redis_commands(
            people, str(uuid.uuid4()), [], [], seed.random.Random(1), datetime.now(timezone.utc))
        self.assertEqual(len(commands), len(people))
        for command in commands:
            self.assertEqual(command[0], "EVAL")
            self.assertNotIn("DEL", command[1])
            self.assertLess(command[1].index("EXISTS"), command[1].index("RPUSH"))
