#
# Run-NativeAotTests.ps1
#
# Author: Denes Solti
#

$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 'true'

$projectName = 'Pug.NativeAotTests'
$project = [System.IO.Path]::Combine(
  (Resolve-Path (Join-Path $PSScriptRoot '..')).Path, 'Tests', $projectName, "$projectName.csproj"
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
if ($LASTEXITCODE -ne 0) { throw 'Native AOT publish failed' }

Write-Host "`n--- Run published Native AOT tests ---"
& (Join-Path $publishDirectory $(if ($IsWindows) { "$projectName.exe" } else { $projectName }))
if ($LASTEXITCODE -ne 0) { throw 'Native AOT tests failed' }
