"""Последняя сверка старых подписок. Никаких записей, сброса смещений или удаления тем."""
import re

from .commands import MigrationError


USER = {"user.registered", "user.updated", "user.deleted"}
SUBSCRIPTIONS = {
    "identity-service": {"organization.created", "organization.updated", "organization.suspended"},
    "ai-service": USER | {"gamification.dialog-weights.updated", "organization.profile.updated"},
    "social-service": USER,
    "learning-service": USER | {
        "user.avatar.changed", "organization.profile.updated", "exercise.completed", "dialog.evaluated",
    },
    "gamification-service": USER | {
        "user.avatar.changed", "exercise.completed", "lesson.completed", "skill.completed", "dialog.evaluated",
    },
    "analytics-service": {
        "user.registered", "assignment.issued", "assignment.progress.changed", "exercise.completed", "xp.granted",
    },
    "notification-service": USER | {
        "achievement.unlocked", "streak.milestone", "friend.request.received", "friend.request.accepted",
        "chat.message.sent", "chat.message.read", "discuss.reply.created", "company.followup.due",
        "assignment.issued", "assignment.deadline.approaching", "assignment.reminder",
        "assignment.deadline.digest", "dialog.review.commented", "dialog.review.resolved",
        "dialog.review.disputed",
    },
}
TOPICS = set.union(*SUBSCRIPTIONS.values())


def parse_offsets(output):
    offsets = {}
    for line in output.splitlines():
        match = re.fullmatch(r"([\w.-]+):(\d+):(\d+)", line.strip())
        if not match:
            raise MigrationError("Не удалось прочитать смещения разделов Kafka.")
        name, partition, position = match.groups()
        if (name, partition) in offsets:
            raise MigrationError("Получены повторные смещения раздела Kafka.")
        offsets[name, partition] = int(position)
    missing = TOPICS - {name for name, _ in offsets}
    if missing:
        raise MigrationError("В старом брокере нет обязательных тем — " + ", ".join(sorted(missing)))
    return offsets


def pending_consumers(start, end, groups):
    if start.keys() != end.keys():
        raise MigrationError("Набор разделов Kafka изменился. Повторите проверку.")
    committed = {}
    for line in groups.splitlines():
        fields = line.split()
        if not fields or fields[0] not in SUBSCRIPTIONS:
            continue
        if len(fields) < 6 or not fields[2].isdigit():
            raise MigrationError("Нераспознанный формат группы Kafka.")
        group, topic, partition, position = fields[:4]
        if len(fields) > 6 and fields[6] != "-":
            raise MigrationError(f"Группа Kafka {group} продолжает обрабатывать сообщения.")
        if (group, topic, partition) in committed:
            raise MigrationError("Получены повторные смещения группы Kafka.")
        if position.isdigit():
            committed[group, topic, partition] = int(position)

    blockers = []
    for (topic, partition), offset in sorted(end.items()):
        earliest = start[topic, partition]
        if earliest > offset:
            raise MigrationError("Изменились границы разделов Kafka.")
        if topic.endswith(".dlt") and topic[:-4] in TOPICS and offset > earliest:
            blockers.append(f"{topic}[{partition}] содержит сообщения для разбора")
        for group, topics in SUBSCRIPTIONS.items():
            if topic not in topics or offset == 0:
                continue
            actual = committed.get((group, topic, partition))
            if actual != offset:
                blockers.append(f"{group} {topic}[{partition}] — {actual if actual is not None else '?'}/{offset}")
    return blockers


def check_broker(compose):
    container = compose.container("kafka")
    start = parse_offsets(compose.kafka_command(container, "kafka-get-offsets", "--time", "earliest"))
    groups = compose.kafka_command(container, "kafka-consumer-groups", "--all-groups", "--describe")
    end = parse_offsets(compose.kafka_command(container, "kafka-get-offsets", "--time", "latest"))
    blockers = pending_consumers(start, end, groups)
    if blockers:
        raise MigrationError("Kafka не разгружена. " + ", ".join(blockers[:8]))
    return {f"{topic}:{part}": offset for (topic, part), offset in end.items()
            if topic in TOPICS or topic.removesuffix(".dlt") in TOPICS}
