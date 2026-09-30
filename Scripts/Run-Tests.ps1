#
# Run-Tests.ps1
#
# Author: Denes Solti
#

#Requires -Version 7.6

param(
  [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9_-]*$')]
  [string] $RunId = [Guid]::NewGuid().ToString("N")
)

$ErrorActionPreference = "Stop"

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "true"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$runDirectory = Join-Path $root ".dotnet/tests/$RunId"
$resultsDirectory = Join-Path $root "Artifacts/Tests/$RunId"

foreach ($directory in @($runDirectory, $resultsDirectory)) {
  if (Test-Path -LiteralPath $directory) { throw "Run directory already exists: $directory. Use a new RunId." }
}
New-Item -ItemType Directory -Path $runDirectory, $resultsDirectory | Out-Null

function Run-Tests([Parameter(Position=0, Mandatory=$true)][System.IO.FileInfo] $project) {
  $shortName = [System.IO.Path]::GetFileNameWithoutExtension($project.Name)

  Write-Host "`n-------------------------------------------$shortName tests (with coverage)-------------------------------------------"
  dotnet tool run dotnet-coverage collect `
    --settings (Join-Path $root "Tests/CoverageSettings.xml") `
    --output (Join-Path $resultsDirectory "$shortName.Coverage.xml") `
    dotnet @(
      "test", $project.FullName, "--configuration", "Debug", "--disable-build-servers"
      "-p:TestTfmsInParallel=false"
      "--results-directory", (Join-Path $resultsDirectory $shortName)
      "--logger", "junit;LogFilePath=$resultsDirectory/$shortName.{framework}.Results.xml"
      "-p:PugTestRunDirectory=$runDirectory"
      "-p:RestorePackagesPath=$(Join-Path $runDirectory 'packages')"
      "-p:UseSharedCompilation=false"
    )

  if ($LASTEXITCODE -ne 0) { throw "Test session failed" }
}

Push-Location $root
try {
  Write-Host "Test run ID: $RunId"
  Write-Host "Test workspace: $runDirectory"
  Write-Host "Test results: $resultsDirectory"

  & (Join-Path $PSScriptRoot "Install-Tools.ps1")

  # Load MSBuild from the SDK selected by dotnet without building or restoring the project.
  [void][System.Reflection.Assembly]::LoadFrom((Join-Path (dotnet msbuild (Join-Path $root "Src/Pug/Pug.csproj") -nologo -getProperty:MSBuildBinPath) "Microsoft.Build.dll"))

  $testProjects = @(
    [Microsoft.Build.Construction.SolutionFile]::Parse((Join-Path $root "Pug.slnx")).ProjectsInOrder |
      Where-Object { $_.ProjectType -eq "KnownToBeMSBuildFormat" -and $_.ProjectName -match "Tests?$" } |
      ForEach-Object { Get-Item -LiteralPath $_.AbsolutePath } |
      Sort-Object -Property FullName
  )
  if ($testProjects.Count -eq 0) { throw "No test projects found" }

  foreach ($testProject in $testProjects) {
    Run-Tests $testProject
  }

  & (Join-Path $PSScriptRoot "Run-IntegrationTests.ps1") -Coverage -RunId $RunId

  dotnet tool run reportgenerator `
    -reports:((Get-ChildItem -LiteralPath $resultsDirectory, (Join-Path $root "Artifacts/IntegrationTests/$RunId") -Recurse -File -Filter '*.Coverage.xml' | Select-Object -ExpandProperty FullName) -join ';') `
    -targetdir:(Join-Path $resultsDirectory 'CoverageReport') `
    -reporttypes:Html_Dark
  if ($LASTEXITCODE -ne 0) { throw "Failed to generate the coverage report" }
} finally {
  Pop-Location
}
