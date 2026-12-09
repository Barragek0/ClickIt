[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$fixtureRoot = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) "clickit-release-archive-contract-$([guid]::NewGuid().ToString('N'))"))
$repoPrefix = $root.Path.TrimEnd('\', '/') + '\'
if ($fixtureRoot.StartsWith($repoPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Archive fixtures must be outside the repository.'
}
$paths = @{}
$hashes = @{}

try {
    # Inert managed fixtures only. These are not product DLLs or release candidates.
    foreach ($hostName in @('PoE1', 'PoE2')) {
        $folder = Join-Path $fixtureRoot $hostName
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
        $path = Join-Path $folder 'ClickIt.dll'
        Add-Type -TypeDefinition "public sealed class InertPackageFixture$hostName { }" -OutputAssembly $path
        $artifact = Join-Path $folder "ClickIt-$hostName.dll"
        Copy-Item -LiteralPath $path -Destination $artifact
        $paths[$hostName] = $artifact
        $hashes[$hostName] = (Get-FileHash -LiteralPath $artifact -Algorithm SHA256).Hash
    }

    $packager = Join-Path $PSScriptRoot 'new-release-archives.ps1'
    $output = Join-Path $fixtureRoot 'archives'
    & $packager -PoE1Dll $paths.PoE1 -PoE2Dll $paths.PoE2 -PoE1Sha256 $hashes.PoE1 -PoE2Sha256 $hashes.PoE2 -OutputDirectory $output

    if (@(Get-ChildItem -LiteralPath $output -File).Count -ne 2) {
        throw 'Expected exactly two archives.'
    }

    function Assert-Rejected([string] $first, [string] $second, [string] $secondHash, [string] $expected) {
        $failureOutput = Join-Path $fixtureRoot "rejected-$([guid]::NewGuid().ToString('N'))"
        try {
            & $packager -PoE1Dll $first -PoE2Dll $second -PoE1Sha256 $hashes.PoE1 -PoE2Sha256 $secondHash -OutputDirectory $failureOutput
            throw 'Unexpected packaging success.'
        }
        catch {
            if ($_.Exception.Message -notlike "*$expected*") { throw }
            if (Test-Path -LiteralPath $failureOutput) { throw 'Rejected inputs created staging output.' }
            Write-Output "Verified rejection: $expected"
        }
    }

    Assert-Rejected $paths.PoE1 $paths.PoE1 $hashes.PoE1 'must be different DLLs'
    Assert-Rejected $paths.PoE2 $paths.PoE1 $hashes.PoE2 'Invalid ClickIt assembly'
    Assert-Rejected $paths.PoE1 $paths.PoE2 ('0' * 64) 'Artifact hash mismatch'
    Write-Output 'Inert release archive contract checks passed. No production artifacts qualified.'
}
finally {
    if (Test-Path -LiteralPath $fixtureRoot) {
        $resolved = (Resolve-Path -LiteralPath $fixtureRoot).Path
        if ($resolved -ne $fixtureRoot -or ((Get-Item -LiteralPath $resolved).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Unexpected archive fixture directory.'
        }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
