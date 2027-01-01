#!/usr/bin/env bash
# First activation is a manual operation after verification, DDL and role provisioning.
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -x "$PWD/.local-run/python/bin/python3" ]]; then
  export PATH="$PWD/.local-run/python/bin:$PATH"
fi
exec python3 -B -m scripts.monolith_deployment.production "$@"
