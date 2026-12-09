# ClickIt

[![CI](https://github.com/Barragek0/ClickIt/actions/workflows/ci.yml/badge.svg?branch=main&t=1730808000)](https://github.com/Barragek0/ClickIt/actions/workflows/ci.yml)

Path of Exile automation plugin for the [ExileCore / ExileAPI](https://www.ownedcore.com/forums/mmo/path-of-exile/poe-bots-programs/1000594-exileapi-3-23-beyond-plugin-framework.html) ecosystem. It clicks visible in-game labels — items, chests, shrines, strongboxes, essences, blight towers, and other supported mechanics — makes altar decisions from your configured settings and weights, and includes a debug UI to inspect exactly what it's doing.

## Features

- Click automation for supported in-game labels and mechanics
- Altar decision-making driven by configurable weights and settings
- Blight tower planning and building
- Safety-first: blocked-area checks, clickable-area validation, conservative fallbacks

## Quick Start

1. Install the ExileAPI host for your game.
2. Download the [latest ClickIt release](https://github.com/Barragek0/ClickIt/releases/latest).
3. Copy `ClickIt-PoE1.dll` for PoE1 or `ClickIt-PoE2.dll` for PoE2 into that host's `Plugins/Compiled/ClickIt` folder.
4. Launch the game and hold `F1` (default) to enable clicking.

ClickIt searches the full game window and clicks only visible points outside blocked UI regions. Off-screen targets are considered only by bounded pathfinding. Recommended first settings: **Click Frequency Target** ~`80` and **Lazy Mode** off until the basics look right. The PoE2 port is still being qualified; supported mechanics and in-game behavior can differ from PoE1. Each host saves its own settings.

## How It Works

ClickIt reads the game state, collects the labels and interactions available around you, filters out anything unsafe or not worth clicking, ranks the rest, and clicks only when the target passes the final safety checks.

## Troubleshooting

- **Not clicking** — verify the plugin is loaded in ExileAPI, you're holding the correct hotkey, and the targets are visible/clickable in game. Turn on the debug overlay to confirm what it sees. `Left-handed` should only be enabled when using a left-handed mouse.
- **Chest clicks feel off** — adjust `Chest Height Offset`.
- **Poor performance** — increase `Click Frequency Target` to reduce click attempts; target acquisition is limited to the game window and off-screen pathfinding has its own bounded search budget.

## For Developers

### Project layout

- `Core/` — plugin surfaces, lifecycle, composition, runtime hosts, settings composition
- `Features/` — domain behavior (`Click`, `Labels`, `Altars`, `Blight`, `Mechanics`, `Pathfinding`, ...)
- `Shared/` — cross-domain helpers (`Diagnostics`, `Game`, `Input`, `Math`)
- `UI/` — overlays, debug UI, introspection, settings panels
- `Tests/` — tests mirroring the runtime ownership structure

### Building and testing

On Windows, install the .NET 10 SDK and restore NuGet packages. Building and testing each game requires reference DLLs from that game's ExileAPI installation. The encrypted CI bundles cannot be used locally without the repository secret. Generated decompiled sources are not required.

For PoE1, use the directory containing `ExileCore.dll`, `GameOffsets.dll`, `ProcessMemoryUtilities.dll`, `Hexa.NET.ImGui.dll` and `HexaGen.Runtime.dll` from your ExileAPI installation. Set the `exapiPackage` environment variable to its absolute path or pass `-ExapiPackagePath` to the scripts. Alternatively, copy `ExileCore.dll`, `GameOffsets.dll` and `ProcessMemoryUtilities.dll` to `ThirdParty/`; the fallback build resolves the ImGui dependency separately. Do not commit the copied DLLs.

For PoE2, use the directory containing the DLLs in your ExileAPI2 installation, or copy these files from that directory into a separate local reference folder:

- `ExileCore2.dll`, `GameOffsets2.dll` and `ProcessMemoryUtilities.dll`
- `Hexa.NET.ImGui.dll` and `HexaGen.Runtime.dll`
- `MoreLinq.dll` and `Serilog.dll` for the full test suite

Keep the files from the same installation together. Point the build scripts to that directory using `-ExileCore2PackagePath`, or set the `exilecore2Package` environment variable to its absolute path. The scripts do not require copying the files into this repository. Without a valid folder, the PoE2 build and tests fail with an incomplete-reference error. Do not commit the plaintext host DLLs.

The two `ThirdParty/*-references.enc` files are intended for version control. GitHub Actions unlocks them with the separate `CLICKIT_POE2_REFERENCE_KEY` repository secret; the secret and plaintext DLLs must not be committed. Reference updates require a new encrypted bundle that matches the configured key. CI jobs that require this secret are skipped for pull requests from forks.

For VS Code, copy `.vscode/tasks.sample.json` to `.vscode/tasks.json`, set `exapiPackage` and `exilecore2Package` in your environment or in the respective tasks' `options.env`, and run **Build and Test**. The task builds and runs the guarded suites for both games, checks whitespace formatting, and stages their DLLs under `artifacts/Plugins/Compiled/ClickIt/` and `artifacts/Plugins/Compiled/ClickIt-PoE2/`. `-PluginOutputPath` controls the staged output directory.

The same workflow is available from PowerShell at the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tests/Scripts/invoke-build-and-test.ps1 `
  -SolutionPath ClickIt.sln `
  -TestProjectPath Tests/ClickIt.Tests.csproj `
  -Configuration Debug `
  -ExapiPackagePath 'C:\path\to\ExileAPI' `
  -PluginOutputPath artifacts/Plugins/Compiled/ClickIt `
  -BuildTool dotnet `
  -NoIncrementalBuild
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

powershell -NoProfile -ExecutionPolicy Bypass -File Tests/Scripts/invoke-build-and-test.ps1 `
  -ClickItHost PoE2 `
  -ExileCore2PackagePath 'C:\path\to\ExileAPI2' `
  -Configuration Debug `
  -BuildTool dotnet `
  -NoIncrementalBuild
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

dotnet format ClickIt.sln whitespace --verify-no-changes --verbosity quiet
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
```

The test memory guard defaults to 2048 MB and can be changed with `CLICKIT_TEST_MEMORY_THRESHOLD_MB`. Do not invoke `dotnet test` directly; use the guarded runner, the VS Code task, or the command above.

### Testing & coverage

- The sample **Review Coverage** task runs `Tests/Scripts/generate-coverage.ps1`; it restores the pinned ReportGenerator local tool and writes output under `Tests/TestResults/`.
- `Tests/README.md` documents the repo's testing conventions.

### Contributing

- Prefer merge-first changes inside the existing owner; no wrappers just to preserve an old shape.
- Feature logic in `Features/`, shared helpers in `Shared/`, UI in `UI/`.
- Update tests when behavior changes; keep test-only helpers inside `Tests/` (no `*ForTests` methods or test-only branches in the main project).
- If you move folders or namespaces, keep the project layout and ownership guidance in this README accurate.
- Follow the current structure.

## Credits

- **Arecurius0** — original pickit improvements that started this project
- **cheatingeagle / exapitools** — keeping ExileAPI up to date and functional
- **instantsc** — the Radar plugin that influenced the terrain/pathfinding structure
- **AI** — used for documentation, bug fixing (if I couldn't find a solution myself), refactoring / improving codebase structure, and all tests in the `Tests/` project. 3.30 Update: Using AI for more things generally to speed up development as I have less time to work on the plugin for the next few leagues.
