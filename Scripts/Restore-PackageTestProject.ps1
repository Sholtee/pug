#
# Restore-PackageTestProject.ps1
#
# Author: Denes Solti
#

param(
  [Parameter(Mandatory)] [string] $Project,
  [string[]] $ConsumerArguments = @()
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectName = [System.IO.Path]::GetFileNameWithoutExtension($Project)
$runDirectory = [System.IO.Path]::Combine($root, 'OBJ', $projectName, 'Package')
$feed = Join-Path $runDirectory 'feed'

# Reusing a version must still test the package packed by this invocation.
foreach ($generatedPath in @($feed, ([System.IO.Path]::Combine($root, 'PACKAGES', 'pug')))) {
  if (Test-Path -LiteralPath $generatedPath) { Remove-Item -LiteralPath $generatedPath -Recurse -Force }
}
New-Item -ItemType Directory -Path $feed -Force | Out-Null

# NuGet resolves the relative 'feed' source next to the config file.
$config = Join-Path $runDirectory 'NuGet.Config'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'PackageTests.NuGet.Config') -Destination $config
$properties = @("-p:RestoreConfigFile=$config", '-p:UseSharedCompilation=false')

Write-Host "`n--- Pack Pug (Release) ---"
$library = [System.IO.Path]::Combine($root, 'Src', 'Pug', 'Pug.csproj')
dotnet pack $library --configuration Release --output $feed --disable-build-servers @properties | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Test package creation failed' }

Write-Host "`n--- Restore $projectName ---"
$consumerProperties = $properties + "-p:PugPackageTestRunner=true" + $ConsumerArguments
dotnet restore $Project --force --disable-build-servers @consumerProperties | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Restore of $projectName failed" }

# The caller builds or publishes with the same framework, RID, and package settings.
return $consumerProperties
