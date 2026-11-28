[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'verification-helpers.ps1')

$repository = Split-Path -Parent $PSScriptRoot
Push-Location $repository
try {
    & (Join-Path $PSScriptRoot 'lint.ps1')
    $null = Invoke-DotNet @('test', 'Talgha.SlotEngine.sln', '-c', 'Release', '--no-build', '--no-restore')

    & python scripts/verify-math.py
    if ($LASTEXITCODE -ne 0) { throw 'Independent math verification failed.' }
    & python -m unittest discover -s tests/release -p 'test_*.py'
    if ($LASTEXITCODE -ne 0) { throw 'Release evidence tests failed.' }

    $simulator = Join-Path $repository 'tools/Talgha.SlotEngine.Simulator/bin/Release/net10.0/Talgha.SlotEngine.Simulator.dll'
    Invoke-CheckedScenario @($simulator, 'enumerate', 'samples/PaylineGame.json') @(
        'Observations: 64', 'Stake: 6400; payout: 5600', 'RTP: 87.500000%',
        'Payout 0: 54 outcomes', 'Payout 400: 2 outcomes', 'Payout 600: 8 outcomes')

    Invoke-CheckedScenario @($simulator, 'demo') @('Replay verified: 1 evaluations; 5 recorded draws.', 'Observations: 1')
    Invoke-RejectedScenario @($simulator, 'demo', '--stake', '100') 'stake'
    Invoke-RejectedScenario @($simulator, 'enumerate') 'more than'
    Invoke-RejectedScenario @($simulator, 'demo', '--max-grids-per-round', '1') 'Unknown option'

    Test-DocumentationLinks $repository
    $null = Invoke-DotNet @('pack', 'src/Talgha.SlotEngine/Talgha.SlotEngine.csproj',
        '-c', 'Release', '--no-build', '--no-restore', '-o', 'artifacts')
    Test-PackagedExamples $repository $simulator
    $packageVersion = Get-EnginePackageVersion $repository
    & (Join-Path $PSScriptRoot 'verify-release-replay.ps1') -Package "artifacts/Talgha.SlotEngine.$packageVersion.nupkg" -EvidenceDirectory 'artifacts/verification/replay'
    Write-Host 'Verification passed: lint, engine tests, independent math, release evidence tests, simulator smoke checks, documentation, NuGet consumer examples, and packaged restart/replay.'
}
finally {
    Pop-Location
}
