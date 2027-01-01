"""Эталон семи прежних баз и подписок старых сервисов. Снимок не обновляется в CI."""
from collections import defaultdict
import json
from pathlib import Path
import re
import subprocess
import sys


FIXTURES = Path(__file__).with_name("fixtures")


def module_migrations(root, module):
    directory = root / "backend/modules" / module.capitalize() / "Infrastructure/Data/Migrations"
    return sorted(name for path in directory.glob("*.cs")
                  for name in re.findall(r'\[Migration\("([^"]+)"\)\]', path.read_text()))


def legacy_subscriptions(backend):
    topics = (backend / "building-blocks/BuildingBlocks/Eventing/Topics.cs").read_text()
    names = dict(re.findall(r'public const string (\w+) = "([^"]+)"', topics))
    if names.pop("DeadLetterSuffix") != ".dlt":
        raise ValueError("Проверьте суффикс очереди необработанных событий.")
    subscriptions = defaultdict(set)
    for path in backend.glob("*-service/*/**/*Consumer.cs"):
        code = path.read_text()
        if ": KafkaConsumerBackgroundService" not in code:
            continue
        service = backend.joinpath(*path.relative_to(backend).parts[:2])
        group = json.loads((service / "appsettings.json").read_text())["Kafka"]["ConsumerGroupId"]
        declared = code.split(" Topics =>", 1)[1].split(";", 1)[0]
        events = re.findall(r"\bTopics\.(\w+)", declared)
        if not events:
            raise ValueError(f"Не распознаны подписки {path}.")
        subscriptions[group].update(names[event] for event in events)
    if set(names.values()) != set().union(*subscriptions.values()):
        raise ValueError("Проверьте состав тем и подписок исходной версии.")
    return {group: sorted(events) for group, events in subscriptions.items()}


def capture(source, output):
    """Считывает отдельную сборку Release до перехода на монолит и записывает снимок в новый каталог."""
    output.mkdir()
    backend = source / "backend"
    subscriptions = legacy_subscriptions(backend)
    (output / "subscriptions.json").write_text(json.dumps(subscriptions, sort_keys=True, indent=2) + "\n")
    for migrations in sorted(backend.glob("*-service/*/Infrastructure/Data/Migrations")):
        project, = migrations.parents[2].glob("*.csproj")
        target = output / (project.parent.name.lower() + ".sql")
        subprocess.run(["dotnet", "ef", "migrations", "script", "--project", project,
                        "--configuration", "Release", "--no-build", "--output", target],
                       cwd=source, check=True)
        sql = target.read_text(encoding="utf-8-sig")
        target.write_text("\n".join(line.rstrip() for line in sql.rstrip().splitlines()) + "\n", encoding="utf-8")


if __name__ == "__main__":
    capture(Path(sys.argv[1]).resolve(strict=True), Path(sys.argv[2]).resolve())
