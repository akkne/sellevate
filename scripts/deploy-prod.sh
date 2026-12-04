#!/usr/bin/env bash
# Deploy from the server checkout. Optional service names limit a release to those applications.
set -euo pipefail

cd "$(dirname "$0")/.."

if [[ "${1:-}" == "--checked-revision" ]]; then
  test "$(git rev-parse HEAD)" = "${2:?missing commit}"
  shift 2
else
  git pull --ff-only
fi

if ! git diff --quiet HEAD -- || [[ -n "$(git ls-files --others --exclude-standard -- backend frontend)" ]]; then
  echo "Application sources differ from the release commit." >&2
  exit 1
fi

# Compose reads both the host environment and .env. Let its own parser resolve duplicates,
# quotes and interpolation. Keep existing installation overlays and their volumes.
configured_files=$(docker compose -f compose.yaml config --environment | sed -n 's/^COMPOSE_FILE=//p')
export COMPOSE_FILE="${configured_files:-compose.yaml:docker-compose.prod.yml}"
export SELLEVATE_REVISION
SELLEVATE_REVISION=$(git rev-parse HEAD)
export COMPOSE_PARALLEL_LIMIT="${COMPOSE_PARALLEL_LIMIT:-1}"

services=$(docker compose config --services)
if ! grep -Fxq traefik <<< "$services"; then
  echo "COMPOSE_FILE must select the production stack with Traefik." >&2
  exit 1
fi

if (( $# )); then
  for service in "$@"; do
    if [[ "$service" == -* ]] || ! grep -Fxq -- "$service" <<< "$services"; then
      echo "Unknown Compose service: $service" >&2
      exit 1
    fi
  done
  docker compose up --build --no-deps -d --wait "$@"
else
  docker compose up --build -d --wait
  docker image prune -f
  docker builder prune -f --filter 'until=72h'
fi
docker system df
