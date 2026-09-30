#
# Build-Docs.ps1
#
# Author: Denes Solti
#

param(
  [string]$Serve,

  [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9_-]*$')]
  [string] $RunId = [Guid]::NewGuid().ToString("N")
)

$ErrorActionPreference = "Stop"

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "true"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$runDirectory = Join-Path $root ".dotnet/docs/$RunId"
$docsDirectory = Join-Path $root "Artifacts/docs/$RunId"
$generatedDocs = @{}

New-Item -ItemType Directory -Path $runDirectory, $docsDirectory | Out-Null

# Used by the source mappings in docfx.json.
$originalPublishDirectory = Get-Item -LiteralPath Env:PUBLISH_DIR -ErrorAction SilentlyContinue
$originalMetadataDirectory = Get-Item -LiteralPath Env:DOCFX_METADATA_DIR -ErrorAction SilentlyContinue
Push-Location $root
try {
  Write-Host "Documentation run ID: $RunId"
  Write-Host "Documentation workspace: $runDirectory"
  Write-Host "Documentation sites: $docsDirectory"

  & (Join-Path $PSScriptRoot "Install-Tools.ps1")

  foreach ($csproj in (Get-ChildItem -Path (Join-Path $root "Src") -Filter *.csproj -Recurse -File)) {
    $docfxJson = Join-Path $csproj.Directory.FullName "Doc/docfx.json"
    if (-not (Test-Path -LiteralPath $docfxJson)) { continue }

    Write-Host "`n---------Generate documentation for $($csproj.Name)---------"

    $env:PUBLISH_DIR = Join-Path $runDirectory "Published/$($csproj.BaseName)"
    $metadataDirectory = Join-Path $runDirectory "Metadata/$($csproj.BaseName)"
    # DocFX content mappings outside the config directory must use relative paths.
    $env:DOCFX_METADATA_DIR = [System.IO.Path]::GetRelativePath((Split-Path $docfxJson), $metadataDirectory)
    $properties = @(
      "-p:RestorePackagesPath=$(Join-Path $runDirectory 'packages')"
      "-p:BinBase=$runDirectory/BIN/"
      "-p:ObjBase=$runDirectory/OBJ/$($csproj.BaseName)/"
      "-p:UseSharedCompilation=false"
    )

    $tfms = dotnet msbuild $csproj.FullName -nologo -getProperty:TargetFrameworks @properties
    if ($LASTEXITCODE -ne 0) { throw "Failed to determine target frameworks" }
    if ([string]::IsNullOrWhiteSpace($tfms)) {
      $tfms = dotnet msbuild $csproj.FullName -nologo -getProperty:TargetFramework @properties
      if ($LASTEXITCODE -ne 0) { throw "Failed to determine target framework" }
    }

    $tfm = $tfms.Trim() -split ';' | Where-Object { $_ } | Select-Object -Last 1
    Write-Host "TFM: $tfm"

    dotnet publish $csproj.FullName -c Release -f $tfm -o $env:PUBLISH_DIR --disable-build-servers @properties
    if ($LASTEXITCODE -ne 0) { throw "Project compilation failed" }

    # DocFX prepends --output to each configured destination.
    dotnet tool run docfx -- metadata $docfxJson --output $metadataDirectory
    if ($LASTEXITCODE -ne 0) { throw "Failed to generate API metadata" }

    dotnet tool run docfx -- build $docfxJson --output $docsDirectory
    if ($LASTEXITCODE -ne 0) { throw "Failed to compile the docs" }

    $docfx = Get-Content -LiteralPath $docfxJson -Raw | ConvertFrom-Json
    $docsPath = Join-Path $docsDirectory $docfx.build.dest
    $generatedDocs[(Split-Path $docsPath -Leaf)] = $docsPath

    Write-Host "-------------------------------Done-------------------------------`n"
  }

  if ($Serve) {
    if (-not $generatedDocs.ContainsKey($Serve)) { throw "Documentation site not found: $Serve" }

    dotnet tool run docfx -- serve $generatedDocs[$Serve] --open-browser
    if ($LASTEXITCODE -ne 0) { throw "Failed to serve the docs" }
  }
} finally {
  if ($originalPublishDirectory) { $env:PUBLISH_DIR = $originalPublishDirectory.Value }
  else { Remove-Item -LiteralPath Env:PUBLISH_DIR -ErrorAction SilentlyContinue }

  if ($originalMetadataDirectory) { $env:DOCFX_METADATA_DIR = $originalMetadataDirectory.Value }
  else { Remove-Item -LiteralPath Env:DOCFX_METADATA_DIR -ErrorAction SilentlyContinue }

  Pop-Location
}
