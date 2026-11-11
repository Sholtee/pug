#
# Start-Desktop.ps1
#
# Author: Denes Solti
#

#Requires -Version 7.6

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-StrictMode -Version Latest

function Initialize-DBusSession {
  param([string[]] $Arguments = @())

  # D-Bus needs this directory before it starts, including on a fresh /tmp mount.
  install -d -m 0700 -- $env:XDG_RUNTIME_DIR
  if (!$env:DBUS_SESSION_BUS_ADDRESS) {
    Switch-Process -WithCommand (@(
      'dbus-run-session', '--', 'pwsh', '-NoLogo', '-NoProfile', '-NonInteractive',
      '-File', $PSCommandPath
    ) + $Arguments)
  }
}

function Initialize-CodexConfiguration {
  # A persistent home hides files supplied by a rebuilt image. Merge defaults
  # before the app starts, retaining custom settings and disabled servers.
  New-Item -ItemType Directory -Path $env:CODEX_HOME -Force | Out-Null
  $configPath = Join-Path $env:CODEX_HOME 'config.toml'
  if (!(Test-Path -LiteralPath $configPath)) {
    Copy-Item -LiteralPath /etc/codex/config.toml -Destination $configPath
  }
  & /usr/bin/python3 -c @'
import json
import pathlib
import sys
import time
import tomlkit
import uuid

path = pathlib.Path(sys.argv[1])
original = path.read_text(encoding="utf-8")
config = tomlkit.parse(original)
state_path = path.with_name(".codex-global-state.json")
state = json.loads(state_path.read_text(encoding="utf-8")) if state_path.exists() else {}
servers = config.setdefault("mcp_servers", tomlkit.table())
if "serena" not in servers:
    defaults = tomlkit.parse(pathlib.Path("/etc/codex/config.toml").read_text(encoding="utf-8"))
    servers["serena"] = defaults["mcp_servers"]["serena"]
config.setdefault("desktop", tomlkit.table()).setdefault("appearanceTheme", state.get("appearanceTheme", "dark"))
if tomlkit.dumps(config) != original:
    path.write_text(tomlkit.dumps(config), encoding="utf-8")

# Seed the pinned app build's project format once, including an existing login.
# Later project selections, renames, and removals remain under the user's control.
if not state.get("pug-docker-project-initialized"):
    projects = state.setdefault("local-projects", {})
    project_id = next((key for key, value in projects.items() if value["rootPaths"] == ["/workspace"]), None)
    if project_id is None:
        project_id = str(uuid.uuid4())
        now = int(time.time() * 1000)
        projects[project_id] = dict(id=project_id, name="PUG", rootPaths=["/workspace"], createdAt=now, updatedAt=now)
        state.setdefault("project-order", []).append(project_id)
    owner = state.get("electron-renderer-content-owner")
    selection_key = "selected-project" if owner is None else f"electron-owner-value:selected-project:{owner}"
    if state.get(selection_key) is None:
        state[selection_key] = dict(type="local", projectId=project_id)
    state["pug-docker-project-initialized"] = True
    temporary = state_path.with_suffix(".json.tmp")
    temporary.write_text(json.dumps(state, indent=2) + "\n", encoding="utf-8")
    temporary.replace(state_path)
'@ $configPath
}

function Initialize-SerenaCache {
  $resources = Join-Path ([Environment]::GetFolderPath('UserProfile')) '.serena/language_servers/static'
  New-Item -ItemType Directory -Path $resources -Force | Out-Null
  & /bin/cp --recursive --update=none /opt/serena-language-servers/. $resources
}

function Initialize-DesktopSignals {
  # Native signal callbacks run outside PowerShell's runspace. This small bridge
  # only records the request; the PowerShell loop owns service shutdown and cleanup.
  Add-Type -TypeDefinition @'
using System.Runtime.InteropServices;
using System.Threading;

public static class DesktopSignals
{
    public static int ExitCode;

    public static PosixSignalRegistration Register(PosixSignal signal, int exitCode)
    {
        return PosixSignalRegistration.Create(signal, context =>
        {
            context.Cancel = true;
            Interlocked.CompareExchange(ref ExitCode, exitCode, 0);
        });
    }
}
'@
}

function Start-DesktopProcess {
  param([string] $FileName, [string[]] $Arguments = @(), [switch] $Quiet)

  # ArgumentList preserves empty arguments, spaces, and sign-in callback URLs.
  $startInfo = [Diagnostics.ProcessStartInfo]@{
    FileName = $FileName
    UseShellExecute = $false
    RedirectStandardOutput = [bool]$Quiet
    RedirectStandardError = [bool]$Quiet
  }
  foreach ($argument in $Arguments) { $startInfo.ArgumentList.Add($argument) }
  $process = [Diagnostics.Process]::Start($startInfo)
  if ($Quiet) {
    $null = $process.StandardOutput.BaseStream.CopyToAsync([IO.Stream]::Null)
    $null = $process.StandardError.BaseStream.CopyToAsync([IO.Stream]::Null)
  }
  return $process
}

function Initialize-VncPassword {
  # The private runtime directory protects the encoder's output while it is written.
  $password = $env:VNC_PASSWORD
  if (!$password -or $password -cnotmatch '\A[\x20-\x7e]{6,8}\z') {
    throw 'VNC_PASSWORD must contain 6 to 8 printable ASCII characters.'
  }
  $passwordFile = Join-Path $env:XDG_RUNTIME_DIR 'vnc.passwd'
  # PowerShell 7.4+ preserves native stdout bytes when redirecting to a file.
  $password | tigervncpasswd -f > $passwordFile
  chmod 0600 -- $passwordFile
  return $passwordFile
}

function Wait-DesktopDisplay {
  param([Diagnostics.Process] $DisplayProcess)

  $readiness = [Diagnostics.Stopwatch]::StartNew()
  $ready = $false
  while ($readiness.Elapsed.TotalSeconds -lt 10 -and ![DesktopSignals]::ExitCode) {
    $probe = Start-DesktopProcess 'xdpyinfo' -Quiet
    try {
      if ($probe.WaitForExit(1000)) { $ready = $probe.ExitCode -eq 0 }
      else { $probe.Kill($true); $probe.WaitForExit() }
    } finally { $probe.Dispose() }
    if ($ready) { break }
    if ($DisplayProcess.HasExited) { throw 'The virtual display failed to start.' }
    Start-Sleep -Milliseconds 100
  }
  if (!$ready -and ![DesktopSignals]::ExitCode) { throw 'Timed out waiting for the virtual display.' }
}

Initialize-DBusSession -Arguments $args
Initialize-DesktopSignals
Initialize-CodexConfiguration
Initialize-SerenaCache

$services = [Collections.Generic.List[Diagnostics.Process]]::new()
$signals = @(
  [DesktopSignals]::Register([Runtime.InteropServices.PosixSignal]::SIGTERM, 143)
  [DesktopSignals]::Register([Runtime.InteropServices.PosixSignal]::SIGINT, 130)
)
$exitCode = 1

try {
  $passwordFile = Initialize-VncPassword

  # Raw VNC and X11 remain container-local. Only noVNC is published by Compose.
  $display = Start-DesktopProcess 'Xtigervnc' @(
    $env:DISPLAY, '-geometry', '1600x1000', '-depth', '24',
    '-rfbport', '5900', '-localhost', 'yes', '-SecurityTypes', 'VncAuth',
    '-PasswordFile', $passwordFile, '-AlwaysShared', '-nolisten', 'tcp', '-ac'
  )
  $services.Add($display)

  Wait-DesktopDisplay $display
  if ([DesktopSignals]::ExitCode) { return }
  # A display can exit during a successful readiness probe.
  if ($display.HasExited) { $exitCode = $display.ExitCode; return }

  $services.Add((Start-DesktopProcess 'openbox'))
  $services.Add((Start-DesktopProcess 'websockify' @('--web=/usr/share/novnc', '0.0.0.0:6080', '127.0.0.1:5900')))
  $services.Add((Start-DesktopProcess (Join-Path $PSScriptRoot 'launch-chatgpt.sh') $args))
  Write-Host "`nOpen http://127.0.0.1:6080/vnc.html?resize=remote"

  # Process objects retain early exits while the other services are starting.
  while (![DesktopSignals]::ExitCode) {
    $finished = $services | Where-Object HasExited | Select-Object -First 1
    if ($finished) { $exitCode = $finished.ExitCode; break }
    Start-Sleep -Milliseconds 100
  }
} catch {
  [Console]::Error.WriteLine($_.Exception.Message)
} finally {
  # Give all services a chance to stop together, then bound shutdown so a stuck
  # process cannot keep Docker stop (or a failed startup) waiting indefinitely.
  $PSNativeCommandUseErrorActionPreference = $false
  foreach ($service in $services) {
    if (!$service.HasExited) {
      & /usr/bin/kill -TERM -- $service.Id 2>$null
    }
  }
  foreach ($service in $services) {
    if (!$service.WaitForExit(3000)) { $service.Kill($true); $service.WaitForExit() }
    $service.Dispose()
  }
  foreach ($signal in $signals) { $signal.Dispose() }
  # SIGINT can cancel PowerShell's pipeline directly into finally, bypassing
  # normal control flow after the service loop.
  if ([DesktopSignals]::ExitCode) { $exitCode = [DesktopSignals]::ExitCode }
  exit $exitCode
}
