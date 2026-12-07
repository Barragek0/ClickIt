[CmdletBinding()]
param(
    [string] $PoE1HostPath = '',
    [string] $PoE2HostPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$projects = @('ClickIt.csproj', 'Tests/ClickIt.Tests.csproj')
# File-existence markers exercise project selection on CI without pretending to
# be host assemblies. They are never loaded, referenced by a build, or shipped.
$markerRoot = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) "clickit-host-selection-$([guid]::NewGuid().ToString('N'))"))
$repoPrefix = $root.Path.TrimEnd('\', '/') + '\'
if ($markerRoot.StartsWith($repoPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Host selection fixtures must be outside the repository.'
}
$marker1 = Join-Path $markerRoot 'PoE1'
$marker2 = Join-Path $markerRoot 'PoE2'
function Get-ProjectGraph([string] $project, [string[]] $properties = @()) {
    $result = & dotnet msbuild (Join-Path $root $project) -nologo '-getProperty:ClickItHost,ClickItPoE2ReferencePath,TargetPath,MSBuildProjectExtensionsPath' '-getItem:Reference,Compile,EmbeddedResource' @properties
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to evaluate $project."
    }
    return ($result | ConvertFrom-Json)
}

function Assert-Rejected([string] $project, [string] $expected, [string[]] $properties) {
    $target = if ($project -eq 'ClickIt.csproj') { 'ValidateClickItHost' } else { 'ValidateClickItTestHost' }
    $result = & dotnet msbuild (Join-Path $root $project) -nologo "-t:$target" @properties
    if ($LASTEXITCODE -eq 0 -or ($result -join "`n") -notlike "*$expected*") {
        throw "Expected rejection '$expected' for $project. Actual output: $result"
    }
    Write-Output "Verified rejection: $project - $expected"
}

try {
    New-Item -ItemType Directory -Path $marker1,$marker2 -Force | Out-Null
    New-Item -ItemType File -Path (Join-Path $marker1 'ExileCore.dll'),(Join-Path $marker2 'ExileCore2.dll') | Out-Null

    foreach ($project in $projects) {
        $poe1 = Get-ProjectGraph $project @('/p:UseHexaImGuiNuGet=true')
        # The developer build invokes MSBuild with an early property for isolated
        # NuGet assets. Host source checkouts already live in separate folders.
        $poe2 = Get-ProjectGraph $project @('/p:ClickItHost=PoE2', '/p:BaseIntermediateOutputPath=obj/PoE2/')
        if ($poe1.Properties.ClickItHost -ne 'PoE1' -or $poe2.Properties.ClickItHost -ne 'PoE2') {
            throw "Wrong target selection for $project."
        }
        if ($poe1.Properties.TargetPath -eq $poe2.Properties.TargetPath -or
            $poe1.Properties.MSBuildProjectExtensionsPath -eq $poe2.Properties.MSBuildProjectExtensionsPath) {
            throw "Target outputs or intermediates overlap for $project."
        }
        if ($poe1.Properties.TargetPath -notlike '*\bin\Debug\*' -or
            $poe2.Properties.TargetPath -notlike '*\bin\PoE2\Debug\*') {
            throw "Unexpected binary output paths for $project."
        }
        $poe2References = @($poe2.Items.Reference | ForEach-Object Identity)
        if ($poe2References -contains 'ExileCore' -or $poe2References -contains 'GameOffsets') {
            throw "PoE2 selected PoE1 references for $project."
        }
        $bothPoE1 = Get-ProjectGraph $project @("/p:exapiPackage=$marker1", "/p:exilecore2Package=$marker1")
        $bothPoE2 = Get-ProjectGraph $project @("/p:exapiPackage=$marker2", "/p:exilecore2Package=$marker2")
        if ($bothPoE1.Properties.ClickItHost -ne 'PoE1' -or $bothPoE2.Properties.ClickItHost -ne 'PoE2') {
            throw "Both-property host routing failed for $project."
        }
        if ($project -eq 'ClickIt.csproj') {
            $expectedFallback = [IO.Path]::GetFullPath((Join-Path $root '..\..\PoeHelper\PoE2'))
            if ([IO.Path]::GetFullPath($poe2.Properties.ClickItPoE2ReferencePath) -ne $expectedFallback) {
                throw "Unexpected PoE2 development fallback for $project."
            }
            Assert-Rejected $project 'Incomplete PoE2 host reference folder' @('/p:ClickItHost=PoE2', '/p:PoE2DevelopmentReferencePath=unused')
            Assert-Rejected $project 'ClickItHost must be PoE1 or PoE2' @('/p:ClickItHost=Invalid')
            Assert-Rejected $project 'Ambiguous host' @("/p:exapiPackage=$marker1", "/p:exilecore2Package=$marker2")
            Assert-Rejected $project 'PoE1 cannot use a valid exilecore2Package' @('/p:ClickItHost=PoE1', "/p:exilecore2Package=$marker2")
            Assert-Rejected $project 'PoE2 cannot use a valid exapiPackage' @('/p:ClickItHost=PoE2', "/p:exapiPackage=$marker1")
            Assert-Rejected $project 'Incomplete PoE2 host reference folder' @('/p:exapiPackage=unused', '/p:exilecore2Package=unused')
        }
        else {
            Assert-Rejected $project 'regression project is PoE1-only' @('/p:ClickItHost=PoE2')
            Assert-Rejected $project 'regression project is PoE1-only' @('/p:exilecore2Package=unused')
        }
        Write-Output "$project : PoE1 $(@($poe1.Items.Compile).Count) compile items; PoE2 $(@($poe2.Items.Compile).Count); isolated paths."
    }

    if ($PoE1HostPath) {
        $path = (Resolve-Path -LiteralPath $PoE1HostPath).Path
        $graph = Get-ProjectGraph 'ClickIt.csproj' @("/p:exapiPackage=$path")
        if ($graph.Properties.ClickItHost -ne 'PoE1' -or @($graph.Items.Reference | Where-Object Identity -eq 'ExileCore').Count -ne 1) {
            throw 'Installed PoE1 host did not select ExileCore.'
        }
        & dotnet msbuild (Join-Path $root 'ClickIt.csproj') -nologo -t:ValidateClickItHost "/p:exapiPackage=$path"
        if ($LASTEXITCODE -ne 0) { throw 'Installed PoE1 reference validation failed.' }
        & dotnet msbuild (Join-Path $root 'ClickIt.csproj') -nologo -t:ValidateClickItHost "/p:exapiPackage=$path" "/p:exilecore2Package=$path"
        if ($LASTEXITCODE -ne 0) { throw 'Installed PoE1 dual-property reference validation failed.' }
    }

    if ($PoE2HostPath) {
        $path = (Resolve-Path -LiteralPath $PoE2HostPath).Path
        $graph = Get-ProjectGraph 'ClickIt.csproj' @("/p:exilecore2Package=$path", '/p:PoE2DevelopmentReferencePath=unused')
        $references = @($graph.Items.Reference | ForEach-Object Identity)
        if ($graph.Properties.ClickItHost -ne 'PoE2' -or $references -notcontains 'ExileCore2' -or
            $references -notcontains 'GameOffsets2' -or $references -contains 'ExileCore' -or $references -contains 'GameOffsets') {
            throw 'Installed PoE2 host did not select exclusively PoE2 references.'
        }
        Assert-Rejected 'ClickIt.csproj' 'PoE2 production and regression projects are not yet ported' @("/p:exilecore2Package=$path")
        Assert-Rejected 'ClickIt.csproj' 'PoE2 production and regression projects are not yet ported' @("/p:exapiPackage=$path", "/p:exilecore2Package=$path")
        $fallback = Get-ProjectGraph 'ClickIt.csproj' @('/p:ClickItHost=PoE2', "/p:PoE2DevelopmentReferencePath=$path")
        $explicit = @($graph.Items.Reference | ForEach-Object HintPath)
        $development = @($fallback.Items.Reference | ForEach-Object HintPath)
        if (@(Compare-Object $explicit $development).Count -ne 0) {
            throw 'PoE2 development fallback did not select the same reference set as the supplied host.'
        }
        Assert-Rejected 'ClickIt.csproj' 'PoE2 production and regression projects are not yet ported' @('/p:ClickItHost=PoE2', "/p:PoE2DevelopmentReferencePath=$path")
    }

    Write-Output 'Host build selection checks passed. This is not PoE2 product qualification.'
}
finally {
    if (Test-Path -LiteralPath $markerRoot) {
        $resolved = (Resolve-Path -LiteralPath $markerRoot).Path
        if ($resolved -ne $markerRoot -or ((Get-Item -LiteralPath $resolved).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Unexpected host selection fixture directory.'
        }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
exit 0
