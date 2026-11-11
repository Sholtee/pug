#
# Run-IntegrationTests.ps1
#
# Author: Denes Solti
#

param([string] $Framework)

$ErrorActionPreference = "Stop"

$env:DOTNET_CLI_TELEMETRY_OPTOUT = 'true'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$runDirectory = [System.IO.Path]::Combine($root, 'OBJ', 'Pug.IntegrationTests', 'Package')
$resultsDirectory = [System.IO.Path]::Combine($root, 'Artifacts', 'IntegrationTests')
$feed = Join-Path $runDirectory 'feed'
$project = [System.IO.Path]::Combine($root, 'Tests', 'Pug.IntegrationTests', 'Pug.IntegrationTests.csproj')
New-Item -ItemType Directory -Path $runDirectory, $resultsDirectory -Force | Out-Null

Push-Location $root
try {
  # Reusing a version must still test the package packed by this invocation.
  foreach ($generatedPath in @($feed, ([System.IO.Path]::Combine($root, 'PACKAGES', 'pug')))) {
    if (Test-Path -LiteralPath $generatedPath) { Remove-Item -LiteralPath $generatedPath -Recurse -Force }
  }
  New-Item -ItemType Directory -Path $feed | Out-Null
  
  # NuGet resolves the relative 'feed' source from the config file's directory.
  # Copy the config here so restore finds the freshly packed integration package.
  Copy-Item -LiteralPath ([System.IO.Path]::Combine($root, 'Scripts', 'Run-IntegrationTests.NuGet.Config')) -Destination (Join-Path $runDirectory 'NuGet.Config')
  
  $properties = @(
    "-p:RestoreConfigFile=$runDirectory/NuGet.Config"
    '-p:UseSharedCompilation=false'
  )
  $consumerProperties = $properties + "-p:PugIntegrationRunDirectory=$runDirectory"
  if ($Framework) { $consumerProperties += "-p:TargetFrameworks=$Framework" }

  Write-Host "`n--- Pack Pug (Release) ---"
  dotnet pack ([System.IO.Path]::Combine($root, "Src", "Pug", "Pug.csproj")) --configuration Release --output $feed --disable-build-servers @properties
  if ($LASTEXITCODE -ne 0) { throw "Integration package creation failed" }

  Write-Host "`n--- Restore integration tests ---"
  dotnet restore $project --force --disable-build-servers @consumerProperties
  if ($LASTEXITCODE -ne 0) { throw "Integration test restore failed" }

  Write-Host "`n--- Build integration tests ---"
  dotnet build $project --configuration Debug --no-restore --disable-build-servers @consumerProperties
  if ($LASTEXITCODE -ne 0) { throw "Integration test build failed" }

  Write-Host "`n--- Run integration tests ---"
  dotnet test $project --configuration Debug --no-build --no-restore --disable-build-servers `
    -p:TestTfmsInParallel=false `
    --results-directory $resultsDirectory `
    --logger "junit;LogFilePath=$resultsDirectory/{framework}.Results.xml" `
    @consumerProperties
  if ($LASTEXITCODE -ne 0) { throw "Integration tests failed" }
} finally {
  Pop-Location
}
