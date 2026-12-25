$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

class OffsetSyncHttpException : System.Exception {
    [object] $Response

    OffsetSyncHttpException([int] $statusCode) : base("HTTP $statusCode") {
        $this.Response = @{ StatusCode = $statusCode }
    }
}

$revision = 'a' * 40
$mainRef = "$revision`trefs/heads/main"

function git {
    if (($args -join ' ') -ne '-c http.lowSpeedLimit=1 -c http.lowSpeedTime=30 ls-remote --exit-code https://github.com/bnc-anonymous/AutoExpedition.git refs/heads/main') {
        throw 'Expected a Git lookup for the public AutoExpedition main ref.'
    }
    $global:LASTEXITCODE = $scenario.RefExit
    $scenario.Ref
}

function Invoke-WebRequest($Uri, [switch] $UseBasicParsing, $TimeoutSec) {
    if ($Uri -cne "https://raw.githubusercontent.com/bnc-anonymous/AutoExpedition/$revision/Offsets.cs") {
        throw 'Expected the upstream offsets download to use the resolved commit.'
    }
    if ($scenario.DownloadStatus) { throw [OffsetSyncHttpException]::new($scenario.DownloadStatus) }
    @{ Content = $upstream }
}

$scenarios = @(
    @{ RefExit = 128; Ref = 'The requested URL returned error: 502'; DownloadStatus = 0; Warning = 'HTTP 502'; Error = $null }
    @{ RefExit = 2; Ref = ''; DownloadStatus = 0; Warning = $null; Error = 'Could not resolve AutoExpedition main' }
    @{ RefExit = 0; Ref = 'invalid'; DownloadStatus = 0; Warning = $null; Error = 'invalid main ref' }
    @{ RefExit = 0; Ref = "$revision`trefs/tags/main"; DownloadStatus = 0; Warning = $null; Error = 'invalid main ref' }
    @{ RefExit = 0; Ref = $mainRef; DownloadStatus = 503; Warning = 'HTTP 503'; Error = $null }
    @{ RefExit = 0; Ref = $mainRef; DownloadStatus = 504; Warning = 'HTTP 504'; Error = $null }
    @{ RefExit = 0; Ref = $mainRef; DownloadStatus = 404; Warning = $null; Error = 'HTTP 404' }
    @{ RefExit = 0; Ref = $mainRef; DownloadStatus = 0; Warning = $null; Error = 'Expected one supported declaration for ExpeditionRouting' }
)
$upstream = 'Malformed offsets'
$destination = [IO.Path]::GetTempFileName()
try {
    foreach ($scenario in $scenarios) {
        $failure = $null
        $output = $null
        try {
            $output = & "$PSScriptRoot/sync-expedition-offsets.ps1" -Destination $destination 3>&1
        } catch {
            $failure = $_.Exception.Message
        }

        if ($scenario.Error) {
            if ($failure -notlike "*$($scenario.Error)*") { throw "Expected $($scenario.Error), got '$failure'." }
        } elseif ($failure -or $output -isnot [System.Management.Automation.WarningRecord] -or
            $output.Message -notlike "*$($scenario.Warning)*") {
            throw "Expected a warning for $($scenario.Warning), got output '$output' and error '$failure'."
        }

        if ((Get-Item -LiteralPath $destination).Length -ne 0) {
            throw 'A skipped or failed offset sync modified its destination.'
        }
    }

    $local = Get-Content -LiteralPath "$PSScriptRoot/../../Features/Pricing/ExpeditionOffsets.PoE2.cs" -Raw
    $upstream = $local -creplace 'internal const', 'public const'
    $indexCols = [Convert]::ToInt32([regex]::Match($local, 'NumTileIndexCols = 0x([0-9A-F]+);').Groups[1].Value, 16)
    $volumeWide = [Convert]::ToInt32([regex]::Match($local, 'VolumeWide = 0x([0-9A-F]+);').Groups[1].Value, 16)
    $placedX = [Convert]::ToInt32([regex]::Match($local, 'PlacedX = 0x([0-9A-F]+);').Groups[1].Value, 16)
    $upstream += "`npublic const int NumTileIndexRows = 0x$('{0:X}' -f ($indexCols + 8));"
    $upstream += "`npublic const int TileArray = 0x$('{0:X}' -f ($indexCols + 16));"
    $upstream += "`npublic const int VolumeHigh = 0x$('{0:X}' -f ($volumeWide + 4));"
    $upstream += "`npublic const int VolumeTag = 0x$('{0:X}' -f ($volumeWide + 8));"
    $upstream += "`npublic const int PlacedY = 0x$('{0:X}' -f ($placedX + 4));`n"

    [IO.File]::WriteAllText($destination, $local)
    $hashBefore = (Get-FileHash -LiteralPath $destination).Hash
    $scenario = @{ RefExit = 0; Ref = $mainRef; DownloadStatus = 0 }
    $output = & "$PSScriptRoot/sync-expedition-offsets.ps1" -Destination $destination
    if ('Expedition offsets are current.' -notin $output -or (Get-FileHash -LiteralPath $destination).Hash -cne $hashBefore) {
        throw 'Matching upstream values should leave the destination unchanged.'
    }

    $routing = [Convert]::ToInt32([regex]::Match($local, 'ExpeditionRouting = 0x([0-9A-F]+);').Groups[1].Value, 16)
    $changedRouting = 'ExpeditionRouting = 0x{0:X};' -f ($routing + 8)
    $upstream = $upstream -creplace 'ExpeditionRouting = 0x[0-9A-F]+;', $changedRouting
    & "$PSScriptRoot/sync-expedition-offsets.ps1" -Destination $destination | Out-Null
    $expected = ($local -creplace 'ExpeditionRouting = 0x[0-9A-F]+;', $changedRouting) -replace '\r\n', "`n"
    if ((Get-Content -LiteralPath $destination -Raw) -cne $expected) {
        throw 'A changed upstream offset should update only the corresponding constant.'
    }

    $output = & "$PSScriptRoot/sync-expedition-offsets.ps1" -Destination $destination
    if ('Expedition offsets are current.' -notin $output) { throw 'Applying the same upstream offsets twice must be a no-op.' }
} finally {
    Remove-Item -LiteralPath $destination
}
Write-Output 'Expedition offset sync checks passed.'
