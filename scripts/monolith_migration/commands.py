"""Команды на прежней установке. Секреты и содержимое строк не выводим в журнал."""
from pathlib import Path
import subprocess


ROOT = Path(__file__).resolve().parents[2]
WRITERS = {
    "api", "gateway", "identity", "organization", "learning", "company", "ai",
    "social", "gamification", "notification", "analytics",
}


class MigrationError(Exception):
    """Проверка не пройдена. Текущий запуск нельзя использовать для переключения."""


def execute(args, description, *, cwd=ROOT, sql=None, source=None, output=None, timeout=None):
    try:
        result = subprocess.run(
            args, cwd=cwd, input=sql.encode() if sql is not None else None,
            stdin=source, stdout=output or subprocess.PIPE, stderr=subprocess.PIPE,
            timeout=timeout, check=False,
        )
    except (OSError, subprocess.TimeoutExpired) as exc:
        raise MigrationError(f"{description} — {type(exc).__name__}") from exc
    if result.returncode:
        # stderr pg_restore может содержать целую строку COPY, в том числе данные клиента.
        raise MigrationError(f"{description} — код {result.returncode}. Проверьте журналы контейнера.")
    return result.stdout.decode() if result.stdout is not None else ""


class Compose:
    project_dir = ROOT

    def __init__(self, project_dir=ROOT):
        self.project_dir = project_dir
        self.postgres = self.container("postgres")

    def container(self, service):
        ids = execute(
            ["docker", "compose", "ps", "-q", "--status", "running", service],
            f"Поиск контейнера {service}", cwd=self.project_dir, timeout=30,
        ).split()
        if len(ids) != 1:
            raise MigrationError(f"Требуется один запущенный контейнер {service} в исходном проекте Compose.")
        return ids[0]

    def running_writers(self):
        if self.postgres != self.container("postgres"):
            raise MigrationError("Контейнер PostgreSQL сменился во время проверки.")
        services = execute(
            ["docker", "compose", "ps", "--services", "--status", "running",
             "--status", "restarting", "--status", "paused"],
            "Проверка работающих сервисов", cwd=self.project_dir, timeout=30,
        )
        return sorted(WRITERS.intersection(services.split()))

    def postgres_command(self, tool, args, *, writable=False, **kwargs):
        options = "-c lock_timeout=15000 -c timezone=UTC -c row_security=off"
        if not writable:
            options += " -c default_transaction_read_only=on"
        return execute([
            "docker", "exec", "-i", "-e", f"PGOPTIONS={options}", self.postgres,
            "sh", "-ec",
            'export PGUSER="$POSTGRES_USER" PGPASSWORD="$POSTGRES_PASSWORD" '
            'PGHOST=/var/run/postgresql PGPORT=5432 PGCONNECT_TIMEOUT=10; exec "$@"',
            "sh", tool, *args,
        ], **kwargs)

    def data_space(self):
        result = execute([
            "docker", "exec", self.postgres, "sh", "-ec", 'df -Pk "$PGDATA"',
        ], "Проверка свободного места для PostgreSQL", timeout=30)
        return int(result.strip().splitlines()[-1].split()[3]) * 1024

    @staticmethod
    def kafka_command(container, tool, *args):
        return execute([
            "docker", "exec", container, f"/opt/kafka/bin/{tool}.sh",
            "--bootstrap-server", "localhost:9092", *args,
        ], f"Чтение Kafka через {tool}", timeout=120)
