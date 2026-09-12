#
# Build-Docs.ps1
#
# Author: Denes Solti
#

param(
  [string]$Serve
)

$ErrorActionPreference = "Stop"

$ENV:DOTNET_CLI_TELEMETRY_OPTOUT = $True

& (Join-Path $PSScriptRoot "Install-Tools.ps1")

$ROOT = Join-Path $PSScriptRoot ".." | Resolve-Path
$SOURCE = Join-Path $ROOT "Src"
$generatedDocs = @{}

# used in docfx.json
$ENV:PUBLISH_DIR = [System.IO.Path]::Combine($ROOT, "BIN", "Published")

Remove-Item ([System.IO.Path]::Combine($ROOT, "Artifacts", "docs")) -Recurse -Force -ErrorAction SilentlyContinue

foreach ($csproj in (Get-ChildItem -Path $SOURCE -Filter *.csproj -Recurse)) {
  $docfxJson = [System.IO.Path]::Combine($csproj.Directory.FullName, "Doc", "docfx.json")
  if (-not (Test-Path $docfxJson)) { continue }

  Write-Host "`n---------Generate documentation for $($csproj.Name)---------"
  
  dotnet build-server shutdown

  foreach ($dir in "BIN", "OBJ") {
    Remove-Item (Join-Path $ROOT $dir) -Recurse -Force -ErrorAction SilentlyContinue
  }

  $tfms = (dotnet msbuild $csproj -nologo -getProperty:TargetFrameworks).Trim()
  if ([string]::IsNullOrWhiteSpace($tfms)) { $tfms = (dotnet msbuild $csproj -nologo -getProperty:TargetFramework).Trim() }

  $tfm = $tfms -split ';' | Where-Object { $_ } | Select-Object -Last 1
  Write-Host "TFM: $tfm"

  dotnet publish $csproj.FullName -c Release -f $tfm -o $env:PUBLISH_DIR
  if (-not $?) { throw "Project compilation failed" }

  dotnet tool run docfx $docfxJson
  if (-not $?) { throw "Failed to compile the docs" }

  $docfx = Get-Content -Path $docfxJson -Raw | ConvertFrom-Json
  $docsPath = [System.IO.Path]::GetFullPath((Join-Path (Split-Path $docfxJson) $docfx.build.dest))
  $generatedDocs[(Split-Path $docsPath -Leaf)] = $docsPath

  Write-Host "-------------------------------Done-------------------------------`n"
}

if ($Serve) {
  if (-not $generatedDocs.ContainsKey($Serve)) { throw "Documentation site not found: $Serve" }

  dotnet tool run docfx -- serve $generatedDocs[$Serve] --open-browser
  if (-not $?) { throw "Failed to serve the docs" }
}
