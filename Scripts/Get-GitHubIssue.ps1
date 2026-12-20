#############################################################################
# Get-GitHubIssue.ps1                                                       #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Retrieves the body of a GitHub issue by number.              #
#############################################################################

param(
  [Parameter(Position = 0, Mandatory = $true)]
  [ValidateRange(1, [int]::MaxValue)]
  [int] $issueId
)

$ErrorActionPreference = "Stop"

Import-Module Microsoft.PowerShell.SecretManagement -ErrorAction Stop

$TOKEN_NAME = "PugGitHubIssueToken"

$token = Get-Secret -Vault "PugSecrets" -Name $TOKEN_NAME -AsPlainText
if ([string]::IsNullOrWhiteSpace($token)) { throw "Secret not found: $TOKEN_NAME" }

(Invoke-RestMethod `
  -Method Get `
  -Uri "https://api.github.com/repos/Sholtee/pug/issues/$issueId" `
  -Headers @{
    Authorization = "Bearer $token"
    Accept = "application/vnd.github+json"
    "X-GitHub-Api-Version" = "2022-11-28"
    "User-Agent" = "pug"
  }).body
