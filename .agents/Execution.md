# Execution and Workspace Management

## Process Setup

Follow the global-state safeguards in the agent instructions that apply to the current session. The environment disables .NET SDK and PowerShell telemetry by default.

## Validation Tools

The repository's PowerShell runners live in [Scripts/](../Scripts/). Run the commands below from the repository root.

| Task | Example command |
| --- | --- |
| [Run unit tests and collect coverage](../README.md#tests) | `./Scripts/Run-Tests.ps1` |
| [Test the NuGet packages as a consumer](../DotNet/Tests/Pug.IntegrationTests/README.md) | `./Scripts/Run-IntegrationTests.ps1` |
| [Publish and run the Native AOT test consumer](../README.md#tests) | `./Scripts/Run-NativeAotTests.ps1` |
| [Run performance benchmarks](../README.md#performance-tests) | `./Scripts/Run-PerfTests.ps1 '*Parser*'` |
| [Build a NuGet package](../README.md#nuget-packages) | `./Scripts/Create-NuGetPackages.ps1 Pug`, `./Scripts/Create-NuGetPackages.ps1 Pug.Tooling.Common`, or `./Scripts/Create-NuGetPackages.ps1 Pug.Tooling.Cli` |
| [Build the documentation sites](../README.md#documentation) | `./Scripts/Build-Docs.ps1` |

- Before starting a selected check, confirm only its required SDK, runtime, tool, and native prerequisites using the documented configuration.
- Use documented tools and checked-in runners with their supported filters, framework selections, and restore steps. Do not bypass their behavior with wrappers, shims, aliases, command-resolution overrides, substitute runners, or weakened checks.
- Ordinary project dependency restore is permitted through the existing repository configuration within the global-state safeguards.

### Missing Prerequisites

- If a prerequisite is missing, stop that check. Promptly report the missing prerequisite, the exact check left unverified, and the resulting gap. Continue independent checks that can run.
- Download or assemble missing toolchains, runtimes, native libraries, or validation tools only when the user explicitly requests that setup.

## Build Checks

- When a build is needed, run `dotnet build '<solution-or-project>' --configuration Debug --verbosity normal`.
- If you suspect a build server or its cached state is causing a failure, retry with `--disable-build-servers`.
- Choose the smallest project and framework set that covers the identified impact; use `Pug.slnx` only when a solution-wide build is warranted. Use `--framework` to select a target when appropriate.
- Use `--configuration Release` for a Release build. Without a framework selection, each project builds its declared target frameworks; solution builds also follow the solution's configuration mappings.

## Workspace Reuse and Cleanup

Keep project output and artifact paths stable across runs. Change or override those paths only when the task calls for a different layout.

- Run the [repository runners](#validation-tools) and other commands that write to shared paths, including builds and formatting, sequentially in the current checkout. Project outputs go in `BIN`, intermediates in `OBJ`, and repository-local NuGet packages in `DotNet/PACKAGES`.
- Results go under `Artifacts` in `Build`, `Tests`, `IntegrationTests`, `BenchmarkDotNet`, `NuGet`, and `docs`. Copy any results you need to keep before a later run overwrites them.
- For a fresh build, limit cleanup to the `BIN`, `OBJ`, and `DotNet/PACKAGES` directories. Before deleting a directory, verify its resolved path and confirm no active process or other task uses it.

## Formatting

- After implementation and required review fixes, run `dotnet format Pug.slnx --include <changed C# files>` for changed C# files.
