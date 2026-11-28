[CmdletBinding()]
param([Parameter(Mandatory)][string]$Package, [string]$EvidenceDirectory)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false # The allocation process deliberately exits with code 75.
$packageFile = Get-Item -LiteralPath $Package
if (!$EvidenceDirectory) { $EvidenceDirectory = Join-Path $packageFile.DirectoryName 'replay' }
$evidence = [IO.Path]::GetFullPath($EvidenceDirectory)
$temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$name = "talgha-release-replay-$([guid]::NewGuid().ToString('N'))"
$work = Join-Path $temporaryRoot $name
[void][IO.Directory]::CreateDirectory($work)
try {
    $archive = [IO.Compression.ZipFile]::OpenRead($packageFile.FullName)
    try {
        $dll = $archive.GetEntry('lib/net10.0/Talgha.SlotEngine.dll')
        $games = @($archive.Entries | Where-Object FullName -match '^samples/.*\.json$' | Where-Object {
            $reader = [IO.StreamReader]::new($_.Open())
            try { ($reader.ReadToEnd() | ConvertFrom-Json).gameId -eq 'gin-and-sunrise' }
            finally { $reader.Dispose() }
        })
        if (!$dll -or $games.Count -ne 1) { throw 'Expected the engine DLL and one Gin & Sunrise package.' }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($dll, (Join-Path $work 'Talgha.SlotEngine.dll'))
        [IO.Compression.ZipFileExtensions]::ExtractToFile($games[0], (Join-Path $work 'game.json'))
    } finally { $archive.Dispose() }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'release-replay.cs') -Destination (Join-Path $work 'Program.cs')
    Copy-Item -LiteralPath (Join-Path (Split-Path $PSScriptRoot -Parent) 'global.json') -Destination $work
    [IO.File]::WriteAllText((Join-Path $work 'ReleaseReplay.csproj'), @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="Talgha.SlotEngine"><HintPath>Talgha.SlotEngine.dll</HintPath></Reference>
  </ItemGroup>
</Project>
'@)
    Push-Location $work
    try {
        & dotnet build ReleaseReplay.csproj -c Release --source $work --nologo
        if ($LASTEXITCODE -ne 0) { throw 'Could not compile the verification host against the packaged DLL.' }
        $app = Join-Path $work 'bin/Release/net10.0/ReleaseReplay.dll'
        & dotnet $app allocate game.json checkpoint.json
        if ($LASTEXITCODE -ne 75) { throw 'Allocation process did not stop at its persisted checkpoint.' }
        $json = & dotnet $app recover game.json checkpoint.json
        if ($LASTEXITCODE -ne 0) { throw 'Restart and replay verification failed.' }
        $report = ($json -join [Environment]::NewLine) | ConvertFrom-Json
        if (!$report.passed) { throw 'Recovery did not return a successful report.' }
        $report | Add-Member NoteProperty packageSha256 (Get-FileHash -LiteralPath $packageFile.FullName).Hash
        $report | Add-Member NoteProperty dllSha256 (Get-FileHash -LiteralPath 'Talgha.SlotEngine.dll').Hash
        $report | Add-Member NoteProperty gameJsonSha256 (Get-FileHash -LiteralPath 'game.json').Hash
        [void][IO.Directory]::CreateDirectory($evidence)
        Copy-Item -LiteralPath 'checkpoint.json' -Destination $evidence -Force
        [IO.File]::WriteAllText((Join-Path $evidence 'report.json'), ($report | ConvertTo-Json -Depth 8))
        Write-Host "Verified packaged spin and gamble recovery. Evidence at $evidence"
    } finally { Pop-Location }
} finally {
    $resolved = [IO.Path]::GetFullPath($work)
    if ([IO.Path]::GetFileName($resolved) -ne $name -or
        [IO.Path]::GetFullPath([IO.Path]::GetDirectoryName($resolved)) -ne $temporaryRoot.TrimEnd([IO.Path]::DirectorySeparatorChar)) {
        throw "Unexpected temporary path $resolved"
    }
    if (Test-Path -LiteralPath $resolved) { Remove-Item -Recurse -Force -LiteralPath $resolved }
}
