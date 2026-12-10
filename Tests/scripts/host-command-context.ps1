# Shared, read-only command routing. Resolving a context does not build, create
# directories, start a guard process, or establish live host compatibility.
function Resolve-ClickItFullPath {
    param([string] $Path, [string] $RepoRoot)

    if ([string]::IsNullOrWhiteSpace($Path)) { return '' }
    if (-not [IO.Path]::IsPathRooted($Path)) {
        $Path = Join-Path $RepoRoot $Path
    }
    return [IO.Path]::GetFullPath($Path)
}

function Resolve-ClickItCommandContext {
    param(
        [string] $RepoRoot,
        [string] $ClickItHost = 'PoE1',
        [string] $ExapiPackagePath = '',
        [string] $ExileCore2PackagePath = ''
    )

    if ($ClickItHost -notin @('PoE1', 'PoE2')) {
        throw 'ClickItHost must be PoE1 or PoE2.'
    }
    $ClickItHost = if ($ClickItHost -eq 'PoE1') { 'PoE1' } else { 'PoE2' }
    if ($env:ClickItHost -and $env:ClickItHost -ne $ClickItHost) {
        throw 'ClickItHost disagrees with the process environment; select one host explicitly.'
    }
    foreach ($property in @('BaseIntermediateOutputPath', 'IntermediateOutputPath', 'MSBuildProjectExtensionsPath', 'BaseOutputPath', 'OutputPath', 'OutDir', 'TargetPath')) {
        if ([Environment]::GetEnvironmentVariable($property, [EnvironmentVariableTarget]::Process)) {
            throw "Build paths are controlled by the selected host; clear the process-level $property override."
        }
    }

    if (-not $ExapiPackagePath) { $ExapiPackagePath = [string] $env:exapiPackage }
    if (-not $ExileCore2PackagePath) { $ExileCore2PackagePath = [string] $env:exilecore2Package }
    if (($ExapiPackagePath -and [string]::IsNullOrWhiteSpace($ExapiPackagePath)) -or
        ($ExileCore2PackagePath -and [string]::IsNullOrWhiteSpace($ExileCore2PackagePath))) {
        throw 'A supplied host reference folder cannot be whitespace.'
    }
    if ($ExapiPackagePath -and $ExileCore2PackagePath) {
        throw 'Ambiguous host: supply only the selected host package path.'
    }
    if ($ClickItHost -eq 'PoE1' -and $ExileCore2PackagePath) {
        throw 'PoE1 cannot use ExileCore2PackagePath.'
    }
    if ($ClickItHost -eq 'PoE2' -and $ExapiPackagePath) {
        throw 'PoE2 cannot use ExapiPackagePath.'
    }

    $poe1Package = Resolve-ClickItFullPath $ExapiPackagePath $RepoRoot
    $poe2Package = Resolve-ClickItFullPath $ExileCore2PackagePath $RepoRoot
    if ($ClickItHost -eq 'PoE1' -and -not $poe1Package) {
        $localPoE1 = Join-Path $RepoRoot 'ThirdParty/PoE1'
        $flatReferences = Join-Path $RepoRoot 'ThirdParty'
        if (Test-Path -LiteralPath (Join-Path $localPoE1 'ExileCore.dll') -PathType Leaf) {
            $poe1Package = $localPoE1
        } elseif ((Test-Path -LiteralPath (Join-Path $flatReferences 'ExileCore.dll') -PathType Leaf) -and
                  (Test-Path -LiteralPath (Join-Path $flatReferences 'Hexa.NET.ImGui.dll') -PathType Leaf) -and
                  (Test-Path -LiteralPath (Join-Path $flatReferences 'HexaGen.Runtime.dll') -PathType Leaf)) {
            $poe1Package = $flatReferences
        }
    }
    if ($ClickItHost -eq 'PoE2' -and -not $poe2Package) {
        $localPoE2 = Join-Path $RepoRoot 'ThirdParty/PoE2'
        $flatReferences = Join-Path $RepoRoot 'ThirdParty'
        if (Test-Path -LiteralPath (Join-Path $localPoE2 'ExileCore2.dll') -PathType Leaf) {
            $poe2Package = $localPoE2
        } elseif (Test-Path -LiteralPath (Join-Path $flatReferences 'ExileCore2.dll') -PathType Leaf) {
            $poe2Package = $flatReferences
        } else {
            $poe2Package = Resolve-ClickItFullPath '..\..\PoeHelper\PoE2' $RepoRoot
        }
    }
    $package = if ($ClickItHost -eq 'PoE1') { $poe1Package } else { $poe2Package }
    if ($package) {
        $hostAssemblies = if ($ClickItHost -eq 'PoE1') { @('ExileCore.dll', 'GameOffsets.dll') } else { @('ExileCore2.dll', 'GameOffsets2.dll') }
        foreach ($file in ($hostAssemblies + @('ProcessMemoryUtilities.dll', 'Hexa.NET.ImGui.dll', 'HexaGen.Runtime.dll'))) {
            if (-not (Test-Path -LiteralPath (Join-Path $package $file) -PathType Leaf)) {
                throw "Incomplete $ClickItHost host reference folder: $package (missing $file)."
            }
        }
    }

    $properties = @("/p:ClickItHost=$ClickItHost")
    if ($ClickItHost -eq 'PoE1' -and $poe1Package) {
        $properties += "/p:exapiPackage=$poe1Package"
    }
    if ($ClickItHost -eq 'PoE2') {
        # Set before evaluation/restore; the project-level IntermediateOutputPath alone is too late.
        $properties += @("/p:exilecore2Package=$poe2Package", '/p:BaseIntermediateOutputPath=obj/PoE2/')
    }

    $suffix = if ($ClickItHost -eq 'PoE1') { '' } else { '-PoE2' }
    $otherSuffix = if ($ClickItHost -eq 'PoE1') { '-PoE2' } else { '' }
    return [pscustomobject]@{
        Host = $ClickItHost
        ExapiPackagePath = $poe1Package
        ExileCore2PackagePath = $poe2Package
        MSBuildArgs = $properties
        PluginOutputPath = Resolve-ClickItFullPath "artifacts/Plugins/Compiled/ClickIt$suffix" $RepoRoot
        ResultsPath = Resolve-ClickItFullPath "Tests/TestResults$suffix" $RepoRoot
        OtherPluginOutputPath = Resolve-ClickItFullPath "artifacts/Plugins/Compiled/ClickIt$otherSuffix" $RepoRoot
        OtherResultsPath = Resolve-ClickItFullPath "Tests/TestResults$otherSuffix" $RepoRoot
    }
}

function Assert-ClickItDistinctOutputPath {
    param([string] $Path, [string] $OtherHostPath)

    $normalized = $Path.TrimEnd('\', '/') + '\'
    $other = $OtherHostPath.TrimEnd('\', '/') + '\'
    if ($normalized.StartsWith($other, [StringComparison]::OrdinalIgnoreCase) -or
        $other.StartsWith($normalized, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Output path overlaps the other host's reserved path: $Path."
    }
}

function Resolve-ClickItOutputDirectory {
    param([string] $RequestedPath, [string] $DefaultPath, [string] $OtherHostPath, [string] $RepoRoot)

    $path = if ($RequestedPath) { Resolve-ClickItFullPath $RequestedPath $RepoRoot } else { $DefaultPath }
    if (-not $path) { throw 'Output directory must not be blank.' }
    Assert-ClickItDistinctOutputPath $path $OtherHostPath
    if ((Test-Path -LiteralPath $path) -and -not (Test-Path -LiteralPath $path -PathType Container)) {
        throw "Expected an output directory, not a file: $path"
    }
    return $path
}

function Assert-ClickItTestArguments {
    param([string[]] $Arguments, $Context, [string] $ProjectPath)

    # The extra test arguments may set test/coverage options; they must not
    # select a second host or redirect a host's build graph into another tree.
    $reserved = 'ClickItHost|ClickItProductScope|exapiPackage|exilecore2Package|PoE2DevelopmentReferencePath|ClickItPoE2ReferencePath|BaseIntermediateOutputPath|IntermediateOutputPath|MSBuildProjectExtensionsPath|BaseOutputPath|OutputPath|OutDir|TargetPath'
    foreach ($argument in $Arguments) {
        if ($argument -match "^@" -or
            $argument -match '^(--property|[-/]p|[-/]property)$' -or
            $argument -match "(?:^|[:;,])(?:$reserved)\s*=" -or
            $argument -match '^(--results-directory|--output|-o|--artifacts-path)(?:$|[=:])') {
            throw "Test argument '$argument' overrides host routing or output paths. Use the runner's named parameters."
        }
        if ($argument -match '(?:^|[:;,])CoverletOutput\s*=([^;,]+)') {
            $coveragePath = Resolve-ClickItFullPath $Matches[1] (Split-Path -Parent $ProjectPath)
            Assert-ClickItDistinctOutputPath $coveragePath $Context.OtherResultsPath
        }
    }
}
