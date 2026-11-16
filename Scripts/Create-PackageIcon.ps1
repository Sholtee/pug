#
# Create-PackageIcon.ps1
#
# Author: Denes Solti
#

#Requires -Version 7.3

param(
  [Parameter(Position = 0, Mandatory = $true)]
  [string] $outputDirectory
)

$ErrorActionPreference = "Stop"

$source = [System.IO.Path]::Combine($PSScriptRoot, "..", "pug.svg")
$output = Join-Path (New-Item -ItemType Directory -Path $outputDirectory -Force).FullName "Icon.png"

$config = Get-Content -LiteralPath (Join-Path $PSScriptRoot "resvg.json") -Raw | ConvertFrom-Json
$architecture = [System.Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture.ToString().ToLowerInvariant()
$platform = if ($IsWindows) {
  "win"
} elseif ($IsLinux) {
  "linux"
} elseif ($IsMacOS) {
  "osx"
} else {
  throw "Unsupported platform"
}

$platformKey = "$platform-$architecture"
$release = $config.platforms.$platformKey
if (-not $release) { throw "No resvg binary is available for this platform: $platformKey" }

# Temporary directories may be mounted noexec; run the renderer from the checkout.
$cacheDirectory = [System.IO.Path]::Combine($PSScriptRoot, "..", "OBJ", "resvg", "$($config.version)-$platformKey-$($release.sha256)")
$binary = Join-Path $cacheDirectory $release.executable

if (-not (Test-Path -LiteralPath $binary -PathType Leaf)) {
  $tempDirectory = [System.IO.Directory]::CreateTempSubdirectory("pug-resvg-").FullName

  try {
    $archive = Join-Path $tempDirectory $release.asset
    Invoke-WebRequest -Uri "https://github.com/linebender/resvg/releases/download/v$($config.version)/$($release.asset)" -OutFile $archive -MaximumRetryCount 3 -RetryIntervalSec 2

    if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $release.sha256) {
      throw "The resvg download failed SHA-256 verification"
    }

    if ($release.asset.EndsWith(".zip")) {
      Expand-Archive -LiteralPath $archive -DestinationPath $tempDirectory
    } else {
      tar -xzf $archive -C $tempDirectory
      if ($LASTEXITCODE -ne 0) { throw "Failed to extract resvg" }
    }

    $extractedBinary = Get-ChildItem -LiteralPath $tempDirectory -Recurse -File -Filter $release.executable | Select-Object -First 1
    if (-not $extractedBinary) { throw "The resvg archive contains no $($release.executable)" }

    if (-not $IsWindows) {
      chmod +x $extractedBinary.FullName
      if ($LASTEXITCODE -ne 0) { throw "Failed to make resvg executable" }
    }

    New-Item -ItemType Directory -Path $cacheDirectory -Force | Out-Null
    [System.IO.File]::Move($extractedBinary.FullName, $binary)
  } finally {
    Remove-Item -LiteralPath $tempDirectory -Recurse -Force
  }
}

& $binary --width 128 --height 128 $source $output
if ($LASTEXITCODE -ne 0) { throw "Failed to render $source" }
if (-not (Test-Path -LiteralPath $output -PathType Leaf)) { throw "resvg did not create $output" }

Write-Host "Created $output"
