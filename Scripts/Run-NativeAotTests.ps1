#
# Run-NativeAotTests.ps1
#
# Author: Denes Solti
#

$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 'true'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectName = 'Pug.NativeAotTests'
$project = [System.IO.Path]::Combine($root, 'Tests', $projectName, "$projectName.csproj")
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
$executable = if ($IsWindows) { "$projectName.exe" } else { $projectName }
& (Join-Path $publishDirectory $executable)
if ($LASTEXITCODE -ne 0) { throw 'Native AOT tests failed' }
