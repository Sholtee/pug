# PUG ![Tests](https://sholtee.github.io/pug/badges/tests-badge.svg) [![Coverage](https://sholtee.github.io/pug/badges/coverage-badge.svg)](https://sholtee.github.io/pug/CoverageReport/)

PUG is a new .NET project scaffold.

## Directory Structure

```text
pug/
|-- .github/
|   |-- workflows/                         GitHub Actions workflows
|-- Scripts/                               Build, packaging, docs, test, perf, and helper scripts
|-- Src/                                   Main source code
|   |-- Directory.Build.props              Shared source project settings
|   |-- Directory.Build.targets            Shared source project targets
|   |-- Pug/                               Library project
|       |-- Doc/                           DocFX documentation sources
|       |   |-- docfx.json                 DocFX build configuration
|       |   |-- docfxFilters.yml           API filter rules
|       |   |-- incompatibilities.md       Intentional differences from PugJS
|       |   |-- index.md                   Package documentation landing page
|       |-- Private/                       Internal implementation details
|       |   |-- Lexer/                     Lexer registration contracts, sets, state, and token rules
|       |-- Properties/                    Shared project resources
|       |-- Public/                        Public API surface
|       |-- HISTORY.md                     Version history
|       |-- Pug.csproj
|       |-- PublicAPI.*.txt                Public API analyzer baselines
|       |-- README.md                      NuGet package README
|-- Tests/                                 Unit and performance test projects
|   |-- Pug.Perf/                          BenchmarkDotNet performance harness
|   |-- Pug.Tests/                         Unit tests
|   |   |-- Lexer/                         Lexer registration, state, token, and tokenizer tests
|   |   |   |-- PugFiles/                  File-based tokenizer inputs and expected JSON snapshots
|   |   |   |-- TokenTests.*.cs            Token-focused lexer tests
|   |-- CoverageSettings.xml               Coverage configuration
|   |-- Directory.Build.props              Shared test project settings
|   |-- UnitTests.props                    Shared unit test project settings
|-- .editorconfig
|-- .gitignore
|-- AGENTS.md                              Repository-specific agent instructions
|-- Directory.Build.props                  Shared MSBuild settings
|-- dotnet-tools.json                      Local .NET tool manifest
|-- LICENSE
|-- Pug.slnx                               Solution entry point
|-- README.md                              Project README
```

## Projects

- `Src/Pug/Pug.csproj`: library project targeting `netstandard2.0` and `netstandard2.1`.
- `Tests/Pug.Tests/Pug.Tests.csproj`: NUnit unit test project.
- `Tests/Pug.Perf/Pug.Perf.csproj`: BenchmarkDotNet harness for future performance tests.
