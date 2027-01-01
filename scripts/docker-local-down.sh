#!/usr/bin/env bash
set -euo pipefail
source "$(dirname "$0")/lib-local-env.sh"
run_local_stack docker-down "$@"
