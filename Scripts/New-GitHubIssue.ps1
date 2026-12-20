#############################################################################
# New-GitHubIssue.ps1                                                       #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Opens a GitHub issue using a title and a body from a file.   #
#############################################################################

param(
  [Parameter(Position = 0, Mandatory = $true)][string] $title,
  [Parameter(Position = 1, Mandatory = $true)][string] $bodyFile,
  [Parameter()][string[]] $labels = @(),
  [Parameter()][string[]] $assignees = @(),
  [Parameter()][switch] $dryRun
)

$ErrorActionPreference = "Stop"

if ($null -eq (Get-Module Microsoft.PowerShell.SecretManagement -ListAvailable)) {
  Install-Module Microsoft.PowerShell.SecretManagement -Scope CurrentUser -Force
}
Import-Module Microsoft.PowerShell.SecretManagement -ErrorAction Stop

$TOKEN_NAME = "PugGitHubIssueToken"

if (-not (Test-Path $bodyFile -PathType Leaf)) { throw "Body file not found: $bodyFile" }

$payload = [ordered] @{
  title = $title
  body = Get-Content -Path $bodyFile -Raw
}

if ($labels.Length -gt 0) { $payload.labels = $labels }

if ($assignees.Length -gt 0) { $payload.assignees = $assignees }

$json = $payload | ConvertTo-Json -Depth 10

if ($dryRun) {
  Write-Host $json
  return
}

$token = Get-Secret -Vault "PugSecrets" -Name $TOKEN_NAME -AsPlainText
if ([string]::IsNullOrWhiteSpace($token)) { throw "Secret not found: $TOKEN_NAME" }

Write-Host (Invoke-RestMethod `
  -Method Post `
  -Uri "https://api.github.com/repos/Sholtee/pug/issues" `
  -Headers @{
    Authorization = "Bearer $token"
    # Requests GitHub's REST API JSON response format.
    Accept = "application/vnd.github+json"
    "X-GitHub-Api-Version" = "2022-11-28"
    # Identifies this repo's helper script as the API client.
    "User-Agent" = "pug"
  } `
  -Body $json `
  -ContentType "application/json").html_url
