#
# Create-PackageIcon.ps1
#
# Author: Denes Solti
#

param(
  [Parameter(Position = 0, Mandatory = $true)]
  [string] $outputDirectory
)

$ErrorActionPreference = "Stop"

$source = Join-Path $PSScriptRoot "../pug.svg"
$output = Join-Path (New-Item -ItemType Directory -Path $outputDirectory -Force).FullName "Icon.png"

$config = Get-Content -LiteralPath (Join-Path $PSScriptRoot "resvg.json") -Raw | ConvertFrom-Json
$architecture = [System.Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture.ToString().ToLowerInvariant()
$runtime = [System.Runtime.InteropServices.RuntimeInformation]
$osPlatform = [System.Runtime.InteropServices.OSPlatform]

if ($runtime::IsOSPlatform($osPlatform::Windows)) {
  $platformKey = "win-$architecture"
} elseif ($runtime::IsOSPlatform($osPlatform::Linux)) {
  $platformKey = "linux-$architecture"
} elseif ($runtime::IsOSPlatform($osPlatform::OSX)) {
  $platformKey = "osx-$architecture"
} else {
  throw "No resvg binary is available for this platform: $($runtime::OSDescription), $architecture"
}

$release = $config.platforms.$platformKey
if (-not $release) { throw "No resvg binary is available for this platform: $platformKey" }

$tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
$tempDirectory = Join-Path $tempRoot ("pug-resvg-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tempDirectory | Out-Null

try {
  $archive = Join-Path $tempDirectory $release.asset
  Invoke-WebRequest -Uri "https://github.com/linebender/resvg/releases/download/v$($config.version)/$($release.asset)" -OutFile $archive

  if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $release.sha256) {
    throw "The resvg download failed SHA-256 verification"
  }

  if ($release.asset.EndsWith(".zip")) {
    Expand-Archive -LiteralPath $archive -DestinationPath $tempDirectory
  } else {
    tar -xzf $archive -C $tempDirectory
    if ($LASTEXITCODE -ne 0) { throw "Failed to extract resvg" }
  }

  $binary = Get-ChildItem -LiteralPath $tempDirectory -Recurse -File -Filter $release.executable | Select-Object -First 1
  if (-not $binary) { throw "The resvg archive contains no $($release.executable)" }

  if (-not $runtime::IsOSPlatform($osPlatform::Windows)) {
    chmod +x $binary.FullName
    if ($LASTEXITCODE -ne 0) { throw "Failed to make resvg executable" }
  }

  & $binary.FullName --width 128 --height 128 $source $output
  if ($LASTEXITCODE -ne 0) { throw "Failed to render $source" }
  if (-not (Test-Path -LiteralPath $output -PathType Leaf)) { throw "resvg did not create $output" }

  Write-Host "Created $output"
} finally {
  Remove-Item -LiteralPath $tempDirectory -Recurse -Force
}
