#!/usr/bin/env bash
# После переноса и --verify отдельно выполните --migrate и --apply с тем же --from-transfer.
set -euo pipefail
cd "$(dirname "$0")/.."
exec python3 -B -m infra.tenancy.monolith "$@"
