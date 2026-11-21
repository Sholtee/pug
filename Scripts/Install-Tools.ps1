#
# Install-Tools.ps1
#
# Author: Denes Solti
#

$ErrorActionPreference = "Stop"

$env:DOTNET_CLI_TELEMETRY_OPTOUT = 'true'

Push-Location (Join-Path $PSScriptRoot "..")
try {
  dotnet tool restore
  if (-not $?) { throw "Failed to install dotnet tools" }
} finally {
  Pop-Location
}
