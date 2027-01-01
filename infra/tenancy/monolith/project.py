"""Запуск psql и мигратора для единственного уже работающего PostgreSQL текущего Compose."""
import json
import os
import re
import subprocess

from scripts.monolith_migration.commands import MigrationError, WRITERS, execute
from scripts.monolith_migration.postgres import TARGET


DSN = re.compile(r"Host=postgres;Port=5432;Database=([a-z0-9_]+);Username=([a-zA-Z_][a-zA-Z0-9_]{0,62})")
DATA = "/var/lib/postgresql/data"
REVISION = "org.opencontainers.image.revision"
IDENTIFIERS = {
    "SELLEVATE_MONOLITH_DB": TARGET,
    "POSTGRES_USER": re.compile(r"[A-Za-z_][A-Za-z0-9_]{0,62}"),
    "MONOLITH_APP_USER": re.compile(r"sellevate_api(?:_[a-z0-9_]+)?"),
    "MONOLITH_SYSTEM_USER": re.compile(r"sellevate_jobs(?:_[a-z0-9_]+)?"),
}


def configuration_key(key):
    # ASP.NET accepts prefixed host settings as well as case-insensitive ':' and '__' separators.
    return key.replace(":", "__").lower().removeprefix("aspnetcore_").removeprefix("dotnet_")


def interpolation_names(output):
    """Validate identifiers before trusting any DSN rendered with these substitutions."""
    identifiers = {}
    for line in output.splitlines():
        key, _, value = line.partition("=")
        if configuration_key(key) in {"database__transfersystemid", "database__transferdatabaseoid"}:
            raise MigrationError("Идентификаторы переноса берутся из квитанции. Уберите их из окружения Compose.")
        if key not in IDENTIFIERS or not value:
            continue
        if key in identifiers or len(value) > 63 or not IDENTIFIERS[key].fullmatch(value):
            raise MigrationError(f"Недопустимое или неоднозначное имя в {key}.")
        identifiers[key] = value
    return identifiers


def profile(services):
    api = services["api"]["environment"]
    ddl = services["migrate"]["environment"]
    pg = services["postgres"]["environment"]
    allowed = {"Database__" + name for name in ("RequireRestrictedRole", "Initialize", "AllowCreate", "Seed")}
    allowed.update({"ConnectionStrings__Postgres", "ConnectionStrings__PostgresPassword"})
    for env in (ddl, api):
        if env is api:
            allowed.update({"ConnectionStrings__PostgresSystem", "ConnectionStrings__PostgresSystemPassword"})
            for key in ("Database__ApplicationPoolSize", "Database__SystemPoolSize"):
                allowed.add(key)
                if key in env:
                    value = str(env[key])
                    if not re.fullmatch(r"[1-9][0-9]{0,9}", value) or int(value) > 2147483647:
                        raise MigrationError(f"Недопустимый размер пула PostgreSQL в {key}.")
        for key in env:
            normalized = configuration_key(key)
            if normalized.startswith(("connectionstrings__postgres", "database__", "customconnstr_postgres",
                                      "sqlconnstr_postgres", "sqlazureconnstr_postgres",
                                      "mysqlconnstr_postgres")) and key not in allowed:
                raise MigrationError("Неожиданный параметр PostgreSQL или Database в Compose.")
    if (str(api.get("Database__RequireRestrictedRole")).lower() != "true"
            or any(str(api.get("Database__" + option)).lower() != "false"
                   for option in ("Initialize", "AllowCreate", "Seed"))
            or any(str(ddl.get("Database__" + option, "false")).lower() != "false"
                   for option in ("Initialize", "AllowCreate", "Seed"))):
        raise MigrationError("Нужен профиль API без DDL с раздельными ролями владельца, запросов и заданий.")

    names, passwords = {}, {}
    databases = set()
    for kind, source, suffix in (("app", api, ""), ("jobs", api, "System"), ("owner", ddl, "")):
        key = "ConnectionStrings__Postgres" + suffix
        match = DSN.fullmatch(source[key])
        if not match or not TARGET.fullmatch(match[1]):
            raise MigrationError("Ожидается штатное подключение Compose к новой базе sellevate_monolith.")
        databases.add(match[1])
        names[kind] = match[2]
        value = source.get(key + "Password")
        if (not value or not value.strip() or value.strip().upper() in {"CHANGE_ME", "INJECTED_FROM_ENV"}
                or any(c in value for c in "\r\n\0")):
            raise MigrationError("Задайте собственные пароли трёх ролей без переводов строк.")
        passwords[kind] = value

    if (len(databases) != 1 or names["owner"] != pg["POSTGRES_USER"]
            or passwords["owner"] != pg["POSTGRES_PASSWORD"]):
        raise MigrationError("Сервисы postgres, migrate и api настроены на разные базы или владельца.")
    for role, key in (("app", "MONOLITH_APP_USER"), ("jobs", "MONOLITH_SYSTEM_USER")):
        if not IDENTIFIERS[key].fullmatch(names[role]):
            raise MigrationError(f"Проверьте имя роли {key}.")
    if len(set(names.values())) != 3 or len(set(passwords.values())) != 3:
        raise MigrationError("Владельцу, API и заданиям нужны разные роли и независимые пароли.")
    return databases.pop(), names, passwords


def compose(path, *args):
    return execute(["docker", "compose", "--profile", "tools", *args],
                   "Чтение проекта Compose", cwd=path, timeout=30)


def settings(path):
    raw = interpolation_names(compose(path, "config", "--environment"))
    config = json.loads(compose(path, "config", "--format", "json"))
    database, users, passwords = profile(config["services"])
    expected = {"SELLEVATE_MONOLITH_DB": database, "POSTGRES_USER": users["owner"],
                "MONOLITH_APP_USER": users["app"], "MONOLITH_SYSTEM_USER": users["jobs"]}
    if any(expected[key] != value for key, value in raw.items()):
        raise MigrationError("Имена ролей или базы после применения Compose отличаются от исходных.")
    return config, database, users, passwords


class Project:
    def __init__(self, path, writing):
        self.path = path
        self._config, self.database, self.users, self._passwords = settings(path)
        self.container = self.postgres()
        self.address = self.validate_container(self._config)
        if writing:
            self.check_stopped()

    def check_stopped(self):
        # Include orphans of the previous release, even if they are absent from this Compose file.
        active = execute([
            "docker", "ps", "-a", "--filter", "label=com.docker.compose.project=" + self._config["name"],
            "--format", '{{.State}} {{.Label "com.docker.compose.service"}}',
        ], "Проверка служб", timeout=30)
        for row in active.splitlines():
            status, _, service = row.partition(" ")
            if service in WRITERS | {"migrate"} and status not in {"exited", "dead", "created"}:
                raise MigrationError("Остановите приложения и дождитесь завершения migrate.")

    def check_migrator(self):
        services = self._config["services"]
        api, ddl = services["api"], services["migrate"]
        image = ddl.get("image")
        if (not image or image != api.get("image") or ddl.get("command") != ["--migrate-only"]
                or ddl.get("pull_policy") != "never" or "build" in ddl or ddl.get("entrypoint") is not None
                or ddl.get("volumes") or ddl.get("extra_hosts") or ddl.get("network_mode")
                or set(ddl.get("networks", {})) != {"default"}):
            raise MigrationError("Для migrate нужен локальный образ API с командой --migrate-only в сети проекта.")
        expected = api.get("build", {}).get("labels", {}).get(REVISION)
        if expected is not None:
            label = execute(["docker", "image", "inspect", "--format", '{{index .Config.Labels "' + REVISION + '"}}',
                             image], "Проверка метки образа API", timeout=30).strip()
            if not expected or label != expected:
                raise MigrationError("Метка ревизии локального образа API отличается от настройки сборки.")
        owner = execute(["docker", "exec", self.container, "printenv", "POSTGRES_USER"],
                        "Проверка прежнего пользователя postgres", timeout=30).rstrip("\n")
        if owner != self.users["owner"]:
            raise MigrationError("Пользователь работающего postgres отличается от владельца в Compose.")
        if self.postgres() != self.container or self.validate_container(self._config) != self.address:
            raise MigrationError("Изменился контейнер, том или сеть PostgreSQL.")
        self.check_stopped()
        if settings(self.path)[0] != self._config:
            raise MigrationError("Конфигурация Compose изменилась во время проверки.")

    def run_migrator(self, system, oid):
        # Do not let Compose remove stopped legacy services or publish diagnostics containing credentials.
        result = subprocess.run([
            "docker", "compose", "run", "--rm", "--no-deps", "-T",
            "-e", "Database__TransferSystemId=" + system, "-e", "Database__TransferDatabaseOid=" + oid, "migrate",
        ], cwd=self.path, env={**os.environ, "COMPOSE_REMOVE_ORPHANS": "false"},
            stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=False)
        if result.returncode:
            raise MigrationError(f"Миграции EF не завершены (код {result.returncode}). Проверьте истории семи схем.")

    def postgres(self):
        ids = compose(self.path, "ps", "-q", "--status", "running", "postgres").split()
        if len(ids) != 1:
            raise MigrationError("В этом проекте нужен один работающий postgres.")
        return ids[0]

    def validate_container(self, config):
        selected = "[{{json .Config.Labels}},{{json .Mounts}},{{json .HostConfig.Tmpfs}},{{json .NetworkSettings.Networks}}]"
        labels, storage, temp, networks = json.loads(execute(
            ["docker", "inspect", "--format", selected, self.container],
            "Проверка контейнера postgres", timeout=30))
        if (labels.get("com.docker.compose.project") != config["name"]
                or labels.get("com.docker.compose.service") != "postgres"):
            raise MigrationError("Контейнер не принадлежит службе postgres текущего проекта.")
        service = config["services"]["postgres"]
        mounts = [m for m in storage if m["Destination"] == DATA]
        volume = next((v for v in service.get("volumes", []) if v["target"] == DATA), None)
        if volume and volume["type"] == "volume":
            name = config["volumes"][volume["source"]]["name"]
            if len(mounts) != 1 or mounts[0].get("Name") != name:
                raise MigrationError("Том PostgreSQL не совпадает с проектом. Не меняйте подключение автоматически.")
        elif not (any(t.split(":")[0] == DATA for t in service.get("tmpfs", []))
                  and DATA in (temp or {}) and not mounts):
            raise MigrationError("Нужен именованный том PostgreSQL или изолированный тестовый tmpfs.")
        # TCP по собственному адресу служб вместо доверенного сокета или localhost.
        network = config["networks"]["default"]["name"]
        address = networks[network]["IPAddress"]
        if not address:
            raise MigrationError("Сервис postgres недоступен в сети проекта.")
        return address

    def query(self, user, commands, *, create=False, extra_seconds=0):
        # psql читает ответы -W и \password отдельно от команд -c. В argv и SQL нет паролей.
        # PGREQUIREAUTH запрещает засчитать доверенное локальное соединение за проверку пароля.
        data = self._passwords[user] + "\n"
        if create:
            for role in ("app", "jobs"):
                data += (self._passwords[role] + "\n") * 2
        auth = "scram-sha-256,md5" if user == "owner" else "scram-sha-256"
        args = [
            "docker", "exec", "-i", "-e", "PGCONNECT_TIMEOUT=8", "-e", "PGREQUIREAUTH=" + auth,
            self.container, "psql", "-XAtqW", "-1", "-v", "ON_ERROR_STOP=1",
            "-h", self.address, "-p", "5432", "-U", self.users[user], "-d", self.database,
        ]
        for command in commands:
            args.extend(["-c", command])
        result = subprocess.run(args, input=data.encode(), stdout=subprocess.PIPE,
                                stderr=subprocess.PIPE, timeout=90 + extra_seconds, check=False)
        if result.returncode:
            # Ни вывод Compose/psql, ни произвольный текст исключений в протокол не попадают.
            error = re.search(rb"SV_ACCESS: ([A-Z_]+)", result.stderr)
            if error:
                raise MigrationError("Отказ PostgreSQL при проверке условий " + error[1].decode() + ". См. access.md.")
            raise MigrationError(f"Не удалось выполнить проверку от роли {user}. Проверьте пароль, сервер и права.")
        return result.stdout.decode().strip()

    def check_logins(self, oid):
        for role in ("app", "jobs"):
            result = self.query(role, [
                "SET TRANSACTION READ ONLY",
                "SELECT d.oid, current_user, r.rolbypassrls FROM pg_catalog.pg_database d "
                "JOIN pg_catalog.pg_roles r ON r.rolname=current_user WHERE d.datname=current_database()",
            ])
            if result != f"{oid}|{self.users[role]}|{'t' if role == 'jobs' else 'f'}":
                raise MigrationError("Роли подключаются к неожиданной базе или с неверным атрибутом BYPASSRLS.")
