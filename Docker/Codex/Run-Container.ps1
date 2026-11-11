#
# Run-Container.ps1
#
# Author: Denes Solti
#

#Requires -Version 7.6

param(
  [ValidatePattern('\A[\x20-\x7e]{6,8}\z')]
  [string] $Password,
  [Security.SecureString] $ApiKey
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$docker = (Get-Command docker -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$composeFile = Join-Path $PSScriptRoot 'compose.yaml'
$versions = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Image/dependencies.json') -Raw | ConvertFrom-Json
$buildArguments = @()
foreach ($tool in 'debian', 'dotnet', 'uv', 'powershell') {
  $buildArguments += @('--build-arg', "$($tool.ToUpperInvariant())_VERSION=$($versions.$tool)")
}
$previousPassword = $env:VNC_PASSWORD
$previousApiKey = $env:OPENAI_API_KEY

Write-Host 'Starting the Codex desktop. Press Ctrl+C here to stop it.'
Write-Host 'Viewer: http://127.0.0.1:6080/vnc.html?resize=remote'

try {
  if ($PSBoundParameters.ContainsKey('Password')) { $env:VNC_PASSWORD = $Password }
  if ($PSBoundParameters.ContainsKey('ApiKey')) {
    $env:OPENAI_API_KEY = [Net.NetworkCredential]::new('', $ApiKey).Password
  }
  & $docker compose -f $composeFile build @buildArguments codex
  # Attached mode shows logs and waits until Ctrl+C or the desktop exits.
  & $docker compose -f $composeFile up --no-build --exit-code-from codex codex
} finally {
  # PowerShell also runs finally on Ctrl+C. Stop only this service, retaining
  # the container and its persistent home volume for the next launch.
  try {
    & $docker compose -f $composeFile stop codex
  } finally {
    $env:VNC_PASSWORD = $previousPassword
    $env:OPENAI_API_KEY = $previousApiKey
  }
}
