$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

class OffsetSyncHttpException : System.Exception {
    [object] $Response

    OffsetSyncHttpException([int] $statusCode) : base("HTTP $statusCode") {
        $this.Response = @{ StatusCode = $statusCode }
    }
}

function Invoke-RestMethod($Uri, $TimeoutSec) {
    if ($scenario.LookupStatus) { throw [OffsetSyncHttpException]::new($scenario.LookupStatus) }
    @{ sha = 'a' * 40 }
}

function Invoke-WebRequest($Uri, [switch] $UseBasicParsing, $TimeoutSec) {
    if ($scenario.DownloadStatus) { throw [OffsetSyncHttpException]::new($scenario.DownloadStatus) }
    @{ Content = 'Malformed offsets' }
}

$scenarios = @(
    @{ LookupStatus = 502; DownloadStatus = 0; Warning = 'HTTP 502'; Error = $null }
    @{ LookupStatus = 0; DownloadStatus = 503; Warning = 'HTTP 503'; Error = $null }
    @{ LookupStatus = 0; DownloadStatus = 504; Warning = 'HTTP 504'; Error = $null }
    @{ LookupStatus = 0; DownloadStatus = 404; Warning = $null; Error = 'HTTP 404' }
    @{ LookupStatus = 0; DownloadStatus = 0; Warning = $null; Error = 'Expected one supported declaration for ExpeditionRouting' }
)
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
} finally {
    Remove-Item -LiteralPath $destination
}
Write-Output 'Expedition offset sync checks passed.'
