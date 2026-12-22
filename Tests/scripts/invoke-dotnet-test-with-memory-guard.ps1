<#
Starts `dotnet test` only after the memory guard has sampled native and
dotnet-hosted VSTest processes.
#>

[CmdletBinding()]
param(
    [string] $ProjectPath = 'Tests/ClickIt.Tests.csproj',
    [string] $Configuration = 'Debug',
    [string] $ExapiPackagePath = '',
    [string[]] $AdditionalArgs = @(),
    [string] $ClickItHost = 'PoE1',
    [string] $ExileCore2PackagePath = '',
    [string] $ResultsDirectory = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
. (Join-Path $PSScriptRoot 'host-command-context.ps1')
$context = Resolve-ClickItCommandContext -RepoRoot $repoRoot -ClickItHost $ClickItHost -ExapiPackagePath $ExapiPackagePath -ExileCore2PackagePath $ExileCore2PackagePath
$ProjectPath = Resolve-ClickItFullPath $ProjectPath $repoRoot
if (-not (Test-Path -LiteralPath $ProjectPath -PathType Leaf)) {
    throw "Test project not found: $ProjectPath"
}
$resultsPath = Resolve-ClickItOutputDirectory $ResultsDirectory $context.ResultsPath $context.OtherResultsPath $repoRoot
Assert-ClickItTestArguments $AdditionalArgs $context $ProjectPath
$testArgs = @('-m:1', '-nr:false', '--results-directory', $resultsPath) + $context.MSBuildArgs

$testArgs += $AdditionalArgs
$guardDir = Join-Path $resultsPath 'memory-guard'
New-Item -ItemType Directory -Path $guardDir -Force | Out-Null

$sessionId = [guid]::NewGuid().ToString('N')
$tripPath = Join-Path $guardDir ("trip-$sessionId.json")
$stopPath = Join-Path $guardDir ("stop-$sessionId.signal")
$readyPath = Join-Path $guardDir ("ready-$sessionId.signal")
$guardErrorPath = Join-Path $guardDir ("stderr-$sessionId.log")
$guardScript = Join-Path $PSScriptRoot 'memory-guard.ps1'

$monitor = $null
$testExitCode = 1

try {
    # Start-Process joins ArgumentList into a command line. Quote paths explicitly.
    $monitor = Start-Process powershell -ArgumentList @(
        '-NoProfile',
        '-ExecutionPolicy',
        'Bypass',
        '-File',
        ('"{0}"' -f $guardScript),
        '-RunnerProcessId',
        $PID,
        '-MarkerPath',
        ('"{0}"' -f $tripPath),
        '-StopFilePath',
        ('"{0}"' -f $stopPath),
        '-ReadyFilePath',
        ('"{0}"' -f $readyPath)
    ) -WindowStyle Hidden -RedirectStandardError $guardErrorPath -PassThru

    $startup = [System.Diagnostics.Stopwatch]::StartNew()
    while (-not (Test-Path -LiteralPath $readyPath)) {
        if ($monitor.WaitForExit(50)) {
            throw "Memory guard exited before its first sample (exit $($monitor.ExitCode)). See $guardErrorPath and $tripPath."
        }

        if ($startup.Elapsed.TotalSeconds -ge 60) {
            throw "Memory guard did not report readiness within 60 seconds. See $guardErrorPath."
        }
    }

    if ($monitor.HasExited) {
        throw "Memory guard exited before tests could start (exit $($monitor.ExitCode)). See $guardErrorPath and $tripPath."
    }

    & dotnet test $ProjectPath -c $Configuration @testArgs
    $testExitCode = $LASTEXITCODE
}
finally {
    New-Item -ItemType File -Path $stopPath -Force | Out-Null

    if ($null -ne $monitor) {
        try {
            $null = $monitor.WaitForExit(1500)
            if (-not $monitor.HasExited) {
                Stop-Process -Id $monitor.Id -Force -ErrorAction SilentlyContinue
            }
        }
        catch {
        }
    }

    if ((Test-Path -LiteralPath $guardErrorPath) -and (Get-Item -LiteralPath $guardErrorPath).Length -gt 0) {
        Write-Warning "Memory guard diagnostics: $(Get-Content -LiteralPath $guardErrorPath -Raw)"
    }

    Remove-Item -LiteralPath $readyPath -Force -ErrorAction SilentlyContinue
    if ((Test-Path -LiteralPath $guardErrorPath) -and (Get-Item -LiteralPath $guardErrorPath).Length -eq 0) {
        Remove-Item -LiteralPath $guardErrorPath -Force -ErrorAction SilentlyContinue
    }
}

if (Test-Path $tripPath) {
    $trip = Get-Content $tripPath | ConvertFrom-Json
    Write-Error (
        'Memory guard tripped: {0} ({1} MB limit). Max private={2} MB; max working={3} MB.' -f
        $trip.ThresholdCause,
        $trip.ThresholdMB,
        $trip.MaxCombinedPrivateMB,
        $trip.MaxCombinedWorkingMB) -ErrorAction Continue
    exit 86
}

exit $testExitCode
