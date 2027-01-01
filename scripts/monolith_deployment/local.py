"""Local host and full Docker profiles share one Compose configuration."""
from __future__ import annotations

import argparse
import json
import os
import shutil
import signal
import socket
import subprocess
import sys
import time

from .compose import INFRA, ROOT, STORES, DeploymentError, Stack, exclusive_run, prepare_local_minio, probe

RUNTIME = ROOT / ".local-run" / "monolith-dev"
HOSTS = {"api": "host/Sellevate.Api", "codex": "adapters/Codex"}
MONITORING = ("loki", "prometheus", "grafana")


def port(key, fallback):
    number = int(os.environ.get(f"LOCAL_{key}_PORT", fallback))
    if not 1 <= number <= 65535:
        raise DeploymentError(f"Проверьте LOCAL_{key}_PORT.")
    return number


def require_available(number):
    with socket.socket() as listener:
        listener.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        try:
            listener.bind(("127.0.0.1", number))
        except OSError:
            raise DeploymentError(f"Порт {number} занят. Проверьте уже запущенные приложения.") from None


def host_command(stack, service, *, initialize=False):
    """Reuse the actual service's environment, replacing only Docker's private addresses."""
    backend = port("BACKEND", stack.port("api", 8080))
    frontend = port("FRONTEND", 3000)
    codex = port("CODEX", 5010)
    loki = f"http://127.0.0.1:{port('LOKI', 3100)}"
    source = stack.services[service]
    if service == "frontend":
        env = {**os.environ, "NEXT_PUBLIC_API_URL": f"http://localhost:{backend}", "LOKI_URL": loki,
               "NEXT_PUBLIC_GOOGLE_CLIENT_ID": source["build"]["args"]["NEXT_PUBLIC_GOOGLE_CLIENT_ID"]}
        return ROOT / "frontend", ["npm", "run", "dev", "--", "--hostname", "127.0.0.1", "--port", str(frontend)], env

    env = {**os.environ, **source["environment"], "ASPNETCORE_ENVIRONMENT": "Development",
           "DOTNET_ENVIRONMENT": "Development",
           "ASPNETCORE_URLS": f"http://127.0.0.1:{codex if service == 'codex' else backend}"}
    dotnet = os.environ.get("DOTNET_BIN") or shutil.which("dotnet") or "/usr/local/share/dotnet/dotnet"
    command = [dotnet, "run", "--no-launch-profile"]
    if service == "codex":
        return ROOT / "backend" / HOSTS["codex"], command, env

    minio = f"http://127.0.0.1:{port('MINIO', 9000)}"
    connection = (f"Host=127.0.0.1;Port={port('POSTGRES', 5433)};"
                  f"Database={stack.database};Username={stack.owner}")
    env.update({
        "ConnectionStrings__Postgres": connection, "ConnectionStrings__PostgresSystem": "",
        "ConnectionStrings__PostgresMigrations": "",
        "ConnectionStrings__Mongo": f"mongodb://127.0.0.1:{port('MONGO', 27017)}",
        "ConnectionStrings__Redis": f"127.0.0.1:{port('REDIS', 6379)}",
        "ConnectionStrings__AnalyticsRedis": f"127.0.0.1:{port('ANALYTICS_REDIS', 6380)}",
        "Storage__Avatars__Endpoint": minio, "Storage__Social__Endpoint": minio,
        "Logging__Loki__Url": loki if service == "api" else "",
        "Metrics__Hostname": os.environ.get("LOCAL_METRICS_HOSTNAME") or "localhost",
        "CodexService__BaseUrl": f"http://127.0.0.1:{codex}/",
        "Frontend__Url": f"http://localhost:{frontend},http://127.0.0.1:{frontend}",
        "Database__Initialize": "false", "Database__RequireRestrictedRole": "false",
        "Database__AllowCreate": str(initialize).lower(), "Database__Seed": str(initialize).lower(),
    })
    if service == "migrate":
        command.extend(("--", "--migrate-only"))
    return ROOT / "backend" / HOSTS["api"], command, env


def run_migration(stack, initialize):
    require_available(port("BACKEND", stack.port("api", 8080)))
    directory, command, env = host_command(stack, "migrate", initialize=initialize)
    if subprocess.run(command, cwd=directory, env=env).returncode:
        raise DeploymentError("API не запущен. Проверьте миграции и параметры базы.")


def process_started(pid):
    result = subprocess.run(["ps", "-p", str(pid), "-o", "lstart="], text=True, capture_output=True)
    return result.stdout.strip()


def managed_process(service):
    marker = RUNTIME / f"{service}.json"
    if not marker.exists():
        return None
    data = json.loads(marker.read_text())
    pid = int(data["pid"])
    if pid > 1 and data["started"] and process_started(pid) == data["started"]:
        if os.getpgid(pid) != pid:
            raise DeploymentError(f"Изменилась группа процессов {service}. Проверьте {marker}.")
        return pid
    return None


def start_background(stack, service):
    directory, command, env = host_command(stack, service)
    path = ROOT / "logs" / f"{service}.log"
    path.parent.mkdir(exist_ok=True)
    RUNTIME.mkdir(parents=True, mode=0o700, exist_ok=True)
    with path.open("ab") as log:
        process = subprocess.Popen(command, cwd=directory, env=env, stdin=subprocess.DEVNULL,
                                   stdout=log, stderr=subprocess.STDOUT, start_new_session=True)
    try:
        started = process_started(process.pid)
        if not started or process.poll() is not None:
            raise DeploymentError(f"Не удалось запустить {service}. Проверьте {path}.")
        (RUNTIME / f"{service}.json").write_text(json.dumps({"pid": process.pid, "started": started}))
    except BaseException:
        process.terminate()
        raise
    print(f"{service} — {path}", flush=True)


def stop_background(service):
    pid = managed_process(service)
    if pid:
        try:
            os.killpg(pid, signal.SIGTERM)
        except ProcessLookupError:
            pass
        for _ in range(60):
            if not managed_process(service):
                break
            time.sleep(0.5)
        else:
            raise DeploymentError(f"Процесс {service} ещё работает. Хранилища оставлены запущенными.")
    (RUNTIME / f"{service}.json").unlink(missing_ok=True)


def host_up(stack, initialize):
    stack.check_application()
    stack.ensure_stopped(("api", "frontend", "codex"))
    require_available(port("FRONTEND", 3000))
    if stack.codex:
        require_available(port("CODEX", 5010))
    stack.files = INFRA
    stack.up(*STORES, *MONITORING)
    run_migration(stack, initialize)
    started = []
    try:
        for service in (["codex"] if stack.codex else []) + ["api", "frontend"]:
            start_background(stack, service)
            started.append(service)
            if service == "codex":
                probe("127.0.0.1", port("CODEX", 5010), "/readyz", attempts=60)
            if service == "api":
                for path in ("/healthz", "/readyz"):
                    probe("127.0.0.1", port("BACKEND", stack.port("api", 8080)), path, attempts=60)
        probe("127.0.0.1", port("FRONTEND", 3000), "/", attempts=60)
        if not all(managed_process(name) for name in started):
            raise DeploymentError("Приложение завершилось при запуске. Проверьте logs/.")
    except BaseException:
        for service in reversed(started):
            stop_background(service)
        raise
    print(f"Клиент http://localhost:{port('FRONTEND', 3000)}")


def docker_up(stack, initialize):
    stack.check_application()
    stack.ensure_stopped()
    attempts = int(os.environ.get("BUILD_ATTEMPTS", "3"))
    if not 1 <= attempts <= 10:
        raise DeploymentError("Допустимо от 1 до 10 попыток сборки.")
    applications = ["api", "frontend"] + (["codex"] if stack.codex else [])
    for service in applications:
        for attempt in range(1, attempts + 1):
            try:
                stack.compose("build", service)
                break
            except DeploymentError:
                if attempt == attempts:
                    raise
    stack.ensure_stopped()
    stack.compose("stop", "--timeout", "120", "api")
    stack.up(*STORES, *MONITORING)
    stack.migrate(initialize=initialize)
    if stack.codex:
        stack.up("codex")
    stack.up("api")
    stack.check_api()
    stack.up("frontend")
    probe("127.0.0.1", stack.port("frontend", 3000), "/")
    print(f"Клиент http://localhost:3000, API http://localhost:{stack.port('api', 8080)}")


def main():
    parser = argparse.ArgumentParser(description="Локальный запуск Sellevate", allow_abbrev=False)
    parser.add_argument("action", choices=("api", "codex", "frontend", "up", "down", "infra",
                                          "docker-up", "docker-down"))
    parser.add_argument("--migrate-only", action="store_true", help="применить изменения EF и завершиться")
    parser.add_argument("--initialize", action="store_true", help="явно разрешить создание и наполнение чистой базы")
    args = parser.parse_args()
    action = args.action
    if args.migrate_only and action != "api":
        parser.error("--migrate-only доступен в dev-api.sh")
    if args.initialize and action not in ("up", "docker-up") and not args.migrate_only:
        parser.error("--initialize требует dev-up.sh, docker-local-up.sh или dev-api.sh --migrate-only")

    try:
        with exclusive_run():
            stack = Stack(local=True)
            stack.ensure_stopped()
            if action in ("up", "docker-up", "docker-down") and any(
                    managed_process(name) for name in ("api", "frontend", "codex")):
                raise DeploymentError("Сначала выполните scripts/dev-down.sh.")
            if action in ("up", "docker-up", "infra"):
                prepare_local_minio(stack.services["minio"]["image"], binary=stack.binary, env=stack.env)
            if action == "up":
                host_up(stack, args.initialize)
            elif action == "docker-up":
                docker_up(stack, args.initialize)
            elif action == "docker-down":
                stack.compose("stop", "frontend", "api", "codex", *MONITORING, *STORES)
            elif action in ("infra", "down"):
                stack.ensure_stopped(("api", "frontend", "codex"))
                stack.files = INFRA
                if action == "infra":
                    stack.up(*STORES, *MONITORING)
                else:
                    for service in ("frontend", "api", "codex"):
                        stop_background(service)
                    stack.compose("stop", *MONITORING, *STORES)
            else:
                stack.ensure_stopped((action,))
                if managed_process(action):
                    raise DeploymentError(f"{action} уже запущен.")
                if args.migrate_only:
                    run_migration(stack, args.initialize)
                else:
                    if action == "api":
                        stack.check_application()
                    directory, command, env = host_command(stack, action)
                    os.chdir(directory)
                    os.execvpe(command[0], command, env)
    except (DeploymentError, OSError, KeyboardInterrupt) as error:
        print(f"Локальная команда прервана. {error}", file=sys.stderr)
        return 1
    except (KeyError, ValueError, TypeError):
        print("Проверьте конфигурацию Compose, порты и метки локальных процессов.", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
