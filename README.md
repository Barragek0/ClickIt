# ClickIt

[![CI](https://github.com/Barragek0/ClickIt/actions/workflows/ci.yml/badge.svg?branch=main&t=1730808000)](https://github.com/Barragek0/ClickIt/actions/workflows/ci.yml)

Path of Exile automation plugin for the [ExileCore / ExileAPI](https://www.ownedcore.com/forums/mmo/path-of-exile/poe-bots-programs/1000594-exileapi-3-23-beyond-plugin-framework.html) ecosystem. It clicks visible in-game labels — items, chests, shrines, strongboxes, essences, blight towers, and other supported mechanics — makes altar decisions from your configured settings and weights, and includes a debug UI to inspect exactly what it's doing.

## Quick Start

1. Install ExileAPI. [PoE1 (free)](https://github.com/exApiTools/ExileApi-Compiled/releases/) [PoE2 (paid)](https://discord.gg/eMmeSyqEA3)
2. Download the [latest ClickIt release](https://github.com/Barragek0/ClickIt/releases/latest). `ClickIt-PoE1.dll` for PoE1, `ClickIt-PoE2.dll` for PoE2.
3. Copy the dll into the `Plugins/Compiled/ClickIt` folder.
4. Launch the game and hold `F1` (default) to enable clicking.

ClickIt searches the game window and clicks visible points outside blocked UI regions. Off-screen targets are considered by bounded pathfinding. Start with **Click Frequency Target** at `80 ms` and **Lazy Mode** off until the basics look right. Supported mechanics and behavior differ between PoE1 and PoE2. Each ExileAPI installation saves its own settings.

## Troubleshooting

- **Not clicking** — verify the plugin is loaded in ExileAPI, you're holding the correct hotkey, and the targets are visible/clickable in game. Turn on the debug overlay to confirm what it sees. `Left-handed` should only be enabled when using a left-handed mouse.
- **Poor performance** — increase `Click Frequency Target` to reduce click attempt frequency; you can also enable 'Search Radius' and lower the value. This will allow the plugin to search within a radius of your player, rather than searching across the full screen for things to click.
- **Overlay lagging** — This is normally caused by a lack of GPU headroom / high GPU usage in both PoE1 and PoE2. I'd recommend using a tool like PoENullEffects or PoESmoother to reduce the graphical demand of the game.You could also try downloading Process Lasso, setting Loader.exe's GPU priority to High and keeping the game priority at Normal. Finally, you can use Frame Generation by going to your Nvidia/AMD settings and enabling Smooth Motion / AMD Fluid Motion Frames which will reduce the demand on your GPU significantly. Besides these three mitigations, unfortunately, the only other solution is to buy a better GPU.

## For Developers

### Project layout

- `Core/` — plugin surfaces, lifecycle, composition, runtime hosts, settings composition
- `Features/` — domain behavior (`Click`, `Labels`, `Altars`, `Blight`, `Mechanics`, `Pathfinding`, ...)
- `Shared/` — cross-domain helpers (`Diagnostics`, `Game`, `Input`, `Math`)
- `UI/` — overlays, debug UI, introspection, settings panels
- `Tests/` — shared and host-specific tests

Host-specific source files live beside their shared owners and use `.PoE1.cs` or `.PoE2.cs` suffixes where a host-specific implementation is needed.

### Building and testing

1. On Windows, install the .NET 10 SDK. From the repository root, check the SDK and refresh NuGet's download cache:

   ```powershell
   dotnet --list-sdks
   dotnet nuget list source --configfile nuget.config
   dotnet nuget locals http-cache --clear
   ```

   The repository's `nuget.config` already enables nuget.org. The build commands below restore the required packages automatically.
2. Create the folder for each game you want to build, then copy these DLLs from that game's ExileAPI installation:

   - `ThirdParty/PoE1/`: `ExileCore.dll`, `GameOffsets.dll`, `ProcessMemoryUtilities.dll`, `Hexa.NET.ImGui.dll`, `HexaGen.Runtime.dll`.
   - `ThirdParty/PoE2/`: `ExileCore2.dll`, `GameOffsets2.dll`, `ProcessMemoryUtilities.dll`, `Hexa.NET.ImGui.dll`, `HexaGen.Runtime.dll`, `MoreLinq.dll`, `Serilog.dll`.

   You only need the DLLs for the games you build. Keep each game's files from the same installation. These local DLLs are ignored by Git; the encrypted bundles are for CI.

3. Choose how to build and test:

   **VS Code:** Copy `.vscode/tasks.sample.json` to `.vscode/tasks.json`. Run **Build and Test: PoE1** or **Build and Test: PoE2** for one game, or **Build and Test** for both and a whitespace check.

   **PowerShell:** From the repository root, run the command for each game you want to build:

   ```powershell
   # PoE1 only
   powershell -NoProfile -ExecutionPolicy Bypass -File Tests/Scripts/invoke-build-and-test.ps1 -ClickItHost PoE1 -Configuration Debug -BuildTool dotnet -NoIncrementalBuild

   # PoE2 only
   powershell -NoProfile -ExecutionPolicy Bypass -File Tests/Scripts/invoke-build-and-test.ps1 -ClickItHost PoE2 -Configuration Debug -BuildTool dotnet -NoIncrementalBuild
   ```

Each command builds the plugin and runs the shared and selected game's tests. Check that it exits successfully. To check formatting, run `dotnet format ClickIt.sln whitespace --verify-no-changes --verbosity quiet`.

The DLLs are staged in `artifacts/Plugins/Compiled/ClickIt/` for both games. To use an installation directly instead of copying references, pass `-ExapiPackagePath` for PoE1 or `-ExileCore2PackagePath` for PoE2. A compatible flat `ThirdParty/` folder also works, but use separate folders if shared DLL versions differ. When ExileAPI builds the plugin from source, its `exapiPackage` (PoE1) or `exilecore2Package` (PoE2) takes priority over local references.

Tests run through a memory guard, which defaults to 2048 MB and can be configured with `CLICKIT_TEST_MEMORY_THRESHOLD_MB`. Use the guarded scripts rather than invoking `dotnet test` directly. Builds and tests do not prove live-game behavior.

### Testing & coverage

- The sample **Review Coverage** task runs `Tests/Scripts/generate-coverage.ps1`; it restores the pinned ReportGenerator local tool and writes output under `Tests/TestResults/`.
- `Tests/README.md` documents the repo's testing conventions.
- GitHub CI runs separate PoE1 and PoE2 jobs and uploads each successful build DLL, test results and coverage reports as Actions artifacts.

### Expedition offsets

The **Sync Expedition offsets** workflow is scheduled every 10 minutes. It reads the constants from one resolved commit on AutoExpedition's public `main` branch and pushes a changed offsets file to the default branch after the guarded PoE2 build and test pass. Only the publication job has repository write permission. An incompatible layout stops the run before publication. Run `Tests/scripts/sync-expedition-offsets.ps1` to check locally, or pass `-SourcePath` with an AutoExpedition `Offsets.cs` checkout to work offline.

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
