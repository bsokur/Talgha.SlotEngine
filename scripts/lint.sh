#!/usr/bin/env bash
set -euo pipefail
source "$(dirname -- "${BASH_SOURCE[0]}")/common.sh"
cd -- "$repository"

[[ $# -le 1 ]] || fail 'Usage: bash scripts/lint.sh [--no-restore]'

case "${1:-}" in
    '') run dotnet restore Talgha.SlotEngine.sln ;;
    --no-restore) ;;
    *) fail 'Usage: bash scripts/lint.sh [--no-restore]' ;;
esac

for script in scripts/*.sh tests/release/*.sh; do
    bash -n "$script"
done
run shellcheck -x -P scripts scripts/*.sh tests/release/*.sh
run python -m ruff check scripts tests/release
run python -m ruff format --check scripts tests/release
run dotnet build Talgha.SlotEngine.sln -c Release --no-restore
run dotnet format Talgha.SlotEngine.sln --verify-no-changes --no-restore
run dotnet format style Talgha.SlotEngine.sln --diagnostics IDE0005 IDE0011 \
    --severity info --verify-no-changes --no-restore
printf '%s\n' 'Lint passed: shell syntax, build analyzers, code style, and formatting.'
