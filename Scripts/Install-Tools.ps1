#
# Install-Tools.ps1
#
# Author: Denes Solti
#

#Requires -Version 7.4

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

Push-Location (Join-Path $PSScriptRoot "..")
try {
  dotnet tool restore
} finally {
  Pop-Location
}
