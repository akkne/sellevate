#!/usr/bin/env bash
# Resolve .env through Compose. Each host process receives only its service's settings.
run_local_stack() {
  cd "$(dirname "${BASH_SOURCE[0]}")"
  exec python3 -B -m monolith_deployment.local "$@"
}
