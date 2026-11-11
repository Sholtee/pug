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

For [API-key authentication](https://learn.chatgpt.com/docs/auth#sign-in-with-an-api-key) without a ChatGPT browser login, run this in PowerShell 7.6 or newer:

```powershell
./Docker/Codex/Run-Container.ps1 -ApiKey (Read-Host 'OpenAI API key' -AsSecureString)
```

The launcher also accepts an existing `$env:OPENAI_API_KEY`; `-ApiKey` takes precedence and the previous environment value is restored when the launcher exits. Direct Compose launches read `OPENAI_API_KEY` from the environment as well.

Startup pipes the supplied key to the desktop's bundled Codex CLI, storing credentials in the persistent container home before the app starts. Supplying a key replaces any cached sign-in. Later launches can reuse the saved credentials without supplying the key again. API usage is billed to the key's OpenAI Platform account; some ChatGPT cloud features are unavailable. The key is passed as a runtime environment variable, so users with Docker access can inspect it; it is never included in the image build.

Without a supplied key or saved credentials, use **Sign in another way** on the desktop's sign-in screen to enter a key, or sign in with ChatGPT using the browser **inside the displayed desktop**. Select Codex and open `/workspace`. The app and browser inherit stdout and stderr, so their native output appears alongside startup diagnostics in Docker's logs.

Compose sets `RUST_LOG=off` to disable Rust diagnostics and mounts `/home/codex/.codex/log` on a private in-memory filesystem (`tmpfs`) with a 10 GiB size limit. Space is allocated on demand and shares the container's 24 GiB memory limit with the app and other processes. Files still written there are cleared when the container stops. Logs elsewhere in the app profile are unaffected. Existing logs in the persistent home volume are hidden by the mount, not deleted. Run `Run-Container.ps1` again to recreate the container with these settings.

## Stop and update

- Stop: press Ctrl+C in the launcher, or run `docker compose -f Docker/Codex/compose.yaml stop codex` from another terminal.
- Resume: run `Run-Container.ps1` again. After the launcher has built the image, detached operation is available with `docker compose -f Docker/Codex/compose.yaml up -d`.
- Update: stop the launcher, edit `Docker/Codex/Image/dependencies.json`, then resume. The launcher passes the versions to the image build.

Quitting the app stops the container; closing the host browser tab only disconnects the viewer. Settings, login, and browser data persist in `pug-codex_desktop-home`. Avoid `down --volumes` unless you intend to erase them. The earlier CLI volume is left untouched.

## Boundaries

- **The checkout is writable.** Changes under `/workspace`, including `.git`, immediately affect host files. Other host directories, devices, display sockets, and the Docker socket are not mounted.
- The container runs non-root with a read-only root filesystem, dropped capabilities, and resource limits. Only its home, temporary storage, shared memory, and checkout are writable. The viewer is published only on `127.0.0.1:6080`; the shared default password provides no protection from anyone who knows it.
- Docker provides isolation: nested app/browser sandboxes are disabled, and Codex starts with `danger-full-access` plus `on-request` approvals. Credentials use file storage without a keyring; treat the home volume as sensitive.
- Outbound networking can reach host/LAN services. Container vulnerabilities and later execution of modified scripts can still affect the host. Use a separate VM for a stronger boundary.

Rendering uses software; audio and native host desktop integration are not configured. On Linux, the checkout must be writable by UID/GID 1000. External Git worktree metadata is not mounted.

## Development tools

The image includes the .NET 10 SDK and runtime, PowerShell, Git, Python 3, uv, and Serena with its Roslyn C# language server. Serena runs as a Codex-managed stdio MCP server for `/workspace`; its executable and Python environment live outside the persistent home so rebuilding also updates existing profiles.

[Image/dependencies.json](Image/dependencies.json) contains the Debian, .NET, uv, PowerShell, Serena, and app versions as key/value pairs. Comments explain each dependency's purpose. Both readers use PowerShell's `ConvertFrom-Json`, which accepts `//` and `/* ... */` comments; strict JSON parsers may reject this file.

Its `apt` object lists the installer's Debian packages. These use `null` to select the available repository versions within Debian trixie, avoiding exact pins that may disappear from live repositories. Fresh builds can therefore resolve different package versions. A version string can still pin an individual package as `package=version`, provided that version remains available; transitive dependencies resolve normally. Edit a value and run the launcher to rebuild. Docker may reuse cached package layers; refreshing repository packages without a dependency-file change requires a build with `--no-cache`. Direct Docker/Compose builds must supply the same four build arguments as the launcher.

Startup adds the default Serena registration only when it is missing from the container's Codex configuration. Existing settings and custom or disabled Serena entries are preserved. Credentials are preserved unless an API key is supplied. The predownloaded language server is copied into the container user's writable cache without replacing existing files. No host Codex configuration is used.

The repository's DocFX, coverage, and ReportGenerator tools are restored from `dotnet-tools.json` by its helper scripts. Project packages and the package-icon renderer are also restored on demand, so initial development commands need access to NuGet and GitHub. The repository currently supplies a Linux x64 icon renderer; Linux ARM64 package builds remain unsupported by that renderer configuration.

This image deliberately omits .NET Core 3.1 and .NET Framework. Select `net10.0` when running tests inside the desktop terminal:

```powershell
./Scripts/Watch-Command.ps1 { ./Scripts/Run-Tests.ps1 -Framework net10.0 }
./Scripts/Watch-Command.ps1 { ./Scripts/Run-IntegrationTests.ps1 -Framework net10.0 }
```

Omitting `-Framework` keeps the repository runners' normal full-framework behavior, which requires additional runtimes outside this image. Benchmarks already target .NET 10.

After starting the container, run the separate development check from the host:

```powershell
docker compose -f Docker/Codex/compose.yaml exec codex pwsh -NoProfile -File /usr/local/bin/Test-Development.ps1
```

Rebuild and restart with `Run-Container.ps1` to apply image changes; the persistent home volume can be retained.

## PowerShell scripts

`Run-Container.ps1` runs on the host and manages the container's lifetime. It stays beside this README and `compose.yaml`; all image build inputs, container scripts, and assets live under `Image/`, which is the Compose build context.

Inside Docker, `Install-Desktop.ps1` configures the image. `Start-Desktop.ps1` initializes missing profile defaults, optional API-key authentication, and the Serena cache before starting and supervising the desktop. Configuration is seeded from `/etc/codex/config.toml` when missing, including for a fresh home volume. `Test-Desktop.ps1` implements the Compose display/viewer healthcheck, while `Test-Development.ps1` checks development readiness separately. PowerShell is also the container user's default shell. The Dockerfile uses a short POSIX shell bootstrap to install PowerShell before switching its build shell to `pwsh`.

The two small `.sh` launchers retain a single POSIX `exec` command to preserve app/browser signals and exit status while inheriting stdout and stderr. They contain no Bash-specific logic. All setup and session logic is in the PowerShell scripts.

Inspect startup with `docker compose -f Docker/Codex/compose.yaml ps` and `logs --tail 100 codex`. A healthy container confirms the display and viewer respond; app sign-in and actual agent work still need a runtime check.
