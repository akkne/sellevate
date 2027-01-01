"""Проверки реальной конфигурации Compose без запуска любых контейнеров."""
import json
import os
from pathlib import Path
import subprocess
import unittest

ROOT = Path(__file__).resolve().parents[3]
PROJECT = "sellevatecheck"
STORES = {"postgres", "mongo", "redis", "analytics-redis", "minio"}
INFRA = STORES | {"loki", "prometheus", "grafana"}
ROLES = {"MONOLITH_APP_USER": "client", "MONOLITH_SYSTEM_USER": "jobs",
         "MONOLITH_APP_PASSWORD": "fake;app'password", "MONOLITH_SYSTEM_PASSWORD": 'fake;job"password',
         "POSTGRES_USER": "owner", "POSTGRES_PASSWORD": "fake;owner password",
         "SUPERADMIN_PASSWORD": "fake-bootstrap", "SELLEVATE_MONOLITH_DB": "sellevate_monolith_trial"}


def compose(*files, tools=False, **variables):
    # Не подключать .env рабочей копии и не выводить секреты из окружения в ошибки теста.
    env = {key: os.environ[key] for key in ("HOME", "PATH", "DOCKER_CONFIG") if key in os.environ}
    args = ["docker", "compose", "--env-file", ".env.example", "-p", PROJECT]
    for name in files:
        args.extend(["-f", name])
    if tools:
        args.extend(["--profile", "tools"])
    return subprocess.run([*args, "config", "--format", "json"], cwd=ROOT, env={**env, **ROLES, **variables},
                          capture_output=True, text=True, timeout=30)


class ComposeTests(unittest.TestCase):
    def config(self, *files, **variables):
        result = compose(*files, **variables)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertNotIn("kafka", result.stdout.lower())
        return json.loads(result.stdout)

    def test_api_and_explicit_migration_use_one_image_but_different_roles(self):
        stack = self.config("compose.yaml", "docker-compose.prod.yml", tools=True, SELLEVATE_REVISION="tested")
        services = stack["services"]
        self.assertEqual(set(services), INFRA | {"traefik", "api", "migrate", "frontend", "codex"})
        api, migrate = services["api"], services["migrate"]
        self.assertEqual(api["image"], PROJECT + "-api:tested")
        self.assertEqual(migrate["image"], api["image"])
        self.assertEqual(migrate["command"], ["--migrate-only"])
        self.assertEqual(migrate["profiles"], ["tools"])
        self.assertNotIn("ports", migrate)
        self.assertNotIn("migrate", api["depends_on"])
        self.assertIn("/readyz", " ".join(api["healthcheck"]["test"]))
        self.assertEqual(api["labels"]["traefik.docker.network"], PROJECT + "_default")
        self.assertEqual(api["labels"]["traefik.http.services.backend.loadbalancer.server.port"], "8080")
        self.assertEqual(set(services["codex"]["networks"]), {"codex_worker"})
        self.assertNotIn("ports", services["codex"])
        self.assertNotIn("traefik.enable", services["codex"].get("labels", {}))

        runtime, ddl = api["environment"], migrate["environment"]
        self.assertEqual(runtime["Database__RequireRestrictedRole"], "true")
        self.assertEqual(runtime["Database__Initialize"], "false")
        self.assertEqual(ddl["BackgroundJobs__Enabled"], "false")
        self.assertNotIn("SuperAdmin__Password", runtime)
        self.assertNotIn(ROLES["POSTGRES_PASSWORD"], runtime.values())
        self.assertNotIn("ConnectionStrings__PostgresMigrations", runtime)
        for obj in (runtime, ddl):
            self.assertEqual(obj["Database__AllowCreate"], "false")
            self.assertEqual(obj["Database__Seed"], "false")
        for obj, key, role in [(runtime, "Postgres", "MONOLITH_APP"),
                               (runtime, "PostgresSystem", "MONOLITH_SYSTEM"), (ddl, "Postgres", "POSTGRES")]:
            connection = "ConnectionStrings__" + key
            self.assertEqual(obj[connection], "Host=postgres;Port=5432;Database=" + ROLES["SELLEVATE_MONOLITH_DB"]
                             + ";Username=" + ROLES[role + "_USER"])
            self.assertEqual(obj[connection + "Password"], ROLES[role + "_PASSWORD"])

    def test_production_requires_both_passwords(self):
        for key in ("MONOLITH_APP_PASSWORD", "MONOLITH_SYSTEM_PASSWORD"):
            result = compose("compose.yaml", "docker-compose.prod.yml", **{key: ""})
            self.assertNotEqual(result.returncode, 0, key)
            self.assertIn(key, result.stderr)

    def test_site_preserves_five_existing_volumes_and_private_infrastructure(self):
        stack = self.config("compose.yaml", "docker-compose.prod.yml", "docker-compose.site.yml",
                            MONOLITH_POSTGRES_VOLUME="previous_data")
        services = stack["services"]
        self.assertEqual(set(services), INFRA | {"traefik", "api", "frontend", "codex", "whisper"})
        self.assertIn("PG_VERSION", " ".join(services["postgres"]["entrypoint"]))
        for store in STORES:
            key = store.replace("-", "_") + "_data"
            self.assertEqual(services[store]["volumes"][0]["source"], key)
            self.assertTrue(stack["volumes"][key]["external"])
            self.assertEqual(stack["volumes"][key]["name"], "previous_data" if store == "postgres"
                             else PROJECT + "_" + key)
        for name, service in services.items():
            if name != "traefik":
                for port in service.get("ports", []):
                    self.assertEqual(port["host_ip"], "127.0.0.1", name)
        env = services["api"]["environment"]
        self.assertEqual(env["Mongo__DatabaseName"], "sallevate")
        self.assertEqual(env["ConnectionStrings__Redis"], "redis:6379")
        self.assertEqual(env["ConnectionStrings__AnalyticsRedis"], "analytics-redis:6379")
        self.assertEqual(env["Storage__Avatars__Bucket"], "salestrainer-avatars")
        self.assertEqual(env["Storage__Social__Bucket"], "sellevate-social")
        self.assertEqual(env["NotificationStorage__ChatInboxEnabled"], "false")
        self.assertEqual(services["codex"]["environment"]["Codex__Executable"], "/opt/sellevate-codex/bin/codex")

    def test_local_profiles_share_store_names_and_leave_schema_changes_explicit(self):
        local = self.config("compose.yaml", "docker-compose.local.yml", POSTGRES_DB="identity")
        infra = self.config("docker-compose.infra.yml")
        self.assertEqual(set(infra["services"]), INFRA)
        self.assertEqual(set(local["services"]), INFRA | {"api", "codex", "frontend"})
        for key, volume in infra["volumes"].items():
            self.assertEqual(volume["name"], local["volumes"][key]["name"])
        api = local["services"]["api"]
        self.assertEqual([str(p["published"]) for p in api["ports"]], ["5001"])
        self.assertEqual(local["services"]["frontend"]["build"]["args"]["NEXT_PUBLIC_API_URL"],
                         "http://localhost:5001")
        self.assertEqual(api["environment"]["Database__Initialize"], "false")
        self.assertIn("Database=" + ROLES["SELLEVATE_MONOLITH_DB"], api["environment"]["ConnectionStrings__Postgres"])
