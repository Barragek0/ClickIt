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

On Windows, install the .NET 10 SDK and make NuGet available. Copy the following DLLs from the ExileAPI installation for each game you want to build. You do not need the other game's files for a single-host build.

- `ThirdParty/PoE1/`: `ExileCore.dll`, `GameOffsets.dll`, `ProcessMemoryUtilities.dll`, `Hexa.NET.ImGui.dll`, `HexaGen.Runtime.dll`.
- `ThirdParty/PoE2/`: `ExileCore2.dll`, `GameOffsets2.dll`, `ProcessMemoryUtilities.dll`, `Hexa.NET.ImGui.dll`, `HexaGen.Runtime.dll`, `MoreLinq.dll`, `Serilog.dll`.

Create the folders if necessary. Files from one host must come from the same installation. A flat `ThirdParty/` folder also works if the shared DLL filenames are compatible with both hosts; use separate folders if their versions differ. The plaintext DLLs are ignored by Git. The encrypted `*-references.enc` bundles are for CI and do not provide local references without the repository secret.

In VS Code, copy `.vscode/tasks.sample.json` to `.vscode/tasks.json`, then run **Build and Test: PoE1**, **Build and Test: PoE2**, or **Build and Test** for both and whitespace verification. The combined task needs both reference sets. Each host's output is staged in `artifacts/Plugins/Compiled/ClickIt/` or `artifacts/Plugins/Compiled/ClickIt-PoE2/`.

From any editor, use PowerShell in the repository root. Each command builds the selected host and runs its shared and host-specific tests through the memory guard:

```powershell
# PoE1 only
powershell -NoProfile -ExecutionPolicy Bypass -File Tests/Scripts/invoke-build-and-test.ps1 -ClickItHost PoE1 -Configuration Debug -BuildTool dotnet -NoIncrementalBuild

# PoE2 only
powershell -NoProfile -ExecutionPolicy Bypass -File Tests/Scripts/invoke-build-and-test.ps1 -ClickItHost PoE2 -Configuration Debug -BuildTool dotnet -NoIncrementalBuild
```

Run both commands to build and test both games; check that each exits successfully. To verify formatting, run `dotnet format ClickIt.sln whitespace --verify-no-changes --verbosity quiet`. The scripts also accept `-ExapiPackagePath` or `-ExileCore2PackagePath` for references outside the repository. Explicit host paths take precedence over `ThirdParty`. Generated decompiled sources are not needed.

The memory guard defaults to 2048 MB and can be configured with `CLICKIT_TEST_MEMORY_THRESHOLD_MB`. Use the guarded scripts rather than invoking `dotnet test` directly. Builds and tests do not prove live-game behavior.

### Releases and PluginUpdater

The [manual release workflow](.github/workflows/release.yml) accepts a target, tag, title, GitHub Markdown notes and latest/prerelease choice. It builds and tests both hosts before publishing the two DLLs, and appends GitHub-generated release notes. GitHub supplies source archives automatically. The workflow and host compatibility still require the final hosted and in-game verification.

PluginUpdater installs source from `https://github.com/Barragek0/ClickIt` and tracks a Git branch; it does not select a release DLL by name. During port development the explicit branch URL is `https://github.com/Barragek0/ClickIt/tree/poe2-port`. The intended final URL is the repository default branch after the port is merged. Existing source installs must track the branch containing the port; independently installed compiled copies may need removal to avoid duplicate loading. Production update and reload behavior remains to be verified in both hosts.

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
