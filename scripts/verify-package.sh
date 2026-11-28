#!/usr/bin/env bash
set -euo pipefail
source "$(dirname -- "${BASH_SOURCE[0]}")/common.sh"
cd -- "$repository"
[[ $# -eq 0 ]] || fail 'Usage: bash scripts/verify-package.sh'

work=$(create_work_directory talgha-package)
trap 'cleanup_work_directory "$work" talgha-package.' EXIT
run python scripts/verification_support.py prepare-examples "$work"

for index in 0 1; do
    project="$work/Host$index/Host.csproj"
    run dotnet restore "$project" --configfile "$work/NuGet.Config" --packages "$work/packages"
    if [[ $index -eq 0 ]]; then
        expected=('tutorial/0: stake=100; payout=600; expanded reels=0' 'Replay verified: 1 evaluations; 3 draws.')
    else
        expected=('Payout: 600' 'Archive and replay verified.')
    fi
    check_output "${expected[@]}" -- dotnet run --project "$project" \
        -c Release --no-restore -- "$work/Host$index/PaylineGame.json"
done

simulator="$repository/tools/Talgha.SlotEngine.Simulator/bin/Release/net10.0/Talgha.SlotEngine.Simulator.dll"
check_output 'Stake: 100; payout: 600' 'Replay verified: 1 evaluations; 3 recorded draws.' \
    -- dotnet "$simulator" demo "$work/DocumentedGame.json"
# Default sample lookup must work outside the source checkout.
cd -- "$work"
check_output 'Observations: 1' 'Replay verified: 1 evaluations; 5 recorded draws.' \
    -- dotnet "$simulator" demo
