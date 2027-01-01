"""Run one release build against a temporary copy of the real Compose storage profile."""
from contextlib import contextmanager
import json
import os
from pathlib import Path
import re
import secrets
import shutil
import subprocess
import tempfile
import time

from scripts.monolith_deployment.compose import prepare_local_minio

ROOT = Path(__file__).resolve().parents[3]
HOST = ROOT / "backend/host/Sellevate.Api/bin/Release/net9.0"
DLL = HOST / "Sellevate.Api.dll"
STORES = {
    "postgres": (5432, "/var/lib/postgresql/data"),
    "mongo": (27017, "/data/db"),
    "redis": (6379, "/data"),
    "analytics-redis": (6379, "/data"),
    "minio": (9000, "/data"),
}


def environment(*keys):
    return {key: os.environ[key] for key in ("HOME", "PATH", "TMPDIR", *keys) if key in os.environ}


class Stand:
    def __init__(self, path):
        if not DLL.is_file():
            raise RuntimeError("Build backend/Sellevate.sln in Release before running this test.")
        self.path = path
        shutil.copyfile(ROOT / "compose.yaml", path / "compose.yaml")
        (path / "frontend").mkdir()
        (path / "frontend/.env.production").touch()
        override = "services:\n" + "".join(f"""
  {name}:
    ports: !override ["127.0.0.1::{port}"]
    volumes: !reset []
    tmpfs: ["{mount}:size=512m{',uid=1000,gid=1000,mode=0700' if name == 'minio' else ''}"]
""" for name, (port, mount) in STORES.items())
        (path / "test.yml").write_text(override)
        self.env = environment("DOCKER_CONFIG", "DOCKER_CONTEXT", "XDG_RUNTIME_DIR")
        self.env.update(
            COMPOSE_FILE="compose.yaml:test.yml", COMPOSE_PROJECT_NAME="sv_system_" + secrets.token_hex(8),
            POSTGRES_USER="fixture", POSTGRES_PASSWORD=secrets.token_hex(24),
            MONOLITH_APP_PASSWORD=secrets.token_hex(24), MONOLITH_SYSTEM_PASSWORD=secrets.token_hex(24),
            MINIO_ROOT_USER="testminio", MINIO_ROOT_PASSWORD=secrets.token_hex(24),
            JWT_KEY=secrets.token_hex(32), SUPERADMIN_EMAIL="owner@example.test",
            SUPERADMIN_PASSWORD=secrets.token_hex(20), SUPERADMIN_DISPLAY_NAME="Администратор",
            GRAFANA_ADMIN_USER="unused", GRAFANA_ADMIN_PASSWORD=secrets.token_hex(20),
            OPENAI_PROVIDER="OpenAi", OPENAI_BASE_URL="http://127.0.0.1:1", CODEX_REPLICAS="0",
        )

    def compose(self, *args):
        return subprocess.check_output(["docker", "compose", *args], cwd=self.path, env=self.env,
                                       timeout=180, text=True).strip()

    def sql(self, statement):
        return self.compose("exec", "-T", "postgres", "psql", "-XAtq", "-v", "ON_ERROR_STOP=1",
                            "-U", "fixture", "-d", "sellevate_monolith", "-c", statement)

    def start(self):
        config = json.loads(self.compose("--profile", "tools", "config", "--format", "json"))
        if config["name"] != self.env["COMPOSE_PROJECT_NAME"]:
            raise RuntimeError("Unexpected test project")
        for name in STORES:
            service = config["services"][name]
            if service.get("volumes") or not service["tmpfs"] or service["ports"][0]["host_ip"] != "127.0.0.1":
                raise RuntimeError(f"Expected temporary storage and loopback port for {name}")
        prepare_local_minio(config["services"]["minio"]["image"], env=self.env)
        self.compose("up", "--no-deps", "-d", "--wait", *STORES)
        self.addresses = {}
        for name, (port, _) in STORES.items():
            address = self.compose("port", name, str(port))
            if not re.fullmatch(r"127\.0\.0\.1:\d+", address):
                raise RuntimeError(f"Unexpected address for {name}")
            self.addresses[name] = address
        self.api = self.host_environment(config["services"]["api"]["environment"])
        migration = self.host_environment(config["services"]["migrate"]["environment"])
        migration.update(Database__AllowCreate="true", Database__Seed="true")
        for attempt in range(2):
            if attempt:
                migration.update(SuperAdmin__Email="other@example.test", SuperAdmin__Password="INJECTED_FROM_ENV")
            result = subprocess.run(["dotnet", DLL, "--migrate-only"], cwd=HOST, env=migration,
                                    text=True, capture_output=True, timeout=180)
            if result.returncode:
                raise RuntimeError("Migration failed. " + self.redact(result.stdout + result.stderr))
        if self.sql('SELECT count(*) FROM identity."Users"') != "1":
            raise RuntimeError("Expected exactly one administrator after repeating initial setup")
        for tool, *args in (("prepare-monolith-access.sh", "--apply", "--fresh"),
                            ("tenancy-verify.sh", "--check-data")):
            subprocess.run([ROOT / "scripts" / tool, "--project-dir", self.path, *args],
                           env=self.env, cwd=ROOT, timeout=180, check=True)

    def host_environment(self, profile):
        env = environment("DOTNET_ROOT", "DOTNET_CLI_HOME")
        env.update(profile)
        port = self.addresses["postgres"].split(":")[1]
        for key in ("ConnectionStrings__Postgres", "ConnectionStrings__PostgresSystem"):
            if key in env:
                prefix = "Host=postgres;Port=5432;Database=sellevate_monolith;"
                if not env[key].startswith(prefix):
                    raise RuntimeError("Unexpected test database")
                env[key] = env[key].replace(prefix, f"Host=127.0.0.1;Port={port};Database=sellevate_monolith;")
        env.update(
            DOTNET_PROCESSOR_COUNT="2", ASPNETCORE_URLS="http://127.0.0.1:0",
            ConnectionStrings__Mongo="mongodb://" + self.addresses["mongo"],
            ConnectionStrings__Redis=self.addresses["redis"],
            ConnectionStrings__AnalyticsRedis=self.addresses["analytics-redis"],
            Storage__Avatars__Endpoint="http://" + self.addresses["minio"],
            Storage__Social__Endpoint="http://" + self.addresses["minio"],
            Logging__Loki__Url="", Metrics__Port="0", MailerSend__BaseUrl="http://127.0.0.1:1",
            UpstreamWarmup__Enabled="false", BackgroundJobs__Enabled="false",
        )
        env["Serilog__MinimumLevel__Override__Microsoft.Hosting.Lifetime"] = "Information"
        return env

    def redact(self, text):
        for key, value in self.env.items():
            if key.endswith(("PASSWORD", "KEY")):
                text = text.replace(value, "***")
        return text[-1800:]

    @contextmanager
    def server(self, workers=False):
        # A nested Identity lookup must reuse a caller's transaction even when the pool is full.
        env = dict(self.api, BackgroundJobs__Enabled=str(workers).lower(), Database__ApplicationPoolSize="1")
        env["ConnectionStrings__Postgres"] += ";Timeout=5"
        with tempfile.TemporaryFile(mode="w+b") as output:
            process = subprocess.Popen(["dotnet", DLL], cwd=HOST, env=env, stdout=output, stderr=subprocess.STDOUT)
            try:
                deadline = time.monotonic() + 90
                while True:
                    logs = os.pread(output.fileno(), 1024 * 1024, 0).decode(errors="replace")
                    match = re.search(r"Now listening on: http://127\.0\.0\.1:(\d+)", logs)
                    if match:
                        yield int(match[1])
                        break
                    if process.poll() is not None or time.monotonic() >= deadline:
                        raise RuntimeError("API did not start. " + self.redact(logs))
                    time.sleep(0.2)
            finally:
                process.terminate()
                try:
                    process.wait(timeout=30)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait()
                    raise
