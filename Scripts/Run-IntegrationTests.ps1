#############################################################################
# Run-IntegrationTests.ps1                                                  #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Runs integration tests against a local NuGet package.        #
#############################################################################

#Requires -Version 7.4

param([string] $Framework)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = [System.IO.Path]::Combine($root, 'DotNet', 'Tests', 'Pug.IntegrationTests', 'Pug.IntegrationTests.csproj')

Push-Location $root
try {
  $frameworkArguments = @()
  if ($Framework) { $frameworkArguments += "-p:TargetFrameworks=$Framework" }
  $consumerProperties = & (Join-Path $PSScriptRoot 'Restore-PackageTestProject.ps1') $project $frameworkArguments

  Write-Host "`n--- Build integration tests ---"
  dotnet build $project --configuration Debug --no-restore --disable-build-servers @consumerProperties

  Write-Host "`n--- Run integration tests ---"
  $resultsDirectory = [System.IO.Path]::Combine($root, 'Artifacts', 'IntegrationTests')
  New-Item -ItemType Directory -Path $resultsDirectory -Force | Out-Null
  dotnet test $project `
    --configuration Debug `
    --no-build `
    --no-restore `
    --disable-build-servers `
    -p:TestTfmsInParallel=false `
    --results-directory $resultsDirectory `
    --logger "junit;LogFilePath=$resultsDirectory/{framework}.Results.xml" `
    @consumerProperties
} finally {
  Pop-Location
}
