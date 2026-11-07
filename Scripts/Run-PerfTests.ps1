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

$env:DOTNET_CLI_TELEMETRY_OPTOUT = 'true'
$env:POWERSHELL_TELEMETRY_OPTOUT = 'true'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$resultsDirectory = [System.IO.Path]::Combine($root, 'Artifacts', 'BenchmarkDotNet')
$project = [System.IO.Path]::Combine($root, 'Tests', 'Pug.Perf', 'Pug.Perf.csproj')
New-Item -ItemType Directory -Path $resultsDirectory -Force | Out-Null

Push-Location $root
try {
  dotnet build $project --configuration Release --disable-build-servers -p:UseSharedCompilation=false
  if ($LASTEXITCODE -ne 0) { throw "Build failed" }

  $benchmarkAssembly = dotnet msbuild $project -nologo -p:Configuration=Release -getProperty:TargetPath
  if ($LASTEXITCODE -ne 0) { throw "Failed to locate the benchmark assembly" }

  $benchmarkArguments = @(
    "--filter", $filter
    "--artifacts", $resultsDirectory
  )

  if ($inProcess) { $benchmarkArguments += "--inProcess" }

  dotnet $benchmarkAssembly @benchmarkArguments
  if ($LASTEXITCODE -ne 0) { throw "Test session failed" }
} finally {
  Pop-Location
}
