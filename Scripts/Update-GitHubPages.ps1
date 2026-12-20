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

git config --global user.name "github-actions[bot]"
git config --global user.email "github-actions[bot]@users.noreply.github.com"
git clone --branch gh-pages "https://x-access-token:$githubToken@github.com/sholtee/pug.git" $GH_PAGES

& $updateContent $ROOT $GH_PAGES

Set-Location $GH_PAGES

git add .

if (-not (git diff --cached --name-only)) {
  Write-Host "Nothing to commit"
  return
}

git commit -m "[bot] update artifacts"
git push origin gh-pages
