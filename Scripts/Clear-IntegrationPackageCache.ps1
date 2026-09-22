#
# Clear-IntegrationPackageCache.ps1
#
# Author: Denes Solti
#

$ErrorActionPreference = "Stop"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path

# Repacking a version must replace its extracted assembly while retaining cached dependencies.
$cacheRoot = [System.IO.Path]::GetFullPath((Join-Path $root ".nuget/integration-packages"))
$packageCache = [System.IO.Path]::GetFullPath((Join-Path $cacheRoot "pug"))
if ([System.IO.Path]::GetDirectoryName($packageCache) -ne $cacheRoot) { throw "Invalid package cache path" }
if (Test-Path -LiteralPath $packageCache) {
  Remove-Item -LiteralPath $packageCache -Recurse -Force
}
