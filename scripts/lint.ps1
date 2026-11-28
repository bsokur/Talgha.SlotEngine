[CmdletBinding()]
param([switch]$NoRestore)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'verification-helpers.ps1')

$repository = Split-Path -Parent $PSScriptRoot
Push-Location $repository
try {
    if (-not $NoRestore) {
        $null = Invoke-DotNet @('restore', 'Talgha.SlotEngine.sln')
    }
    $null = Invoke-DotNet @('build', 'Talgha.SlotEngine.sln', '-c', 'Release', '--no-restore')
    $null = Invoke-DotNet @('format', 'Talgha.SlotEngine.sln', '--verify-no-changes', '--no-restore')
    $null = Invoke-DotNet @('format', 'style', 'Talgha.SlotEngine.sln', '--diagnostics', 'IDE0005', 'IDE0011',
        '--severity', 'info', '--verify-no-changes', '--no-restore')
    Write-Host 'Lint passed: build analyzers, argument layout, braces, naming, code style, and formatting.'
}
finally {
    Pop-Location
}
