[CmdletBinding()]
param(
    [string] $PoE1HostPath = '',
    [string] $PoE2HostPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$projects = @('ClickIt.csproj', 'Tests/ClickIt.Tests.csproj')
. (Join-Path $PSScriptRoot 'host-command-context.ps1')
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
    $result = & dotnet msbuild (Join-Path $root $project) -nologo '-getProperty:ClickItHost,ClickItReferencePath,TargetPath,IntermediateOutputPath,MSBuildProjectExtensionsPath' '-getItem:Reference,Compile,EmbeddedResource,PackageReference,ProjectReference' @properties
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

function Assert-CommandRejected([string] $script, [string] $expected, [string[]] $arguments) {
    $ErrorActionPreference = 'Continue'
    $result = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot $script) @arguments 2>&1
    if ($LASTEXITCODE -eq 0 -or ($result -join "`n") -notlike "*$expected*") {
        throw "Expected command rejection '$expected' for $script. Actual output: $result"
    }
    Write-Output "Verified command rejection: $script - $expected"
}

function Assert-ContextRejected([scriptblock] $action, [string] $expected) {
    try {
        & $action | Out-Null
    }
    catch {
        if ($_.Exception.Message -like "*$expected*") { return }
        throw
    }
    throw "Expected command context rejection '$expected'."
}

try {
    New-Item -ItemType Directory -Path $marker1,$marker2 -Force | Out-Null
    New-Item -ItemType File -Path (Join-Path $marker1 'ExileCore.dll'),(Join-Path $marker2 'ExileCore2.dll') | Out-Null

    foreach ($project in $projects) {
        $poe1 = Get-ProjectGraph $project @('/p:ClickItHost=PoE1')
        # The developer build invokes MSBuild with an early property for isolated
        # NuGet assets. Host source checkouts already live in separate folders.
        $poe2 = Get-ProjectGraph $project @('/p:ClickItHost=PoE2', '/p:BaseIntermediateOutputPath=obj/PoE2/')
        if ($poe1.Properties.ClickItHost -ne 'PoE1' -or $poe2.Properties.ClickItHost -ne 'PoE2') {
            throw "Wrong target selection for $project."
        }
        if ($poe1.Properties.TargetPath -eq $poe2.Properties.TargetPath -or
            $poe1.Properties.IntermediateOutputPath -eq $poe2.Properties.IntermediateOutputPath -or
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
        foreach ($graph in @($poe1, $poe2)) {
            $hostName = $graph.Properties.ClickItHost
            $core = if ($hostName -eq 'PoE1') { 'ExileCore' } else { 'ExileCore2' }
            $expectedReferences = @($core, 'ProcessMemoryUtilities', 'Hexa.NET.ImGui', 'HexaGen.Runtime')
            if ($hostName -eq 'PoE2') { $expectedReferences += 'GameOffsets2' }
            elseif ($project -eq 'ClickIt.csproj') { $expectedReferences += 'GameOffsets' }
            $hostReferences = @($graph.Items.Reference | Where-Object Identity -in @('ExileCore', 'ExileCore2', 'GameOffsets', 'GameOffsets2', 'ProcessMemoryUtilities', 'Hexa.NET.ImGui', 'HexaGen.Runtime'))
            $actualReferences = @($hostReferences | ForEach-Object Identity)
            if (@(Compare-Object $expectedReferences $actualReferences).Count -ne 0) {
                throw "Unexpected host reference set for $project ($hostName)."
            }
            $expectedReferenceFolder = [IO.Path]::GetFullPath($graph.Properties.ClickItReferencePath)
            $localFolder = Join-Path $root "ThirdParty/$hostName"
            $flatFolder = Join-Path $root 'ThirdParty'
            $expectedLocalFolder = if (Test-Path -LiteralPath (Join-Path $localFolder ($core + '.dll'))) { $localFolder }
            elseif (Test-Path -LiteralPath (Join-Path $flatFolder ($core + '.dll'))) { $flatFolder }
            else { $localFolder }
            if ($expectedReferenceFolder -ne $expectedLocalFolder) {
                throw "Unexpected local reference folder for $project ($hostName)."
            }
            foreach ($reference in $hostReferences) {
                $actualReferencePath = [IO.Path]::GetFullPath($reference.HintPath)
                if ($actualReferencePath -ne (Join-Path $expectedReferenceFolder ($reference.Identity + '.dll'))) {
                    throw "Reference $($reference.Identity) did not resolve from the selected $hostName folder."
                }
            }
            if (@($graph.Items.PackageReference | Where-Object Identity -eq 'Hexa.NET.ImGui').Count -ne 0) {
                throw 'ImGui must come from the complete selected host reference folder.'
            }
            $paths = @($graph.Items.Compile | ForEach-Object { $_.FullPath })
            if (@($paths | Where-Object { $_ -match '\.Ordinary\.cs$|[\\/]Platforms[\\/]Ordinary[\\/]' }).Count -ne 0) {
                throw "Retired separate-product source entered the graph for $project."
            }
            $sharedOwners = if ($project -eq 'ClickIt.csproj') {
                @('Core/ClickItSettings.cs', 'Core/Settings/ClickItSettingsMigrationService.cs',
                  'Core/Settings/Defaults/SettingsDefaultsService.cs', 'UI/Settings/SettingsUiBootstrapper.cs',
                  'Shared/Diagnostics/DeferredTextQueue.cs', 'Shared/Diagnostics/RenderSection.cs')
            }
            else {
                @('Tests/Shared/Contract/PresentationContractTests.cs',
                  'Tests/Shared/Contract/PluginTaskSchedulerContractTests.cs', 'Tests/Shared/Contract/SettingsIsolationContractTests.cs',
                  'Tests/Shared/Harness/ClickItHostHarness.cs', 'Tests/Shared/TestUtils/EntityProbeFactory.cs',
                  'Tests/Shared/TestUtils/ExileCoreOpaqueFactory.cs', 'Tests/Shared/TestUtils/ExileCoreVisibleObjectBuilder.cs')
            }
            if ($project -eq 'Tests/ClickIt.Tests.csproj' -and $graph.Properties.ClickItHost -eq 'PoE1') {
                $sharedOwners += @('Tests/PoE1/PoE1TestGlobalUsings.cs',
                    'Tests/PoE1/PoE1HostTestGlobalUsings.cs',
                    'Tests/PoE1/Core/ClickItOwnerTests.cs',
                    'Tests/PoE1/Core/Lifecycle/ClickItOnCloseTests.cs',
                    'Tests/PoE1/Core/Lifecycle/PluginLifecycleCoordinatorTests.cs',
                    'Tests/PoE1/Core/Runtime/PluginCoroutineRegistryTests.cs',
                    'Tests/PoE1/Core/Runtime/PluginInputHostTests.cs',
                    'Tests/PoE1/Shared/Game/ExileCorePerformanceApplierTests.cs',
                    'Tests/PoE1/TestUtils/CoroutineTestHarness.cs')
                if (@($paths | Where-Object { $_ -match '[\\/]Harness[\\/]GameOffsetsShim[\\/]' }).Count -ne 0) {
                    throw 'The independent PoE1 shim must not be compiled into the test assembly.'
                }
            }
            if ($project -eq 'Tests/ClickIt.Tests.csproj' -and $graph.Properties.ClickItHost -eq 'PoE2') {
                $sharedOwners += @('Tests/PoE2/PoE2TestGlobalUsings.cs', 'Tests/PoE2/Core/ClickItLifecycleTests.cs')
            }
            if ($graph.Properties.ClickItHost -eq 'PoE2' -and @($paths | Where-Object { $_ -match '[\\/]Tests[\\/]PoE1[\\/]' }).Count -ne 0) {
                throw 'PoE1-specific fixtures must not enter the unqualified PoE2 graph.'
            }
            if ($graph.Properties.ClickItHost -eq 'PoE1' -and @($paths | Where-Object { $_ -match '[\\/]Tests[\\/]PoE2[\\/]' }).Count -ne 0) {
                throw 'PoE2-specific fixtures must not enter the PoE1 graph.'
            }
            foreach ($owner in $sharedOwners) {
                if ($paths -notcontains (Join-Path $root.Path $owner)) {
                    throw "Expected owner/fixture missing from the evaluated graph: $owner"
                }
            }
            $toolSources = @($graph.Items.Compile | Where-Object { $_.FullPath -match '[\\/](Scripts|artifacts|Decompiled)[\\/]' })
            if ($toolSources.Count -ne 0) {
                throw "Local tooling or generated source entered the compile graph for $project."
            }
            $platformRoot = (Join-Path $root 'Platforms').TrimEnd('\', '/') + '\'
            $platformSources = @($graph.Items.Compile | Where-Object { $_.FullPath.StartsWith($platformRoot, [StringComparison]::OrdinalIgnoreCase) })
            $expected = @()
            if ($project -eq 'Tests/ClickIt.Tests.csproj') {
                $expected += 'Contracts/IOrdinaryPresentation.cs'
                if ($graph.Properties.ClickItHost -eq 'PoE1') {
                    $expected += @('Contracts/IPluginTaskScheduler.cs', 'Contracts/OrdinaryPluginTaskScheduler.cs', 'Contracts/NestedPluginTask.cs')
                }
                else {
                    $expected += @('PoE2/PoE2OrdinaryGlobalUsings.cs', 'PoE2/PoE2HostGlobalUsings.cs',
                        'PoE2/PoE2TaskGlobalUsings.cs', 'PoE2/PoE2CoroutineGlobalUsings.cs')
                }
            }
            if ($graph.Properties.ClickItHost -eq 'PoE1') {
                $expected += @('PoE1/PoE1OrdinaryGlobalUsings.cs', 'PoE1/PoE1HostGlobalUsings.cs')
                if ($project -eq 'ClickIt.csproj') {
                    $expected += @('PoE1/PoE1ProductGlobalUsings.cs',
                        'PoE1/Core/ClickIt.HostLifecycle.cs', 'PoE1/Core/ClickIt.Input.cs',
                        'PoE1/Features/Delve/DelveRevealOverlay.Host.cs', 'PoE1/Features/Blight/BlightTowerReader.cs',
                        'PoE1/Shared/Game/ExileCorePerformanceApplier.cs',
                        'PoE1/UI/Settings/Panels/PerformanceSettingsPanelRenderer.cs')
                }
            }
            elseif ($project -eq 'ClickIt.csproj') {
                $expected += @('Contracts/IPluginTaskScheduler.cs', 'Contracts/OrdinaryPluginTaskScheduler.cs', 'Contracts/NestedPluginTask.cs', 'PoE2/PoE2OrdinaryGlobalUsings.cs', 'PoE2/PoE2HostGlobalUsings.cs',
                    'PoE2/PoE2PluginTaskScheduler.cs', 'PoE2/PoE2WaitTime.cs', 'PoE2/PoE2TaskGlobalUsings.cs',
                    'PoE2/PoE2Coroutine.cs', 'PoE2/PoE2CoroutineRunner.cs', 'PoE2/PoE2CoroutineRuntime.cs', 'PoE2/PoE2CoroutineGlobalUsings.cs',
                    'PoE2/Core/ClickIt.HostLifecycle.cs', 'PoE2/Features/Delve/DelveRevealOverlay.Host.cs', 'PoE2/Features/Blight/BlightTowerReader.cs',
                    'PoE2/Shared/Game/ExileCorePerformanceApplier.cs', 'PoE2/UI/Settings/Panels/PerformanceSettingsPanelRenderer.cs')
            }
            $expectedPaths = @($expected | ForEach-Object { Join-Path $platformRoot $_ })
            $actual = @($platformSources | ForEach-Object FullPath)
            if ($actual.Count -ne $expectedPaths.Count -or ($actual.Count -gt 0 -and @(Compare-Object $expectedPaths $actual).Count -ne 0)) {
                throw "Unexpected qualified platform source selection for $project."
            }
        }
        Assert-Rejected $project 'Incomplete PoE1 host reference folder' @("/p:exapiPackage=$marker1")
        Assert-Rejected $project 'Incomplete PoE2 host reference folder' @("/p:exilecore2Package=$marker2")
        $bothPoE1 = Get-ProjectGraph $project @("/p:exapiPackage=$marker1", "/p:exilecore2Package=$marker1")
        $bothPoE2 = Get-ProjectGraph $project @("/p:exapiPackage=$marker2", "/p:exilecore2Package=$marker2")
        if ($bothPoE1.Properties.ClickItHost -ne 'PoE1' -or $bothPoE2.Properties.ClickItHost -ne 'PoE2' -or
            $bothPoE1.Properties.ClickItReferencePath -ne $marker1 -or $bothPoE2.Properties.ClickItReferencePath -ne $marker2) {
            throw "Both-property host routing failed for $project."
        }
        if ($project -eq 'ClickIt.csproj') {
            $poe1Serilog = @($poe1.Items.PackageReference | Where-Object Identity -eq 'Serilog')
            $poe2Serilog = @($poe2.Items.PackageReference | Where-Object Identity -eq 'Serilog')
            if ($poe1Serilog.Count -ne 1 -or $poe1Serilog[0].Version -ne '4.4.0' -or
                $poe2Serilog.Count -ne 1 -or $poe2Serilog[0].Version -ne '4.3.0') {
                throw 'Serilog package selection does not match the intended host assembly identity.'
            }
            Assert-Rejected $project 'ClickItHost must be PoE1 or PoE2' @('/p:ClickItHost=Invalid')
            Assert-Rejected $project 'Ambiguous host' @("/p:exapiPackage=$marker1", "/p:exilecore2Package=$marker2")
            Assert-Rejected $project 'PoE1 cannot use a valid exilecore2Package' @('/p:ClickItHost=PoE1', "/p:exilecore2Package=$marker2")
            Assert-Rejected $project 'PoE2 cannot use a valid exapiPackage' @('/p:ClickItHost=PoE2', "/p:exapiPackage=$marker1")
            Assert-Rejected $project 'Incomplete PoE2 host reference folder' @('/p:exapiPackage=unused', '/p:exilecore2Package=unused')
        }
        else {
            $poe1Shim = @($poe1.Items.ProjectReference | Where-Object { $_.Identity -like '*GameOffsetsShim.csproj' })
            $poe2Shim = @($poe2.Items.ProjectReference | Where-Object { $_.Identity -like '*GameOffsetsShim.csproj' })
            if ($poe1Shim.Count -ne 1 -or $poe2Shim.Count -ne 0) {
                throw 'The PoE1 fixture shim must be isolated from the PoE2 test graph.'
            }
            if ($poe1Shim[0].FullPath -ne (Join-Path $root.Path 'Tests/PoE1/Harness/GameOffsetsShim/GameOffsetsShim.csproj')) {
                throw 'The PoE1 fixture shim must be selected from its new platform owner.'
            }
            Assert-Rejected $project 'ClickItHost must be PoE1 or PoE2' @('/p:ClickItHost=Invalid')
            Assert-Rejected $project 'Incomplete PoE2 host reference folder' @('/p:exilecore2Package=unused')
            Assert-Rejected $project 'Ambiguous host' @("/p:exapiPackage=$marker1", "/p:exilecore2Package=$marker2")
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
        $graph = Get-ProjectGraph 'ClickIt.csproj' @("/p:exilecore2Package=$path")
        $references = @($graph.Items.Reference | ForEach-Object Identity)
        if ($graph.Properties.ClickItHost -ne 'PoE2' -or $references -notcontains 'ExileCore2' -or
            $references -notcontains 'GameOffsets2' -or $references -contains 'ExileCore' -or $references -contains 'GameOffsets') {
            throw 'Installed PoE2 host did not select exclusively PoE2 references.'
        }
        & dotnet msbuild (Join-Path $root 'ClickIt.csproj') -nologo -t:ValidateClickItHost "/p:exilecore2Package=$path"
        if ($LASTEXITCODE -ne 0) { throw 'Installed PoE2 product reference validation failed.' }
        & dotnet msbuild (Join-Path $root 'Tests/ClickIt.Tests.csproj') -nologo -t:ValidateClickItTestHost "/p:exilecore2Package=$path"
        if ($LASTEXITCODE -ne 0) { throw 'Installed PoE2 test reference validation failed.' }
    }

    # Complete existence-only fixtures after the incomplete-folder checks. They are never loaded.
    foreach ($directory in @($marker1, $marker2)) {
        foreach ($file in @('ProcessMemoryUtilities.dll', 'Hexa.NET.ImGui.dll', 'HexaGen.Runtime.dll')) {
            New-Item -ItemType File -Path (Join-Path $directory $file) | Out-Null
        }
    }
    New-Item -ItemType File -Path (Join-Path $marker1 'GameOffsets.dll'), (Join-Path $marker2 'GameOffsets2.dll') | Out-Null
    $fallback = Resolve-ClickItCommandContext -RepoRoot $root.Path
    $command1 = Resolve-ClickItCommandContext -RepoRoot $root.Path -ExapiPackagePath $marker1
    $command2 = Resolve-ClickItCommandContext -RepoRoot $root.Path -ClickItHost PoE2 -ExileCore2PackagePath $marker2
    Assert-Rejected 'ClickIt.csproj' 'ClickItProductScope is unsupported' ($command2.MSBuildArgs + '/p:ClickItProductScope=Ordinary')
    Assert-Rejected 'Tests/ClickIt.Tests.csproj' 'ClickItProductScope is unsupported' ($command2.MSBuildArgs + '/p:ClickItProductScope=Ordinary')
    if ($fallback.Host -ne 'PoE1' -or $fallback.MSBuildArgs -notcontains '/p:ClickItHost=PoE1' -or
        $command1.MSBuildArgs -notcontains "/p:exapiPackage=$marker1" -or
        $command2.MSBuildArgs -notcontains "/p:exilecore2Package=$marker2" -or
        $command2.MSBuildArgs -notcontains '/p:BaseIntermediateOutputPath=obj/PoE2/' -or
        @($command1.MSBuildArgs | Where-Object { $_ -match 'BaseIntermediateOutputPath|exilecore2Package' }).Count -ne 0 -or
        @($command2.MSBuildArgs | Where-Object { $_ -match '/p:exapiPackage=' }).Count -ne 0) {
        throw 'Command routing does not match the selected host.'
    }
    if ($command1.PluginOutputPath -ne (Join-Path $root 'artifacts/Plugins/Compiled/ClickIt') -or
        $command2.PluginOutputPath -ne (Join-Path $root 'artifacts/Plugins/Compiled/ClickIt-PoE2') -or
        $command1.ResultsPath -ne (Join-Path $root 'Tests/TestResults') -or
        $command2.ResultsPath -ne (Join-Path $root 'Tests/TestResults-PoE2') -or
        $command1.OtherResultsPath -ne $command2.ResultsPath -or
        $command2.OtherPluginOutputPath -ne $command1.PluginOutputPath) {
        throw 'Command result and artifact paths are not isolated.'
    }
    Assert-ClickItDistinctOutputPath $command1.ResultsPath $command1.OtherResultsPath
    Assert-ClickItDistinctOutputPath $command2.ResultsPath $command2.OtherResultsPath
    Assert-ContextRejected { Assert-ClickItDistinctOutputPath (Join-Path $command2.ResultsPath 'nested') $command1.OtherResultsPath } 'overlaps'
    Assert-ContextRejected { Assert-ClickItDistinctOutputPath (Split-Path $command2.ResultsPath -Parent) $command1.OtherResultsPath } 'overlaps'
    Assert-ContextRejected { Resolve-ClickItOutputDirectory (Join-Path $marker1 'ExileCore.dll') $command1.ResultsPath $command2.ResultsPath $root.Path } 'not a file'
    $testProject = Join-Path $root 'Tests/ClickIt.Tests.csproj'
    Assert-ClickItTestArguments @('--no-build', '--filter', 'FullyQualifiedName~Ordinary', '/p:CollectCoverage=true', '/p:IncludeIntegrationTests=false', '/p:CoverletOutput=TestResults/lcov.info') $command1 $testProject
    foreach ($argument in @('/p:ClickItHost=PoE2', '/p:CollectCoverage=true;BaseIntermediateOutputPath=obj/PoE2/', '/p:exilecore2Package=unused', '--results-directory=unused', '@unused.rsp', '/p:CoverletOutput=TestResults-PoE2/lcov.info')) {
        Assert-ContextRejected { Assert-ClickItTestArguments @($argument) $command1 $testProject } $(if ($argument -like '*CoverletOutput*') { 'overlaps' } else { 'overrides' })
    }

    $sentinel = Join-Path $markerRoot 'must-not-be-created'
    $commandChecks = @(
        @{ Script = 'invoke-build-and-test.ps1'; OutputArg = '-PluginOutputPath' },
        @{ Script = 'invoke-dotnet-test-with-memory-guard.ps1'; OutputArg = '-ResultsDirectory' },
        @{ Script = 'generate-coverage.ps1'; OutputArg = '-ResultsDir' }
    )
    foreach ($check in $commandChecks) {
        $outputArgs = @($check.OutputArg, $sentinel)
        Assert-CommandRejected $check.Script 'Incomplete PoE2 host reference folder' (@('-ClickItHost', 'PoE2', '-ExileCore2PackagePath', (Join-Path $markerRoot 'missing')) + $outputArgs)
        Assert-CommandRejected $check.Script 'ClickItHost must be PoE1 or PoE2' (@('-ClickItHost', 'Invalid') + $outputArgs)
        Assert-CommandRejected $check.Script 'Ambiguous host' (@('-ExapiPackagePath', $marker1, '-ExileCore2PackagePath', $marker2) + $outputArgs)
        Assert-CommandRejected $check.Script 'Incomplete PoE1 host reference folder' (@('-ExapiPackagePath', (Join-Path $markerRoot 'missing')) + $outputArgs)
        Assert-CommandRejected $check.Script 'PoE1 cannot use ExileCore2PackagePath' (@('-ExileCore2PackagePath', $marker2) + $outputArgs)
    }
    Assert-ContextRejected { Resolve-ClickItCommandContext -RepoRoot $root.Path -ExapiPackagePath ' ' } 'cannot be whitespace'
    $previousBasePath = $env:BaseIntermediateOutputPath
    try {
        $env:BaseIntermediateOutputPath = 'obj/PoE2/'
        Assert-ContextRejected { Resolve-ClickItCommandContext -RepoRoot $root.Path } 'process-level'
    }
    finally {
        $env:BaseIntermediateOutputPath = $previousBasePath
    }
    Assert-CommandRejected 'invoke-dotnet-test-with-memory-guard.ps1' 'overrides host routing' @('-AdditionalArgs', '/p:ClickItHost=PoE2', '-ResultsDirectory', $sentinel)
    Assert-CommandRejected 'invoke-dotnet-test-with-memory-guard.ps1' 'overrides host routing' @('-AdditionalArgs', '/p:ClickItProductScope=Ordinary', '-ResultsDirectory', $sentinel)
    Assert-CommandRejected 'invoke-build-and-test.ps1' 'overlaps the other host' @('-PluginOutputPath', $command2.PluginOutputPath)
    Assert-CommandRejected 'invoke-dotnet-test-with-memory-guard.ps1' 'overlaps the other host' @('-ResultsDirectory', $command2.ResultsPath)
    Assert-CommandRejected 'generate-coverage.ps1' 'overlaps the other host' @('-ResultsDir', $command2.ResultsPath)
    if (Test-Path -LiteralPath $sentinel) {
        throw 'A rejected command created an output or guard directory.'
    }
    Write-Output 'Command routing, path isolation and early side-effect-free rejection checks passed.'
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
