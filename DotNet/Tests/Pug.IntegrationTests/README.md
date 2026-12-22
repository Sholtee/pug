# Pug.NET integration tests

These tests verify the consumer experience against a freshly built NuGet package, including its source generator, dependencies, and `buildTransitive` properties. They intentionally use a `PackageReference`; `Pug.Tests` uses a `ProjectReference` for unit testing the current source tree.

## Running

From the repository root, run:

```powershell
./Scripts/Run-IntegrationTests.ps1
```

Use `./Scripts/Run-IntegrationTests.ps1 -Framework net10.0` to restore, build, and run only the .NET 10 consumer tests. This leaves the library package's target framework unchanged. Omit `-Framework` to test all configured frameworks.

Integration tests run without coverage. `Scripts/Run-Tests.ps1` runs unit tests and collects their coverage independently. The managed integration and [Native AOT](../../../README.md#tests) jobs can run in parallel after dependency cache setup. Pull requests run both suites on Windows and Linux. Master publishes artifacts after both Windows jobs pass.

The integration project is intentionally outside `Pug.slnx`. Visual Studio and `dotnet test Pug.slnx` run the ordinary solution without preparing a local package. Direct integration-project restore, build, or test commands fail with an instruction to use the runner.

## Execution

Each invocation reuses `BIN`, `OBJ`, and `DotNet/PACKAGES`, with its local feed under `OBJ/Pug.IntegrationTests/Package`, and executes four steps in order:

1. Refresh the local feed and remove the previously cached Pug.NET package, then pack `DotNet/Src/Pug` in Release mode into that feed. Other cached dependencies are retained.
2. Restore the integration project using `Version="*-*"`, mapped exclusively to that feed. The feed contains only the freshly packed Pug.NET version; the wildcard accepts both stable and prerelease versions.
3. Build the selected test framework, or all applicable frameworks, in Debug with `--no-restore`.
4. Run the built tests with `--no-build --no-restore`.

The managed suite runs on `netcoreapp3.1`, `net10.0`, and `net11.0`, with `net48` also included on Windows. The runner stops on the first failed step.

JUnit results are retained per framework in `Artifacts/IntegrationTests`. Run helpers sequentially within a checkout; copy results before another invocation if they must be preserved.
