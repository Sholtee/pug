#############################################################################
# Update-GitHubPages.ps1                                                    #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Publishes updated artifacts to the gh-pages branch.          #
#############################################################################

#Requires -Version 7.4

param(
  [Parameter(Position = 0, Mandatory = $true)]
  [scriptblock] $updateContent,
  [Parameter(Position = 1, Mandatory = $true)]
  [string] $githubToken
)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

$ROOT = Join-Path $PSScriptRoot ".." | Resolve-Path
$GH_PAGES = Join-Path $ROOT "gh-pages"

if ([string]::IsNullOrWhiteSpace($githubToken)) { throw "GitHub token is not available" }

Remove-Item $GH_PAGES -Recurse -Force -ErrorAction SilentlyContinue

git clone --branch gh-pages "https://x-access-token:$githubToken@github.com/sholtee/pug.git" $GH_PAGES

& $updateContent $ROOT $GH_PAGES

Set-Location $GH_PAGES

git add .

if (-not (git diff --cached --name-only)) {
  Write-Host "Nothing to commit"
  return
}

# GitHub uses the bot's user ID (41898282) and login for its noreply address.
# https://github.com/actions/checkout#push-a-commit-using-the-built-in-token
git -c user.name='github-actions[bot]' -c user.email='41898282+github-actions[bot]@users.noreply.github.com' commit -m "[bot] update artifacts"
git push origin gh-pages
