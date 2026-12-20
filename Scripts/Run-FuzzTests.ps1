#############################################################################
# Run-FuzzTests.ps1                                                         #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Runs fuzz targets or replays saved inputs.                   #
#############################################################################

#Requires -Version 7.4

[CmdletBinding(DefaultParameterSetName = 'Fuzz')]
param(
  [ValidateSet('Lexer', 'Parser', 'Composition', 'Diagnostics', IgnoreCase = $false)][string]$Target = 'Parser',
  [Parameter(ParameterSetName = 'Fuzz')][ValidateRange(1, 2147483647)][int]$Duration = 600,
  [Parameter(ParameterSetName = 'Replay', Mandatory)][string]$Replay
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

function Invoke-FuzzDriver([string]$DriverPath, [string]$Target, [int]$Duration, [string]$FixtureRoot) {
  $seedStages = switch ($Target) {
    'Parser'      { 'Lexer', 'Parser' }
    'Diagnostics' { 'Parser', 'Compilation' }
    default       { $Target }
  }

  # The driver accepts one target argument. The apphost lets us use it for the target name.
  $appHost = $IsWindows ? 'Harness/Pug.Fuzz.exe' : './Harness/Pug.Fuzz'
  $driverArguments = @(
    "--target_path=$appHost"
    "--target_arg=$Target"
    "-max_total_time=$Duration"
    '-timeout=10'
    '-max_len=16384'
    '-artifact_prefix=./'
    # libFuzzer writes discoveries to the first corpus directory.
    './Corpus'
    foreach ($stage in $seedStages) {
      Join-Path $FixtureRoot "$stage/PugFiles"
    }
  )
  & $DriverPath @driverArguments
}

# Resolve the replay input before switching to the repository root.
if ($Replay) {
  if (-not (Test-Path -LiteralPath $Replay -PathType Leaf)) { throw "Input file not found: $Replay" }
  $inputPath = (Resolve-Path -LiteralPath $Replay).Path
}

$fixtureVariable = $null
Push-Location -LiteralPath (Split-Path -LiteralPath $PSScriptRoot)
try {
  $publishDirectory = dotnet publish 'DotNet/Tests/Pug.Fuzz/Pug.Fuzz.csproj' -c Release -getProperty:PublishDir
  $assembly = Join-Path $publishDirectory 'Pug.Fuzz.dll'
  $fixtures = Join-Path $publishDirectory 'Corpus'
  
  if ($Target -in 'Parser', 'Composition') {
    # The staged harness resolves include and extends against the same published fixtures as replay.
    $fixtureVariable = "Env:PUG_FUZZ_$($Target.ToUpperInvariant())_FIXTURES"
    $previousFixtures = (Get-Item -LiteralPath $fixtureVariable -ErrorAction SilentlyContinue).Value
    Set-Item -LiteralPath $fixtureVariable -Value (Join-Path $fixtures "$Target/PugFiles")
  }

  if ($Replay) {
    dotnet $assembly $inputPath $Target
    Write-Host "Replayed '$inputPath' with $Target without a failure."
    return
  }

  $driverName = $IsWindows ? 'libfuzzer-dotnet.exe' : 'libfuzzer-dotnet'
  $driver = Join-Path $publishDirectory $driverName
  if (-not (Test-Path -LiteralPath $driver -PathType Leaf)) { throw "Expected the published fuzz driver at '$driver'." }

  $results = Join-Path $PWD.Path "Artifacts/Fuzz/$Target"
  $corpus = Join-Path $results 'Corpus'
  $harness = Join-Path $results 'Harness'
  New-Item -ItemType Directory -Path $corpus, $harness -Force | Out-Null

  # Restore an uninstrumented copy on every run. SharpFuzz rewrites the assembly in place.
  Get-ChildItem -LiteralPath $publishDirectory -Exclude Corpus, $driverName | Copy-Item -Destination $harness -Recurse -Force
  dotnet $assembly --instrument (Join-Path $harness 'Pug.dll') --target $Target

  Set-Location -LiteralPath $results
  Write-Host "Fuzzing $Target for $Duration seconds. Failures will be saved under '$results'."
  Invoke-FuzzDriver -DriverPath $driver -Target $Target -Duration $Duration -FixtureRoot $fixtures
} finally {
  if ($fixtureVariable) { Set-Item -LiteralPath $fixtureVariable -Value $previousFixtures }
  Pop-Location
}
