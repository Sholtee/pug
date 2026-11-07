#
# Build-Docs.ps1
#
# Author: Denes Solti
#

param(
  [string]$Serve
)

$ErrorActionPreference = "Stop"

$env:DOTNET_CLI_TELEMETRY_OPTOUT = 'true'
$env:POWERSHELL_TELEMETRY_OPTOUT = 'true'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
& ([System.IO.Path]::Combine($root, "Scripts", "Install-Tools.ps1"))

$runDirectory = [System.IO.Path]::Combine($root, 'OBJ', 'Documentation')
$docsDirectory = [System.IO.Path]::Combine($root, 'Artifacts', 'docs')
$properties = @('-p:UseSharedCompilation=false')
$generatedDocs = @{}
New-Item -ItemType Directory -Path $runDirectory, $docsDirectory -Force | Out-Null

Push-Location $root
try {
  foreach ($csproj in (Get-ChildItem -Path (Join-Path $root "Src") -Filter *.csproj -Recurse -File)) {
    $docfxJson = [System.IO.Path]::Combine($csproj.Directory.FullName, "Doc", "docfx.json")
    if (-not (Test-Path -LiteralPath $docfxJson)) { continue }

    Write-Host "`n---------Generate documentation for $($csproj.Name)---------"

    # Used by the source mappings in docfx.json.
    $env:PUBLISH_DIR = [System.IO.Path]::Combine($runDirectory, "Published", $csproj.BaseName)
    $metadataDirectory = [System.IO.Path]::Combine($runDirectory, "Metadata", $csproj.BaseName)
    $siteDirectory = Join-Path $docsDirectory (Get-Content -LiteralPath $docfxJson -Raw | ConvertFrom-Json).build.dest

    foreach ($generatedPath in @($env:PUBLISH_DIR, $metadataDirectory, $siteDirectory)) {
      if (Test-Path -LiteralPath $generatedPath) { Remove-Item -LiteralPath $generatedPath -Recurse -Force }
    }

    # DocFX content mappings outside the config directory must use relative paths.
    $env:DOCFX_METADATA_DIR = [System.IO.Path]::GetRelativePath((Split-Path $docfxJson), $metadataDirectory)

    $frameworks = dotnet msbuild $csproj.FullName -nologo "-getProperty:TargetFrameworks,TargetFramework" @properties
    if ($LASTEXITCODE -ne 0) { throw "Failed to determine target frameworks" }

    $frameworks = ($frameworks | ConvertFrom-Json).Properties
    $tfms = if ([string]::IsNullOrWhiteSpace($frameworks.TargetFrameworks)) { $frameworks.TargetFramework } else { $frameworks.TargetFrameworks }

    $tfm = ($tfms.Trim() -split ';')[-1]
    Write-Host "TFM: $tfm"

    dotnet publish $csproj.FullName -c Release -f $tfm -o $env:PUBLISH_DIR --disable-build-servers @properties
    if ($LASTEXITCODE -ne 0) { throw "Project compilation failed" }

    # DocFX prepends --output to each configured destination.
    dotnet tool run docfx -- metadata $docfxJson --output $metadataDirectory
    if ($LASTEXITCODE -ne 0) { throw "Failed to generate API metadata" }

    dotnet tool run docfx -- build $docfxJson --output $docsDirectory
    if ($LASTEXITCODE -ne 0) { throw "Failed to compile the docs" }

    $generatedDocs[$csproj.BaseName] = $siteDirectory

    Write-Host "-------------------------------Done-------------------------------`n"
  }

  if ($Serve) {
    if (-not $generatedDocs.ContainsKey($Serve)) { throw "Documentation site not found: $Serve" }

    dotnet tool run docfx -- serve $generatedDocs[$Serve] --open-browser
    if ($LASTEXITCODE -ne 0) { throw "Failed to serve the docs" }
  }
} finally {
  Pop-Location
}
