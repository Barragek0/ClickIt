<#
Runs the standard local build-and-test loop for ClickIt and copies the built DLL to the
configured plugin directory.

Build notes:
- A single serial `dotnet build Tests/ClickIt.Tests.csproj --no-incremental -m:1 -nr:false` builds
  the whole graph (product ClickIt.csproj + test harness GameOffsetsShim.csproj + tests) in one
  MSBuild invocation without project-reference races or orphaned compiler nodes.
- Third-party decompile is owned by THIS script: it runs ONCE, in PARALLEL with the build, and the
  build always gets SkipThirdPartyDecompile=true so the test project's own decompile target does
  not re-run it (the decompiled sources are excluded from compilation anyway).
- Tests run with --no-build --no-restore (everything was just built; restore already ran).
#>

[CmdletBinding()]
param(
    [string] $SolutionPath = 'ClickIt.sln',
    [string] $ProductProjectPath = 'ClickIt.csproj',
    [string] $TestProjectPath = 'Tests/ClickIt.Tests.csproj',
    [string] $TestHarnessProjectPath = 'Tests/Platforms/PoE1/Harness/GameOffsetsShim/GameOffsetsShim.csproj',
    [string] $Configuration = 'Debug',
    [string] $ExapiPackagePath = '',
    [string] $PluginOutputPath = '',
    [string] $BuildTool = 'dotnet',
    [string] $DecompileScriptPath = '',
    [switch] $IncludeIntegrationTests,
    [switch] $SkipThirdPartyDecompile,
    [switch] $NoIncrementalBuild,
    [string] $ClickItHost = 'PoE1',
    [string] $ExileCore2PackagePath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
. (Join-Path $PSScriptRoot 'host-command-context.ps1')
$context = Resolve-ClickItCommandContext -RepoRoot $repoRoot -ClickItHost $ClickItHost -ExapiPackagePath $ExapiPackagePath -ExileCore2PackagePath $ExileCore2PackagePath

function Resolve-FullPath([string] $path) {
    return Resolve-ClickItFullPath $path $repoRoot
}

function Get-MsBuildPath {
    $programFilesX86 = [Environment]::GetFolderPath('ProgramFilesX86')
    $vswhere = $null

    if (-not [string]::IsNullOrWhiteSpace($programFilesX86)) {
        $vswhere = Join-Path $programFilesX86 'Microsoft Visual Studio\Installer\vswhere.exe'
    }

    if ($vswhere -and (Test-Path $vswhere)) {
        $resolved = & $vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
        if (-not [string]::IsNullOrWhiteSpace($resolved)) {
            return $resolved
        }
    }

    $msbuildCommand = Get-Command msbuild.exe -ErrorAction SilentlyContinue
    if ($null -ne $msbuildCommand) {
        return $msbuildCommand.Source
    }

    throw 'MSBuild.exe could not be resolved. Install Visual Studio Build Tools or ensure MSBuild is on PATH.'
}

function Invoke-Build {
    param(
        [Parameter(Mandatory = $true)]
        [string] $ProjectPath,
        [switch] $BuildProjectReferences
    )

    if ($BuildTool -eq 'msbuild-auto') {
        $msbuildPath = Get-MsBuildPath
        $buildArgs = @(
            $ProjectPath,
            "/p:Configuration=$Configuration",
            '/restore'
        )

        if ($NoIncrementalBuild) {
            $buildArgs += '/t:Rebuild'
        }

        if ($IncludeIntegrationTests) {
            $buildArgs += '/p:IncludeIntegrationTests=true'
        }

        $buildArgs += $context.MSBuildArgs

        # Decompile is owned by THIS script (single parallel run below); always stop the test
        # project's RefreshThirdPartyDecompiledSources target from re-running it.
        $buildArgs += '/p:SkipThirdPartyDecompile=true'

        if (-not $BuildProjectReferences) {
            $buildArgs += '/p:BuildProjectReferences=false'
        }

        & $msbuildPath @buildArgs
        return
    }

    $buildArgs = @(
        'build',
        $ProjectPath,
        '-c',
        $Configuration
    )

    if ($NoIncrementalBuild) {
        $buildArgs += '--no-incremental'
    }

    if ($IncludeIntegrationTests) {
        $buildArgs += '/p:IncludeIntegrationTests=true'
    }

    $buildArgs += $context.MSBuildArgs

    # Decompile is owned by THIS script (single parallel run below); always stop the test
    # project's RefreshThirdPartyDecompiledSources target from re-running it.
    $buildArgs += '/p:SkipThirdPartyDecompile=true'

    if (-not $BuildProjectReferences) {
        $buildArgs += '/p:BuildProjectReferences=false'
    }

    # Keep the project-reference graph serial to avoid concurrent output and compiler-server races.
    $buildArgs += '-m:1'
    $buildArgs += '-nr:false'

    & dotnet @buildArgs
}

$resolvedSolutionPath = Resolve-FullPath $SolutionPath
$resolvedProductProjectPath = Resolve-FullPath $ProductProjectPath
$resolvedTestProjectPath = Resolve-FullPath $TestProjectPath
$resolvedTestHarnessProjectPath = Resolve-FullPath $TestHarnessProjectPath
$resolvedPluginOutputPath = Resolve-ClickItOutputDirectory $PluginOutputPath $context.PluginOutputPath $context.OtherPluginOutputPath $repoRoot
$resolvedDecompileScriptPath = Resolve-FullPath $DecompileScriptPath
if ($BuildTool -notin @('dotnet', 'msbuild-auto')) {
    throw "Unsupported BuildTool '$BuildTool'."
}
foreach ($projectPath in @($resolvedProductProjectPath, $resolvedTestProjectPath)) {
    if (-not (Test-Path -LiteralPath $projectPath -PathType Leaf)) {
        throw "Project not found: $projectPath"
    }
}
if (-not $SkipThirdPartyDecompile -and $resolvedDecompileScriptPath -and
    -not (Test-Path -LiteralPath $resolvedDecompileScriptPath -PathType Leaf)) {
    throw "Decompile script not found: $resolvedDecompileScriptPath"
}
Write-Output "Selected $($context.Host) build/test context."

# The decompiled sources under ThirdParty/Decompiled/ are excluded from both csproj compile sets,
# so decompiling is NOT a build input â€” start it in parallel with the build and join it afterwards.
# Start-Job is used (not Start-Process) so the script path with spaces needs no command-line quoting.
$decompileJob = $null
if (-not $SkipThirdPartyDecompile -and -not [string]::IsNullOrWhiteSpace($resolvedDecompileScriptPath)) {
    Write-Output 'Starting third-party decompile in parallel with the build...'
    $decompileJob = Start-Job -ScriptBlock {
        param($scriptPath)
        $output = & powershell -NoProfile -ExecutionPolicy Bypass -File $scriptPath 2>&1
        [pscustomobject]@{ Output = $output; ExitCode = $LASTEXITCODE }
    } -ArgumentList $resolvedDecompileScriptPath
}

# One graph build: the test project references the product (ClickIt.csproj) and the test harness
# (GameOffsetsShim.csproj), so one serial build fully builds all three projects in one MSBuild graph.
Invoke-Build -ProjectPath $resolvedTestProjectPath -BuildProjectReferences

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

if ($null -ne $decompileJob) {
    Write-Output 'Waiting for third-party decompile to finish...'
    Wait-Job $decompileJob | Out-Null
    $result = Receive-Job $decompileJob -Keep
    $decompileOutput = @($result.Output)
    if ($decompileJob.State -eq 'Failed' -or $result.ExitCode -ne 0) {
        $decompileOutput | Write-Output
        Remove-Job $decompileJob -Force
        if ($result.ExitCode -ne 0) {
            exit $result.ExitCode
        }
        exit 1
    }
    $decompileOutput | Write-Output
    Remove-Job $decompileJob -Force
    Write-Output 'Third-party decompile complete.'
}

$testArgs = @('--no-build', '--no-restore')

if ($IncludeIntegrationTests) {
    $testArgs += '-p:IncludeIntegrationTests=true'
}

if ($SkipThirdPartyDecompile) {
    $testArgs += '/p:SkipThirdPartyDecompile=true'
}

& (Join-Path $PSScriptRoot 'invoke-dotnet-test-with-memory-guard.ps1') -ProjectPath $resolvedTestProjectPath -Configuration $Configuration -ClickItHost $context.Host -ExapiPackagePath $context.ExapiPackagePath -ExileCore2PackagePath $context.ExileCore2PackagePath -AdditionalArgs $testArgs
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$targetArgs = @('msbuild', $resolvedProductProjectPath, '-nologo', '-getProperty:TargetPath', "/p:Configuration=$Configuration")
$targetArgs += $context.MSBuildArgs
$builtDllPath = & dotnet @targetArgs
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}
if (-not (Test-Path -LiteralPath $builtDllPath -PathType Leaf)) {
    Write-Error "Compiled DLL not found at $builtDllPath"
    exit 1
}

if (-not (Test-Path -LiteralPath $resolvedPluginOutputPath)) {
    New-Item -ItemType Directory -Path $resolvedPluginOutputPath -Force | Out-Null
}

# Use atomic rename to replace the DLL even if it's locked.
# 1. Copy to a temp name (new file, no lock)
# 2. Wait until the temp file is accessible (antivirus scanning window)
# 3. Atomic rename via MoveFileEx replaces the directory entry
$artifactName = "ClickIt-$($context.Host).dll"
$tmpName = Join-Path $resolvedPluginOutputPath "$artifactName.new"
Copy-Item -LiteralPath $builtDllPath -Destination $tmpName -Force

# Wait until the temp file is fully released (avoids antivirus scanning race).
$maxWaitMs = 3000
$elapsed = 0
$step = 100
do {
    Start-Sleep -Milliseconds $step
    $elapsed += $step
    try {
        [System.IO.File]::OpenRead($tmpName).Dispose()
        break
    }
    catch {
        # File still locked by scanner â€” retry
    }
} while ($elapsed -lt $maxWaitMs)

Move-Item -LiteralPath $tmpName -Destination (Join-Path $resolvedPluginOutputPath $artifactName) -Force
$legacyPath = Join-Path $resolvedPluginOutputPath 'ClickIt.dll'
if (Test-Path -LiteralPath $legacyPath -PathType Leaf) {
    if ([Reflection.AssemblyName]::GetAssemblyName($legacyPath).Name -ne 'ClickIt') {
        throw "Unexpected legacy assembly at $legacyPath; refusing to move it."
    }
    $legacyBackup = Join-Path $resolvedPluginOutputPath ("ClickIt.dll.previous." + [Guid]::NewGuid().ToString('N'))
    Move-Item -LiteralPath $legacyPath -Destination $legacyBackup
}
Write-Output "Copied $builtDllPath to $resolvedPluginOutputPath (atomic replace)"
Write-Output "$($context.Host) DLL SHA256: $((Get-FileHash -LiteralPath $builtDllPath -Algorithm SHA256).Hash)"
