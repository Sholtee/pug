#
# Run-Tests.ps1
#
# Author: Denes Solti
#

#Requires -Version 7.6

$ErrorActionPreference = "Stop"

$ENV:DOTNET_CLI_TELEMETRY_OPTOUT = $True

& (Join-Path $PSScriptRoot "Install-Tools.ps1")

$ROOT = Join-Path $PSScriptRoot ".." | Resolve-Path
$ARTIFACTS = Join-Path $ROOT "Artifacts"

foreach ($dir in @("Artifacts"; "BIN"; "OBJ")) {
  Remove-Item (Join-Path $ROOT $dir)  -Recurse -Force -ErrorAction SilentlyContinue
}

function Run-Tests([Parameter(Position=0, Mandatory=$true)][System.IO.FileInfo] $project) {
  $shortName = [System.IO.Path]::GetFileNameWithoutExtension($project.Name)

  Write-Host "`n-------------------------------------------$shortName tests (with coverage)-------------------------------------------"
  dotnet build-server shutdown

  dotnet tool run dotnet-coverage collect `
    --settings ([System.IO.Path]::Combine($ROOT, "Tests", "CoverageSettings.xml")) `
    --output (Join-Path $ARTIFACTS "$shortName.Coverage.xml") `
    "dotnet test `"$($project.FullName)`" --configuration:Debug --logger:`"junit;LogFilePath=$(Join-Path $ARTIFACTS "$shortName.Results.xml")`""

  if (-not $?) { throw "Test session failed" }
}

# Load MSBuild from the SDK selected by dotnet without building or restoring the project.
[void][System.Reflection.Assembly]::LoadFrom((Join-Path (dotnet msbuild (Join-Path $ROOT "Src/Pug/Pug.csproj") -nologo -getProperty:MSBuildBinPath) "Microsoft.Build.dll"))

$testProjects = @(
  [Microsoft.Build.Construction.SolutionFile]::Parse((Join-Path $ROOT "Pug.slnx")).ProjectsInOrder |
    Where-Object { $_.ProjectType -eq "KnownToBeMSBuildFormat" -and $_.ProjectName -match "Tests?$" } |
    ForEach-Object { Get-Item -LiteralPath $_.AbsolutePath } |
    Sort-Object -Property FullName
)
if ($testProjects.Count -eq 0) { throw "No test projects found" }

foreach ($testProject in $testProjects) {
  Run-Tests $testProject
}

& (Join-Path $PSScriptRoot "Run-IntegrationTests.ps1") -Coverage

dotnet tool run reportgenerator `
  -reports:((Get-ChildItem -Path $ARTIFACTS -Recurse -File -Filter '*.Coverage.xml' | Select-Object -ExpandProperty FullName) -join ';') `
  -targetdir:(Join-Path $ARTIFACTS 'CoverageReport') `
  -reporttypes:Html_Dark
if (-not $?) { throw "Failed to generate the coverage report" }
