[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $BundlePath,
    [Parameter(Mandatory)] [string] $OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not $env:CLICKIT_POE2_REFERENCE_KEY) { throw 'The CLICKIT_POE2_REFERENCE_KEY secret is required.' }
try { $key = [Convert]::FromBase64String($env:CLICKIT_POE2_REFERENCE_KEY) }
catch { throw 'The host reference key is not valid Base64.' }
if ($key.Length -ne 64) { throw 'The host reference key must contain 64 bytes.' }
$data = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $BundlePath).Path)
if ($data.Length -lt 64) { throw 'The host reference bundle is invalid.' }
$iv = $data[0..15]
$tag = $data[16..47]
$ciphertext = $data[48..($data.Length - 1)]
$authenticationKey = $key[32..63]
$hmac = [Security.Cryptography.HMACSHA256]::new($authenticationKey)
try { $expected = $hmac.ComputeHash($iv + $ciphertext) } finally { $hmac.Dispose() }
$difference = 0
for ($i = 0; $i -lt $tag.Length; $i++) { $difference = $difference -bor ($tag[$i] -bxor $expected[$i]) }
if ($difference -ne 0) { throw 'Host reference bundle authentication failed.' }
$aes = [Security.Cryptography.Aes]::Create()
try {
    $aes.Key = $key[0..31]
    $aes.IV = $iv
    $decryptor = $aes.CreateDecryptor()
    try { $archive = $decryptor.TransformFinalBlock($ciphertext, 0, $ciphertext.Length) } finally { $decryptor.Dispose() }
} finally { $aes.Dispose() }
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
$stream = [IO.MemoryStream]::new($archive, $false)
try {
    $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Read)
    try {
        New-Item -ItemType Directory -Force -Path $OutputPath | Out-Null
        foreach ($entry in $zip.Entries) {
            if ($entry.FullName -ne $entry.Name -or $entry.Name -notmatch '^[A-Za-z0-9.]+\.dll$') { throw 'Unexpected file in host reference bundle.' }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $OutputPath $entry.Name), $true)
        }
    } finally { $zip.Dispose() }
} finally { $stream.Dispose() }
