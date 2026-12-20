#############################################################################
# Run-PerfTests.ps1                                                         #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Runs selected BenchmarkDotNet performance tests.             #
#############################################################################

#Requires -Version 7.4

param(
  [Parameter(Position = 0)][string]$filter = "*",
  [switch]$inProcess
)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$resultsDirectory = [System.IO.Path]::Combine($root, 'Artifacts', 'BenchmarkDotNet')
$project = [System.IO.Path]::Combine($root, 'DotNet', 'Tests', 'Pug.Perf', 'Pug.Perf.csproj')
New-Item -ItemType Directory -Path $resultsDirectory -Force | Out-Null

Push-Location $root
try {
  dotnet build $project --configuration Release --disable-build-servers -p:UseSharedCompilation=false

  $benchmarkAssembly = dotnet msbuild $project -nologo -p:Configuration=Release -getProperty:TargetPath

  $benchmarkArguments = @(
    "--filter", $filter
    "--artifacts", $resultsDirectory
  )

  if ($inProcess) { $benchmarkArguments += "--inProcess" }

  dotnet $benchmarkAssembly @benchmarkArguments
} finally {
  Pop-Location
}
