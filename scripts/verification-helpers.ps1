$TutorialExpectedLines = @(
    'tutorial/0: stake=100; payout=600; expanded reels=0',
    'Replay verified: 1 evaluations; 3 draws.')

function Get-EnginePackageVersion {
    param([string]$Repository)
    [xml]$properties = [IO.File]::ReadAllText((Join-Path $Repository 'Directory.Build.props'))
    return [string]$properties.Project.PropertyGroup.Version
}

function Invoke-DotNet {
    param([string[]]$Arguments)

    Write-Host "Running: dotnet $($Arguments -join ' ')"
    $previousErrorAction = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        $output = & dotnet @Arguments 2>&1
        $exitCode = $LASTEXITCODE
    }
    finally { $ErrorActionPreference = $previousErrorAction }
    foreach ($line in $output) { Write-Host $line }
    if ($exitCode -ne 0) {
        throw "dotnet $($Arguments -join ' ') failed with exit code $exitCode."
    }
    return $output -join [Environment]::NewLine
}

function Invoke-CheckedScenario {
    param([string[]]$Arguments, [string[]]$ExpectedLines)

    $output = Invoke-DotNet $Arguments
    $lines = $output -split '\r?\n'
    foreach ($expected in $ExpectedLines) {
        if ($lines -cnotcontains $expected) { throw "Missing expected output: $expected" }
    }
}

function Invoke-RejectedScenario {
    param([string[]]$Arguments, [string]$ExpectedMessage)

    Write-Host "Checking expected rejection: dotnet $($Arguments -join ' ')"
    $previousErrorAction = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        $lines = & dotnet @Arguments 2>&1
        $exitCode = $LASTEXITCODE
    }
    finally { $ErrorActionPreference = $previousErrorAction }
    foreach ($line in $lines) { Write-Host $line }
    $output = $lines -join [Environment]::NewLine
    if ($exitCode -ne 1 -or $output -notmatch [regex]::Escape($ExpectedMessage)) {
        throw "Expected simulator rejection with exit code 1 and message containing: $ExpectedMessage"
    }
    if ($output -match 'Observations:|RTP:') {
        throw 'Simulator published completed-run statistics for a rejected request.'
    }
}

function Get-MarkdownCodeBlocks {
    param([string]$Content, [string]$Language)

    return @([regex]::Matches($Content, '(?ms)^```' + [regex]::Escape($Language) + '\s*\r?\n(.*?)^```\s*$') |
        ForEach-Object { $_.Groups[1].Value })
}

function Test-DocumentationLinks {
    param([string]$Repository)

    $files = @((Get-Item -LiteralPath (Join-Path $Repository 'README.md'))) +
        @(Get-ChildItem -LiteralPath (Join-Path $Repository 'docs') -Filter '*.md' -File -Recurse)
    $checked = 0
    foreach ($file in $files) {
        $content = [regex]::Replace([IO.File]::ReadAllText($file.FullName), '(?ms)^```.*?^```\s*$', '')
        foreach ($link in [regex]::Matches($content, '!?(?:\[[^\]]*\])\((?<target><[^>]+>|[^\s)]+)(?:\s+[^)]*)?\)')) {
            $target = $link.Groups['target'].Value.Trim('<', '>')
            if ($target -match '^[a-zA-Z][a-zA-Z0-9+.-]*:|^//') { continue }
            $parts = $target -split '#', 2
            $relativePath = [Uri]::UnescapeDataString(($parts[0] -split '\?', 2)[0])
            $resolved = if ($relativePath.Length -eq 0) { $file.FullName }
            else { [IO.Path]::GetFullPath((Join-Path $file.DirectoryName $relativePath)) }
            if (-not (Test-Path -LiteralPath $resolved)) { throw "Broken link in $($file.Name): $target" }
            if ($parts.Count -gt 1 -and [IO.Path]::GetExtension($resolved) -eq '.md') {
                $headingContent = [regex]::Replace([IO.File]::ReadAllText($resolved), '(?ms)^```.*?^```\s*$', '')
                $anchors = @([regex]::Matches($headingContent, '(?m)^#{1,6}\s+(.+?)\s*#*\r?$') | ForEach-Object {
                    # GitHub-style anchors for this repository's ordinary Markdown headings.
                    ($_.Groups[1].Value.ToLowerInvariant() -replace '[^\p{L}\p{Nd}_\-\s]', '') -replace '\s', '-'
                })
                if ($anchors -cnotcontains [Uri]::UnescapeDataString($parts[1])) {
                    throw "Broken heading link in $($file.Name): $target"
                }
            }
            $checked++
        }
    }
    Write-Host "Verified $checked local documentation links, including heading targets."
}

function Test-PackageContents {
    param([IO.Compression.ZipArchive]$Archive, [string]$Repository)

    $entries = @($Archive.Entries | ForEach-Object { $_.FullName })
    $required = @('lib/net10.0/Talgha.SlotEngine.dll', 'lib/net10.0/Talgha.SlotEngine.xml',
        'README.md', 'global.json', 'docs/reference-vectors.json', 'docs/math/gin-and-sunrise-exact.json',
        'scripts/analyze-gin-and-sunrise.py', 'samples/TutorialExample.cs')
    $required += @(Get-ChildItem -LiteralPath (Join-Path $Repository 'docs') -Filter '*.md' -File -Recurse |
        ForEach-Object { [IO.Path]::GetRelativePath($Repository, $_.FullName).Replace('\', '/') })
    $required += @('GinAndSunriseGame', 'PaylineGame') |
        ForEach-Object { "samples/$_.json" }
    foreach ($path in $required) {
        if ($entries -cnotcontains $path) { throw "NuGet package is missing $path." }
        if ($Archive.GetEntry($path).Length -eq 0) { throw "NuGet package contains empty $path." }
    }
    $obsolete = @($entries | Where-Object { $_ -match '(^|/)history/|(^|/)(DemoGames|CustomMultiplierExample)\.cs$|(^|/)(CascadingGame|CollectedSymbolsGame|FirstGame|FiveReelGame)\.json$' })
    if ($obsolete.Count -ne 0) { throw "NuGet package contains obsolete files: $($obsolete -join ', ')." }
    if (@($entries | Where-Object { $_ -like 'samples/*.json' }).Count -ne 2) {
        throw 'NuGet package must contain exactly the two current JSON samples.'
    }
    Write-Host 'Verified NuGet package contents: library, XML API documentation, current guides and samples.'
}

function Copy-PackageText {
    param([IO.Compression.ZipArchive]$Archive, [string]$Entry, [string]$Destination)

    $reader = [IO.StreamReader]::new($Archive.GetEntry($Entry).Open())
    try { [IO.File]::WriteAllText($Destination, $reader.ReadToEnd()) }
    finally { $reader.Dispose() }
}

function Test-PackagedExamples {
    param([string]$Repository, [string]$Simulator)

    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $packageVersion = Get-EnginePackageVersion $Repository
    $packagePath = Join-Path $Repository "artifacts/Talgha.SlotEngine.$packageVersion.nupkg"
    $archive = [IO.Compression.ZipFile]::OpenRead($packagePath)
    $temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    $work = [IO.Path]::GetFullPath((Join-Path $temporaryRoot ('Talgha.SlotEngine-verification-' + [Guid]::NewGuid().ToString('N'))))
    try {
        Test-PackageContents $archive $Repository
        $null = New-Item -ItemType Directory -Path $work
        Copy-PackageText $archive 'global.json' (Join-Path $work 'global.json')
        $feed = [Security.SecurityElement]::Escape((Join-Path $Repository 'artifacts'))
        $configPath = Join-Path $work 'NuGet.Config'
        [IO.File]::WriteAllText($configPath, @"
<configuration>
  <packageSources><clear /><add key="verified-package" value="$feed" /></packageSources>
</configuration>
"@)
        $integration = [IO.File]::ReadAllText((Join-Path $Repository 'docs/integration.md'))
        $programs = @(Get-MarkdownCodeBlocks $integration 'csharp')
        if ($programs.Count -ne 2) { throw 'Expected both complete C# programs in integration.md.' }
        for ($index = 0; $index -lt $programs.Count; $index++) {
            $hostPath = Join-Path $work "Host$index"
            $null = New-Item -ItemType Directory -Path $hostPath
            $project = Join-Path $hostPath 'Host.csproj'
            [IO.File]::WriteAllText($project, @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors><NuGetAudit>false</NuGetAudit>
  </PropertyGroup>
  <ItemGroup><PackageReference Include="Talgha.SlotEngine" Version="$packageVersion" /></ItemGroup>
</Project>
"@)
            [IO.File]::WriteAllText((Join-Path $hostPath 'Program.cs'), $programs[$index])
            $runArguments = @('run', '--project', $project, '-c', 'Release', '--no-restore')
            if ($index -eq 0) {
                Copy-PackageText $archive 'samples/TutorialExample.cs' (Join-Path $hostPath 'TutorialExample.cs')
            }
            $samplePath = Join-Path $hostPath 'PaylineGame.json'
            Copy-PackageText $archive 'samples/PaylineGame.json' $samplePath
            $runArguments += @('--', $samplePath)
            # An isolated cache forces NuGet to consume the package just produced.
            $null = Invoke-DotNet @('restore', $project, '--configfile', $configPath, '--packages', (Join-Path $work 'packages'))
            $expected = switch ($index) {
                0 { $TutorialExpectedLines }
                1 { @('Payout: 600', 'Archive and replay verified.') }
                default { @() }
            }
            Invoke-CheckedScenario $runArguments $expected
        }

        $reference = [IO.File]::ReadAllText((Join-Path $Repository 'docs/configuration-reference.md'))
        $completePackages = @(Get-MarkdownCodeBlocks $reference 'json' | Where-Object { $_ -match '"schemaVersion"' })
        if ($completePackages.Count -ne 1) { throw 'Expected one complete JSON package in configuration-reference.md.' }
        $examplePath = Join-Path $work 'DocumentedGame.json'
        [IO.File]::WriteAllText($examplePath, $completePackages[0])
        Invoke-CheckedScenario @($Simulator, 'demo', $examplePath) @(
            'Stake: 100; payout: 600',
            'Replay verified: 1 evaluations; 3 recorded draws.')

        # Exercise default sample lookup independently of the source checkout's cwd.
        Push-Location $work
        try {
            Invoke-CheckedScenario @($Simulator, 'demo') @(
                'Observations: 1',
                'Replay verified: 1 evaluations; 5 recorded draws.')
        }
        finally { Pop-Location }
    }
    finally {
        $archive.Dispose()
        $resolvedWork = [IO.Path]::GetFullPath($work)
        $temporaryPrefix = $temporaryRoot.TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
        if (-not $resolvedWork.StartsWith($temporaryPrefix, [StringComparison]::OrdinalIgnoreCase) -or
            [IO.Path]::GetFileName($resolvedWork) -notmatch '^Talgha\.SlotEngine-verification-[a-f0-9]{32}$') {
            throw "Refusing to clean unexpected verification directory: $resolvedWork"
        }
        if (Test-Path -LiteralPath $resolvedWork) { Remove-Item -LiteralPath $resolvedWork -Recurse -Force }
    }
}
