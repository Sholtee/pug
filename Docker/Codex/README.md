# Codex desktop in Docker

Run the [official Linux desktop preview](https://learn.chatgpt.com/docs/linux/linux-app) through noVNC in your browser. The host needs Docker with Linux containers and a browser; the app and its sign-in browser are installed inside the container. This is a custom deployment. Linux Computer Use is not yet available.

## Start

From the repository root:

```powershell
pwsh -NoProfile -File ./Docker/Codex/Run-Container.ps1
```

The launcher builds and starts the container, displays its logs, and waits. Press **Ctrl+C** in that terminal to stop the container. It also returns if the desktop exits. The script finds `compose.yaml` relative to itself, so it can be launched from any working directory.

To supply a viewer password for this launch:

```powershell
pwsh -NoProfile -File ./Docker/Codex/Run-Container.ps1 -Password 'my-pass'
```

Open [the desktop viewer](http://127.0.0.1:6080/vnc.html?resize=remote), click Connect, and enter your password (default **`codexdev`**). `-Password` takes precedence over `$env:VNC_PASSWORD`, followed by the default in `compose.yaml`. The launcher restores the previous environment value when it exits. Restart the launcher to apply a change; no image rebuild is required for the password. Use 6-8 printable ASCII characters and never reuse an account password. The shared default is visible in the source; the Dockerfile retains it as a fallback for direct container runs.

Sign in using the browser **inside the displayed desktop**, select Codex, and open `/workspace`. The app and browser inherit stdout and stderr, so their native output appears alongside startup diagnostics in Docker's logs.

Compose sets `RUST_LOG=off` to disable Rust diagnostics and mounts `/home/codex/.codex/log` on a private in-memory filesystem (`tmpfs`) with a 10 GiB size limit. Space is allocated on demand and shares the container's 24 GiB memory limit with the app and other processes. Files still written there are cleared when the container stops. Logs elsewhere in the app profile are unaffected. Existing logs in the persistent home volume are hidden by the mount, not deleted. Run `Run-Container.ps1` again to recreate the container with these settings.

## Stop and update

- Stop: press Ctrl+C in the launcher, or run `docker compose -f Docker/Codex/compose.yaml stop codex` from another terminal.
- Resume: run `Run-Container.ps1` again. For detached operation, use `docker compose -f Docker/Codex/compose.yaml up --build -d`.
- Update: stop the launcher, run `docker compose -f Docker/Codex/compose.yaml build --pull --no-cache`, then resume.

Quitting the app stops the container; closing the host browser tab only disconnects the viewer. Settings, login, and browser data persist in `pug-codex_desktop-home`. Avoid `down --volumes` unless you intend to erase them. The earlier CLI volume is left untouched.

## Boundaries

- **The checkout is writable.** Changes under `/workspace`, including `.git`, immediately affect host files. Other host directories, devices, display sockets, and the Docker socket are not mounted.
- The container runs non-root with a read-only root filesystem, dropped capabilities, and resource limits. Only its home, temporary storage, shared memory, and checkout are writable. The viewer is published only on `127.0.0.1:6080`; the shared default password provides no protection from anyone who knows it.
- Docker provides isolation: nested app/browser sandboxes are disabled, and Codex starts with `danger-full-access` plus `on-request` approvals. Credentials use file storage without a keyring; treat the home volume as sensitive.
- Outbound networking can reach host/LAN services. Container vulnerabilities and later execution of modified scripts can still affect the host. Use a separate VM for a stronger boundary.

Rendering uses software; audio and native host desktop integration are not configured. PowerShell 7.6 is installed, but the repository's .NET SDK/build toolchain is not. On Linux, the checkout must be writable by UID/GID 1000. External Git worktree metadata is not mounted.

## PowerShell scripts

`Run-Container.ps1` runs on the host and manages the container's lifetime. Inside Docker, `Install-Desktop.ps1` configures the image, `Start-Desktop.ps1` starts and supervises the desktop, and `Test-Desktop.ps1` implements the existing Compose display/viewer healthcheck. PowerShell is also the container user's default shell. The Dockerfile uses a short POSIX shell bootstrap to install PowerShell before switching its build shell to `pwsh`.

The two small `.sh` launchers retain a single POSIX `exec` command to preserve app/browser signals and exit status while inheriting stdout and stderr. They contain no Bash-specific logic. All setup and session logic is in the PowerShell scripts.

Inspect startup with `docker compose -f Docker/Codex/compose.yaml ps` and `logs --tail 100 codex`. A healthy container confirms the display and viewer respond; app sign-in and actual agent work still need a runtime check.
