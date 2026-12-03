#!/usr/bin/env bash
# Build a standalone player (close the Editor first). See `unity build --help`.
set -euo pipefail
cd "$(dirname "$0")/.."
unity build --project-path . "$@"
