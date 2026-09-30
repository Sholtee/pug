#
# Run-IntegrationTests.ps1
#
# Author: Denes Solti
#

param(
  [switch] $Coverage,
  [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9_-]*$')]
  [string] $RunId = [Guid]::NewGuid().ToString("N")
)

$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "true"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$runDirectory = Join-Path $root ".dotnet/integration-tests/$RunId"
$resultsDirectory = Join-Path $root "Artifacts/IntegrationTests/$RunId"
$feed = Join-Path $runDirectory "feed"
$project = Join-Path $root "Tests/Pug.IntegrationTests/Pug.IntegrationTests.csproj"
foreach ($directory in @($runDirectory, $resultsDirectory)) {
  if (Test-Path -LiteralPath $directory) { throw "Run directory already exists: $directory. Use a new RunId." }
}
New-Item -ItemType Directory -Path $runDirectory, $resultsDirectory | Out-Null
New-Item -ItemType Directory -Path $feed | Out-Null

# Resolve the config's relative feed path inside this run's isolated workspace.
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "Run-IntegrationTests.NuGet.Config") -Destination (Join-Path $runDirectory "NuGet.Config")

$properties = @(
  "-p:RestoreConfigFile=$runDirectory/NuGet.Config"
  "-p:RestorePackagesPath=$(Join-Path $runDirectory 'packages')"
  "-p:BinBase=$runDirectory/BIN/"
  "-p:UseSharedCompilation=false"
)
$consumerProperties = $properties + @(
  "-p:ObjBase=$runDirectory/OBJ/Pug.IntegrationTests/"
  "-p:PugIntegrationRunDirectory=$runDirectory"
)

Push-Location $root
try {
  Write-Host "Integration run ID: $RunId"
  Write-Host "Integration workspace: $runDirectory"
  Write-Host "Integration results: $resultsDirectory"

  Write-Host "`n--- Pack Pug (Release) ---"
  dotnet pack (Join-Path $root "Src/Pug/Pug.csproj") --configuration Release --output $feed --disable-build-servers @properties "-p:ObjBase=$runDirectory/OBJ/Pug/"
  if ($LASTEXITCODE -ne 0) { throw "Integration package creation failed" }

  Write-Host "`n--- Restore integration tests ---"
  dotnet restore $project --disable-build-servers @consumerProperties
  if ($LASTEXITCODE -ne 0) { throw "Integration test restore failed" }

  Write-Host "`n--- Build integration tests ---"
  dotnet build $project --configuration Debug --no-restore --disable-build-servers @consumerProperties
  if ($LASTEXITCODE -ne 0) { throw "Integration test build failed" }

  Write-Host "`n--- Run integration tests ---"
  $testArguments = @(
    "test", $project, "--configuration", "Debug", "--no-build", "--no-restore", "--disable-build-servers"
    "-p:TestTfmsInParallel=false"
    "--results-directory", (Join-Path $resultsDirectory "TestResults")
    "--logger", "junit;LogFilePath=$resultsDirectory/{framework}.Results.xml"
  ) + $consumerProperties

  if ($Coverage) {
    & (Join-Path $PSScriptRoot "Install-Tools.ps1")
    dotnet tool run dotnet-coverage collect `
      --settings (Join-Path $root "Tests/CoverageSettings.xml") `
      --output (Join-Path $resultsDirectory "Pug.IntegrationTests.Coverage.xml") `
      dotnet @testArguments
  } else {
    dotnet @testArguments
  }
  if ($LASTEXITCODE -ne 0) { throw "Integration tests failed" }
} finally {
  Pop-Location
}
