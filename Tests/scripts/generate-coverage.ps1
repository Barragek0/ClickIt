<#
Runs the ClickIt tests with XPlat code coverage then produces a report using ReportGenerator.
It also extracts a simple CSV listing of files with the most missing lines.

Usage:
  pwsh -NoProfile -ExecutionPolicy Bypass -File ./Tests/Scripts/generate-coverage.ps1

Outputs:
    - Tests/TestResults/lcov.info
  - Tests/TestResults/coverage.cobertura.xml
  - Tests/TestResults/cov/Summary.xml
    - Tests/TestResults/covstats-xplat/index.html
  - Tests/TestResults/missing-files.csv
    - Tests/TestResults/uncovered-lines.csv
#>

param(
    [string] $configuration = 'Debug',
    [string] $resultsDir = '',
    [int] $topN = 50,
    [string] $ClickItHost = 'PoE1',
    [string] $ExapiPackagePath = '',
    [string] $ExileCore2PackagePath = ''
)

function Get-ReportGeneratorLicense {
    $processValue = [Environment]::GetEnvironmentVariable('REPORTGENERATOR_LICENSE', [EnvironmentVariableTarget]::Process)
    if (-not [string]::IsNullOrWhiteSpace($processValue)) {
        return @{ Value = $processValue; Source = 'process' }
    }

    $userValue = [Environment]::GetEnvironmentVariable('REPORTGENERATOR_LICENSE', [EnvironmentVariableTarget]::User)
    if (-not [string]::IsNullOrWhiteSpace($userValue)) {
        return @{ Value = $userValue; Source = 'user' }
    }

    $machineValue = [Environment]::GetEnvironmentVariable('REPORTGENERATOR_LICENSE', [EnvironmentVariableTarget]::Machine)
    if (-not [string]::IsNullOrWhiteSpace($machineValue)) {
        return @{ Value = $machineValue; Source = 'machine' }
    }

    return $null
}

function Resolve-RepoRelativeCoveragePath {
    param(
        [string] $Path,
        [string] $RepoRoot
    )

    if ([string]::IsNullOrWhiteSpace($Path)) {
        return $Path
    }

    try {
        $fullPath = [System.IO.Path]::GetFullPath($Path)
        $fullRepoRoot = [System.IO.Path]::GetFullPath($RepoRoot)
        $normalizedRepoRoot = $fullRepoRoot.TrimEnd([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar)
        $repoPrefix = $normalizedRepoRoot + [System.IO.Path]::DirectorySeparatorChar

        if ($fullPath.StartsWith($repoPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
            return $fullPath.Substring($repoPrefix.Length)
        }

        return $fullPath
    }
    catch {
        return $Path
    }
}

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
. (Join-Path $PSScriptRoot 'host-command-context.ps1')
$context = Resolve-ClickItCommandContext -RepoRoot $repoRoot -ClickItHost $ClickItHost -ExapiPackagePath $ExapiPackagePath -ExileCore2PackagePath $ExileCore2PackagePath
$resultsPath = Resolve-ClickItOutputDirectory $resultsDir $context.ResultsPath $context.OtherResultsPath $repoRoot
$testProject = Join-Path $repoRoot 'Tests/ClickIt.Tests.csproj'
$runSettings = Join-Path $repoRoot 'runsettings.xml'
$guardedTest = @{
    ProjectPath = $testProject
    Configuration = $configuration
    ClickItHost = $context.Host
    ExapiPackagePath = $context.ExapiPackagePath
    ExileCore2PackagePath = $context.ExileCore2PackagePath
}

Write-Host "Running $($context.Host) tests and collecting XPlat coverage (configuration=$configuration)"

function Invoke-CoverageTool {
    param([string[]] $Arguments)

    Push-Location $repoRoot
    try { & dotnet @Arguments }
    finally { Pop-Location }
}

Invoke-CoverageTool @('tool', 'restore')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if (-not (Test-Path -LiteralPath $resultsPath)) {
    New-Item -ItemType Directory -Path $resultsPath -Force | Out-Null
}

$resultsPath = (Resolve-Path -LiteralPath $resultsPath).Path
$xplatResultsDir = Join-Path $resultsPath ('coverage-xplat-' + [guid]::NewGuid().ToString('N'))
$canonicalLcovPath = Join-Path $resultsPath 'lcov.info'
if (Test-Path -LiteralPath $canonicalLcovPath) {
    if (-not (Test-Path -LiteralPath $canonicalLcovPath -PathType Leaf)) {
        throw "Expected an LCOV file, not a directory: $canonicalLcovPath"
    }
    Remove-Item -LiteralPath $canonicalLcovPath -Force
}

$xplatArgs = @('--collect:XPlat Code Coverage', '--settings', $runSettings, '/p:CollectCoverage=false')
& (Join-Path $PSScriptRoot 'invoke-dotnet-test-with-memory-guard.ps1') @guardedTest -ResultsDirectory $xplatResultsDir -AdditionalArgs $xplatArgs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$lcovBuildArgs = @('/p:CollectCoverage=true', '/p:CoverletOutputFormat=lcov', "/p:CoverletOutput=$canonicalLcovPath", '/p:BuildProjectReferences=false', '--no-build')
& (Join-Path $PSScriptRoot 'invoke-dotnet-test-with-memory-guard.ps1') @guardedTest -ResultsDirectory $resultsPath -AdditionalArgs $lcovBuildArgs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$coverageFiles = Get-ChildItem -LiteralPath $xplatResultsDir -Recurse -Filter "coverage.cobertura.xml" -ErrorAction SilentlyContinue
if (-not $coverageFiles) { Write-Error "No coverage.cobertura.xml files found in $xplatResultsDir"; exit 1 }

$coverageFiles = $coverageFiles | Sort-Object LastWriteTime -Descending
$chosen = $coverageFiles | Select-Object -First 1
if (-not $chosen) { Write-Error "No cobertura coverage file found to parse"; exit 1 }

if (-not (Test-Path -LiteralPath $canonicalLcovPath -PathType Leaf)) {
    throw "The current test run did not generate $canonicalLcovPath; do not reuse an older LCOV file."
}

$canonicalCoveragePath = Join-Path $resultsPath 'coverage.cobertura.xml'
if ($chosen.FullName -ne (Resolve-Path $canonicalCoveragePath -ErrorAction SilentlyContinue | ForEach-Object { $_.Path })) {
    Copy-Item -LiteralPath $chosen.FullName -Destination $canonicalCoveragePath -Force
}

$summaryTargetDir = Join-Path $resultsPath 'cov'
$htmlTargetDir = Join-Path $resultsPath 'covstats-xplat'
if (-not (Test-Path $summaryTargetDir)) { New-Item -ItemType Directory -Path $summaryTargetDir -Force | Out-Null }
if (Test-Path -LiteralPath $htmlTargetDir) {
    $resolvedHtmlPath = (Resolve-Path -LiteralPath $htmlTargetDir).Path
    if ($resolvedHtmlPath -ne [IO.Path]::GetFullPath((Join-Path $resultsPath 'covstats-xplat')) -or
        ((Get-Item -LiteralPath $resolvedHtmlPath).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Unexpected coverage HTML output directory: $resolvedHtmlPath"
    }
    Remove-Item -LiteralPath $resolvedHtmlPath -Recurse -Force
}
New-Item -ItemType Directory -Path $htmlTargetDir -Force | Out-Null

Write-Host "Generating summary report using ReportGenerator into $summaryTargetDir"
$coverageList = $chosen.FullName
if (-not $coverageList) { Write-Error "No coverage files found to pass to ReportGenerator"; exit 1 }

$reportGeneratorLicense = Get-ReportGeneratorLicense
$licenseArg = $null
if ($null -ne $reportGeneratorLicense) {
    Write-Host "Using ReportGenerator license from $($reportGeneratorLicense.Source) environment scope"
    $licenseArg = "-license:$($reportGeneratorLicense.Value)"
}
else {
    Write-Warning "REPORTGENERATOR_LICENSE was not found in process, user, or machine environment scope. Premium metrics such as method coverage may be unavailable."
}

$summaryReportArgs = @(
    "-reports:$coverageList",
    "-targetdir:$summaryTargetDir",
    '-reporttypes:XmlSummary'
)
if ($null -ne $licenseArg) {
    $summaryReportArgs += $licenseArg
}

Invoke-CoverageTool (@('tool', 'run', 'reportgenerator', '--') + $summaryReportArgs)
if ($LASTEXITCODE -ne 0) { Write-Error "reportgenerator failed while generating XML summary"; exit $LASTEXITCODE }

Write-Host "Generating HTML report using ReportGenerator into $htmlTargetDir"
$htmlReportArgs = @(
    "-reports:$coverageList",
    "-targetdir:$htmlTargetDir",
    '-reporttypes:Html'
)
if ($null -ne $licenseArg) {
    $htmlReportArgs += $licenseArg
}

Invoke-CoverageTool (@('tool', 'run', 'reportgenerator', '--') + $htmlReportArgs)
if ($LASTEXITCODE -ne 0) { Write-Error "reportgenerator failed"; exit $LASTEXITCODE }

$summaryPath = Join-Path $summaryTargetDir 'Summary.xml'
if (-not (Test-Path $summaryPath)) { Write-Error "Summary.xml not found at $summaryPath"; exit 1 }

$htmlIndexPath = Join-Path $htmlTargetDir 'index.html'
if (-not (Test-Path $htmlIndexPath)) { Write-Error "index.html not found at $htmlIndexPath"; exit 1 }

$uncoveredLinesPath = Join-Path $resultsPath 'uncovered-lines.csv'

Write-Host "Extracting uncovered LCOV lines to $uncoveredLinesPath"

$uncoveredLines = [System.Collections.Generic.List[object]]::new()
$currentSourceFile = $null

foreach ($rawLine in Get-Content $canonicalLcovPath) {
    if ($rawLine.StartsWith('SF:')) {
        $currentSourceFile = $rawLine.Substring(3)
        continue
    }

    if ($rawLine -eq 'end_of_record') {
        $currentSourceFile = $null
        continue
    }

    if (-not $rawLine.StartsWith('DA:') -or [string]::IsNullOrWhiteSpace($currentSourceFile)) {
        continue
    }

    $parts = $rawLine.Substring(3).Split(',')
    if ($parts.Count -lt 2) {
        continue
    }

    $lineNumber = 0
    $hitCount = 0
    if (-not [int]::TryParse($parts[0], [ref]$lineNumber)) {
        continue
    }

    if (-not [int]::TryParse($parts[1], [ref]$hitCount)) {
        continue
    }

    if ($hitCount -ne 0) {
        continue
    }

    $uncoveredLines.Add([PSCustomObject]@{
            Owner    = 'coverage'
            Severity = 'Information'
            Message  = '[code-coverage] line not covered'
            File     = Resolve-RepoRelativeCoveragePath -Path $currentSourceFile -RepoRoot $repoRoot
            Line     = $lineNumber
        }) | Out-Null
}

$uncoveredLines |
Sort-Object -Property File, Line |
Export-Csv -NoTypeInformation -Path $uncoveredLinesPath -Force

Write-Host "Extracting top $topN files by missing lines to missing-files.csv"


# Parse cobertura files produced by dotnet/xplat collector and compute per-file missing line counts
$stats = @{}
Write-Host "Parsing coverage file: $($chosen.FullName)"
foreach ($f in @($chosen)) {
    try {
        [xml]$c = Get-Content $f.FullName
    }
    catch {
        Write-Warning "Failed reading $($f.FullName): $_"
        continue
    }

    $classNodes = @($c.SelectNodes('//class[@filename]'))
    if (-not $classNodes -or $classNodes.Count -eq 0) { continue }

    foreach ($cl in $classNodes) {
        $filePathAttr = $cl.GetAttribute('filename')
        if (-not $filePathAttr) { continue }

        $lines = @($cl.SelectNodes('./lines/line'))
        $totalLines = @($lines).Count
        $missing = @($lines | Where-Object { $_.GetAttribute('hits') -eq '0' }).Count

        if ($stats.ContainsKey($filePathAttr)) {
            $stats[$filePathAttr].Total += $totalLines
            $stats[$filePathAttr].Missing += $missing
        }
        else {
            $stats[$filePathAttr] = [PSCustomObject]@{ File = $filePathAttr; Total = $totalLines; Missing = $missing }
        }
    }
}

$out = $stats.GetEnumerator() | ForEach-Object {
    $o = $_.Value
    [PSCustomObject]@{ File = $o.File; MissingLines = $o.Missing; TotalLines = $o.Total; MissingPct = [math]::Round((($o.Missing / [double]$o.Total) * 100), 2) }
}

$csvPath = Join-Path $resultsPath 'missing-files.csv'
$out | Sort-Object -Property MissingLines -Descending | Select-Object -First $topN | Export-Csv -NoTypeInformation -Path $csvPath -Force

Write-Host "Generated: $canonicalLcovPath, $summaryPath, $htmlIndexPath, $csvPath, and $uncoveredLinesPath"

# Optionally, output the top results to console
$out | Sort-Object -Property MissingLines -Descending | Select-Object -First 10 | Format-Table -AutoSize

Write-Host "Done."
