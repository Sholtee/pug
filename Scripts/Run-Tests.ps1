#############################################################################
# Run-Tests.ps1                                                             #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Runs the .NET and Node.js tests and collects coverage.       #
#############################################################################

#Requires -Version 7.6

param(
  [string] $Filter,
  [string] $Framework,
  [ValidateSet('quiet', 'minimal', 'normal', 'detailed')]
  [string] $Verbosity = 'normal',
  [ValidateSet('All', 'DotNet', 'Node')]
  [string] $Platform = 'All'
)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

if ($Platform -eq 'Node' -and $Framework) {
  throw "-Framework cannot be combined with -Platform Node."
}

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
& ([System.IO.Path]::Combine($root, "Scripts", "Install-Tools.ps1"))

$resultsDirectory = [System.IO.Path]::Combine($root, 'Artifacts', 'Tests')
New-Item -ItemType Directory -Path $resultsDirectory -Force | Out-Null

function Run-DotNetTests(
  [Parameter(Position=0, Mandatory=$true)][System.IO.FileInfo] $project,
  [Parameter(Position=1, Mandatory=$true)][string] $coverageFile
) {
  $shortName = $project.BaseName
  $testArguments = @(
    "test", $project.FullName, "--configuration", "Debug", "--disable-build-servers"
    "-p:TestTfmsInParallel=false"
    "--results-directory", $resultsDirectory
    "--logger", "console;verbosity=$Verbosity"
    "--logger", "junit;LogFilePath=$resultsDirectory/$shortName.{framework}.Results.xml"
    "-p:UseSharedCompilation=false"
  )
  if ($Filter) { $testArguments += @("--filter", $Filter) }
  if ($Framework) { $testArguments += @("--framework", $Framework) }

  Write-Host "`n-------------------------------------------$shortName tests (with coverage)-------------------------------------------"
  dotnet tool run dotnet-coverage collect `
    --settings ([System.IO.Path]::Combine($root, "DotNet", "Tests", "CoverageSettings.xml")) `
    --output $coverageFile `
    dotnet @testArguments
}

function Run-NodeTests(
  [Parameter(Position=0, Mandatory=$true)][System.IO.FileInfo] $project,
  [Parameter(Position=1, Mandatory=$true)][string] $coverageFile
) {
  $shortName = $project.BaseName
  Write-Host "`n$shortName (Vitest with coverage)"
  dotnet build $project.FullName --configuration Debug --disable-build-servers
  $testArguments = @(
    "--prefix", $project.DirectoryName, "test", "--", "--coverage"
    "--reporter=$($Verbosity -in 'quiet', 'minimal' ? 'dot' : 'verbose')"
    "--reporter=junit"
    "--outputFile.junit=$resultsDirectory/$shortName.Results.xml"
  )
  if ($Filter) { $testArguments += $Filter }
  npm @testArguments

  # ReportGenerator uses Istanbul's root Cobertura package name as its assembly label.
  $coverage = [xml](Get-Content -Raw -LiteralPath $coverageFile)
  foreach ($package in $coverage.SelectNodes('/coverage/packages/package[@name="main"]')) {
    $package.SetAttribute('name', ($shortName -replace '\.Tests?$', ''))
  }
  $coverage.Save($coverageFile)
}

Push-Location $root
try {
  # Keep SDK assemblies in the dotnet process; they may target a newer runtime than PowerShell.
  $solutionProjects = dotnet sln (Join-Path $root "Pug.slnx") list

  $testProjects = @(
    $solutionProjects |
      Where-Object { $_ -match 'Tests?\.[^\\/]*proj$' } |
      ForEach-Object { Get-Item -LiteralPath $_ } |
      Sort-Object -Property FullName
  )
  if ($Platform -eq 'Node') {
    $testProjects = @($testProjects | Where-Object Extension -eq '.esproj')
  } elseif ($Platform -eq 'DotNet' -or $Framework) {
    $testProjects = @($testProjects | Where-Object Extension -ne '.esproj')
  }
  if ($testProjects.Count -eq 0) { throw "No test projects found" }

  if ($Framework) {
    $testProjects = @($testProjects | Where-Object {
      $properties = dotnet msbuild $_.FullName -nologo -p:Configuration=Debug -getProperty:TargetFramework,TargetFrameworks
      $targets = ($properties | ConvertFrom-Json).Properties
      $Framework -eq $targets.TargetFramework -or $Framework -in ($targets.TargetFrameworks -split ';')
    })
    if ($testProjects.Count -eq 0) { throw "No test projects target '$Framework'" }
  }

  $coverageFiles = @()
  foreach ($testProject in $testProjects) {
    & ($testProject.Extension -eq '.esproj' ? 'Run-NodeTests' : 'Run-DotNetTests') `
      $testProject `
      (Join-Path $resultsDirectory "$($testProject.BaseName).Coverage.xml" -OutVariable +coverageFiles)
  }

  dotnet tool run reportgenerator `
    -reports:((Get-Item -LiteralPath $coverageFiles).FullName -join ';') `
    -targetdir:(Join-Path $resultsDirectory 'CoverageReport') `
    -reporttypes:Html_Dark
} finally {
  Pop-Location
}
