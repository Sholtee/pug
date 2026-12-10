# PUG [![NuGet Version](https://img.shields.io/nuget/v/Pug.NET)](https://www.nuget.org/packages/Pug.NET) ![Tests](https://sholtee.github.io/pug/badges/tests-badge.svg) [![Coverage](https://sholtee.github.io/pug/badges/coverage-badge.svg)](https://sholtee.github.io/pug/CoverageReport/)

## Directory Structure

```text
pug/
|-- .agents/                                   Repository instructions and task-specific guides
|-- .github/
|   |-- actions/                               Shared GitHub Actions setup
|   |   |-- setup-nuget/                       Cached project and tool package restore
|   |   `-- setup-resvg/                       Cached package-icon renderer setup
|   `-- workflows/                             GitHub Actions workflows
|-- Artifacts/                                 Generated output
|   |-- Build/                                 Build logs
|   |-- Tests/                                 Unit results and coverage reports
|   |-- IntegrationTests/                      Package integration results
|   |-- BenchmarkDotNet/                       Performance logs and reports
|   |-- NuGet/                                 NuGet and symbol packages
|   `-- docs/                                  Documentation sites
|-- BIN/                                       Build outputs
|-- Docker/                                    Container configurations
|   `-- Codex/                                 Browser-accessible Codex desktop container
|       `-- Image/                             Image build, startup, and diagnostic helpers
|-- Docs/                                      Shared DocFX site for Pug and pugc
|   `-- templates/                             DocFX themes and PUG-specific customization
|       |-- docfx-material/                    Upstream Material theme (Git submodule)
|       `-- pug/                               PUG styles and navbar configuration
|-- DotNet/                                    .NET projects and shared build settings
|   |-- PACKAGES/                              Restored NuGet packages
|   |-- Src/                                   Main source code
|   |   |-- Pug.Tooling.Cli/                   pugc command-line renderer and tool package
|   |   |-- Pug.Tooling.Common/                Filter provider API and shared tool helpers
|   |   |-- Pug.Tooling.Ipc/                   Local IPC host and wire protocol
|   |   `-- Pug/                               Library project
|   |       |-- Private/                       Internal implementation details
|   |       |   |-- ASTLowerer/                Pug AST lowering into C# syntax
|   |       |   |   `-- Rules/                 Concrete parser-node lowering modules
|   |       |   |-- CodeAnalysis/              Shared Roslyn syntax, symbol, and diagnostic helpers
|   |       |   |-- Compilation/               Runtime compilation and assembly reference collection
|   |       |   |-- Composition/               Template resolution and eager token composition
|   |       |   |-- Lexer/                     Lexer orchestration, modes, state, and token rules
|   |       |   |-- Parser/                    Parser design and implementation
|   |       |   |-- Polyfills/                 Language support and runtime compatibility types
|   |       |   |-- Runtime/                   Runtime helper implementations
|   |       |   `-- SourceGeneration/          Compile-time template generation and catalog emission
|   |       |-- Properties/                    Shared project resources
|   |       `-- Public/                        Public API surface
|   |           `-- Compilation/               Runtime compilation API and diagnostic results
|   `-- Tests/                                 Unit, integration, and performance test projects
|       |-- Common/                            Source files shared by test projects
|       |-- Pug.Tooling.Cli.Tests/             pugc command-line rendering and provider tests
|       |-- Pug.Tooling.Common.Tests/          Shared file rendering, filter provider, and path comparison tests
|       |-- Pug.Tooling.Ipc.Tests/             IPC host and protocol tests
|       |   `-- PugFiles/                      Templates for IPC compilation and rendering tests
|       |-- Pug.IntegrationTests/              Console-run consumer tests against a freshly built NuGet package
|       |   |-- JsonFiles/                     JSON model inputs loaded by the integration tests
|       |   `-- PugFiles/                      Templates compiled by the source generator during the build
|       |-- Pug.NativeAotTests/                Native AOT consumer of the freshly built package
|       |   `-- PugFiles/                      Statically typed templates compiled into the executable
|       |-- Pug.Perf/                          BenchmarkDotNet performance harness
|       |   `-- PugFiles/                      Representative benchmark inputs
|       `-- Pug.Tests/                         Unit tests
|           |-- ASTLowerer/                    AST lowering tests
|           |   |-- CSharpFiles/               Expected generated C# snapshots
|           |   `-- Rules/                     Concrete lowering rule tests
|           |-- CodeAnalysis/                  Shared Roslyn helper tests
|           |-- Compilation/                   Generated-code compilation, runtime compilation, and reference collection tests
|           |   |-- CSharpFiles/               Expected generated C# snapshots
|           |   `-- PugFiles/                  Complete templates for C# generation and compilation tests
|           |       `-- SourceMapping/         Source-mapping inputs and expected diagnostic snapshots
|           |-- Composition/                   Template source composition tests
|           |   `-- PugFiles/                  Physical-file resolver and template-composition fixtures
|           |       `-- TemplateComposer/      Template composition scenarios
|           |           |-- Extends/           Template inheritance scenarios
|           |           |-- Includes/          Template inclusion scenarios
|           |           `-- Mixed/             Combined inclusion and inheritance scenarios
|           |-- Lexer/                         Lexer registration, state, token, and orchestration tests
|           |   `-- PugFiles/                  File-based lexer inputs and expected JSON snapshots
|           |-- Parser/                        Parser IR and diagnostic snapshot tests
|           |   `-- PugFiles/                  Parser inputs and expected IR JSON snapshots
|           |-- Polyfills/                     Internal language compatibility tests
|           |-- Pug/                           End-to-end compilation and rendering tests
|           |   `-- PugFiles/                  Pug inputs and expected HTML snapshots
|           |       `-- Dynamic/               Templates, JSON models, and HTML snapshots for dynamic rendering
|           |-- Runtime/                       Runtime helper tests
|           `-- SourceGeneration/              Source generator and template catalog emitter tests
|               |-- CSharpFiles/               Expected generated C# snapshots
|               `-- PugFiles/                  Source generation fixtures
|                   |-- Consuming/             C# consumers, templates, and expected rendered HTML
|                   `-- Invalid/               Malformed template cases and expected diagnostics
|-- Node/                                      Shared TypeScript, ESLint, and npm build settings
|   |-- Src/                                   Node.js projects
|   |   `-- Pug.NodeSdk/                       Node.js SDK for compiling and rendering through the IPC host
|   |       `-- src/                           TypeScript SDK sources
|   `-- Tests/                                 Node.js tests
|       `-- Pug.NodeSdk.Tests/                 Node.js SDK, transport, and host lifecycle tests
|           |-- PugFiles/                      Templates for Node.js SDK integration tests
|           `-- src/                           Vitest suites, helpers, and TypeScript consumer fixture
|-- OBJ/                                       Build and documentation intermediates and cached build tools
`-- Scripts/                                   Build, packaging, docs, test, perf, and helper scripts
```

## Projects

- `DotNet/Src/Pug/Pug.csproj`: library project targeting `netstandard2.0`.
- `Node/Src/Pug.NodeSdk/Pug.NodeSdk.esproj` builds the [Node.js SDK](Node/Src/Pug.NodeSdk/README.md) with a framework-dependent IPC host under `BIN/<Configuration>/Pug.NodeSdk/` for all supported platforms.
- `DotNet/Src/Pug.Tooling.Cli/Pug.Tooling.Cli.csproj`: builds the `Pug.NET.Cli` tool package that provides the `pugc` command.
- `DotNet/Src/Pug.Tooling.Common/Pug.Tooling.Common.csproj` builds the `Pug.Tooling.Common` NuGet package for provider authors. The CLI and IPC host share its provider loader and file renderer.
- `DotNet/Src/Pug.Tooling.Ipc/Pug.Tooling.Ipc.csproj` builds the local host for compiling and rendering templates over JSON-RPC. See the [IPC host guide](DotNet/Src/Pug.Tooling.Ipc/README.md).
- `Node/Tests/Pug.NodeSdk.Tests/Pug.NodeSdk.Tests.esproj` runs the SDK, IPC, and TypeScript consumer tests with Vitest.
- `DotNet/Tests/Pug.Tests/Pug.Tests.csproj`: NUnit unit tests for the library.
- `DotNet/Tests/Pug.Tooling.Cli.Tests/Pug.Tooling.Cli.Tests.csproj`: NUnit unit tests for the command-line tool on .NET 11.
- `DotNet/Tests/Pug.Tooling.Common.Tests/Pug.Tooling.Common.Tests.csproj` tests file rendering, provider creation and registration, assembly loading, and filesystem path comparison.
- `DotNet/Tests/Pug.Tooling.Ipc.Tests/Pug.Tooling.Ipc.Tests.csproj` exercises the wire protocol and host on .NET 11.
- `DotNet/Tests/Pug.IntegrationTests/Pug.IntegrationTests.csproj`: NUnit consumer tests that compile and render source-generated templates using a freshly built NuGet package; run separately from the solution.
- `DotNet/Tests/Pug.NativeAotTests/Pug.NativeAotTests.csproj` publishes and runs source-generated templates as a standalone native executable.
- `DotNet/Tests/Pug.Perf/Pug.Perf.csproj`: BenchmarkDotNet harness for performance tests.

## Codex in Docker

See the [container setup instructions](Docker/Codex/README.md) to use the Codex desktop interface in your browser, with the app running in Docker against this checkout.

## Builds and helper state

Run `dotnet build Pug.slnx --configuration Debug` to build the solution in Debug, or use `--configuration Release` for Release. The [Node.js SDK build instructions](Node/Src/Pug.NodeSdk/README.md#build-and-run) list the supported Node.js versions and npm requirement.

Both ecosystems share `BIN` and `OBJ` at the repository root. .NET projects restore NuGet packages to `DotNet/PACKAGES`. Node.js projects share the build tools in `Node/node_modules` and install project-specific dependencies locally.

GitHub Actions caches `DotNet/PACKAGES` and the local tools' NuGet packages by operating system, architecture, and dependency inputs. Concrete external dependency versions allow unchanged inputs to reuse the same cache across days. Each job restores the solution and tool manifest before saving the cache, so later build or test failures do not discard downloaded dependencies. Older caches supply unchanged packages when inputs change; restore still resolves declared dependencies and runs NuGet audits on cache hits. The `master` workflow seeds Linux as well as Windows caches for pull requests. The integration runner builds and restores its own fresh Pug package after cache setup.

Run helpers sequentially within a checkout. Results use stable paths under `Artifacts` and may be replaced by later invocations; copy results you need to preserve before rerunning a helper.

## NuGet packages

Run `./Scripts/Create-NuGetPackages.ps1 <project>` to write the package and symbols to `Artifacts/NuGet`.

| Project | Package | Use |
| --- | --- | --- |
| `Pug` | `Pug.NET` | Compile and render templates. |
| `Pug.Tooling.Common` | `Pug.Tooling.Common` | Implement and register filter providers for the CLI, IPC host, or an application. |
| `Pug.Tooling.Cli` | `Pug.NET.Cli` | Install the `pugc` command. |

## Tests

Run `./Scripts/Run-Tests.ps1` to run the .NET unit tests and the Node.js SDK Vitest suite. The runner builds the Debug SDK bundle and combines .NET and TypeScript coverage in `Artifacts/Tests/CoverageReport/index.html`. Run `./Scripts/Run-IntegrationTests.ps1` separately for package integration tests without coverage.

To run the Node.js tests separately, follow the [SDK test instructions](Node/Src/Pug.NodeSdk/README.md#tests).

For a focused unit run, use `./Scripts/Run-Tests.ps1 -Filter 'FullyQualifiedName~Pug.Parser.Tests.ParserTests' -Framework net10.0`. `-Filter` accepts a `dotnet test` filter expression; quote compound expressions containing `|` or `&`. Supplying either option selects only .NET tests. When a framework is selected, the runner collects coverage only from test projects that target it.

Console test output defaults to `-Verbosity normal`, which reports individual test results. Use `quiet`, `minimal`, `normal`, or `detailed` to select console verbosity. JUnit results and coverage reports are produced at every verbosity level.

Unit JUnit results are retained per project and framework under `Artifacts/Tests`, alongside coverage and `CoverageReport`. The report uses only the current invocation's unit coverage.

The integration project is outside `Pug.slnx`; Visual Studio and `dotnet test Pug.slnx` do not run it. The console runner packs, restores, builds, and tests in sequence. It refreshes its local feed and cached Pug package before each invocation while retaining other dependencies. See [the integration-test README](DotNet/Tests/Pug.IntegrationTests/README.md) for output locations.

Run `./Scripts/Run-NativeAotTests.ps1` for the detached .NET 11 Native AOT suite. The runner packs the current library, publishes the consumer in Release for the host, and executes the published binary. Its `.pug` files are source-generator inputs at build time. The native suite covers rendering with statically typed models. The managed integration suite exercises dynamic and JSON models. Publishing requires the host platform's [Native AOT toolchain](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites).

## Performance tests

Run `./Scripts/Run-PerfTests.ps1 "*Parser*"` for a focused benchmark run, or omit the filter to run all benchmarks. Add `-inProcess` to enable BenchmarkDotNet's in-process job.

Benchmark logs and reports are written to `Artifacts/BenchmarkDotNet`.

## Documentation

Run `./Scripts/Build-Docs.ps1` to build the documentation. Run `./Scripts/Build-Docs.ps1 -Serve` to also open the site in your browser. Press Ctrl+C to stop the preview server.

Published assemblies and DocFX API metadata are refreshed under `OBJ/Documentation`. The generated site is written to `Artifacts/docs/Pug`, which CI publishes at the existing URL.
