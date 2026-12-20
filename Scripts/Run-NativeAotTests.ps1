#############################################################################
# Run-NativeAotTests.ps1                                                    #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Publishes and runs the Native AOT test consumer.             #
#############################################################################

#Requires -Version 7.4

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$projectName = 'Pug.NativeAotTests'
$project = [System.IO.Path]::Combine(
  (Resolve-Path (Join-Path $PSScriptRoot '..')).Path, 'DotNet', 'Tests', $projectName, "$projectName.csproj"
)
$consumerProperties = & (Join-Path $PSScriptRoot 'Restore-PackageTestProject.ps1') $project '--use-current-runtime'

Write-Host "`n--- Publish Native AOT tests ---"
$publishDirectory = dotnet publish $project `
  --configuration Release `
  --no-restore `
  --disable-build-servers `
  -warnaserror `
  -getProperty:PublishDir `
  @consumerProperties

Write-Host "`n--- Run published Native AOT tests ---"
& (Join-Path $publishDirectory $(if ($IsWindows) { "$projectName.exe" } else { $projectName }))
