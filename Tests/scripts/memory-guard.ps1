<#
Runs as a hidden sidecar monitor for the guarded runner's native and dotnet-hosted test processes.
Signals readiness after the first successful memory sample.

Usage:
    Started by invoke-dotnet-test-with-memory-guard.ps1.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateRange(1, 2147483647)]
    [int] $RunnerProcessId,
    [string] $MarkerPath = '',
    [string] $StopFilePath = '',
    [string] $ReadyFilePath = '',
    [int] $ThresholdMB = 0,
    [int] $PollIntervalMs = 200
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($ThresholdMB -le 0) {
    $parsedThreshold = 0
    if ([int]::TryParse($env:CLICKIT_TEST_MEMORY_THRESHOLD_MB, [ref]$parsedThreshold) -and $parsedThreshold -gt 0) {
        $ThresholdMB = $parsedThreshold
    }
    else {
        $ThresholdMB = 2048
    }
}

if ($PollIntervalMs -lt 50) {
    throw 'PollIntervalMs must be at least 50ms.'
}

$thresholdBytes = [int64]$ThresholdMB * 1MB
$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$artifactsDir = Join-Path $repoRoot 'Tests\TestResults\memory-guard'
New-Item -ItemType Directory -Path $artifactsDir -Force | Out-Null

if ([string]::IsNullOrWhiteSpace($MarkerPath)) {
    $MarkerPath = Join-Path $artifactsDir 'trip.json'
}

if ([string]::IsNullOrWhiteSpace($StopFilePath)) {
    $StopFilePath = Join-Path $artifactsDir 'stop.signal'
}

function Resolve-FullPath([string] $path) {
    if ([System.IO.Path]::IsPathRooted($path)) {
        return $path
    }

    return Join-Path $repoRoot $path
}

$MarkerPath = Resolve-FullPath $MarkerPath
$StopFilePath = Resolve-FullPath $StopFilePath

$markerDirectory = Split-Path $MarkerPath -Parent
$stopDirectory = Split-Path $StopFilePath -Parent
if (-not [string]::IsNullOrWhiteSpace($markerDirectory)) {
    New-Item -ItemType Directory -Path $markerDirectory -Force | Out-Null
}
if (-not [string]::IsNullOrWhiteSpace($stopDirectory)) {
    New-Item -ItemType Directory -Path $stopDirectory -Force | Out-Null
}

Remove-Item $MarkerPath, $StopFilePath -Force -ErrorAction SilentlyContinue

# Take one native process snapshot per sample. WMI can hang before the guard reports readiness.
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

public static class ClickItTestProcesses
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Entry
    {
        public uint Size, Usage, Id;
        public UIntPtr HeapId;
        public uint ModuleId, Threads, ParentId;
        public int Priority;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string Name;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint processId);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool Process32First(SafeFileHandle snapshot, ref Entry entry);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool Process32Next(SafeFileHandle snapshot, ref Entry entry);

    public static int[] Read(int runnerId)
    {
        var entries = new Dictionary<uint, Entry>();
        using (var snapshot = CreateToolhelp32Snapshot(2, 0))
        {
            var entry = new Entry { Size = (uint)Marshal.SizeOf(typeof(Entry)) };
            if (snapshot.IsInvalid || !Process32First(snapshot, ref entry))
                throw new Win32Exception();
            do { entries[entry.Id] = entry; }
            while (Process32Next(snapshot, ref entry));
            if (Marshal.GetLastWin32Error() != 18)
                throw new Win32Exception();
        }

        var found = new List<int>();
        foreach (var entry in entries.Values)
        {
            if (!entry.Name.Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase)
                && !entry.Name.StartsWith("testhost", StringComparison.OrdinalIgnoreCase))
                continue;
            var parent = entry;
            for (int depth = 0; depth < entries.Count && parent.ParentId != 0; depth++)
            {
                if (parent.ParentId == runnerId)
                {
                    found.Add((int)entry.Id);
                    break;
                }
                if (!entries.TryGetValue(parent.ParentId, out parent))
                    break;
            }
        }
        return found.ToArray();
    }
}
'@

$maxPrivateBytes = 0L
$maxWorkingBytes = 0L
$tripWritten = $false
$firstSample = $true

while (-not (Test-Path -LiteralPath $StopFilePath)) {
    $testHostIds = [ClickItTestProcesses]::Read($RunnerProcessId)
    $testHosts = @(if ($testHostIds.Length -gt 0) { Get-Process -Id $testHostIds -ErrorAction SilentlyContinue })
    $combinedPrivateBytes = 0L
    $combinedWorkingBytes = 0L

    if ($testHosts.Length -gt 0) {
        $privateStats = $testHosts | Measure-Object -Property PrivateMemorySize64 -Sum
        $workingStats = $testHosts | Measure-Object -Property WorkingSet64 -Sum

        if ($null -ne $privateStats -and $null -ne $privateStats.Sum) {
            $combinedPrivateBytes = [long]$privateStats.Sum
        }

        if ($null -ne $workingStats -and $null -ne $workingStats.Sum) {
            $combinedWorkingBytes = [long]$workingStats.Sum
        }
    }

    if ($null -eq $combinedPrivateBytes) {
        $combinedPrivateBytes = 0L
    }

    if ($null -eq $combinedWorkingBytes) {
        $combinedWorkingBytes = 0L
    }

    if ($combinedPrivateBytes -gt $maxPrivateBytes) {
        $maxPrivateBytes = $combinedPrivateBytes
    }

    if ($combinedWorkingBytes -gt $maxWorkingBytes) {
        $maxWorkingBytes = $combinedWorkingBytes
    }

    if ($combinedPrivateBytes -gt $thresholdBytes -or $combinedWorkingBytes -gt $thresholdBytes) {
        $thresholdCause = if ($combinedPrivateBytes -gt $thresholdBytes) {
            'combined private memory exceeded threshold'
        }
        else {
            'combined working set exceeded threshold'
        }

        $offenderSummaries = @($testHosts | Sort-Object PrivateMemorySize64 -Descending | ForEach-Object {
                [PSCustomObject]@{
                    ProcessName     = $_.ProcessName
                    Id              = $_.Id
                    PrivateMemoryMB = [math]::Round(($_.PrivateMemorySize64 / 1MB), 1)
                    WorkingSetMB    = [math]::Round(($_.WorkingSet64 / 1MB), 1)
                }
            })

        $payload = [PSCustomObject]@{
            ThresholdMB          = $ThresholdMB
            ThresholdCause       = $thresholdCause
            MaxCombinedPrivateMB = [math]::Round(($maxPrivateBytes / 1MB), 1)
            MaxCombinedWorkingMB = [math]::Round(($maxWorkingBytes / 1MB), 1)
            TriggeredAtUtc       = [DateTime]::UtcNow.ToString('o')
            Offenders            = $offenderSummaries
        }

        $payload | ConvertTo-Json -Depth 5 | Set-Content -Path $MarkerPath -Encoding UTF8
        $tripWritten = $true

        foreach ($testHost in @($testHosts | Sort-Object PrivateMemorySize64 -Descending)) {
            try {
                Stop-Process -InputObject $testHost -Force -ErrorAction SilentlyContinue
            }
            catch {
            }
        }

        break
    }

    if ($firstSample) {
        if (-not [string]::IsNullOrWhiteSpace($ReadyFilePath)) {
            New-Item -ItemType File -Path (Resolve-FullPath $ReadyFilePath) -Force | Out-Null
        }
        $firstSample = $false
    }

    Start-Sleep -Milliseconds $PollIntervalMs
}

if ($tripWritten) {
    exit 86
}

exit 0
