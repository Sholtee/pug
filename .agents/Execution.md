# Execution and Workspace Management

This guide supplements the [repository instructions](../AGENTS.md).

## Running Commands

- Run finite commands through `Scripts/Watch-Command.ps1`; it terminates runs after 90 seconds without output. Use normal or detailed output so active runs are not mistaken for stalls.
- Example: `.\Scripts\Watch-Command.ps1 { .\Scripts\Run-Tests.ps1 -Filter '<filter>' -Framework '<framework>' }`.
- After each run, check the reported child PIDs. Confirm ownership, terminate any remaining run-owned processes and descendants with `Kill($true)`, and verify exit before cleanup.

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

- Use the existing SDK configuration and default cache and temporary-file locations. Do not redirect CLI homes, user-data directories, caches, or temporary directories with environment overrides.
- The repository configures root `BIN` and `OBJ` for build outputs and intermediates, and root `PACKAGES` for project package restores by default. Rely on these defaults; set these paths explicitly only when justified by the task.
- Run helpers sequentially within a checkout. Parallel runs require separate checkouts; the helpers do not provide per-run isolation.
- Results use stable directories under `Artifacts`: `Build`, `Tests`, `IntegrationTests`, `BenchmarkDotNet`, `NuGet`, and `docs`. Copy results elsewhere before a later invocation if they must be preserved.
- Reuse `BIN`, `OBJ`, and `PACKAGES` for sequential work. Before finishing, preserve useful results under `Artifacts`, then remove only additional task-owned temporary workspaces and helpers after their processes exit, including failed or cancelled runs.
- When a fresh build is needed, agents may delete any of the repository-root `BIN`, `OBJ`, and `PACKAGES` directories after confirming no active process or other task is using the selected directories.
- Before deletion, verify resolved absolute paths are inside the repository and are task-owned or explicitly permitted for fresh-build cleanup above. Use PowerShell-native operations with `-LiteralPath`.
- Outside that fresh-build cleanup, never delete shared caches, the entire `.dotnet` directory, or another task's files.

## Formatting

- After implementation and required review fixes, run `dotnet format Pug.slnx --include <changed C# files>` through the monitor after disabling telemetry.
- Resolve project-loading or missing-reference failures before accepting formatting as complete; exit code zero alone is insufficient.
