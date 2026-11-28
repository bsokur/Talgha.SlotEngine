#!/usr/bin/env bash
set -euo pipefail

source "$(dirname -- "${BASH_SOURCE[0]}")/common.sh"
if [[ $# -lt 1 || $# -gt 2 ]]; then
    fail 'Usage: bash scripts/verify-release-replay.sh PACKAGE [EVIDENCE_DIRECTORY]'
fi

# Interpret package and evidence paths relative to the caller before changing directory.
package=$(absolute_path "$1")
evidence=$(absolute_path "${2:-$(dirname -- "$package")/replay}")
cd -- "$repository"
work=$(create_work_directory talgha-replay)
trap 'cleanup_work_directory "$work" talgha-replay.' EXIT
run python scripts/verification_support.py prepare-replay "$package" "$work"
cd -- "$work"
run dotnet build ReleaseReplay.csproj -c Release --source . --nologo
app=bin/Release/net10.0/ReleaseReplay.dll

# Exit 75 proves that a separate process stopped at the durable checkpoint.
status=0
dotnet "$app" allocate game.json checkpoint.json || status=$?
[[ $status -eq 75 ]] || fail "Allocation must exit 75 at its checkpoint; got $status."
dotnet "$app" recover game.json checkpoint.json > recovery.json
run python "$repository/scripts/verification_support.py" save-replay "$package" . "$evidence"
printf 'Verified packaged spin and gamble recovery. Evidence at %s\n' "$evidence"
