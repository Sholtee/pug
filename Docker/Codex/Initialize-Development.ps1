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

$resources = Join-Path ([Environment]::GetFolderPath('UserProfile')) '.serena/language_servers/static'
New-Item -ItemType Directory -Path $resources -Force | Out-Null
& /bin/cp --recursive --update=none /opt/serena-language-servers/. $resources
