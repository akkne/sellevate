#!/usr/bin/env bash
# First activation is a manual operation after verification, DDL and role provisioning.
set -euo pipefail
cd "$(dirname "$0")/.."
exec python3 -B -m scripts.monolith_deployment.production "$@"
