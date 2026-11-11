#
# Install-Desktop.ps1
#
# Author: Denes Solti
#

#Requires -Version 7.6

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

# Runs only while building the image. Every package and setting stays inside it.
# Chromium handles sign-in; Openbox and TigerVNC supply the virtual desktop;
# noVNC/websockify expose it to the host browser. The remaining packages provide
# desktop integration, fonts, readiness probes, and development dependencies.
$packages = @(
  'chromium', 'dbus-x11', 'desktop-file-utils',
  'fonts-dejavu-core', 'fonts-noto-color-emoji', 'git', 'novnc', 'openbox',
  'patch', 'procps', 'python3', 'python3-tomlkit', 'python3-venv',
  'libgssapi-krb5-2', 'libicu76', 'libssl3t64', 'libstdc++6', 'zlib1g',
  'tigervnc-standalone-server', 'tigervnc-tools', 'websockify',
  'x11-utils', 'xdg-utils', 'xterm'
)
apt-get install -y --no-install-recommends @packages

# Keep executables outside the persistent home so image upgrades also update
# existing profiles. Seed Roslyn's writable cache at startup, without downloads.
uv venv --python /usr/bin/python3 /opt/serena
uv pip install --python /opt/serena/bin/python "serena-agent==$($env:SERENA_VERSION)"
serena download-ls-dependencies csharp
Move-Item -LiteralPath /root/.serena/language_servers/static -Destination /opt/serena-language-servers
uv cache clean

$appUrl = $env:CHATGPT_DEB_URL
if (!$appUrl) {
  $appUrl = "https://persistent.oaistatic.com/codex-app-prod/linux/deb/latest/chatgpt_$($env:TARGETARCH).deb"
}
curl --fail --location --retry 3 $appUrl --output /tmp/chatgpt.deb
apt-get install -y --no-install-recommends /tmp/chatgpt.deb
Remove-Item -LiteralPath /tmp/chatgpt.deb
Get-ChildItem -LiteralPath /var/lib/apt/lists -Force | Remove-Item -Recurse -Force

git config --system --add safe.directory /workspace
useradd --create-home --uid 1000 --user-group --shell /usr/bin/pwsh codex
install -d -o codex -g codex -m 0700 /home/codex/.codex
install -d -o codex -g codex /workspace

# Preserve the package's URI handlers, applying the same container flags when
# a browser callback starts another app instance.
foreach ($path in (dpkg-query -L chatgpt)) {
  if ($path -like '/usr/share/applications/*.desktop') {
    $entry = Get-Content -LiteralPath $path -Raw
    $entry = $entry -replace '(?m)^Exec=.*$', 'Exec=/usr/local/bin/launch-chatgpt.sh %U'
    Set-Content -LiteralPath $path -Value $entry -NoNewline
  }
}
update-desktop-database /usr/share/applications
# Separate strings use Linux line endings even when this script was checked out
# with CRLF. A trailing CR makes xdg-mime ignore the configured desktop filename.
$defaultApplications = @(
  '[Default Applications]'
  'x-scheme-handler/http=container-browser.desktop'
  'x-scheme-handler/https=container-browser.desktop'
  'text/html=container-browser.desktop'
)
Set-Content -LiteralPath /etc/xdg/mimeapps.list -Value $defaultApplications
