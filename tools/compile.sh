#!/usr/bin/env bash
# Recompile scripts in the open Editor and report console errors.
set -euo pipefail
cd "$(dirname "$0")/.."
unity recompile --project-path . --format json
unity command console status --project-path .
