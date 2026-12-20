#############################################################################
# Create-NuGetPackages.ps1                                                  #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Creates NuGet and symbol packages for the selected project.  #
#############################################################################

#Requires -Version 7.4

param(
  [Parameter(Position = 0, Mandatory = $true)]
  [ValidateSet("Pug", "Pug.Tooling.Common", "Pug.Tooling.Cli")]
  [string] $project
)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$packagesDirectory = [System.IO.Path]::Combine($root, 'Artifacts', 'NuGet')
New-Item -ItemType Directory -Path $packagesDirectory -Force | Out-Null

$csproj = @(Get-ChildItem -LiteralPath (Join-Path $root "DotNet/Src") -Recurse -File -Filter *.csproj | Where-Object { $_.BaseName -eq $project })
if ($csproj.Length -ne 1) { throw "Expected exactly one project named '$project' but found $($csproj.Length)" }

Push-Location $root
try {
  Write-Host "`n---------Create NuGet package for $($csproj[0].Name)---------"

  dotnet pack $csproj[0].FullName `
    --configuration Release `
    --output $packagesDirectory `
    --include-symbols `
    -p:SymbolPackageFormat=snupkg `
    --disable-build-servers `
    -p:UseSharedCompilation=false

  Write-Host "-------------------------------Done-------------------------------`n"
} finally {
  Pop-Location
}
