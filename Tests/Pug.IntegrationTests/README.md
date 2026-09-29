# Pug integration tests

These tests verify the consumer experience against a freshly built NuGet package, including its source generator, dependencies, and `buildTransitive` properties. They intentionally use a `PackageReference`; `Pug.Tests` uses a `ProjectReference` for unit testing the current source tree.

## Running

From the repository root, run:

```powershell
./Scripts/Run-IntegrationTests.ps1
```

Add `-Coverage` to collect coverage. `Scripts/Run-Tests.ps1` runs both unit and integration tests with coverage and generates the combined report. Both CI test workflows run the integration stage explicitly, either directly or through `Run-Tests.ps1`.

The integration project is intentionally outside `Pug.slnx`. Visual Studio and `dotnet test Pug.slnx` run the ordinary solution without preparing a local package. Direct integration-project restore, build, or test commands fail with an instruction to use the runner.

## Execution

Each invocation creates a fresh workspace under `.dotnet/integration-tests/<run-id>` and executes four steps in order:

1. Pack `Src/Pug` in Release mode into the run's local feed.
2. Restore the integration project using `Version="*-*"`, mapped exclusively to that feed. The feed contains only the freshly packed Pug version; the wildcard accepts both stable and prerelease versions.
3. Build all applicable test frameworks in Debug with `--no-restore`.
4. Run the built tests with `--no-build --no-restore`.

Windows runs `net48`, `netcoreapp3.1`, and `net10.0`; other platforms run the two .NET Core/.NET frameworks. The runner stops on the first failed step.

The runner copies `Scripts/Run-IntegrationTests.NuGet.Config` into the run directory so its relative `feed` source resolves there. The feed, extracted-package cache, and both projects' intermediate and binary output directories belong to that invocation. No package is rebuilt over an older run or removed from a shared cache. Package preparation does not run inside restore or Visual Studio design-time builds.

JUnit results are retained per framework in `Artifacts/IntegrationTests/<run-id>`, alongside coverage when requested. The runner prints both paths and retains the workspace even after failures for diagnosis. Old integration workspaces can be removed from `.dotnet/integration-tests` when no integration run is active. The full `Run-Tests.ps1` workflow clears `Artifacts`, `BIN`, and `OBJ` first; run it without concurrent builds, tests, or packaging in the same checkout.
