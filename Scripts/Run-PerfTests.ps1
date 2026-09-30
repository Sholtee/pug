#
# Run-PerfTests.ps1
#
# Author: Denes Solti
#

param(
  [Parameter(Position = 0)][string]$filter = "*",
  [switch]$inProcess,
  [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9_-]*$')]
  [string]$RunId = [Guid]::NewGuid().ToString("N")
)

$ErrorActionPreference = "Stop"

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "true"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$runDirectory = Join-Path $root ".dotnet/perf-tests/$RunId"
$resultsDirectory = Join-Path $root "Artifacts/BenchmarkDotNet/$RunId"

New-Item -ItemType Directory -Path $runDirectory, $resultsDirectory | Out-Null

$originalRunDirectory = Get-Item -LiteralPath Env:PugTestRunDirectory -ErrorAction SilentlyContinue
$originalPackages = Get-Item -LiteralPath Env:NUGET_PACKAGES -ErrorAction SilentlyContinue
Push-Location $root
try {
  Write-Host "Performance run ID: $RunId"
  Write-Host "Performance workspace: $runDirectory"
  Write-Host "Performance results: $resultsDirectory"

  # BenchmarkDotNet's child builds must inherit the same isolated project paths.
  $env:PugTestRunDirectory = $runDirectory
  $env:NUGET_PACKAGES = Join-Path $runDirectory "packages"
  dotnet build (Join-Path $root "Tests/Pug.Perf/Pug.Perf.csproj") --configuration Release --disable-build-servers `
    "-p:RestorePackagesPath=$env:NUGET_PACKAGES" `
    "-p:UseSharedCompilation=false"
  if ($LASTEXITCODE -ne 0) { throw "Build failed" }

  $benchmarkArguments = @(
    "--filter", $filter
    "--artifacts", $resultsDirectory
    "--packages", $env:NUGET_PACKAGES
  )

  if ($inProcess) { $benchmarkArguments += "--inProcess" }

  dotnet (Get-ChildItem -LiteralPath (Join-Path $runDirectory "BIN/Release/Pug.Perf") -Recurse -File -Filter "Pug.Perf.dll").FullName @benchmarkArguments
  if ($LASTEXITCODE -ne 0) { throw "Test session failed" }
} finally {
  if ($originalRunDirectory) { $env:PugTestRunDirectory = $originalRunDirectory.Value } 
  else { Remove-Item -LiteralPath Env:PugTestRunDirectory -ErrorAction SilentlyContinue }
  
  if ($originalPackages) { $env:NUGET_PACKAGES = $originalPackages.Value }
  else { Remove-Item -LiteralPath Env:NUGET_PACKAGES -ErrorAction SilentlyContinue }
  
  Pop-Location
}
