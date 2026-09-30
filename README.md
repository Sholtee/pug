# PUG [![NuGet Version](https://img.shields.io/nuget/v/Pug.NET)](https://www.nuget.org/packages/Pug.NET) ![Tests](https://sholtee.github.io/pug/badges/tests-badge.svg) [![Coverage](https://sholtee.github.io/pug/badges/coverage-badge.svg)](https://sholtee.github.io/pug/CoverageReport/)

## Directory Structure

```text
pug/
|-- .github/
|   `-- workflows/                         GitHub Actions workflows
|-- .dotnet/                               Ignored local test workspaces
|   |-- tests/                             Unit test workspaces by run ID
|   |-- integration-tests/                 Package integration workspaces by run ID
|   `-- perf-tests/                         Performance workspaces by run ID
|-- Artifacts/                             Generated output
|   |-- Tests/                             Unit results and combined coverage reports by run ID
|   |-- IntegrationTests/                  Package integration results by run ID
|   `-- BenchmarkDotNet/                    Performance logs and reports by run ID
|-- Scripts/                               Build, packaging, docs, test, perf, and helper scripts
|-- Src/                                   Main source code
|   `-- Pug/                               Library project
|       |-- Doc/                           DocFX documentation sources
|       |   `-- templates/                 Material theme and PUG-specific DocFX customization
|       |-- Private/                       Internal implementation details
|       |   |-- ASTLowerer/                Pug AST lowering into C# syntax
|       |   |   `-- Rules/                 Concrete parser-node lowering modules
|       |   |-- CodeAnalysis/              Shared Roslyn syntax, symbol, and diagnostic helpers
|       |   |-- Compilation/               Runtime compilation and assembly reference collection
|       |   |-- Composition/               Template resolution and eager token composition
|       |   |-- Lexer/                     Lexer orchestration, modes, state, and token rules
|       |   |-- Parser/                    Parser design and implementation
|       |   |-- Runtime/                   Runtime helper implementations
|       |   `-- SourceGeneration/          Compile-time template generation and catalog emission
|       |-- Properties/                    Shared project resources
|       `-- Public/                        Public API surface
|           |-- Compilation/               Runtime compilation API
|           `-- Exceptions/                Public exception types
`-- Tests/                                 Unit, integration, and performance test projects
    |-- Pug.IntegrationTests/              Console-run consumer tests against a freshly built NuGet package
    |   `-- PugFiles/                      Templates compiled by the source generator during the build
    |-- Pug.Perf/                          BenchmarkDotNet performance harness
    |   `-- PugFiles/                      Representative benchmark inputs
    `-- Pug.Tests/                         Unit tests
        |-- ASTLowerer/                    AST lowering tests
        |   |-- CSharpFiles/               Expected generated C# snapshots
        |   |-- PugFiles/                  Complete templates for C# generation and compilation tests
        |   `-- Rules/                     Concrete lowering rule tests
        |-- CodeAnalysis/                  Shared Roslyn helper tests
        |-- Compilation/                   Generated-code compilation, runtime compilation, and reference collection tests
        |   `-- PugFiles/
        |       `-- SourceMapping/         Source-mapping inputs and expected diagnostic snapshots
        |-- Composition/                   Template source composition tests
        |   `-- PugFiles/                  Physical-file resolver and template-composition fixtures
        |       `-- TemplateComposer/      Template composition scenarios
        |           |-- Extends/           Template inheritance scenarios
        |           |-- Includes/          Template inclusion scenarios
        |           `-- Mixed/             Combined inclusion and inheritance scenarios
        |-- Lexer/                         Lexer registration, state, token, and orchestration tests
        |   `-- PugFiles/                  File-based lexer inputs and expected JSON snapshots
        |-- Parser/                        Parser IR and diagnostic snapshot tests
        |   `-- PugFiles/                  Parser inputs and expected IR JSON snapshots
        |-- Pug/                           End-to-end compilation and rendering tests
        |   `-- PugFiles/                  Pug inputs and expected HTML snapshots
        |-- Runtime/                       Runtime helper tests
        `-- SourceGeneration/              Source generator and template catalog emitter tests
            |-- CSharpFiles/               Expected generated C# snapshots
            `-- PugFiles/                  Source generation fixtures
                |-- Consuming/             C# consumers, templates, and expected rendered HTML
                `-- Invalid/               Malformed template cases and expected diagnostics
```

## Projects

- `Src/Pug/Pug.csproj`: library project targeting `netstandard2.0` and `netstandard2.1`.
- `Tests/Pug.Tests/Pug.Tests.csproj`: NUnit unit test project.
- `Tests/Pug.IntegrationTests/Pug.IntegrationTests.csproj`: NUnit consumer tests that compile and render source-generated templates using a freshly built NuGet package; run separately from the solution.
- `Tests/Pug.Perf/Pug.Perf.csproj`: BenchmarkDotNet harness for performance tests.

## Tests

Run `./Scripts/Run-Tests.ps1` for unit and package integration tests with a combined coverage report. Run `./Scripts/Run-IntegrationTests.ps1` for package integration tests only, or add `-Coverage` to collect their coverage.

Unit test builds and package caches are isolated under `.dotnet/tests/<run-id>`, with separate intermediate directories for each project. Unit JUnit results are retained per project and framework under `Artifacts/Tests/<run-id>`, alongside coverage and the combined `CoverageReport`. Integration workspaces and results remain under `.dotnet/integration-tests/<run-id>` and `Artifacts/IntegrationTests/<run-id>`. Coverage is combined only from the current run.

The integration project is outside `Pug.slnx`; Visual Studio and `dotnet test Pug.slnx` do not run it. The console runner packs, restores, builds, and tests in sequence using a fresh package feed, cache, and build directories for each invocation. See [the integration-test README](Tests/Pug.IntegrationTests/README.md) for output locations and cleanup.

## Performance tests

Run `./Scripts/Run-PerfTests.ps1 "*Parser*"` for a focused benchmark run, or omit the filter to run all benchmarks. Add `-inProcess` to enable BenchmarkDotNet's in-process job.

The runner accepts `-RunId`, for example `./Scripts/Run-PerfTests.ps1 "*Parser*" -RunId local-perf`; otherwise it generates a GUID.

Remove a finished run's workspace and results directories manually when no longer needed.

## Documentation

Build the documentation with `./Scripts/Build-Docs.ps1`. To build it and open the Pug documentation in a local preview, run `./Scripts/Build-Docs.ps1 -Serve Pug`; press Ctrl+C to stop the preview server.
