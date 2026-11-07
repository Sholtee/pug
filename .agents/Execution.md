# Execution and Workspace Management

This guide supplements the [repository instructions](Repository.md).

## Process Setup and Global-State Safeguards

- The [global-state prohibition](Repository.md#global-computer-state-changes-prohibited) includes persistent environment-variable settings such as `PATH`, registry entries, shell profiles, global Git/NuGet/SDK/tool configuration, globally installed software or tools, shared caches, certificates and trust stores, credentials, permissions, services, scheduled tasks, and network or firewall settings. This list is illustrative, not exhaustive.
- Keep setup changes local to the task process and its children.
- Do not use `setx`, persistent `User`/`Machine` environment writes, registry edits, or global configuration commands for routine setup.
- Before invoking `dotnet`, set these process-scoped safeguards in the environment inherited by every child process, including nested shells:

```powershell
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
```

Fresh `DOTNET_CLI_HOME` directories can trigger SDK first-run initialization. The safeguards prevent automatic persistent `PATH` updates and development-certificate generation; they do not replace checking for other global side effects. `DOTNET_SKIP_FIRST_TIME_EXPERIENCE` is not a substitute for these safeguards.

## Running Commands

- Run builds, tests, benchmarks, formatting, and other potentially long-running commands through `Scripts/Watch-Command.ps1`.
- Run quick, read-only inspections such as `Get-Content`, `git status`, and process checks directly.
- The monitor stops a run after 90 seconds without output by default. Use normal or detailed output. Set `-IdleSeconds` for commands expected to go quiet for longer.
- After each monitored run, check the reported child PIDs. Confirm ownership, terminate any remaining run-owned processes and descendants with `Kill($true)`, and verify exit before cleanup.

The package integration example uses the same idle timeout as CI.

```powershell
.\Scripts\Watch-Command.ps1 { .\Scripts\Run-Tests.ps1 -Filter '<filter>' -Framework '<framework>' }
.\Scripts\Watch-Command.ps1 { .\Scripts\Run-IntegrationTests.ps1 } -IdleSeconds 300
```

## Telemetry

- Before invoking `dotnet` or a repository runner, disable SDK and PowerShell telemetry in the launching process. Child processes inherit the settings; do not persist them in user or machine configuration.
- Set `POWERSHELL_TELEMETRY_OPTOUT` before starting each PowerShell process; setting it inside a running shell only affects subsequently launched child processes.

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 'true'
$env:POWERSHELL_TELEMETRY_OPTOUT = 'true'
```

## Build Checks

- When a build is needed for the task, disable telemetry and run `.\Scripts\Watch-Command.ps1 { dotnet build '<solution-or-project>' --configuration Debug --verbosity normal --disable-build-servers -p:UseSharedCompilation=false }`.
- Replace `<solution-or-project>` with `Pug.slnx` or the relevant project path.
- Use `--configuration Release` for a Release build. Each project builds its declared target frameworks; solution builds also follow the solution's configuration mappings.

## Workspace Reuse and Cleanup

- Use the installed SDKs' existing configuration and default cache and temporary-file locations. See the [global-state rule](Repository.md#global-computer-state-changes-prohibited) for permitted cache and temporary-file writes. Do not redirect CLI homes, user-data directories, caches, or temporary directories with environment overrides.
- Keep project outputs and intermediates in root `BIN` and `OBJ`, and any repository-local package cache in root `PACKAGES`. The repository configures these locations by default; rely on those defaults and set the paths explicitly only when justified by the task.
- Run builds, tests, benchmarks, formatting, and other commands that write to shared project paths sequentially within each checkout. This applies to direct `dotnet` commands and repository scripts.
- Use separate checkouts for parallel runs. Commands in the same checkout share output and intermediate directories.
- Results use stable directories under `Artifacts`: `Build`, `Tests`, `IntegrationTests`, `BenchmarkDotNet`, `NuGet`, and `docs`. Copy results elsewhere before a later invocation if they must be preserved.
- Reuse `BIN`, `OBJ`, and `PACKAGES` for sequential work. Before finishing, preserve useful results under `Artifacts`, then remove only additional task-owned temporary workspaces and helpers after their processes exit, including failed or cancelled runs.
- When a fresh build is needed, agents may delete any of the repository-root `BIN`, `OBJ`, and `PACKAGES` directories after confirming no active process or other task is using the selected directories.
- Before deletion, verify resolved absolute paths are inside the repository and are task-owned or explicitly permitted for fresh-build cleanup above. Use PowerShell-native operations with `-LiteralPath`.
- Outside that fresh-build cleanup, never delete shared caches, the entire `.dotnet` directory, or another task's files.

## Formatting

- After implementation and required review fixes, run `dotnet format Pug.slnx --include <changed C# files>` through the monitor after disabling telemetry.
- Resolve project-loading or missing-reference failures before accepting formatting as complete; exit code zero alone is insufficient.
