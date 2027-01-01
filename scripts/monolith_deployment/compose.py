"""Compose resolves the installation's .env. Never execute it or print resolved configuration."""
from __future__ import annotations

import fcntl
import hashlib
import json
import os
import re
import subprocess
import time
from contextlib import contextmanager
from http.client import HTTPConnection, HTTPException, HTTPSConnection
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ACTIVE = ROOT / ".local-run" / "monolith-active.json"
STORES = {"postgres": "/var/lib/postgresql/data", "mongo": "/data/db", "redis": "/data",
          "analytics-redis": "/data", "minio": "/data"}
SOURCE_DATABASES = ("identity", "organization", "company", "social", "learning", "ai", "gamification")
OLD_WRITERS = {*SOURCE_DATABASES, "gateway", "notification", "analytics", "migrate"}
LOCAL = ("-f", "compose.yaml", "-f", "docker-compose.local.yml")
INFRA = ("-f", "docker-compose.infra.yml")


class DeploymentError(RuntimeError):
    pass


def missing_secret(value):
    normalized = (value or "").strip().upper()
    return not normalized or normalized.startswith(("CHANGE_ME", "REPLACE_WITH_", "INJECTED_FROM_ENV"))


@contextmanager
def exclusive_run():
    # The migration and grants tools lock the installation directory independently.
    descriptor = os.open(ROOT / "scripts", os.O_RDONLY | os.O_DIRECTORY)
    try:
        try:
            fcntl.flock(descriptor, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            raise DeploymentError("В этой рабочей копии уже выполняется запуск или обновление.") from None
        yield
    finally:
        os.close(descriptor)


def execute(*command: str, capture=False, input_text=None, env=None) -> str:
    result = subprocess.run(command, cwd=ROOT, env=env, input=input_text, text=True, capture_output=capture)
    if result.returncode:
        # Docker config output, including parser errors, can contain secrets.
        raise DeploymentError(f"Ошибка выполнения {Path(command[0]).name} (код {result.returncode}).")
    return result.stdout.rstrip("\r\n") if capture else ""


def probe(host: str, port: int, path: str, *, public=False, attempts=30):
    """Check a concrete listener. Don't follow redirects or use inherited proxy settings."""
    for attempt in range(attempts):
        connection = (HTTPSConnection if public else HTTPConnection)(host, port, timeout=4)
        try:
            connection.request("GET", path)
            status = connection.getresponse().status
            if status == 200 or (path == "/" and status in (301, 302, 307, 308)):
                return
        except (OSError, HTTPException):
            pass
        finally:
            connection.close()
        if attempt + 1 < attempts:
            time.sleep(2)
    raise DeploymentError(f"Нет успешного ответа от {host}:{port}{path}.")


LOCAL_MINIO = "sellevate-local/minio:2025-09-07"


def prepare_local_minio(image, *, binary="docker", env=None):
    """Build only our local default. Never retag an installation's image."""
    if image != LOCAL_MINIO:
        return
    found = subprocess.run([binary, "image", "inspect", image], env=env, cwd=ROOT, capture_output=True)
    if found.returncode == 0:
        return
    try:
        subprocess.run([binary, "build", "--file", "infra/site/minio.Dockerfile",
                        "--tag", image, "infra/site"], check=True, cwd=ROOT, env=env, timeout=1200)
    except (subprocess.CalledProcessError, subprocess.TimeoutExpired) as error:
        raise DeploymentError("Не удалось собрать локальный образ MinIO. Проверьте infra/site/minio.Dockerfile.") from error


class Stack:
    def __init__(self, *, local=False, revision=None):
        if not (ROOT / ".env").is_file():
            raise DeploymentError("Заполните .env по образцу .env.example.")
        self.environment_hash = hashlib.sha256((ROOT / ".env").read_bytes()).digest()
        # Production must use the same Docker CLI and context as prepare-monolith-access.sh.
        self.binary = (os.environ.get("DOCKER_BIN") or "docker") if local else "docker"
        self.env = {**os.environ, "COMPOSE_REMOVE_ORPHANS": "false", "COMPOSE_PROFILES": ""}
        if revision is not None:
            self.env["SELLEVATE_REVISION"] = revision

        if local:
            if ACTIVE.exists():
                raise DeploymentError("Локальная команда недоступна на активированной установке.")
            raw = self.docker("compose", "-f", "compose.yaml", "config", "--environment", capture=True)
            if any(line.startswith("COMPOSE_FILE=") and "prod" in line for line in raw.splitlines()):
                raise DeploymentError("Обнаружена рабочая конфигурация COMPOSE_FILE.")
        self.files = LOCAL if local else ()
        self.config = json.loads(self.compose("--profile", "tools", "config", "--format", "json", capture=True))
        self.project = self.config["name"]
        self.services = self.config["services"]
        self.api = self.services["api"]["environment"]
        self.database = self.services["postgres"]["environment"]["POSTGRES_DB"]
        self.owner = self.services["postgres"]["environment"]["POSTGRES_USER"]
        self.codex = self.services["codex"].get("deploy", {}).get("replicas", 1) != 0
        if not re.fullmatch(r"sellevate_monolith(?:_[a-z0-9_]{1,30})?", self.database or ""):
            raise DeploymentError("Ожидается отдельная база sellevate_monolith или sellevate_monolith_имя.")
        if not re.fullmatch(r"[a-zA-Z_][a-zA-Z0-9_]{0,62}", self.owner or ""):
            raise DeploymentError("Проверьте имя владельца PostgreSQL.")
        if local and "traefik" in self.service_states():
            raise DeploymentError("В проекте есть рабочий прокси. Создайте отдельный локальный проект.")

    def docker(self, *args, **kwargs):
        if hashlib.sha256((ROOT / ".env").read_bytes()).digest() != self.environment_hash:
            raise DeploymentError("Файл .env изменился во время операции. Перепроверьте установку.")
        return execute(self.binary, *args, env=self.env, **kwargs)

    def compose(self, *args, **kwargs):
        return self.docker("compose", *self.files, *args, **kwargs)

    def service_states(self) -> dict[str, set[str]]:
        # Include orphans of the previous release, even if they aren't in this Compose file.
        rows = self.docker("ps", "-a", "--filter", f"label=com.docker.compose.project={self.project}",
                           "--format", '{{.Label "com.docker.compose.service"}} {{.State}}', capture=True)
        states = {}
        for row in rows.splitlines():
            service, state = row.split()
            states.setdefault(service, set()).add(state)
        return states

    def ensure_stopped(self, extra=()):
        blocked = {name for name, states in self.service_states().items()
                   if name in OLD_WRITERS.union(extra) and states - {"exited", "dead", "created"}}
        if blocked:
            raise DeploymentError("Сначала остановите процессы прежней установки или мигратор — "
                                  + ", ".join(sorted(blocked)))

    def check_application(self):
        key = self.api.get("Jwt__Key")
        if missing_secret(key) or len(key.encode()) < 32:
            raise DeploymentError("Для JWT_KEY нужен собственный ключ от 32 байт. При переносе сохраните прежний ключ.")
        if (self.api.get("OpenAI__Provider") or "").strip().upper() == "OPENAI_CODEX":
            if not self.codex or missing_secret(self.api.get("InternalAuth__ServiceSecret")):
                raise DeploymentError("Для OPENAI_CODEX включите адаптер и задайте INTERNAL_SERVICE_SECRET.")

    def running_container(self, name):
        ids = self.compose("ps", "--status", "running", "-q", name, capture=True).splitlines()
        if len(ids) != 1 or not re.fullmatch("[0-9a-f]{12,64}", ids[0]):
            raise DeploymentError(f"Требуется единственный работающий контейнер {name} этого проекта.")
        return ids[0]

    def up(self, *services):
        self.compose("up", "--no-build", "--no-deps", "-d", "--wait", "--wait-timeout", "180", *services)

    def migrate(self, *, initialize=False):
        self.ensure_stopped(("api",))
        options = ("-e", "Database__AllowCreate=true", "-e", "Database__Seed=true") if initialize else ()
        self.compose("run", "--rm", "--no-deps", "-T", *options, "migrate")

    def check_api(self):
        port = self.port("api", 8080)
        for path in ("/healthz", "/readyz"):
            probe("127.0.0.1", port, path)

    def port(self, service: str, target: int) -> int:
        ports = [entry for entry in self.services[service]["ports"] if entry["target"] == target]
        if len(ports) != 1 or ports[0].get("host_ip") != "127.0.0.1":
            raise DeploymentError(f"Ожидается один локальный порт для {service}.")
        return int(ports[0]["published"])
