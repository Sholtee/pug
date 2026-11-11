#
# Initialize-Development.ps1
#
# Author: Denes Solti
#

#Requires -Version 7.6

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

# A persistent home hides files supplied by a rebuilt image. Add only a missing
# Serena registration, retaining custom settings and explicitly disabled servers.
New-Item -ItemType Directory -Path $env:CODEX_HOME -Force | Out-Null
$configPath = Join-Path $env:CODEX_HOME 'config.toml'
if (!(Test-Path -LiteralPath $configPath)) {
  Copy-Item -LiteralPath /etc/codex/config.toml -Destination $configPath
}
& /usr/bin/python3 -c @'
import pathlib
import sys
import tomlkit

path = pathlib.Path(sys.argv[1])
config = tomlkit.parse(path.read_text(encoding="utf-8"))
servers = config.setdefault("mcp_servers", tomlkit.table())
if "serena" not in servers:
    defaults = tomlkit.parse(pathlib.Path("/etc/codex/config.toml").read_text(encoding="utf-8"))
    servers["serena"] = defaults["mcp_servers"]["serena"]
    path.write_text(tomlkit.dumps(config), encoding="utf-8")
'@ $configPath

# Use the desktop's bundled CLI to store credentials in the container home.
# Supplying a key explicitly replaces any previously cached sign-in.
if ($env:OPENAI_API_KEY) {
  try {
    $codex = dpkg-query -L chatgpt | Where-Object {
      $_ -match '/codex$' -and (Test-Path -LiteralPath $_ -PathType Leaf)
    } | Select-Object -First 1
    if (!$codex) { throw 'The desktop package does not contain the Codex CLI.' }
    $env:OPENAI_API_KEY | & $codex -c 'cli_auth_credentials_store="file"' login --with-api-key
  } finally {
    Remove-Item Env:\OPENAI_API_KEY
  }
}

$resources = Join-Path ([Environment]::GetFolderPath('UserProfile')) '.serena/language_servers/static'
New-Item -ItemType Directory -Path $resources -Force | Out-Null
& /bin/cp --recursive --update=none /opt/serena-language-servers/. $resources
