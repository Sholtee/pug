#
# Run-Tests.ps1
#
# Author: Denes Solti
#

#Requires -Version 7.6

param(
  [string] $Filter,
  [string] $Framework,
  [ValidateSet('quiet', 'minimal', 'normal', 'detailed')]
  [string] $Verbosity = 'normal'
)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

$env:DOTNET_CLI_TELEMETRY_OPTOUT = 'true'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
& ([System.IO.Path]::Combine($root, "Scripts", "Install-Tools.ps1"))

$resultsDirectory = [System.IO.Path]::Combine($root, 'Artifacts', 'Tests')
New-Item -ItemType Directory -Path $resultsDirectory -Force | Out-Null

function Run-Tests(
  [Parameter(Position=0, Mandatory=$true)][System.IO.FileInfo] $project,
  [Parameter(Position=1, Mandatory=$true)][string] $coverageFile
) {
  $shortName = $project.BaseName
  $testArguments = @(
    "test", $project.FullName, "--configuration", "Debug", "--disable-build-servers"
    "-p:TestTfmsInParallel=false"
    "--results-directory", $resultsDirectory
    "--logger", "console;verbosity=$Verbosity"
    "--logger", "junit;LogFilePath=$resultsDirectory/$shortName.{framework}.Results.xml"
    "-p:UseSharedCompilation=false"
  )
  if ($Filter) { $testArguments += @("--filter", $Filter) }
  if ($Framework) { $testArguments += @("--framework", $Framework) }

  Write-Host "`n-------------------------------------------$shortName tests (with coverage)-------------------------------------------"
  dotnet tool run dotnet-coverage collect `
    --settings ([System.IO.Path]::Combine($root, "Tests", "CoverageSettings.xml")) `
    --output $coverageFile `
    dotnet @testArguments
  if ($LASTEXITCODE -ne 0) { throw "Test session failed" }
}

Push-Location $root
try {
  # Keep SDK assemblies in the dotnet process; they may target a newer runtime than PowerShell.
  $solutionProjects = dotnet sln (Join-Path $root "Pug.slnx") list
  if ($LASTEXITCODE -ne 0) { throw "Failed to list solution projects" }

  $testProjects = @(
    $solutionProjects |
      Where-Object { $_ -match 'Tests?\.[^\\/]*proj$' } |
      ForEach-Object { Get-Item -LiteralPath $_ } |
      Sort-Object -Property FullName
  )
  if ($testProjects.Count -eq 0) { throw "No test projects found" }

  if ($Framework) {
    $testProjects = @($testProjects | Where-Object {
      $properties = dotnet msbuild $_.FullName -nologo -p:Configuration=Debug -getProperty:TargetFramework,TargetFrameworks
      $targets = ($properties | ConvertFrom-Json).Properties
      $Framework -eq $targets.TargetFramework -or $Framework -in ($targets.TargetFrameworks -split ';')
    })
    if ($testProjects.Count -eq 0) { throw "No test projects target '$Framework'" }
  }

  $coverageFiles = @()
  foreach ($testProject in $testProjects) {
    $coverageFile = Join-Path $resultsDirectory "$($testProject.BaseName).Coverage.xml"
    Run-Tests $testProject $coverageFile
    $coverageFiles += $coverageFile
  }

  dotnet tool run reportgenerator `
    -reports:($coverageFiles -join ';') `
    -targetdir:(Join-Path $resultsDirectory 'CoverageReport') `
    -reporttypes:Html_Dark
  if ($LASTEXITCODE -ne 0) { throw "Failed to generate the coverage report" }
} finally {
  Pop-Location
}
