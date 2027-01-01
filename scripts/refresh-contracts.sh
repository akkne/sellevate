#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
output="${1:-$PWD/docs/contracts}"
dotnet run --project scripts/contracts -c Release -- "$output"
