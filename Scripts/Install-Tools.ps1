#
# Install-Tools.ps1
#
# Author: Denes Solti
#

#Requires -Version 7.4

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

$env:DOTNET_CLI_TELEMETRY_OPTOUT = 'true'

Push-Location (Join-Path $PSScriptRoot "..")
try {
  dotnet tool restore
} finally {
  Pop-Location
}
