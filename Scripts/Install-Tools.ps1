#############################################################################
# Install-Tools.ps1                                                         #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Restores the .NET tools listed in the repository manifest.   #
#############################################################################

#Requires -Version 7.4

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

Push-Location (Join-Path $PSScriptRoot "..")
try {
  dotnet tool restore
} finally {
  Pop-Location
}
