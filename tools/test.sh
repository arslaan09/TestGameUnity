#!/usr/bin/env bash
# Run tests in the open Editor: tools/test.sh [editor|playmode|all]
set -euo pipefail
cd "$(dirname "$0")/.."
mode="${1:-editor}"
extra=()
[ "$mode" != "editor" ] && extra=(--async-tests true)
unity command test run --mode "$mode" "${extra[@]}" --project-path .
