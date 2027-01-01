#!/usr/bin/env bash
# Работает из копии репозитория прежней установки. Без --apply только проверяет.
set -euo pipefail
cd "$(dirname "$0")/.."
exec python3 -B -m scripts.monolith_migration "$@"
