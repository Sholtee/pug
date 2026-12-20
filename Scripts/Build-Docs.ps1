#############################################################################
# Build-Docs.ps1                                                            #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Builds the DocFX documentation and optionally serves it.     #
#############################################################################

#Requires -Version 7.4

param(
  [switch]$Serve
)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
& ([System.IO.Path]::Combine($root, "Scripts", "Install-Tools.ps1"))

$runDirectory = [System.IO.Path]::Combine($root, 'OBJ', 'Documentation')
$docsDirectory = [System.IO.Path]::Combine($root, 'Artifacts', 'docs')
$properties = @('-p:UseSharedCompilation=false')
$project = [System.IO.Path]::Combine($root, 'DotNet', 'Src', 'Pug', 'Pug.csproj')
$docfxJson = [System.IO.Path]::Combine($root, 'Docs', 'docfx.json')
$siteName = (Get-Content -LiteralPath $docfxJson -Raw | ConvertFrom-Json).build.dest
$siteDirectory = Join-Path $docsDirectory $siteName
New-Item -ItemType Directory -Path $runDirectory, $docsDirectory -Force | Out-Null

Push-Location $root
try {
  Write-Host "`n---------Generate documentation for $siteName---------"

  # Used by the source mappings in docfx.json.
  $env:PUBLISH_DIR = [System.IO.Path]::Combine($runDirectory, "Published", "Pug")
  $metadataDirectory = [System.IO.Path]::Combine($runDirectory, "Metadata", "Pug")

  foreach ($generatedPath in @($env:PUBLISH_DIR, $metadataDirectory, $siteDirectory)) {
    if (Test-Path -LiteralPath $generatedPath) { Remove-Item -LiteralPath $generatedPath -Recurse -Force }
  }

  # DocFX content mappings outside the config directory must use relative paths.
  $env:DOCFX_METADATA_DIR = [System.IO.Path]::GetRelativePath((Split-Path $docfxJson), $metadataDirectory)

  $frameworks = dotnet msbuild $project -nologo "-getProperty:TargetFrameworks,TargetFramework" @properties

  $frameworks = ($frameworks | ConvertFrom-Json).Properties
  $tfm = ($(if ([string]::IsNullOrWhiteSpace($frameworks.TargetFrameworks)) {
    $frameworks.TargetFramework
  } else {
    $frameworks.TargetFrameworks
  }).Trim() -split ';')[-1]
  Write-Host "TFM: $tfm"

  dotnet publish $project -c Release -f $tfm -o $env:PUBLISH_DIR --disable-build-servers @properties

  # DocFX prepends --output to each configured destination.
  dotnet tool run docfx -- metadata $docfxJson --output $metadataDirectory

  dotnet tool run docfx -- build $docfxJson --output $docsDirectory

  Write-Host "-------------------------------Done-------------------------------`n"

  if ($Serve) {
    dotnet tool run docfx -- serve $siteDirectory --open-browser
  }
} finally {
  Pop-Location
}
