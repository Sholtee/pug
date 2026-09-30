#
# Create-NuGetPackages.ps1
#
# Author: Denes Solti
#

param(
  [Parameter(Position = 0, Mandatory = $true)]
  [ValidateSet("Pug")]
  [string] $project,

  [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9_-]*$')]
  [string] $RunId = [Guid]::NewGuid().ToString("N")
)

$ErrorActionPreference = "Stop"

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "true"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$runDirectory = Join-Path $root ".dotnet/nuget-packages/$RunId"
$packagesDirectory = Join-Path $root "Artifacts/NuGet/$RunId"

$csproj = @(Get-ChildItem -Path (Join-Path $root "Src") -Recurse -File -Filter *.csproj | Where-Object { $_.BaseName -eq $project })
if ($csproj.Length -ne 1) { throw "Expected exactly one project named '$project' but found $($csproj.Length)" }

New-Item -ItemType Directory -Path $runDirectory, $packagesDirectory | Out-Null

Push-Location $root
try {
  Write-Host "Package run ID: $RunId"
  Write-Host "Package workspace: $runDirectory"
  Write-Host "NuGet packages: $packagesDirectory"

  Write-Host "`n---------Create NuGet package for $($csproj[0].Name)---------"

  dotnet pack $csproj[0].FullName --configuration Release --output $packagesDirectory --include-symbols -p:SymbolPackageFormat=snupkg --disable-build-servers `
    "-p:RestorePackagesPath=$(Join-Path $runDirectory 'packages')" `
    "-p:BinBase=$runDirectory/BIN/" `
    "-p:ObjBase=$runDirectory/OBJ/$project/" `
    "-p:UseSharedCompilation=false"
  if ($LASTEXITCODE -ne 0) { throw "Package creation failed" }

  Write-Host "-------------------------------Done-------------------------------`n"
} finally {
  Pop-Location
}
