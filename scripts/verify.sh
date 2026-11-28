#!/usr/bin/env bash
set -euo pipefail
source "$(dirname -- "${BASH_SOURCE[0]}")/common.sh"
cd -- "$repository"
[[ $# -eq 0 ]] || fail 'Usage: bash scripts/verify.sh'

bash scripts/lint.sh
bash tests/release/test-shell.sh
run dotnet test Talgha.SlotEngine.sln -c Release --no-build --no-restore
run python scripts/verify-math.py
run python -m unittest discover -s tests/release -p 'test_*.py'

simulator="$repository/tools/Talgha.SlotEngine.Simulator/bin/Release/net10.0/Talgha.SlotEngine.Simulator.dll"
check_output 'Observations: 64' 'Stake: 6400; payout: 5600' 'RTP: 87.500000%' \
    'Payout 0: 54 outcomes' 'Payout 400: 2 outcomes' 'Payout 600: 8 outcomes' \
    -- dotnet "$simulator" enumerate samples/PaylineGame.json
check_output 'Replay verified: 1 evaluations; 5 recorded draws.' 'Observations: 1' \
    -- dotnet "$simulator" demo
check_rejection 'stake' dotnet "$simulator" demo --stake 100
check_rejection 'more than' dotnet "$simulator" enumerate
check_rejection 'Unknown option' dotnet "$simulator" demo --max-grids-per-round 1

run python scripts/verification_support.py links
run dotnet pack src/Talgha.SlotEngine/Talgha.SlotEngine.csproj \
    -c Release --no-build --no-restore -o artifacts
bash scripts/verify-package.sh
bash scripts/verify-release-replay.sh \
    "artifacts/Talgha.SlotEngine.$(package_version).nupkg" artifacts/verification/replay
printf '%s\n' 'Verification passed: lint, engine tests, independent math, release evidence tests, simulator smoke checks, documentation, NuGet consumer examples, and packaged restart/replay.'
