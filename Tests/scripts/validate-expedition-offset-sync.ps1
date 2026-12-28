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

# Execute the actual publish step with simulated Git and GitHub commands.
$workflow = Get-Content -LiteralPath "$PSScriptRoot/../../.github/workflows/sync-expedition-offsets.yml" -Raw
$publish = [regex]::Match($workflow, '(?ms)^      - name: Open pull request for validated offsets\r?\n.*?^        run: \|\r?\n(?<body>(?:^ {10}[^\r\n]*\r?\n|^\r?\n)+)')
if (!$publish.Success) { throw 'Unable to locate the offset pull request step.' }
$stepPath = Join-Path ([IO.Path]::GetTempPath()) "offset-proposal-$([guid]::NewGuid()).ps1"
$savedEnv = @{}
foreach ($name in 'GITHUB_REPOSITORY', 'GITHUB_SHA', 'TARGET_BRANCH', 'VALIDATED_HASH') {
    $savedEnv[$name] = [Environment]::GetEnvironmentVariable($name)
}
try {
    [IO.File]::WriteAllText($stepPath, ($publish.Groups['body'].Value -replace '(?m)^ {10}', ''))
    & {
        $env:GITHUB_REPOSITORY = 'test/ClickIt'
        $env:GITHUB_SHA = 'b' * 40
        $env:TARGET_BRANCH = 'main'
        $env:VALIDATED_HASH = 'C' * 64
        $branch = "automation/expedition-offsets-$($env:VALIDATED_HASH.ToLowerInvariant())"
        $offsetPath = 'Features/Pricing/ExpeditionOffsets.PoE2.cs'
        $blob = 'd' * 40
        $tip = 'e' * 40
        function Get-FileHash { @{ Hash = $(if ($scenario['BadHash']) { 'invalid' } else { $env:VALIDATED_HASH }) } }
        function Copy-Item { }
        function git {
            $global:LASTEXITCODE = 0
            switch ($args[0]) {
                'ls-remote' {
                    if ($args[-1] -ceq 'refs/heads/main') {
                        "$($scenario.Base)`trefs/heads/main"
                    } elseif ($args[-1] -ceq "refs/heads/$branch") {
                        if ($scenario['Retry']) { "$tip`trefs/heads/$branch" }
                    } else { throw "Unexpected ref lookup: $args" }
                }
                'add' { if ($args[-1] -cne $offsetPath) { throw "Unexpected staged path: $args" } }
                'rev-parse' { $blob }
                '-c' { if ($args[-3] -cne 'commit') { throw "Unexpected command: $args" } }
                'push' {
                    if (($args -join ' ') -cne "push origin HEAD:refs/heads/$branch") {
                        throw "Offset updates must only push to the proposal branch: $args"
                    }
                    $record.Add('push')
                }
                default { throw "Unexpected git command: $args" }
            }
        }
        function gh {
            $global:LASTEXITCODE = 0
            if ($args[0] -eq 'api') {
                if ($args[1] -cne "repos/$env:GITHUB_REPOSITORY/compare/$env:GITHUB_SHA...${tip}") { throw "Unexpected compare request: $args" }
                if ($scenario['BadBranch']) { "$offsetPath`t$tip" } else { "$offsetPath`t$blob" }
            } elseif ($args[0] -eq 'pr' -and $args[1] -in 'list', 'create') {
                if ($args[5] -cne 'main' -or $args[7] -cne $branch) { throw "Unexpected PR refs: $args" }
                if ($args[1] -eq 'create') { $record.Add('create') }
                elseif ($scenario['Exists']) { 'Existing pull request' }
            } else { throw "Unexpected GitHub command: $args" }
        }
        foreach ($scenario in @(
            @{ Base = $env:GITHUB_SHA; Expected = 'push,create' }
            @{ Base = $env:GITHUB_SHA; Exists = $true; Expected = '' }
            @{ Base = $env:GITHUB_SHA; Retry = $true; Expected = 'create' }
            @{ Base = 'f' * 40; Expected = '' }
            @{ Base = $env:GITHUB_SHA; BadHash = $true; Expected = ''; Error = 'downloaded Expedition offsets differ' }
            @{ Base = $env:GITHUB_SHA; Retry = $true; BadBranch = $true; Expected = ''; Error = 'existing offset proposal branch differs' }
        )) {
            $record = [System.Collections.Generic.List[string]]::new()
            $failure = $null
            try { & $stepPath | Out-Null } catch { $failure = $_.Exception.Message }
            $expectedError = $scenario['Error']
            if (($expectedError -and $failure -notlike "*$expectedError*") -or (!$expectedError -and $failure)) {
                throw "Unexpected offset proposal result: $failure"
            }
            if (($record -join ',') -cne $scenario.Expected) {
                throw "Expected offset publication actions '$($scenario.Expected)', got '$($record -join ',')'."
            }
        }
    }
} finally {
    foreach ($name in $savedEnv.Keys) { [Environment]::SetEnvironmentVariable($name, $savedEnv[$name]) }
    Remove-Item -LiteralPath $stepPath
}
Write-Output 'Expedition offset sync checks passed.'
