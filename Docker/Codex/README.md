# Codex desktop in Docker

Run the [Linux desktop preview](https://learn.chatgpt.com/docs/linux/linux-app) in your browser through noVNC. Requires Docker with Linux containers and PowerShell 7 on the host.

## Start

From the repository root:

```powershell
pwsh -NoProfile -File ./Docker/Codex/Run-Container.ps1
```

The launcher builds the image, starts the container, and streams its logs.

1. Open [the desktop viewer](http://127.0.0.1:6080/vnc.html?resize=remote), click **Connect**, and enter your password (default: `codexdev`).
2. Sign in with ChatGPT using the browser inside the displayed desktop.
3. Select Codex and add `/workspace` as a project.

Override the viewer password with `-Password 'my-pass'` or `$env:VNC_PASSWORD` (6–8 printable ASCII characters; do not reuse an account password).

Press **Ctrl+C** in the launcher to stop. Quitting the app also stops the container; closing the viewer tab only disconnects it. Run the launcher again to resume.

## Updates and data

- Edit [Image/dependencies.json](Image/dependencies.json) to change dependency versions, then restart the launcher to rebuild.
- Settings, login, and browser data persist in `pug-codex_desktop-home`. Avoid `down --volumes` unless you intend to erase them.
- `/workspace` is the writable host checkout: edits, including Git operations, immediately affect host files.
- The viewer listens only on `127.0.0.1:6080`. The container runs non-root, but nested app/browser sandboxes are disabled and Codex defaults to Full access (`sandbox_mode = "danger-full-access"`, `approval_policy = "never"`), without command approval prompts. Credentials are stored in the home volume; outbound networking can reach host/LAN services.

On Linux, the checkout must be writable by UID/GID 1000. External Git worktree metadata is not mounted.

## Development

Includes .NET 11, PowerShell, Git, Python, uv, and Serena with its C# language server. The image exposes `dotnet` and `serena` in `/usr/local/bin` so they remain available when desktop login shells reset `PATH`. Inside the desktop terminal, target .NET 11 because the older runtimes are not installed:

```powershell
./Scripts/Watch-Command.ps1 { ./Scripts/Run-Tests.ps1 -Framework net11.0 }
./Scripts/Watch-Command.ps1 { ./Scripts/Run-IntegrationTests.ps1 -Framework net11.0 }
```

Initial restores need network access. Package builds currently require Linux x64.

To check development readiness from the host:

```powershell
docker compose -f Docker/Codex/compose.yaml exec codex pwsh -NoProfile -File /usr/local/bin/Test-Development.ps1
```
