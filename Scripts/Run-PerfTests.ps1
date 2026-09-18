#
# Run-PerfTests.ps1
#
# Author: Denes Solti
#

param(
    [Parameter(Position = 0)][string]$filter = "*",
    [switch]$inProcess
)

$ErrorActionPreference = "Stop"

$ENV:DOTNET_CLI_TELEMETRY_OPTOUT = $True

$ROOT = Join-Path $PSScriptRoot ".." | Resolve-Path
$PROJECT = Join-Path $ROOT "Tests/Pug.Perf/Pug.Perf.csproj"

Remove-Item (Join-Path $ROOT "Artifacts") -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $ROOT "BIN") -Recurse -Force -ErrorAction SilentlyContinue

dotnet build-server shutdown

dotnet build $PROJECT --configuration Release
if (-not $?) { throw "Build failed" }

$BENCHMARK = Get-ChildItem -Path ([System.IO.Path]::Combine($ROOT, "BIN", "Release")) -Recurse -Filter "Pug.Perf.exe"
$BENCHMARK_ARGS = @(
    "--filter", $filter,
    "--artifacts", [System.IO.Path]::Combine($ROOT, "Artifacts", "BenchmarkDotNet")
)

if ($inProcess) {
    $BENCHMARK_ARGS += "--inProcess"
}

& $BENCHMARK.FullName @BENCHMARK_ARGS
if (-not $?) { throw "Test session failed" }
