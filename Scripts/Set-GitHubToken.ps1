#############################################################################
# Set-GitHubToken.ps1                                                       #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Stores the GitHub issue token in a PowerShell secret vault.  #
#############################################################################

param(
  [Parameter(Mandatory = $true)][securestring] $token
)

$ErrorActionPreference = "Stop"

if (-not (Get-Module Microsoft.PowerShell.SecretManagement -ListAvailable)) {
  Install-Module Microsoft.PowerShell.SecretManagement -Scope CurrentUser -Force
}
Import-Module Microsoft.PowerShell.SecretManagement -ErrorAction Stop

$VAULT_NAME = "PugSecrets"
$TOKEN_NAME = "PugGitHubIssueToken"

if (-not (Get-SecretVault -Name $VAULT_NAME -ErrorAction SilentlyContinue)) {
  if (-not (Get-Module Microsoft.PowerShell.SecretStore -ListAvailable)) {
    Install-Module Microsoft.PowerShell.SecretStore -Scope CurrentUser -Force
  }
  Register-SecretVault -Name $VAULT_NAME -ModuleName Microsoft.PowerShell.SecretStore
}

Set-Secret -Vault $VAULT_NAME -Name $TOKEN_NAME -Secret $token

Write-Host "Secret registered: $VAULT_NAME/$TOKEN_NAME"
