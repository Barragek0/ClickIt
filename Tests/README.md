# Tests Guide

This file covers the repo's current test conventions, local test commands, and coverage flow.

Keep tests small, deterministic, and readable. Prefer behavior-focused tests around the real owner instead of seam tests around wrappers or compatibility shims.

## Test Isolation Policy

The test project should stay separate from the main project as much as possible.

- Keep test helpers, builders, reflection helpers, and setup code in `Tests/`.
- Do not add `*ForTests` methods, test-only fields, test-only flags, or test-only branches to production code.
- Do not wire test execution into the main project build.
- If tests need access to internal members, configure that from the test/build side instead of hardcoding test hooks into runtime code.
- Prefer testing through real owners and stable runtime boundaries before reaching for reflection.

## Conventions

- Use `Tests/Shared/TestUtils/TestBuilders.cs` and the helpers under `Tests/Shared/TestUtils/` when you need shared setup.
- Prefer this access order when testing behavior:
	1. public API
	2. existing internal runtime or domain contracts
	3. test-side reflection helpers when there is no stable runtime contract
- Prefer parameterized tests such as `[DataTestMethod]` and `[DataRow(...)]` for small branch-heavy logic.
- Avoid calling ExileCore native methods in tests.
- Avoid wrapper-only tests when the same behavior is already covered through a stronger domain or application-level test.
- Keep test namespaces aligned with the runtime owner instead of flattening them into broad buckets.
- Put support fixtures in `Tests/Shared/TestUtils/` unless they are tightly coupled to one feature.

## Test layout

Place tests that apply to both hosts in `Tests/Shared`, PoE1-only tests in `Tests/PoE1`, and PoE2-only tests in `Tests/PoE2`. Each host compiles and runs the shared tests together with its own host-specific tests; the other host's folder is excluded. Shared tests run once for each host because they exercise separate builds and host references.

## Running Tests Locally

After copying the host DLLs as described in the root README, run the guarded script from the repository root:

```powershell
# PoE1
powershell -NoProfile -ExecutionPolicy Bypass -File Tests/Scripts/invoke-dotnet-test-with-memory-guard.ps1 -ClickItHost PoE1 -Configuration Debug

# PoE2
powershell -NoProfile -ExecutionPolicy Bypass -File Tests/Scripts/invoke-dotnet-test-with-memory-guard.ps1 -ClickItHost PoE2 -Configuration Debug
```

The normal `Test`, `Build and Test`, coverage, and CI entry points start a hidden sidecar monitor from `Tests/Scripts/memory-guard.ps1`. That sidecar watches combined `testhost*` memory, writes a temporary trip file if the threshold is exceeded, and the caller prints a memory-guard failure after `dotnet test` completes. Set `CLICKIT_TEST_MEMORY_THRESHOLD_MB` if you need to override the default `2048` MB threshold locally. This guard prevents your system from freezing in the case that a test is faulty and has a memory leak.

The **Build and Test** task in `.vscode/tasks.sample.json` builds and runs guarded tests for both hosts and verifies formatting. Copy the required DLLs into `ThirdParty/PoE1/` and `ThirdParty/PoE2/` as listed in the root README. Run **Build and Test: PoE1** or **Build and Test: PoE2** when only one host's references are available. Host-specific subfolders or a compatible flat `ThirdParty/` folder are selected automatically. Explicit package paths still take precedence. The encrypted CI bundles do not provide plaintext references to a normal checkout.

The build, guarded-test, and coverage scripts share `-ClickItHost PoE1|PoE2`, defaulting to PoE1. Use `-ExapiPackagePath` for an explicitly installed PoE1 reference folder and `-ExileCore2PackagePath` for PoE2. Both select the full product and the applicable regression graph. Do not supply both package paths or override host properties through extra test arguments. A passing build or test suite does not establish live host behavior.

The host contract checks remain isolated probes, not separate products. Shared behavioral and settings-isolation fixtures live in `Tests/Shared/Contract`; host-specific fixtures live under `Tests/PoE1` and `Tests/PoE2`. Tests link the appropriate host aliases from `Core/Globals/`. Replacement scheduler tests run only in PoE2 against the actual PoE2 product; PoE1 does not compile the replacement scheduler. Both DLLs are staged in `artifacts/Plugins/Compiled/ClickIt`; test results remain separate in `Tests/TestResults` and `Tests/TestResults-PoE2`. To customize a guarded test's results directory, use `-ResultsDirectory`; to customize build staging, use `-PluginOutputPath`.

## Coverage

The sample VS Code **Review Coverage** task invokes the coverage script with its supported configuration parameter. The script collects all coverage formats in one memory-guarded test run, restores the pinned ReportGenerator local tool, and generates its reports. A fresh checkout needs NuGet access for package and tool restore.

- Script: `Tests/Scripts/generate-coverage.ps1`

The script runs XPlat coverage, generates a ReportGenerator XML summary, and writes the usual outputs under `Tests/TestResults/`:

- `lcov.info`
- `coverage.cobertura.xml`
- `cov/Summary.xml`
- `missing-files.csv`
- `uncovered-lines.csv`

`uncovered-lines.csv` is the repo-local replacement for the transient VS Code Problems list produced by the Code Coverage extension. It is generated directly from `Tests/TestResults/lcov.info` and records one row per uncovered line with the same owner and message shape the Problems pane uses.

The script accepts `-Configuration`, `-ResultsDir`, and `-TopN`, plus the shared host selector and package options. One guarded test run uses the selected reference context and produces Cobertura, OpenCover and LCOV reports. Each host requires the local reference copies described in the root README if no installation path is supplied. Coverage runs the complete suite serially to avoid shared-state races in fixtures and instruments the ClickIt product. The current coverage run must produce its own LCOV file rather than borrowing an older report.

Run it with the declared parameters, for example:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ./Tests/Scripts/generate-coverage.ps1 -Configuration Debug
```

## Writing New Tests

- Prefer one clear Act step per test.
- Use existing builders and stubs before inventing new fixture layers.
- When runtime code moves, move the closest tests with it.
- When replacing a legacy wrapper API, move the test to the real owning domain instead of preserving the wrapper assertion.
- If a test needs special access, prefer test-side reflection or test-project build configuration over adding a production seam.
- If coverage is missing, target the most meaningful uncovered branches first instead of adding lots of narrow tests.
- When you are using the uncovered-lines list to plan or continue coverage work, refresh coverage first so `Tests/TestResults/uncovered-lines.csv` reflects the current run.

## ExileCore Notes

- Use `Tests/Shared/TestUtils/ExileCoreOpaqueFactory.cs` when you need an ExileCore object only as an opaque reference token in a test.
- Before assuming an ExileCore property is safe on an uninitialized object, inspect the type with `Tests/Shared/TestUtils/ExileCoreMetadataInspector.cs` and check the opaque-usage notes.
- Treat `LabelOnGround`, `Entity`, and `GameController` as unsafe by default when a test branch dereferences runtime-backed members such as `Label`, `ItemOnGround`, `DistancePlayer`, `Path`, `EntityListWrapper`, or nested UI state.
- Prefer testing through delegates, ports, and existing runtime contracts before trying to fabricate deep ExileCore graphs.
- If a branch still needs remote-memory-backed members, record the exact blocker and move sideways to a nearby branch unless a test-side builder can supply the required graph without touching production code.

## CI Notes

CI is currently defined in `.github/workflows/ci.yml`.

The workflow unlocks the reference bundles using the repository Actions secret. It runs the PoE1 coverage job and a separate dual-host build and test job that uploads both named DLLs. Secret-dependent jobs are skipped for pull requests from forks. See the workflow for its full steps and the root README for local reference setup.

Keep tests readable and small. A few sharp behavior tests are better than a pile of brittle seam tests.
