<#
Packages an already-qualified pair of DLLs. This script does not build, qualify,
tag, upload or publish a release. The caller must supply each qualification
job's artifact and its recorded SHA-256.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $PoE1Dll,
    [Parameter(Mandatory)] [string] $PoE2Dll,
    [Parameter(Mandatory)] [ValidatePattern('^[0-9a-fA-F]{64}$')] [string] $PoE1Sha256,
    [Parameter(Mandatory)] [ValidatePattern('^[0-9a-fA-F]{64}$')] [string] $PoE2Sha256,
    [Parameter(Mandatory)] [string] $OutputDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression

$inputs = @(
    @{ Host = 'PoE1'; Path = $PoE1Dll; Hash = $PoE1Sha256 },
    @{ Host = 'PoE2'; Path = $PoE2Dll; Hash = $PoE2Sha256 }
)
if ($PoE1Sha256 -eq $PoE2Sha256) {
    throw 'The host artifacts must be different DLLs.'
}

foreach ($inputFile in $inputs) {
    $path = (Resolve-Path -LiteralPath $inputFile.Path).Path
    $artifactName = "ClickIt-$($inputFile.Host).dll"
    if ([IO.Path]::GetFileName($path) -cne $artifactName -or
        [Reflection.AssemblyName]::GetAssemblyName($path).Name -cne 'ClickIt') {
        throw "Invalid ClickIt assembly for $($inputFile.Host)."
    }
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $inputFile.Hash) {
        throw "Artifact hash mismatch for $($inputFile.Host)."
    }
    $inputFile.Path = $path
}

# Use an empty staging directory so an earlier run cannot supply a missing artifact.
$destination = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $destination) {
    throw "Output directory already exists: $destination"
}
New-Item -ItemType Directory -Path $destination | Out-Null

foreach ($inputFile in $inputs) {
    $archivePath = Join-Path $destination "ClickIt-$($inputFile.Host).zip"
    $archive = [IO.Compression.ZipFile]::Open($archivePath, [IO.Compression.ZipArchiveMode]::Create)
    try {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $inputFile.Path, "ClickIt-$($inputFile.Host).dll")
    }
    finally {
        $archive.Dispose()
    }

    $archive = [IO.Compression.ZipFile]::OpenRead($archivePath)
    try {
        if ($archive.Entries.Count -ne 1 -or $archive.Entries[0].FullName -cne "ClickIt-$($inputFile.Host).dll") {
            throw "Invalid archive contents: $archivePath"
        }
        $stream = $archive.Entries[0].Open()
        $sha = [Security.Cryptography.SHA256]::Create()
        try {
            $actualHash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '')
            if ($actualHash -ne $inputFile.Hash) {
                throw "Archived DLL hash mismatch: $archivePath"
            }
        }
        finally {
            $stream.Dispose()
            $sha.Dispose()
        }
    }
    finally {
        $archive.Dispose()
    }
    Write-Output "$archivePath : verified ClickIt-$($inputFile.Host).dll SHA256 $($inputFile.Hash)"
}
