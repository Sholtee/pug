#
# Get-GitHubIssue.ps1
#
# Author: Denes Solti
#

param(
  [Parameter(Position = 0, Mandatory = $true)]
  [ValidateRange(1, [int]::MaxValue)]
  [int] $issueId
)

$ErrorActionPreference = "Stop"

$env:POWERSHELL_TELEMETRY_OPTOUT = 'true'

Import-Module Microsoft.PowerShell.SecretManagement -ErrorAction Stop

$OWNER = "Sholtee"
$REPO = "pug"
$VAULT_NAME = "PugSecrets"
$TOKEN_NAME = "PugGitHubIssueToken"

$token = Get-Secret -Vault $VAULT_NAME -Name $TOKEN_NAME -AsPlainText
if ([string]::IsNullOrWhiteSpace($token)) { throw "Secret not found: $TOKEN_NAME" }

$response = Invoke-RestMethod `
  -Method Get `
  -Uri "https://api.github.com/repos/$OWNER/$REPO/issues/$issueId" `
  -Headers @{
    Authorization = "Bearer $token"
    Accept = "application/vnd.github+json"
    "X-GitHub-Api-Version" = "2022-11-28"
    "User-Agent" = "pug"
  }

$response.body
