#
# Test-Development.ps1
#
# Author: Denes Solti
#

#Requires -Version 7.6

param([string] $Workspace = '/workspace')

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 'true'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:POWERSHELL_TELEMETRY_OPTOUT = 'true'

# Run on demand inside the container. Restores need NuGet access on a cold home;
# builds and Serena use the checkout's normal BIN, OBJ, PACKAGES and .serena paths.
if (!$IsLinux) { throw 'Run this check inside the Codex development container.' }
$Workspace = (Resolve-Path -LiteralPath $Workspace).Path
if (!(Test-Path -LiteralPath (Join-Path $Workspace 'Pug.slnx'))) {
  throw "Mount the Pug checkout at $Workspace before running this check."
}

Write-Host 'Checking the .NET 11 SDK and runtimes...'
$sdks = @(dotnet --list-sdks)
$runtimes = @(dotnet --list-runtimes)
$sdks + $runtimes | Write-Host
if (!($sdks -match '^11\.')) { throw 'The .NET 11 SDK is missing.' }
foreach ($runtime in @('Microsoft.NETCore.App', 'Microsoft.AspNetCore.App')) {
  if (!($runtimes -match "^$([regex]::Escape($runtime)) 11\.")) {
    throw "The .NET 11 $runtime runtime is missing."
  }
}
uv --version

Write-Host 'Checking development tools in a desktop login shell...'
pwsh -Login -NoProfile -NonInteractive -Command {
  $ErrorActionPreference = 'Stop'
  $PSNativeCommandUseErrorActionPreference = $true
  dotnet --version
  serena --version
}

Push-Location -LiteralPath $Workspace
try {
  Write-Host 'Restoring and launching the repository tools...'
  dotnet tool restore --tool-manifest ./dotnet-tools.json --verbosity normal
  dotnet tool run docfx -- --version
  dotnet tool run dotnet-coverage -- --version
  dotnet tool run reportgenerator -- -help

  Write-Host 'Building the .NET 11 unit-test project without running the suite...'
  dotnet build ./Tests/Pug.Tests/Pug.Tests.csproj --framework net11.0 --configuration Debug --verbosity normal --disable-build-servers -p:UseSharedCompilation=false

  Write-Host 'Checking Serena C# symbol lookup and references in the mounted checkout...'
  serena project health-check $Workspace
  Write-Host 'Development checks passed.'
} finally {
  Pop-Location
}
