"""Reconcile the legacy projection inside the same transaction that will grant CONNECT."""
from pathlib import Path
import re

from scripts.monolith_migration.commands import MigrationError
from scripts.monolith_migration.migration import completed_run, expected_target, verified_run
from scripts.monolith_migration.postgres import HISTORY, MODULES, OUTBOX, with_row_digest


POST_DDL = with_row_digest(Path(__file__).with_name("post_ddl.sql"))
RECONCILE_SECONDS = 2 * 60 * 60
HASH = re.compile(r"[0-9a-f]{64}")


def objects(items, kind):
    prefix = kind + ":"
    return {key[len(prefix):]: value for key, value in items.items() if key.startswith(prefix)}


def original_data(source):
    # Only the three discharged queues were omitted. Include every additional table,
    # even those outside the EF model that neither application role may access.
    result = {}
    for schema, items in expected_target(source).items():
        rows = objects(items, "rows")
        sequences = objects(items, "sequence")
        if (rows.keys() != objects(items, "table").keys()
                or sequences.keys() != objects(items, "parameters").keys()
                or rows.keys() & sequences.keys()
                or any(not isinstance(value, list) or len(value) != 2 or type(value[0]) is not int
                       or value[0] < 0 or not HASH.fullmatch(value[1]) for value in rows.values())
                or any(not HASH.fullmatch(value) for value in sequences.values())):
            raise MigrationError("В описи неполные данные о строках или последовательностях.")
        if schema in MODULES:
            required = (set(MODULES[schema]["tables"]) - {OUTBOX}) | {HISTORY}
            if not required.issubset(rows) or rows[HISTORY][0] != len(MODULES[schema]["migrations"]):
                raise MigrationError("В описи отсутствуют исходные таблицы или строки истории EF.")
        result[schema] = {"rows": rows, "sequences": sequences}
    return result


def transfer_receipt(folder):
    """Call under locked_run. The manifest read here must still match the approved receipt."""
    receipt = verified_run(folder)
    report, identity = completed_run(folder)
    if any(receipt[key] != value for key, value in identity.items()):
        raise MigrationError("Во время проверки изменилась опись сверенного переноса.")
    return {**receipt, "original": original_data(report["source"])}
