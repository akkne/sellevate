"""Проверяет состав монолита и границы контрактов до сборки .NET."""
from pathlib import Path
import re
import sys
from xml.etree import ElementTree

from lib_csharp_source import iterate_code_lines

ROOT = Path(__file__).resolve().parents[1] / "backend"
LAYERS = {"Abstract", "Contracts", "Domain", "Application"}
FORBIDDEN = re.compile(
    r"\b(?:Microsoft\.(?:AspNetCore|EntityFrameworkCore)|System\.Net\.Http|Npgsql|MongoDB\.Driver|"
    r"StackExchange\.Redis|Confluent\.Kafka|Amazon\.S3|CodexNet|IQueryable|IHttpClientFactory|"
    r"HttpClient|[A-Za-z0-9_]*DbContext|Sellevate\.\w+\.(?:[\w.]+\.)?(?:Infrastructure|Implementation|Endpoints))\b"
)
REMOVED_PACKAGES = ("confluent.kafka", "yarp.reverseproxy")
REMOVED_TRANSPORT = re.compile(r"\b(?:I?Kafka\w*|I?Outbox\w*|Yarp)\b")
MODULES = ("Ai", "Analytics", "Company", "Gamification", "Identity", "Learning", "Notification", "Organization", "Social")
SHARED = Path("building-blocks/BuildingBlocks/Sellevate.BuildingBlocks.csproj")
HOST = Path("host/Sellevate.Api/Sellevate.Api.csproj")
ADAPTER = Path("adapters/Codex/Sellevate.Codex.csproj")
DEMO = Path("demo-preview/Sellevate.Demo.csproj")


def module(name):
    return Path(f"modules/{name}/Sellevate.{name}.csproj")


# This is the entire directed graph. The standalone preview is deliberately absent from the API.
PROJECTS = {module(name): {SHARED} for name in MODULES}
PROJECTS[HOST] = set(PROJECTS) | {SHARED}
PROJECTS[ADAPTER] = set()
PROJECTS[DEMO] = {ADAPTER, module("Ai")}
PROJECTS[SHARED] = set()


def check_project(root, project):
    xml = ElementTree.parse(root / project)
    if project.parts[0] == "modules" and xml.findtext(".//OutputType") != "Library":
        yield f"{project}: модуль должен собираться как библиотека"

    targets = set()
    for item in xml.iter("ProjectReference"):
        include = item.get("Include", "").replace("\\", "/")
        target = (root / project.parent / include).resolve()
        if not target.is_file() or not target.is_relative_to(root):
            yield f"{project}: недопустимая зависимость {include}"
            continue
        targets.add(target.relative_to(root))

    for dependency in sorted(targets - PROJECTS[project]):
        yield f"{project}: недопустимая зависимость {dependency}"
    for dependency in sorted(PROJECTS[project] - targets):
        yield f"{project}: отсутствует зависимость {dependency}"

    for kind in ("Reference", "PackageReference"):
        for item in xml.iter(kind):
            name = item.get("Include", "").lower()
            if name.startswith(("sellevate.", *REMOVED_PACKAGES)) or (
                name.startswith("codexnet") and project != ADAPTER
            ):
                yield f"{project}: недопустимая ссылка {item.get('Include')}"


def violations(root=ROOT):
    root = root.resolve()
    projects = {
        project.relative_to(root) for project in root.rglob("*.csproj")
        if not {"obj", "bin"}.intersection(project.relative_to(root).parts)
    }
    for project in sorted(PROJECTS.keys() - projects):
        yield f"Не найден проект {project}"
    for project in sorted(projects - PROJECTS.keys()):
        yield f"Проект {project} не включён в граф зависимостей"
    for project in sorted(projects & PROJECTS.keys()):
        yield from check_project(root, project)

    for path in sorted(root.rglob("*.cs")):
        parts = path.relative_to(root).parts
        if {"obj", "bin", "Migrations"}.intersection(parts):
            continue
        contract = LAYERS.intersection(parts[:-1])
        text = path.read_text()
        if not contract and not REMOVED_TRANSPORT.search(text):
            continue
        for line, code in iterate_code_lines(text):
            if match := REMOVED_TRANSPORT.search(code):
                yield f"{path}:{line}: код использует удалённый транспорт {match[0]}"
            if contract and (match := FORBIDDEN.search(code)):
                yield f"{path}:{line}: контракт зависит от {match[0]}"


if __name__ == "__main__":
    errors = list(violations(Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT))
    for error in errors:
        print(error, file=sys.stderr)
    sys.exit(bool(errors))
